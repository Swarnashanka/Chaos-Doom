using System.Text.Json;

namespace ChaosDoom.Core.Tests;

internal static class TestData
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "Data");

    public static T Load<T>(string fileName)
    {
        string path = Path.Combine(DataDirectory, fileName);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Test content not found: {path}", path);
        }

        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options)
               ?? throw new InvalidOperationException($"Could not deserialize {fileName}");
    }
}

internal sealed class HeroCatalog
{
    public List<HeroDto> Heroes { get; set; } = new();
}

internal sealed class HeroDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public float Health { get; set; }
    public float Speed { get; set; }
    public int Difficulty { get; set; }
    public string Unlock { get; set; } = string.Empty;
}

internal sealed class WeaponCatalog
{
    public List<WeaponDto> Weapons { get; set; } = new();
}

internal sealed class WeaponDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public float Damage { get; set; }
    public int Pellets { get; set; }
    public float HeadshotMultiplier { get; set; }
    public float Rpm { get; set; }
    public int Magazine { get; set; }
    public float RangeOptimal { get; set; }
    public float RangeMax { get; set; }
    public float FalloffMin { get; set; }
    public float SplashDamage { get; set; }
    public float SplashRadius { get; set; }
    public float SplashFalloffMin { get; set; }
    public float SelfDamageMultiplier { get; set; }
    public float ProjectileSpeed { get; set; }
    public int BounceCount { get; set; }
    public float Knockback { get; set; }
    public string Slot { get; set; } = "Primary";
    public float SpreadDegrees { get; set; }
    public float MoveSpeedMultiplier { get; set; }
}

internal sealed class MapCatalog
{
    public List<MapDto> Maps { get; set; } = new();
}

internal sealed class MapDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Lanes { get; set; }
    public int VerticalRoutes { get; set; }
    public List<string> Modes { get; set; } = new();
}

internal sealed class ModeCatalog
{
    public List<ModeDto> Modes { get; set; } = new();
}

internal sealed class ModeDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int TeamSize { get; set; }
    public float DurationSeconds { get; set; }
    public bool Launch { get; set; }
    public bool Ranked { get; set; }
}

internal sealed class RankCatalog
{
    public List<RankDto> Tiers { get; set; } = new();
}

internal sealed class RankDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int MinMmr { get; set; }
    public int? MaxMmrExclusive { get; set; }
    public int Divisions { get; set; }
}
