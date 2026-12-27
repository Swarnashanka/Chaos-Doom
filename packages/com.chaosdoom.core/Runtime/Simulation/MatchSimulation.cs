#nullable enable
using System;
using System.Collections.Generic;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Combat;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// Authoritative fixed-timestep Team Deathmatch simulation. This is the piece
    /// Unity and Photon Fusion will drive: Fusion supplies input commands at
    /// 30 Hz, this class produces state, and the presentation layer renders it.
    /// It has no engine dependency, so the same loop runs in tests, in the
    /// headless bot harness, and on a dedicated server.
    /// </summary>
    public sealed class MatchSimulation
    {
        public const int TickRate = 30;
        public const float TickSeconds = 1f / TickRate;
        public const float RespawnSeconds = 4f;
        public const float SpawnProtectionSeconds = 2f;

        /// <summary>
        /// Health drained per second while a combatant is outside the playable
        /// arena rectangle. At 50/s a full-health hero has four seconds to get
        /// back before the arena itself kills them.
        /// </summary>
        public const float OutOfBoundsDamagePerSecond = 50f;

        /// <summary>Kill credit window and assist window (GDD 02 §2.8).</summary>
        public const float AttributionWindowSeconds = 5f;

        /// <summary>Damage fraction of the victim's max health that earns an assist.</summary>
        public const float AssistDamageFraction = 0.2f;

        private const float AttributionTimeEpsilon = 1e-4f;

        private sealed class DamageContribution
        {
            public int AttackerId;
            public float Damage;
            public float LastTime;
            public bool CrowdControl;
        }

        private readonly Dictionary<int, List<DamageContribution>> _damageLedger = new();
        private readonly List<CombatantState> _combatants = new();
        private readonly List<ZoneState> _zones = new();
        private readonly List<ProjectileState> _projectiles = new();
        private readonly List<PickupState> _pickups = new();
        private readonly List<int> _order = new();
        private readonly Random _random;
        private int _nextZoneId = 1;
        private int _nextProjectileId = 1;
        private int _nextPickupId = 1;
        private WorldGrid? _world;

        public int Seed { get; }
        public TdmMatch Match { get; }

        /// <summary>
        /// Optional collision world (terrain heights, containers, crane and
        /// deck solids, and the playable arena rectangle used for out-of-bounds
        /// damage) applied to combatant movement. Null keeps the flat-plane
        /// arena used by the unit tests and the headless harness.
        /// </summary>
        public WorldGrid? World
        {
            get => _world;
            set
            {
                _world = value;
                for (int i = 0; i < _combatants.Count; i++) _combatants[i].World = value;
            }
        }

        public IReadOnlyList<CombatantState> Combatants => _combatants;
        public IReadOnlyList<ZoneState> Zones => _zones;

        /// <summary>Live explosive rounds and thrown grenades, in creation order.</summary>
        public IReadOnlyList<ProjectileState> Projectiles => _projectiles;

        /// <summary>Map pickups (ammo, health, fuel) with their respawn timers.</summary>
        public IReadOnlyList<PickupState> Pickups => _pickups;

        public int TickCount { get; private set; }
        public float ElapsedSeconds => TickCount * TickSeconds;
        public bool IsOver => Match.IsOver;

        /// <summary>Half-angle of the geometric hit cone, before weapon spread.</summary>
        public float HitConeDegrees { get; }
        public float HeadshotChance { get; }

        public event Action<DamageEvent>? Damaged;
        public event Action<KillEvent>? Killed;
        public event Action<RespawnEvent>? Respawned;
        public event Action<AbilityCastEvent>? AbilityCast;
        public event Action<AbilityCastFailedEvent>? AbilityCastFailed;
        public event Action<ShotFiredEvent>? ShotFired;
        public event Action<MeleeAttackEvent>? MeleeAttack;
        public event Action<WeaponSwappedEvent>? WeaponSwapped;
        public event Action<ExplosionEvent>? Explosion;
        public event Action<GrenadeThrownEvent>? GrenadeThrown;
        public event Action<PickupCollectedEvent>? PickupCollected;
        public event Action<PickupRespawnedEvent>? PickupRespawned;

        public MatchSimulation(
            int seed = 1,
            int scoreLimit = 30,
            float durationSeconds = 360f,
            float suddenDeathSeconds = 90f,
            float hitConeDegrees = 2.5f,
            float headshotChance = 0.1f,
            bool freeForAll = false)
        {
            if (hitConeDegrees < 0f || hitConeDegrees > 45f)
            {
                throw new ArgumentOutOfRangeException(nameof(hitConeDegrees));
            }

            if (headshotChance < 0f || headshotChance > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(headshotChance));
            }

            Seed = seed;
            _random = new Random(seed);
            Match = new TdmMatch(scoreLimit, durationSeconds, suddenDeathSeconds, freeForAll);
            HitConeDegrees = hitConeDegrees;
            HeadshotChance = headshotChance;
        }

        /// <summary>True when every combatant fights for themselves (unique team ids).</summary>
        public bool IsFreeForAll => Match.IsFreeForAll;

        /// <summary>Finds the combatant that owns a team id (unique per player in FFA).</summary>
        public CombatantState? FindByTeam(int team)
        {
            for (int i = 0; i < _combatants.Count; i++)
            {
                if (_combatants[i].Team == team) return _combatants[i];
            }

            return null;
        }

        public void AddCombatant(CombatantState combatant)
        {
            if (combatant is null) throw new ArgumentNullException(nameof(combatant));
            if (Find(combatant.Id) is not null)
            {
                throw new ArgumentException($"Combatant id {combatant.Id} is already in the match.", nameof(combatant));
            }

            _combatants.Add(combatant);
            combatant.World = _world;
            combatant.Respawn(combatant.SpawnPoint, protectionSeconds: 0f);
        }

        public CombatantState? Find(int combatantId)
        {
            for (int i = 0; i < _combatants.Count; i++)
            {
                if (_combatants[i].Id == combatantId) return _combatants[i];
            }

            return null;
        }

        /// <summary>
        /// Registers a deterministic map pickup. Pickups start available and
        /// locked for their spawn-lock window (2 s by default). Returns the
        /// created state so callers can inspect its id.
        /// </summary>
        public PickupState AddPickup(PickupKind kind, Vec3 position, float lockSeconds = 2f)
        {
            var pickup = new PickupState(_nextPickupId++, kind, position, lockSeconds: lockSeconds);
            _pickups.Add(pickup);
            return pickup;
        }

        /// <summary>
        /// Advances exactly one 30 Hz tick. Inputs are matched by combatant id;
        /// missing or duplicate entries fall back to an idle command, so a
        /// dropped packet can never stall the server.
        /// </summary>
        public void Tick(IReadOnlyList<InputCommand> inputs)
        {
            if (inputs is null) throw new ArgumentNullException(nameof(inputs));
            if (Match.IsOver) return;

            ShuffleActionOrder();

            // 1. Movement, statuses, reloads, and damage-over-time.
            for (int k = 0; k < _order.Count; k++)
            {
                CombatantState combatant = _combatants[_order[k]];
                InputCommand input = FindInput(inputs, combatant.Id) ?? InputCommand.Idle(combatant.Id, combatant.YawDegrees);

                bool wasAlive = combatant.IsAlive;
                WeaponSlot slotBefore = combatant.ActiveWeaponSlot;
                combatant.Tick(TickSeconds, input);

                if (combatant.IsAlive && combatant.ActiveWeaponSlot != slotBefore)
                {
                    WeaponSwapped?.Invoke(new WeaponSwappedEvent(combatant.Id, combatant.ActiveWeaponSlot));
                }

                if (wasAlive && !combatant.IsAlive)
                {
                    HandleUnattributedDeath(combatant);
                }
                else if (combatant.IsAlive && _world is not null &&
                         _world.IsOutOfBounds(combatant.Position.X, combatant.Position.Z))
                {
                    // Leaving the arena drains health until the environmental
                    // death path records it and queues a respawn.
                    ApplyDamage(null, combatant, OutOfBoundsDamagePerSecond * TickSeconds);
                }

                // An air slam resolves on the tick its downward spike lands.
                if (combatant.IsAlive && combatant.IsAirSlamming && combatant.IsGrounded)
                {
                    ResolveAirSlam(combatant);
                }
            }

            // 2. Resolve ability inputs after movement, before shots, so a
            // defensive ultimate can absorb damage on the same tick it is cast.
            for (int k = 0; k < _order.Count; k++)
            {
                CombatantState caster = _combatants[_order[k]];
                if (!caster.IsAlive) continue;

                InputCommand? input = FindInput(inputs, caster.Id);
                if (input is null) continue;

                if (input.Value.Ability1) TryCastAbility(caster, AbilitySlot.Ability1);
                if (!caster.IsAlive) continue;
                if (input.Value.Ability2) TryCastAbility(caster, AbilitySlot.Ability2);
                if (!caster.IsAlive) continue;
                if (input.Value.Ultimate) TryCastAbility(caster, AbilitySlot.Ultimate);
            }

            // 2b. Held/released grenade inputs: charge, cook-off, and throw.
            TickGrenades(inputs);

            // 3. Tick persistent zones after casts, before shots.
            TickZones();

            // 3b. Pickup respawn timers, spawn locks, and collection.
            TickPickups();

            // 4. Resolve shots after everyone has moved, in the same shuffled
            // order so neither team owns turn order on simultaneous trades.
            for (int k = 0; k < _order.Count; k++)
            {
                CombatantState attacker = _combatants[_order[k]];
                if (!attacker.IsAlive || attacker.IsSwapping) continue;

                InputCommand? input = FindInput(inputs, attacker.Id);
                if (input is null || !input.Value.Fire) continue;

                if (attacker.Weapon.TryFire())
                {
                    if (attacker.Weapon.IsExplosive && attacker.Weapon.IsProjectile)
                    {
                        LaunchExplosiveRound(attacker);
                    }
                    else
                    {
                        ResolveShot(attacker);
                    }
                }
            }

            // 4b. Rift Fist melee: tap for the light combo, hold for the heavy
            // strike, and the airborne slam. Always available regardless of the
            // raised firearm, but locked while swapping or on cooldown.
            TickMeleeInputs(inputs);

            // 4c. Travel and detonate explosive rounds and thrown grenades.
            TickProjectiles();

            // 5. Respawn anyone whose timer has expired.
            for (int i = 0; i < _combatants.Count; i++)
            {
                CombatantState combatant = _combatants[i];
                if (combatant.IsAlive || combatant.RespawnRemaining > 0f) continue;
                RespawnCombatant(combatant);
            }

            Match.Tick(TickSeconds);
            TickCount++;
        }

        /// <summary>
        /// Deterministic FNV-1a hash of the authoritative state. Used by tests to
        /// prove identical inputs produce identical results, and by the network
        /// layer to detect divergence.
        /// </summary>
        public uint StateHash()
        {
            unchecked
            {
                uint hash = 2166136261u;
                Mix(ref hash, TickCount);
                Mix(ref hash, Match.TeamAScore);
                Mix(ref hash, Match.TeamBScore);
                if (Match.IsFreeForAll)
                {
                    var ffaTeams = new List<int>(Match.FreeForAllScores.Keys);
                    ffaTeams.Sort();
                    Mix(ref hash, ffaTeams.Count);
                    for (int i = 0; i < ffaTeams.Count; i++)
                    {
                        Mix(ref hash, ffaTeams[i]);
                        Mix(ref hash, Match.FreeForAllScores[ffaTeams[i]]);
                    }
                }

                for (int i = 0; i < _combatants.Count; i++)
                {
                    CombatantState c = _combatants[i];
                    Mix(ref hash, c.Id);
                    Mix(ref hash, Quantize(c.Position.X));
                    Mix(ref hash, Quantize(c.Position.Y));
                    Mix(ref hash, Quantize(c.Position.Z));
                    Mix(ref hash, Quantize(c.Health.CurrentHealth));
                    Mix(ref hash, Quantize(c.TotalShield));
                    Mix(ref hash, Quantize(c.OvershieldRemaining));
                    Mix(ref hash, c.PrimaryWeapon.Ammo);
                    Mix(ref hash, c.Sidearm.Ammo);
                    Mix(ref hash, (int)c.ActiveWeaponSlot);
                    Mix(ref hash, Quantize(c.SwapRemaining));
                    Mix(ref hash, Quantize(c.MeleeCooldownRemaining));
                    Mix(ref hash, c.MeleeComboStep);
                    Mix(ref hash, c.Kills);
                    Mix(ref hash, c.Deaths);
                    Mix(ref hash, c.IsAlive ? 1 : 0);
                    Mix(ref hash, Quantize(c.HeavyCooldownRemaining));
                    Mix(ref hash, Quantize(c.AirSlamCooldownRemaining));
                    Mix(ref hash, c.IsAirSlamming ? 1 : 0);
                    Mix(ref hash, c.HeavyAttackCount);
                    Mix(ref hash, c.AirSlamCount);
                    Mix(ref hash, c.Grenades);
                    Mix(ref hash, (int)c.GrenadeKind);
                    Mix(ref hash, Quantize(c.GrenadeCooldownRemaining));
                    Mix(ref hash, Quantize(c.GrenadeChargeSeconds));
                    Mix(ref hash, c.IsCookingGrenade ? 1 : 0);
                }

                Mix(ref hash, _zones.Count);
                for (int i = 0; i < _zones.Count; i++)
                {
                    ZoneState z = _zones[i];
                    Mix(ref hash, z.Id);
                    Mix(ref hash, z.OwnerId);
                    Mix(ref hash, Quantize(z.Center.X));
                    Mix(ref hash, Quantize(z.Center.Y));
                    Mix(ref hash, Quantize(z.Center.Z));
                    Mix(ref hash, Quantize(z.Radius));
                    Mix(ref hash, Quantize(z.RemainingSeconds));
                    Mix(ref hash, z.PulseCount);
                }

                Mix(ref hash, _projectiles.Count);
                for (int i = 0; i < _projectiles.Count; i++)
                {
                    ProjectileState p = _projectiles[i];
                    Mix(ref hash, p.Id);
                    Mix(ref hash, (int)p.Kind);
                    Mix(ref hash, p.OwnerId);
                    Mix(ref hash, Quantize(p.Position.X));
                    Mix(ref hash, Quantize(p.Position.Y));
                    Mix(ref hash, Quantize(p.Position.Z));
                    Mix(ref hash, Quantize(p.Velocity.X));
                    Mix(ref hash, Quantize(p.Velocity.Y));
                    Mix(ref hash, Quantize(p.Velocity.Z));
                    Mix(ref hash, Quantize(p.RemainingRange));
                    Mix(ref hash, p.BouncesRemaining);
                    Mix(ref hash, Quantize(p.FuseRemaining));
                    Mix(ref hash, p.Landed ? 1 : 0);
                    Mix(ref hash, p.Stuck ? 1 : 0);
                    Mix(ref hash, p.StuckTargetId);
                }

                Mix(ref hash, _pickups.Count);
                for (int i = 0; i < _pickups.Count; i++)
                {
                    PickupState p = _pickups[i];
                    Mix(ref hash, p.Id);
                    Mix(ref hash, (int)p.Kind);
                    Mix(ref hash, p.IsAvailable ? 1 : 0);
                    Mix(ref hash, Quantize(p.LockRemaining));
                    Mix(ref hash, Quantize(p.RespawnRemaining));
                }

                return hash;
            }
        }

        private void ResolveShot(CombatantState attacker)
        {
            WeaponState weapon = attacker.Weapon;
            // Flash-blinded shooters get a wide penalty cone and cannot land headshots.
            bool blinded = attacker.Statuses.IsBlinded;
            float aimErrorRadians = (weapon.SpreadDegrees + (blinded ? 10f : 0f)) * (MathF.PI / 180f);
            float coneRadians = HitConeDegrees * (MathF.PI / 180f);

            // Random spread inside the weapon cone, deterministic for a given seed.
            Vec3 aim = attacker.AimDirection;
            if (aimErrorRadians > 0f)
            {
                float yawOffset = ((float)_random.NextDouble() * 2f - 1f) * aimErrorRadians;
                float pitchOffset = ((float)_random.NextDouble() * 2f - 1f) * aimErrorRadians;
                aim = RotateAim(aim, yawOffset, pitchOffset);
            }

            CombatantState? target = null;
            float bestDot = MathF.Cos(coneRadians);
            float bestDistance = float.MaxValue;

            for (int i = 0; i < _combatants.Count; i++)
            {
                CombatantState candidate = _combatants[i];
                if (candidate.Team == attacker.Team || !candidate.IsAlive || candidate.IsProtected) continue;

                Vec3 toTarget = candidate.Position - attacker.Position;
                float distance = toTarget.Magnitude;
                if (distance <= 0.001f || distance > weapon.RangeMax) continue;

                float dot = Vec3.Dot(aim, toTarget / distance);
                if (dot < bestDot) continue;

                if (dot > bestDot || distance < bestDistance)
                {
                    bestDot = dot;
                    bestDistance = distance;
                    target = candidate;
                }
            }

            if (target is null)
            {
                ShotFired?.Invoke(new ShotFiredEvent(attacker.Id, weapon.WeaponId, -1, false));
                return;
            }

            float damage = CombatMath.RangeFalloff(
                weapon.Damage * weapon.Pellets,
                bestDistance,
                weapon.RangeOptimal,
                weapon.RangeMax,
                weapon.FalloffMin);

            if (!blinded && _random.NextDouble() < HeadshotChance)
            {
                damage = CombatMath.HeadshotDamage(damage, weapon.HeadshotMultiplier);
            }

            ApplyDamage(attacker, target, damage);
            ShotFired?.Invoke(new ShotFiredEvent(attacker.Id, weapon.WeaponId, target.Id, true));
        }

        private const float MeleeConeDegrees = 55f;
        private const float MeleeVerticalTolerance = 1.6f;

        /// <summary>
        /// Rift Fist light attack (GDD 02 §5.2). Step damage is 22 / 22 / 35,
        /// range 1.8 / 1.8 / 2.0 m, and the finisher knocks the target back.
        /// Melee hits grant 8% ultimate charge and kills grant 15% on top of
        /// the normal damage charge.
        /// </summary>
        private void ResolveMelee(CombatantState attacker, int step)
        {
            float range = step >= 3 ? 2.0f : 1.8f;
            float damage = step >= 3 ? 35f : 22f;

            Vec3 aim = attacker.AimDirection;
            Vec3 aimFlat = Flatten(aim);

            // Small lunge toward the target direction.
            attacker.ApplyDisplacement(aimFlat * 0.35f);

            float minDot = MathF.Cos(MeleeConeDegrees * (MathF.PI / 180f));
            CombatantState? target = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < _combatants.Count; i++)
            {
                CombatantState candidate = _combatants[i];
                if (candidate.Team == attacker.Team || !candidate.IsAlive || candidate.IsProtected) continue;

                Vec3 toTarget = candidate.Position - attacker.Position;
                if (MathF.Abs(toTarget.Y) > MeleeVerticalTolerance) continue;

                float horizontal = MathF.Sqrt(toTarget.X * toTarget.X + toTarget.Z * toTarget.Z);
                if (horizontal <= 0.001f || horizontal > range + CombatantState.BodyRadius) continue;

                float dot = Vec3.Dot(aimFlat, Flatten(toTarget));
                if (dot < minDot) continue;

                if (horizontal < bestDistance)
                {
                    bestDistance = horizontal;
                    target = candidate;
                }
            }

            if (target is null)
            {
                MeleeAttack?.Invoke(new MeleeAttackEvent(attacker.Id, step, -1, false));
                return;
            }

            float applied = ApplyDamage(attacker, target, damage);
            if (applied > 0f)
            {
                attacker.AddUltimateCharge(attacker.UltimateCost * 0.08f);
                if (!target.IsAlive) attacker.AddUltimateCharge(attacker.UltimateCost * 0.15f);
                if (step >= 3)
                {
                    target.ApplyDisplacement(Flatten(target.Position - attacker.Position) * 2.5f);
                }
            }

            MeleeAttack?.Invoke(new MeleeAttackEvent(attacker.Id, step, target.Id, applied > 0f));
        }

        // ------------------------------------------------------------------
        // Rift Fist heavy strike and air slam (GDD 02 §5.2)
        // ------------------------------------------------------------------

        /// <summary>
        /// Processes held melee input: the press starts a light combo swing,
        /// and holding the same input for the 0.2 s wind-up fires the heavy
        /// strike. Air slam is a separate edge-triggered request.
        /// </summary>
        private void TickMeleeInputs(IReadOnlyList<InputCommand> inputs)
        {
            for (int k = 0; k < _order.Count; k++)
            {
                CombatantState attacker = _combatants[_order[k]];
                if (!attacker.IsAlive) continue;

                InputCommand? input = FindInput(inputs, attacker.Id);
                bool held = input is not null && input.Value.Melee;

                if (held)
                {
                    if (!attacker.MeleeHeld)
                    {
                        attacker.MeleeHeld = true;
                        attacker.MeleeHoldSeconds = 0f;
                        attacker.HeavyFiredThisHold = false;

                        int step = attacker.BeginMelee();
                        if (step > 0) ResolveMelee(attacker, step);
                    }
                    else
                    {
                        attacker.MeleeHoldSeconds += TickSeconds;
                        if (!attacker.HeavyFiredThisHold
                            && attacker.MeleeHoldSeconds + 0.0005f >= CombatantState.HeavyMeleeWindupSeconds
                            && attacker.CanHeavyMelee
                            && attacker.BeginHeavyMelee())
                        {
                            attacker.HeavyFiredThisHold = true;
                            ResolveHeavyMelee(attacker);
                        }
                    }
                }
                else
                {
                    attacker.MeleeHeld = false;
                    attacker.MeleeHoldSeconds = 0f;
                    attacker.HeavyFiredThisHold = false;
                }

                if (attacker.IsAlive && input is not null && input.Value.AirSlam && attacker.CanAirSlam)
                {
                    attacker.BeginAirSlam();
                }
            }
        }

        /// <summary>
        /// Rift Fist heavy strike: 50 damage, 2.2 m reach, breaks shields before
        /// damage is applied, 1.2 s cooldown and a 0.2 s hold wind-up. Melee hit
        /// and kill ultimate bonuses match the light combo.
        /// </summary>
        private void ResolveHeavyMelee(CombatantState attacker)
        {
            Vec3 aimFlat = Flatten(attacker.AimDirection);
            attacker.ApplyDisplacement(aimFlat * 0.5f);

            float range = CombatantState.HeavyMeleeRange;
            float minDot = MathF.Cos(MeleeConeDegrees * (MathF.PI / 180f));
            CombatantState? target = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < _combatants.Count; i++)
            {
                CombatantState candidate = _combatants[i];
                if (candidate.Team == attacker.Team || !candidate.IsAlive || candidate.IsProtected) continue;

                Vec3 toTarget = candidate.Position - attacker.Position;
                if (MathF.Abs(toTarget.Y) > MeleeVerticalTolerance) continue;

                float horizontal = MathF.Sqrt(toTarget.X * toTarget.X + toTarget.Z * toTarget.Z);
                if (horizontal <= 0.001f || horizontal > range + CombatantState.BodyRadius) continue;

                float dot = Vec3.Dot(aimFlat, Flatten(toTarget));
                if (dot < minDot) continue;

                if (horizontal < bestDistance)
                {
                    bestDistance = horizontal;
                    target = candidate;
                }
            }

            if (target is null)
            {
                MeleeAttack?.Invoke(new MeleeAttackEvent(attacker.Id, 4, -1, false));
                return;
            }

            target.BreakShields();
            float applied = ApplyDamage(attacker, target, CombatantState.HeavyMeleeDamage);
            if (applied > 0f)
            {
                attacker.AddUltimateCharge(attacker.UltimateCost * 0.08f);
                if (!target.IsAlive) attacker.AddUltimateCharge(attacker.UltimateCost * 0.15f);
            }

            MeleeAttack?.Invoke(new MeleeAttackEvent(attacker.Id, 4, target.Id, applied > 0f));
        }

        /// <summary>
        /// Air slam landing: 40 damage to enemies within 2.5 m of the landing
        /// point. Ends the downward spike state and emits a step-5 melee event.
        /// </summary>
        private void ResolveAirSlam(CombatantState attacker)
        {
            Vec3 center = attacker.Position;
            float radius = CombatantState.AirSlamRadius;
            int primaryId = -1;
            float bestDistance = float.MaxValue;
            bool anyHit = false;
            bool killedAny = false;

            for (int i = 0; i < _combatants.Count; i++)
            {
                CombatantState candidate = _combatants[i];
                if (candidate.Team == attacker.Team || !candidate.IsAlive || candidate.IsProtected) continue;

                float distance = DistanceToBody(center, candidate);
                if (distance > radius) continue;

                bool wasAlive = candidate.IsAlive;
                float applied = ApplyDamage(attacker, candidate, CombatantState.AirSlamDamage);
                if (applied > 0f)
                {
                    anyHit = true;
                    if (wasAlive && !candidate.IsAlive) killedAny = true;
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        primaryId = candidate.Id;
                    }
                }
            }

            attacker.EndAirSlam();

            if (anyHit)
            {
                attacker.AddUltimateCharge(attacker.UltimateCost * 0.08f);
                if (killedAny) attacker.AddUltimateCharge(attacker.UltimateCost * 0.15f);
            }

            MeleeAttack?.Invoke(new MeleeAttackEvent(attacker.Id, 5, primaryId, anyHit));
        }

        // ------------------------------------------------------------------
        // Grenades (GDD 02 §5.3)
        // ------------------------------------------------------------------

        private void TickGrenades(IReadOnlyList<InputCommand> inputs)
        {
            for (int k = 0; k < _order.Count; k++)
            {
                CombatantState thrower = _combatants[_order[k]];
                InputCommand input = FindInput(inputs, thrower.Id) ?? InputCommand.Idle(thrower.Id, thrower.YawDegrees);
                CombatantState.GrenadeTrigger trigger = thrower.AdvanceGrenade(input, TickSeconds, out float chargeSeconds);

                if (trigger == CombatantState.GrenadeTrigger.Throw)
                {
                    ThrowGrenade(thrower, chargeSeconds);
                }
                else if (trigger == CombatantState.GrenadeTrigger.CookOff)
                {
                    CookOffGrenade(thrower);
                }
            }
        }

        private void ThrowGrenade(CombatantState thrower, float chargeSeconds)
        {
            GrenadeKind kind = thrower.GrenadeKind;
            float charge = Math.Clamp(chargeSeconds / GrenadeRules.FullChargeSeconds, 0f, 1f);
            float range = GrenadeRules.ThrowRange(charge);
            Vec3 flatAim = Flatten(thrower.AimDirection);
            Vec3 origin = thrower.Position + new Vec3(0f, 1.45f, 0f) + flatAim * 0.55f;

            float targetX = thrower.Position.X + flatAim.X * range;
            float targetZ = thrower.Position.Z + flatAim.Z * range;
            if (_world is not null)
            {
                targetX = Math.Clamp(targetX, _world.OriginX, _world.MaxX);
                targetZ = Math.Clamp(targetZ, _world.OriginZ, _world.MaxZ);
            }

            float targetY = GroundHeightAt(targetX, targetZ, thrower.Position.Y + 4f) + 0.05f;
            Vec3 target = new Vec3(targetX, targetY, targetZ);

            // Ballistic arc that lands on the target point after a readable flight.
            float flight = 0.45f + range * 0.03f;
            Vec3 velocity = new Vec3(
                (target.X - origin.X) / flight,
                (target.Y - origin.Y) / flight + 0.5f * GrenadeRules.ThrowGravity * flight,
                (target.Z - origin.Z) / flight);

            ProjectileKind projectileKind;
            float splashDamage;
            float splashRadius;
            float knockback;
            float slowAmount = 0f;
            float slowDuration = 0f;
            float fuse;
            switch (kind)
            {
                case GrenadeKind.Flash:
                    projectileKind = ProjectileKind.FlashGrenade;
                    splashDamage = 0f;
                    splashRadius = GrenadeRules.FlashRadius;
                    knockback = 0f;
                    fuse = MathF.Max(0.05f, GrenadeRules.FlashFuseSeconds - chargeSeconds);
                    break;
                case GrenadeKind.Sticky:
                    projectileKind = ProjectileKind.StickyGrenade;
                    splashDamage = GrenadeRules.StickySplashDamage;
                    splashRadius = GrenadeRules.StickySplashRadius;
                    knockback = GrenadeRules.StickyKnockback;
                    slowAmount = GrenadeRules.StickySlowAmount;
                    slowDuration = GrenadeRules.StickySlowDurationSeconds;
                    fuse = -1f; // starts when it sticks / lands
                    break;
                default:
                    projectileKind = ProjectileKind.FragGrenade;
                    splashDamage = GrenadeRules.FragSplashDamage;
                    splashRadius = GrenadeRules.FragSplashRadius;
                    knockback = GrenadeRules.FragKnockback;
                    fuse = MathF.Max(0.05f, GrenadeRules.FragFuseSeconds - chargeSeconds);
                    break;
            }

            var projectile = new ProjectileState(
                _nextProjectileId++,
                projectileKind,
                GrenadeRules.ContentId(kind),
                thrower.Id,
                thrower.Team,
                origin,
                velocity,
                remainingRange: 0f,
                bouncesRemaining: 0,
                fuseRemaining: fuse,
                directDamage: 0f,
                splashDamage: splashDamage,
                splashRadius: splashRadius,
                splashFalloffMin: GrenadeRules.SplashFalloffMin,
                selfDamageMultiplier: GrenadeRules.SelfDamageMultiplier,
                knockback: knockback,
                slowAmount: slowAmount,
                slowDurationSeconds: slowDuration,
                radius: 0.14f)
            {
                ConeDirection = flatAim
            };

            _projectiles.Add(projectile);
            GrenadeThrown?.Invoke(new GrenadeThrownEvent(
                thrower.Id, kind, charge, target.X, target.Y, target.Z));
        }

        private void CookOffGrenade(CombatantState thrower)
        {
            GrenadeKind kind = thrower.GrenadeKind;
            Vec3 center = thrower.Position + new Vec3(0f, 0.9f, 0f);
            float splashDamage = kind switch
            {
                GrenadeKind.Frag => GrenadeRules.FragSplashDamage,
                GrenadeKind.Sticky => GrenadeRules.StickySplashDamage,
                _ => 0f
            };
            float splashRadius = kind switch
            {
                GrenadeKind.Frag => GrenadeRules.FragSplashRadius,
                GrenadeKind.Sticky => GrenadeRules.StickySplashRadius,
                _ => GrenadeRules.FlashRadius
            };
            float knockback = kind switch
            {
                GrenadeKind.Frag => GrenadeRules.FragKnockback,
                GrenadeKind.Sticky => GrenadeRules.StickyKnockback,
                _ => 0f
            };

            ResolveExplosion(
                projectileId: 0,
                sourceId: GrenadeRules.ContentId(kind),
                ownerId: thrower.Id,
                team: thrower.Team,
                center: center,
                directDamage: 0f,
                splashDamage: splashDamage,
                splashRadius: splashRadius,
                splashFalloffMin: GrenadeRules.SplashFalloffMin,
                selfDamageMultiplier: GrenadeRules.SelfDamageMultiplier,
                knockback: knockback,
                directTargetId: -1,
                slowAmount: kind == GrenadeKind.Sticky ? GrenadeRules.StickySlowAmount : 0f,
                slowDuration: kind == GrenadeKind.Sticky ? GrenadeRules.StickySlowDurationSeconds : 0f,
                isFlash: kind == GrenadeKind.Flash,
                flashCone: thrower.AimDirection,
                blindOwner: true);
        }

        // ------------------------------------------------------------------
        // Explosive weapon rounds and grenade travel
        // ------------------------------------------------------------------

        private void LaunchExplosiveRound(CombatantState attacker)
        {
            WeaponState weapon = attacker.Weapon;
            Vec3 aim = attacker.AimDirection;
            Vec3 origin = attacker.Position + new Vec3(0f, 1.3f, 0f) + aim * 0.55f;

            var projectile = new ProjectileState(
                _nextProjectileId++,
                weapon.BounceCount > 0 ? ProjectileKind.LobberBomb : ProjectileKind.Rocket,
                weapon.WeaponId,
                attacker.Id,
                attacker.Team,
                origin,
                aim * weapon.ProjectileSpeed,
                remainingRange: weapon.RangeMax,
                bouncesRemaining: weapon.BounceCount,
                fuseRemaining: -1f,
                directDamage: weapon.Damage,
                splashDamage: weapon.SplashDamage,
                splashRadius: weapon.SplashRadius,
                splashFalloffMin: weapon.SplashFalloffMin,
                selfDamageMultiplier: weapon.SelfDamageMultiplier,
                knockback: weapon.Knockback,
                radius: 0.18f);

            _projectiles.Add(projectile);
            ShotFired?.Invoke(new ShotFiredEvent(attacker.Id, weapon.WeaponId, -1, false));
        }

        private void TickProjectiles()
        {
            for (int i = 0; i < _projectiles.Count; i++)
            {
                ProjectileState projectile = _projectiles[i];
                if (projectile.Detonated) continue;

                if (projectile.IsGrenade)
                {
                    TickGrenadeProjectile(projectile);
                }
                else
                {
                    TickExplosiveRound(projectile);
                }
            }

            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                if (_projectiles[i].Detonated) _projectiles.RemoveAt(i);
            }
        }

        private void TickExplosiveRound(ProjectileState projectile)
        {
            if (projectile.Kind == ProjectileKind.LobberBomb)
            {
                // Lobber bombs arc under gravity so they bounce along the floor
                // up to twice before detonating; Boomtube rockets fly straight.
                Vec3 v = projectile.Velocity;
                projectile.Velocity = new Vec3(v.X, v.Y - GrenadeRules.ThrowGravity * TickSeconds, v.Z);
            }

            float speed = projectile.Velocity.Magnitude;
            if (speed < 0.0001f || projectile.RemainingRange <= 0f)
            {
                DetonateRound(projectile, projectile.Position, -1);
                return;
            }

            Vec3 direction = projectile.Velocity / speed;
            float maxMove = MathF.Min(speed * TickSeconds, projectile.RemainingRange);
            projectile.RemainingRange -= maxMove;
            int steps = Math.Max(1, (int)MathF.Ceiling(maxMove / 0.25f));
            float stepLength = maxMove / steps;

            for (int s = 0; s < steps; s++)
            {
                Vec3 next = projectile.Position + direction * stepLength;

                CombatantState? victim = null;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < _combatants.Count; i++)
                {
                    CombatantState candidate = _combatants[i];
                    if (candidate.Team == projectile.Team || !candidate.IsAlive || candidate.IsProtected) continue;
                    if (!HitsCombatantCapsule(next, candidate, 0.72f)) continue;

                    float distance = Vec3.SqrDistance(next, candidate.Position);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        victim = candidate;
                    }
                }

                if (victim is not null)
                {
                    projectile.Position = next;
                    DetonateRound(projectile, next, victim.Id);
                    return;
                }

                if (_world is not null)
                {
                    if (_world.IsOutOfBounds(next.X, next.Z))
                    {
                        projectile.Position = next;
                        DetonateRound(projectile, next, -1);
                        return;
                    }

                    if (_world.IsSolidAt(next.X, next.Y, next.Z))
                    {
                        float terrain = _world.HeightAt(next.X, next.Z);
                        if (projectile.BouncesRemaining > 0)
                        {
                            // Lobber rounds ricochet a fixed number of times.
                            projectile.BouncesRemaining--;
                            Vec3 velocity = projectile.Velocity;
                            if (next.Y <= terrain + 0.08f && velocity.Y < 0f)
                            {
                                projectile.Position = new Vec3(next.X, terrain + 0.1f, next.Z);
                                projectile.Velocity = new Vec3(velocity.X * 0.8f, -velocity.Y * 0.45f, velocity.Z * 0.8f);
                            }
                            else
                            {
                                projectile.Position = projectile.Position + direction * (stepLength * 0.25f);
                                projectile.Velocity = new Vec3(-velocity.X * 0.8f, velocity.Y, -velocity.Z * 0.8f);
                            }

                            return;
                        }

                        projectile.Position = new Vec3(next.X, MathF.Max(next.Y, terrain), next.Z);
                        DetonateRound(projectile, projectile.Position, -1);
                        return;
                    }
                }

                projectile.Position = next;
            }

            if (projectile.RemainingRange <= 0f)
            {
                DetonateRound(projectile, projectile.Position, -1);
            }
        }

        private void DetonateRound(ProjectileState projectile, Vec3 position, int directTargetId)
        {
            projectile.Position = position;
            projectile.Detonated = true;
            ResolveExplosion(
                projectileId: projectile.Id,
                sourceId: projectile.SourceId,
                ownerId: projectile.OwnerId,
                team: projectile.Team,
                center: position,
                directDamage: projectile.DirectDamage,
                splashDamage: projectile.SplashDamage,
                splashRadius: projectile.SplashRadius,
                splashFalloffMin: projectile.SplashFalloffMin,
                selfDamageMultiplier: projectile.SelfDamageMultiplier,
                knockback: projectile.Knockback,
                directTargetId: directTargetId,
                slowAmount: projectile.SlowAmount,
                slowDuration: projectile.SlowDurationSeconds,
                isFlash: false,
                flashCone: default,
                blindOwner: false);
        }

        private void TickGrenadeProjectile(ProjectileState projectile)
        {
            if (projectile.Stuck)
            {
                CombatantState? attached = projectile.StuckTargetId >= 0 ? Find(projectile.StuckTargetId) : null;
                if (attached is null || !attached.IsAlive)
                {
                    // The carrier died: the sticky grenade drops where it was.
                    projectile.Stuck = false;
                    projectile.StuckTargetId = -1;
                    projectile.Landed = true;
                    projectile.Velocity = Vec3.Zero;
                    projectile.Position = new Vec3(
                        projectile.Position.X,
                        GroundHeightAt(projectile.Position.X, projectile.Position.Z, projectile.Position.Y) + 0.05f,
                        projectile.Position.Z);
                }
                else
                {
                    projectile.Position = attached.Position + projectile.StuckOffset;
                }

                projectile.FuseRemaining -= TickSeconds;
                if (projectile.FuseRemaining <= 0.0005f) DetonateGrenade(projectile);
                return;
            }

            if (projectile.Landed)
            {
                projectile.FuseRemaining -= TickSeconds;
                if (projectile.FuseRemaining <= 0.0005f) DetonateGrenade(projectile);
                return;
            }

            if (projectile.IsSticky)
            {
                int stuckId = -1;
                float bestSqr = 0.8f * 0.8f;
                for (int i = 0; i < _combatants.Count; i++)
                {
                    CombatantState candidate = _combatants[i];
                    if (!candidate.IsAlive || candidate.Id == projectile.OwnerId) continue;
                    if (!HitsCombatantCapsule(projectile.Position, candidate, 0.8f)) continue;

                    float dx = projectile.Position.X - candidate.Position.X;
                    float dz = projectile.Position.Z - candidate.Position.Z;
                    float sqr = dx * dx + dz * dz;
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        stuckId = candidate.Id;
                    }
                }

                if (stuckId >= 0)
                {
                    CombatantState carrier = Find(stuckId)!;
                    projectile.Stuck = true;
                    projectile.StuckTargetId = stuckId;
                    projectile.StuckOffset = projectile.Position - carrier.Position;
                    projectile.Velocity = Vec3.Zero;
                    projectile.FuseRemaining = GrenadeRules.StickyFuseSeconds;
                    return;
                }
            }
            else
            {
                // Frag and Flash fuses start ticking the moment the pin is pulled.
                projectile.FuseRemaining -= TickSeconds;
                if (projectile.FuseRemaining <= 0.0005f)
                {
                    DetonateGrenade(projectile);
                    return;
                }
            }

            Vec3 velocity = projectile.Velocity;
            velocity = new Vec3(velocity.X, velocity.Y - GrenadeRules.ThrowGravity * TickSeconds, velocity.Z);
            Vec3 next = projectile.Position + velocity * TickSeconds;

            float currentGround = GroundHeightAt(projectile.Position.X, projectile.Position.Z, projectile.Position.Y);
            float nextGround = GroundHeightAt(next.X, next.Z, projectile.Position.Y);
            bool outside = _world is not null && _world.IsOutOfBounds(next.X, next.Z);

            if (outside)
            {
                projectile.Position = new Vec3(
                    Math.Clamp(next.X, _world!.OriginX, _world.MaxX),
                    currentGround + 0.05f,
                    Math.Clamp(next.Z, _world.OriginZ, _world.MaxZ));
                projectile.Velocity = Vec3.Zero;
                projectile.Landed = true;
            }
            else if (velocity.Y <= 0f && next.Y <= nextGround + 0.05f)
            {
                projectile.Position = new Vec3(next.X, nextGround + 0.05f, next.Z);
                projectile.Velocity = Vec3.Zero;
                projectile.Landed = true;
            }
            else if (nextGround > next.Y + 0.05f && nextGround > currentGround + 0.5f)
            {
                // Hit the side of a taller container or wall: drop at the current spot.
                projectile.Position = new Vec3(projectile.Position.X, currentGround + 0.05f, projectile.Position.Z);
                projectile.Velocity = Vec3.Zero;
                projectile.Landed = true;
            }
            else
            {
                projectile.Position = next;
                projectile.Velocity = velocity;
            }

            if (projectile.Landed && projectile.IsSticky)
            {
                projectile.FuseRemaining = GrenadeRules.StickyFuseSeconds;
            }
        }

        private void DetonateGrenade(ProjectileState projectile)
        {
            projectile.Detonated = true;
            switch (projectile.Kind)
            {
                case ProjectileKind.FlashGrenade:
                    ResolveExplosion(
                        projectile.Id,
                        projectile.SourceId,
                        projectile.OwnerId,
                        projectile.Team,
                        projectile.Position,
                        directDamage: 0f,
                        splashDamage: 0f,
                        splashRadius: GrenadeRules.FlashRadius,
                        splashFalloffMin: GrenadeRules.SplashFalloffMin,
                        selfDamageMultiplier: GrenadeRules.SelfDamageMultiplier,
                        knockback: 0f,
                        directTargetId: -1,
                        slowAmount: 0f,
                        slowDuration: 0f,
                        isFlash: true,
                        flashCone: projectile.ConeDirection,
                        blindOwner: false);
                    break;

                default:
                    ResolveExplosion(
                        projectile.Id,
                        projectile.SourceId,
                        projectile.OwnerId,
                        projectile.Team,
                        projectile.Position,
                        directDamage: projectile.DirectDamage,
                        splashDamage: projectile.SplashDamage,
                        splashRadius: projectile.SplashRadius,
                        splashFalloffMin: projectile.SplashFalloffMin,
                        selfDamageMultiplier: projectile.SelfDamageMultiplier,
                        knockback: projectile.Knockback,
                        directTargetId: -1,
                        slowAmount: projectile.SlowAmount,
                        slowDuration: projectile.SlowDurationSeconds,
                        isFlash: false,
                        flashCone: default,
                        blindOwner: false);
                    break;
            }
        }

        /// <summary>
        /// Single explosion resolver shared by rockets, grenade launchers, all
        /// three grenades and cook-offs. Rules (GDD 02 §2.7, §4.12, §4.13, §5.3):
        ///   * direct hit takes full direct damage, then also the splash at its distance;
        ///   * splash falls linearly from 100% at the centre to a 25% floor at the edge;
        ///   * enemies take full damage and full knockback; allies take no damage
        ///     and half knockback; the owner takes 40% damage and full knockback
        ///     (full upward kick, so rocket jumps work);
        ///   * Flash deals no damage and blinds enemies in the 6 m forward cone.
        /// </summary>
        private void ResolveExplosion(
            int projectileId,
            string sourceId,
            int ownerId,
            int team,
            Vec3 center,
            float directDamage,
            float splashDamage,
            float splashRadius,
            float splashFalloffMin,
            float selfDamageMultiplier,
            float knockback,
            int directTargetId,
            float slowAmount,
            float slowDuration,
            bool isFlash,
            Vec3 flashCone,
            bool blindOwner)
        {
            CombatantState? owner = Find(ownerId);

            if (isFlash)
            {
                bool anyBlinded = false;
                float coneMinDot = MathF.Cos(GrenadeRules.FlashConeHalfAngleDegrees * (MathF.PI / 180f));
                Vec3 flatCone = Flatten(flashCone);

                for (int i = 0; i < _combatants.Count; i++)
                {
                    CombatantState candidate = _combatants[i];
                    if (!candidate.IsAlive || candidate.IsProtected) continue;

                    bool isSelf = candidate.Id == ownerId;
                    bool isAlly = !isSelf && candidate.Team == team;
                    if (isAlly) continue;
                    if (isSelf && !blindOwner) continue;

                    float distance = DistanceToBody(center, candidate);
                    if (distance > GrenadeRules.FlashRadius) continue;

                    if (!isSelf && distance > 1.5f)
                    {
                        Vec3 toTarget = new Vec3(
                            candidate.Position.X - center.X,
                            0f,
                            candidate.Position.Z - center.Z);
                        Vec3 flatTo = Flatten(toTarget);
                        if (Vec3.Dot(flatTo, flatCone) < coneMinDot) continue;
                    }

                    candidate.ApplyEffect(new StatusEffect(
                        StatusEffectKind.Blind,
                        0f,
                        GrenadeRules.FlashBlindSeconds,
                        sourceId));
                    if (!isSelf) RecordCrowdControl(ownerId, candidate.Id, StatusEffectKind.Blind);
                    anyBlinded = true;
                }

                Explosion?.Invoke(new ExplosionEvent(
                    projectileId, sourceId, ownerId, center.X, center.Y, center.Z,
                    GrenadeRules.FlashRadius, -1, anyBlinded));
                return;
            }

            bool anyDamage = false;
            int directHitId = -1;

            if (directDamage > 0f && directTargetId >= 0 && directTargetId != ownerId)
            {
                CombatantState? direct = Find(directTargetId);
                if (direct is not null && direct.IsAlive && direct.Team != team && !direct.IsProtected)
                {
                    float applied = ApplyDamage(owner, direct, directDamage);
                    if (applied > 0f)
                    {
                        anyDamage = true;
                        directHitId = direct.Id;
                    }
                }
            }

            for (int i = 0; i < _combatants.Count; i++)
            {
                CombatantState candidate = _combatants[i];
                if (!candidate.IsAlive || candidate.IsProtected) continue;

                float distance = DistanceToBody(center, candidate);
                if (distance > splashRadius) continue;

                float falloff = splashRadius <= 0f
                    ? 0f
                    : Math.Clamp(1f - (1f - splashFalloffMin) * (distance / splashRadius), 0f, 1f);

                bool isSelf = candidate.Id == ownerId;
                bool isAlly = !isSelf && candidate.Team == team;

                if (!isAlly && splashDamage > 0f)
                {
                    float damage = splashDamage * falloff * (isSelf ? selfDamageMultiplier : 1f);
                    if (damage > 0f)
                    {
                        float applied = ApplyDamage(owner, candidate, damage);
                        if (applied > 0f) anyDamage = true;
                    }

                    if (!isSelf && slowAmount > 0f && slowDuration > 0f && candidate.IsAlive)
                    {
                        candidate.ApplyEffect(new StatusEffect(
                            StatusEffectKind.Slow,
                            slowAmount,
                            slowDuration,
                            sourceId));
                        RecordCrowdControl(ownerId, candidate.Id, StatusEffectKind.Slow);
                    }
                }

                if (knockback > 0f)
                {
                    Vec3 away = new Vec3(
                        candidate.Position.X - center.X,
                        0f,
                        candidate.Position.Z - center.Z);
                    away = away.SqrMagnitude < 0.0001f
                        ? Flatten(owner?.AimDirection ?? new Vec3(0f, 0f, 1f))
                        : away.Normalized;

                    float knockbackFactor = isSelf ? 1f : isAlly ? GrenadeRules.AllyKnockbackFactor : 1f;
                    float knockbackScale = isSelf ? 1f : falloff;
                    float upward = isSelf
                        ? knockback * 3.0f
                        : knockback * 1.6f * knockbackFactor * knockbackScale;

                    candidate.ApplyKnockback(away * (knockback * knockbackFactor * knockbackScale), upward);
                }
            }

            Explosion?.Invoke(new ExplosionEvent(
                projectileId, sourceId, ownerId, center.X, center.Y, center.Z,
                splashRadius, directHitId, anyDamage));
        }

        // ------------------------------------------------------------------
        // Pickups (GDD 02 §3.3)
        // ------------------------------------------------------------------

        private void TickPickups()
        {
            for (int i = 0; i < _pickups.Count; i++)
            {
                PickupState pickup = _pickups[i];
                if (!pickup.IsAvailable)
                {
                    pickup.RespawnRemaining = MathF.Max(0f, pickup.RespawnRemaining - TickSeconds);
                    if (pickup.RespawnRemaining <= 0.0005f)
                    {
                        pickup.RespawnRemaining = 0f;
                        pickup.IsAvailable = true;
                        pickup.LockRemaining = pickup.LockSeconds;
                        PickupRespawned?.Invoke(new PickupRespawnedEvent(
                            pickup.Id, pickup.Kind, pickup.Position.X, pickup.Position.Y, pickup.Position.Z));
                    }

                    continue;
                }

                if (pickup.LockRemaining > 0f)
                {
                    pickup.LockRemaining = MathF.Max(0f, pickup.LockRemaining - TickSeconds);
                    if (pickup.LockRemaining <= 0.0005f) pickup.LockRemaining = 0f;
                }
            }

            for (int i = 0; i < _pickups.Count; i++)
            {
                PickupState pickup = _pickups[i];
                if (!pickup.CanCollect) continue;

                for (int c = 0; c < _combatants.Count; c++)
                {
                    CombatantState combatant = _combatants[c];
                    if (!combatant.IsAlive || !InPickupRange(combatant, pickup)) continue;
                    if (!ApplyPickup(pickup, combatant)) continue;

                    pickup.IsAvailable = false;
                    pickup.LockRemaining = 0f;
                    pickup.RespawnRemaining = pickup.RespawnSeconds;
                    PickupCollected?.Invoke(new PickupCollectedEvent(
                        pickup.Id, pickup.Kind, combatant.Id,
                        pickup.Position.X, pickup.Position.Y, pickup.Position.Z));
                    break;
                }
            }
        }

        private static bool InPickupRange(CombatantState combatant, PickupState pickup)
        {
            float dx = combatant.Position.X - pickup.Position.X;
            float dz = combatant.Position.Z - pickup.Position.Z;
            float dy = MathF.Abs(combatant.Position.Y - pickup.Position.Y);
            return dx * dx + dz * dz <= pickup.Radius * pickup.Radius && dy <= 1.8f;
        }

        private static bool ApplyPickup(PickupState pickup, CombatantState combatant)
        {
            switch (pickup.Kind)
            {
                case PickupKind.Ammo:
                {
                    bool useful = combatant.PrimaryWeapon.Ammo < combatant.PrimaryWeapon.MagazineSize
                                  || combatant.PrimaryWeapon.IsReloading
                                  || combatant.Sidearm.Ammo < combatant.Sidearm.MagazineSize
                                  || combatant.Sidearm.IsReloading
                                  || combatant.Grenades < GrenadeRules.MaxGrenades;
                    if (!useful) return false;

                    combatant.PrimaryWeapon.RefillMagazine();
                    combatant.Sidearm.RefillMagazine();
                    combatant.RefillGrenade();
                    return true;
                }

                case PickupKind.Health:
                    if (combatant.Health.CurrentHealth >= combatant.Health.MaxHealth) return false;
                    return combatant.Heal(PickupState.HealthRestore) > 0f;

                case PickupKind.Fuel:
                    if (combatant.Jetpack.Fuel >= combatant.Jetpack.Capacity) return false;
                    combatant.RestoreFuel(PickupState.FuelRestore);
                    return true;

                default:
                    return false;
            }
        }

        // ------------------------------------------------------------------
        // Geometry helpers for new combat entities
        // ------------------------------------------------------------------

        /// <summary>Terrain / solid support height under a point for thrown objects.</summary>
        private float GroundHeightAt(float x, float z, float referenceY)
        {
            if (_world is null) return 0f;
            float terrain = _world.HeightAt(x, z);
            float support = _world.SupportHeightAt(x, z, referenceY, 0f);
            return MathF.Max(terrain, support);
        }

        /// <summary>
        /// Distance from a point to the combatant's vertical capsule, measured
        /// horizontally with the vertical gap outside [feet, head] only. This
        /// keeps ground-level blast radii honest regardless of blast height.
        /// </summary>
        private static float DistanceToBody(Vec3 point, CombatantState combatant)
        {
            float dx = point.X - combatant.Position.X;
            float dz = point.Z - combatant.Position.Z;
            float feet = combatant.Position.Y;
            float head = feet + WorldGrid.CombatantHeight;
            float dy = point.Y < feet ? feet - point.Y : point.Y > head ? point.Y - head : 0f;
            return MathF.Sqrt(dx * dx + dz * dz + dy * dy);
        }

        private static bool HitsCombatantCapsule(Vec3 point, CombatantState combatant, float radius)
        {
            float feet = combatant.Position.Y;
            if (point.Y < feet - 0.2f || point.Y > feet + WorldGrid.CombatantHeight + 0.2f) return false;
            float dx = point.X - combatant.Position.X;
            float dz = point.Z - combatant.Position.Z;
            return dx * dx + dz * dz <= radius * radius;
        }

        /// <summary>
        /// Single damage path for weapons and abilities: applies mitigation,
        /// records events, feeds ultimate charge, and resolves kills.
        /// </summary>
        private float ApplyDamage(CombatantState? attacker, CombatantState victim, float amount)
        {
            if (amount <= 0f) return 0f;

            bool wasAlive = victim.IsAlive;
            float applied = victim.ApplyDamage(amount);
            if (applied <= 0f) return 0f;

            float now = ElapsedSeconds;
            if (attacker is not null && attacker.Id != victim.Id)
            {
                attacker.AddDamageDealt(applied);
                attacker.AddUltimateCharge(applied * 0.5f);
                RecordDamageContribution(attacker.Id, victim.Id, applied, now);
            }

            Damaged?.Invoke(new DamageEvent(attacker?.Id ?? -1, victim.Id, applied, victim.Health.CurrentHealth));

            if (wasAlive && !victim.IsAlive)
            {
                if (attacker is not null && attacker.Id != victim.Id)
                {
                    AwardAssists(victim, attacker.Id, now);
                    ClearLedger(victim.Id);
                    HandleKill(attacker, victim);
                }
                else if (attacker is not null)
                {
                    // Self-damage from the victim's own explosive or cook-off:
                    // a death with no score for either team (GDD 02 §2.8).
                    AwardAssists(victim, victim.Id, now);
                    ClearLedger(victim.Id);
                    HandleSelfKill(victim);
                }
                else
                {
                    HandleHazardDeath(victim, now);
                }
            }

            return applied;
        }

        /// <summary>
        /// Records damage dealt by <paramref name="attackerId"/> to
        /// <paramref name="victimId"/> for the 5 s kill-credit and assist window.
        /// </summary>
        private void RecordDamageContribution(int attackerId, int victimId, float amount, float now)
        {
            if (attackerId < 0 || attackerId == victimId || amount <= 0f) return;

            if (!_damageLedger.TryGetValue(victimId, out List<DamageContribution>? list))
            {
                list = new List<DamageContribution>();
                _damageLedger[victimId] = list;
            }

            for (int i = 0; i < list.Count; i++)
            {
                DamageContribution entry = list[i];
                if (entry.AttackerId != attackerId) continue;

                if (now - entry.LastTime > AttributionWindowSeconds + AttributionTimeEpsilon)
                {
                    entry.Damage = 0f;
                    entry.CrowdControl = false;
                }

                entry.Damage += amount;
                entry.LastTime = now;
                return;
            }

            list.Add(new DamageContribution
            {
                AttackerId = attackerId,
                Damage = amount,
                LastTime = now
            });
        }

        /// <summary>True when the status counts as crowd control for assists.</summary>
        public static bool IsCrowdControl(StatusEffectKind kind)
        {
            return kind == StatusEffectKind.Slow
                || kind == StatusEffectKind.Stun
                || kind == StatusEffectKind.Root
                || kind == StatusEffectKind.Silence
                || kind == StatusEffectKind.Blind;
        }

        /// <summary>Records a crowd-control effect for the assist window.</summary>
        private void RecordCrowdControl(int attackerId, int victimId, StatusEffectKind kind)
        {
            if (attackerId < 0 || attackerId == victimId) return;
            if (!IsCrowdControl(kind)) return;

            CombatantState? victim = Find(victimId);
            CombatantState? attacker = Find(attackerId);
            if (victim is null || attacker is null || victim.Team == attacker.Team) return;

            float now = ElapsedSeconds;
            if (!_damageLedger.TryGetValue(victimId, out List<DamageContribution>? list))
            {
                list = new List<DamageContribution>();
                _damageLedger[victimId] = list;
            }

            for (int i = 0; i < list.Count; i++)
            {
                DamageContribution entry = list[i];
                if (entry.AttackerId != attackerId) continue;

                if (now - entry.LastTime > AttributionWindowSeconds + AttributionTimeEpsilon)
                {
                    entry.Damage = 0f;
                    entry.CrowdControl = false;
                }

                entry.CrowdControl = true;
                entry.LastTime = now;
                return;
            }

            list.Add(new DamageContribution
            {
                AttackerId = attackerId,
                Damage = 0f,
                LastTime = now,
                CrowdControl = true
            });
        }

        private CombatantState? FindLastDamager(int victimId, float now)
        {
            if (!_damageLedger.TryGetValue(victimId, out List<DamageContribution>? list)) return null;

            CombatantState? best = null;
            float bestTime = -1f;
            for (int i = 0; i < list.Count; i++)
            {
                DamageContribution entry = list[i];
                if (entry.Damage <= 0f) continue;
                if (now - entry.LastTime > AttributionWindowSeconds + AttributionTimeEpsilon) continue;
                if (entry.LastTime <= bestTime) continue;

                CombatantState? candidate = Find(entry.AttackerId);
                if (candidate is null || candidate.Team == Find(victimId)?.Team) continue;

                bestTime = entry.LastTime;
                best = candidate;
            }

            return best;
        }

        private void AwardAssists(CombatantState victim, int killerId, float now)
        {
            if (!_damageLedger.TryGetValue(victim.Id, out List<DamageContribution>? list)) return;

            float threshold = victim.Health.MaxHealth * AssistDamageFraction;
            for (int i = 0; i < list.Count; i++)
            {
                DamageContribution entry = list[i];
                if (entry.AttackerId == victim.Id || entry.AttackerId == killerId) continue;
                if (now - entry.LastTime > AttributionWindowSeconds + AttributionTimeEpsilon) continue;
                if (entry.Damage < threshold && !entry.CrowdControl) continue;

                CombatantState? helper = Find(entry.AttackerId);
                if (helper is null || helper.Team == victim.Team) continue;

                helper.RegisterAssist();
                Match.RegisterAssist(helper.Team);
            }
        }

        private void ClearLedger(int victimId) => _damageLedger.Remove(victimId);

        /// <summary>Death without a direct attacker; credits the last damager in the window.</summary>
        private void HandleUnattributedDeath(CombatantState victim)
        {
            float now = ElapsedSeconds;
            CombatantState? credited = FindLastDamager(victim.Id, now);
            if (credited is not null)
            {
                AwardAssists(victim, credited.Id, now);
                ClearLedger(victim.Id);
                HandleHazardKill(credited, victim);
                return;
            }

            AwardAssists(victim, -1, now);
            ClearLedger(victim.Id);
            HandleEnvironmentalDeath(victim);
        }

        private void HandleHazardDeath(CombatantState victim, float now)
        {
            CombatantState? credited = FindLastDamager(victim.Id, now);
            if (credited is not null)
            {
                AwardAssists(victim, credited.Id, now);
                ClearLedger(victim.Id);
                HandleHazardKill(credited, victim);
                return;
            }

            AwardAssists(victim, -1, now);
            ClearLedger(victim.Id);
            HandleEnvironmentalDeath(victim);
        }

        /// <summary>A hazard finished a victim who was damaged within 5 s: the damager gets the kill.</summary>
        private void HandleHazardKill(CombatantState credited, CombatantState victim)
        {
            credited.RegisterKill();
            victim.RegisterDeath();
            Match.RegisterKill(credited.Team);
            Killed?.Invoke(new KillEvent(credited.Id, victim.Id, credited.Team, environmental: true));
        }

        /// <summary>Self-kill: counts as a death, no score for either team in TDM.</summary>
        private void HandleSelfKill(CombatantState victim)
        {
            victim.RegisterDeath();
            Killed?.Invoke(new KillEvent(victim.Id, victim.Id, victim.Team, environmental: true));
        }

        private void TryCastAbility(CombatantState caster, AbilitySlot slot)
        {
            AbilityState? state = caster.Abilities.Get(slot);
            if (state is null) return;

            AbilitySpec spec = state.Spec;

            void Fail(AbilityCastFailure reason)
                => AbilityCastFailed?.Invoke(new AbilityCastFailedEvent(caster.Id, spec.Id, (int)slot, reason));

            if (spec.IsUltimate && !caster.UltimateReady)
            {
                Fail(AbilityCastFailure.UltimateNotCharged);
                return;
            }

            if (!state.IsReady)
            {
                Fail(AbilityCastFailure.Cooldown);
                return;
            }

            if (spec.RequiresAirborne && caster.IsGrounded)
            {
                Fail(AbilityCastFailure.RequiresAirborne);
                return;
            }

            CombatantState? target = SelectAbilityTarget(caster, spec);
            if (spec.TargetType == AbilityTargetType.Enemy && target is null)
            {
                Fail(AbilityCastFailure.NoTarget);
                return;
            }

            if (spec.TargetType == AbilityTargetType.Ally && target is null)
            {
                Fail(AbilityCastFailure.NoTarget);
                return;
            }

            float distance = target is null ? 0f : Vec3.Distance(caster.Position, target.Position);
            bool targetValid = spec.TargetType switch
            {
                AbilityTargetType.Enemy => target is not null && !target.IsProtected,
                AbilityTargetType.Ally => target is not null,
                _ => true
            };

            var context = new AbilityCastContext(
                distance,
                hasLineOfSight: true,
                isSilenced: caster.Statuses.Has(StatusEffectKind.Silence),
                isStunned: caster.Statuses.IsStunned,
                targetValid: targetValid);

            AbilityCastResult result = AbilityValidator.Validate(context, MathF.Max(spec.Range, 0.001f));
            if (result != AbilityCastResult.Allowed)
            {
                Fail(result switch
                {
                    AbilityCastResult.Stunned => AbilityCastFailure.Stunned,
                    AbilityCastResult.Silenced => AbilityCastFailure.Silenced,
                    AbilityCastResult.OutOfRange => AbilityCastFailure.OutOfRange,
                    AbilityCastResult.NoLineOfSight => AbilityCastFailure.NoLineOfSight,
                    _ => AbilityCastFailure.InvalidTarget
                });
                return;
            }

            if (!state.TryUse())
            {
                Fail(AbilityCastFailure.Cooldown);
                return;
            }

            if (spec.IsUltimate && !caster.TryConsumeUltimate())
            {
                state.Refund();
                Fail(AbilityCastFailure.UltimateNotCharged);
                return;
            }

            if (spec.CreatesZone)
            {
                SpawnZone(caster, spec, target);
            }
            else
            {
                ApplyAbilityEffects(caster, spec, target);
            }

            AbilityCast?.Invoke(new AbilityCastEvent(
                caster.Id,
                spec.Id,
                (int)slot,
                target?.Id ?? -1,
                spec.IsUltimate));
        }

        private CombatantState? SelectAbilityTarget(CombatantState caster, AbilitySpec spec)
        {
            if (spec.TargetType is AbilityTargetType.Self or AbilityTargetType.Area) return null;

            bool wantsAlly = spec.TargetType == AbilityTargetType.Ally;
            CombatantState? best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < _combatants.Count; i++)
            {
                CombatantState candidate = _combatants[i];
                if (!candidate.IsAlive) continue;

                bool sameTeam = candidate.Team == caster.Team;
                if (wantsAlly != sameTeam) continue;
                if (candidate.Id == caster.Id) continue;
                if (!wantsAlly && candidate.IsProtected) continue;

                float distance = Vec3.Distance(caster.Position, candidate.Position);
                if (distance > spec.Range || distance >= bestDistance) continue;

                bestDistance = distance;
                best = candidate;
            }

            return best;
        }

        private void SpawnZone(CombatantState caster, AbilitySpec spec, CombatantState? primary)
        {
            Vec3 center = primary?.Position ?? caster.Position;
            var zone = new ZoneState(
                _nextZoneId++,
                caster,
                spec,
                center,
                spec.DurationSeconds,
                spec.ZonePulseSeconds);

            _zones.Add(zone);

            // The cast itself is the first pulse so the zone is immediately useful.
            PulseZone(zone);
            zone.PulseCount = 1;
        }

        private void TickZones()
        {
            for (int i = _zones.Count - 1; i >= 0; i--)
            {
                ZoneState zone = _zones[i];
                int pulses = zone.Tick(TickSeconds);
                CombatantState? owner = Find(zone.OwnerId);

                for (int pulse = 0; pulse < pulses; pulse++)
                {
                    PulseZone(zone, owner);
                }

                if (zone.Expired)
                {
                    _zones.RemoveAt(i);
                }
            }
        }

        private void PulseZone(ZoneState zone, CombatantState? owner = null)
        {
            owner ??= Find(zone.OwnerId);

            for (int i = 0; i < zone.Effects.Count; i++)
            {
                AbilityEffect effect = zone.Effects[i];
                switch (effect.Target)
                {
                    case AbilityEffectTarget.Self:
                        if (owner is not null && owner.IsAlive) ApplyZoneEffect(zone, owner, owner, effect);
                        break;

                    case AbilityEffectTarget.AreaEnemies:
                        ApplyZoneArea(zone, owner, effect, allies: false);
                        break;

                    case AbilityEffectTarget.AreaAllies:
                        ApplyZoneArea(zone, owner, effect, allies: true);
                        break;

                    case AbilityEffectTarget.Primary:
                        // Zones have no single primary target; treat it as an enemy area.
                        ApplyZoneArea(zone, owner, effect, allies: false);
                        break;
                }
            }
        }

        private void ApplyZoneArea(
            ZoneState zone,
            CombatantState? owner,
            in AbilityEffect effect,
            bool allies)
        {
            for (int i = 0; i < _combatants.Count; i++)
            {
                CombatantState candidate = _combatants[i];
                if (!candidate.IsAlive) continue;
                if (allies != (candidate.Team == zone.Team)) continue;

                if (zone.Radius > 0f && Vec3.Distance(candidate.Position, zone.Center) > zone.Radius)
                {
                    continue;
                }

                ApplyZoneEffect(zone, owner, candidate, effect);
            }
        }

        private void ApplyZoneEffect(
            ZoneState zone,
            CombatantState? owner,
            CombatantState target,
            in AbilityEffect effect)
        {
            switch (effect.Kind)
            {
                case AbilityEffectKind.Damage:
                    ApplyDamage(owner, target, effect.Amount);
                    break;

                case AbilityEffectKind.Heal:
                    target.Heal(effect.Amount);
                    break;

                case AbilityEffectKind.Shield:
                {
                    float duration = effect.DurationSeconds > 0f
                        ? effect.DurationSeconds
                        : MathF.Max(zone.RemainingSeconds, 1f);
                    target.AddShield(effect.Amount, duration);
                    break;
                }

                case AbilityEffectKind.Knockback:
                {
                    Vec3 away = Flatten(target.Position - zone.Center);
                    target.ApplyDisplacement(away * effect.Amount);
                    break;
                }

                case AbilityEffectKind.Cleanse:
                    target.CleanseStatuses();
                    break;

                case AbilityEffectKind.ApplyStatus:
                    target.ApplyEffect(new StatusEffect(
                        effect.StatusKind,
                        effect.Amount,
                        effect.DurationSeconds,
                        zone.SourceAbilityId));
                    RecordCrowdControl(owner?.Id ?? zone.OwnerId, target.Id, effect.StatusKind);
                    break;

                case AbilityEffectKind.RestoreFuel:
                    target.RestoreFuel(effect.Amount);
                    break;

                case AbilityEffectKind.UltimateCharge:
                    target.AddUltimateCharge(effect.Amount);
                    break;

                case AbilityEffectKind.Dash:
                    // Dash effects are movement and only make sense for the caster.
                    if (owner is not null && target.Id == owner.Id)
                    {
                        target.ApplyDisplacement(Flatten(target.AimDirection) * effect.Amount);
                    }
                    break;
            }
        }

        private void ApplyAbilityEffects(CombatantState caster, AbilitySpec spec, CombatantState? primary)
        {
            // Area membership is decided once, before any effect runs. A
            // knockback in an earlier effect must not push later effects
            // (stun, burn, ...) out of their own area.
            List<CombatantState>? areaEnemies = null;
            List<CombatantState>? areaAllies = null;

            for (int i = 0; i < spec.Effects.Count; i++)
            {
                AbilityEffect effect = spec.Effects[i];
                switch (effect.Target)
                {
                    case AbilityEffectTarget.Self:
                        ApplyAbilityEffect(caster, caster, spec, effect);
                        break;

                    case AbilityEffectTarget.Primary:
                        if (primary is not null) ApplyAbilityEffect(caster, primary, spec, effect);
                        break;

                    case AbilityEffectTarget.AreaEnemies:
                        areaEnemies ??= CollectAreaTargets(caster, spec, primary, allies: false);
                        ApplyToArea(caster, spec, areaEnemies, effect);
                        break;

                    case AbilityEffectTarget.AreaAllies:
                        areaAllies ??= CollectAreaTargets(caster, spec, primary, allies: true);
                        ApplyToArea(caster, spec, areaAllies, effect);
                        break;
                }
            }
        }

        private List<CombatantState> CollectAreaTargets(
            CombatantState caster,
            AbilitySpec spec,
            CombatantState? primary,
            bool allies)
        {
            Vec3 center = primary?.Position ?? caster.Position;
            var targets = new List<CombatantState>();

            for (int i = 0; i < _combatants.Count; i++)
            {
                CombatantState candidate = _combatants[i];
                if (!candidate.IsAlive) continue;
                if (allies != (candidate.Team == caster.Team)) continue;

                if (spec.Radius > 0f && Vec3.Distance(candidate.Position, center) > spec.Radius)
                {
                    continue;
                }

                targets.Add(candidate);
            }

            return targets;
        }

        private void ApplyToArea(
            CombatantState caster,
            AbilitySpec spec,
            List<CombatantState> targets,
            in AbilityEffect effect)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                if (!targets[i].IsAlive) continue;
                ApplyAbilityEffect(caster, targets[i], spec, effect);
            }
        }

        private void ApplyAbilityEffect(
            CombatantState caster,
            CombatantState target,
            AbilitySpec spec,
            in AbilityEffect effect)
        {
            switch (effect.Kind)
            {
                case AbilityEffectKind.Damage:
                    ApplyDamage(caster, target, effect.Amount);
                    break;

                case AbilityEffectKind.Heal:
                    target.Heal(effect.Amount);
                    break;

                case AbilityEffectKind.Shield:
                {
                    float shieldDuration = effect.DurationSeconds > 0f
                        ? effect.DurationSeconds
                        : MathF.Max(spec.DurationSeconds, 8f);
                    target.AddShield(effect.Amount, shieldDuration);
                    break;
                }

                case AbilityEffectKind.Dash:
                    Vec3 dashDirection = Flatten(caster.AimDirection);
                    caster.ApplyDisplacement(dashDirection * effect.Amount);
                    break;

                case AbilityEffectKind.Knockback:
                    Vec3 away = Flatten(target.Position - caster.Position);
                    target.ApplyDisplacement(away * effect.Amount);
                    break;

                case AbilityEffectKind.Cleanse:
                    target.CleanseStatuses();
                    break;

                case AbilityEffectKind.ApplyStatus:
                    target.ApplyEffect(new StatusEffect(
                        effect.StatusKind,
                        effect.Amount,
                        effect.DurationSeconds,
                        spec.Id));
                    if (target.Team != caster.Team) RecordCrowdControl(caster.Id, target.Id, effect.StatusKind);
                    break;

                case AbilityEffectKind.RestoreFuel:
                    target.RestoreFuel(effect.Amount);
                    break;

                case AbilityEffectKind.UltimateCharge:
                    target.AddUltimateCharge(effect.Amount);
                    break;
            }
        }

        private static Vec3 Flatten(Vec3 direction)
        {
            var flat = new Vec3(direction.X, 0f, direction.Z);
            return flat.SqrMagnitude < 0.000001f ? new Vec3(0f, 0f, 1f) : flat.Normalized;
        }

        private void HandleKill(CombatantState killer, CombatantState victim)
        {
            killer.RegisterKill();
            victim.RegisterDeath();
            Match.RegisterKill(killer.Team);
            Killed?.Invoke(new KillEvent(killer.Id, victim.Id, killer.Team, environmental: false));
        }

        private void HandleEnvironmentalDeath(CombatantState victim)
        {
            victim.RegisterDeath();
            Match.RegisterEnvironmentalKill(victim.Team);
            int creditedTeam = Match.IsFreeForAll
                ? -1
                : victim.Team == TdmMatch.TeamA ? TdmMatch.TeamB : TdmMatch.TeamA;
            Killed?.Invoke(new KillEvent(-1, victim.Id, creditedTeam, environmental: true));
        }

        private void RespawnCombatant(CombatantState combatant)
        {
            combatant.Respawn(combatant.SpawnPoint, SpawnProtectionSeconds);
            Respawned?.Invoke(new RespawnEvent(
                combatant.Id,
                combatant.Position.X,
                combatant.Position.Y,
                combatant.Position.Z));
        }

        private static InputCommand? FindInput(IReadOnlyList<InputCommand> inputs, int combatantId)
        {
            for (int i = 0; i < inputs.Count; i++)
            {
                if (inputs[i].CombatantId == combatantId) return inputs[i];
            }

            return null;
        }

        private void ShuffleActionOrder()
        {
            _order.Clear();
            for (int i = 0; i < _combatants.Count; i++) _order.Add(i);

            for (int i = _order.Count - 1; i > 0; i--)
            {
                int j = _random.Next(i + 1);
                (_order[i], _order[j]) = (_order[j], _order[i]);
            }
        }

        private static Vec3 RotateAim(Vec3 direction, float yawOffset, float pitchOffset)
        {
            float yaw = MathF.Atan2(direction.X, direction.Z);
            float pitch = MathF.Asin(Math.Clamp(direction.Y, -1f, 1f));
            float newYaw = yaw + yawOffset;
            float newPitch = Math.Clamp(pitch + pitchOffset, -1.5533f, 1.5533f);
            float cosPitch = MathF.Cos(newPitch);
            return new Vec3(MathF.Sin(newYaw) * cosPitch, MathF.Sin(newPitch), MathF.Cos(newYaw) * cosPitch);
        }

        private static int Quantize(float value) => (int)MathF.Round(value * 1000f);

        private static void Mix(ref uint hash, int value)
        {
            unchecked
            {
                hash ^= (uint)value;
                hash *= 16777619u;
            }
        }
    }
}
