#nullable enable
using System;
using System.Collections.Generic;

namespace ChaosDoom.Core.Content
{
    /// <summary>Machine-readable hero catalog (`heroes.json`).</summary>
    public sealed class HeroCatalogData
    {
        public int Version { get; set; }
        public List<HeroEntryData> Heroes { get; set; } = new();

        public HeroEntryData? Find(string id)
        {
            for (int i = 0; i < Heroes.Count; i++)
            {
                if (string.Equals(Heroes[i].Id, id, StringComparison.Ordinal)) return Heroes[i];
            }

            return null;
        }

        public HeroEntryData? FindByName(string name)
        {
            for (int i = 0; i < Heroes.Count; i++)
            {
                if (string.Equals(Heroes[i].Name, name, StringComparison.OrdinalIgnoreCase)) return Heroes[i];
            }

            return null;
        }
    }

    public sealed class HeroEntryData
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = "Fighter";
        public float Health { get; set; } = 200f;
        public float Speed { get; set; } = 6.5f;
        public int Difficulty { get; set; } = 3;
        public string Unlock { get; set; } = "unlockable";

        public HeroRole ParsedRole =>
            Enum.TryParse(Role, ignoreCase: true, out HeroRole role) ? role : HeroRole.Fighter;
    }

    /// <summary>Machine-readable weapon catalog (`weapons.json`).</summary>
    public sealed class WeaponCatalogData
    {
        public int Version { get; set; }
        public List<WeaponEntryData> Weapons { get; set; } = new();

        public WeaponEntryData? Find(string id)
        {
            for (int i = 0; i < Weapons.Count; i++)
            {
                if (string.Equals(Weapons[i].Id, id, StringComparison.Ordinal)) return Weapons[i];
            }

            return null;
        }
    }

    public sealed class WeaponEntryData
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = "Hitscan";
        public float Damage { get; set; }
        public int Pellets { get; set; } = 1;
        public float HeadshotMultiplier { get; set; } = 1.5f;
        public float Rpm { get; set; } = 600f;
        public int Magazine { get; set; } = 30;
        public float ReloadSeconds { get; set; } = 2f;
        public float RangeOptimal { get; set; } = 20f;
        public float RangeMax { get; set; } = 40f;
        public float FalloffMin { get; set; } = 0.6f;
        public float SplashDamage { get; set; }
        public float SplashRadius { get; set; }

        /// <summary>"Primary" or "Sidearm"; the M1 Tap sidearm lives in the same catalog.</summary>
        public string Slot { get; set; } = "Primary";

        /// <summary>Optional explicit base spread in degrees (0 = derive from category/RPM).</summary>
        public float SpreadDegrees { get; set; }

        /// <summary>Optional explicit move-speed multiplier (0 = derive from RPM).</summary>
        public float MoveSpeedMultiplier { get; set; }

        /// <summary>Explosive round travel speed in m/s (0 = hitscan).</summary>
        public float ProjectileSpeed { get; set; }

        /// <summary>Surfaces an explosive round bounces off before detonating.</summary>
        public int BounceCount { get; set; }

        /// <summary>Fraction of direct + splash damage an explosive deals to its owner.</summary>
        public float SelfDamageMultiplier { get; set; } = 0.4f;

        /// <summary>Base explosion knockback impulse in metres.</summary>
        public float Knockback { get; set; }

        /// <summary>Fraction of splash damage kept at the outer edge of the blast.</summary>
        public float SplashFalloffMin { get; set; } = 0.25f;
    }
}
