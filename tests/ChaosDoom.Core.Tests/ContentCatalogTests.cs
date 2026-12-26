using ChaosDoom.Core.Content;
using ChaosDoom.Core.Progression;

namespace ChaosDoom.Core.Tests;

/// <summary>
/// Guards the shipped JSON catalogs against drift from the design docs.
/// If a designer edits a catalog, these tests keep the launch contract honest.
/// </summary>
public sealed class ContentCatalogTests
{
    private static readonly string[] RequiredRoles = { "Tank", "Fighter", "Assassin", "Support", "Marksman" };
    private static readonly string[] StarterHeroes = { "Rook", "Kestrel", "Wisp", "Lumen" };
    private static readonly string[] LaunchModeIds = { "mode.tdm", "mode.ffa", "mode.ctf", "mode.chaos" };

    [Fact]
    public void Heroes_HaveTwentyUniqueEntries()
    {
        var catalog = TestData.Load<HeroCatalog>("heroes.json");

        Assert.Equal(20, catalog.Heroes.Count);
        Assert.Equal(20, catalog.Heroes.Select(h => h.Id).Distinct().Count());
        Assert.Equal(20, catalog.Heroes.Select(h => h.Name).Distinct().Count());
    }

    [Fact]
    public void Heroes_AreFourPerRole()
    {
        var catalog = TestData.Load<HeroCatalog>("heroes.json");

        foreach (string role in RequiredRoles)
        {
            Assert.Equal(4, catalog.Heroes.Count(h => h.Role == role));
        }
    }

    [Fact]
    public void Heroes_HaveOnlyValidRoles()
    {
        var catalog = TestData.Load<HeroCatalog>("heroes.json");

        foreach (var hero in catalog.Heroes)
        {
            Assert.True(Enum.TryParse<HeroRole>(hero.Role, out _), $"{hero.Name} has invalid role '{hero.Role}'");
        }
    }

    [Fact]
    public void Heroes_StatsAreInBalanceBand()
    {
        var catalog = TestData.Load<HeroCatalog>("heroes.json");

        foreach (var hero in catalog.Heroes)
        {
            Assert.InRange(hero.Health, 150f, 320f);
            Assert.InRange(hero.Speed, 5.0f, 7.0f);
            Assert.InRange(hero.Difficulty, 1, 5);
            Assert.StartsWith("hero.", hero.Id);
        }
    }

    [Fact]
    public void Heroes_HaveExactlyFourStarters()
    {
        var catalog = TestData.Load<HeroCatalog>("heroes.json");
        var starters = catalog.Heroes.Where(h => h.Unlock == "starter").Select(h => h.Name).OrderBy(n => n).ToArray();

        Assert.Equal(StarterHeroes.OrderBy(n => n), starters);
    }

    [Fact]
    public void Weapons_HaveTwelveValidEntries()
    {
        var catalog = TestData.Load<WeaponCatalog>("weapons.json");
        var primaries = catalog.Weapons.Where(w => w.Slot != "Sidearm").ToList();

        Assert.Equal(12, primaries.Count);
        Assert.Equal(13, catalog.Weapons.Count);
        Assert.Equal(13, catalog.Weapons.Select(w => w.Id).Distinct().Count());

        foreach (var weapon in primaries)
        {
            Assert.True(Enum.TryParse<WeaponCategory>(weapon.Category, out _), $"{weapon.Name} has invalid category");
            Assert.True(weapon.Damage > 0f);
            Assert.True(weapon.Pellets >= 1);
            Assert.True(weapon.HeadshotMultiplier >= 1f);
            Assert.True(weapon.Rpm > 0f);
            Assert.True(weapon.Magazine > 0);
            Assert.True(weapon.RangeMax > weapon.RangeOptimal);
            Assert.InRange(weapon.FalloffMin, 0f, 1f);
            Assert.StartsWith("weapon.", weapon.Id);
        }
    }

    [Fact]
    public void Sidearm_MatchesM1TapDesignStats()
    {
        var catalog = TestData.Load<WeaponCatalog>("weapons.json");
        var sidearms = catalog.Weapons.Where(w => w.Slot == "Sidearm").ToList();

        Assert.Single(sidearms);
        var m1 = sidearms[0];
        Assert.Equal("weapon.m1_tap", m1.Id);
        Assert.Equal("M1 Tap", m1.Name);
        Assert.Equal(22f, m1.Damage);
        Assert.Equal(300f, m1.Rpm);
        Assert.Equal(12, m1.Magazine);
        Assert.Equal(20f, m1.RangeOptimal);
        Assert.Equal(35f, m1.RangeMax);
        Assert.Equal(0.6f, m1.FalloffMin);
        Assert.Equal(0.5f, m1.SpreadDegrees);

        // The fallback used by hand-built combatants must not drift from the catalog.
        var built = ChaosDoom.Core.Simulation.WeaponDefaults.M1Tap();
        Assert.Equal(m1.Damage, built.Damage);
        Assert.Equal(m1.Rpm, built.RoundsPerMinute);
        Assert.Equal(m1.Magazine, built.MagazineSize);
        Assert.Equal(m1.RangeOptimal, built.RangeOptimal);
        Assert.Equal(m1.RangeMax, built.RangeMax);
        Assert.Equal(m1.FalloffMin, built.FalloffMin);
        Assert.Equal(m1.SpreadDegrees, built.SpreadDegrees);
    }

