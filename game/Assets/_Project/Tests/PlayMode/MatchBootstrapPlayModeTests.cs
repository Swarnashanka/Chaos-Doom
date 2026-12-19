using System.Collections;
using System.Linq;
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

