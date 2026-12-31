using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Movement;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Prediction;
using ChaosDoom.Core.Replication;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Tests;

public sealed class PredictionTests
{
    [Fact]
    public void Prediction_MatchesAuthoritativeMovementEveryTick()
    {
        MatchSimulation host = CreateSimulation();
        CombatantState combatant = host.Combatants[0];
        float weaponMultiplier = combatant.Weapon.MoveSpeedMultiplier;
        var predictor = new ClientPrediction(
            combatant.Id,
            CombatantMovement.CreateTuning(combatant.BaseSpeed));

        MatchSnapshot initial = SnapshotCapture.From(host);
        Assert.True(predictor.Reconcile(initial.Find(combatant.Id)!, 0, 0, weaponMultiplier));

        for (int tick = 1; tick <= 120; tick++)
        {
            InputCommand input = BuildInput(tick);
            host.Tick(new[] { input });

            uint sequence = predictor.RecordInput(input);
            Assert.Equal((uint)tick, sequence);
            Assert.True(predictor.Predict(input, MatchSimulation.TickSeconds, weaponMultiplier));

            Assert.Equal(combatant.Position.X, predictor.Position.X, 3);
            Assert.Equal(combatant.Position.Y, predictor.Position.Y, 3);
            Assert.Equal(combatant.Position.Z, predictor.Position.Z, 3);
            Assert.Equal(combatant.Velocity.X, predictor.Velocity.X, 3);
            Assert.Equal(combatant.Velocity.Y, predictor.Velocity.Y, 3);
            Assert.Equal(combatant.Velocity.Z, predictor.Velocity.Z, 3);
            Assert.Equal(combatant.IsGrounded, predictor.IsGrounded);
            Assert.Equal(combatant.Jetpack.NormalizedFuel, predictor.JetpackNormalized, 4);
            Assert.Equal(combatant.Jetpack.SecondsSinceThrust, predictor.JetpackSecondsSinceThrust, 4);
        }

        Assert.Equal(ClientPrediction.DefaultMaxPendingInputs, predictor.PendingCount);
        Assert.Equal(120 - ClientPrediction.DefaultMaxPendingInputs, predictor.DroppedInputCount);
        Assert.Equal(0, predictor.HardSnapCount - 1);
        Assert.Equal(0, predictor.StaleSnapshotsIgnored);
    }

    [Fact]
    public void Prediction_ReplaysUnacknowledgedInputsAndPrunesAcked()
    {
        MatchSimulation host = CreateSimulation();
        CombatantState combatant = host.Combatants[0];
        float weaponMultiplier = combatant.Weapon.MoveSpeedMultiplier;
        var predictor = new ClientPrediction(
            combatant.Id,
            CombatantMovement.CreateTuning(combatant.BaseSpeed));

        MatchSnapshot initial = SnapshotCapture.From(host);
        Assert.True(predictor.Reconcile(initial.Find(combatant.Id)!, 0, 0, weaponMultiplier));

        MatchSnapshot? snapshotTen = null;
        MatchSnapshot? snapshotTwenty = null;
        for (int tick = 1; tick <= 40; tick++)
        {
            InputCommand input = BuildInput(tick);
            host.Tick(new[] { input });
            predictor.RecordInput(input);
            predictor.Predict(input, MatchSimulation.TickSeconds, weaponMultiplier);

            if (tick == 10) snapshotTen = SnapshotCapture.From(host);
            if (tick == 20) snapshotTwenty = SnapshotCapture.From(host);
        }

        Vec3 predictedAt40 = predictor.Position;
        AssertClose(combatant.Position, predictedAt40, 1e-3f);

        // The server snapshot from tick 10 arrives while the client is already
        // at tick 40: acknowledged inputs 1..10 drop out and 11..40 replay.
        Assert.True(predictor.Reconcile(
            snapshotTen!.Find(combatant.Id)!, 10, 10, weaponMultiplier));
        Assert.Equal(10u, predictor.LastAcknowledgedSequence);
        Assert.Equal(30, predictor.PendingCount);
        Assert.Equal(30, predictor.ReplayedTicks);
        AssertClose(combatant.Position, predictor.Position, 1e-3f);
        AssertClose(predictedAt40, predictor.Position, 1e-3f);

        // A newer snapshot acknowledges half of the remaining queue.
        Assert.True(predictor.Reconcile(
            snapshotTwenty!.Find(combatant.Id)!, 20, 20, weaponMultiplier));
        Assert.Equal(20u, predictor.LastAcknowledgedSequence);
        Assert.Equal(20, predictor.PendingCount);
        Assert.Equal(50, predictor.ReplayedTicks);
        AssertClose(combatant.Position, predictor.Position, 1e-3f);

        // Stale snapshots never advance the base tick, ack, or pending queue.
        Assert.False(predictor.Reconcile(
            snapshotTwenty.Find(combatant.Id)!, 20, 40, weaponMultiplier));
        Assert.Equal(20u, predictor.LastAcknowledgedSequence);
        Assert.Equal(20, predictor.PendingCount);
        Assert.Equal(1, predictor.StaleSnapshotsIgnored);

        // Acknowledging everything empties the queue without changing the result.
        MatchSnapshot at40 = SnapshotCapture.From(host);
        Assert.True(predictor.Reconcile(at40.Find(combatant.Id)!, 40, 40, weaponMultiplier));
        Assert.Equal(40u, predictor.LastAcknowledgedSequence);
        Assert.Equal(0, predictor.PendingCount);
        AssertClose(combatant.Position, predictor.Position, 1e-3f);
        AssertClose(Vec3.Zero, predictor.RenderOffset, 1e-3f);
    }

