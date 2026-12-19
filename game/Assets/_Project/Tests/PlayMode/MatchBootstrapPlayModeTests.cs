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

            // Sunken pit floor and under-plaza corridor.
            Assert.AreEqual(-4.7f, grid.HeightAt(-3.25f, 3.25f), 0.03f, "Pit floor should sit at -4.7 m.");
            Assert.AreEqual(0f, grid.HeightAt(24f, 0f), 0.03f, "Lane ground should stay at 0 m.");

            // Pit ramp rises from the corridor toward the lane (two sides).
            Assert.AreEqual(-4.27f, grid.HeightAt(11.25f, 0.25f), 0.03f, "Ramp foot should be reachable from the pit.");
            Assert.Greater(grid.HeightAt(13.25f, 0.25f), -3.7f, "Ramp should climb toward the lane.");
            Assert.Greater(grid.HeightAt(16.25f, 0.25f), -0.5f, "Upper ramp should be near lane level.");
            Assert.AreEqual(grid.HeightAt(13.25f, 0.25f), grid.HeightAt(-13.25f, -0.25f), 0.001f, "Both pit ramps should mirror.");

            // Plaza deck is a box over the lowered corridor: walkable on top, open beneath.
            Assert.AreEqual(0f, grid.SupportHeightAt(8.25f, 0.25f, 0f, CombatantState.StepHeight), 0.03f);
            Assert.IsFalse(grid.IsBlocked(
                8.25f, 0.25f, CombatantState.BodyRadius, -4.7f,
                -4.7f + CombatantState.StepHeight, CombatantState.BodyHeight),
                "The corridor under the plaza deck should be walkable.");

            // Floating crane arm, catwalk, magnet container and press are solid boxes.
            Assert.GreaterOrEqual(grid.BoxCount, 25, "Crane, catwalk, plaza, magnet and press boxes should be baked.");
            Assert.IsTrue(grid.IsBlocked(
                8f, 0f, CombatantState.BodyRadius, 9.5f,
                9.5f + CombatantState.StepHeight, CombatantState.BodyHeight),
                "The crane arm should stop a combatant at its height.");
            Assert.IsFalse(grid.IsBlocked(
                8f, 0f, CombatantState.BodyRadius, 0f,
                CombatantState.StepHeight, CombatantState.BodyHeight),
                "The crane arm should not block movement at ground level underneath it.");

            // Third-person camera sits close to the hero (GDD 4.1 boom ~4.2 m).
            CombatantState player = bootstrap.Simulation.Find(0);
            Assert.NotNull(player);
            Camera camera = Camera.main;
            Assert.NotNull(camera);
            var pivot = new Vector3(player.Position.X, player.Position.Y + 1.55f, player.Position.Z);
            var flat = new Vector2(camera.transform.position.x - pivot.x, camera.transform.position.z - pivot.z);
            Assert.That(flat.magnitude, Is.InRange(3.6f, 4.6f), $"Camera boom is {flat.magnitude:0.00} m horizontally.");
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