    [Fact]
    public void ExplosiveWeapons_DeclareSplashRadius()
    {
        var catalog = TestData.Load<WeaponCatalog>("weapons.json");

        foreach (var weapon in catalog.Weapons)
        {
            if (weapon.Category == "Explosive")
            {
                Assert.True(weapon.SplashRadius > 0f);
                Assert.True(weapon.SplashDamage > 0f);
            }
        }
    }

    [Fact]
    public void Maps_HaveTenUniqueArenas()
    {
        var catalog = TestData.Load<MapCatalog>("maps.json");

        Assert.Equal(10, catalog.Maps.Count);
        Assert.Equal(10, catalog.Maps.Select(m => m.Id).Distinct().Count());
        Assert.Equal(10, catalog.Maps.Select(m => m.Name).Distinct().Count());

        foreach (var map in catalog.Maps)
        {
            Assert.StartsWith("map.", map.Id);
            Assert.True(map.Lanes >= 2);
            Assert.True(map.VerticalRoutes >= 1);
            Assert.Contains("mode.tdm", map.Modes);
        }
    }

    [Fact]
    public void Modes_HaveFourLaunchModesAndFourExpansionModes()
    {
        var catalog = TestData.Load<ModeCatalog>("modes.json");

        Assert.Equal(8, catalog.Modes.Count);
        Assert.Equal(4, catalog.Modes.Count(m => m.Launch));
        Assert.Equal(
            LaunchModeIds.OrderBy(id => id),
            catalog.Modes.Where(m => m.Launch).Select(m => m.Id).OrderBy(id => id));
        Assert.Equal(8, catalog.Modes.Select(m => m.Id).Distinct().Count());
    }

    [Fact]
    public void RankedModes_AreTdmAndCtfOnlyAtLaunch()
    {
        var catalog = TestData.Load<ModeCatalog>("modes.json");
        var ranked = catalog.Modes.Where(m => m.Ranked).Select(m => m.Id).OrderBy(id => id).ToArray();

        Assert.Equal(new[] { "mode.ctf", "mode.tdm" }, ranked);
    }

    [Theory]
    [InlineData("VK-7 Chatter", 1.40f)]
    [InlineData("Pocket Storm", 1.47f)]
    [InlineData("Double Trouble", 0.75f)]
    [InlineData("Longlook", 1.33f)]
    [InlineData("Naildriver", 1.50f)]
    [InlineData("Whisper", 1.50f)]
    [InlineData("Pulsebow", 1.50f)]
    [InlineData("Ricochet", 1.33f)]
    [InlineData("Needler", 1.80f)]
    [InlineData("Arc Coil", 1.33f)]
    [InlineData("Boomtube", 1.70f)]
    [InlineData("Lobber", 2.40f)]
    public void WeaponCatalog_TtkMatchesDocumentedTarget(string name, float expectedSeconds)
    {
        var catalog = TestData.Load<WeaponCatalog>("weapons.json");
        var weapon = Assert.Single(catalog.Weapons, w => w.Name == name);

        float damagePerShot = weapon.Category == "Explosive"
            ? weapon.Damage + weapon.SplashDamage
            : weapon.Damage * weapon.Pellets;

        float ttk = ChaosDoom.Core.Combat.CombatMath.TimeToKill(200f, damagePerShot, weapon.Rpm);
        Assert.Equal(expectedSeconds, ttk, 1);
    }

    [Fact]
    public void Ranks_AreContiguousAndMatchRankedMath()
    {
        var catalog = TestData.Load<RankCatalog>("ranks.json");

        Assert.Equal(7, catalog.Tiers.Count);

        for (int i = 0; i < catalog.Tiers.Count; i++)
        {
            var rank = catalog.Tiers[i];
            Assert.True(Enum.TryParse<RankTier>(rank.Name, out var tier), $"Unknown rank '{rank.Name}'");

            var (min, maxExclusive) = Ranked.MmrRange(tier);
            Assert.Equal(rank.MinMmr, min);
            Assert.Equal(rank.MaxMmrExclusive ?? int.MaxValue, maxExclusive);

            if (i > 0)
            {
                Assert.Equal(catalog.Tiers[i - 1].MaxMmrExclusive, rank.MinMmr);
            }
        }
    }
}