    [Fact]
    public void Prediction_ReplaysJetpackAndStatusMovement()
    {
        MatchSimulation host = CreateSimulation();
        CombatantState combatant = host.Combatants[0];
        combatant.ApplyEffect(new StatusEffect(StatusEffectKind.Slow, 0.35f, 3f, "hero.slow"));
        combatant.ApplyEffect(new StatusEffect(StatusEffectKind.Haste, 0.15f, 2f, "hero.haste"));

        float weaponMultiplier = combatant.Weapon.MoveSpeedMultiplier;
        var predictor = new ClientPrediction(
            combatant.Id,
            CombatantMovement.CreateTuning(combatant.BaseSpeed));
        MatchSnapshot initial = SnapshotCapture.From(host);
        Assert.Equal(2, initial.Find(combatant.Id)!.Statuses.Count);
        Assert.True(predictor.Reconcile(initial.Find(combatant.Id)!, 0, 0, weaponMultiplier));
        Assert.Equal(2, predictor.StatusCount);
        Assert.Equal(0.8f, predictor.MovementMultiplier, 3);

        for (int tick = 1; tick <= 100; tick++)
        {
            bool thrust = tick >= 4 && tick <= 40;
            var input = new InputCommand(
                combatant.Id,
                MathF.Sin(tick * 0.2f),
                0.8f,
                tick * 5f,
                0f,
                jump: tick is 3 or 70,
                jetpack: thrust);
            host.Tick(new[] { input });
            predictor.RecordInput(input);
            predictor.Predict(input, MatchSimulation.TickSeconds, weaponMultiplier);

            AssertClose(combatant.Position, predictor.Position, 1e-3f);
            AssertClose(combatant.Velocity, predictor.Velocity, 1e-3f);
            Assert.Equal(combatant.IsGrounded, predictor.IsGrounded);
            Assert.Equal(combatant.Jetpack.NormalizedFuel, predictor.JetpackNormalized, 3);
            Assert.Equal(combatant.Jetpack.SecondsSinceThrust, predictor.JetpackSecondsSinceThrust, 3);
        }

        Assert.True(combatant.Jetpack.NormalizedFuel < 1f, "Jetpack should have consumed fuel.");
    }

