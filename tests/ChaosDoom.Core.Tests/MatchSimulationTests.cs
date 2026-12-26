using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Tests;

public sealed class MatchSimulationTests
{
    [Fact]
    public void Determinism_IdenticalInputsProduceIdenticalHash()
    {
        Assert.Equal(RunScriptedMatch(seed: 7), RunScriptedMatch(seed: 7));
    }

    [Fact]
    public void Determinism_DifferentSeedsDiverge()
    {
        Assert.NotEqual(RunScriptedMatch(seed: 1), RunScriptedMatch(seed: 2));
    }

    [Fact]
    public void Kill_AwardsScoreKillAndDeath()
    {
        var sim = CreateDuel(out var attacker, out var victim);

        var inputs = new[]
        {
            new InputCommand(attacker.Id, 0f, 0f, 0f, 0f, fire: true),
            InputCommand.Idle(victim.Id)
        };

        for (int tick = 0; tick < 90; tick++) sim.Tick(inputs);

        Assert.Equal(1, sim.Match.TeamAScore);
        Assert.Equal(0, sim.Match.TeamBScore);
        Assert.Equal(1, attacker.Kills);
        Assert.Equal(1, victim.Deaths);
        Assert.False(victim.IsAlive);
        Assert.True(attacker.DamageDealt > 0f);
    }

