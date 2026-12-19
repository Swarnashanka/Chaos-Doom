using ChaosDoom.Core.Movement;

namespace ChaosDoom.Core.Tests;

public sealed class MovementTests
{
    [Fact]
    public void JumpHeight_MatchesDesignTarget()
    {
        Assert.Equal(1.26025f, MovementMath.JumpHeight(7.1f, 20f), 4);
    }

    [Fact]
    public void JumpAirtime_MatchesDesignTarget()
    {
        Assert.Equal(0.71f, MovementMath.JumpAirtime(7.1f, 20f), 4);
    }

    [Fact]
    public void MaxStepDistance_UsesTolerance()
    {
        float step = MovementMath.MaxStepDistance(6.2f, 1f / 30f);
        Assert.Equal(6.2f * (1f / 30f) * 1.25f, step, 4);
    }

    [Fact]
    public void DodgeSpeed_IsDistanceOverDuration()
    {
        Assert.Equal(14.2857f, MovementMath.DodgeSpeed(5f, 0.35f), 4);
    }

    [Fact]
    public void Jetpack_DrainsAtConsumptionRate()
    {
        var jetpack = new JetpackState();
        bool thrusting = jetpack.Tick(1f, thrustRequested: true, grounded: false);

        Assert.True(thrusting);
        Assert.Equal(50f, jetpack.Fuel, 4);
        Assert.True(jetpack.IsThrusting);
    }

    [Fact]
    public void Jetpack_FullBurnLastsTwoSeconds()
    {
        var jetpack = new JetpackState();

        int burnTicks = 0;
        while (jetpack.Tick(1f / 30f, thrustRequested: true, grounded: false))
        {
            burnTicks++;
        }

        // Float rounding can leave a tiny sliver for one extra tick.
        Assert.InRange(burnTicks, 60, 61);
        Assert.True(jetpack.IsEmpty);
        Assert.Equal(0f, jetpack.Fuel, 4);
    }

    [Fact]
    public void Jetpack_GroundRegenWaitsForDelay()
    {
        var jetpack = new JetpackState();
        jetpack.Tick(1f, thrustRequested: true, grounded: false);
        Assert.Equal(50f, jetpack.Fuel, 4);

        jetpack.Tick(0.8f, thrustRequested: false, grounded: true);
        Assert.Equal(50f, jetpack.Fuel, 4);

        jetpack.Tick(1f, thrustRequested: false, grounded: true);
        Assert.Equal(64f, jetpack.Fuel, 4);
    }

    [Fact]
    public void Jetpack_AirRegenIsSlowerAndDelayed()
    {
        var jetpack = new JetpackState();
        jetpack.Tick(1f, thrustRequested: true, grounded: false);

        jetpack.Tick(1.5f, thrustRequested: false, grounded: false);
        Assert.Equal(50f, jetpack.Fuel, 4);

        jetpack.Tick(1f, thrustRequested: false, grounded: false);
        Assert.Equal(55f, jetpack.Fuel, 4);
    }

    [Fact]
    public void Jetpack_EmptyFuelCannotThrust()
    {
        var jetpack = new JetpackState(startingFuel: 0f);

        Assert.False(jetpack.Tick(0.1f, thrustRequested: true, grounded: false));
        Assert.Equal(0f, jetpack.Fuel, 4);
        Assert.True(jetpack.IsEmpty);
    }

    [Fact]
    public void Jetpack_RefillAndResetClampToCapacity()
    {
        var jetpack = new JetpackState();
        jetpack.Tick(1f, thrustRequested: true, grounded: false);
        Assert.Equal(50f, jetpack.Fuel, 4);

        jetpack.Refill(100f);
        Assert.Equal(100f, jetpack.Fuel, 4);

        jetpack.Reset();
        Assert.Equal(100f, jetpack.Fuel, 4);
    }

    [Fact]
    public void Jetpack_NormalizedFuelTracksCapacity()
    {
        var jetpack = new JetpackState();
        jetpack.Tick(1f, thrustRequested: true, grounded: false);

        Assert.Equal(0.5f, jetpack.NormalizedFuel, 4);
    }
}