    [Fact]
    public void Prediction_SmallCorrectionsAreVisuallySmoothedAndBounded()
    {
        var predictor = new ClientPrediction(1, CombatantMovement.CreateTuning(6.5f));
        CombatantSnapshot baseSnapshot = CreateSnapshot(new Vec3(0f, 0f, 0f));
        Assert.True(predictor.Reconcile(baseSnapshot, 1, 0, 1f));
        Assert.Equal(1, predictor.HardSnapCount);

        var move = new InputCommand(1, 0f, 1f, 0f, 0f);
        uint sequence = predictor.RecordInput(move);
        Assert.True(predictor.Predict(move, MatchSimulation.TickSeconds, 1f));
        Vec3 predicted = predictor.Position;

        // The server lands 0.4 m away from the client prediction.
        CombatantSnapshot server = CreateSnapshot(
            new Vec3(predicted.X + 0.4f, predicted.Y, predicted.Z));
        Assert.True(predictor.Reconcile(server, 2, sequence, 1f));

        Assert.Equal(0, predictor.PendingCount);
        AssertClose(server.Position, predictor.Position, 1e-4f);
        AssertClose(predicted, predictor.RenderPosition, 1e-4f);
        Assert.Equal(0.4f, predictor.RenderOffset.Magnitude, 3);
        Assert.Equal(0.4f, predictor.LastCorrectionDistance, 3);
        Assert.Equal(1, predictor.HardSnapCount);

        float offsetBeforeDecay = predictor.RenderOffset.Magnitude;
        predictor.DecayVisualOffset(0.05f);
        Assert.True(predictor.RenderOffset.Magnitude < offsetBeforeDecay);
        predictor.DecayVisualOffset(2f);
        Assert.Equal(0f, predictor.RenderOffset.Magnitude, 4);

        // A larger but non-teleport correction is clamped to the visual budget.
        Vec3 currentPredicted = predictor.Position;
        CombatantSnapshot clampServer = CreateSnapshot(
            new Vec3(currentPredicted.X + ClientPrediction.MaxVisualOffset + 0.6f,
                currentPredicted.Y,
                currentPredicted.Z));
        Assert.True(predictor.Reconcile(clampServer, 3, sequence + 1, 1f));
        Assert.Equal(ClientPrediction.MaxVisualOffset, predictor.RenderOffset.Magnitude, 3);
        Assert.Equal(1, predictor.HardSnapCount);
        Assert.True(predictor.MaxSmoothedCorrection <= ClientPrediction.MaxVisualOffset + 1e-4f);

        // A teleport-sized error hard-snaps instead of sliding across the arena.
        Vec3 beforeSnap = predictor.Position;
        CombatantSnapshot teleported = CreateSnapshot(
            new Vec3(beforeSnap.X + ClientPrediction.HardSnapDistance + 1f,
                beforeSnap.Y,
                beforeSnap.Z));
        Assert.True(predictor.Reconcile(teleported, 4, sequence + 1, 1f));
        AssertClose(Vec3.Zero, predictor.RenderOffset, 1e-4f);
        Assert.Equal(2, predictor.HardSnapCount);
        Assert.True(predictor.MaxCorrectionDistance > ClientPrediction.HardSnapDistance);
    }

    [Fact]
    public void Prediction_DeathAndRespawnHardSnapAndClearPendingInputs()
    {
        var predictor = new ClientPrediction(1, CombatantMovement.CreateTuning(6.5f));
        CombatantSnapshot alive = CreateSnapshot(new Vec3(2f, 0f, 3f));
        Assert.True(predictor.Reconcile(alive, 1, 0, 1f));

        var move = new InputCommand(1, 1f, 0f, 0f, 0f);
        for (int i = 0; i < 4; i++) predictor.RecordInput(move);
        Assert.Equal(4, predictor.PendingCount);

        CombatantSnapshot dead = CreateSnapshot(new Vec3(2f, 0f, 3f), alive: false);
        Assert.True(predictor.Reconcile(dead, 2, 0, 1f));
        Assert.False(predictor.IsAlive);
        Assert.Equal(0, predictor.PendingCount);
        Assert.False(predictor.Predict(move, MatchSimulation.TickSeconds, 1f));
        int snapsAfterDeath = predictor.HardSnapCount;

        CombatantSnapshot respawned = CreateSnapshot(new Vec3(-20f, 0f, -5f), alive: true);
        Assert.True(predictor.Reconcile(respawned, 3, 0, 1f));
        Assert.True(predictor.IsAlive);
        Assert.Equal(snapsAfterDeath + 1, predictor.HardSnapCount);
        AssertClose(respawned.Position, predictor.Position, 1e-4f);
        AssertClose(Vec3.Zero, predictor.RenderOffset, 1e-4f);
    }

    [Fact]
    public void Prediction_PendingQueueIsBoundedAndRejectsWrongCombatant()
    {
        var predictor = new ClientPrediction(1, CombatantMovement.CreateTuning(6.5f), maxPendingInputs: 3);
        var input = new InputCommand(1, 0f, 0f, 0f, 0f);
        for (int i = 0; i < 5; i++) predictor.RecordInput(input);

        Assert.Equal(3, predictor.PendingCount);
        Assert.Equal(2, predictor.DroppedInputCount);
        Assert.Equal(3u, predictor.PendingAt(0)!.Value.Sequence);
        Assert.Equal(5u, predictor.PendingAt(2)!.Value.Sequence);

        CombatantSnapshot wrong = CreateSnapshot(Vec3.Zero);
        wrong.Id = 99;
        Assert.Throws<ArgumentException>(() => predictor.Reconcile(wrong, 1, 0, 1f));
    }

