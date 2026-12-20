#nullable enable
using System;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Combat;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Movement;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// Server-side state for one player or bot. Holds position, health, jetpack,
    /// weapon, status effects, and score. Movement is intentionally arcade and
    /// deterministic: identical inputs produce identical outputs on every host.
    /// </summary>
    public sealed class CombatantState
    {
        public int Id { get; }
        public int Team { get; }
        public string HeroId { get; }
        public string Name { get; set; }
        public HeroRole Role { get; }

        public float BaseSpeed { get; }
        public float DamageResistance { get; }
        public float UltimateCost { get; }

        public Vec3 SpawnPoint { get; set; }
        public Vec3 Position { get; private set; }
        public Vec3 Velocity { get; private set; }
        public float YawDegrees { get; private set; }
        public float PitchDegrees { get; private set; }

        /// <summary>
        /// Optional solid-surface grid owned by the match. When present,
        /// containers and pillars block movement and can be stood on; when
        /// null the original flat-plane arcade movement is used.
        /// </summary>
        internal WorldGrid? World { get; set; }

        /// <summary>Radius of the combatant capsule used against the world grid.</summary>
        public const float BodyRadius = 0.45f;

        /// <summary>Ledge height a grounded combatant walks up without jumping.</summary>
        public const float StepHeight = 0.45f;

        /// <summary>Vertical extent of the capsule against solid boxes and ceilings.</summary>
        public const float BodyHeight = WorldGrid.CombatantHeight;

        public HealthState Health { get; }
        public JetpackState Jetpack { get; }
        public StatusEffectSet Statuses { get; } = new();

        /// <summary>The equipped primary firearm (12-weapon catalog).</summary>
        public WeaponState PrimaryWeapon { get; }

        /// <summary>The universal M1 Tap pistol (GDD 02 §5.1).</summary>
        public WeaponState Sidearm { get; }

        /// <summary>Which firearm is currently raised. Melee is always available.</summary>
        public WeaponSlot ActiveWeaponSlot { get; private set; } = WeaponSlot.Primary;

        /// <summary>The raised firearm. All shooting and reload logic uses this.</summary>
        public WeaponState Weapon => ActiveWeaponSlot == WeaponSlot.Primary ? PrimaryWeapon : Sidearm;

        public AbilityLoadout Abilities { get; }

        /// <summary>Weapon-swap raise time (GDD 01: 0.45 s).</summary>
        public const float SwapSeconds = 0.45f;

        /// <summary>Combo window after a light melee hit before the chain resets.</summary>
        public const float MeleeComboWindowSeconds = 0.7f;

        /// <summary>Remaining raise time after a swap. Shooting and melee are locked.</summary>
        public float SwapRemaining { get; private set; }

        /// <summary>Remaining cooldown before the next Rift Fist attack.</summary>
        public float MeleeCooldownRemaining { get; private set; }

        /// <summary>1-based step of the last light attack (0 = chain idle).</summary>
        public int MeleeComboStep { get; private set; }

        /// <summary>Remaining time to chain the next light attack.</summary>
        public float MeleeComboWindowRemaining { get; private set; }

        /// <summary>Monotonic swing counter so snapshots can detect remote melee animations.</summary>
        public int MeleeAttackCount { get; private set; }

        public bool IsSwapping => SwapRemaining > 0f;
        public bool CanMelee => IsAlive && SwapRemaining <= 0f && MeleeCooldownRemaining <= 0f && Statuses.CanMove;

        public bool IsGrounded { get; private set; } = true;
        public bool IsAlive => Health.IsAlive;
        public bool IsProtected => ProtectionRemaining > 0f;
        public float ProtectionRemaining { get; private set; }
        public float RespawnRemaining { get; private set; }

        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        public int Assists { get; private set; }
        public float DamageDealt { get; private set; }

        public float UltimateCharge { get; private set; }
        public bool UltimateReady => UltimateCharge >= UltimateCost;
        public float NormalizedUltimate => UltimateCost <= 0f ? 1f : Math.Clamp(UltimateCharge / UltimateCost, 0f, 1f);

        /// <summary>
        /// Ability-granted shield that sits on top of the hero's baseline shield
        /// cap. Absorbs damage before health, is capped, and expires so repeated
        /// casts cannot stack into permanent invulnerability.
        /// </summary>
        public const float MaxOvershield = 150f;
        public float Overshield { get; private set; }
        public float OvershieldRemaining { get; private set; }
        public float TotalShield => Health.CurrentShield + Overshield;

        public float Gravity { get; }
        public float JumpVelocity { get; }
        public float JetpackAcceleration { get; }
        public float MaxFallSpeed { get; }

        public Vec3 AimDirection => Vec3.FromYawPitch(YawDegrees, PitchDegrees);

        // Rising-edge tracker so a held swap key only toggles once per press.
        private bool _swapHeld;

        public CombatantState(
            int id,
            int team,
            string heroId,
            string name,
            HeroRole role,
            float maxHealth,
            float baseSpeed,
            WeaponState weapon,
            Vec3 spawnPoint,
            float damageResistance = 0f,
            float ultimateCost = 200f,
            float gravity = 22f,
            float jumpVelocity = 7.5f,
            float jetpackAcceleration = 45f,
            float maxFallSpeed = 30f,
            AbilityLoadout? abilities = null,
            float maxShield = 0f,
            WeaponState? sidearm = null)
        {
            if (id < 0) throw new ArgumentOutOfRangeException(nameof(id));
            if (team < 0) throw new ArgumentOutOfRangeException(nameof(team));
            if (string.IsNullOrWhiteSpace(heroId)) throw new ArgumentException("hero ID is required", nameof(heroId));
            if (baseSpeed <= 0f) throw new ArgumentOutOfRangeException(nameof(baseSpeed));
            if (damageResistance < 0f || damageResistance > 0.95f)
            {
                throw new ArgumentOutOfRangeException(nameof(damageResistance), "must be between 0 and 0.95");
            }

            if (abilities?.Ultimate is not null) ultimateCost = abilities.Ultimate.Spec.UltimateCost;
            if (ultimateCost <= 0f) throw new ArgumentOutOfRangeException(nameof(ultimateCost));
            if (gravity <= 0f) throw new ArgumentOutOfRangeException(nameof(gravity));
            if (jumpVelocity < 0f) throw new ArgumentOutOfRangeException(nameof(jumpVelocity));
            if (jetpackAcceleration < 0f) throw new ArgumentOutOfRangeException(nameof(jetpackAcceleration));
            if (maxFallSpeed <= 0f) throw new ArgumentOutOfRangeException(nameof(maxFallSpeed));

            Id = id;
            Team = team;
            HeroId = heroId;
            Name = name ?? heroId;
            Role = role;
            BaseSpeed = baseSpeed;
            PrimaryWeapon = weapon ?? throw new ArgumentNullException(nameof(weapon));
            Sidearm = sidearm ?? WeaponDefaults.M1Tap();
            SpawnPoint = spawnPoint;
            DamageResistance = damageResistance;
            UltimateCost = ultimateCost;
            Gravity = gravity;
            JumpVelocity = jumpVelocity;
            JetpackAcceleration = jetpackAcceleration;
            MaxFallSpeed = maxFallSpeed;

            Health = new HealthState(maxHealth, maxShield);
            Jetpack = new JetpackState();
            Abilities = abilities ?? new AbilityLoadout();
            Position = spawnPoint;
        }

        /// <summary>Advances one simulation tick from a single input command.</summary>
        public void Tick(float deltaTime, in InputCommand input)
        {
            if (deltaTime < 0f) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (deltaTime == 0f) return;

            if (ProtectionRemaining > 0f) ProtectionRemaining = MathF.Max(0f, ProtectionRemaining - deltaTime);

            if (!IsAlive)
            {
                if (RespawnRemaining > 0f) RespawnRemaining = MathF.Max(0f, RespawnRemaining - deltaTime);
                return;
            }

            YawDegrees = input.YawDegrees;
            PitchDegrees = input.PitchDegrees;

            Statuses.Tick(deltaTime);
            if (OvershieldRemaining > 0f)
            {
                OvershieldRemaining = MathF.Max(0f, OvershieldRemaining - deltaTime);
                if (OvershieldRemaining <= 0f) Overshield = 0f;
            }

            Weapon.Tick(deltaTime);
            Abilities.Tick(deltaTime);

            if (SwapRemaining > 0f) SwapRemaining = MathF.Max(0f, SwapRemaining - deltaTime);
            if (MeleeCooldownRemaining > 0f) MeleeCooldownRemaining = MathF.Max(0f, MeleeCooldownRemaining - deltaTime);
            if (MeleeComboWindowRemaining > 0f)
            {
                MeleeComboWindowRemaining = MathF.Max(0f, MeleeComboWindowRemaining - deltaTime);
                if (MeleeComboWindowRemaining <= 0f) MeleeComboStep = 0;
            }

            bool swapPressed = input.Swap && !_swapHeld;
            _swapHeld = input.Swap;
            if (swapPressed) TrySwapWeapon();

            if (input.Reload && !IsSwapping) Weapon.StartReload();

            ApplyRateEffects(deltaTime);
            if (!IsAlive) return;

            UpdateMovement(deltaTime, input);
        }

        /// <summary>
        /// Applies incoming damage after status multipliers and hero resistance.
        /// Protection is a match rule and is enforced by the simulation.
        /// </summary>
        public float ApplyDamage(float amount)
        {
            if (amount < 0f) throw new ArgumentOutOfRangeException(nameof(amount));
            if (!IsAlive || amount == 0f) return 0f;

            float scaled = amount * Statuses.IncomingDamageMultiplier;
            scaled = CombatMath.ApplyResistance(scaled, DamageResistance);

            if (Overshield > 0f)
            {
                float absorbed = MathF.Min(Overshield, scaled);
                Overshield -= absorbed;
                scaled -= absorbed;
            }

            float applied = Health.ApplyDamage(scaled);

            if (applied > 0f) AddUltimateCharge(applied * 0.5f);
            return applied;
        }

        public void AddUltimateCharge(float amount)
        {
            if (amount < 0f) throw new ArgumentOutOfRangeException(nameof(amount));
            UltimateCharge = Math.Clamp(UltimateCharge + amount, 0f, UltimateCost);
        }

        public bool TryConsumeUltimate()
        {
            if (!UltimateReady) return false;
            UltimateCharge = 0f;
            return true;
        }

        /// <summary>
        /// Toggles between the primary and the sidearm. The outgoing weapon's
        /// reload is canceled and both weapons are locked for the raise time.
        /// </summary>
        public bool TrySwapWeapon()
        {
            if (!IsAlive || SwapRemaining > 0f) return false;

            Weapon.CancelReload();
            ActiveWeaponSlot = ActiveWeaponSlot == WeaponSlot.Primary ? WeaponSlot.Sidearm : WeaponSlot.Primary;
            SwapRemaining = SwapSeconds;
            return true;
        }

        /// <summary>
        /// Starts the next Rift Fist light attack and returns its 1-based combo
        /// step (0 when the fighter cannot attack). Cooldowns and the combo
        /// window follow GDD 02 §5.2: 0.35 s / 0.35 s / 0.6 s, chain within
        /// 0.7 s, then the chain resets.
        /// </summary>
        internal int BeginMelee()
        {
            if (!CanMelee) return 0;

            MeleeAttackCount++;
            int step = MeleeComboWindowRemaining > 0f ? Math.Min(3, MeleeComboStep + 1) : 1;
            MeleeComboStep = step == 3 ? 0 : step;
            MeleeComboWindowRemaining = step == 3 ? 0f : MeleeComboWindowSeconds;
            MeleeCooldownRemaining = step == 3 ? 0.6f : 0.35f;
            return step;
        }

        public void ApplyEffect(in StatusEffect effect) => Statuses.Apply(effect);

        /// <summary>Restores health, capped at max. Returns the amount actually healed.</summary>
        public float Heal(float amount) => Health.Heal(amount * Statuses.HealingMultiplier);

        /// <summary>
        /// Adds shield up to the hero's baseline cap, then overflow becomes a
        /// capped, expiring overshield so ability barriers are never silently
        /// wasted on heroes without a native shield pool.
        /// </summary>
        public void AddShield(float amount, float durationSeconds = 8f)
        {
            if (amount <= 0f) return;

            float before = Health.CurrentShield;
            Health.AddShield(amount);
            float absorbed = Health.CurrentShield - before;
            float overflow = amount - absorbed;

            if (overflow > 0f)
            {
                Overshield = MathF.Min(MaxOvershield, Overshield + overflow);
                float duration = durationSeconds > 0f ? durationSeconds : 8f;
                OvershieldRemaining = MathF.Max(OvershieldRemaining, duration);
            }
        }

        public void RestoreFuel(float amount) => Jetpack.Refill(amount);

        /// <summary>Removes movement and damage debuffs, keeping buffs.</summary>
        public int CleanseStatuses() => Statuses.Cleanse();

        /// <summary>
        /// Moves the combatant by a fixed displacement. Used by dashes and
        /// knockback; keeps the combatant on the ground plane rather than letting
        /// an ability push them below the map.
        /// </summary>
        internal void ApplyDisplacement(Vec3 delta)
        {
            if (!IsAlive) return;

            if (World is null)
            {
                Position += delta;
                if (Position.Y < 0f) Position = new Vec3(Position.X, 0f, Position.Z);
                return;
            }

            float feetY = Position.Y;
            float x = Position.X;
            float z = Position.Z;
            float step = IsGrounded ? StepHeight : StepHeight * 0.45f;
            float maxStep = feetY + step;
            float targetX = x + delta.X;
            float targetZ = z + delta.Z;

            if (!World.IsBlocked(targetX, targetZ, BodyRadius, feetY, maxStep, BodyHeight))
            {
                x = targetX;
                z = targetZ;
            }
            else
            {
                float slideX = targetX;
                float slideZ = z;
                if (!World.IsBlocked(slideX, slideZ, BodyRadius, feetY, maxStep, BodyHeight))
                {
                    x = slideX;
                    z = slideZ;
                }
                else
                {
                    slideX = x;
                    slideZ = targetZ;
                    if (!World.IsBlocked(slideX, slideZ, BodyRadius, feetY, maxStep, BodyHeight))
                    {
                        x = slideX;
                        z = slideZ;
                    }
                }
            }

            Position = new Vec3(x, feetY, z);
        }

        /// <summary>Records a kill and returns the victim to the respawn queue.</summary>
        internal void RegisterKill()
        {
            Kills++;
            AddUltimateCharge(20f);
        }

        internal void RegisterDeath()
        {
            Deaths++;
            RespawnRemaining = 4f;
            PrimaryWeapon.Reset();
            Sidearm.Reset();
            ActiveWeaponSlot = WeaponSlot.Primary;
            SwapRemaining = 0f;
            MeleeCooldownRemaining = 0f;
            MeleeComboStep = 0;
            MeleeComboWindowRemaining = 0f;
            _swapHeld = false;
            Statuses.Clear();
            Overshield = 0f;
            OvershieldRemaining = 0f;
        }

        internal void RegisterAssist() => Assists++;

        internal void AddDamageDealt(float amount)
        {
            if (amount > 0f) DamageDealt += amount;
        }

        /// <summary>Full reset at a spawn point. Used for match start and respawn.</summary>
        public void Respawn(Vec3 spawnPoint, float protectionSeconds = 2f)
        {
            if (protectionSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(protectionSeconds));

            SpawnPoint = spawnPoint;
            Position = spawnPoint;
            Velocity = Vec3.Zero;
            IsGrounded = true;
            Health.Reset();
            Jetpack.Reset();
            PrimaryWeapon.Reset();
            Sidearm.Reset();
            ActiveWeaponSlot = WeaponSlot.Primary;
            SwapRemaining = 0f;
            MeleeCooldownRemaining = 0f;
            MeleeComboStep = 0;
            MeleeComboWindowRemaining = 0f;
            _swapHeld = false;
            Abilities.Reset();
            Statuses.Clear();
            Overshield = 0f;
            OvershieldRemaining = 0f;
            ProtectionRemaining = protectionSeconds;
            RespawnRemaining = 0f;
            UltimateCharge = 0f;
        }

        private void UpdateMovement(float deltaTime, in InputCommand input)
        {
            float yawRadians = YawDegrees * (MathF.PI / 180f);
            Vec3 forward = new Vec3(MathF.Sin(yawRadians), 0f, MathF.Cos(yawRadians));
            Vec3 right = new Vec3(MathF.Cos(yawRadians), 0f, -MathF.Sin(yawRadians));

            Vec3 wish = forward * input.MoveZ + right * input.MoveX;
            if (wish.SqrMagnitude > 1f) wish = wish.Normalized;

            float speed = BaseSpeed * Statuses.MovementMultiplier * Weapon.MoveSpeedMultiplier;
            float horizontalX = wish.X * speed;
            float horizontalZ = wish.Z * speed;

            bool groundedBeforeStep = IsGrounded;
            bool wantsThrust = input.Jetpack && Statuses.CanMove;
            bool thrusting = Jetpack.Tick(deltaTime, wantsThrust, groundedBeforeStep);

            float vertical = groundedBeforeStep && Velocity.Y <= 0f ? 0f : Velocity.Y;

            if (groundedBeforeStep && input.Jump && Statuses.CanMove)
            {
                vertical = JumpVelocity;
            }

            if (thrusting) vertical += JetpackAcceleration * deltaTime;
            vertical -= Gravity * deltaTime;

            if (vertical < -MaxFallSpeed) vertical = -MaxFallSpeed;

            if (World is null)
            {
                // Original flat-plane arena: the floor is always Y = 0.
                Position += new Vec3(horizontalX, vertical, horizontalZ) * deltaTime;

                if (Position.Y <= 0f)
                {
                    Position = new Vec3(Position.X, 0f, Position.Z);
                    if (vertical < 0f) vertical = 0f;
                    IsGrounded = true;
                }
                else
                {
                    IsGrounded = false;
                }

                Velocity = new Vec3(horizontalX, vertical, horizontalZ);
                return;
            }

            float feetY = Position.Y;
            float stepHeight = groundedBeforeStep ? StepHeight : StepHeight * 0.45f;
            float maxStep = feetY + stepHeight;

            float x = Position.X;
            float z = Position.Z;
            float targetX = x + horizontalX * deltaTime;
            float targetZ = z + horizontalZ * deltaTime;

            // Leaving the arena rectangle is allowed: the simulation drains
            // health while the combatant is out of bounds. Only solid geometry
            // blocks the move here.
            if (!World.IsBlocked(targetX, targetZ, BodyRadius, feetY, maxStep, BodyHeight))
            {
                x = targetX;
                z = targetZ;
            }
            else
            {
                // Slide along whichever axis is still free so a wall does not
                // stop all momentum and bots do not wedge on container corners.
                float slideX = targetX;
                float slideZ = z;
                if (!World.IsBlocked(slideX, slideZ, BodyRadius, feetY, maxStep, BodyHeight))
                {
                    x = slideX;
                    z = slideZ;
                }
                else
                {
                    slideX = x;
                    slideZ = targetZ;
                    if (!World.IsBlocked(slideX, slideZ, BodyRadius, feetY, maxStep, BodyHeight))
                    {
                        x = slideX;
                        z = slideZ;
                    }
                    else
                    {
                        horizontalX = 0f;
                        horizontalZ = 0f;
                    }
                }
            }

            float support = World.SupportHeightAt(x, z, feetY, stepHeight);
            bool supportReachable = support <= maxStep;
            float newY = feetY + vertical * deltaTime;

            if (vertical > 0f)
            {
                // Crane beams, catwalks and deck undersides are real ceilings:
                // jetpack thrust stops instead of passing through them.
                float ceiling = World.CeilingHeightAt(x, z, BodyRadius, feetY);
                if (newY + BodyHeight > ceiling)
                {
                    newY = MathF.Max(feetY, ceiling - BodyHeight);
                    vertical = 0f;
                }
            }

            if (!supportReachable)
            {
                // The cell is solid around the feet (only possible after a
                // teleport or a spawn inside geometry): stay put instead of
                // popping onto the roof.
                newY = feetY;
                if (vertical < 0f) vertical = 0f;
                IsGrounded = false;
            }
            else
            {
                float snapDown = groundedBeforeStep ? stepHeight : 0.02f;
                if (vertical <= 0f && support >= feetY - snapDown)
                {
                    // Standing still, stepping up a small ledge or ramp cell, or
                    // walking down a ramp step no taller than StepHeight stays
                    // glued to the ground instead of hopping into the air.
                    newY = support;
                    vertical = 0f;
                    IsGrounded = true;
                }
                else if (newY <= support)
                {
                    // Landing on the floor, a container roof, the pit floor or
                    // a catwalk/crane beam.
                    newY = support;
                    if (vertical < 0f) vertical = 0f;
                    IsGrounded = true;
                }
                else
                {
                    IsGrounded = false;
                }
            }

            Position = new Vec3(x, newY, z);
            Velocity = new Vec3(horizontalX, vertical, horizontalZ);
        }

        private void ApplyRateEffects(float deltaTime)
        {
            float burn = Statuses.TotalRate(StatusEffectKind.Burn);
            if (burn > 0f) ApplyDamage(burn * deltaTime);

            float regen = Statuses.TotalRate(StatusEffectKind.Regen);
            if (regen > 0f && IsAlive) Health.Heal(regen * deltaTime);
        }
    }
}
