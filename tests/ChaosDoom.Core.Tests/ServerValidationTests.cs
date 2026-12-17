using ChaosDoom.Core.Security;

namespace ChaosDoom.Core.Tests;

public sealed class ServerValidationTests
{
    [Fact]
    public void Movement_AllowsWithinToleranceAndRejectsTeleport()
    {
        const float tick = 1f / 30f;

        Assert.True(ServerValidation.IsMovementAllowed(0.25f, 6.2f, tick));
        Assert.False(ServerValidation.IsMovementAllowed(0.27f, 6.2f, tick));
    }

    [Fact]
    public void FireRate_RejectsFasterThanWeaponAllows()
    {
        Assert.True(ServerValidation.IsFireRateAllowed(0.1f, 600f));
        Assert.False(ServerValidation.IsFireRateAllowed(0.09f, 600f));
    }

    [Fact]
    public void Range_AllowsOneMeterOfTolerance()
    {
        Assert.True(ServerValidation.IsRangeAllowed(46f, 45f));
        Assert.False(ServerValidation.IsRangeAllowed(47f, 45f));
    }

    [Fact]
    public void Cooldown_AllowsSmallNetworkTolerance()
    {
        Assert.True(ServerValidation.IsCooldownElapsed(7.9f, 8f));
        Assert.False(ServerValidation.IsCooldownElapsed(7.5f, 8f));
    }

    [Fact]
    public void ClampDamage_CapsAtWeaponMaximum()
    {
        Assert.Equal(80f, ServerValidation.ClampDamage(500f, 80f), 4);
        Assert.Equal(40f, ServerValidation.ClampDamage(40f, 80f), 4);
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ServerValidation.IsMovementAllowed(-1f, 6.2f, 1f / 30f));
        Assert.Throws<ArgumentOutOfRangeException>(() => ServerValidation.IsFireRateAllowed(0.1f, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => ServerValidation.IsRangeAllowed(-1f, 45f));
    }
}
