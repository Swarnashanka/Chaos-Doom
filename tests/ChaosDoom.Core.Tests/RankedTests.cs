using ChaosDoom.Core.Progression;

namespace ChaosDoom.Core.Tests;

public sealed class RankedTests
{
    [Theory]
    [InlineData(0, RankTier.Bronze)]
    [InlineData(799, RankTier.Bronze)]
    [InlineData(800, RankTier.Silver)]
    [InlineData(1399, RankTier.Silver)]
    [InlineData(1400, RankTier.Gold)]
    [InlineData(1999, RankTier.Gold)]
    [InlineData(2000, RankTier.Platinum)]
    [InlineData(2599, RankTier.Platinum)]
    [InlineData(2600, RankTier.Diamond)]
    [InlineData(3199, RankTier.Diamond)]
    [InlineData(3200, RankTier.Chaos)]
    [InlineData(3699, RankTier.Chaos)]
    [InlineData(3700, RankTier.Doom)]
    [InlineData(9999, RankTier.Doom)]
    public void TierFromMmr_MatchesThresholds(int mmr, RankTier expected)
    {
        Assert.Equal(expected, Ranked.TierFromMmr(mmr));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(799, 1)]
    [InlineData(800, 3)]
    [InlineData(1399, 1)]
    [InlineData(1400, 3)]
    [InlineData(1999, 1)]
    [InlineData(3700, 0)]
    public void DivisionFromMmr_MapsToThreeDivisions(int mmr, int expected)
    {
        Assert.Equal(expected, Ranked.DivisionFromMmr(mmr));
    }

    [Fact]
    public void ExpectedScore_IsHalfAtEqualRating()
    {
        Assert.Equal(0.5f, Ranked.ExpectedScore(1500, 1500), 4);
        Assert.True(Ranked.ExpectedScore(1600, 1400) > 0.5f);
        Assert.True(Ranked.ExpectedScore(1400, 1600) < 0.5f);
    }

    [Fact]
    public void KFactor_DependsOnExperienceAndTier()
    {
        Assert.Equal(32, Ranked.KFactor(0, RankTier.Gold));
        Assert.Equal(32, Ranked.KFactor(19, RankTier.Diamond));
        Assert.Equal(24, Ranked.KFactor(20, RankTier.Gold));
        Assert.Equal(16, Ranked.KFactor(20, RankTier.Diamond));
        Assert.Equal(16, Ranked.KFactor(20, RankTier.Chaos));
    }

    [Fact]
    public void RatingDelta_EqualMatchIsSymmetric()
    {
        Assert.Equal(16, Ranked.RatingDelta(1500, 1500, 1f, 32));
        Assert.Equal(-16, Ranked.RatingDelta(1500, 1500, 0f, 32));
        Assert.Equal(0, Ranked.RatingDelta(1500, 1500, 0.5f, 32));
    }

    [Fact]
    public void ApplyMatchResult_NeverGoesNegative()
    {
        int after = Ranked.ApplyMatchResult(1500, 1500, won: true, rankedMatchesPlayed: 0, out int delta);
        Assert.Equal(16, delta);
        Assert.Equal(1516, after);

        int unchanged = Ranked.ApplyMatchResult(10, 3000, won: false, rankedMatchesPlayed: 30, out int floorDelta);
        Assert.Equal(0, floorDelta);
        Assert.Equal(10, unchanged);
        Assert.True(unchanged >= 0);
    }

    [Theory]
    [InlineData(1000, 1000)]
    [InlineData(2000, 1650)]
    [InlineData(3700, 2755)]
    public void SeasonReset_SoftResetsTowardFloor(int mmr, int expected)
    {
        Assert.Equal(expected, Ranked.SeasonReset(mmr));
    }

    [Fact]
    public void TeamRating_WeightsTopPlayer()
    {
        int rating = Ranked.TeamRating(new[] { 1000, 2000, 1500, 1500 });
        Assert.Equal(1800, rating);
    }

    [Fact]
    public void MmrRange_IsContiguous()
    {
        for (int i = 0; i < (int)RankTier.Doom; i++)
        {
            var current = Ranked.MmrRange((RankTier)i);
            var next = Ranked.MmrRange((RankTier)(i + 1));
            Assert.Equal(current.MaxExclusive, next.Min);
        }
    }
}
