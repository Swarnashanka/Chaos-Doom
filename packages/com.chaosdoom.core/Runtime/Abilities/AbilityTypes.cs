#nullable enable
using System;
using System.Collections.Generic;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Abilities
{
    /// <summary>Which input action a hero ability is bound to.</summary>
    public enum AbilitySlot
    {
        Ability1 = 0,
        Ability2 = 1,
        Ultimate = 2
    }

    /// <summary>How an ability is delivered. Mirrors the data schema in docs/10.</summary>
    public enum AbilityCastType
    {
        Instant = 0,
        Projectile = 1,
        GroundTarget = 2,
        AllyTarget = 3,
        Cone = 4,
        AirDive = 5,
        Channel = 6,
        Toggle = 7
    }

    /// <summary>What the caster must point at for the ability to resolve.</summary>
    public enum AbilityTargetType
    {
        Self = 0,
        Enemy = 1,
        Ally = 2,
        Area = 3
    }

    /// <summary>Which combatants an individual effect lands on.</summary>
    public enum AbilityEffectTarget
    {
        /// <summary>The caster.</summary>
        Self = 0,

        /// <summary>The primary target selected by <see cref="AbilityTargetType"/>.</summary>
        Primary = 1,

        /// <summary>Every living enemy inside the ability radius.</summary>
        AreaEnemies = 2,

        /// <summary>Every living ally inside the ability radius.</summary>
        AreaAllies = 3
    }

    /// <summary>Primitive effects the server can apply. Abilities compose these.</summary>
    public enum AbilityEffectKind
    {
        Damage = 0,
        Heal = 1,
        Shield = 2,
        Dash = 3,
        Knockback = 4,
        Cleanse = 5,
        ApplyStatus = 6,
        RestoreFuel = 7,
        UltimateCharge = 8
    }

    /// <summary>
    /// One primitive effect. Amount is interpreted per kind: damage/heal/shield
    /// points, dash/knockback meters, fuel points, or ultimate charge points.
    /// </summary>
    public readonly struct AbilityEffect
    {
        public AbilityEffectKind Kind { get; }
        public AbilityEffectTarget Target { get; }
        public float Amount { get; }
        public float DurationSeconds { get; }
        public StatusEffectKind StatusKind { get; }

        public AbilityEffect(
            AbilityEffectKind kind,
            float amount,
            AbilityEffectTarget target = AbilityEffectTarget.Primary,
            float durationSeconds = 0f,
            StatusEffectKind statusKind = StatusEffectKind.Slow)
        {
            if (!Enum.IsDefined(typeof(AbilityEffectKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            if (!Enum.IsDefined(typeof(AbilityEffectTarget), target))
            {
                throw new ArgumentOutOfRangeException(nameof(target));
            }

            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "must be finite and >= 0");
            }

            if (float.IsNaN(durationSeconds) || durationSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            }

            if (kind == AbilityEffectKind.ApplyStatus)
            {
                if (!Enum.IsDefined(typeof(StatusEffectKind), statusKind))
                {
                    throw new ArgumentOutOfRangeException(nameof(statusKind));
                }

                if (durationSeconds <= 0f)
                {
                    throw new ArgumentOutOfRangeException(nameof(durationSeconds), "status effects need a duration");
                }

                // Reuse the status constructor so magnitude rules stay in one place.
                _ = new StatusEffect(statusKind, amount, durationSeconds);
            }

            Kind = kind;
            Target = target;
            Amount = amount;
            DurationSeconds = durationSeconds;
            StatusKind = statusKind;
        }

        public static AbilityEffect Damage(float amount, AbilityEffectTarget target = AbilityEffectTarget.Primary)
            => new AbilityEffect(AbilityEffectKind.Damage, amount, target);

        public static AbilityEffect Heal(float amount, AbilityEffectTarget target = AbilityEffectTarget.Primary)
            => new AbilityEffect(AbilityEffectKind.Heal, amount, target);

        public static AbilityEffect Shield(float amount, AbilityEffectTarget target = AbilityEffectTarget.Primary)
            => new AbilityEffect(AbilityEffectKind.Shield, amount, target);

        public static AbilityEffect Dash(float distance)
            => new AbilityEffect(AbilityEffectKind.Dash, distance, AbilityEffectTarget.Self);

        public static AbilityEffect Knockback(float distance, AbilityEffectTarget target = AbilityEffectTarget.Primary)
            => new AbilityEffect(AbilityEffectKind.Knockback, distance, target);

        public static AbilityEffect Cleanse(AbilityEffectTarget target = AbilityEffectTarget.Self)
            => new AbilityEffect(AbilityEffectKind.Cleanse, 0f, target);

        public static AbilityEffect ApplyStatus(
            StatusEffectKind kind,
            float magnitude,
            float durationSeconds,
            AbilityEffectTarget target = AbilityEffectTarget.Primary)
            => new AbilityEffect(AbilityEffectKind.ApplyStatus, magnitude, target, durationSeconds, kind);

        public static AbilityEffect RestoreFuel(float amount, AbilityEffectTarget target = AbilityEffectTarget.Self)
            => new AbilityEffect(AbilityEffectKind.RestoreFuel, amount, target);

        public static AbilityEffect UltimateCharge(float amount, AbilityEffectTarget target = AbilityEffectTarget.Self)
            => new AbilityEffect(AbilityEffectKind.UltimateCharge, amount, target);
    }

    /// <summary>
    /// Runtime ability definition used by the authoritative server. This is the
    /// engine-independent twin of the Unity <c>AbilityDefinition</c> asset: the
    /// asset supplies these values, this object enforces them.
    /// </summary>
    public sealed class AbilitySpec
    {
        public string Id { get; }
        public string DisplayName { get; }
        public AbilitySlot Slot { get; }
        public AbilityCastType CastType { get; }
        public AbilityTargetType TargetType { get; }

        public float CooldownSeconds { get; }
        public int MaxCharges { get; }
        public float Range { get; }
        public float Radius { get; }
        public float DurationSeconds { get; }
        public float UltimateCost { get; }

        public bool RequiresLineOfSight { get; }
        public bool RequiresAirborne { get; }
        public bool CreatesZone { get; }
        public float ZonePulseSeconds { get; }
        public bool IsUltimate => Slot == AbilitySlot.Ultimate && UltimateCost > 0f;

        private readonly AbilityEffect[] _effects;

        public IReadOnlyList<AbilityEffect> Effects => _effects;

        public AbilitySpec(
            string id,
            string displayName,
            AbilitySlot slot,
            AbilityCastType castType,
            float cooldownSeconds,
            float range,
            AbilityTargetType targetType,
            IReadOnlyList<AbilityEffect> effects,
            int maxCharges = 1,
            float radius = 0f,
            float durationSeconds = 0f,
            float ultimateCost = 0f,
            bool requiresLineOfSight = true,
            bool requiresAirborne = false,
            bool createsZone = false,
            float zonePulseSeconds = 1f)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("ability ID is required", nameof(id));
            if (!Enum.IsDefined(typeof(AbilitySlot), slot)) throw new ArgumentOutOfRangeException(nameof(slot));
            if (!Enum.IsDefined(typeof(AbilityCastType), castType)) throw new ArgumentOutOfRangeException(nameof(castType));
            if (!Enum.IsDefined(typeof(AbilityTargetType), targetType)) throw new ArgumentOutOfRangeException(nameof(targetType));
            if (cooldownSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(cooldownSeconds));
            if (maxCharges < 1) throw new ArgumentOutOfRangeException(nameof(maxCharges));
            if (range < 0f) throw new ArgumentOutOfRangeException(nameof(range));
            if (radius < 0f) throw new ArgumentOutOfRangeException(nameof(radius));
            if (durationSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            if (ultimateCost < 0f) throw new ArgumentOutOfRangeException(nameof(ultimateCost));
            if (zonePulseSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(zonePulseSeconds));
            if (createsZone && durationSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(durationSeconds), "a zone needs a positive duration");
            }
            if (slot == AbilitySlot.Ultimate && ultimateCost <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(ultimateCost), "ultimate abilities need a charge cost");
            }

            if (slot != AbilitySlot.Ultimate && ultimateCost > 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(ultimateCost), "only ultimates may cost charge");
            }

            if (effects is null) throw new ArgumentNullException(nameof(effects));
            if (effects.Count == 0) throw new ArgumentException("ability needs at least one effect", nameof(effects));

            _effects = new AbilityEffect[effects.Count];
            for (int i = 0; i < effects.Count; i++) _effects[i] = effects[i];

            Id = id;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName;
            Slot = slot;
            CastType = castType;
            TargetType = targetType;
            CooldownSeconds = cooldownSeconds;
            MaxCharges = maxCharges;
            Range = range;
            Radius = radius;
            DurationSeconds = durationSeconds;
            UltimateCost = ultimateCost;
            RequiresLineOfSight = requiresLineOfSight;
            RequiresAirborne = requiresAirborne;
            CreatesZone = createsZone;
            ZonePulseSeconds = zonePulseSeconds;
        }
    }
}
