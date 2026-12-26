using ChaosDoom.Core.Content;
using UnityEngine;

namespace ChaosDoom.Data
{
    /// <summary>
    /// Authoring asset for a weapon. Damage math lives in <c>CombatMath</c> so
    /// the server applies exactly the same curve as the client preview.
    /// </summary>
    [CreateAssetMenu(menuName = "Chaos Doom/Weapon", fileName = "Weapon")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string contentId = "weapon.vk7_chatter";
        public string displayName = "VK-7 Chatter";
        public WeaponCategory category = WeaponCategory.Hitscan;

        [Header("Damage")]
        [Min(0f)] public float damage = 14f;
        [Range(1, 32)] public int pellets = 1;
        [Range(1f, 3f)] public float headshotMultiplier = 1.5f;
        [Range(0f, 1f)] public float falloffMin = 0.6f;

        [Header("Fire")]
        [Min(1f)] public float roundsPerMinute = 600f;
        [Min(1)] public int magazine = 30;
        [Min(0.1f)] public float reloadSeconds = 1.8f;
        [Min(0f)] public float projectileSpeed;

        [Header("Range")]
        [Min(0f)] public float rangeOptimal = 25f;
        [Min(0f)] public float rangeMax = 45f;

        [Header("Spread and Recoil")]
        [Min(0f)] public float spreadBase = 0.6f;
        [Min(0f)] public float spreadPerShot = 0.12f;
        [Min(0f)] public float spreadMax = 2.2f;
        [Min(0f)] public float spreadRecovery = 5f;
        [Min(0f)] public float recoilVertical = 0.45f;
        [Min(0f)] public float recoilHorizontal = 0.2f;
        [Range(0f, 1f)] public float adsSpreadMultiplier = 0.55f;
        [Range(0f, 1f)] public float adsMoveMultiplier = 0.75f;

        [Header("Handling")]
        [Range(0.1f, 1.5f)] public float moveSpeedMultiplier = 1f;

        [Header("Explosive")]
        [Min(0f)] public float splashRadius;
        [Min(0f)] public float splashCoreRadius = 0.5f;
        [Range(0f, 1f)] public float splashMinimumPercent = 0.2f;
        [Tooltip("Fraction of splash damage kept at the outer edge of the blast.")]
        [Range(0f, 1f)] public float splashFalloffMin = 0.25f;
        [Range(0f, 1f)] public float selfDamageMultiplier = 0.4f;
        [Tooltip("Surfaces the round bounces off before detonating (Lobber bombs).")]
        [Min(0)] public int bounceCount;
        [Tooltip("Explosion knockback impulse in metres.")]
        [Min(0f)] public float knockback;

        [Header("Mastery")]
        [Range(1, 20)] public int masteryLevels = 20;

        public bool IsExplosive => category == WeaponCategory.Explosive;

        /// <summary>Damage of one trigger pull if every pellet connects.</summary>
        public float DamagePerShot => damage * pellets;
    }
}
