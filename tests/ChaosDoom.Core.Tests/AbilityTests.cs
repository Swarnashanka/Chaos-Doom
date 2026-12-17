using ChaosDoom.Core.Abilities;

namespace ChaosDoom.Core.Tests;

public sealed class AbilityTests
{
    [Fact]
    public void Cooldown_SingleChargeBlocksUntilReady()
    {
        var cooldown = new CooldownState(8f);

        Assert.True(cooldown.IsReady);
        Assert.True(cooldown.TryUse());
        Assert.False(cooldown.IsReady);
        Assert.False(cooldown.TryUse());

        cooldown.Tick(7.9f);
        Assert.False(cooldown.IsReady);

        cooldown.Tick(0.1f);
        Assert.True(cooldown.IsReady);
    }

    [Fact]
    public void Cooldown_MultipleChargesRechargeOneAtATime()
    {
        var cooldown = new CooldownState(5f, maxCharges: 2);

        Assert.True(cooldown.TryUse());
        Assert.True(cooldown.TryUse());
        Assert.False(cooldown.TryUse());
        Assert.Equal(0, cooldown.Charges);

        cooldown.Tick(5f);
        Assert.Equal(1, cooldown.Charges);

        cooldown.Tick(5f);
        Assert.Equal(2, cooldown.Charges);
        Assert.True(cooldown.IsReady);
    }

    [Fact]
    public void Cooldown_RefundRestoresRejectedCast()
    {
        var cooldown = new CooldownState(8f);
        cooldown.TryUse();

        cooldown.Refund();

        Assert.Equal(1, cooldown.Charges);
        Assert.True(cooldown.IsReady);
    }

    [Fact]
    public void Cooldown_ResetFillsCharges()
    {
        var cooldown = new CooldownState(6f, maxCharges: 2);
        cooldown.TryUse();
        cooldown.TryUse();

        cooldown.Reset();

        Assert.Equal(2, cooldown.Charges);
        Assert.Equal(0f, cooldown.RechargeRemaining, 4);
    }

    [Fact]
    public void Validator_StunTakesPriority()
    {
        var context = new AbilityCastContext(
            distance: 100f,
            hasLineOfSight: false,
            isSilenced: true,
            isStunned: true,
            targetValid: false);

        Assert.Equal(AbilityCastResult.Stunned, AbilityValidator.Validate(context, 10f));
    }

    [Fact]
    public void Validator_ReportsSilenceBeforeRange()
    {
        var context = new AbilityCastContext(distance: 100f, hasLineOfSight: false, isSilenced: true);
        Assert.Equal(AbilityCastResult.Silenced, AbilityValidator.Validate(context, 10f));
    }

    [Fact]
    public void Validator_ChecksTargetRangeAndLineOfSight()
    {
        var outOfRange = new AbilityCastContext(distance: 11f, hasLineOfSight: true);
        Assert.Equal(AbilityCastResult.OutOfRange, AbilityValidator.Validate(outOfRange, 10f));

        var noLineOfSight = new AbilityCastContext(distance: 5f, hasLineOfSight: false);
        Assert.Equal(AbilityCastResult.NoLineOfSight, AbilityValidator.Validate(noLineOfSight, 10f));

        var invalidTarget = new AbilityCastContext(distance: 5f, hasLineOfSight: true, targetValid: false);
        Assert.Equal(AbilityCastResult.InvalidTarget, AbilityValidator.Validate(invalidTarget, 10f));

        var allowed = new AbilityCastContext(distance: 10f, hasLineOfSight: true);
        Assert.Equal(AbilityCastResult.Allowed, AbilityValidator.Validate(allowed, 10f));
    }

    [Fact]
    public void Validator_RejectsNegativeDistanceAndBadRange()
    {
        var negative = new AbilityCastContext(distance: -1f, hasLineOfSight: true);
        Assert.Equal(AbilityCastResult.OutOfRange, AbilityValidator.Validate(negative, 10f));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => AbilityValidator.Validate(new AbilityCastContext(0f, true), 0f));
    }
}
