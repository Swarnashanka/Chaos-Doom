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
    public void Movement_LeavingArenaDrainsHealthUntilDeathAndRespawns()
    {
        WorldGrid grid = Arena(halfX: 4f, halfZ: 4f);
        var sim = new MatchSimulation(seed: 4) { World = grid };
        CombatantState runner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, speed: 6f);
        sim.AddCombatant(runner);
        var killed = new List<KillEvent>();
        sim.Killed += killed.Add;

        var runForward = new[] { new InputCommand(runner.Id, 0f, 1f, 0f, 0f) };

        // 15 ticks (0.5 s) moves 3 m: still inside the 4 m half-depth.
        for (int i = 0; i < 15; i++) sim.Tick(runForward);
        Assert.True(runner.Position.Z < 4f, $"z={runner.Position.Z}");
        Assert.Equal(200f, runner.Health.CurrentHealth, 3);

        // Crossing the edge is allowed, and health starts draining.
        for (int i = 0; i < 15; i++) sim.Tick(runForward);
        Assert.True(runner.Position.Z > 4f, $"z={runner.Position.Z}");
        Assert.True(runner.Health.CurrentHealth < 200f, $"hp={runner.Health.CurrentHealth}");
        Assert.True(runner.Health.CurrentHealth > 0f);
        Assert.True(runner.IsAlive);
        Assert.Equal(0, runner.Deaths);

        // Staying outside kills through the environmental death path.
        for (int i = 0; i < 300 && runner.Deaths == 0; i++) sim.Tick(runForward);
        Assert.Equal(1, runner.Deaths);
        Assert.False(runner.IsAlive);
        Assert.Single(killed);
        Assert.True(killed[0].Environmental);
        Assert.Equal(runner.Id, killed[0].VictimId);

        // The normal 4 s respawn puts the hero back at the spawn point.
        for (int i = 0; i < 130 && !runner.IsAlive; i++) sim.Tick(new[] { InputCommand.Idle(runner.Id) });
        Assert.True(runner.IsAlive);
        Assert.Equal(0f, runner.Position.X, 3);
        Assert.Equal(0f, runner.Position.Y, 3);
        Assert.Equal(0f, runner.Position.Z, 3);
        Assert.Equal(200f, runner.Health.CurrentHealth, 3);
    }

    [Fact]
    public void Movement_InsideArenaDoesNotDrainHealth()
    {
        WorldGrid grid = Arena();
        var sim = new MatchSimulation(seed: 4) { World = grid };
        CombatantState runner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, speed: 6f);
        sim.AddCombatant(runner);

        for (int i = 0; i < 60; i++)
        {
            sim.Tick(new[] { new InputCommand(runner.Id, 0f, 1f, 0f, 0f) });
        }

        Assert.True(runner.Position.Z > 10f, $"z={runner.Position.Z}");
        Assert.Equal(200f, runner.Health.CurrentHealth, 3);
        Assert.Equal(0, runner.Deaths);
    }

    [Fact]
    public void SetHeightAt_LowersAndRaisesSingleCell()
    {
        var grid = new WorldGrid(0f, 0f, 1f, 4, 4);
        grid.SetHeightAt(1.5f, 1.5f, -4.7f);

        Assert.Equal(-4.7f, grid.HeightAt(1.5f, 1.5f), 3);
        Assert.Equal(0f, grid.HeightAt(2.5f, 1.5f), 3);
        Assert.Equal(0f, grid.HeightAt(1.5f, 2.5f), 3);

        grid.SetHeightAt(1.5f, 1.5f, 2f);
        Assert.Equal(2f, grid.HeightAt(1.5f, 1.5f), 3);
    }

    [Fact]
    public void SetHeightRect_AssignsCellsWhoseCentersLieInside()
    {
        var grid = new WorldGrid(0f, 0f, 0.5f, 8, 8);
        grid.SetHeightRect(1f, 1f, 2f, 2f, -4.7f);

        // Cell centres at 1.25 and 1.75 fall inside [1, 2]; cells at 0.75 / 2.25 do not.
        Assert.Equal(-4.7f, grid.HeightAt(1.1f, 1.1f), 3);
        Assert.Equal(-4.7f, grid.HeightAt(1.9f, 1.9f), 3);
        Assert.Equal(-4.7f, grid.HeightAt(1.1f, 1.9f), 3);
        Assert.Equal(0f, grid.HeightAt(0.9f, 1.1f), 3);
        Assert.Equal(0f, grid.HeightAt(2.1f, 1.1f), 3);
        Assert.Equal(0f, grid.HeightAt(1.1f, 2.1f), 3);

        // Exact assignment also raises the same area back up.
        grid.SetHeightRect(1f, 1f, 2f, 2f, 2f);
        Assert.Equal(2f, grid.HeightAt(1.5f, 1.5f), 3);
        Assert.Equal(0f, grid.HeightAt(0.9f, 1.1f), 3);
    }

    [Fact]
    public void IsOutOfBounds_MatchesArenaRectangle()
    {
        var grid = new WorldGrid(-4f, -4f, 1f, 8, 8);

        Assert.False(grid.IsOutOfBounds(0f, 0f));
        Assert.False(grid.IsOutOfBounds(-4f, 4f));
        Assert.True(grid.IsOutOfBounds(4.01f, 0f));
        Assert.True(grid.IsOutOfBounds(0f, -4.01f));
    }

    [Fact]
    public void IsOutOfBounds_ClipsRectangleWithPlayablePolygon()
    {
        var grid = new WorldGrid(-4f, -4f, 1f, 8, 8);
        grid.SetPlayablePolygon(4f, 0f, 0f, 4f, -4f, 0f, 0f, -4f);

        Assert.True(grid.HasPlayablePolygon);
        Assert.False(grid.IsOutOfBounds(0f, 0f));
        Assert.False(grid.IsOutOfBounds(3f, 0f));
        Assert.False(grid.IsOutOfBounds(-2f, -1.5f));
        Assert.True(grid.IsOutOfBounds(3f, 3f));
        Assert.True(grid.IsOutOfBounds(-2.5f, 2.5f));
        Assert.True(grid.IsOutOfBounds(4.2f, 0f));

        grid.ClearPlayablePolygon();
        Assert.False(grid.IsOutOfBounds(3f, 3f));
    }

    [Fact]
    public void RaiseRect_CanRaiseCarvedCellsBackToDefaultHeight()
    {
        var grid = new WorldGrid(-4f, -4f, 1f, 8, 8);
        grid.SetHeightRect(-2f, -2f, 2f, 2f, -4.7f);
        grid.RaiseRect(-0.5f, -0.5f, 0.5f, 0.5f, 0f);

        Assert.Equal(0f, grid.HeightAt(0f, 0f), 3);
        Assert.Equal(-4.7f, grid.HeightAt(1.5f, 1.5f), 3);
    }

    [Fact]
    public void Movement_WalksDownAndBackUpARamp()
    {
        // A lowered floor for x < 0 and a walkable ramp up to ground at x >= 4.
        var grid = new WorldGrid(-8f, -8f, 0.5f, 32, 32);
        for (int column = 0; column < grid.Columns; column++)
        {
            float x = grid.OriginX + (column + 0.5f) * grid.CellSize;
            float height;
            if (x < 0f) height = -1.5f;
            else if (x < 4f) height = -1.5f + (x / 4f) * 1.5f;
            else height = 0f;

            for (int row = 0; row < grid.Rows; row++)
            {
                float z = grid.OriginZ + (row + 0.5f) * grid.CellSize;
                grid.SetHeightAt(x, z, height);
            }
        }

        var sim = new MatchSimulation(seed: 4) { World = grid };
        CombatantState runner = TestCombatant.Create(1, TdmMatch.TeamA, new Vec3(4f, 0f, 0f), speed: 6f);
        sim.AddCombatant(runner);

        // Yaw 270 walks toward -X, down the ramp onto the sunken floor.
        for (int i = 0; i < 42; i++)
        {
            sim.Tick(new[] { new InputCommand(runner.Id, 0f, 1f, 270f, 0f) });
        }

        Assert.True(runner.Position.X < -1f, $"x={runner.Position.X}");
        Assert.Equal(-1.5f, runner.Position.Y, 3);
        Assert.True(runner.IsGrounded);
        Assert.Equal(200f, runner.Health.CurrentHealth, 3);

        // Yaw 90 walks back toward +X, up the ramp to ground level.
        for (int i = 0; i < 46; i++)
        {
            sim.Tick(new[] { new InputCommand(runner.Id, 0f, 1f, 90f, 0f) });
        }

        Assert.True(runner.Position.X > 4f, $"x={runner.Position.X}");
        Assert.Equal(0f, runner.Position.Y, 3);
        Assert.True(runner.IsGrounded);
    }

    [Fact]
    public void SolidBox_BlocksAtBodyHeightAllowsWalkingUnderneathAndSupportsTop()
    {
        WorldGrid grid = Arena();
        grid.AddSolidBox(-2f, -1f, 2f, 1f, 2f, 3f);
        Assert.Equal(1, grid.BoxCount);

        // On the ground the body (0..1.8) passes under a box that starts at 2 m.
        Assert.False(grid.IsBlocked(0f, 0f, CombatantState.BodyRadius, 0f, CombatantState.StepHeight, CombatantState.BodyHeight));
        Assert.Equal(0f, grid.SupportHeightAt(0f, 0f, 0f, CombatantState.StepHeight), 3);
        Assert.Equal(2f, grid.CeilingHeightAt(0f, 0f, CombatantState.BodyRadius, 0f), 3);

        // At a height where the body overlaps the box, the box blocks.
        Assert.True(grid.IsBlocked(0.5f, 0f, CombatantState.BodyRadius, 1f, 1f + CombatantState.StepHeight, CombatantState.BodyHeight));
        Assert.False(grid.IsBlocked(3f, 0f, CombatantState.BodyRadius, 1f, 1f + CombatantState.StepHeight, CombatantState.BodyHeight));

        // Standing on top: within step reach it is support, not a blocker.
        Assert.Equal(3f, grid.SupportHeightAt(0f, 0f, 2.8f, CombatantState.StepHeight), 3);
        Assert.False(grid.IsBlocked(0f, 0f, CombatantState.BodyRadius, 3f, 3f + CombatantState.StepHeight, CombatantState.BodyHeight));
        Assert.True(float.IsPositiveInfinity(grid.CeilingHeightAt(0f, 0f, CombatantState.BodyRadius, 3f)));
    }

    [Fact]
    public void SolidPrism_MatchesConvexFootprintAndSupportsTop()
    {
        var grid = new WorldGrid(0f, 0f, 1f, 10, 10);
        // A diamond whose AABB is the 0..8 square but whose interior is
        // |x - 4| + |z - 4| <= 4, extruded between y=1 and y=2.5.
        grid.AddSolidPrism(1f, 2.5f, new[] { 4f, 0f, 8f, 4f, 4f, 8f, 0f, 4f });
        Assert.Equal(1, grid.PrismCount);
        Assert.Equal(0, grid.BoxCount);

        Assert.True(grid.IsSolidAt(4f, 1.5f, 4f));
        Assert.False(grid.IsSolidAt(0.5f, 1.5f, 0.5f), "AABB corner is outside the prism.");
        Assert.Equal(2.5f, grid.SupportHeightAt(4f, 4f, 0f, 3f), 3);
        Assert.Equal(0f, grid.SupportHeightAt(0.5f, 0.5f, 0f, 3f), 3);
        Assert.Equal(1f, grid.CeilingHeightAt(4f, 4f, 0.2f, 0f), 3);

        // The body is stopped at the diamond face but not at the AABB corner.
        Assert.True(grid.IsBlocked(4f, 4f, 0.2f, 0f, 0.5f));
        Assert.False(grid.IsBlocked(0.5f, 0.5f, 0.2f, 0f, 0.5f));
        Assert.False(grid.IsBlocked(4f, 4f, 0.2f, 2.5f, 3f));

        // A duplicated closing vertex is accepted.
        grid.AddSolidPrism(1f, 2f, new[] { 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f });
        Assert.Equal(2, grid.PrismCount);
    }

    [Fact]
    public void IsBlocked_AllowsNextRampStepRelativeToTargetCellButStillBlocksWalls()
    {
        var grid = new WorldGrid(0f, 0f, 0.5f, 8, 8);
        grid.SetHeightAt(0.75f, 0.25f, 0.4f);
        grid.SetHeightAt(1.25f, 0.25f, 0.8f);

        // Feet at 0 can reach the 0.4 m target cell (maxTop 0.45). The next
        // cell is 0.8 m, above the absolute 0.45 limit, but within one step of
        // the target surface, so the 0.45 m body circle does not wedge there.
        Assert.False(grid.IsBlocked(0.75f, 0.25f, 0.45f, 0f, 0.45f, 1.8f));

        // A real wall more than one step above the target still blocks.
        grid.SetHeightAt(1.25f, 0.25f, 1.5f);
        Assert.True(grid.IsBlocked(0.75f, 0.25f, 0.45f, 0f, 0.45f, 1.8f));

        // Solid boxes keep the normal absolute maxTopHeight rule even when
        // their top is below the relaxed heightfield step limit.
        grid.SetHeightAt(1.25f, 0.25f, 0.8f);
        grid.AddSolidBox(0.7f, 0.2f, 0.8f, 0.3f, 0f, 0.7f);
        Assert.True(grid.IsBlocked(0.75f, 0.25f, 0.45f, 0f, 0.45f, 1.8f));
    }

    [Fact]
    public void Movement_LandsOnFloatingSolidBox()
    {
        WorldGrid grid = Arena();
        grid.AddSolidBox(-2f, -1f, 2f, 1f, 2f, 3f);
        var sim = new MatchSimulation(seed: 4) { World = grid };
        CombatantState drop = TestCombatant.Create(1, TdmMatch.TeamA, new Vec3(0f, 5f, 0f));
        sim.AddCombatant(drop);

        for (int i = 0; i < 60; i++)
        {
            sim.Tick(new[] { InputCommand.Idle(drop.Id) });
        }

        Assert.Equal(3f, drop.Position.Y, 3);
        Assert.True(drop.IsGrounded);
    }

    [Fact]
    public void Movement_JetpackStopsAtSolidBoxUnderside()
    {
        WorldGrid grid = Arena();
        grid.AddSolidBox(-2f, -1f, 2f, 1f, 2f, 3f);
        var sim = new MatchSimulation(seed: 4) { World = grid };
        CombatantState runner = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, speed: 6f);
        sim.AddCombatant(runner);

        // Thrust straight up from underneath the box: the head stops at 2 m.
        for (int i = 0; i < 30; i++)
        {
            sim.Tick(new[] { new InputCommand(runner.Id, 0f, 0f, 0f, 0f, jetpack: true) });
        }

        Assert.Equal(2f - CombatantState.BodyHeight, runner.Position.Y, 3);
        Assert.False(runner.IsGrounded);

        // Sliding sideways is still possible underneath the box while the head
        // touches its underside; the body stays below the box bottom.
        for (int i = 0; i < 8; i++)
        {
            sim.Tick(new[] { new InputCommand(runner.Id, 1f, 0f, 0f, 0f, jetpack: true) });
        }

        Assert.True(runner.Position.X > 1.2f, $"x={runner.Position.X}");
        Assert.True(runner.Position.Y + CombatantState.BodyHeight <= 2.001f, $"y={runner.Position.Y}");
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
