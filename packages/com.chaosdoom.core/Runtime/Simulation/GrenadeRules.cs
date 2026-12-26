#nullable enable
using System;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>Selectable grenade types (GDD 02 §5.3).</summary>
    public enum GrenadeKind
    {
        Frag = 0,
        Flash = 1,
        Sticky = 2
    }

    /// <summary>
    /// Design constants for the three grenade types: fuse, cooldown, charged
    /// throw range, and detonation numbers. Kept in one place so the simulation,
    /// bots, HUD and tests cannot drift from `docs/02_Combat_Weapons.md` §5.3.
    /// </summary>
    public static class GrenadeRules
    {
        /// <summary>One grenade is equipped at a time; ammo pickups refill it.</summary>
        public const int MaxGrenades = 1;

        /// <summary>Hold time for a full-power throw (20 m). Tapping throws 8 m.</summary>
        public const float FullChargeSeconds = 0.7f;

        public const float MinThrowRange = 8f;
        public const float MaxThrowRange = 20f;

        public const float FragFuseSeconds = 2.0f;
        public const float FlashFuseSeconds = 1.2f;
        public const float StickyFuseSeconds = 1.5f;

        public const float FragCooldownSeconds = 18f;
        public const float FlashCooldownSeconds = 20f;
        public const float StickyCooldownSeconds = 20f;

        public const float FragSplashDamage = 85f;
        public const float FragSplashRadius = 5f;
        public const float FragKnockback = 3.5f;

        public const float FlashRadius = 6f;
        public const float FlashConeHalfAngleDegrees = 60f;
        public const float FlashBlindSeconds = 1.8f;

        public const float StickySplashDamage = 65f;
        public const float StickySplashRadius = 3.5f;
        public const float StickyKnockback = 2.0f;
        public const float StickySlowAmount = 0.15f;
        public const float StickySlowDurationSeconds = 2.0f;

        /// <summary>Splash damage keeps at least this fraction at the blast edge.</summary>
        public const float SplashFalloffMin = 0.25f;

        /// <summary>Explosives deal 40% damage to their own owner (GDD 02 §2.7).</summary>
        public const float SelfDamageMultiplier = 0.4f;

        /// <summary>Friendly fire is off, but allies still take half knockback.</summary>
        public const float AllyKnockbackFactor = 0.5f;

        /// <summary>Gravity used for thrown-grenade arcs (matches the combatant default).</summary>
        public const float ThrowGravity = 22f;

        public static float FuseSeconds(GrenadeKind kind) => kind switch
        {
            GrenadeKind.Flash => FlashFuseSeconds,
            GrenadeKind.Sticky => StickyFuseSeconds,
            _ => FragFuseSeconds
        };

        public static float CooldownSeconds(GrenadeKind kind) => kind switch
        {
            GrenadeKind.Flash => FlashCooldownSeconds,
            GrenadeKind.Sticky => StickyCooldownSeconds,
            _ => FragCooldownSeconds
        };

        public static string ContentId(GrenadeKind kind) => kind switch
        {
            GrenadeKind.Flash => "grenade.flash",
            GrenadeKind.Sticky => "grenade.sticky",
            _ => "grenade.frag"
        };

        public static string DisplayName(GrenadeKind kind) => kind switch
        {
            GrenadeKind.Flash => "Flash",
            GrenadeKind.Sticky => "Sticky",
            _ => "Frag"
        };

        /// <summary>Maps a charged throw time (0..1) to a landing distance in metres.</summary>
        public static float ThrowRange(float chargeFraction)
        {
            float t = Math.Clamp(chargeFraction, 0f, 1f);
            return MinThrowRange + (MaxThrowRange - MinThrowRange) * t;
        }
    }
}