    [Fact]
    public void Prediction_ReassignKeepsInputSequenceMonotonic()
    {
        var predictor = new ClientPrediction(1, CombatantMovement.CreateTuning(6.5f));
        var input = new InputCommand(1, 0f, 0f, 0f, 0f);
        Assert.Equal(1u, predictor.RecordInput(input));
        Assert.Equal(2u, predictor.RecordInput(input));

        predictor.Reassign(2, CombatantMovement.CreateTuning(7f));
        Assert.Equal(2, predictor.CombatantId);
        Assert.Equal(7f, predictor.Tuning.BaseSpeed, 3);
        Assert.Equal(0, predictor.PendingCount);
        Assert.False(predictor.HasAuthoritativeBase);
        Assert.False(predictor.IsAlive);

        Assert.Equal(3u, predictor.RecordInput(input));
    }

    [Fact]
    public void RemoteInterpolation_InterpolatesPositionAndWrappedYaw()
    {
        var buffer = new RemoteInterpolationBuffer();
        Assert.False(buffer.TryEvaluate(10f, out _, out _));

        Assert.True(buffer.Push(10, new Vec3(0f, 0f, 0f), 350f, new Vec3(6f, 0f, 0f)));
        Assert.True(buffer.Push(12, new Vec3(4f, 0f, 0f), 10f, new Vec3(6f, 0f, 0f)));
        Assert.False(buffer.Push(11, new Vec3(2f, 0f, 0f), 0f, new Vec3(6f, 0f, 0f)));
        Assert.False(buffer.Push(12, new Vec3(4f, 0f, 0f), 10f, new Vec3(6f, 0f, 0f)));
        Assert.Equal(2, buffer.Count);

        Assert.True(buffer.TryEvaluate(11f, out Vec3 midpoint, out float midpointYaw));
        AssertClose(new Vec3(2f, 0f, 0f), midpoint, 1e-4f);
        Assert.Equal(0f, midpointYaw, 2);

        Assert.True(buffer.TryEvaluate(9f, out Vec3 before, out float beforeYaw));
        AssertClose(Vec3.Zero, before, 1e-4f);
        Assert.Equal(350f, beforeYaw, 2);

        Assert.True(buffer.TryEvaluate(12f, out Vec3 latest, out float latestYaw));
        AssertClose(new Vec3(4f, 0f, 0f), latest, 1e-4f);
        Assert.Equal(10f, latestYaw, 2);

        // Interpolating across the two 20 Hz samples produces small monotonic steps.
        float previousX = 0f;
        for (int step = 0; step <= 6; step++)
        {
            float renderTick = 10f + step * (2f / 6f);
            Assert.True(buffer.TryEvaluate(renderTick, out Vec3 position, out _));
            if (step > 0)
            {
                Assert.True(position.X > previousX);
                Assert.True(position.X - previousX <= 4f / 6f + 1e-3f);
            }
            previousX = position.X;
        }
    }

    [Fact]
    public void RemoteInterpolation_ExtrapolationIsCappedAndTeleportsSnap()
    {
        var buffer = new RemoteInterpolationBuffer();
        buffer.Push(20, new Vec3(0f, 0f, 0f), 0f, new Vec3(10f, 0f, 0f));
        buffer.Push(22, new Vec3(1f, 0f, 0f), 0f, new Vec3(10f, 0f, 0f));

        // 1.5 ticks past the newest sample = 0.05 s, so +0.5 m along X.
        Assert.True(buffer.TryEvaluate(23.5f, out Vec3 extrapolated, out _));
        AssertClose(new Vec3(1.5f, 0f, 0f), extrapolated, 1e-4f);

        // A long gap must not run away; extrapolation stops at 0.15 s.
        Assert.True(buffer.TryEvaluate(200f, out Vec3 capped, out _));
        AssertClose(
            new Vec3(1f + 10f * RemoteInterpolationBuffer.MaxExtrapolationSeconds, 0f, 0f),
            capped,
            1e-4f);

        // Ring capacity drops the oldest sample.
        buffer.Push(24, new Vec3(2f, 0f, 0f), 0f, new Vec3(10f, 0f, 0f));
        buffer.Push(26, new Vec3(3f, 0f, 0f), 0f, new Vec3(10f, 0f, 0f));
        buffer.Push(28, new Vec3(4f, 0f, 0f), 0f, new Vec3(10f, 0f, 0f));
        Assert.Equal(RemoteInterpolationBuffer.Capacity, buffer.Count);
        Assert.Equal(22, buffer.OldestTick);
        Assert.Equal(28, buffer.LatestTick);

        // A respawn/teleport starts a fresh segment instead of sliding across the map.
        Assert.True(buffer.Push(30, new Vec3(80f, 0f, 0f), 180f, Vec3.Zero));
        Assert.Equal(1, buffer.Count);
        Assert.True(buffer.TryEvaluate(29f, out Vec3 snapped, out float yaw));
        AssertClose(new Vec3(80f, 0f, 0f), snapped, 1e-4f);
        Assert.Equal(180f, yaw, 2);
    }