    [Fact]
    public void ScoreLimit_EndsMatchAndDeclaresWinner()
    {
        var sim = new MatchSimulation(seed: 3, scoreLimit: 1, hitConeDegrees: 2.5f, headshotChance: 0f);
        var attacker = TestCombatant.Create(1, TdmMatch.TeamA, new Vec3(0f, 0f, 0f));
        var victim = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 10f));
        sim.AddCombatant(attacker);
        sim.AddCombatant(victim);

        var inputs = new[]
        {
            new InputCommand(attacker.Id, 0f, 0f, 0f, 0f, fire: true),
            InputCommand.Idle(victim.Id)
        };

        for (int tick = 0; tick < 120 && !sim.IsOver; tick++) sim.Tick(inputs);

        Assert.True(sim.IsOver);
        Assert.Equal(TdmMatch.TeamA, sim.Match.WinningTeam);
        Assert.Equal(1, sim.Match.TeamAScore);
    }

    [Fact]
    public void Respawn_AfterDelay_RestoresHealthAndProtection()
    {
        var sim = CreateDuel(out var attacker, out var victim);
        int respawns = 0;
        sim.Respawned += _ => respawns++;

        var firing = new[]
        {
            new InputCommand(attacker.Id, 0f, 0f, 0f, 0f, fire: true),
            InputCommand.Idle(victim.Id)
        };

        for (int tick = 0; tick < 90; tick++) sim.Tick(firing);
        Assert.False(victim.IsAlive);

        var idle = new[]
        {
            InputCommand.Idle(attacker.Id),
            InputCommand.Idle(victim.Id)
        };

        int guard = 0;
        while (!victim.IsAlive && guard++ < 400) sim.Tick(idle);

        Assert.True(respawns >= 1);
        Assert.True(victim.IsAlive);
        Assert.True(victim.ProtectionRemaining > 0f);

        float healthAfterSpawn = victim.Health.CurrentHealth;
        for (int tick = 0; tick < 30; tick++) sim.Tick(firing);
        Assert.Equal(healthAfterSpawn, victim.Health.CurrentHealth, 3);

        for (int tick = 0; tick < 90; tick++) sim.Tick(firing);
        Assert.True(victim.Health.CurrentHealth < healthAfterSpawn);
    }

    [Fact]
    public void Movement_MovesForwardAtBaseSpeed()
    {
        var sim = new MatchSimulation(seed: 5);
        var runner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, speed: 6.5f);
        sim.AddCombatant(runner);

        var inputs = new[] { new InputCommand(1, 0f, 1f, 0f, 0f) };
        for (int tick = 0; tick < 30; tick++) sim.Tick(inputs);

        Assert.Equal(6.5f, runner.Position.Z, 1);
        Assert.Equal(0f, runner.Position.X, 2);
        Assert.Equal(0f, runner.Position.Y, 3);
    }

    [Fact]
    public void Slow_ReducesMovementDistance()
    {
        var sim = new MatchSimulation(seed: 5);
        var runner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, speed: 6.5f);
        sim.AddCombatant(runner);
        runner.ApplyEffect(new StatusEffect(StatusEffectKind.Slow, 0.5f, 5f));

        var inputs = new[] { new InputCommand(1, 0f, 1f, 0f, 0f) };
        for (int tick = 0; tick < 30; tick++) sim.Tick(inputs);

        Assert.InRange(runner.Position.Z, 2.8f, 3.7f);
    }

    [Fact]
    public void Stun_PreventsMovement()
    {
        var sim = new MatchSimulation(seed: 5);
        var runner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, speed: 6.5f);
        sim.AddCombatant(runner);
        runner.ApplyEffect(new StatusEffect(StatusEffectKind.Stun, 0f, 5f));

        var inputs = new[] { new InputCommand(1, 0f, 1f, 0f, 0f) };
        for (int tick = 0; tick < 30; tick++) sim.Tick(inputs);

        Assert.Equal(0f, runner.Position.Z, 3);
    }

    [Fact]
    public void Jetpack_RaisesCombatantAndConsumesFuel()
    {
        var sim = new MatchSimulation(seed: 5);
        var flyer = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        sim.AddCombatant(flyer);
        float startingFuel = flyer.Jetpack.Fuel;

        var inputs = new[] { new InputCommand(1, 0f, 0f, 0f, 0f, jetpack: true) };
        for (int tick = 0; tick < 10; tick++) sim.Tick(inputs);

        Assert.True(flyer.Position.Y > 1f);
        Assert.True(flyer.Jetpack.Fuel < startingFuel);
    }

    [Fact]
    public void DamageResistance_ReducesAppliedDamage()
    {
        var combatant = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, resistance: 0.2f);

        float applied = combatant.ApplyDamage(100f);

        Assert.Equal(80f, applied, 3);
        Assert.Equal(120f, combatant.Health.CurrentHealth, 3);
    }

    [Fact]
    public void Weaken_IncreasesIncomingDamage()
    {
        var combatant = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        combatant.ApplyEffect(new StatusEffect(StatusEffectKind.Weaken, 0.5f, 2f));

        float applied = combatant.ApplyDamage(100f);

        Assert.Equal(150f, applied, 3);
        Assert.Equal(50f, combatant.Health.CurrentHealth, 3);
    }

    [Fact]
    public void Damage_BuildsUltimateCharge()
    {
        var combatant = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        combatant.ApplyDamage(100f);

        Assert.Equal(50f, combatant.UltimateCharge, 3);
        Assert.False(combatant.UltimateReady);

        combatant.AddUltimateCharge(150f);
        Assert.True(combatant.UltimateReady);
        Assert.True(combatant.TryConsumeUltimate());
        Assert.Equal(0f, combatant.UltimateCharge, 3);
    }

    [Fact]
    public void Tick_AfterMatchEnd_IsIgnored()
    {
        var sim = new MatchSimulation(seed: 3, scoreLimit: 1);
        var attacker = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        var victim = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 10f));
        sim.AddCombatant(attacker);
        sim.AddCombatant(victim);

        var inputs = new[]
        {
            new InputCommand(1, 0f, 0f, 0f, 0f, fire: true),
            InputCommand.Idle(2)
        };

        for (int tick = 0; tick < 120 && !sim.IsOver; tick++) sim.Tick(inputs);
        int ticksAtEnd = sim.TickCount;

        sim.Tick(inputs);

        Assert.Equal(ticksAtEnd, sim.TickCount);
    }

    [Fact]
    public void DuplicateCombatantId_Throws()
    {
        var sim = new MatchSimulation(seed: 1);
        sim.AddCombatant(TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero));

        Assert.Throws<ArgumentException>(() =>
            sim.AddCombatant(TestCombatant.Create(1, TdmMatch.TeamB, Vec3.Zero)));
    }

    [Fact]
    public void StateHash_ChangesWhenStateChanges()
    {
        var sim = new MatchSimulation(seed: 1);
        sim.AddCombatant(TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero));

        uint before = sim.StateHash();
        sim.Tick(new[] { new InputCommand(1, 0f, 1f, 0f, 0f) });

        Assert.NotEqual(before, sim.StateHash());
    }

    private static MatchSimulation CreateDuel(out CombatantState attacker, out CombatantState victim)
    {
        var sim = new MatchSimulation(seed: 3, scoreLimit: 30, hitConeDegrees: 2.5f, headshotChance: 0f);
        attacker = TestCombatant.Create(1, TdmMatch.TeamA, new Vec3(0f, 0f, 0f));
        victim = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 10f));
        sim.AddCombatant(attacker);
        sim.AddCombatant(victim);
        return sim;
    }

    private static uint RunScriptedMatch(int seed)
    {
        var sim = new MatchSimulation(seed, scoreLimit: 30, hitConeDegrees: 3f, headshotChance: 0.1f);
        for (int id = 1; id <= 4; id++)
        {
            bool teamA = id <= 2;
            var spawn = teamA
                ? new Vec3(-12f, 0f, (id - 1) * 5f)
                : new Vec3(12f, 0f, (id - 3) * 5f);
            sim.AddCombatant(TestCombatant.Create(
                id,
                teamA ? TdmMatch.TeamA : TdmMatch.TeamB,
                spawn,
                weapon: TestWeapon.Create(spreadDegrees: 1.5f)));
        }

        for (int tick = 0; tick < 180; tick++)
        {
            var inputs = new InputCommand[4];
            for (int i = 0; i < inputs.Length; i++)
            {
                bool teamA = i < 2;
                float moveX = MathF.Sin((tick + i * 9) * 0.07f);
                inputs[i] = new InputCommand(
                    i + 1,
                    moveX,
                    teamA ? 1f : -1f,
                    InputCommand.NormalizeYaw(tick * 6f + i * 90f),
                    0f,
                    fire: (tick + i) % 3 == 0);
            }

            sim.Tick(inputs);
        }

        return sim.StateHash();
    }
}

internal static class TestCombatant
{
    public static CombatantState Create(
        int id,
        int team,
        Vec3 spawn,
        float maxHealth = 200f,
        float speed = 6.5f,
        float resistance = 0f,
        WeaponState? weapon = null,
        AbilityLoadout? abilities = null,
        float maxShield = 0f,
        GrenadeKind grenadeKind = GrenadeKind.Frag)
    {
        return new CombatantState(
            id,
            team,
            $"hero.test{id}",
            $"P{id}",
            HeroRole.Fighter,
            maxHealth,
            speed,
            weapon ?? TestWeapon.Create(),
            spawn,
            resistance,
            abilities: abilities,
            maxShield: maxShield,
            grenadeKind: grenadeKind);
    }
}
