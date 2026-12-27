using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Tests;

public sealed class FreeForAllTests
{
    [Fact]
    public void FreeForAll_TracksEachPlayerScoreSeparately()
    {
        var match = new TdmMatch(scoreLimit: 0, durationSeconds: 300f, freeForAll: true);

        match.RegisterKill(3);
        match.RegisterKill(3);
        match.RegisterKill(7);

        Assert.True(match.IsFreeForAll);
        Assert.Equal(2, match.ScoreOf(3));
        Assert.Equal(1, match.ScoreOf(7));
        Assert.Equal(0, match.ScoreOf(0));
        Assert.Equal(0, match.TeamAScore);
        Assert.Equal(0, match.TeamBScore);
    }

    [Fact]
    public void FreeForAll_TimeExpiry_MostKillsWins()
    {
        var match = new TdmMatch(scoreLimit: 0, durationSeconds: 300f, freeForAll: true);
        match.RegisterKill(11);
        match.RegisterKill(11);
        match.RegisterKill(4);

        match.Tick(299f);
        Assert.False(match.IsOver);

        match.Tick(1f);

        Assert.True(match.IsOver);
        Assert.Equal(11, match.WinningTeam);
        Assert.False(match.IsDraw);
    }

    [Fact]
    public void FreeForAll_TimeExpiry_TieIsDraw()
    {
        var match = new TdmMatch(scoreLimit: 0, durationSeconds: 300f, freeForAll: true);
        match.RegisterKill(1);
        match.RegisterKill(2);

        match.Tick(300f);

        Assert.True(match.IsOver);
        Assert.Null(match.WinningTeam);
        Assert.True(match.IsDraw);
    }

    [Fact]
    public void FreeForAll_TimeExpiry_NoKillsIsDraw()
    {
        var match = new TdmMatch(scoreLimit: 0, durationSeconds: 60f, freeForAll: true);

        match.Tick(60f);

        Assert.True(match.IsOver);
        Assert.True(match.IsDraw);
    }

    [Fact]
    public void FreeForAll_OptionalScoreLimit_EndsAtLimit()
    {
        var match = new TdmMatch(scoreLimit: 3, durationSeconds: 300f, freeForAll: true);
        match.RegisterKill(2);
        match.RegisterKill(2);
        match.RegisterKill(5);

        Assert.False(match.IsOver);

        match.RegisterKill(2);

        Assert.True(match.IsOver);
        Assert.Equal(2, match.WinningTeam);
        Assert.Equal(3, match.ScoreOf(2));
    }

    [Fact]
    public void FreeForAll_SelfKill_StaysAtZero()
    {
        var match = new TdmMatch(scoreLimit: 0, durationSeconds: 300f, freeForAll: true);
        match.RegisterKill(5);

        match.RegisterSelfKill(5);
        match.RegisterSelfKill(5);

        Assert.Equal(0, match.ScoreOf(5));
        Assert.Equal(0, match.ScoreOf(4));
    }

    [Fact]
    public void FreeForAll_EnvironmentalKill_DoesNotChangeScore()
    {
        var match = new TdmMatch(scoreLimit: 0, durationSeconds: 300f, freeForAll: true);

        match.RegisterEnvironmentalKill(5);

        Assert.Equal(0, match.ScoreOf(5));
    }

    [Fact]
    public void FreeForAll_NegativeTeamId_Throws()
    {
        var match = new TdmMatch(scoreLimit: 0, durationSeconds: 300f, freeForAll: true);

        Assert.Throws<ArgumentOutOfRangeException>(() => match.RegisterKill(-1));
    }

    [Fact]
    public void FreeForAll_Kill_CreditsKillerTeamAndDoesNotEndTimeBasedMatch()
    {
        var sim = new MatchSimulation(
            seed: 3,
            scoreLimit: 0,
            durationSeconds: 300f,
            hitConeDegrees: 2.5f,
            headshotChance: 0f,
            freeForAll: true);

        var attacker = TestCombatant.Create(3, 3, new Vec3(0f, 0f, 0f));
        var victim = TestCombatant.Create(4, 4, new Vec3(0f, 0f, 10f));
        sim.AddCombatant(attacker);
        sim.AddCombatant(victim);

        uint before = sim.StateHash();
        int creditedTeam = -1;
        sim.Killed += e => creditedTeam = e.ScoringTeam;

        var inputs = new[]
        {
            new InputCommand(attacker.Id, 0f, 0f, 0f, 0f, fire: true),
            InputCommand.Idle(victim.Id)
        };

        for (int tick = 0; tick < 90; tick++) sim.Tick(inputs);

        Assert.True(sim.IsFreeForAll);
        Assert.False(sim.IsOver);
        Assert.Null(sim.Match.WinningTeam);
        Assert.Equal(1, attacker.Kills);
        Assert.False(victim.IsAlive);
        Assert.Equal(1, sim.Match.ScoreOf(3));
        Assert.Equal(0, sim.Match.ScoreOf(4));
        Assert.Equal(0, sim.Match.TeamAScore);
        Assert.Equal(3, creditedTeam);
        Assert.Same(attacker, sim.FindByTeam(3));
        Assert.NotEqual(before, sim.StateHash());
    }

    [Fact]
    public void FreeForAll_SupportsSixteenUniqueCombatants()
    {
        var sim = new MatchSimulation(seed: 9, scoreLimit: 0, durationSeconds: 300f, freeForAll: true);

        for (int i = 0; i < 16; i++)
        {
            sim.AddCombatant(TestCombatant.Create(i, i, new Vec3(i * 2f - 15f, 0f, i * 1.5f - 11f)));
        }

        Assert.Equal(16, sim.Combatants.Count);
        Assert.Equal(16, sim.Combatants.Select(c => c.Team).Distinct().Count());
        for (int i = 0; i < 16; i++)
        {
            Assert.NotNull(sim.FindByTeam(i));
            Assert.Equal(i, sim.FindByTeam(i)!.Id);
        }
    }
}
