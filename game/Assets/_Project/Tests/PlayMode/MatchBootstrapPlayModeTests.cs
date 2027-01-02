using System.Collections;
using System.Linq;
using System.Reflection;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// Play-mode smoke test: the bootstrap must load the catalogs, create a full
    /// 4v4 match, and keep ticking the authoritative simulation.
    /// </summary>
    public sealed class MatchBootstrapPlayModeTests
    {
        [UnityTest]
        public IEnumerator Bootstrap_CreatesEightCombatantsAndTicks()
        {
            yield return null;

            MatchBootstrap bootstrap = Object.FindAnyObjectByType<MatchBootstrap>();
            if (bootstrap is null)
            {
                var root = new GameObject("Test Match");
                bootstrap = root.AddComponent<MatchBootstrap>();
                yield return null;
            }

            yield return WaitForSimulation(bootstrap);

            MatchSimulation simulation = bootstrap.Simulation;
            Assert.NotNull(simulation);
            Assert.AreEqual(8, simulation.Combatants.Count);
            Assert.AreEqual(4, simulation.Combatants.Count(c => c.Team == 0));
            Assert.AreEqual(4, simulation.Combatants.Count(c => c.Team == 1));

            int before = simulation.TickCount;
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(simulation.TickCount, before, "The match should advance at 30 Hz.");
        }

        [UnityTest]
        public IEnumerator Bootstrap_ResolvesEveryHeroKit()
        {
            yield return null;

            MatchBootstrap bootstrap = Object.FindAnyObjectByType<MatchBootstrap>();
            if (bootstrap is null)
            {
                var root = new GameObject("Test Match");
                bootstrap = root.AddComponent<MatchBootstrap>();
                yield return null;
            }

            yield return WaitForSimulation(bootstrap);

            Assert.NotNull(bootstrap);

            foreach (CombatantState combatant in bootstrap.Simulation.Combatants)
            {
                Assert.NotNull(combatant.Abilities.Ability1, $"{combatant.Name} is missing Ability1");
                Assert.NotNull(combatant.Abilities.Ability2, $"{combatant.Name} is missing Ability2");
                Assert.NotNull(combatant.Abilities.Ultimate, $"{combatant.Name} is missing an Ultimate");
            }
        }

        [UnityTest]
        public IEnumerator Bootstrap_SpawnsHumanViewsWithMountedWeapons()
        {
            yield return null;

            MatchBootstrap bootstrap = Object.FindAnyObjectByType<MatchBootstrap>();
            if (bootstrap is null)
            {
                var root = new GameObject("Test Match");
                bootstrap = root.AddComponent<MatchBootstrap>();
                yield return null;
            }

            yield return WaitForSimulation(bootstrap);
            yield return null; // let SyncViews run at least once

            CombatantHuman[] humans = bootstrap.GetComponentsInChildren<CombatantHuman>(true);
            Assert.AreEqual(8, humans.Length, "Every combatant should render as a humanoid view.");

            foreach (CombatantHuman human in humans)
            {
                Assert.IsNotNull(human.animator, $"{human.name} is missing its Animator.");
                Assert.IsNotNull(human.animator.runtimeAnimatorController, $"{human.name} has no AnimatorController.");
                Assert.IsNotNull(human.RightHand, $"{human.name} has no humanoid right-hand bone.");
                Assert.IsNotNull(human.WeaponInstance, $"{human.name} did not mount its held weapon.");
            }
        }

        [UnityTest]
        public IEnumerator Bootstrap_SwapsRiggedKestrelWispLumenAndRookViews()
        {
            yield return null;

            MatchBootstrap bootstrap = Object.FindAnyObjectByType<MatchBootstrap>();
            if (bootstrap is null)
            {
                var root = new GameObject("Test Match");
                bootstrap = root.AddComponent<MatchBootstrap>();
                yield return null;
            }

            yield return WaitForSimulation(bootstrap);
            yield return null; // let SyncViews run at least once

            CombatantHuman[] humans = bootstrap.GetComponentsInChildren<CombatantHuman>(true);
            Assert.AreEqual(8, humans.Length);

            CombatantHuman[] kestrel = humans.Where(h => h.gripRig == HeroGripRig.Kestrel).ToArray();
            Assert.AreEqual(1, kestrel.Length, "hero.kestrel should use the Kestrel_Rigged prefab.");
            Assert.IsNotNull(kestrel[0].animator.avatar);
            Assert.IsTrue(kestrel[0].animator.avatar.isValid && kestrel[0].animator.avatar.isHuman);
            SkinnedMeshRenderer kestrelMesh = kestrel[0].GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(kestrelMesh);
            Assert.AreEqual("Kestrel_Armor", kestrelMesh.sharedMaterial.name);
            Assert.IsNotNull(kestrel[0].RightHand);
            Assert.IsNotNull(kestrel[0].WeaponInstance, "Kestrel should mount her primary.");

            CombatantHuman[] wisp = humans.Where(h => h.gripRig == HeroGripRig.Wisp).ToArray();
            Assert.AreEqual(1, wisp.Length, "hero.wisp should use the Wisp_Rigged prefab.");
            Assert.IsNotNull(wisp[0].animator.avatar);
            Assert.IsTrue(wisp[0].animator.avatar.isValid && wisp[0].animator.avatar.isHuman);
            SkinnedMeshRenderer wispMesh = wisp[0].GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(wispMesh);
            Assert.AreEqual("Wisp_Armor", wispMesh.sharedMaterial.name);
            Assert.IsNotNull(wisp[0].RightHand);
            Assert.IsNotNull(wisp[0].WeaponInstance, "Wisp should mount her primary.");

            CombatantHuman[] lumen = humans.Where(h => h.gripRig == HeroGripRig.Lumen).ToArray();
            Assert.AreEqual(1, lumen.Length, "hero.lumen should use the Lumen_Rigged prefab.");
            Assert.IsNotNull(lumen[0].animator.avatar);
            Assert.IsTrue(lumen[0].animator.avatar.isValid && lumen[0].animator.avatar.isHuman);
            SkinnedMeshRenderer lumenMesh = lumen[0].GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(lumenMesh);
            Assert.AreEqual("Lumen_Armor", lumenMesh.sharedMaterial.name);
            Assert.IsNotNull(lumen[0].RightHand);
            Assert.IsNotNull(lumen[0].WeaponInstance, "Lumen should mount her primary.");

            CombatantHuman[] rook = humans.Where(h => h.gripRig == HeroGripRig.Rook).ToArray();
            Assert.AreEqual(1, rook.Length, "hero.rook should keep the Rook_Rigged prefab.");
            Assert.AreEqual("Rook_Armor", rook[0].GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial.name);

            Assert.AreEqual(4, humans.Count(h => h.gripRig == HeroGripRig.Human), "The other four heroes stay on Human_Base.");
        }

        [UnityTest]
        public IEnumerator Bootstrap_BakesPitRampsCraneAndCloseCamera()
        {
            yield return null;

            MatchBootstrap bootstrap = Object.FindAnyObjectByType<MatchBootstrap>();
            if (bootstrap is null)
            {
                var root = new GameObject("Test Match");
                bootstrap = root.AddComponent<MatchBootstrap>();
                yield return null;
            }

            yield return WaitForSimulation(bootstrap);
            yield return null;

            FieldInfo gridField = typeof(MatchBootstrap).GetField(
                "_worldGrid",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(gridField, "MatchBootstrap should keep its baked world grid in _worldGrid.");

            var grid = gridField.GetValue(bootstrap) as WorldGrid;
            Assert.NotNull(grid, "The Riftyard world grid should be baked in Play mode.");

            // Sunken compactor pit floor (octagon apothem 9) and ring lane at 0.
            Assert.AreEqual(-4.7f, grid.HeightAt(-3.25f, 3.25f), 0.03f, "Pit floor should sit at -4.7 m.");
            Assert.AreEqual(-4.7f, grid.HeightAt(0.25f, -8.25f), 0.03f, "The north rim of the pit stays sunken inside the octagon.");
            Assert.AreEqual(0f, grid.HeightAt(24f, 0f), 0.03f, "Ring lane ground should stay at 0 m.");

            // Pit ramps climb along +/-X from |x|=2.4 to |x|=9 between z=+-2.6.
            Assert.AreEqual(-4.45f, grid.HeightAt(2.75f, 0.25f), 0.06f, "Ramp foot should be reachable from the pit.");
            Assert.Greater(grid.HeightAt(5.75f, 0.25f), -2.6f, "Ramp should climb toward the ring.");
            Assert.Greater(grid.HeightAt(8.75f, 0.25f), -0.5f, "Upper ramp should be near deck level.");
            Assert.AreEqual(grid.HeightAt(5.75f, 0.25f), grid.HeightAt(-5.75f, -0.25f), 0.001f, "Both pit ramps should mirror.");
            Assert.AreEqual(-4.7f, grid.HeightAt(5.75f, 4.25f), 0.03f, "Outside the ramp width the pit floor stays sunken.");

            // Octagonal deck: bounding-square corners lie off the chamfered rig.
            Assert.IsTrue(grid.HasPlayablePolygon, "The Riftyard deck should clip the grid rectangle to its octagon.");
            Assert.IsFalse(grid.IsOutOfBounds(24f, 0f), "Ring lane is inside the deck.");
            Assert.IsFalse(grid.IsOutOfBounds(2f, 2f), "The rig centre is inside the deck.");
            Assert.IsTrue(grid.IsOutOfBounds(33f, 33f), "Bounding-square corner lies off the chamfered deck.");

            // The diagonal rim cell is painted as deck and lies inside the
            // playable polygon, so visible deck never deals out-of-bounds damage.
            Assert.AreEqual(0f, grid.HeightAt(34.6f, 14.6f), 0.01f,
                "The visible diagonal rim cell must be supported as deck.");
            Assert.IsFalse(grid.IsOutOfBounds(34.6f, 14.6f),
                "Supported deck near the chamfer must stay inside the playable polygon.");
            for (int row = 0; row < grid.Rows; row++)
            {
                for (int column = 0; column < grid.Columns; column++)
                {
                    float x = grid.OriginX + (column + 0.5f) * grid.CellSize;
                    float z = grid.OriginZ + (row + 0.5f) * grid.CellSize;
                    if (!grid.IsOutOfBounds(x, z)) continue;
                    Assert.LessOrEqual(grid.HeightAt(x, z), -8f,
                        $"Out-of-bounds cell ({x:0.0},{z:0.0}) raised a standable surface.");
                }
            }

            // Pit ramps are walkable in both directions at the real slope: the
            // heightfield look-ahead lets the 0.45 m body climb cell to cell.
            foreach (float sign in new[] { -1f, 1f })
            {
                float z = sign * 0.25f;
                float feet = grid.HeightAt(sign * 2.75f, z);
                Assert.AreEqual(-4.45f, feet, 0.06f, "Ramp foot starts on the pit floor edge.");
                for (float distance = 2.75f; distance <= 9.25f; distance += 0.5f)
                {
                    float x = sign * distance;
                    Assert.IsFalse(
                        grid.IsBlocked(x, z, CombatantState.BodyRadius, feet,
                            feet + CombatantState.StepHeight, CombatantState.BodyHeight),
                        $"Pit ramp blocked at ({x:0.00},{z:0.00}) with feet at {feet:0.00}.");
                    feet = grid.SupportHeightAt(x, z, feet, CombatantState.StepHeight);
                }
                Assert.AreEqual(0f, feet, 0.06f, "The ramp reaches the deck on both sides.");
            }

            // Elevated catwalk wheel and crane plinth use octagonal prisms and
            // connected deck/rail colliders.
            Assert.GreaterOrEqual(grid.BoxCount, 45, "Catwalks, crane, hanging containers and sector roofs should be baked as boxes.");
            Assert.GreaterOrEqual(grid.PrismCount, 20, "Crane solids and the 16 diagonal rail segments should be convex prisms.");
            Assert.IsTrue(grid.IsBlocked(
                1.5f, 1.5f, CombatantState.BodyRadius, -4.7f,
                -4.7f + CombatantState.StepHeight, CombatantState.BodyHeight),
                "The crane plinth in the pit should stop a combatant on the pit floor.");
            Assert.IsFalse(grid.IsBlocked(
                2.0f, 2.0f, CombatantState.BodyRadius, -4.7f,
                -4.7f + CombatantState.StepHeight, CombatantState.BodyHeight),
                "The plinth corner outside its octagon must not use the old square AABB.");
            Assert.IsTrue(grid.IsBlocked(
                10f, 1.5f, CombatantState.BodyRadius, 8.2f,
                8.2f + CombatantState.StepHeight, CombatantState.BodyHeight),
                "The east catwalk rail should stop a combatant standing on the catwalk.");
            Assert.IsFalse(grid.IsBlocked(
                10f, 0f, CombatantState.BodyRadius, 0f,
                CombatantState.StepHeight, CombatantState.BodyHeight),
                "The elevated catwalk spoke should not block movement at ground level underneath it.");
            Assert.AreEqual(8.2f, grid.SupportHeightAt(10f, 0f, 8.2f, 0.2f), 0.02f,
                "The catwalk spoke top at 8.2 m is a landing surface.");
            Assert.AreEqual(8.2f, grid.SupportHeightAt(24.25f, 0f, 8.2f, 0.2f), 0.02f,
                "The spoke must overlap the outer catwalk span with no fall gap.");
            Assert.IsFalse(grid.IsBlocked(
                24.48f, 0f, CombatantState.BodyRadius, 8.2f,
                8.2f + CombatantState.StepHeight, CombatantState.BodyHeight),
                "The outer catwalk inner rail must leave the spoke mouth open.");
            Assert.IsFalse(grid.IsBlocked(
                2.8f, 2.8f, CombatantState.BodyRadius, 8.2f,
                8.2f + CombatantState.StepHeight, CombatantState.BodyHeight),
                "The turntable corner outside its octagon must not use the old square AABB.");
            Assert.IsFalse(grid.IsBlocked(
                26f, 1.0f, CombatantState.BodyRadius, 8.2f,
                8.2f + CombatantState.StepHeight, CombatantState.BodyHeight),
                "The outer catwalk span deck should be clear near the spoke mouth.");
            Assert.IsTrue(grid.IsBlocked(
                -30.75f, -18.25f, CombatantState.BodyRadius, 0f,
                CombatantState.StepHeight, CombatantState.BodyHeight),
                "A diagonal perimeter rail should block along its real diagonal face.");
            Assert.IsFalse(grid.IsBlocked(
                -28.25f, -16.25f, CombatantState.BodyRadius, 0f,
                CombatantState.StepHeight, CombatantState.BodyHeight),
                "The empty corner of a diagonal rail's AABB must not be solid.");

            // Third-person camera sits close to the hero (GDD 4.1 boom ~4.2 m).
            CombatantState player = bootstrap.Simulation.Find(0);
            Assert.NotNull(player);
            Camera camera = Camera.main;
            Assert.NotNull(camera);
            var pivot = new Vector3(player.Position.X, player.Position.Y + 1.55f, player.Position.Z);
            var flat = new Vector2(camera.transform.position.x - pivot.x, camera.transform.position.z - pivot.z);
            Assert.That(flat.magnitude, Is.InRange(3.6f, 4.6f), $"Camera boom is {flat.magnitude:0.00} m horizontally.");
        }

        [UnityTest]
        public IEnumerator Bootstrap_HumansSupportSidearmSwapAndMeleeAnimation()
        {
            yield return null;

            MatchBootstrap bootstrap = Object.FindAnyObjectByType<MatchBootstrap>();
            if (bootstrap is null)
            {
                var root = new GameObject("Test Match");
                bootstrap = root.AddComponent<MatchBootstrap>();
                yield return null;
            }

            yield return WaitForSimulation(bootstrap);
            yield return null;

            CombatantHuman[] humans = bootstrap.GetComponentsInChildren<CombatantHuman>(true);
            Assert.Greater(humans.Length, 0, "Expected humanoid views to probe.");
            CombatantHuman human = humans[0];

            human.MountWeaponFor("weapon.m1_tap");
            Assert.AreEqual("weapon.m1_tap", human.MountedWeaponId);
            Assert.AreEqual("(procedural)", human.MountedWeaponResource, "M1 Tap should use the procedural sidearm placeholder.");
            Assert.IsNotNull(human.WeaponInstance);
            Assert.IsTrue(human.TryGetMuzzle(out _), "The procedural sidearm should expose a muzzle point.");

            human.MountWeaponFor("weapon.vk7_chatter");
            Assert.AreEqual("weapon.vk7_chatter", human.MountedWeaponId);
            Assert.AreEqual("Weapons/VK7_Chatter", human.MountedWeaponResource);

            human.MountWeaponFor("weapon.pocket_storm");
            Assert.AreEqual("weapon.pocket_storm", human.MountedWeaponId, "Primaries should remount through their grip profile.");
            Assert.AreEqual("Weapons/Pocket_Storm", human.MountedWeaponResource);
            Assert.IsTrue(human.TryGetMuzzle(out _), "The Pocket Storm prefab should expose a muzzle point.");

            human.MountWeaponFor("weapon.pulsebow");
            Assert.AreEqual("weapon.pulsebow", human.MountedWeaponId, "The Pulsebow should mount its own prototype prefab.");
            Assert.AreEqual("Weapons/Pulsebow", human.MountedWeaponResource);
            Assert.IsTrue(human.TryGetMuzzle(out _), "The vertical Pulsebow prefab should still expose a muzzle point.");

            human.MountWeaponFor("weapon.lobber");
            Assert.AreEqual("weapon.lobber", human.MountedWeaponId, "The Lobber should mount its own prototype prefab.");
            Assert.AreEqual("Weapons/Lobber", human.MountedWeaponResource);
            Assert.IsNotNull(human.WeaponInstance);
            Assert.IsTrue(human.TryGetMuzzle(out _), "The Lobber prefab should expose a muzzle point.");

            Animator animator = human.animator;
            Assert.IsNotNull(animator);
            Assert.IsNotNull(animator.runtimeAnimatorController);
            bool hasMelee = false;
            bool hasStep = false;
            bool hasSpeed = false;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.name == "Melee") hasMelee = true;
                else if (parameter.name == "MeleeStep") hasStep = true;
                else if (parameter.name == "MeleeSpeed") hasSpeed = true;
            }

            Assert.IsTrue(hasMelee && hasStep && hasSpeed, "Animator should expose Melee, MeleeStep and MeleeSpeed.");

            // Let the next SyncViews restore the authoritative primary weapon.
            yield return null;
        }

        [UnityTest]
        public IEnumerator TouchControls_ExposeSwapAndMeleeButtons()
        {
            yield return null;

            var touch = new TouchControls();
            FieldInfo buttonsField = typeof(TouchControls).GetField(
                "_buttons", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(buttonsField);
            var buttons = buttonsField!.GetValue(touch) as System.Array;
            Assert.NotNull(buttons);

            var labels = new System.Collections.Generic.List<string>();
            foreach (object button in buttons!)
            {
                FieldInfo labelField = button.GetType().GetField("Label");
                Assert.NotNull(labelField);
                labels.Add((string)labelField!.GetValue(button)!);
            }

            CollectionAssert.Contains(labels, "SWAP");
            CollectionAssert.Contains(labels, "MELEE");
            Assert.IsFalse(touch.ConsumeSwap());
            Assert.IsFalse(touch.ConsumeMelee());
            yield return null;
        }

        [UnityTest]
        public IEnumerator Bootstrap_AllBotMatchAdvancesMovesAndFiresAtSelectedDifficulty()
        {
            yield return null;

            foreach (MatchBootstrap existing in Object.FindObjectsByType<MatchBootstrap>(FindObjectsSortMode.None))
            {
                Object.Destroy(existing.gameObject);
            }
            foreach (MainMenuBootstrap existingMenu in Object.FindObjectsByType<MainMenuBootstrap>(FindObjectsSortMode.None))
            {
                Object.Destroy(existingMenu.gameObject);
            }
            yield return null;
            yield return null;

            AppSettings.Initialize();
            BotDifficulty previousDifficulty = AppSettings.BotDifficulty;
            var root = new GameObject("Test Bot Match");
            root.SetActive(false);
            MatchBootstrap match = root.AddComponent<MatchBootstrap>();
            match.playerControlled = false;
            AppSettings.BotDifficulty = BotDifficulty.Hard;
            root.SetActive(true);

            try
            {
                yield return WaitForSimulation(match);

                MatchSimulation simulation = match.Simulation;
                Assert.NotNull(simulation);
                Assert.AreEqual(8, simulation.Combatants.Count);

                FieldInfo difficultyField = typeof(MatchBootstrap).GetField(
                    "_botDifficulty",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(difficultyField, "MatchBootstrap should snapshot the selected bot tier.");
                Assert.AreEqual(
                    BotDifficulty.Hard,
                    difficultyField!.GetValue(match),
                    "The match should snapshot AppSettings.BotDifficulty when it starts.");

                int startTick = simulation.TickCount;
                float startX = simulation.Combatants[0].Position.X;
                float startZ = simulation.Combatants[0].Position.Z;
                float startHealth = simulation.Combatants[0].Health.CurrentHealth;
                bool anyMoved = false;
                bool anyHealthChanged = false;
                float deadline = Time.realtimeSinceStartup + 10f;

                while (simulation.TickCount < startTick + 45 && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    foreach (CombatantState combatant in simulation.Combatants)
                    {
                        Assert.IsTrue(float.IsFinite(combatant.Position.X)
                                      && float.IsFinite(combatant.Position.Y)
                                      && float.IsFinite(combatant.Position.Z),
                            $"{combatant.Name} has a non-finite position after bot ticks.");
                        Assert.IsTrue(float.IsFinite(combatant.Health.CurrentHealth));
                        if (combatant.Position.X != combatant.SpawnPoint.X
                            || combatant.Position.Z != combatant.SpawnPoint.Z)
                        {
                            anyMoved = true;
                        }
                    }

                    CombatantState first = simulation.Combatants[0];
                    if (first.Health.CurrentHealth != startHealth) anyHealthChanged = true;
                }

                Assert.Greater(
                    simulation.TickCount,
                    startTick,
                    "An all-bot match should keep ticking in Play mode.");
                bool anyMovedFromSnapshot = anyMoved
                    || simulation.Combatants[0].Position.X != startX
                    || simulation.Combatants[0].Position.Z != startZ;
                Assert.IsTrue(
                    anyMovedFromSnapshot || anyHealthChanged,
                    "All-bot driving should move combatants or resolve damage within 1.5 s.");
            }
            finally
            {
                AppSettings.BotDifficulty = previousDifficulty;
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator MainMenu_StartsSoloMatchPausesAndReturnsToMenu()
        {
            // Earlier tests in the same play session may have spawned a match.
            foreach (MatchBootstrap existing in Object.FindObjectsByType<MatchBootstrap>(FindObjectsSortMode.None))
            {
                Object.Destroy(existing.gameObject);
            }
            foreach (MainMenuBootstrap existingMenu in Object.FindObjectsByType<MainMenuBootstrap>(FindObjectsSortMode.None))
            {
                Object.Destroy(existingMenu.gameObject);
            }
            yield return null;
            yield return null;

            // Menu Awake applies the saved preset; restore the editor's active
            // quality asset afterwards so the test leaves no project diff.
            object[] qualityBefore = CaptureQuality();
            var root = new GameObject("Test Main Menu");
            MainMenuBootstrap menu = root.AddComponent<MainMenuBootstrap>();
            yield return null;

            Assert.IsTrue(menu.MenuVisible, "The menu should be visible before PLAY.");
            menu.StartSoloMatch();
            yield return null;

            MatchBootstrap match = Object.FindAnyObjectByType<MatchBootstrap>();
            Assert.NotNull(match, "PLAY should spawn the match bootstrap.");
            Assert.IsFalse(menu.MenuVisible, "The menu should hide while a match is running.");

            yield return WaitForSimulation(match);
            Assert.NotNull(match.Simulation);
            Assert.AreEqual(8, match.Simulation.Combatants.Count);

            // Pausing freezes the authoritative simulation clock.
            MethodInfo setPaused = typeof(MatchBootstrap).GetMethod(
                "SetPaused", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(setPaused);
            setPaused!.Invoke(match, new object[] { true });
            int before = match.Simulation.TickCount;
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(before, match.Simulation.TickCount, "A paused match must not tick.");
            setPaused.Invoke(match, new object[] { false });
            yield return new WaitForSeconds(0.2f);
            Assert.Greater(match.Simulation.TickCount, before, "Resuming should restart the match clock.");

            // Main Menu destroys the match and brings the front-end back.
            match.ExitToMenu();
            yield return null;
            yield return null;

            Assert.IsTrue(menu.MenuVisible, "The menu should return after Main Menu.");
            Assert.IsTrue(match == null, "The match object should be gone after Main Menu.");
            Assert.IsNull(Object.FindAnyObjectByType<MatchBootstrap>(), "No other match should remain.");

            Object.Destroy(root);
            yield return null;
            RestoreQuality(qualityBefore);
        }

        private static object[] CaptureQuality() => new object[]
        {
            QualitySettings.shadows,
            QualitySettings.shadowResolution,
            QualitySettings.shadowDistance,
            QualitySettings.shadowCascades,
            QualitySettings.antiAliasing,
            QualitySettings.pixelLightCount,
            QualitySettings.lodBias,
            QualitySettings.globalTextureMipmapLimit,
            QualitySettings.anisotropicFiltering,
            QualitySettings.realtimeReflectionProbes,
            QualitySettings.vSyncCount,
            Application.targetFrameRate
        };

        private static void RestoreQuality(object[] q)
        {
            QualitySettings.shadows = (ShadowQuality)q[0];
            QualitySettings.shadowResolution = (ShadowResolution)q[1];
            QualitySettings.shadowDistance = (float)q[2];
            QualitySettings.shadowCascades = (int)q[3];
            QualitySettings.antiAliasing = (int)q[4];
            QualitySettings.pixelLightCount = (int)q[5];
            QualitySettings.lodBias = (float)q[6];
            QualitySettings.globalTextureMipmapLimit = (int)q[7];
            QualitySettings.anisotropicFiltering = (AnisotropicFiltering)q[8];
            QualitySettings.realtimeReflectionProbes = (bool)q[9];
            QualitySettings.vSyncCount = (int)q[10];
            Application.targetFrameRate = (int)q[11];
        }

        private static IEnumerator WaitForSimulation(MatchBootstrap bootstrap)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (bootstrap.Simulation is null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
        }
    }
}