    [Fact]
    public void InputLog_DeterministicReplayHashIsStable()
    {
        MatchSimulation original = CreateReplaySimulation();
        var recorder = new MatchRecorder(original);
        for (int tick = 0; tick < 150; tick++)
        {
            var inputs = new List<InputCommand>();
            for (int i = 0; i < original.Combatants.Count; i++)
            {
                CombatantState c = original.Combatants[i];
                inputs.Add(new InputCommand(
                    c.Id,
                    MathF.Sin((tick + i * 9) * 0.07f),
                    i % 2 == 0 ? 1f : -1f,
                    InputCommand.NormalizeYaw(tick * 6f + i * 90f),
                    0f,
                    fire: (tick + i) % 3 == 0));
            }

            recorder.Tick(inputs);
        }

        byte[] encoded = recorder.Log.Encode();
        MatchSimulation replay = CreateReplaySimulation();
        uint replayedHash = ReplayRunner.Run(replay, InputLog.Decode(encoded));

        Assert.Equal(original.StateHash(), replayedHash);
        // Pinned compatibility hash: movement extraction and snapshot changes
        // must not alter deterministic simulation results or replay encoding.
        Assert.Equal(0xB94E9BDDu, replayedHash);
    }

    private static MatchSimulation CreateSimulation()
    {
        var sim = new MatchSimulation(seed: 101, scoreLimit: 0, durationSeconds: 300f);
        sim.AddCombatant(TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            new Vec3(0f, 0f, 0f),
            speed: 6.5f,
            weapon: TestWeapon.Create(moveSpeedMultiplier: 1.05f)));
        return sim;
    }

    private static MatchSimulation CreateReplaySimulation()
    {
        var sim = new MatchSimulation(seed: 13, scoreLimit: 30, hitConeDegrees: 3f, headshotChance: 0.1f);
        for (int id = 1; id <= 4; id++)
        {
            bool teamA = id <= 2;
            Vec3 spawn = teamA
                ? new Vec3(-12f, 0f, (id - 1) * 5f)
                : new Vec3(12f, 0f, (id - 3) * 5f);
            sim.AddCombatant(TestCombatant.Create(
                id,
                teamA ? TdmMatch.TeamA : TdmMatch.TeamB,
                spawn));
        }

        return sim;
    }

    private static InputCommand BuildInput(int tick)
    {
        return new InputCommand(
            1,
            MathF.Sin(tick * 0.11f),
            MathF.Cos(tick * 0.09f),
            (tick * 7f) % 360f,
            0f,
            jump: tick is 5 or 55,
            jetpack: tick is >= 15 and < 35);
    }

    private static CombatantSnapshot CreateSnapshot(Vec3 position, bool alive = true)
    {
        return new CombatantSnapshot
        {
            Id = 1,
            Team = 0,
            Position = position,
            Velocity = Vec3.Zero,
            YawDegrees = 0f,
            IsAlive = alive,
            IsGrounded = true,
            JetpackNormalized = 1f,
            JetpackSecondsSinceThrust = 0f
        };
    }

    private static void AssertClose(Vec3 expected, Vec3 actual, float tolerance)
    {
        Assert.Equal(expected.X, actual.X, tolerance);
        Assert.Equal(expected.Y, actual.Y, tolerance);
        Assert.Equal(expected.Z, actual.Z, tolerance);
    }
}
