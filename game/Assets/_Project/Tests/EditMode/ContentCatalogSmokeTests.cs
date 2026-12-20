using System.IO;
using System.Linq;
using ChaosDoom.Core.Content;
using ChaosDoom.Runtime;
using NUnit.Framework;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// Verifies the Unity-side catalog loader and the shared loadout factory
    /// against the same JSON the headless harness uses.
    /// </summary>
    public sealed class ContentCatalogSmokeTests
    {
        [Test]
        public void Catalogs_LoadFromProjectData()
        {
            HeroCatalogData heroes = ContentCatalog.LoadHeroes();
            WeaponCatalogData weapons = ContentCatalog.LoadWeapons();
            AbilityCatalogData abilities = ContentCatalog.LoadAbilities();

            Assert.AreEqual(20, heroes.Heroes.Count);
            Assert.AreEqual(13, weapons.Weapons.Count);
            Assert.AreEqual(12, weapons.Weapons.Count(w => w.Slot != "Sidearm"),
                "Twelve primary weapons plus the universal M1 Tap sidearm.");
            Assert.AreEqual("weapon.m1_tap", HeroLoadoutFactory.BuildSidearm(weapons).WeaponId);
            Assert.AreEqual(60, abilities.Abilities.Count);
            Assert.AreEqual(20, abilities.Abilities.Select(a => a.HeroId).Distinct().Count());
        }

        [Test]
        public void ResolvePath_IsReadableInEditor()
        {
            Assert.IsFalse(ContentCatalog.NeedsDownload,
                "Editor StreamingAssets should be a real directory.");

            foreach (string file in ContentCatalog.CatalogFiles)
            {
                Assert.IsTrue(File.Exists(ContentCatalog.ResolvePath(file)),
                    $"Catalog '{file}' should resolve to an existing file.");
            }
        }

        [Test]
        public void MissingCatalog_ThrowsFileNotFound()
        {
            Assert.Throws<FileNotFoundException>(
                () => ContentCatalog.Load<HeroCatalogData>("not-a-catalog.json"));
        }

        [Test]
        public void NetworkConfig_LoadsFusionAppId()
        {
            NetworkConfigData network = ContentCatalog.LoadNetwork();

            Assert.IsTrue(System.Guid.TryParse(network.AppIdFusion, out _),
                $"Fusion App ID '{network.AppIdFusion}' is not a valid GUID.");
            Assert.AreEqual(
                ChaosDoom.Core.Simulation.MatchSimulation.TickRate,
                network.TickRate,
                "network.json must match the authoritative tick rate.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(network.PlayFabTitleId),
                "PlayFab title ID is required for login.");
            Assert.Contains(network.Mode, new[] { "offline", "host", "server", "dedicated", "client" });
            Assert.IsFalse(string.IsNullOrWhiteSpace(network.SessionName),
                "A default Fusion session name is required.");
            Assert.That(network.MaxPlayers, Is.InRange(2, 8));
        }

        [Test]
        public void EveryHero_BuildsACombatantWithItsKit()
        {
            HeroCatalogData heroes = ContentCatalog.LoadHeroes();
            WeaponCatalogData weapons = ContentCatalog.LoadWeapons();
            AbilityCatalogData abilities = ContentCatalog.LoadAbilities();

            foreach (HeroEntryData hero in heroes.Heroes)
            {
                var combatant = HeroLoadoutFactory.CreateCombatant(
                    hero,
                    id: 1,
                    team: 0,
                    spawnPoint: default,
                    weapons: weapons,
                    abilities: abilities);

                Assert.AreEqual(hero.Id, combatant.HeroId);
                Assert.AreEqual(hero.Health, combatant.Health.MaxHealth);
                Assert.NotNull(combatant.Weapon);
                Assert.NotNull(combatant.PrimaryWeapon);
                Assert.NotNull(combatant.Sidearm);
                Assert.AreEqual("weapon.m1_tap", combatant.Sidearm.WeaponId);
                Assert.AreEqual(ChaosDoom.Core.Simulation.WeaponSlot.Primary, combatant.ActiveWeaponSlot);
                Assert.NotNull(combatant.Abilities.Ability1, $"{hero.Name} is missing Ability1");
                Assert.NotNull(combatant.Abilities.Ability2, $"{hero.Name} is missing Ability2");
                Assert.NotNull(combatant.Abilities.Ultimate, $"{hero.Name} is missing an Ultimate");
            }
        }
    }
}
