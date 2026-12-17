using ChaosDoom.Core.Progression;

namespace ChaosDoom.Core.Tests;

public sealed class ProgressionTests
{
    [Theory]
    [InlineData(1, 200)]
    [InlineData(10, 470)]
    [InlineData(50, 1670)]
    [InlineData(99, 3140)]
    [InlineData(100, 0)]
    public void AccountXpToNext_MatchesCurve(int level, int expected)
    {
        Assert.Equal(expected, AccountProgression.XpToNext(level));
    }

    [Fact]
    public void AccountTotalToMax_Is165330()
    {
        Assert.Equal(165_330L, AccountProgression.TotalXpToReach(AccountProgression.MaxLevel));
    }

    [Fact]
    public void AccountProgress_FromTotalXp()
    {
        AccountProgress start = AccountProgression.FromTotalXp(0);
        Assert.Equal(1, start.Level);
        Assert.Equal(0, start.XpIntoLevel);
        Assert.Equal(200, start.XpForNextLevel);

        AccountProgress level2 = AccountProgression.FromTotalXp(200);
        Assert.Equal(2, level2.Level);
        Assert.Equal(0, level2.XpIntoLevel);

        AccountProgress max = AccountProgression.FromTotalXp(165_330);
        Assert.Equal(100, max.Level);
        Assert.True(max.IsMaxLevel);
        Assert.Equal(1f, max.LevelProgress01);
    }

    [Fact]
    public void AccountProgress_ClampsOverflowAtMax()
    {
        AccountProgress max = AccountProgression.FromTotalXp(10_000_000);
        Assert.Equal(100, max.Level);
        Assert.True(max.IsMaxLevel);
    }

    [Fact]
    public void HeroMasteryTotal_Is41800()
    {
        Assert.Equal(41_800L, MasteryProgression.HeroTotalToMax());
        Assert.Equal(0, MasteryProgression.HeroXpToNext(20));
    }

    [Fact]
    public void WeaponMasteryTotal_Is52250()
    {
        Assert.Equal(52_250L, MasteryProgression.WeaponTotalToMax());
        Assert.Equal(0, MasteryProgression.WeaponXpToNext(20));
    }

    [Fact]
    public void ChaosPass_TierBoundaries()
    {
        Assert.Equal(0, ChaosPass.TiersFromXp(0));
        Assert.Equal(1, ChaosPass.TiersFromXp(2500));
        Assert.Equal(25, ChaosPass.TiersFromXp(62_500));
        Assert.Equal(50, ChaosPass.TiersFromXp(125_000));
        Assert.Equal(50, ChaosPass.TiersFromXp(999_999));
        Assert.Equal(125_000L, ChaosPass.TotalXp);
    }

    [Fact]
    public void ChaosPass_ProgressSnapshot()
    {
        ChaosPassProgress progress = ChaosPass.FromXp(62_600);
        Assert.Equal(25, progress.Tier);
        Assert.Equal(100L, progress.XpIntoCurrentTier);
        Assert.Equal(25, progress.TiersRemaining);
        Assert.Equal(2400L, ChaosPass.XpForNextTier(62_600));

        ChaosPassProgress complete = ChaosPass.FromXp(125_000);
        Assert.True(complete.IsComplete);
        Assert.Equal(0, complete.TiersRemaining);
        Assert.Equal(0L, ChaosPass.XpForNextTier(125_000));
    }
}
