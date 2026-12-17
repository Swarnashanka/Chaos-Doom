using ChaosDoom.Core.Combat;

namespace ChaosDoom.Core.Tests;

public sealed class CombatMathTests
{
    [Fact]
    public void ShotsToKill_RoundsUp()
    {
        Assert.Equal(15, CombatMath.ShotsToKill(200f, 14f));
        Assert.Equal(10, CombatMath.ShotsToKill(200f, 20f));
        Assert.Equal(0, CombatMath.ShotsToKill(0f, 14f));
        Assert.Equal(int.MaxValue, CombatMath.ShotsToKill(100f, 0f));
    }

    [Theory]
    [InlineData(200f, 14f, 600f, 1.4f)]
    [InlineData(200f, 9f, 900f, 1.4667f)]
    [InlineData(200f, 42f, 180f, 1.3333f)]
    [InlineData(200f, 110f, 40f, 1.5f)]
    public void TimeToKill_MatchesDocs(float hp, float damage, float rpm, float expected)
    {
        float ttk = CombatMath.TimeToKill(hp, damage, rpm);
        Assert.Equal(expected, ttk, 3);
    }

    [Fact]
    public void TimeToKill_OneShotReturnsFirstShotDelay()
    {
        Assert.Equal(0.2f, CombatMath.TimeToKill(100f, 150f, 40f, firstShotDelaySeconds: 0.2f), 4);
    }

    [Fact]
    public void RangeFalloff_IsFlatInsideOptimalAndReachesMinimumAtMax()
    {
        Assert.Equal(42f, CombatMath.RangeFalloff(42f, 35f, 35f, 55f, 0.75f), 4);
        Assert.Equal(31.5f, CombatMath.RangeFalloff(42f, 55f, 35f, 55f, 0.75f), 4);
        Assert.Equal(31.5f, CombatMath.RangeFalloff(42f, 100f, 35f, 55f, 0.75f), 4);

        float midpoint = CombatMath.RangeFalloff(42f, 45f, 35f, 55f, 0.75f);
        Assert.Equal(42f * 0.875f, midpoint, 4);
    }

    [Fact]
    public void HeadshotDamage_AppliesMultiplier()
    {
        Assert.Equal(21f, CombatMath.HeadshotDamage(14f, 1.5f), 4);
        Assert.Equal(192.5f, CombatMath.HeadshotDamage(110f, 1.75f), 4);
        Assert.Throws<ArgumentOutOfRangeException>(() => CombatMath.HeadshotDamage(10f, 0.9f));
    }

    [Fact]
    public void ExplosionDamage_ZeroAtEdgeAndFallsOff()
    {
        const float max = 80f;
        const float core = 1f;
        const float radius = 4f;
        const float minimumPercent = 0.2f;

        Assert.Equal(80f, CombatMath.ExplosionDamage(max, 0f, core, radius, minimumPercent), 4);
        Assert.Equal(80f, CombatMath.ExplosionDamage(max, core, core, radius, minimumPercent), 4);
        Assert.Equal(0f, CombatMath.ExplosionDamage(max, radius, core, radius, minimumPercent), 4);
        Assert.Equal(0f, CombatMath.ExplosionDamage(max, 10f, core, radius, minimumPercent), 4);

        float halfway = CombatMath.ExplosionDamage(max, 2.5f, core, radius, minimumPercent);
        Assert.Equal(80f * MathF.Pow(0.5f, 1.1f), halfway, 4);
    }

    [Fact]
    public void ExplosionDamage_AppliesMinimumFloorNearEdge()
    {
        float nearEdge = CombatMath.ExplosionDamage(80f, 3.9f, 1f, 4f, 0.2f);
        Assert.Equal(16f, nearEdge, 4);
    }

    [Fact]
    public void ExplosionImpulse_ScalesWithMassAndCaps()
    {
        Assert.Equal(10f, CombatMath.ExplosionImpulse(10f, 0f, 1f, 4f, 80f), 4);
        Assert.Equal(5f, CombatMath.ExplosionImpulse(10f, 0f, 1f, 4f, 320f), 4);
        Assert.Equal(0f, CombatMath.ExplosionImpulse(10f, 4f, 1f, 4f, 80f), 4);
        Assert.Equal(18f, CombatMath.ExplosionImpulse(100f, 0f, 1f, 4f, 10f), 4);
    }

    [Fact]
    public void ResistanceAndScaling_AreClampedCorrectly()
    {
        Assert.Equal(75f, CombatMath.ApplyResistance(100f, 0.25f), 4);
        Assert.Equal(40f, CombatMath.ScaleDamage(100f, 0.4f), 4);
        Assert.Throws<ArgumentOutOfRangeException>(() => CombatMath.ApplyResistance(100f, 1.2f));
        Assert.Throws<ArgumentOutOfRangeException>(() => CombatMath.ScaleDamage(100f, -0.1f));
    }
}
