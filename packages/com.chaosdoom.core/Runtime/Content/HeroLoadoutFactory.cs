#nullable enable
using System;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Content
{
    /// <summary>
    /// Turns catalog rows into live simulation state. The headless harness and the
    /// Unity bootstrap both call this, so the shipped JSON is the only source of
    /// hero, weapon, and ability stats.
    /// </summary>
    public static class HeroLoadoutFactory
    {
        /// <summary>
        /// Default weapon for a role. Assassins, marksmen and supports get their
        /// signature guns (Pocket Storm, Longlook and the Lobber zone-denial
        /// launcher); tanks and fighters alternate between the VK-7 rifle and a
        /// marksman pick so a mixed team still has range.
        /// </summary>
        public static string DefaultWeaponId(string role, int index)
        {
            return role switch
            {
                "Assassin" => "weapon.pocket_storm",
                "Marksman" => "weapon.longlook",
                "Support" => "weapon.lobber",
                _ => index % 3 == 2 ? "weapon.longlook" : "weapon.vk7_chatter"
            };
        }

        public static WeaponState BuildWeapon(WeaponCatalogData catalog, string role, int index)
        {
            if (catalog is null) throw new ArgumentNullException(nameof(catalog));

            string weaponId = DefaultWeaponId(role, index);
            WeaponEntryData dto = catalog.Find(weaponId)
                                  ?? throw new InvalidOperationException(
                                      $"Weapon '{weaponId}' not found in catalog.");

            return BuildWeapon(dto);
        }

        public static WeaponState BuildWeapon(WeaponEntryData dto)
        {
            if (dto is null) throw new ArgumentNullException(nameof(dto));

            float spread = dto.SpreadDegrees > 0f
                ? dto.SpreadDegrees
                : dto.Category switch
                {
                    "Hitscan" when dto.Pellets > 1 => 6.0f,
                    "Hitscan" when dto.Rpm >= 700f => 5.5f,
                    "Hitscan" when dto.Rpm <= 200f => 1.2f,
                    _ => 4.5f
                };
            float moveSpeed = MoveSpeedMultiplier(dto);

            return new WeaponState(
                dto.Id,
                dto.Name,
                dto.Damage,
                dto.Pellets,
                dto.HeadshotMultiplier,
                dto.RangeOptimal,
                dto.RangeMax,
                dto.FalloffMin,
                dto.Rpm,
                dto.Magazine,
                dto.ReloadSeconds,
                spreadDegrees: spread,
                moveSpeedMultiplier: moveSpeed,
                splashDamage: dto.SplashDamage,
                splashRadius: dto.SplashRadius,
                splashFalloffMin: dto.SplashFalloffMin > 0f ? dto.SplashFalloffMin : 0.25f,
                selfDamageMultiplier: dto.SelfDamageMultiplier,
                projectileSpeed: dto.ProjectileSpeed,
                bounceCount: dto.BounceCount,
                knockback: dto.Knockback);
        }

        /// <summary>
        /// Explicit catalog multiplier, or the same RPM-derived default the
        /// authoritative WeaponState uses. Clients need this to predict movement
        /// speed from a replicated weapon id without building full weapon state.
        /// </summary>
        public static float MoveSpeedMultiplier(WeaponEntryData dto)
        {
            if (dto is null) throw new ArgumentNullException(nameof(dto));
            return dto.MoveSpeedMultiplier > 0f
                ? dto.MoveSpeedMultiplier
                : dto.Rpm >= 700f ? 1.05f : 1f;
        }

        /// <summary>
        /// Builds the universal M1 Tap sidearm from the catalog, falling back to
        /// the built-in definition if the sidearm row is absent.
        /// </summary>
        public static WeaponState BuildSidearm(WeaponCatalogData catalog)
        {
            if (catalog is null) throw new ArgumentNullException(nameof(catalog));

            WeaponEntryData? dto = catalog.Find(WeaponDefaults.M1TapId);
            return dto is null ? WeaponDefaults.M1Tap() : BuildWeapon(dto);
        }

        /// <summary>Builds a combatant from catalog rows, including its full kit.</summary>
        public static CombatantState CreateCombatant(
            HeroEntryData hero,
            int id,
            int team,
            Vec3 spawnPoint,
            WeaponCatalogData weapons,
            AbilityCatalogData abilities,
            int rosterIndex = 0)
        {
            if (hero is null) throw new ArgumentNullException(nameof(hero));

            return new CombatantState(
                id: id,
                team: team,
                heroId: hero.Id,
                name: hero.Name,
                role: hero.ParsedRole,
                maxHealth: hero.Health,
                baseSpeed: hero.Speed,
                weapon: BuildWeapon(weapons, hero.Role, rosterIndex),
                spawnPoint: spawnPoint,
                abilities: AbilityCatalogLoader.BuildLoadout(abilities, hero.Id),
                sidearm: BuildSidearm(weapons),
                grenadeKind: DefaultGrenade(rosterIndex));
        }

        /// <summary>
        /// Cycles the three grenade types across roster slots so a match always
        /// has Frag, Flash and Sticky grenades in play. Slot 0 (the player's
        /// default pick) carries Frag.
        /// </summary>
        public static GrenadeKind DefaultGrenade(int rosterIndex)
        {
            return (Math.Abs(rosterIndex) % 3) switch
            {
                1 => GrenadeKind.Flash,
                2 => GrenadeKind.Sticky,
                _ => GrenadeKind.Frag
            };
        }
    }
}
