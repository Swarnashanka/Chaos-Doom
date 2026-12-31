using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Tests;

public sealed class WeaponStateTests
{
    [Fact]
    public void Fire_ConsumesRoundAndStartsCooldown()
    {
        var weapon = TestWeapon.Create();

        Assert.True(weapon.TryFire());
        Assert.Equal(weapon.MagazineSize - 1, weapon.Ammo);
        Assert.False(weapon.CanFire);
        Assert.False(weapon.TryFire());
    }

    [Fact]
    public void Cooldown_ExpiresAfterShotInterval()
    {
        var weapon = TestWeapon.Create();
        weapon.TryFire();

        weapon.Tick(weapon.ShotIntervalSeconds - 0.001f);
        Assert.False(weapon.CanFire);

        weapon.Tick(0.002f);
        Assert.True(weapon.CanFire);
    }

    [Fact]
    public void EmptyMagazine_StartsReloadAndRefills()
    {
        var weapon = TestWeapon.Create(magazineSize: 2, reloadSeconds: 1f);

        Assert.True(weapon.TryFire());
        weapon.Tick(weapon.ShotIntervalSeconds);
        Assert.True(weapon.TryFire());

        Assert.True(weapon.IsReloading);
        Assert.Equal(0, weapon.Ammo);

        weapon.Tick(1f);
        Assert.False(weapon.IsReloading);
        Assert.Equal(2, weapon.Ammo);
    }

    [Fact]
    public void StartReload_IsNoOpAtFullMagazine()
    {
        var weapon = TestWeapon.Create();
        Assert.False(weapon.StartReload());
        Assert.False(weapon.IsReloading);
    }

    [Fact]
    public void ManualReload_RefillsAfterTimer()
    {
        var weapon = TestWeapon.Create(reloadSeconds: 2f);
        weapon.TryFire();

        Assert.True(weapon.StartReload());
        weapon.Tick(1f);
        Assert.True(weapon.IsReloading);
        Assert.Equal(weapon.MagazineSize - 1, weapon.Ammo);

        weapon.Tick(1f);
        Assert.Equal(weapon.MagazineSize, weapon.Ammo);
    }

    [Fact]
    public void Reset_RestoresMagazineAndClearsTimers()
    {
        var weapon = TestWeapon.Create();
        weapon.TryFire();
        weapon.StartReload();

        weapon.Reset();

        Assert.Equal(weapon.MagazineSize, weapon.Ammo);
        Assert.False(weapon.IsReloading);
        Assert.True(weapon.CanFire);
    }

    [Fact]
    public void InvalidConfiguration_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TestWeapon.Create(roundsPerMinute: 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestWeapon.Create(rangeMax: 10f, rangeOptimal: 20f));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestWeapon.Create(magazineSize: 0));
    }
}

internal static class TestWeapon
{
    public static WeaponState Create(
        float damage = 14f,
        int pellets = 1,
        float roundsPerMinute = 600f,
        int magazineSize = 30,
        float reloadSeconds = 1.8f,
        float rangeOptimal = 25f,
        float rangeMax = 45f,
        float spreadDegrees = 0f,
        float splashDamage = 0f,
        float splashRadius = 0f,
        float splashFalloffMin = 0.25f,
        float selfDamageMultiplier = 0.4f,
        float projectileSpeed = 0f,
        int bounceCount = 0,
        float knockback = 0f,
        float moveSpeedMultiplier = 1f)
    {
        return new WeaponState(
            "weapon.vk7_chatter",
            "VK-7 Chatter",
            damage,
            pellets,
            1.5f,
            rangeOptimal,
            rangeMax,
            0.6f,
            roundsPerMinute,
            magazineSize,
            reloadSeconds,
            spreadDegrees,
            moveSpeedMultiplier: moveSpeedMultiplier,
            splashDamage: splashDamage,
            splashRadius: splashRadius,
            splashFalloffMin: splashFalloffMin,
            selfDamageMultiplier: selfDamageMultiplier,
            projectileSpeed: projectileSpeed,
            bounceCount: bounceCount,
            knockback: knockback);
    }
}
