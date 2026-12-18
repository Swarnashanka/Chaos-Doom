using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Tests;

public sealed class WorldGridTests
{
    [Fact]
    public void RaiseRect_RaisesOnlyTouchedCells()
    {
        var grid = new WorldGrid(0f, 0f, 1f, 4, 4);
        grid.RaiseRect(0.2f, 0.2f, 1.8f, 1.8f, 2.6f);

        Assert.Equal(2.6f, grid.HeightAt(0.5f, 0.5f), 3);
        Assert.Equal(2.6f, grid.HeightAt(1.5f, 1.5f), 3);
        Assert.Equal(0f, grid.HeightAt(2.5f, 0.5f), 3);
        Assert.Equal(0f, grid.HeightAt(0.5f, 2.5f), 3);
    }

    [Fact]
    public void RaiseRect_KeepsHighestSurface()
    {
        var grid = new WorldGrid(0f, 0f, 0.5f, 8, 8);
        grid.RaiseRect(0f, 0f, 4f, 4f, 2.6f);
        grid.RaiseRect(1f, 1f, 2f, 2f, 5.2f);
        grid.RaiseRect(0f, 0f, 4f, 4f, 1.0f);

        Assert.Equal(5.2f, grid.HeightAt(1.2f, 1.2f), 3);
        Assert.Equal(2.6f, grid.HeightAt(0.2f, 0.2f), 3);
    }

    [Fact]
    public void IsBlocked_UsesCircleAgainstSolidCells()
    {
        var grid = new WorldGrid(0f, 0f, 1f, 10, 10);
        grid.RaiseRect(5f, 5f, 6f, 6f, 2.6f);

        // A 0.45 m circle touches the cell from 0.44 m away but not from 0.46 m.
        Assert.True(grid.IsBlocked(4.56f, 5.5f, 0.45f, 0.45f));
        Assert.False(grid.IsBlocked(4.54f, 5.5f, 0.45f, 0.45f));
        Assert.True(grid.IsBlocked(5.5f, 5.5f, 0.45f, 0.45f));
        Assert.False(grid.IsBlocked(2.5f, 2.5f, 0.45f, 0.45f));

        // A cell whose top is at or below the step height stays walkable.
        Assert.False(grid.IsBlocked(5.5f, 5.5f, 0.45f, 2.6f));
    }

    [Fact]
    public void Clamp_KeepsCircleInsideGridExtents()
    {
        var grid = new WorldGrid(-31f, -22f, 0.5f, 124, 88);
        float x = -100f;
        float z = 100f;
        grid.Clamp(ref x, ref z, 0.45f);

        Assert.Equal(-30.55f, x, 3);
        Assert.Equal(21.55f, z, 3);
    }

    [Fact]
    public void Movement_WalksIntoContainerAndStops()
    {
        WorldGrid grid = Arena();
        grid.RaiseRect(2f, -1f, 4f, 1f, 2.6f);
        var sim = new MatchSimulation(seed: 4) { World = grid };
        CombatantState runner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, speed: 6f);
        sim.AddCombatant(runner);

        for (int i = 0; i < 60; i++)
        {
            sim.Tick(new[] { new InputCommand(runner.Id, 0f, 1f, 90f, 0f) });
        }

