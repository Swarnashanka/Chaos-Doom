#nullable enable
using System;

namespace ChaosDoom.Core.Security
{
    /// <summary>
    /// Deterministic server-side sanity checks. These reject implausible input;
    /// they are not a substitute for full simulation and should log, never crash.
    /// </summary>
    public static class ServerValidation
    {
        public const float DefaultMovementTolerance = 1.25f;
        public const float DefaultFireRateTolerance = 1.05f;
        public const float DefaultRangeToleranceMeters = 1f;
        public const float DefaultCooldownTolerance = 0.98f;

        /// <summary>Rejects movement faster than the hero could possibly move in one tick.</summary>
        public static bool IsMovementAllowed(
            float distanceMoved,
            float maxSpeedMetersPerSecond,
            float tickSeconds,
            float tolerance = DefaultMovementTolerance)
        {
            if (distanceMoved < 0f) throw new ArgumentOutOfRangeException(nameof(distanceMoved));
            if (maxSpeedMetersPerSecond < 0f) throw new ArgumentOutOfRangeException(nameof(maxSpeedMetersPerSecond));
            if (tickSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(tickSeconds));
            if (tolerance < 1f) throw new ArgumentOutOfRangeException(nameof(tolerance));

            float maxDistance = maxSpeedMetersPerSecond * tickSeconds * tolerance;
            return distanceMoved <= maxDistance + 1e-4f;
        }

        /// <summary>Rejects fire intervals shorter than the weapon's maximum rate.</summary>
        public static bool IsFireRateAllowed(
            float secondsSincePreviousShot,
            float roundsPerMinute,
            float rateTolerance = DefaultFireRateTolerance)
        {
            if (secondsSincePreviousShot < 0f) throw new ArgumentOutOfRangeException(nameof(secondsSincePreviousShot));
            if (roundsPerMinute <= 0f) throw new ArgumentOutOfRangeException(nameof(roundsPerMinute));
            if (rateTolerance < 1f) throw new ArgumentOutOfRangeException(nameof(rateTolerance));

            float minimumInterval = (60f / roundsPerMinute) / rateTolerance;
            return secondsSincePreviousShot >= minimumInterval - 1e-4f;
        }

        /// <summary>Rejects hits beyond the weapon's maximum range plus a small tolerance.</summary>
        public static bool IsRangeAllowed(
            float distanceToTarget,
            float maxRangeMeters,
            float toleranceMeters = DefaultRangeToleranceMeters)
        {
            if (distanceToTarget < 0f) throw new ArgumentOutOfRangeException(nameof(distanceToTarget));
            if (maxRangeMeters < 0f) throw new ArgumentOutOfRangeException(nameof(maxRangeMeters));
            if (toleranceMeters < 0f) throw new ArgumentOutOfRangeException(nameof(toleranceMeters));

            return distanceToTarget <= maxRangeMeters + toleranceMeters;
        }

        /// <summary>Rejects a cast that arrives meaningfully before its cooldown elapsed.</summary>
        public static bool IsCooldownElapsed(
            float secondsSinceLastCast,
            float cooldownSeconds,
            float tolerance = DefaultCooldownTolerance)
        {
            if (secondsSinceLastCast < 0f) throw new ArgumentOutOfRangeException(nameof(secondsSinceLastCast));
            if (cooldownSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(cooldownSeconds));
            if (tolerance < 0f || tolerance > 1f) throw new ArgumentOutOfRangeException(nameof(tolerance));

            return secondsSinceLastCast >= cooldownSeconds * tolerance;
        }

        /// <summary>Clamps an incoming damage value to the maximum the weapon or ability can produce.</summary>
        public static float ClampDamage(float damage, float maxPossibleDamage)
        {
            if (damage < 0f) throw new ArgumentOutOfRangeException(nameof(damage));
            if (maxPossibleDamage < 0f) throw new ArgumentOutOfRangeException(nameof(maxPossibleDamage));
            return damage > maxPossibleDamage ? maxPossibleDamage : damage;
        }
    }
}
