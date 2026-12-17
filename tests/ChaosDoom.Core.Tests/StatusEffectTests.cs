using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Tests;

public sealed class StatusEffectTests
{
    [Fact]
    public void Slow_ReducesMovementUntilExpired()
    {
        var statuses = new StatusEffectSet();
        statuses.Apply(new StatusEffect(StatusEffectKind.Slow, 0.4f, 2f));

        Assert.Equal(0.6f, statuses.MovementMultiplier, 4);

        statuses.Tick(1.9f);
        Assert.Equal(0.6f, statuses.MovementMultiplier, 4);

        statuses.Tick(0.2f);
        Assert.Equal(1f, statuses.MovementMultiplier, 4);
        Assert.Equal(0, statuses.Count);
    }

    [Fact]
    public void SlowStacking_KeepsStrongestAndLongest()
    {
        var statuses = new StatusEffectSet();
        statuses.Apply(new StatusEffect(StatusEffectKind.Slow, 0.3f, 2f));
        statuses.Apply(new StatusEffect(StatusEffectKind.Slow, 0.5f, 1f));

        Assert.Equal(0.5f, statuses.Strongest(StatusEffectKind.Slow), 4);
        Assert.Equal(1, statuses.Count);

        statuses.Tick(1.5f);
        Assert.Equal(0.5f, statuses.Strongest(StatusEffectKind.Slow), 4);
    }

    [Fact]
    public void SlowAndHaste_CombineAdditively()
    {
        var statuses = new StatusEffectSet();
        statuses.Apply(new StatusEffect(StatusEffectKind.Slow, 0.5f, 5f));
        statuses.Apply(new StatusEffect(StatusEffectKind.Haste, 0.2f, 5f));

        Assert.Equal(0.7f, statuses.MovementMultiplier, 4);
    }

    [Fact]
    public void ControlEffects_GateMovementAndAbilities()
    {
        var statuses = new StatusEffectSet();

        statuses.Apply(new StatusEffect(StatusEffectKind.Stun, 0f, 1f));
        Assert.False(statuses.CanMove);
        Assert.False(statuses.CanAct);
        Assert.Equal(0f, statuses.MovementMultiplier, 4);

        statuses.Clear();
        statuses.Apply(new StatusEffect(StatusEffectKind.Root, 0f, 1f));
        Assert.False(statuses.CanMove);
        Assert.True(statuses.CanAct);

        statuses.Clear();
        statuses.Apply(new StatusEffect(StatusEffectKind.Silence, 0f, 1f));
        Assert.True(statuses.CanMove);
        Assert.False(statuses.CanAct);
    }

    [Fact]
    public void Burn_StacksPerSourceAndTotalsRate()
    {
        var statuses = new StatusEffectSet();
        statuses.Apply(new StatusEffect(StatusEffectKind.Burn, 10f, 3f, "hazard.fire"));
        statuses.Apply(new StatusEffect(StatusEffectKind.Burn, 5f, 3f, "ability.magmara"));

        Assert.Equal(15f, statuses.TotalRate(StatusEffectKind.Burn), 4);

        statuses.Apply(new StatusEffect(StatusEffectKind.Burn, 20f, 1f, "hazard.fire"));
        Assert.Equal(25f, statuses.TotalRate(StatusEffectKind.Burn), 4);
        Assert.Equal(2, statuses.Count);
    }

    [Fact]
    public void Cleanse_RemovesDebuffsButKeepsBuffs()
    {
        var statuses = new StatusEffectSet();
        statuses.Apply(new StatusEffect(StatusEffectKind.Slow, 0.4f, 3f));
        statuses.Apply(new StatusEffect(StatusEffectKind.Burn, 8f, 3f));
        statuses.Apply(new StatusEffect(StatusEffectKind.Haste, 0.3f, 3f));

        int removed = statuses.Cleanse();

        Assert.Equal(2, removed);
        Assert.True(statuses.Has(StatusEffectKind.Haste));
        Assert.Equal(1, statuses.Count);
    }

    [Fact]
    public void RemoveBySource_ClearsAuraEffects()
    {
        var statuses = new StatusEffectSet();
        statuses.Apply(new StatusEffect(StatusEffectKind.Slow, 0.2f, 3f, "aura.oasis"));
        statuses.Apply(new StatusEffect(StatusEffectKind.Slow, 0.3f, 3f, "ability.shade"));

        int removed = statuses.RemoveBySource("aura.oasis");

        Assert.Equal(1, removed);
        Assert.Equal(0.3f, statuses.Strongest(StatusEffectKind.Slow), 4);
    }

    [Fact]
    public void DamageMultipliers_CombineWeakenAndFortify()
    {
        var statuses = new StatusEffectSet();
        statuses.Apply(new StatusEffect(StatusEffectKind.Weaken, 0.25f, 2f));
        Assert.Equal(1.25f, statuses.IncomingDamageMultiplier, 4);

        statuses.Apply(new StatusEffect(StatusEffectKind.Fortify, 0.30f, 2f));
        Assert.Equal(0.95f, statuses.IncomingDamageMultiplier, 4);
    }

    [Theory]
    [InlineData(1.0f, 0f)]
    [InlineData(0.5f, 0.5f)]
    [InlineData(0.3f, 0.7f)]
    public void HealBlock_ReducesHealingMultiplier(float block, float expected)
    {
        var statuses = new StatusEffectSet();
        statuses.Apply(new StatusEffect(StatusEffectKind.HealBlock, block, 3f, "ability.nix"));

        Assert.Equal(expected, statuses.HealingMultiplier, 4);
        Assert.True(StatusEffect.IsPercentage(StatusEffectKind.HealBlock));
        Assert.True(StatusEffectSet.IsNegative(StatusEffectKind.HealBlock));
    }

    [Fact]
    public void HealBlock_CapsAtFullBlock()
    {
        var statuses = new StatusEffectSet();
        statuses.Apply(new StatusEffect(StatusEffectKind.HealBlock, 1f, 3f, "ability.magmara"));
        statuses.Apply(new StatusEffect(StatusEffectKind.HealBlock, 0.6f, 3f, "ability.nix"));

        Assert.Equal(0f, statuses.HealingMultiplier, 4);
    }

    [Theory]
    [InlineData(StatusEffectKind.Slow, 1.5f, 1f)]
    [InlineData(StatusEffectKind.Slow, -0.1f, 1f)]
    [InlineData(StatusEffectKind.Burn, 5f, 0f)]
    public void InvalidEffects_Throw(StatusEffectKind kind, float magnitude, float duration)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new StatusEffect(kind, magnitude, duration));
    }

    [Fact]
    public void Tick_NegativeTimeThrows()
    {
        var statuses = new StatusEffectSet();
        Assert.Throws<ArgumentOutOfRangeException>(() => statuses.Tick(-1f));
    }
}
