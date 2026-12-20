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

        private readonly List<CombatantState> _combatants = new();
        private readonly List<ZoneState> _zones = new();
        private readonly List<int> _order = new();
        private readonly Random _random;
        private int _nextZoneId = 1;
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

        public MatchSimulation(
            int seed = 1,
            int scoreLimit = 30,
            float durationSeconds = 360f,
            float suddenDeathSeconds = 90f,
            float hitConeDegrees = 2.5f,
            float headshotChance = 0.1f)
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
            Match = new TdmMatch(scoreLimit, durationSeconds, suddenDeathSeconds);
            HitConeDegrees = hitConeDegrees;
            HeadshotChance = headshotChance;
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
                    HandleEnvironmentalDeath(combatant);
                }
                else if (combatant.IsAlive && _world is not null &&
                         _world.IsOutOfBounds(combatant.Position.X, combatant.Position.Z))
                {
                    // Leaving the arena drains health until the environmental
                    // death path records it and queues a respawn.
                    ApplyDamage(null, combatant, OutOfBoundsDamagePerSecond * TickSeconds);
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

            // 3. Tick persistent zones after casts, before shots.
            TickZones();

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
                    ResolveShot(attacker);
                }
            }

            // 4b. Melee attacks (Rift Fist). Always available regardless of the
            // raised firearm, but locked while swapping or on cooldown.
            for (int k = 0; k < _order.Count; k++)
            {
                CombatantState attacker = _combatants[_order[k]];
                if (!attacker.IsAlive) continue;

                InputCommand? input = FindInput(inputs, attacker.Id);
                if (input is null || !input.Value.Melee) continue;

                int step = attacker.BeginMelee();
                if (step > 0) ResolveMelee(attacker, step);
            }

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

                return hash;
            }
        }

        private void ResolveShot(CombatantState attacker)
        {
            WeaponState weapon = attacker.Weapon;
            float aimErrorRadians = weapon.SpreadDegrees * (MathF.PI / 180f);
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

            if (_random.NextDouble() < HeadshotChance)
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

            if (attacker is not null && attacker.Id != victim.Id)
            {
                attacker.AddDamageDealt(applied);
                attacker.AddUltimateCharge(applied * 0.5f);
            }

            Damaged?.Invoke(new DamageEvent(attacker?.Id ?? -1, victim.Id, applied, victim.Health.CurrentHealth));

            if (wasAlive && !victim.IsAlive)
            {
                if (attacker is not null && attacker.Id != victim.Id)
                {
                    HandleKill(attacker, victim);
                }
                else
                {
                    HandleEnvironmentalDeath(victim);
                }
            }

            return applied;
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
            Killed?.Invoke(new KillEvent(-1, victim.Id, victim.Team == TdmMatch.TeamA ? TdmMatch.TeamB : TdmMatch.TeamA, environmental: true));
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
