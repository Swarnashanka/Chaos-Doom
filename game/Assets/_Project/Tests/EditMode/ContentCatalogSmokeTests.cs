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
            Assert.That(network.MaxPlayers, Is.InRange(2, 16));
            Assert.IsTrue(network.GameMode.StartsWith("mode."),
                $"Game mode '{network.GameMode}' must use the catalog's mode. prefix.");
            Assert.That(network.DurationSeconds, Is.InRange(60f, 600f));
            Assert.That(network.ScoreLimit, Is.GreaterThanOrEqualTo(0));
            Assert.IsFalse(string.IsNullOrWhiteSpace(network.Hero));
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

        [Test]
        public void MatchRoster_TeamModeKeepsEightSlotsAndLocalHero()
        {
            HeroCatalogData heroes = ContentCatalog.LoadHeroes();
            WeaponCatalogData weapons = ContentCatalog.LoadWeapons();
            AbilityCatalogData abilities = ContentCatalog.LoadAbilities();

            var simulation = MatchRoster.CreateSimulation(
                seed: 7,
                heroes,
                weapons,
                abilities,
                localHeroId: "hero.kestrel");

            Assert.AreEqual(8, simulation.Combatants.Count);
            Assert.AreEqual(4, simulation.Combatants.Count(c => c.Team == 0));
            Assert.AreEqual(4, simulation.Combatants.Count(c => c.Team == 1));
            Assert.AreEqual(0, MatchRoster.CombatantIdForSlot(0));
            Assert.AreEqual(100, MatchRoster.CombatantIdForSlot(4));
            Assert.AreEqual("hero.kestrel", simulation.Find(0)!.HeroId);
            Assert.IsFalse(simulation.Match.IsFreeForAll);
            Assert.AreEqual(300f, simulation.Match.RemainingSeconds, 0.001f);
        }

        [Test]
        public void MatchRoster_FreeForAllBuildsSixteenDistinctHeroes()
        {
            HeroCatalogData heroes = ContentCatalog.LoadHeroes();
            WeaponCatalogData weapons = ContentCatalog.LoadWeapons();
            AbilityCatalogData abilities = ContentCatalog.LoadAbilities();

            var simulation = MatchRoster.CreateSimulation(
                seed: 7,
                heroes,
                weapons,
                abilities,
                scoreLimit: 0,
                durationSeconds: 300f,
                ffaMode: true,
                localHeroId: "hero.kestrel");

            Assert.AreEqual(16, simulation.Combatants.Count);
            Assert.AreEqual(16, simulation.Combatants.Select(c => c.Team).Distinct().Count());
            Assert.AreEqual(16, simulation.Combatants.Select(c => c.HeroId).Distinct().Count());
            Assert.AreEqual(16, simulation.Combatants.Select(c => c.Id).Distinct().Count());
            Assert.IsTrue(simulation.Match.IsFreeForAll);
            Assert.AreEqual("hero.kestrel", simulation.Find(0)!.HeroId);
            Assert.AreEqual("hero.kestrel", MatchRoster.FindHero(heroes, 0, ffaMode: true, "hero.kestrel").Id);
            Assert.AreEqual(15, MatchRoster.SlotForCombatantId(15, ffaMode: true));
            Assert.AreEqual(15, MatchRoster.CombatantIdForSlot(15, ffaMode: true));
            Assert.AreEqual(16, MatchRoster.PlayerSlots);
        }
    }
}
