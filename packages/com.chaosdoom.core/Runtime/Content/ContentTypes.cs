#nullable enable
namespace ChaosDoom.Core.Content
{
    /// <summary>The five launch roles. Every hero belongs to exactly one.</summary>
    public enum HeroRole
    {
        Tank = 0,
        Fighter = 1,
        Assassin = 2,
        Support = 3,
        Marksman = 4
    }

    public enum WeaponCategory
    {
        Hitscan = 0,
        Projectile = 1,
        Explosive = 2,
        Melee = 3
    }

    public enum GameModeId
    {
        TeamDeathmatch = 0,
        FreeForAll = 1,
        CaptureTheFlag = 2,
        Chaos = 3,
        KingOfTheHill = 4,
        SurvivalArena = 5,
        Payload = 6,
        BombDefusal = 7
    }

    /// <summary>
    /// Stable content-ID conventions. IDs never change after release.
    /// </summary>
    public static class ContentId
    {
        public static string Hero(string slug) => $"hero.{slug}";
        public static string Weapon(string slug) => $"weapon.{slug}";
        public static string Ability(string heroSlug, string abilitySlug) => $"ability.{heroSlug}.{abilitySlug}";
        public static string Map(string slug) => $"map.{slug}";
        public static string Mode(string slug) => $"mode.{slug}";
        public static string Cosmetic(string type, string heroSlug, string slug) => $"cosmetic.{type}.{heroSlug}.{slug}";
    }
}
