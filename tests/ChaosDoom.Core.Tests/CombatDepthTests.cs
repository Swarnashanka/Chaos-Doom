using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Tests;

/// <summary>
/// Combat-depth slice (GDD 02 §2.7, §2.8, §3.3, §4.12, §4.13, §5.2, §5.3):
/// explosive splash and self-damage, bouncing Lobber bombs, the Rift Fist
/// heavy strike and air slam, the three grenade types, map pickups, blinds,
/// and kill/assist attribution.
/// </summary>
public sealed class CombatDepthTests
{
    private const float Dt = MatchSimulation.TickSeconds;

    private static readonly InputCommand[] NoInputs = Array.Empty<InputCommand>();

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private static WorldGrid FlatWorld() => new WorldGrid(-30f, -30f, 1f, 60, 60);

    private static WeaponState CatalogWeapon(string id)
    {
        WeaponCatalogData catalog = TestData.Load<WeaponCatalogData>("weapons.json");
        WeaponEntryData entry = catalog.Find(id) ?? throw new InvalidOperationException($"Missing weapon {id}");
        return HeroLoadoutFactory.BuildWeapon(entry);
    }

    private static int RunUntil(MatchSimulation sim, Func<bool> condition, int maxTicks, params InputCommand[] inputs)
    {
        for (int tick = 1; tick <= maxTicks; tick++)
        {
            sim.Tick(inputs);
            if (condition()) return tick;
        }

        return -1;
    }

    private static void RunIdle(MatchSimulation sim, int ticks, params int[] combatantIds)
    {
        var inputs = new InputCommand[combatantIds.Length];
        for (int i = 0; i < combatantIds.Length; i++) inputs[i] = InputCommand.Idle(combatantIds[i]);
        for (int tick = 0; tick < ticks; tick++) sim.Tick(inputs);
    }

    // ------------------------------------------------------------------
    // Explosives: splash falloff, friendly fire, self-damage, rocket jump
    // ------------------------------------------------------------------

    [Fact]
    public void FragCookOff_DealsFortyPercentSelfDamageAndLaunchesOwner()
    {
        var sim = new MatchSimulation(seed: 11);
        var thrower = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, grenadeKind: GrenadeKind.Frag);
        sim.AddCombatant(thrower);
        var explosions = new List<ExplosionEvent>();
        sim.Explosion += explosions.Add;

