using ChaosDoom.Core.Content;
using ChaosDoom.Core.Numerics;

namespace ChaosDoom.Core.Tests;

/// <summary>
/// Cross-catalog checks: heroes, weapons, abilities, maps, and modes must agree
/// with each other, not just pass their own local schema.
/// </summary>
public sealed class ContentCrossReferenceTests
{
    [Fact]
    public void EveryHero_BuildsALoadoutFromTheShippedCatalogs()
    {
        HeroCatalogData heroes = TestData.Load<HeroCatalogData>("heroes.json");
        WeaponCatalogData weapons = TestData.Load<WeaponCatalogData>("weapons.json");
        AbilityCatalogData abilities = TestData.Load<AbilityCatalogData>("abilities.json");

        foreach (HeroEntryData hero in heroes.Heroes)
        {
            var combatant = HeroLoadoutFactory.CreateCombatant(
                hero,
                id: 1,
                team: 0,
                spawnPoint: Vec3.Zero,
                weapons: weapons,
                abilities: abilities);

            Assert.Equal(hero.Id, combatant.HeroId);
            Assert.Equal(hero.ParsedRole, combatant.Role);
            Assert.Equal(hero.Health, combatant.Health.MaxHealth);
            Assert.Equal(hero.Speed, combatant.BaseSpeed);
            Assert.NotNull(combatant.Abilities.Ability1);
            Assert.NotNull(combatant.Abilities.Ability2);
            Assert.NotNull(combatant.Abilities.Ultimate);
            Assert.Equal(combatant.Abilities.Ultimate!.Spec.UltimateCost, combatant.UltimateCost);
        }
    }

    [Fact]
    public void EveryRoleDefaultWeapon_ExistsInTheWeaponCatalog()
    {
        WeaponCatalogData weapons = TestData.Load<WeaponCatalogData>("weapons.json");

        foreach (string role in new[] { "Tank", "Fighter", "Assassin", "Support", "Marksman" })
        {
            for (int index = 0; index < 4; index++)
            {
                string weaponId = HeroLoadoutFactory.DefaultWeaponId(role, index);
                Assert.NotNull(weapons.Find(weaponId));
            }
        }
    }

    [Fact]
    public void EveryMapMode_ResolvesToAKnownMode()
    {
        var maps = TestData.Load<MapCatalog>("maps.json");
        var modes = TestData.Load<ModeCatalog>("modes.json");
        var modeIds = modes.Modes.Select(m => m.Id).ToHashSet();

        foreach (var map in maps.Maps)
        {
            Assert.Contains("mode.tdm", map.Modes);
            Assert.Contains("mode.ffa", map.Modes);
            Assert.Contains("mode.ctf", map.Modes);
            Assert.Contains("mode.chaos", map.Modes);

            foreach (string shortName in map.Modes)
            {
                Assert.Contains(shortName, modeIds);
            }
        }
    }

    [Fact]
    public void UltimateCosts_AreInsideTheDesignBudget()
    {
        AbilityCatalogData abilities = TestData.Load<AbilityCatalogData>("abilities.json");

        foreach (AbilityDefinitionData ability in abilities.Abilities)
        {
            if (ability.Slot == "Ultimate")
            {
                Assert.InRange(ability.UltimateCost, 150f, 260f);
            }
            else
            {
                Assert.Equal(0f, ability.UltimateCost);
            }
        }
    }
}



