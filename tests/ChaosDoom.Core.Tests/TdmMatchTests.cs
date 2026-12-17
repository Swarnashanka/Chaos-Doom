using ChaosDoom.Core.Modes;

namespace ChaosDoom.Core.Tests;

public sealed class TdmMatchTests
{
    [Fact]
    public void ScoreLimit_EndsMatch()
    {
        var match = new TdmMatch(scoreLimit: 30);

        for (int i = 0; i < 30; i++) match.RegisterKill(TdmMatch.TeamA);

        Assert.True(match.IsOver);
        Assert.Equal(TdmMatch.TeamA, match.WinningTeam);
        Assert.Equal(30, match.TeamAScore);
        Assert.Equal(0f, match.RemainingSeconds, 4);
    }

    [Fact]
    public void TimerExpiry_HigherScoreWins()
    {
        var match = new TdmMatch(scoreLimit: 30, durationSeconds: 360f);
        match.RegisterKill(TdmMatch.TeamA);
        match.RegisterKill(TdmMatch.TeamA);
        match.RegisterKill(TdmMatch.TeamB);

        match.Tick(360f);

        Assert.True(match.IsOver);
        Assert.Equal(TdmMatch.TeamA, match.WinningTeam);
        Assert.False(match.IsDraw);
    }

    [Fact]
    public void TieAtTime_EntersSuddenDeath()
    {
        var match = new TdmMatch(scoreLimit: 30, durationSeconds: 360f, suddenDeathSeconds: 90f);
        match.RegisterKill(TdmMatch.TeamA);
        match.RegisterKill(TdmMatch.TeamB);

        match.Tick(360f);

        Assert.False(match.IsOver);
        Assert.True(match.IsSuddenDeath);
        Assert.Equal(90f, match.RemainingSeconds, 4);

        match.RegisterKill(TdmMatch.TeamB);

        Assert.True(match.IsOver);
        Assert.Equal(TdmMatch.TeamB, match.WinningTeam);
    }

    [Fact]
    public void SuddenDeathTimerExpiry_IsDraw()
    {
        var match = new TdmMatch(suddenDeathSeconds: 30f);
        match.Tick(360f);

        Assert.True(match.IsSuddenDeath);
        match.Tick(30f);

        Assert.True(match.IsOver);
        Assert.True(match.IsDraw);
        Assert.Null(match.WinningTeam);
    }

    [Fact]
    public void SelfKill_RemovesPoint()
    {
        var match = new TdmMatch();
        match.RegisterKill(TdmMatch.TeamA);

        match.RegisterSelfKill(TdmMatch.TeamA);

        Assert.Equal(0, match.TeamAScore);
    }

    [Fact]
    public void EnvironmentalKill_CreditsOtherTeam()
    {
        var match = new TdmMatch();

        match.RegisterEnvironmentalKill(TdmMatch.TeamA);

        Assert.Equal(0, match.TeamAScore);
        Assert.Equal(1, match.TeamBScore);
    }

    [Fact]
    public void Assists_DoNotChangeScore()
    {
        var match = new TdmMatch();
        match.RegisterAssist(TdmMatch.TeamA);

        Assert.Equal(0, match.TeamAScore);
        Assert.Equal(0, match.TeamBScore);
    }

    [Fact]
    public void KillsAfterMatchEnd_AreIgnored()
    {
        var match = new TdmMatch(scoreLimit: 1);
        match.RegisterKill(TdmMatch.TeamA);
        match.RegisterKill(TdmMatch.TeamB);

        Assert.True(match.IsOver);
        Assert.Equal(1, match.TeamAScore);
        Assert.Equal(0, match.TeamBScore);
    }

    [Fact]
    public void InvalidTeam_Throws()
    {
        var match = new TdmMatch();
        Assert.Throws<ArgumentOutOfRangeException>(() => match.RegisterKill(2));
    }
}