        Assert.True(runner.Position.X <= 2f - CombatantState.BodyRadius + 0.01f, $"x={runner.Position.X}");
        Assert.True(runner.Position.X > 1.0f, $"x={runner.Position.X}");
        Assert.Equal(0f, runner.Position.Y, 3);
        Assert.True(runner.IsGrounded);
    }

    [Fact]
    public void Movement_StepsOntoLowPlatforms()
    {
        WorldGrid grid = Arena();
        grid.RaiseRect(2f, -2f, 6f, 2f, 0.3f);
        var sim = new MatchSimulation(seed: 4) { World = grid };
        CombatantState runner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, speed: 6f);
        sim.AddCombatant(runner);

        for (int i = 0; i < 30; i++)
        {
            sim.Tick(new[] { new InputCommand(runner.Id, 0f, 1f, 90f, 0f) });
        }

        Assert.True(runner.Position.X > 2.5f, $"x={runner.Position.X}");
        Assert.Equal(0.3f, runner.Position.Y, 3);
        Assert.True(runner.IsGrounded);
    }

    [Fact]
    public void Movement_FallingLandsOnCrateRoof()
    {
        WorldGrid grid = Arena();
        grid.RaiseRect(-2f, -2f, 2f, 2f, 2.6f);
        var sim = new MatchSimulation(seed: 4) { World = grid };
        CombatantState drop = TestCombatant.Create(1, TdmMatch.TeamA, new Vec3(0f, 6f, 0f));
        sim.AddCombatant(drop);

        for (int i = 0; i < 60; i++)
        {
            sim.Tick(new[] { InputCommand.Idle(drop.Id) });
        }

        Assert.Equal(2.6f, drop.Position.Y, 3);
        Assert.True(drop.IsGrounded);
    }

    [Fact]
    public void Movement_StaysInsideArenaBounds()
    {
        WorldGrid grid = Arena(halfX: 4f, halfZ: 4f);
        var sim = new MatchSimulation(seed: 4) { World = grid };
        CombatantState runner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, speed: 6f);
        sim.AddCombatant(runner);

        for (int i = 0; i < 120; i++)
        {
            sim.Tick(new[] { new InputCommand(runner.Id, 0f, 1f, 0f, 0f) });
        }

        // Forward at yaw 0 is +Z, so the runner ends pinned to the +Z bound.
        Assert.Equal(4f - CombatantState.BodyRadius, runner.Position.Z, 3);
    }

    [Fact]
    public void Movement_SlidesAlongWallWhenBlockedDiagonally()
    {
        WorldGrid grid = Arena();
        grid.RaiseRect(2f, -4f, 4f, 4f, 2.6f);
        var sim = new MatchSimulation(seed: 4) { World = grid };
        CombatantState runner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, speed: 6f);
        sim.AddCombatant(runner);

        // Push diagonally into the wall: +x is blocked, +z must still slide.
        for (int i = 0; i < 30; i++)
        {
            sim.Tick(new[] { new InputCommand(runner.Id, 1f, 1f, 0f, 0f) });
        }

        Assert.True(runner.Position.X < 2f, $"x={runner.Position.X}");
        Assert.True(runner.Position.Z > 2f, $"z={runner.Position.Z}");
    }

    private static WorldGrid Arena(float halfX = 16f, float halfZ = 16f, float cell = 0.5f)
        => new(-halfX, -halfZ, cell, (int)(2f * halfX / cell), (int)(2f * halfZ / cell));
}

public sealed class RookRuntimeKitTests
{
    [Fact]
    public void RookKit_BulwarkBashIsUsableAreaBash()
    {
        AbilityLoadout kit = RookKit();

        Assert.NotNull(kit.Ability1);
        Assert.NotNull(kit.Ability2);
        Assert.NotNull(kit.Ultimate);
        Assert.Equal(AbilityTargetType.Area, kit.Ability1!.Spec.TargetType);
        Assert.True(kit.Ability1.Spec.Radius >= 3.5f);
        Assert.True(kit.Ability1.IsReady);
        Assert.Equal(200f, kit.Ultimate!.Spec.UltimateCost);
    }