        int detonatedAt = RunUntil(
            sim,
            () => explosions.Count > 0,
            maxTicks: 90,
            new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true));
        Assert.InRange(detonatedAt, 59, 63);

        ExplosionEvent blast = Assert.Single(explosions);
        Assert.Equal("grenade.frag", blast.SourceId);
        Assert.Equal(1, blast.OwnerId);
        Assert.Equal(-1, blast.DirectTargetId);
        Assert.True(blast.Hit);
        Assert.Equal(5f, blast.Radius, 2);
        Assert.Equal(0f, blast.X, 2);
        Assert.Equal(0.9f, blast.Y, 2);
        Assert.Equal(0f, blast.Z, 2);

        // 85 max splash * 40% self-damage at point-blank range.
        Assert.Equal(200f - 85f * 0.4f, thrower.Health.CurrentHealth, 2);
        Assert.Equal(0, thrower.Grenades);
        Assert.Equal(1, thrower.GrenadeThrowCount);
        Assert.False(thrower.IsCookingGrenade);
        Assert.InRange(thrower.GrenadeCooldownRemaining, 16.8f, 18f);
        Assert.True(thrower.Velocity.Y > 9f, "Self knockback should launch the owner upward.");

        // Self-knockback is 3x blast knockback upward, so the owner is lifted > 2 m.
        float maxY = 0f;
        for (int tick = 0; tick < 50; tick++)
        {
            RunIdle(sim, 1, 1);
            if (thrower.Position.Y > maxY) maxY = thrower.Position.Y;
        }

        Assert.InRange(maxY, 2.0f, 2.75f);
    }

    [Fact]
    public void FragCookOff_SplashFallsOffLinearly_FriendlyFireIsOff()
    {
        var sim = new MatchSimulation(seed: 12);
        var thrower = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        var ally = TestCombatant.Create(2, TdmMatch.TeamA, new Vec3(0f, 0f, -1.5f));
        var near = TestCombatant.Create(3, TdmMatch.TeamB, new Vec3(0f, 0f, 2.0f));
        var mid = TestCombatant.Create(4, TdmMatch.TeamB, new Vec3(0f, 0f, 3.75f));
        var edge = TestCombatant.Create(5, TdmMatch.TeamB, new Vec3(0f, 0f, 5.0f));
        var outside = TestCombatant.Create(6, TdmMatch.TeamB, new Vec3(0f, 0f, 5.2f));
        sim.AddCombatant(thrower);
        sim.AddCombatant(ally);
        sim.AddCombatant(near);
        sim.AddCombatant(mid);
        sim.AddCombatant(edge);
        sim.AddCombatant(outside);
        var explosions = new List<ExplosionEvent>();
        sim.Explosion += explosions.Add;

        var inputs = new[]
        {
            new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true),
            InputCommand.Idle(2),
            InputCommand.Idle(3),
            InputCommand.Idle(4),
            InputCommand.Idle(5),
            InputCommand.Idle(6)
        };
        int detonatedAt = RunUntil(sim, () => explosions.Count > 0, maxTicks: 90, inputs);
        Assert.True(detonatedAt > 0);
        Assert.Single(explosions);

        // Falloff = 1 - (1 - 0.25) * distance / radius.
        static float Expected(float distance) => 85f * (1f - 0.75f * (distance / 5f));
        Assert.Equal(Expected(2.0f), 200f - near.Health.CurrentHealth, 1);
        Assert.Equal(Expected(3.75f), 200f - mid.Health.CurrentHealth, 1);
        Assert.Equal(85f * 0.25f, 200f - edge.Health.CurrentHealth, 1);
        Assert.Equal(200f - 85f * 0.4f, thrower.Health.CurrentHealth, 1);

        // Allies take no damage but are still pushed.
        Assert.Equal(200f, ally.Health.CurrentHealth, 2);
        Assert.Equal(200f, outside.Health.CurrentHealth, 2);

        // No friendly fire, and the thrower only counts the enemy damage dealt.
        Assert.Equal(Expected(2.0f) + Expected(3.75f) + 85f * 0.25f, thrower.DamageDealt, 1);

        // Ally knockback is halved: 3.5 * 0.5 * falloff(1.5 m) metres.
        float allyFalloff = 1f - 0.75f * (1.5f / 5f);
        Assert.Equal(-1.5f - 3.5f * 0.5f * allyFalloff, ally.Position.Z, 2);
        Assert.True(ally.Velocity.Y > 0f, "Allies should still be launched upward.");
        Assert.False(ally.IsGrounded);
        RunIdle(sim, 1, 1, 2, 3, 4, 5, 6);
        Assert.True(ally.Position.Y > 0f, "The allied knockback launches on the following tick.");

        // Enemies are thrown away from the blast; the outside target was never touched.
        Assert.True(near.Position.Z > 2.0f + 1.5f);
        Assert.Equal(5.2f, outside.Position.Z, 2);
    }

    [Fact]
    public void Boomtube_RocketTravelsAndDirectHitDetonates()
    {
        var sim = new MatchSimulation(seed: 13, hitConeDegrees: 3f, headshotChance: 0f);
        var attacker = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, weapon: CatalogWeapon("weapon.boomtube"));
        var victim = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 12f));
        sim.AddCombatant(attacker);
        sim.AddCombatant(victim);
        var explosions = new List<ExplosionEvent>();
        sim.Explosion += explosions.Add;
        var shots = new List<ShotFiredEvent>();
        sim.ShotFired += shots.Add;

        sim.Tick(new[]
        {
            new InputCommand(1, 0f, 0f, 0f, 0f, fire: true),
            InputCommand.Idle(2)
        });

        ProjectileState rocket = Assert.Single(sim.Projectiles);
        Assert.Equal(ProjectileKind.Rocket, rocket.Kind);
        Assert.Equal("weapon.boomtube", rocket.SourceId);
        Assert.Equal(1, rocket.OwnerId);
        Assert.Equal(TdmMatch.TeamA, rocket.Team);
        Assert.Equal(26f, rocket.Velocity.Z, 2);
        Assert.Equal(0f, rocket.Velocity.Y, 3);
        Assert.Equal(45f - 26f * Dt, rocket.RemainingRange, 2);
        Assert.Equal(-1f, rocket.FuseRemaining, 2);
        Assert.Single(shots);
        Assert.False(shots[0].Hit);
        Assert.Equal("weapon.boomtube", shots[0].WeaponId);
        Assert.Empty(explosions);
        Assert.Equal(200f, victim.Health.CurrentHealth, 2);

        // Keep the trigger held: the magazine is one round, so only one rocket exists.
        int detonatedAt = 1 + RunUntil(
            sim,
            () => explosions.Count > 0,
            maxTicks: 40,
            new InputCommand(1, 0f, 0f, 0f, 0f, fire: true),
            InputCommand.Idle(2));

        Assert.InRange(detonatedAt, 10, 16);
        ExplosionEvent blast = Assert.Single(explosions);
        Assert.Equal("weapon.boomtube", blast.SourceId);
        Assert.Equal(1, blast.OwnerId);
        Assert.Equal(2, blast.DirectTargetId);
        Assert.True(blast.Hit);
        Assert.Equal(4f, blast.Radius, 2);
        Assert.InRange(blast.Z, 11.1f, 12.02f);
        Assert.Equal(1.3f, blast.Y, 2);
        Assert.Empty(sim.Projectiles);

        // 80 direct + 70 splash scaled by falloff at the contact distance.
        float damage = 200f - victim.Health.CurrentHealth;
        Assert.InRange(damage, 80f + 70f * (1f - 0.75f * 0.72f / 4f) - 0.5f, 150.1f);
        Assert.True(victim.IsAlive);
        Assert.Equal(damage, attacker.DamageDealt, 1);

        // The blast throws the victim away from the impact point.
        Assert.True(victim.Position.Z > 12.5f);
    }

    [Fact]
    public void Boomtube_RocketJump_DealsSelfDamageAndLiftsOwner()
    {
        var sim = new MatchSimulation(seed: 14) { World = FlatWorld() };
        var owner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, weapon: CatalogWeapon("weapon.boomtube"));
        sim.AddCombatant(owner);
        var explosions = new List<ExplosionEvent>();
        sim.Explosion += explosions.Add;

        // Fire straight down so the rocket detonates at the owner's feet.
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, -89f, fire: true) });

        ExplosionEvent blast = Assert.Single(explosions);
        Assert.Equal(-1, blast.DirectTargetId);
        Assert.True(blast.Hit);
        Assert.InRange(blast.Z, 0f, 0.2f);
        Assert.InRange(blast.Y, 0f, 0.1f);

        float selfDamage = 200f - owner.Health.CurrentHealth;
        Assert.InRange(selfDamage, 26.5f, 28.2f);
        Assert.Equal(0f, owner.Position.Y, 3);
        Assert.True(owner.Velocity.Y > 8.5f, "Rocket jump should set an upward velocity.");
        Assert.False(owner.IsGrounded);

        float maxY = 0f;
        for (int tick = 0; tick < 60; tick++)
        {
            RunIdle(sim, 1, 1);
            if (owner.Position.Y > maxY) maxY = owner.Position.Y;
        }

        // 3.0 knockback * 3.0 self-upward = 9 m/s -> ~1.8 m apex.
        Assert.InRange(maxY, 1.4f, 2.1f);
        Assert.Equal(0f, owner.Position.Y, 2);
        Assert.True(owner.IsGrounded);
    }

    [Fact]
    public void LobberBomb_ArcsBouncesTwiceThenDetonates()
    {
        var sim = new MatchSimulation(seed: 15) { World = FlatWorld() };
        var owner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, weapon: CatalogWeapon("weapon.lobber"));
        sim.AddCombatant(owner);
        var explosions = new List<ExplosionEvent>();
        sim.Explosion += explosions.Add;

        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, fire: true) });

        ProjectileState bomb = Assert.Single(sim.Projectiles);
        Assert.Equal(ProjectileKind.LobberBomb, bomb.Kind);
        Assert.Equal(2, bomb.BouncesRemaining);
        Assert.Equal(-1f, bomb.FuseRemaining, 2);
        Assert.Equal(22f, bomb.Velocity.Z, 2);
        Assert.True(bomb.Velocity.Y < 0f, "Lobber bombs arc under gravity.");

        var bounceTicks = new List<int>();
        var bounceCounts = new List<int>();
        int bombTick = 1;
        int lastBounces = bomb.BouncesRemaining;
        while (explosions.Count == 0 && bombTick < 120)
        {
            sim.Tick(new[] { InputCommand.Idle(1) });
            bombTick++;
            if (bomb.BouncesRemaining != lastBounces)
            {
                bounceTicks.Add(bombTick);
                bounceCounts.Add(bomb.BouncesRemaining);
                lastBounces = bomb.BouncesRemaining;
            }
        }

        Assert.Equal(new[] { 1, 0 }, bounceCounts.ToArray());
        Assert.Equal(2, bounceTicks.Count);
        Assert.InRange(bounceTicks[0], 9, 13);
        Assert.InRange(bounceTicks[1], bounceTicks[0] + 6, bounceTicks[0] + 14);
        Assert.InRange(bombTick, bounceTicks[1] + 4, bounceTicks[1] + 12);
        Assert.Equal(0, bomb.BouncesRemaining);
        Assert.True(bomb.Detonated);

        ExplosionEvent blast = Assert.Single(explosions);
        Assert.Equal("weapon.lobber", blast.SourceId);
        Assert.Equal(3.5f, blast.Radius, 2);
        Assert.InRange(blast.Z, 14f, 20f);
        Assert.InRange(blast.Y, 0f, 0.4f);
        Assert.False(blast.Hit);
        Assert.True(bomb.RemainingRange > 15f, "The bomb should detonate from bounces, not range exhaustion.");
        Assert.Empty(sim.Projectiles);
    }

    [Fact]
    public void BoomtubeRocket_DoesNotBounce_ExpiresAtMaxRange()
    {
        var bombSim = new MatchSimulation(seed: 16);
        var owner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, weapon: CatalogWeapon("weapon.boomtube"));
        bombSim.AddCombatant(owner);
        var explosions = new List<ExplosionEvent>();
        bombSim.Explosion += explosions.Add;

        bombSim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, fire: true) });
        int detonatedAt = 1 + RunUntil(bombSim, () => explosions.Count > 0, maxTicks: 80, InputCommand.Idle(1));

        Assert.InRange(detonatedAt, 50, 56);
        ExplosionEvent blast = Assert.Single(explosions);
        Assert.InRange(blast.Z, 45.4f, 45.7f);
        Assert.Equal(1.3f, blast.Y, 2);
        Assert.False(blast.Hit);
    }

    // ------------------------------------------------------------------
    // Rift Fist: heavy strike and air slam (GDD 02 §5.2)
    // ------------------------------------------------------------------

    [Fact]
    public void HeavyMelee_HoldWindsUp_Deals50AndBreaksShields()
    {
        var sim = new MatchSimulation(seed: 21);
        var attacker = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        var victim = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 1.5f), maxShield: 50f);
        sim.AddCombatant(attacker);
        sim.AddCombatant(victim); // respawn resets overshields, so add it after joining
        victim.AddShield(30f); // 50 baseline shield + 30 overshield
        Assert.Equal(80f, victim.TotalShield, 2);

        var events = new List<MeleeAttackEvent>();
        sim.MeleeAttack += events.Add;

        for (int tick = 0; tick < 10; tick++)
        {
            sim.Tick(new[]
            {
                new InputCommand(1, 0f, 0f, 0f, 0f, melee: true),
                InputCommand.Idle(2)
            });
        }

        Assert.Equal(2, events.Count);
        Assert.Equal(1, events[0].Step);
        Assert.Equal(2, events[0].TargetId);
        Assert.False(events[0].Hit); // light swing is eaten by the shield

        Assert.Equal(4, events[1].Step);
        Assert.Equal(2, events[1].TargetId);
        Assert.True(events[1].Hit);

        Assert.Equal(0f, victim.TotalShield, 2);
        Assert.Equal(0f, victim.Overshield, 2);
        Assert.Equal(150f, victim.Health.CurrentHealth, 2);
        Assert.Equal(1, attacker.HeavyAttackCount);
        Assert.InRange(attacker.HeavyCooldownRemaining, 0.95f, 1.2f);
        Assert.Equal(200f, attacker.UltimateCost, 3);
        Assert.Equal(CombatantState.HeavyMeleeDamage * 0.5f + attacker.UltimateCost * 0.08f, attacker.UltimateCharge, 2);
    }

    [Fact]
    public void HeavyMelee_HoldDoesNotRepeat_UntilReleasedAndCooldownElapsed()
    {
        var sim = new MatchSimulation(seed: 22);
        var attacker = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        var victim = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 2.0f), maxHealth: 400f);
        sim.AddCombatant(attacker);
        sim.AddCombatant(victim);
        var events = new List<MeleeAttackEvent>();
        sim.MeleeAttack += events.Add;

        var held = new[]
        {
            new InputCommand(1, 0f, 0f, 0f, 0f, melee: true),
            InputCommand.Idle(2)
        };
        var idle = new[] { InputCommand.Idle(1), InputCommand.Idle(2) };

        for (int tick = 0; tick < 8; tick++) sim.Tick(held);
        Assert.Equal(400f - 22f - 50f, victim.Health.CurrentHealth, 2);
        Assert.Equal(1, attacker.HeavyAttackCount);

        // Holding for two more seconds must not repeat the light swing or the heavy strike.
        for (int tick = 0; tick < 60; tick++) sim.Tick(held);
        Assert.Equal(328f, victim.Health.CurrentHealth, 2);
        Assert.Equal(1, attacker.HeavyAttackCount);
        Assert.Equal(new[] { 1, 4 }, events.Select(e => e.Step).ToArray());

        // Release, then press and hold again after the 1.2 s heavy cooldown.
        sim.Tick(idle);
        for (int tick = 0; tick < 8; tick++) sim.Tick(held);

        Assert.Equal(new[] { 1, 4, 1, 4 }, events.Select(e => e.Step).ToArray());
        Assert.All(events, e => Assert.True(e.Hit));
        Assert.Equal(2, attacker.HeavyAttackCount);
        Assert.Equal(328f - 22f - 50f, victim.Health.CurrentHealth, 2);
    }

    [Fact]
    public void HeavyMelee_MissesOutOfReach()
    {
        var sim = new MatchSimulation(seed: 23);
        var attacker = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        var victim = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 6f));
        sim.AddCombatant(attacker);
        sim.AddCombatant(victim);
        var events = new List<MeleeAttackEvent>();
        sim.MeleeAttack += events.Add;

        for (int tick = 0; tick < 8; tick++)
        {
            sim.Tick(new[]
            {
                new InputCommand(1, 0f, 0f, 0f, 0f, melee: true),
                InputCommand.Idle(2)
            });
        }

        Assert.Equal(2, events.Count);
        Assert.Equal(1, events[0].Step);
        Assert.Equal(4, events[1].Step);
        Assert.All(events, e =>
        {
            Assert.False(e.Hit);
            Assert.Equal(-1, e.TargetId);
        });
        Assert.Equal(1, attacker.HeavyAttackCount);
        Assert.Equal(200f, victim.Health.CurrentHealth, 2);
    }

    [Fact]
    public void AirSlam_RequiresMoreThanFourMetresOfAltitude()
    {
        CombatantState SlamFrom(float height)
        {
            var simulation = new MatchSimulation(seed: 31) { World = FlatWorld() };
            var c = TestCombatant.Create(1, TdmMatch.TeamA, new Vec3(0f, height, 0f));
            simulation.AddCombatant(c);
            simulation.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, airSlam: true) });
            return c;
        }

        var groundedSim = new MatchSimulation(seed: 30) { World = FlatWorld() };
        var grounded = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        groundedSim.AddCombatant(grounded);
        groundedSim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, airSlam: true) });
        Assert.Equal(0, grounded.AirSlamCount);
        Assert.False(grounded.IsAirSlamming);

        var lowSim = new MatchSimulation(seed: 32) { World = FlatWorld() };
        var low = TestCombatant.Create(1, TdmMatch.TeamA, new Vec3(0f, 3.9f, 0f));
        lowSim.AddCombatant(low);
        lowSim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, airSlam: true) });
        Assert.Equal(0, low.AirSlamCount);
        Assert.False(low.IsAirSlamming);

        var high = SlamFrom(4.3f);
        Assert.Equal(1, high.AirSlamCount);
        Assert.True(high.IsAirSlamming);
        Assert.Equal(-30f, high.Velocity.Y, 2);
    }

    [Fact]
    public void AirSlam_LandingDamagesEnemiesWithinRadius()
    {
        var sim = new MatchSimulation(seed: 33) { World = FlatWorld() };
        var slammer = TestCombatant.Create(1, TdmMatch.TeamA, new Vec3(0f, 6f, 0f));
        var near = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 1.5f));
        var far = TestCombatant.Create(3, TdmMatch.TeamB, new Vec3(3f, 0f, 0f));
        var ally = TestCombatant.Create(4, TdmMatch.TeamA, new Vec3(0f, 0f, -1.0f));
        sim.AddCombatant(slammer);
        sim.AddCombatant(near);
        sim.AddCombatant(far);
        sim.AddCombatant(ally);
        var events = new List<MeleeAttackEvent>();
        sim.MeleeAttack += events.Add;

        sim.Tick(new[]
        {
            new InputCommand(1, 0f, 0f, 0f, 0f, airSlam: true),
            InputCommand.Idle(2),
            InputCommand.Idle(3),
            InputCommand.Idle(4)
        });
        Assert.True(slammer.IsAirSlamming);
        Assert.Equal(1, slammer.AirSlamCount);
        Assert.Equal(200f, near.Health.CurrentHealth, 2);
        Assert.Empty(events);

        var idle = new[] { InputCommand.Idle(1), InputCommand.Idle(2), InputCommand.Idle(3), InputCommand.Idle(4) };
        int landingAt = 1 + RunUntil(sim, () => events.Count > 0, maxTicks: 30, idle);

        Assert.InRange(landingAt, 5, 10);
        MeleeAttackEvent slam = Assert.Single(events);
        Assert.Equal(5, slam.Step);
        Assert.Equal(2, slam.TargetId);
        Assert.True(slam.Hit);

        Assert.False(slammer.IsAirSlamming);
        Assert.True(slammer.IsGrounded);
        Assert.Equal(0f, slammer.Position.Y, 2);
        Assert.InRange(slammer.AirSlamCooldownRemaining, 0.6f, 1.0f);

        Assert.Equal(200f - 40f, near.Health.CurrentHealth, 2);
        Assert.Equal(200f, far.Health.CurrentHealth, 2);
        Assert.Equal(200f, ally.Health.CurrentHealth, 2);
    }

    // ------------------------------------------------------------------
    // Grenades (GDD 02 §5.3)
    // ------------------------------------------------------------------

    [Fact]
    public void GrenadeRules_MatchDesignNumbers()
    {
        Assert.Equal(1, GrenadeRules.MaxGrenades);
        Assert.Equal(0.7f, GrenadeRules.FullChargeSeconds, 3);
        Assert.Equal(2.0f, GrenadeRules.FuseSeconds(GrenadeKind.Frag), 3);
        Assert.Equal(1.2f, GrenadeRules.FuseSeconds(GrenadeKind.Flash), 3);
        Assert.Equal(1.5f, GrenadeRules.FuseSeconds(GrenadeKind.Sticky), 3);
        Assert.Equal(18f, GrenadeRules.CooldownSeconds(GrenadeKind.Frag), 3);
        Assert.Equal(20f, GrenadeRules.CooldownSeconds(GrenadeKind.Flash), 3);
        Assert.Equal(20f, GrenadeRules.CooldownSeconds(GrenadeKind.Sticky), 3);
        Assert.Equal(8f, GrenadeRules.ThrowRange(0f), 3);
        Assert.Equal(8f, GrenadeRules.ThrowRange(-1f), 3);
        Assert.Equal(14f, GrenadeRules.ThrowRange(0.5f), 3);
        Assert.Equal(20f, GrenadeRules.ThrowRange(1f), 3);
        Assert.Equal(20f, GrenadeRules.ThrowRange(2f), 3);
        Assert.Equal("grenade.frag", GrenadeRules.ContentId(GrenadeKind.Frag));
        Assert.Equal("grenade.flash", GrenadeRules.ContentId(GrenadeKind.Flash));
        Assert.Equal("grenade.sticky", GrenadeRules.ContentId(GrenadeKind.Sticky));
        Assert.Equal(GrenadeKind.Flash, HeroLoadoutFactory.DefaultGrenade(1));
        Assert.Equal(GrenadeKind.Sticky, HeroLoadoutFactory.DefaultGrenade(2));
        Assert.Equal(GrenadeKind.Frag, HeroLoadoutFactory.DefaultGrenade(0));
        Assert.Equal(GrenadeKind.Frag, HeroLoadoutFactory.DefaultGrenade(3));
    }

    [Fact]
    public void Catalog_ExplosiveWeaponsCarryCombatDepthStats_AndRosterCyclesGrenades()
    {
        var weapons = TestData.Load<WeaponCatalogData>("weapons.json");
        var heroes = TestData.Load<HeroCatalogData>("heroes.json");
        var abilities = TestData.Load<AbilityCatalogData>("abilities.json");

        WeaponState boom = HeroLoadoutFactory.BuildWeapon(weapons.Find("weapon.boomtube")!);
        Assert.Equal(80f, boom.Damage, 2);
        Assert.Equal(70f, boom.SplashDamage, 2);
        Assert.Equal(4f, boom.SplashRadius, 2);
        Assert.Equal(0.25f, boom.SplashFalloffMin, 3);
        Assert.Equal(0.4f, boom.SelfDamageMultiplier, 3);
        Assert.Equal(26f, boom.ProjectileSpeed, 2);
        Assert.Equal(0, boom.BounceCount);
        Assert.Equal(3.0f, boom.Knockback, 2);
        Assert.Equal(0.9f, boom.MoveSpeedMultiplier, 3);
        Assert.Equal(35f, boom.RoundsPerMinute, 2);
        Assert.Equal(1, boom.MagazineSize);
        Assert.Equal(2.6f, boom.ReloadSeconds, 2);
        Assert.True(boom.IsExplosive);
        Assert.True(boom.IsProjectile);

        WeaponState lob = HeroLoadoutFactory.BuildWeapon(weapons.Find("weapon.lobber")!);
        Assert.Equal(15f, lob.Damage, 2);
        Assert.Equal(60f, lob.SplashDamage, 2);
        Assert.Equal(3.5f, lob.SplashRadius, 2);
        Assert.Equal(0.25f, lob.SplashFalloffMin, 3);
        Assert.Equal(22f, lob.ProjectileSpeed, 2);
        Assert.Equal(2, lob.BounceCount);
        Assert.Equal(2.2f, lob.Knockback, 2);
        Assert.Equal(0.92f, lob.MoveSpeedMultiplier, 3);
        Assert.Equal(50f, lob.RoundsPerMinute, 2);
        Assert.Equal(4, lob.MagazineSize);
        Assert.Equal(2.4f, lob.ReloadSeconds, 2);
        Assert.True(lob.IsExplosive);
        Assert.True(lob.IsProjectile);

        HeroEntryData rook = heroes.Find("hero.rook")!;
        Assert.Equal(GrenadeKind.Frag, HeroLoadoutFactory.CreateCombatant(rook, 1, 0, Vec3.Zero, weapons, abilities, 0).GrenadeKind);
        Assert.Equal(GrenadeKind.Flash, HeroLoadoutFactory.CreateCombatant(rook, 1, 0, Vec3.Zero, weapons, abilities, 1).GrenadeKind);
        Assert.Equal(GrenadeKind.Sticky, HeroLoadoutFactory.CreateCombatant(rook, 1, 0, Vec3.Zero, weapons, abilities, 2).GrenadeKind);
        Assert.Equal(GrenadeKind.Frag, HeroLoadoutFactory.CreateCombatant(rook, 1, 0, Vec3.Zero, weapons, abilities, 3).GrenadeKind);
    }

    [Fact]
    public void Grenade_TapThrowsMinimumRangeAndExplodesAfterFuse()
    {
        var sim = new MatchSimulation(seed: 41);
        var thrower = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        sim.AddCombatant(thrower);
        var thrown = new List<GrenadeThrownEvent>();
        sim.GrenadeThrown += thrown.Add;
        var explosions = new List<ExplosionEvent>();
        sim.Explosion += explosions.Add;

        // Tick 1: press begins the cook. Tick 2: release throws with zero charge.
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true) });
        Assert.Empty(thrown);
        Assert.Empty(sim.Projectiles);
        Assert.True(thrower.IsCookingGrenade);
        Assert.Equal(1, thrower.Grenades);

        sim.Tick(new[] { InputCommand.Idle(1) });

        GrenadeThrownEvent evt = Assert.Single(thrown);
        Assert.Equal(1, evt.OwnerId);
        Assert.Equal(GrenadeKind.Frag, evt.Kind);
        Assert.Equal(0f, evt.Charge, 3);
        Assert.Equal(0f, evt.TargetX, 2);
        Assert.Equal(8f, evt.TargetZ, 2);

        Assert.Equal(0, thrower.Grenades);
        Assert.Equal(1, thrower.GrenadeThrowCount);
        Assert.False(thrower.IsCookingGrenade);
        Assert.InRange(thrower.GrenadeCooldownRemaining, 17.9f, 18f);

        ProjectileState grenade = Assert.Single(sim.Projectiles);
        Assert.Equal(ProjectileKind.FragGrenade, grenade.Kind);
        Assert.Equal("grenade.frag", grenade.SourceId);
        Assert.Equal(1, grenade.OwnerId);
        Assert.Equal(TdmMatch.TeamA, grenade.Team);
        Assert.Equal(0f, grenade.ConeDirection.X, 2);
        Assert.Equal(1f, grenade.ConeDirection.Z, 2);
        Assert.InRange(grenade.FuseRemaining, 1.9f, 2.0f);

        // A second press while out of grenades/on cooldown does nothing.
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true) });
        sim.Tick(new[] { InputCommand.Idle(1) });
        Assert.Single(thrown);
        Assert.Single(sim.Projectiles);

        float landedZ = 0f;
        bool sawLanded = false;
        int detonatedAt = 0;
        int totalTicks = 2;
        while (explosions.Count == 0 && totalTicks < 120)
        {
            sim.Tick(new[] { InputCommand.Idle(1) });
            totalTicks++;
            if (!sawLanded && grenade.Landed)
            {
                sawLanded = true;
                landedZ = grenade.Position.Z;
            }

            if (explosions.Count > 0) detonatedAt = totalTicks;
        }

        Assert.True(sawLanded);
        Assert.InRange(landedZ, 7.0f, 8.4f);
        Assert.InRange(detonatedAt, 57, 66);
        Assert.Empty(sim.Projectiles);
        Assert.Equal(200f, thrower.Health.CurrentHealth, 2);

        ExplosionEvent blast = Assert.Single(explosions);
        Assert.Equal("grenade.frag", blast.SourceId);
        Assert.Equal(1, blast.OwnerId);
        Assert.Equal(5f, blast.Radius, 2);
        Assert.Equal(-1, blast.DirectTargetId);
        Assert.False(blast.Hit);
        Assert.Equal(landedZ, blast.Z, 2);
        Assert.InRange(blast.Y, 0f, 0.2f);
    }

    [Fact]
    public void Grenade_ChargedThrowScalesFrom8To20Metres()
    {
        (MatchSimulation Sim, GrenadeThrownEvent Event, ProjectileState Projectile) ThrowAfterHold(int holdTicks)
        {
            var sim = new MatchSimulation(seed: 42);
            var thrower = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
            sim.AddCombatant(thrower);
            var thrown = new List<GrenadeThrownEvent>();
            sim.GrenadeThrown += thrown.Add;

            sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true) });
            for (int tick = 0; tick < holdTicks; tick++)
            {
                sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true) });
            }

            sim.Tick(new[] { InputCommand.Idle(1) });
            GrenadeThrownEvent evt = Assert.Single(thrown);
            return (sim, evt, Assert.Single(sim.Projectiles));
        }

        // 9 held ticks = 0.3 s of a 0.7 s charge -> 8 + 12 * (0.3 / 0.7) metres.
        var medium = ThrowAfterHold(9);
        Assert.Equal(0.3f / 0.7f, medium.Event.Charge, 2);
        Assert.Equal(8f + 12f * (0.3f / 0.7f), medium.Event.TargetZ, 2);
        Assert.Equal(2.0f - 0.3f - Dt, medium.Projectile.FuseRemaining, 2);

        // 24 held ticks = 0.8 s: clamped to a full-power 20 m throw.
        var full = ThrowAfterHold(24);
        Assert.Equal(1f, full.Event.Charge, 3);
        Assert.Equal(20f, full.Event.TargetZ, 2);
        Assert.Equal(2.0f - 0.8f - Dt, full.Projectile.FuseRemaining, 2);

        float landedZ = 0f;
        var idle = new[] { InputCommand.Idle(1) };
        for (int tick = 0; tick < 80 && !full.Projectile.Landed; tick++)
        {
            full.Sim.Tick(idle);
            if (full.Projectile.Landed) landedZ = full.Projectile.Position.Z;
        }

        Assert.True(full.Projectile.Landed);
        Assert.InRange(landedZ, 18.8f, 20.4f);
        Assert.Equal(0f, full.Event.TargetX, 2);
    }

    [Fact]
    public void Flash_BlindsEnemiesInForwardConeOnly_WithoutDamage()
    {
        var sim = new MatchSimulation(seed: 45);
        var thrower = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, grenadeKind: GrenadeKind.Flash);
        var mate = TestCombatant.Create(2, TdmMatch.TeamA, new Vec3(0f, 0f, 10.5f));
        var front = TestCombatant.Create(3, TdmMatch.TeamB, new Vec3(0f, 0f, 10f));
        var behind = TestCombatant.Create(4, TdmMatch.TeamB, new Vec3(0f, 0f, 5.5f));
        var side = TestCombatant.Create(5, TdmMatch.TeamB, new Vec3(3f, 0f, 8f));
        sim.AddCombatant(thrower);
        sim.AddCombatant(mate);
        sim.AddCombatant(front);
        sim.AddCombatant(behind);
        sim.AddCombatant(side);
        var explosions = new List<ExplosionEvent>();
        sim.Explosion += explosions.Add;

        var idle = new[]
        {
            InputCommand.Idle(1),
            InputCommand.Idle(2),
            InputCommand.Idle(3),
            InputCommand.Idle(4),
            InputCommand.Idle(5)
        };

        sim.Tick(new[]
        {
            new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true),
            InputCommand.Idle(2),
            InputCommand.Idle(3),
            InputCommand.Idle(4),
            InputCommand.Idle(5)
        });
        int detonatedAt = 1 + RunUntil(sim, () => explosions.Count > 0, maxTicks: 90, idle);

        Assert.InRange(detonatedAt, 34, 40);
        ExplosionEvent blast = Assert.Single(explosions);
        Assert.Equal("grenade.flash", blast.SourceId);
        Assert.Equal(6f, blast.Radius, 2);
        Assert.True(blast.Hit);
        Assert.Equal(-1, blast.DirectTargetId);
        Assert.InRange(blast.Z, 7.0f, 8.4f);

        Assert.True(front.Statuses.IsBlinded);
        Assert.False(mate.Statuses.IsBlinded);
        Assert.False(behind.Statuses.IsBlinded);
        Assert.False(side.Statuses.IsBlinded);
        Assert.False(thrower.Statuses.IsBlinded);

        // Flash never deals damage.
        Assert.Equal(200f, front.Health.CurrentHealth, 2);
        Assert.Equal(200f, behind.Health.CurrentHealth, 2);
        Assert.Equal(200f, side.Health.CurrentHealth, 2);
        Assert.Equal(0f, thrower.DamageDealt, 2);

        // Blind lasts 1.8 s.
        RunIdle(sim, 50, 1, 2, 3, 4, 5);
        Assert.True(front.Statuses.IsBlinded);
        RunIdle(sim, 6, 1, 2, 3, 4, 5);
        Assert.False(front.Statuses.IsBlinded);
    }

    [Fact]
    public void Flash_CookOff_BlindsOwnerWithoutDamage()
    {
        var sim = new MatchSimulation(seed: 46);
        var thrower = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, grenadeKind: GrenadeKind.Flash);
        var enemy = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 10f));
        sim.AddCombatant(thrower);
        sim.AddCombatant(enemy);
        var explosions = new List<ExplosionEvent>();
        sim.Explosion += explosions.Add;

        int detonatedAt = RunUntil(
            sim,
            () => explosions.Count > 0,
            maxTicks: 80,
            new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true),
            InputCommand.Idle(2));

        Assert.InRange(detonatedAt, 35, 40);
        ExplosionEvent blast = Assert.Single(explosions);
        Assert.Equal("grenade.flash", blast.SourceId);
        Assert.Equal(1, blast.OwnerId);
        Assert.Equal(6f, blast.Radius, 2);
        Assert.True(blast.Hit);

        Assert.True(thrower.Statuses.IsBlinded);
        Assert.False(enemy.Statuses.IsBlinded);
        Assert.Equal(200f, thrower.Health.CurrentHealth, 2);
        Assert.Equal(0, thrower.Grenades);
        Assert.Equal(1, thrower.GrenadeThrowCount);
        Assert.InRange(thrower.GrenadeCooldownRemaining, 19f, 20f);
    }

    [Fact]
    public void Blind_AddsSpreadPenaltyAndBlocksHeadshots()
    {
        static float ShotDamage(bool blinded)
        {
            var sim = new MatchSimulation(seed: 99, hitConeDegrees: 15f, headshotChance: 1f);
            var attacker = TestCombatant.Create(
                1,
                TdmMatch.TeamA,
                Vec3.Zero,
                weapon: TestWeapon.Create(damage: 14f, roundsPerMinute: 60f));
            var victim = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 10f));
            sim.AddCombatant(attacker);
            sim.AddCombatant(victim);
            if (blinded) attacker.ApplyEffect(new StatusEffect(StatusEffectKind.Blind, 0f, 5f));

            sim.Tick(new[]
            {
                new InputCommand(1, 0f, 0f, 0f, 0f, fire: true),
                InputCommand.Idle(2)
            });
            return 200f - victim.Health.CurrentHealth;
        }

        // The cone is wide enough (15 deg) to absorb the +/-10 deg blind spread,
        // so the only difference is the blocked 1.5x headshot.
        Assert.Equal(14f, ShotDamage(blinded: true), 2);
        Assert.Equal(21f, ShotDamage(blinded: false), 2);
    }

    [Fact]
    public void Sticky_SticksToEnemy_ThenDetonatesSlowsAndKnocksBack()
    {
        var sim = new MatchSimulation(seed: 51);
        var thrower = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, grenadeKind: GrenadeKind.Sticky);
        var victim = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 5f));
        sim.AddCombatant(thrower);
        sim.AddCombatant(victim);
        var explosions = new List<ExplosionEvent>();
        sim.Explosion += explosions.Add;

        var idle = new[] { InputCommand.Idle(1), InputCommand.Idle(2) };
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true), InputCommand.Idle(2) });
        sim.Tick(idle);

        ProjectileState sticky = Assert.Single(sim.Projectiles);
        Assert.Equal(ProjectileKind.StickyGrenade, sticky.Kind);
        Assert.Equal("grenade.sticky", sticky.SourceId);
        Assert.Equal(-1f, sticky.FuseRemaining, 2);
        Assert.False(sticky.Stuck);

        int stuckAt = 0;
        Vec3 stuckOffset = default;
        float stuckFuse = 0f;
        int totalTicks = 2;
        while (explosions.Count == 0 && totalTicks < 120)
        {
            sim.Tick(idle);
            totalTicks++;
            if (stuckAt == 0 && sticky.Stuck)
            {
                stuckAt = totalTicks;
                stuckOffset = sticky.StuckOffset;
                stuckFuse = sticky.FuseRemaining;
                Assert.Equal(2, sticky.StuckTargetId);
                Assert.Equal(1, sticky.OwnerId);
                Assert.Equal(0f, victim.Statuses.Strongest(StatusEffectKind.Slow), 3);
            }
        }

        Assert.InRange(stuckAt, 10, 15);
        Assert.Equal(1.5f, stuckFuse, 3);

        // The fuse starts when it sticks: 1.5 s = 45 ticks later.
        Assert.InRange(totalTicks - stuckAt, 43, 47);
        Assert.Empty(sim.Projectiles);
        Assert.Equal(200f, thrower.Health.CurrentHealth, 2);

        ExplosionEvent blast = Assert.Single(explosions);
        Assert.Equal("grenade.sticky", blast.SourceId);
        Assert.Equal(1, blast.OwnerId);
        Assert.Equal(3.5f, blast.Radius, 2);
        Assert.Equal(-1, blast.DirectTargetId);
        Assert.True(blast.Hit);
        Assert.InRange(blast.X, stuckOffset.X - 0.05f, stuckOffset.X + 0.05f);
        Assert.InRange(blast.Z, 5f + stuckOffset.Z - 0.05f, 5f + stuckOffset.Z + 0.05f);

        // Damage falls off from the stuck offset on the victim's capsule.
        float verticalGap = MathF.Max(0f, MathF.Abs(stuckOffset.Y) - 1.8f);
        float distance = MathF.Sqrt(
            stuckOffset.X * stuckOffset.X + stuckOffset.Z * stuckOffset.Z + verticalGap * verticalGap);
        float expectedDamage = 65f * (1f - 0.75f * (distance / 3.5f));
        Assert.InRange(200f - victim.Health.CurrentHealth, expectedDamage - 0.05f, expectedDamage + 0.05f);

        // Sticky applies a 15% slow for 2 s and a 2.0 knockback away from the blast.
        Assert.True(victim.Statuses.Has(StatusEffectKind.Slow));
        Assert.Equal(0.15f, victim.Statuses.Strongest(StatusEffectKind.Slow), 3);
        Assert.Equal(0.85f, victim.Statuses.MovementMultiplier, 3);
        Assert.True(victim.Position.Z > 6.3f, "The carrier should be knocked away from the blast.");

        // The 2 s slow expires on schedule (60 ticks; allow one tick of float residue).
        RunIdle(sim, 62, 1, 2);
        Assert.False(victim.Statuses.Has(StatusEffectKind.Slow));
    }

    [Fact]
    public void Sticky_LandsOnGround_StartsFuseAfterLanding()
    {
        var sim = new MatchSimulation(seed: 52) { World = FlatWorld() };
        var thrower = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, grenadeKind: GrenadeKind.Sticky);
        sim.AddCombatant(thrower);
        var explosions = new List<ExplosionEvent>();
        sim.Explosion += explosions.Add;

        var idle = new[] { InputCommand.Idle(1) };
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true) });
        sim.Tick(idle);
        ProjectileState sticky = Assert.Single(sim.Projectiles);
        Assert.Equal(-1f, sticky.FuseRemaining, 2);

        int landedAt = 0;
        float landedFuse = 0f;
        int totalTicks = 2;
        while (explosions.Count == 0 && totalTicks < 150)
        {
            sim.Tick(idle);
            totalTicks++;
            if (landedAt == 0 && sticky.Landed)
            {
                landedAt = totalTicks;
                landedFuse = sticky.FuseRemaining;
            }
        }

        Assert.InRange(landedAt, 17, 26);
        Assert.Equal(1.5f, landedFuse, 3);
        Assert.InRange(totalTicks - landedAt, 43, 47);

        ExplosionEvent blast = Assert.Single(explosions);
        Assert.Equal("grenade.sticky", blast.SourceId);
        Assert.Equal(3.5f, blast.Radius, 2);
        Assert.False(blast.Hit);
        Assert.InRange(blast.Z, 6.8f, 8.6f);
        Assert.InRange(blast.Y, 0f, 0.2f);
    }

    // ------------------------------------------------------------------
    // Pickups (GDD 02 §3.3)
    // ------------------------------------------------------------------

    [Fact]
    public void Pickup_HealthIsLockedForTwoSeconds_Restores50AndRespawnsAfter20s()
    {
        var sim = new MatchSimulation(seed: 61);
        var player = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, maxHealth: 200f);
        sim.AddCombatant(player);
        player.ApplyDamage(80f);
        Assert.Equal(120f, player.Health.CurrentHealth, 2);

        var pickup = sim.AddPickup(PickupKind.Health, Vec3.Zero);
        Assert.True(pickup.IsLocked);
        Assert.False(pickup.CanCollect);
        Assert.Equal(20f, pickup.RespawnSeconds, 2);

        var collected = new List<(int Tick, PickupCollectedEvent Event)>();
        sim.PickupCollected += e => collected.Add((sim.TickCount + 1, e));
        var respawned = new List<(int Tick, PickupRespawnedEvent Event)>();
        sim.PickupRespawned += e => respawned.Add((sim.TickCount + 1, e));
        var idle = new[] { InputCommand.Idle(1) };

        // Still locked for the first 59 ticks (1.97 s) even though the player is standing on it.
        for (int tick = 1; tick <= 59; tick++)
        {
            sim.Tick(idle);
            Assert.Empty(collected);
            Assert.True(pickup.IsLocked);
            Assert.True(pickup.IsAvailable);
        }

        sim.Tick(idle); // tick 60 = 2.0 s
        var first = Assert.Single(collected);
        Assert.Equal(60, first.Tick);
        Assert.Equal(pickup.Id, first.Event.PickupId);
        Assert.Equal(PickupKind.Health, first.Event.Kind);
        Assert.Equal(1, first.Event.CombatantId);
        Assert.Equal(0f, first.Event.X, 2);
        Assert.Equal(0f, first.Event.Y, 2);
        Assert.Equal(0f, first.Event.Z, 2);

        Assert.Equal(170f, player.Health.CurrentHealth, 2);
        Assert.False(pickup.IsAvailable);
        Assert.False(pickup.IsLocked);
        Assert.False(pickup.CanCollect);
        Assert.InRange(pickup.RespawnRemaining, 19.9f, 20f);
        Assert.Equal(0f, pickup.LockRemaining, 3);

        for (int tick = 61; tick < 61 + 700 && respawned.Count == 0; tick++) sim.Tick(idle);

        var respawn = Assert.Single(respawned);
        Assert.Equal(pickup.Id, respawn.Event.PickupId);
        Assert.Equal(PickupKind.Health, respawn.Event.Kind);
        Assert.InRange(respawn.Tick - first.Tick, 598, 602); // 20 s respawn
        Assert.True(pickup.IsAvailable);
        Assert.Equal(0f, pickup.RespawnRemaining, 3);
        Assert.InRange(pickup.LockRemaining, 1.9f, 2f);
        Assert.True(pickup.IsLocked);

        // The fresh spawn is locked again: the player still stands on it and still needs healing.
        for (int tick = 0; tick < 59; tick++)
        {
            sim.Tick(idle);
            Assert.Single(collected);
            Assert.True(pickup.IsAvailable);
        }

        player.ApplyDamage(40f);
        Assert.Equal(130f, player.Health.CurrentHealth, 1);
        sim.Tick(idle);
        Assert.Equal(2, collected.Count);
        Assert.Equal(180f, player.Health.CurrentHealth, 2); // 130 + 50
        Assert.False(pickup.IsAvailable);
    }

    [Fact]
    public void Pickup_AmmoRestoresMagazinesAndGrenade_RespawnsAfter25s()
    {
        var sim = new MatchSimulation(seed: 62);
        var player = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, weapon: TestWeapon.Create());
        sim.AddCombatant(player);
        var idle = new[] { InputCommand.Idle(1) };
        var fire = new[] { new InputCommand(1, 0f, 0f, 0f, 0f, fire: true) };

        // Two primary shots (600 RPM -> one shot every 3 ticks) and one sidearm shot.
        sim.Tick(fire);
        sim.Tick(idle);
        sim.Tick(idle);
        sim.Tick(fire);
        Assert.Equal(28, player.PrimaryWeapon.Ammo);
        Assert.True(player.Sidearm.TryFire());
        int sidearmAfterOneShot = player.Sidearm.Ammo;
        Assert.True(sidearmAfterOneShot < player.Sidearm.MagazineSize);

        // Tap-throw the starting grenade.
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true) });
        sim.Tick(idle);
        Assert.Equal(0, player.Grenades);
        Assert.Equal(1, player.GrenadeThrowCount);

        var pickup = sim.AddPickup(PickupKind.Ammo, Vec3.Zero);
        var collected = new List<PickupCollectedEvent>();
        sim.PickupCollected += collected.Add;
        var respawned = new List<PickupRespawnedEvent>();
        sim.PickupRespawned += respawned.Add;

        RunIdle(sim, 60, 1);
        PickupCollectedEvent evt = Assert.Single(collected);
        Assert.Equal(PickupKind.Ammo, evt.Kind);
        Assert.Equal(pickup.Id, evt.PickupId);
        Assert.Equal(player.PrimaryWeapon.MagazineSize, player.PrimaryWeapon.Ammo);
        Assert.Equal(player.Sidearm.MagazineSize, player.Sidearm.Ammo);
        Assert.Equal(1, player.Grenades);
        Assert.False(pickup.IsAvailable);
        Assert.InRange(pickup.RespawnRemaining, 24.9f, 25f);

        for (int tick = 0; tick < 800 && respawned.Count == 0; tick++) sim.Tick(idle);
        Assert.Single(respawned);
        Assert.Equal(PickupKind.Ammo, respawned[0].Kind);
        Assert.True(pickup.IsAvailable);
        Assert.True(pickup.IsLocked);
        Assert.InRange(pickup.LockRemaining, 1.9f, 2f);

        // Nothing is missing any more, so the respawned pickup stays on the ground.
        RunIdle(sim, 70, 1);
        Assert.Single(collected);
        Assert.True(pickup.IsAvailable);
        Assert.False(pickup.IsLocked);
    }

    [Fact]
    public void Pickup_FuelRestores50AndRespawnsAfter18s()
    {
        var sim = new MatchSimulation(seed: 63);
        var player = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        sim.AddCombatant(player);

        // Burn all 100 fuel (50/s for 2 s).
        player.Jetpack.Tick(2f, thrustRequested: true, grounded: false);
        Assert.Equal(0f, player.Jetpack.Fuel, 2);

        var pickup = sim.AddPickup(PickupKind.Fuel, Vec3.Zero, lockSeconds: 0f);
        Assert.True(pickup.CanCollect);
        Assert.Equal(18f, pickup.RespawnSeconds, 2);
        var collected = new List<PickupCollectedEvent>();
        sim.PickupCollected += collected.Add;
        int respawnTick = 0;
        sim.PickupRespawned += _ => respawnTick = sim.TickCount + 1;
        var idle = new[] { InputCommand.Idle(1) };

        sim.Tick(idle);
        PickupCollectedEvent evt = Assert.Single(collected);
        Assert.Equal(PickupKind.Fuel, evt.Kind);
        Assert.Equal(50f, player.Jetpack.Fuel, 2);
        Assert.False(pickup.IsAvailable);
        Assert.InRange(pickup.RespawnRemaining, 17.9f, 18f);

        for (int tick = 0; tick < 600 && respawnTick == 0; tick++) sim.Tick(idle);
        Assert.InRange(respawnTick, 539, 543); // 18 s respawn
        Assert.Equal(PickupKind.Fuel, pickup.Kind);
        Assert.True(pickup.IsAvailable);
        Assert.Equal(0f, pickup.LockRemaining, 3); // this pickup opted out of the 2 s spawn lock
    }

    [Fact]
    public void Pickup_DesignConstantsAndLockDefaults()
    {
        Assert.Equal(25f, PickupState.RespawnSecondsFor(PickupKind.Ammo));
        Assert.Equal(20f, PickupState.RespawnSecondsFor(PickupKind.Health));
        Assert.Equal(18f, PickupState.RespawnSecondsFor(PickupKind.Fuel));
        Assert.Equal(50f, PickupState.HealthRestore);
        Assert.Equal(50f, PickupState.FuelRestore);

        var pickup = new PickupState(7, PickupKind.Ammo, new Vec3(1f, 0f, 2f));
        Assert.Equal(7, pickup.Id);
        Assert.Equal(PickupKind.Ammo, pickup.Kind);
        Assert.Equal(1.4f, pickup.Radius, 3);
        Assert.Equal(2f, pickup.LockSeconds, 3);
        Assert.Equal(25f, pickup.RespawnSeconds, 3);
        Assert.True(pickup.IsAvailable);
        Assert.True(pickup.IsLocked);
        Assert.False(pickup.CanCollect);
    }

    // ------------------------------------------------------------------
    // Kill credit, assists, self-kills and hazards (GDD 02 §2.8)
    // ------------------------------------------------------------------

    [Fact]
    public void Attribution_AssistsDamageAtOrAboveTwentyPercentOnly()
    {
        var sim = new MatchSimulation(seed: 71, hitConeDegrees: 3f, headshotChance: 0f);
        var assister = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, weapon: TestWeapon.Create(damage: 45f, magazineSize: 30));
        var killer = TestCombatant.Create(2, TdmMatch.TeamA, Vec3.Zero, weapon: TestWeapon.Create(damage: 45f, magazineSize: 30));
        var chip = TestCombatant.Create(3, TdmMatch.TeamA, Vec3.Zero, weapon: TestWeapon.Create(damage: 14f, magazineSize: 30));
        var victim = TestCombatant.Create(4, TdmMatch.TeamB, new Vec3(0f, 0f, 10f));
        sim.AddCombatant(assister);
        sim.AddCombatant(killer);
        sim.AddCombatant(chip);
        sim.AddCombatant(victim);
        var kills = new List<KillEvent>();
        sim.Killed += kills.Add;

        int deathTick = 0;
        for (int tick = 1; tick <= 30 && victim.IsAlive; tick++)
        {
            sim.Tick(new[]
            {
                new InputCommand(1, 0f, 0f, 0f, 0f, fire: tick == 1),
                new InputCommand(2, 0f, 0f, 0f, 0f, fire: tick >= 2),
                new InputCommand(3, 0f, 0f, 0f, 0f, fire: tick == 1),
                InputCommand.Idle(4)
            });
            if (!victim.IsAlive) deathTick = tick;
        }

        Assert.InRange(deathTick, 10, 14);
        KillEvent kill = Assert.Single(kills);
        Assert.Equal(2, kill.KillerId);
        Assert.Equal(4, kill.VictimId);
        Assert.Equal(TdmMatch.TeamA, kill.ScoringTeam);
        Assert.False(kill.Environmental);

        Assert.Equal(1, sim.Match.TeamAScore);
        Assert.Equal(0, sim.Match.TeamBScore);
        Assert.Equal(1, killer.Kills);
        Assert.Equal(0, killer.Assists);
        Assert.Equal(0, assister.Kills);
        Assert.Equal(1, assister.Assists);
        Assert.Equal(0, chip.Assists); // 14 damage < 20% of 200 max health
        Assert.Equal(1, victim.Deaths);
        Assert.Equal(45f, assister.DamageDealt, 2);
        Assert.Equal(14f, chip.DamageDealt, 2);
        Assert.True(killer.DamageDealt > 100f);
    }

    [Theory]
    [InlineData(142, 1)] // kill at 5.0 s: still inside the window
    [InlineData(143, 0)] // kill at 5.03 s: the opening hit has expired
    public void Attribution_AssistsExpireAfterFiveSeconds(int killerStartTick, int expectedAssists)
    {
        var sim = new MatchSimulation(seed: 72, hitConeDegrees: 3f, headshotChance: 0f);
        var opener = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, weapon: TestWeapon.Create(damage: 45f, magazineSize: 30));
        var finisher = TestCombatant.Create(2, TdmMatch.TeamA, Vec3.Zero, weapon: TestWeapon.Create(damage: 45f, magazineSize: 30));
        var victim = TestCombatant.Create(3, TdmMatch.TeamB, new Vec3(0f, 0f, 10f));
        sim.AddCombatant(opener);
        sim.AddCombatant(finisher);
        sim.AddCombatant(victim);

        int deathTick = 0;
        for (int tick = 1; tick <= 200 && victim.IsAlive; tick++)
        {
            sim.Tick(new[]
            {
                new InputCommand(1, 0f, 0f, 0f, 0f, fire: tick == 1),
                new InputCommand(2, 0f, 0f, 0f, 0f, fire: tick >= killerStartTick),
                InputCommand.Idle(3)
            });
            if (!victim.IsAlive) deathTick = tick;
        }

        Assert.InRange(deathTick, killerStartTick + 7, killerStartTick + 11);
        Assert.Equal(1, finisher.Kills);
        Assert.Equal(expectedAssists, opener.Assists);
        Assert.Equal(1, victim.Deaths);
        Assert.Equal(1, sim.Match.TeamAScore);
    }

    [Fact]
    public void Attribution_BlindCountsAsCrowdControlForAssists()
    {
        Assert.True(MatchSimulation.IsCrowdControl(StatusEffectKind.Slow));
        Assert.True(MatchSimulation.IsCrowdControl(StatusEffectKind.Stun));
        Assert.True(MatchSimulation.IsCrowdControl(StatusEffectKind.Root));
        Assert.True(MatchSimulation.IsCrowdControl(StatusEffectKind.Silence));
        Assert.True(MatchSimulation.IsCrowdControl(StatusEffectKind.Blind));
        Assert.False(MatchSimulation.IsCrowdControl(StatusEffectKind.Burn));
        Assert.False(MatchSimulation.IsCrowdControl(StatusEffectKind.Weaken));
        Assert.False(MatchSimulation.IsCrowdControl(StatusEffectKind.Haste));

        var sim = new MatchSimulation(seed: 73, hitConeDegrees: 3f, headshotChance: 0f);
        var grenadier = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, grenadeKind: GrenadeKind.Flash);
        var shooter = TestCombatant.Create(2, TdmMatch.TeamA, Vec3.Zero, weapon: TestWeapon.Create(damage: 45f, magazineSize: 30));
        var victim = TestCombatant.Create(3, TdmMatch.TeamB, new Vec3(0f, 0f, 10f));
        sim.AddCombatant(grenadier);
        sim.AddCombatant(shooter);
        sim.AddCombatant(victim);

        sim.Tick(new[]
        {
            new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true),
            InputCommand.Idle(2),
            InputCommand.Idle(3)
        });

        bool firing = false;
        int guard = 0;
        while (victim.IsAlive && guard++ < 200)
        {
            if (!firing && victim.Statuses.IsBlinded) firing = true;
            sim.Tick(new[]
            {
                InputCommand.Idle(1),
                new InputCommand(2, 0f, 0f, 0f, 0f, fire: firing),
                InputCommand.Idle(3)
            });
        }

        Assert.True(firing);
        Assert.False(victim.IsAlive);
        Assert.Equal(1, shooter.Kills);
        Assert.Equal(1, grenadier.Assists);
        Assert.Equal(0, grenadier.Kills);
        Assert.Equal(0f, grenadier.DamageDealt, 2);
        Assert.Equal(1, sim.Match.TeamAScore);
    }

    [Fact]
    public void Hazard_OutOfBoundsDeathCreditsLastDamagerWithinWindow()
    {
        var world = new WorldGrid(-10f, -10f, 1f, 20, 20);
        var sim = new MatchSimulation(seed: 75, hitConeDegrees: 3f, headshotChance: 0f) { World = world };
        var shooter = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, weapon: TestWeapon.Create(damage: 45f, magazineSize: 30));
        var victim = TestCombatant.Create(2, TdmMatch.TeamB, Vec3.Zero);
        sim.AddCombatant(shooter);
        sim.AddCombatant(victim);
        var kills = new List<KillEvent>();
        sim.Killed += kills.Add;

        int deathTick = 0;
        for (int tick = 1; tick <= 400 && victim.IsAlive; tick++)
        {
            sim.Tick(new[]
            {
                new InputCommand(1, 0f, 0f, 0f, 0f, fire: tick == 100),
                new InputCommand(2, 0f, 1f, 0f, 0f)
            });
            if (!victim.IsAlive) deathTick = tick;
        }

        Assert.InRange(deathTick, 125, 150);
        Assert.True(world.IsOutOfBounds(0f, victim.Position.Z));
        Assert.Equal(45f, shooter.DamageDealt, 2);

        KillEvent kill = Assert.Single(kills);
        Assert.Equal(1, kill.KillerId);
        Assert.Equal(2, kill.VictimId);
        Assert.Equal(TdmMatch.TeamA, kill.ScoringTeam);
        Assert.True(kill.Environmental);
        Assert.Equal(1, shooter.Kills);
        Assert.Equal(0, shooter.Assists);
        Assert.Equal(1, victim.Deaths);
        Assert.Equal(1, sim.Match.TeamAScore);
        Assert.Equal(0, sim.Match.TeamBScore);
    }

    [Fact]
    public void SelfKill_CookOffCountsAsDeathWithoutScore()
    {
        var sim = new MatchSimulation(seed: 77);
        var thrower = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, maxHealth: 30f, grenadeKind: GrenadeKind.Frag);
        sim.AddCombatant(thrower);
        var kills = new List<KillEvent>();
        sim.Killed += kills.Add;

        int deathTick = 0;
        for (int tick = 1; tick <= 90 && thrower.IsAlive; tick++)
        {
            sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true) });
            if (!thrower.IsAlive) deathTick = tick;
        }

        Assert.InRange(deathTick, 59, 63);
        Assert.False(thrower.IsAlive);
        Assert.Equal(1, thrower.Deaths);
        Assert.Equal(0, thrower.Kills);
        Assert.Equal(1, thrower.Grenades); // death resets the kit for respawn
        Assert.Equal(0f, thrower.GrenadeCooldownRemaining, 3);
        Assert.Equal(0, sim.Match.TeamAScore);
        Assert.Equal(0, sim.Match.TeamBScore);

        KillEvent kill = Assert.Single(kills);
        Assert.Equal(1, kill.KillerId);
        Assert.Equal(1, kill.VictimId);
        Assert.Equal(TdmMatch.TeamA, kill.ScoringTeam);
        Assert.True(kill.Environmental);

        // Respawn restores the kit after the normal delay.
        RunIdle(sim, 125, 1);
        Assert.True(thrower.IsAlive);
        Assert.Equal(1, thrower.Grenades);
        Assert.Equal(0, thrower.GrenadeCooldownRemaining, 3);
    }

    [Fact]
    public void SelfKill_OtherTeamGetsNoScore()
    {
        var sim = new MatchSimulation(seed: 78);
        var thrower = TestCombatant.Create(1, TdmMatch.TeamB, Vec3.Zero, maxHealth: 30f, grenadeKind: GrenadeKind.Frag);
        var bystander = TestCombatant.Create(2, TdmMatch.TeamA, new Vec3(20f, 0f, 0f));
        sim.AddCombatant(thrower);
        sim.AddCombatant(bystander);

        RunUntil(
            sim,
            () => !thrower.IsAlive,
            maxTicks: 90,
            new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true),
            InputCommand.Idle(2));

        Assert.False(thrower.IsAlive);
        Assert.Equal(0, sim.Match.TeamAScore);
        Assert.Equal(0, sim.Match.TeamBScore);
        Assert.Equal(0, bystander.Kills);
        Assert.Equal(1, thrower.Deaths);
    }
}
