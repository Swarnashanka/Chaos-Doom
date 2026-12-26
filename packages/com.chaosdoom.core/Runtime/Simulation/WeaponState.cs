#nullable enable
using System;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// Authoritative weapon state: ammunition, reload, fire cadence, and the
    /// stats the hit resolver needs. Tuning values are constructor-injected so
    /// they can come from the content catalog or remote config.
    /// </summary>
    public sealed class WeaponState
    {
        public string WeaponId { get; }
        public string DisplayName { get; }

        public float Damage { get; }
        public int Pellets { get; }
        public float HeadshotMultiplier { get; }
        public float RangeOptimal { get; }
        public float RangeMax { get; }
        public float FalloffMin { get; }
        public float RoundsPerMinute { get; }
        public int MagazineSize { get; }
        public float ReloadSeconds { get; }
        public float SpreadDegrees { get; }
        public float MoveSpeedMultiplier { get; }

        /// <summary>Maximum splash damage at the centre of an explosion (0 = no explosion).</summary>
        public float SplashDamage { get; }

        /// <summary>Explosion radius in metres (0 = not an explosive weapon).</summary>
        public float SplashRadius { get; }

        /// <summary>Fraction of splash damage still dealt at the outer edge (25% per GDD 02 §2.7).</summary>
        public float SplashFalloffMin { get; }

        /// <summary>Fraction of direct + splash damage an explosive deals to its own owner.</summary>
        public float SelfDamageMultiplier { get; }

        /// <summary>Travel speed in m/s for explosive rounds (0 = resolves as a hitscan shot).</summary>
        public float ProjectileSpeed { get; }

        /// <summary>Surfaces an explosive round bounces off before detonating.</summary>
        public int BounceCount { get; }

        /// <summary>Base knockback impulse in metres applied by an explosion.</summary>
        public float Knockback { get; }

        public bool IsExplosive => SplashRadius > 0f;
        public bool IsProjectile => ProjectileSpeed > 0f;

        public int Ammo { get; private set; }
        public bool IsReloading { get; private set; }
        public float ReloadRemaining { get; private set; }
        public float FireCooldown { get; private set; }

        public bool IsMagazineEmpty => Ammo <= 0;
        public bool IsMagazineFull => Ammo >= MagazineSize;
        public bool CanFire => !IsReloading && FireCooldown <= 0f && Ammo > 0;
        public float ShotIntervalSeconds => RoundsPerMinute <= 0f ? float.PositiveInfinity : 60f / RoundsPerMinute;

        public WeaponState(
            string weaponId,
            string displayName,
            float damage,
            int pellets,
            float headshotMultiplier,
            float rangeOptimal,
            float rangeMax,
            float falloffMin,
            float roundsPerMinute,
            int magazineSize,
            float reloadSeconds,
            float spreadDegrees = 0f,
            float moveSpeedMultiplier = 1f,
            int startingAmmo = -1,
            float splashDamage = 0f,
            float splashRadius = 0f,
            float splashFalloffMin = 0.25f,
            float selfDamageMultiplier = 0.4f,
            float projectileSpeed = 0f,
            int bounceCount = 0,
            float knockback = 0f)
        {
            if (string.IsNullOrWhiteSpace(weaponId)) throw new ArgumentException("weapon ID is required", nameof(weaponId));
            if (damage < 0f) throw new ArgumentOutOfRangeException(nameof(damage));
            if (pellets < 1) throw new ArgumentOutOfRangeException(nameof(pellets));
            if (headshotMultiplier < 1f) throw new ArgumentOutOfRangeException(nameof(headshotMultiplier));
            if (rangeOptimal < 0f) throw new ArgumentOutOfRangeException(nameof(rangeOptimal));
            if (rangeMax <= rangeOptimal) throw new ArgumentOutOfRangeException(nameof(rangeMax), "must exceed optimal range");
            if (falloffMin < 0f || falloffMin > 1f) throw new ArgumentOutOfRangeException(nameof(falloffMin));
            if (roundsPerMinute <= 0f) throw new ArgumentOutOfRangeException(nameof(roundsPerMinute));
            if (magazineSize < 1) throw new ArgumentOutOfRangeException(nameof(magazineSize));
            if (reloadSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(reloadSeconds));
            if (spreadDegrees < 0f) throw new ArgumentOutOfRangeException(nameof(spreadDegrees));
            if (moveSpeedMultiplier <= 0f) throw new ArgumentOutOfRangeException(nameof(moveSpeedMultiplier));
            if (splashDamage < 0f) throw new ArgumentOutOfRangeException(nameof(splashDamage));
            if (splashRadius < 0f) throw new ArgumentOutOfRangeException(nameof(splashRadius));
            if (splashFalloffMin <= 0f || splashFalloffMin > 1f) throw new ArgumentOutOfRangeException(nameof(splashFalloffMin));
            if (selfDamageMultiplier < 0f || selfDamageMultiplier > 1f) throw new ArgumentOutOfRangeException(nameof(selfDamageMultiplier));
            if (projectileSpeed < 0f) throw new ArgumentOutOfRangeException(nameof(projectileSpeed));
            if (bounceCount < 0) throw new ArgumentOutOfRangeException(nameof(bounceCount));
            if (knockback < 0f) throw new ArgumentOutOfRangeException(nameof(knockback));

            WeaponId = weaponId;
            DisplayName = displayName ?? weaponId;
            Damage = damage;
            Pellets = pellets;
            HeadshotMultiplier = headshotMultiplier;
            RangeOptimal = rangeOptimal;
            RangeMax = rangeMax;
            FalloffMin = falloffMin;
            RoundsPerMinute = roundsPerMinute;
            MagazineSize = magazineSize;
            ReloadSeconds = reloadSeconds;
            SpreadDegrees = spreadDegrees;
            MoveSpeedMultiplier = moveSpeedMultiplier;
            SplashDamage = splashDamage;
            SplashRadius = splashRadius;
            SplashFalloffMin = splashFalloffMin;
            SelfDamageMultiplier = selfDamageMultiplier;
            ProjectileSpeed = projectileSpeed;
            BounceCount = bounceCount;
            Knockback = knockback;
            Ammo = startingAmmo < 0 ? magazineSize : Math.Min(startingAmmo, magazineSize);
        }

        /// <summary>
        /// Attempts one trigger pull. Returns false when empty, reloading, or
        /// still in cooldown. A successful pull consumes exactly one round.
        /// </summary>
        public bool TryFire()
        {
            if (!CanFire) return false;

            Ammo--;
            FireCooldown = ShotIntervalSeconds;

            if (Ammo <= 0) StartReload();
            return true;
        }

        public bool StartReload()
        {
            if (IsReloading || Ammo >= MagazineSize || ReloadSeconds <= 0f) return false;

            IsReloading = true;
            ReloadRemaining = ReloadSeconds;
            return true;
        }

        /// <summary>
        /// Stops a reload in progress without refilling. Used when the weapon is
        /// holstered so a swapped-away reload cannot finish off-screen.
        /// </summary>
        public void CancelReload()
        {
            IsReloading = false;
            ReloadRemaining = 0f;
        }

        /// <summary>
        /// Ammo pickup effect: refills the magazine immediately and cancels a
        /// reload in progress. Returns true when any ammo was actually restored.
        /// </summary>
        public bool RefillMagazine()
        {
            if (Ammo >= MagazineSize && !IsReloading) return false;

            Ammo = MagazineSize;
            IsReloading = false;
            ReloadRemaining = 0f;
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (deltaTime == 0f) return;

            if (FireCooldown > 0f) FireCooldown = MathF.Max(0f, FireCooldown - deltaTime);

            if (!IsReloading) return;

            ReloadRemaining -= deltaTime;
            if (ReloadRemaining > 0f) return;

            IsReloading = false;
            ReloadRemaining = 0f;
            Ammo = MagazineSize;
        }

        /// <summary>Full refill on respawn or a new match.</summary>
        public void Reset()
        {
            Ammo = MagazineSize;
            IsReloading = false;
            ReloadRemaining = 0f;
            FireCooldown = 0f;
        }
    }
}
