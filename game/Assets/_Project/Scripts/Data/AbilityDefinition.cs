using UnityEngine;

namespace ChaosDoom.Data
{
    /// <summary>
    /// Data-driven ability. The server applies <see cref="ServerEffectId"/>; the
    /// client plays the presentation and predicts wind-up only. Cooldowns and
    /// charges are validated server-side by <c>CooldownState</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Chaos Doom/Ability", fileName = "Ability")]
    public sealed class AbilityDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string contentId = "ability.rook.bulwark_bash";
        public string displayName = "Bulwark Bash";
        public AbilitySlot slot = AbilitySlot.Ability1;
        [TextArea(2, 5)] public string description;

        [Header("Casting")]
        public CastType castType = CastType.Instant;
        [Min(0.1f)] public float cooldownSeconds = 8f;
        [Range(1, 3)] public int maxCharges = 1;
        [Min(0f)] public float range = 3.5f;
        [Min(0f)] public float radius;
        [Min(0f)] public float durationSeconds;
        public bool createsZone;
        [Min(0.1f)] public float zonePulseSeconds = 1f;

        [Header("Effect")]
        [Min(0f)] public float damage;
        [Min(0f)] public float knockback;
        [Range(0f, 1f)] public float slowPercent;
        [Range(0f, 10f)] public float stunSeconds;
        [Min(0f)] public float barrierHealth;
        [Min(0f)] public float healAmount;

        [Header("Ultimate")]
        [Min(0)] public int ultimateChargeCost = 200;
        public bool requiresLineOfSight = true;

        [Header("Server")]
        [Tooltip("Identifier the server uses to resolve the pure C# effect. Must exist in the server ability registry.")]
        public string serverEffectId = "effect.rook.bulwark_bash";

        public bool IsUltimate => slot == AbilitySlot.Ultimate;
    }

    public enum AbilitySlot
    {
        Passive,
        Ability1,
        Ability2,
        Ultimate
    }

    public enum CastType
    {
        Instant,
        Projectile,
        GroundTarget,
        AllyTarget,
        Cone,
        AirDive,
        Channel,
        Toggle
    }
}
