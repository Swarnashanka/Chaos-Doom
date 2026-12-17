using ChaosDoom.Core.Matchmaking;

namespace ChaosDoom.Core.Tests;

public sealed class MatchmakingTests
{
    [Fact]
    public void PerfectMatch_ScoresOne()
    {
        Assert.Equal(1f, MatchQuality.Score(0f, 0f, 0f), 4);
    }

    [Fact]
    public void Threshold_IsSixtyFiveHundredths()
    {
        float acceptable = MatchQuality.Score(50f, 80f, 0f);
        Assert.Equal(0.675f, acceptable, 4);
        Assert.True(MatchQuality.IsAcceptable(50f, 80f, 0f));

        float rejected = MatchQuality.Score(100f, 100f, 0f);
        Assert.Equal(0.5f, rejected, 4);
        Assert.False(MatchQuality.IsAcceptable(100f, 100f, 0f));
    }

    [Fact]
    public void PartySpread_AndWaitPenalty_ReduceScore()
    {
        float baseline = MatchQuality.Score(0f, 50f, 0f);
        float withParty = MatchQuality.Score(0f, 50f, 400f);
        float withWait = MatchQuality.Score(0f, 50f, 0f, 0.1f);

        Assert.True(withParty < baseline);
        Assert.True(withWait < baseline);
        Assert.Equal(baseline - 0.5f, withParty, 4);
        Assert.Equal(baseline - 0.1f, withWait, 4);
    }

    [Theory]
    [InlineData(0f, 100)]
    [InlineData(4.9f, 100)]
    [InlineData(5f, 150)]
    [InlineData(10f, 200)]
    [InlineData(60f, 400)]
    [InlineData(1000f, 400)]
    public void ExpandedSkillWindow_GrowsAndCaps(float waitSeconds, int expected)
    {
        Assert.Equal(expected, MatchQuality.ExpandedSkillWindow(waitSeconds));
    }

    [Fact]
    public void NegativeInputs_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MatchQuality.Score(-1f, 0f, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => MatchQuality.ExpandedSkillWindow(-1f));
    }
}
