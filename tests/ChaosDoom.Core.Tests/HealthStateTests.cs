using ChaosDoom.Core.Combat;

namespace ChaosDoom.Core.Tests;

public sealed class HealthStateTests
{
    [Fact]
    public void Damage_ReducesHealthAndRaisesEvent()
    {
        var health = new HealthState(280f);
        float reported = -1f;
        health.Damaged += amount => reported = amount;

        float removed = health.ApplyDamage(100f);

        Assert.Equal(100f, removed, 4);
        Assert.Equal(180f, health.CurrentHealth, 4);
        Assert.Equal(100f, reported, 4);
        Assert.True(health.IsAlive);
    }

    [Fact]
    public void Shield_AbsorbsBeforeHealth()
    {
        var health = new HealthState(200f, maxShield: 50f);

        float removed = health.ApplyDamage(30f);
        Assert.Equal(0f, removed, 4);
        Assert.Equal(20f, health.CurrentShield, 4);
        Assert.Equal(200f, health.CurrentHealth, 4);

        removed = health.ApplyDamage(40f);
        Assert.Equal(20f, removed, 4);
        Assert.Equal(0f, health.CurrentShield, 4);
        Assert.Equal(180f, health.CurrentHealth, 4);
    }

    [Fact]
    public void Death_RaisesOnceAndIgnoresFurtherDamage()
    {
        var health = new HealthState(50f);
        int deaths = 0;
        health.Died += () => deaths++;

        health.ApplyDamage(60f);
        health.ApplyDamage(10f);

        Assert.False(health.IsAlive);
        Assert.Equal(1, deaths);
        Assert.Equal(0f, health.CurrentHealth, 4);
    }

    [Fact]
    public void Regeneration_WaitsForDelayThenHeals()
    {
        var health = new HealthState(200f, regenDelaySeconds: 6f, regenPerSecond: 12f);
        health.ApplyDamage(100f);

        for (int i = 0; i < 5; i++) health.Tick(1f);
        Assert.Equal(100f, health.CurrentHealth, 4);

        health.Tick(2f);
        Assert.Equal(124f, health.CurrentHealth, 4);
    }

    [Fact]
    public void Heal_ClampsToMaxAndIgnoresDead()
    {
        var health = new HealthState(100f);
        health.ApplyDamage(30f);

        Assert.Equal(30f, health.Heal(50f), 4);
        Assert.Equal(100f, health.CurrentHealth, 4);

        health.ApplyDamage(200f);
        Assert.Equal(0f, health.Heal(10f), 4);
        Assert.False(health.IsAlive);
    }

    [Fact]
    public void Reset_RestoresHealthAndShield()
    {
        var health = new HealthState(280f, 100f);
        health.ApplyDamage(250f);
        health.Reset();

        Assert.Equal(280f, health.CurrentHealth, 4);
        Assert.Equal(100f, health.CurrentShield, 4);
        Assert.True(health.IsAlive);
    }
}