    [Fact]
    public void RookKit_BulwarkBashHitsNearbyEnemiesAndKnocksThemBack()
    {
        var sim = new MatchSimulation(seed: 9);
        CombatantState rook = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, abilities: RookKit());
        CombatantState near = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 3.5f));
        CombatantState far = TestCombatant.Create(3, TdmMatch.TeamB, new Vec3(0f, 0f, 8f));
        sim.AddCombatant(rook);
        sim.AddCombatant(near);
        sim.AddCombatant(far);

        var casts = new List<AbilityCastEvent>();
        sim.AbilityCast += casts.Add;

        sim.Tick(new[]
        {
            new InputCommand(rook.Id, 0f, 0f, 0f, 0f, ability1: true),
            InputCommand.Idle(near.Id),
            InputCommand.Idle(far.Id)
        });

        Assert.Single(casts);
        Assert.Equal("ability.rook.bulwark_bash", casts[0].AbilityId);
        Assert.Equal((int)AbilitySlot.Ability1, casts[0].Slot);
        Assert.Equal(165f, near.Health.CurrentHealth, 3);
        Assert.Equal(200f, far.Health.CurrentHealth, 3);
        Assert.True(near.Position.Z > 8.5f, $"z={near.Position.Z}");
        Assert.True(near.Statuses.Has(StatusEffectKind.Stun));
        Assert.False(rook.Abilities.Ability1!.IsReady);
    }

    [Fact]
    public void RookKit_DeployCoverShieldsRookAndNearbyAllies()
    {
        var sim = new MatchSimulation(seed: 9);
        CombatantState rook = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, abilities: RookKit());
        CombatantState ally = TestCombatant.Create(2, TdmMatch.TeamA, new Vec3(1.5f, 0f, 0f));
        CombatantState distantAlly = TestCombatant.Create(3, TdmMatch.TeamA, new Vec3(6f, 0f, 0f));
        sim.AddCombatant(rook);
        sim.AddCombatant(ally);
        sim.AddCombatant(distantAlly);

        sim.Tick(new[]
        {
            new InputCommand(rook.Id, 0f, 0f, 0f, 0f, ability2: true),
            InputCommand.Idle(ally.Id),
            InputCommand.Idle(distantAlly.Id)
        });

        Assert.Equal(120f, rook.TotalShield, 3);
        Assert.Equal(120f, ally.TotalShield, 3);
        Assert.Equal(0f, distantAlly.TotalShield, 3);
        Assert.False(rook.Abilities.Ability2!.IsReady);
    }

    [Fact]
    public void AbilityCastFailed_ReportsUltimateChargeAndCooldown()
    {
        var sim = new MatchSimulation(seed: 9);
        CombatantState rook = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, abilities: RookKit());
        sim.AddCombatant(rook);

        var failures = new List<AbilityCastFailedEvent>();
        sim.AbilityCastFailed += failures.Add;

        // Ultimate without charge.
        sim.Tick(new[] { new InputCommand(rook.Id, 0f, 0f, 0f, 0f, ultimate: true) });
        Assert.Single(failures);
        Assert.Equal(AbilityCastFailure.UltimateNotCharged, failures[0].Reason);
        Assert.Equal((int)AbilitySlot.Ultimate, failures[0].Slot);

        // Successful cast, then an immediate second press on cooldown.
        var press = new InputCommand(rook.Id, 0f, 0f, 0f, 0f, ability2: true);
        sim.Tick(new[] { press });
        sim.Tick(new[] { press });
        Assert.Equal(2, failures.Count);
        Assert.Equal(AbilityCastFailure.Cooldown, failures[1].Reason);
        Assert.Equal((int)AbilitySlot.Ability2, failures[1].Slot);
    }

    [Fact]
    public void AbilityCastFailed_EnemyAbilityWithoutTargetReportsNoTarget()
    {
        var sim = new MatchSimulation(seed: 9);
        var spec = new AbilitySpec(
            "ability.test.bolt",
            "Test Bolt",
            AbilitySlot.Ability1,
            AbilityCastType.Instant,
            5f,
            5f,
            AbilityTargetType.Enemy,
            new[] { AbilityEffect.Damage(10f) });
        CombatantState caster = TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            abilities: new AbilityLoadout(ability1: spec));
        CombatantState enemy = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 12f));
        sim.AddCombatant(caster);
        sim.AddCombatant(enemy);

        var failures = new List<AbilityCastFailedEvent>();
        sim.AbilityCastFailed += failures.Add;

        sim.Tick(new[]
        {
            new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true),
            InputCommand.Idle(enemy.Id)
        });

        Assert.Single(failures);
        Assert.Equal(AbilityCastFailure.NoTarget, failures[0].Reason);
        Assert.Equal("ability.test.bolt", failures[0].AbilityId);
        Assert.True(caster.Abilities.Ability1!.IsReady);
    }

    private static AbilityLoadout RookKit()
    {
        AbilityCatalogData catalog = TestData.Load<AbilityCatalogData>("abilities.json");
        return AbilityCatalogLoader.BuildLoadout(catalog, "hero.rook");
    }
}
