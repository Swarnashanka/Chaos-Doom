#nullable enable
using System;
using ChaosDoom.Core.Numerics;

namespace ChaosDoom.Core.Combat
{
    /// <summary>
    /// Canonical combat formulas. The server calls these directly; the client
    /// uses the same code for prediction and for displayed estimates.
    /// </summary>
    public static class CombatMath
    {
        /// <summary>Number of shots needed to remove the given hit points.</summary>
        public static int ShotsToKill(float hitPoints, float damagePerShot)
        {
            if (hitPoints <= 0f) return 0;
            if (damagePerShot <= 0f) return int.MaxValue;
            return (int)MathF.Ceiling(hitPoints / damagePerShot);
        }

        /// <summary>
        /// Time from the first shot to the killing shot.
        /// Formula: (shots - 1) * (60 / RPM) + firstShotDelay.
        /// </summary>
        public static float TimeToKill(
            float hitPoints,
            float damagePerShot,
            float roundsPerMinute,
            float firstShotDelaySeconds = 0f)
        {
            int shots = ShotsToKill(hitPoints, damagePerShot);
            if (shots == 0) return 0f;
            if (shots == 1) return firstShotDelaySeconds;
            if (roundsPerMinute <= 0f) return float.PositiveInfinity;

            float shotInterval = 60f / roundsPerMinute;
            return (shots - 1) * shotInterval + firstShotDelaySeconds;
        }

        /// <summary>
        /// Full damage inside the optimal range, then a linear falloff to
        /// <paramref name="minimumMultiplier"/> at max range.
        /// </summary>
        public static float RangeFalloff(
            float baseDamage,
            float distance,
            float optimalRange,
            float maxRange,
            float minimumMultiplier)
        {
            if (baseDamage < 0f) throw new ArgumentOutOfRangeException(nameof(baseDamage));
            if (distance < 0f) throw new ArgumentOutOfRangeException(nameof(distance));
            if (maximumMultiplierInvalid(minimumMultiplier))
            {
                throw new ArgumentOutOfRangeException(nameof(minimumMultiplier), "must be between 0 and 1");
            }

            if (maxRange <= optimalRange) return baseDamage;

            if (distance <= optimalRange) return baseDamage;
            if (distance >= maxRange) return baseDamage * minimumMultiplier;

            float t = (distance - optimalRange) / (maxRange - optimalRange);
            return baseDamage * GameMath.Lerp(1f, minimumMultiplier, t);
        }

        /// <summary>Applies a headshot multiplier, clamped by an optional hard cap.</summary>
        public static float HeadshotDamage(float baseDamage, float multiplier)
        {
            if (baseDamage < 0f) throw new ArgumentOutOfRangeException(nameof(baseDamage));
            if (multiplier < 1f) throw new ArgumentOutOfRangeException(nameof(multiplier), "must be >= 1");
            return baseDamage * multiplier;
        }

        /// <summary>
        /// Radial explosion damage with a guaranteed minimum inside the blast.
        /// Returns 0 at or beyond the radius.
        /// </summary>
        public static float ExplosionDamage(
            float maxDamage,
            float distance,
            float coreRadius,
            float radius,
            float minimumDamagePercent,
            float falloffExponent = 1.1f)
        {
            if (maxDamage < 0f) throw new ArgumentOutOfRangeException(nameof(maxDamage));
            if (distance < 0f) throw new ArgumentOutOfRangeException(nameof(distance));
            if (coreRadius < 0f) throw new ArgumentOutOfRangeException(nameof(coreRadius));
            if (radius <= coreRadius) return distance < radius ? maxDamage : 0f;
            if (falloffExponent <= 0f) throw new ArgumentOutOfRangeException(nameof(falloffExponent));

            float minimumPercent = GameMath.Clamp01(minimumDamagePercent);
            if (distance >= radius) return 0f;
            if (distance <= coreRadius) return maxDamage;

            float normalized = (distance - coreRadius) / (radius - coreRadius);
            float falloff = MathF.Pow(1f - normalized, falloffExponent);
            return maxDamage * MathF.Max(minimumPercent, falloff);
        }

        /// <summary>
        /// Delta-v applied to a physics body by an explosion.
        /// Formula: min(cap, impulse * falloff * sqrt(referenceMass / mass)).
        /// </summary>
        public static float ExplosionImpulse(
            float impulse,
            float distance,
            float coreRadius,
            float radius,
            float objectMass,
            float falloffExponent = 1.2f,
            float maxDeltaVelocity = 18f,
            float referenceMass = 80f)
        {
            if (impulse < 0f) throw new ArgumentOutOfRangeException(nameof(impulse));
            if (objectMass <= 0f) throw new ArgumentOutOfRangeException(nameof(objectMass));
            if (distance < 0f) throw new ArgumentOutOfRangeException(nameof(distance));
            if (radius <= coreRadius) return distance < radius ? impulse : 0f;
            if (distance >= radius) return 0f;

            float normalized = GameMath.Clamp01((distance - coreRadius) / (radius - coreRadius));
            float falloff = MathF.Pow(1f - normalized, falloffExponent);
            float massFactor = MathF.Sqrt(referenceMass / MathF.Max(10f, objectMass));
            return MathF.Min(maxDeltaVelocity, impulse * falloff * massFactor);
        }

        /// <summary>Applies a 0..1 damage-resistance value (0.25 means -25% damage).</summary>
        public static float ApplyResistance(float damage, float resistance)
        {
            if (damage < 0f) throw new ArgumentOutOfRangeException(nameof(damage));
            if (resistance < 0f || resistance > 0.95f)
            {
                throw new ArgumentOutOfRangeException(nameof(resistance), "must be between 0 and 0.95");
            }

            return damage * (1f - resistance);
        }

        /// <summary>Friendly-fire and self-damage scaling.</summary>
        public static float ScaleDamage(float damage, float multiplier)
        {
            if (damage < 0f) throw new ArgumentOutOfRangeException(nameof(damage));
            if (multiplier < 0f || multiplier > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(multiplier), "must be between 0 and 1");
            }

            return damage * multiplier;
        }

        private static bool maximumMultiplierInvalid(float value) => value < 0f || value > 1f;
    }
}
