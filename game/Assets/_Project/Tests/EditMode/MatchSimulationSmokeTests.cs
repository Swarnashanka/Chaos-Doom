using System;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Replication;
using ChaosDoom.Core.Simulation;
using NUnit.Framework;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// Smoke tests that run the engine-independent core inside the Unity editor.
    /// They mirror a subset of the xUnit suite so a Unity-side compile or API
    /// regression cannot hide behind a green dotnet build.
    /// </summary>
    public sealed class MatchSimulationSmokeTests
    {
        [Test]
        public void DeterministicMatch_ProducesIdenticalHash()
        {
            Assert.AreEqual(RunScriptedMatch(seed: 7), RunScriptedMatch(seed: 7));
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentMatches()
        {
            Assert.AreNotEqual(RunScriptedMatch(seed: 1), RunScriptedMatch(seed: 2));
        }

        [Test]
        public void AbilityDamage_KillsTargetAndScores()
        {
            var simulation = new MatchSimulation(seed: 11);
            var caster = CreateCombatant(1, TdmMatch.TeamA, Vec3.Zero);
            var victim = CreateCombatant(2, TdmMatch.TeamB, new Vec3(0f, 0f, 5f));
            caster = AttachAbility(caster, AbilityEffect.Damage(999f));
            simulation.AddCombatant(caster);
            simulation.AddCombatant(victim);

            simulation.Tick(new[]
            {
                new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true),
                InputCommand.Idle(victim.Id)
            });

            Assert.IsFalse(victim.IsAlive);
            Assert.AreEqual(1, caster.Kills);
            Assert.AreEqual(1, simulation.Match.TeamAScore);
        }

        [Test]
        public void MovementAndJetpack_AdvanceDeterministically()
        {
            var simulation = new MatchSimulation(seed: 5);
            var runner = CreateCombatant(1, TdmMatch.TeamA, Vec3.Zero);
            simulation.AddCombatant(runner);

            var inputs = new[] { new InputCommand(1, 0f, 1f, 0f, 0f, jetpack: true) };
            for (int tick = 0; tick < 30; tick++) simulation.Tick(inputs);

            Assert.Greater(runner.Position.Z, 1f);
            Assert.Greater(runner.Position.Y, 0f);
            Assert.Less(runner.Jetpack.Fuel, runner.Jetpack.Capacity);
        }

        [Test]
        public void SnapshotDelta_ReconstructsKeyframe()
        {
            var simulation = new MatchSimulation(seed: 21, scoreLimit: 30, hitConeDegrees: 3f, headshotChance: 0.1f);
            AddRoster(simulation);

            for (int tick = 0; tick < 45; tick++) simulation.Tick(BuildInputs(tick, 4));
            MatchSnapshot baseline = SnapshotCapture.From(simulation);

            for (int tick = 45; tick < 90; tick++) simulation.Tick(BuildInputs(tick, 4));
            MatchSnapshot current = SnapshotCapture.From(simulation);

            MatchSnapshotDelta delta = SnapshotDelta.Compute(baseline, current);
            MatchSnapshot rebuilt = SnapshotDelta.Apply(
                baseline,
                SnapshotDelta.Decode(SnapshotDelta.Encode(delta)));

            CollectionAssert.AreEqual(SnapshotCodec.Encode(current), SnapshotCodec.Encode(rebuilt));
        }

        [Test]
        public void InputLog_ReplaysToSameHash()
        {
            var simulation = new MatchSimulation(seed: 33);
            AddRoster(simulation);

            var recorder = new MatchRecorder(simulation);
            for (int tick = 0; tick < 120; tick++) recorder.Tick(BuildInputs(tick, 4));

            InputLog log = InputLog.Decode(recorder.Log.Encode());
            var replay = new MatchSimulation(seed: 33);
            AddRoster(replay);

            Assert.AreEqual(simulation.StateHash(), ReplayRunner.Run(replay, log));
        }

        private static void AddRoster(MatchSimulation simulation)
        {
            for (int id = 1; id <= 4; id++)
            {
                bool teamA = id <= 2;
                var spawn = teamA
                    ? new Vec3(-12f, 0f, (id - 1) * 5f)
                    : new Vec3(12f, 0f, (id - 3) * 5f);
                simulation.AddCombatant(CreateCombatant(
                    id,
                    teamA ? TdmMatch.TeamA : TdmMatch.TeamB,
                    spawn));
            }
        }

        private static InputCommand[] BuildInputs(int tick, int count)
        {
            var inputs = new InputCommand[count];
            for (int i = 0; i < count; i++)
            {
                bool teamA = i < count / 2;
                inputs[i] = new InputCommand(
                    i + 1,
                    MathF.Sin((tick + i * 9) * 0.07f),
                    teamA ? 1f : -1f,
                    InputCommand.NormalizeYaw(tick * 6f + i * 90f),
                    0f,
                    fire: (tick + i) % 3 == 0);
            }

            return inputs;
        }

        private static CombatantState AttachAbility(CombatantState combatant, AbilityEffect effect)
        {
            var spec = new AbilitySpec(
                "ability.test.smoke",
                "Smoke Test",
                AbilitySlot.Ability1,
                AbilityCastType.Instant,
                cooldownSeconds: 5f,
                range: 10f,
                AbilityTargetType.Enemy,
                new[] { effect });

            return new CombatantState(
                combatant.Id,
                combatant.Team,
                combatant.HeroId,
                combatant.Name,
                combatant.Role,
                combatant.Health.MaxHealth,
                combatant.BaseSpeed,
                combatant.Weapon,
                combatant.SpawnPoint,
                abilities: new AbilityLoadout(ability1: spec));
        }

        private static CombatantState CreateCombatant(int id, int team, Vec3 spawn)
        {
            return new CombatantState(
                id,
                team,
                $"hero.test{id}",
                $"P{id}",
                HeroRole.Fighter,
                maxHealth: 200f,
                baseSpeed: 6.5f,
                weapon: new WeaponState(
                    "weapon.test",
                    "Test Weapon",
                    damage: 14f,
                    pellets: 1,
                    headshotMultiplier: 1.5f,
                    rangeOptimal: 25f,
                    rangeMax: 45f,
                    falloffMin: 0.6f,
                    roundsPerMinute: 600f,
                    magazineSize: 30,
                    reloadSeconds: 1.8f),
                spawnPoint: spawn);
        }

        private static uint RunScriptedMatch(int seed)
        {
            var simulation = new MatchSimulation(seed, scoreLimit: 30, hitConeDegrees: 3f, headshotChance: 0.1f);
            for (int id = 1; id <= 4; id++)
            {
                bool teamA = id <= 2;
                var spawn = teamA
                    ? new Vec3(-12f, 0f, (id - 1) * 5f)
                    : new Vec3(12f, 0f, (id - 3) * 5f);
                simulation.AddCombatant(CreateCombatant(
                    id,
                    teamA ? TdmMatch.TeamA : TdmMatch.TeamB,
                    spawn));
            }

            for (int tick = 0; tick < 180; tick++)
            {
                var inputs = new InputCommand[4];
                for (int i = 0; i < inputs.Length; i++)
                {
                    bool teamA = i < 2;
                    inputs[i] = new InputCommand(
                        i + 1,
                        MathF.Sin((tick + i * 9) * 0.07f),
                        teamA ? 1f : -1f,
                        InputCommand.NormalizeYaw(tick * 6f + i * 90f),
                        0f,
                        fire: (tick + i) % 3 == 0);
                }

                simulation.Tick(inputs);
            }

            return simulation.StateHash();
        }
    }
}
