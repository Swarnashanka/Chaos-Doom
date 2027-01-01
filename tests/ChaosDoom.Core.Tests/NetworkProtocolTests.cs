using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Networking;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Replication;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Tests;

/// <summary>
/// Verifies the reliable transport envelope used by the Fusion adapter: message
/// framing, input round-trips, and the keyframe/delta receiver contract.
/// </summary>
public sealed class NetworkProtocolTests
{
    [Fact]
    public void Protocol_KeyframeRoundTrips()
    {
        MatchSimulation sim = CreateSimulation(seed: 31);
        RunTicks(sim, 30);

        MatchSnapshot snapshot = SnapshotCapture.From(sim);
        byte[] packet = MatchProtocol.EncodeKeyframe(snapshot);

        Assert.Equal(MatchMessageKind.Keyframe, MatchProtocol.ReadKind(packet));
        Assert.Equal(
            SnapshotCodec.Encode(snapshot),
            SnapshotCodec.Encode(MatchProtocol.ReadKeyframe(packet)));
    }

    [Fact]
    public void Protocol_InputRoundTripsEveryField()
    {
        var input = new InputCommand(
            combatantId: 103,
            moveX: -0.75f,
            moveZ: 0.5f,
            yawDegrees: 450f,
            pitchDegrees: -32f,
            jump: true,
            jetpack: false,
            fire: true,
            reload: false,
            ability1: true,
            ability2: false,
            ultimate: true,
            melee: true,
            swap: true,
            airSlam: true,
            grenade: true);

        InputCommand decoded = MatchProtocol.ReadInput(MatchProtocol.EncodeInput(input));

        Assert.Equal(103, decoded.CombatantId);
        Assert.Equal(-0.75f, decoded.MoveX, 3);
        Assert.Equal(0.5f, decoded.MoveZ, 3);
        Assert.Equal(90f, decoded.YawDegrees, 3);
        Assert.Equal(-32f, decoded.PitchDegrees, 3);
        Assert.True(decoded.Jump);
        Assert.False(decoded.Jetpack);
        Assert.True(decoded.Fire);
        Assert.False(decoded.Reload);
        Assert.True(decoded.Ability1);
        Assert.False(decoded.Ability2);
        Assert.True(decoded.Ultimate);
        Assert.True(decoded.Melee);
        Assert.True(decoded.Swap);
        Assert.True(decoded.AirSlam);
        Assert.True(decoded.Grenade);

        // All new flags clear must round-trip as false, not bleed bits between bytes.
        InputCommand plain = MatchProtocol.ReadInput(MatchProtocol.EncodeInput(
            new InputCommand(4, 0f, 0f, 0f, 0f, melee: true)));
        Assert.True(plain.Melee);
        Assert.False(plain.AirSlam);
        Assert.False(plain.Grenade);
        Assert.False(plain.Swap);
    }

    [Fact]
    public void Protocol_SequencedInputRoundTripsSequenceAndState()
    {
        var input = new InputCommand(
            combatantId: 7,
            moveX: 0.25f,
            moveZ: -0.5f,
            yawDegrees: 123f,
            pitchDegrees: 12f,
            jump: true,
            jetpack: true,
            airSlam: true);

        byte[] packet = MatchProtocol.EncodeInput(input, sequence: 0x1234);
        SequencedInput decoded = MatchProtocol.ReadSequencedInput(packet);

        Assert.Equal(0x1234u, decoded.Sequence);
        Assert.Equal(7, decoded.Input.CombatantId);
        Assert.Equal(0.25f, decoded.Input.MoveX, 3);
        Assert.Equal(-0.5f, decoded.Input.MoveZ, 3);
        Assert.Equal(123f, decoded.Input.YawDegrees, 3);
        Assert.Equal(12f, decoded.Input.PitchDegrees, 3);
        Assert.True(decoded.Input.Jump);
        Assert.True(decoded.Input.Jetpack);
        Assert.True(decoded.Input.AirSlam);
        Assert.Equal(MatchMessageKind.Input, MatchProtocol.ReadKind(packet));
        Assert.Equal(input.CombatantId, MatchProtocol.ReadInput(packet).CombatantId);
    }

    [Fact]
    public void Protocol_SnapshotPacketsCarryInputAck()
    {
        MatchSimulation sim = CreateSimulation(seed: 37);
        RunTicks(sim, 10);
        MatchSnapshot first = SnapshotCapture.From(sim);

        byte[] keyframe = MatchProtocol.EncodeKeyframe(first, ackSequence: 17);
        KeyframePacket decodedKeyframe = MatchProtocol.ReadKeyframePacket(keyframe);
        Assert.Equal(17u, decodedKeyframe.AckSequence);
        Assert.Equal(
            SnapshotCodec.Encode(first),
            SnapshotCodec.Encode(decodedKeyframe.Snapshot));

        RunTicks(sim, 5);
        MatchSnapshot second = SnapshotCapture.From(sim);
        MatchSnapshotDelta delta = SnapshotDelta.Compute(first, second);
        byte[] deltaPacket = MatchProtocol.EncodeDelta(delta, ackSequence: 29);
        DeltaPacket decodedDelta = MatchProtocol.ReadDeltaPacket(deltaPacket);
        Assert.Equal(29u, decodedDelta.AckSequence);
        Assert.Equal(
            SnapshotCodec.Encode(second),
            SnapshotCodec.Encode(SnapshotDelta.Apply(first, decodedDelta.Delta)));
    }

    [Fact]
    public void Broadcaster_PropagatesAckThroughReceiver()
    {
        MatchSimulation sim = CreateSimulation(seed: 39);
        var broadcaster = new SnapshotBroadcaster { KeyframeInterval = 4 };
        broadcaster.AddPlayer(playerId: 3);
        var receiver = new SnapshotReceiver();

        sim.Tick(CreateInputs(sim.TickCount));
        MatchSnapshot first = SnapshotCapture.From(sim);
        Assert.Equal(
            SnapshotApplyResult.Applied,
            receiver.Apply(broadcaster.Build(3, first, ackSequence: 12)));
        Assert.Equal(12u, receiver.CurrentAckSequence);

        sim.Tick(CreateInputs(sim.TickCount));
        MatchSnapshot second = SnapshotCapture.From(sim);
        Assert.Equal(
            SnapshotApplyResult.Applied,
            receiver.Apply(broadcaster.Build(3, second, ackSequence: 15)));
        Assert.Equal(15u, receiver.CurrentAckSequence);

        // A stale keyframe with a newer ack must not rewind the accepted state
        // or advance the acknowledgement sequence.
        byte[] stale = MatchProtocol.EncodeKeyframe(first, ackSequence: 99);
        Assert.Equal(SnapshotApplyResult.Stale, receiver.Apply(stale));
        Assert.Equal(15u, receiver.CurrentAckSequence);
        Assert.Equal(second.Tick, receiver.Current!.Tick);

        // A keyframe request after a resync carries the latest ack again.
        byte[] resync = broadcaster.Build(3, second, forceKeyframe: true, ackSequence: 22);
        receiver.Reset();
        Assert.Equal(SnapshotApplyResult.Applied, receiver.Apply(resync));
        Assert.Equal(22u, receiver.CurrentAckSequence);
    }

    [Fact]
    public void Protocol_RejectsUnknownInputFlagBits()
    {
        byte[] packet = MatchProtocol.EncodeInput(new InputCommand(1, 0f, 0f, 0f, 0f));

        // Layout: kind, version, combatantId, four float varints, actions, extra.
        byte[] badExtra = (byte[])packet.Clone();
        badExtra[badExtra.Length - 1] = 0x10;
        Assert.Throws<FormatException>(() => MatchProtocol.ReadInput(badExtra));

        byte[] badActions = (byte[])packet.Clone();
        badActions[badActions.Length - 2] = 0x80;
        Assert.Throws<FormatException>(() => MatchProtocol.ReadInput(badActions));

        // The top nibble of the extra byte is valid for Melee/Swap/AirSlam/Grenade.
        byte[] validExtra = (byte[])packet.Clone();
        validExtra[validExtra.Length - 1] = 0x0F;
        InputCommand decoded = MatchProtocol.ReadInput(validExtra);
        Assert.True(decoded.Melee);
        Assert.True(decoded.Swap);
        Assert.True(decoded.AirSlam);
        Assert.True(decoded.Grenade);
    }

    [Fact]
    public void Protocol_WelcomeCarriesAssignment()
    {
        byte[] packet = MatchProtocol.EncodeWelcome(combatantId: 202, tick: 1234);
        WelcomeMessage welcome = MatchProtocol.ReadWelcome(packet);

        Assert.Equal(202, welcome.CombatantId);
        Assert.Equal(1234, welcome.Tick);
        Assert.Equal(MatchMessageKind.Welcome, MatchProtocol.ReadKind(packet));
    }

    [Fact]
    public void Protocol_HeroSelectCarriesHeroId()
    {
        byte[] packet = MatchProtocol.EncodeHeroSelect("hero.kestrel");

        Assert.Equal(MatchMessageKind.HeroSelect, MatchProtocol.ReadKind(packet));
        Assert.Equal("hero.kestrel", MatchProtocol.ReadHeroSelect(packet));
        Assert.Throws<ArgumentException>(() => MatchProtocol.EncodeHeroSelect("  "));
    }

    [Fact]
    public void Protocol_RejectsUnknownVersion()
    {
        Assert.Equal(4, MatchProtocol.Version);

        byte[] packet = MatchProtocol.EncodeKeyframeRequest();
        packet[1] = 9;

        Assert.Throws<FormatException>(() => MatchProtocol.ReadKind(packet));

        // Legacy protocol versions 2 and 3 are rejected: P0-5 requires all
        // devices on the same build/protocol version.
        foreach (byte legacyVersion in new byte[] { 1, 2, 3 })
        {
            byte[] legacy = MatchProtocol.EncodeKeyframeRequest();
            legacy[1] = legacyVersion;
            Assert.Throws<FormatException>(() => MatchProtocol.ReadKind(legacy));
            Assert.Throws<FormatException>(() => MatchProtocol.IsKeyframeRequest(legacy));
        }
    }

    [Fact]
    public void Protocol_EveryMessageKindRoundTripsOnVersion4()
    {
        byte[][] packets =
        {
            MatchProtocol.EncodeKeyframeRequest(),
            MatchProtocol.EncodeHeroSelect("hero.wisp"),
            MatchProtocol.EncodeInput(new InputCommand(1, 0f, 0f, 0f, 0f)),
            MatchProtocol.EncodeWelcome(3, 12, "hero.wisp"),
            MatchProtocol.EncodeSessionRejected(NetworkSessionFailure.SessionFull, "full"),
            MatchProtocol.EncodeHostClosing(),
            MatchProtocol.EncodeMatchRestart(42),
            MatchProtocol.EncodeRematchRequest()
        };

        foreach (byte[] packet in packets)
        {
            Assert.Equal(MatchProtocol.Version, packet[1]);
            MatchMessageKind kind = MatchProtocol.ReadKind(packet);
            Assert.InRange((int)kind, 1, 10);
        }

        Assert.Throws<FormatException>(() => MatchProtocol.ReadKind(new byte[] { 0, MatchProtocol.Version }));
        Assert.Throws<FormatException>(() => MatchProtocol.ReadKind(new byte[] { 11, MatchProtocol.Version }));
    }

    [Fact]
    public void Protocol_SessionRejectedRoundTripsReasonAndDetail()
    {
        byte[] packet = MatchProtocol.EncodeSessionRejected(
            NetworkSessionFailure.SessionFull,
            "The host has no free player slots.");

        Assert.Equal(MatchMessageKind.SessionRejected, MatchProtocol.ReadKind(packet));
        SessionRejectedMessage rejected = MatchProtocol.ReadSessionRejected(packet);
        Assert.Equal(NetworkSessionFailure.SessionFull, rejected.Reason);
        Assert.Equal("The host has no free player slots.", rejected.Detail);

        SessionRejectedMessage plain = MatchProtocol.ReadSessionRejected(
            MatchProtocol.EncodeSessionRejected(NetworkSessionFailure.ProtocolMismatch));
        Assert.Equal(NetworkSessionFailure.ProtocolMismatch, plain.Reason);
        Assert.Equal(string.Empty, plain.Detail);

        // None is coerced to a concrete failure instead of an unactionable reason.
        SessionRejectedMessage coerced = MatchProtocol.ReadSessionRejected(
            MatchProtocol.EncodeSessionRejected(NetworkSessionFailure.None));
        Assert.Equal(NetworkSessionFailure.ConnectionFailed, coerced.Reason);

        // An unknown reason byte from a future build still decodes to a safe failure.
        byte[] unknownReason = MatchProtocol.EncodeSessionRejected(NetworkSessionFailure.SessionFull, "x");
        unknownReason[2] = 200;
        Assert.Equal(
            NetworkSessionFailure.ConnectionFailed,
            MatchProtocol.ReadSessionRejected(unknownReason).Reason);

        byte[] trailing = packet.Concat(new byte[] { 0 }).ToArray();
        Assert.Throws<FormatException>(() => MatchProtocol.ReadSessionRejected(trailing));
        Assert.Throws<FormatException>(() => MatchProtocol.ReadSessionRejected(MatchProtocol.EncodeHostClosing()));
    }

    [Fact]
    public void Protocol_HostClosingAndRematchRequestAreHeaderOnly()
    {
        byte[] closing = MatchProtocol.EncodeHostClosing();
        Assert.Equal(MatchProtocol.HeaderBytes, closing.Length);
        Assert.Equal(MatchMessageKind.HostClosing, MatchProtocol.ReadKind(closing));
        Assert.True(MatchProtocol.IsHostClosing(closing));

        byte[] rematch = MatchProtocol.EncodeRematchRequest();
        Assert.Equal(MatchProtocol.HeaderBytes, rematch.Length);
        Assert.Equal(MatchMessageKind.RematchRequest, MatchProtocol.ReadKind(rematch));
        Assert.True(MatchProtocol.IsRematchRequest(rematch));

        Assert.Throws<FormatException>(() => MatchProtocol.IsHostClosing(rematch));
        Assert.Throws<FormatException>(() => MatchProtocol.IsRematchRequest(closing));
        Assert.Throws<FormatException>(() =>
            MatchProtocol.IsHostClosing(closing.Concat(new byte[] { 0 }).ToArray()));
        Assert.Throws<FormatException>(() =>
            MatchProtocol.IsRematchRequest(rematch.Concat(new byte[] { 0 }).ToArray()));
    }

    [Fact]
    public void Protocol_MatchRestartCarriesSeed()
    {
        foreach (int seed in new[] { 0, 1, -1, 20261227, int.MaxValue, int.MinValue })
        {
            byte[] packet = MatchProtocol.EncodeMatchRestart(seed);
            Assert.Equal(MatchMessageKind.MatchRestart, MatchProtocol.ReadKind(packet));
            Assert.Equal(seed, MatchProtocol.ReadMatchRestart(packet));
        }

        byte[] packetWithTrailing = MatchProtocol.EncodeMatchRestart(7).Concat(new byte[] { 0 }).ToArray();
        Assert.Throws<FormatException>(() => MatchProtocol.ReadMatchRestart(packetWithTrailing));
        Assert.Throws<FormatException>(() =>
            MatchProtocol.ReadMatchRestart(MatchProtocol.EncodeHostClosing()));

        byte[] truncated = MatchProtocol.EncodeMatchRestart(20261227);
        Assert.Throws<FormatException>(() =>
            MatchProtocol.ReadMatchRestart(truncated.AsSpan(0, truncated.Length - 1).ToArray()));
    }

    [Fact]
    public void Broadcaster_SendsKeyframeThenDeltas()
    {
        MatchSimulation sim = CreateSimulation(seed: 41);
        var broadcaster = new SnapshotBroadcaster { KeyframeInterval = 4 };
        broadcaster.AddPlayer(playerId: 1);
        var receiver = new SnapshotReceiver();

        int snapshots = 0;
        int keyframeBytes = 0;

        for (int tick = 0; tick < 80; tick++)
        {
            sim.Tick(CreateInputs(sim.TickCount));
            if (sim.TickCount % 2 != 0) continue;

            MatchSnapshot current = SnapshotCapture.From(sim);
            byte[] packet = broadcaster.Build(playerId: 1, current);
            snapshots++;

            if (MatchProtocol.ReadKind(packet) == MatchMessageKind.Keyframe) keyframeBytes = packet.Length;

            Assert.Equal(SnapshotApplyResult.Applied, receiver.Apply(packet));
            Assert.Equal(
                SnapshotCodec.Encode(current),
                SnapshotCodec.Encode(receiver.Current!));
        }

        Assert.Equal(40, snapshots);
        Assert.Equal(8, broadcaster.KeyframesSent);
        Assert.Equal(32, broadcaster.DeltasSent);
        Assert.False(receiver.NeedsKeyframe);
        Assert.Equal(0, receiver.RejectedPackets);
        Assert.True(
            broadcaster.BytesSent / snapshots < keyframeBytes,
            "Delta streaming should average less than one keyframe per snapshot.");
    }

    [Fact]
    public void Receiver_RequestsKeyframeWhenBaselineIsMissing()
    {
        MatchSimulation sim = CreateSimulation(seed: 43);
        var broadcaster = new SnapshotBroadcaster();
        broadcaster.AddPlayer(playerId: 7);
        var receiver = new SnapshotReceiver();

        sim.Tick(CreateInputs(sim.TickCount));
        MatchSnapshot first = SnapshotCapture.From(sim);
        Assert.Equal(SnapshotApplyResult.Applied, receiver.Apply(broadcaster.Build(7, first)));

        sim.Tick(CreateInputs(sim.TickCount));
        MatchSnapshot second = SnapshotCapture.From(sim);
        Assert.Equal(SnapshotApplyResult.Applied, receiver.Apply(broadcaster.Build(7, second)));

        // The server builds a packet the client never receives.
        sim.Tick(CreateInputs(sim.TickCount));
        _ = broadcaster.Build(7, SnapshotCapture.From(sim));

        // The next delta is based on the lost packet, so the client must detect
        // the gap instead of applying it onto an older baseline.
        sim.Tick(CreateInputs(sim.TickCount));
        MatchSnapshot fourth = SnapshotCapture.From(sim);
        Assert.Equal(SnapshotApplyResult.BaselineMismatch, receiver.Apply(broadcaster.Build(7, fourth)));
        Assert.True(receiver.NeedsKeyframe);

        byte[] resync = broadcaster.Build(7, SnapshotCapture.From(sim), forceKeyframe: true);
        Assert.Equal(SnapshotApplyResult.Applied, receiver.Apply(resync));
        Assert.False(receiver.NeedsKeyframe);
        Assert.Equal(2, receiver.KeyframesApplied);
    }

    [Fact]
    public void Receiver_RejectsCorruptedPacketAndRequestsResync()
    {
        MatchSimulation sim = CreateSimulation(seed: 47);
        RunTicks(sim, 20);

        byte[] packet = MatchProtocol.EncodeKeyframe(SnapshotCapture.From(sim));
        packet[packet.Length / 2] ^= 0xFF;

        var receiver = new SnapshotReceiver();
        Assert.Equal(SnapshotApplyResult.Invalid, receiver.Apply(packet));
        Assert.True(receiver.NeedsKeyframe);
        Assert.Null(receiver.Current);
    }

    [Fact]
    public void Receiver_IgnoresStaleDelta()
    {
        MatchSimulation sim = CreateSimulation(seed: 53);
        RunTicks(sim, 20);
        MatchSnapshot snapshot = SnapshotCapture.From(sim);

        var receiver = new SnapshotReceiver();
        Assert.Equal(SnapshotApplyResult.Applied, receiver.Apply(MatchProtocol.EncodeKeyframe(snapshot)));

        // A zero-change delta at the same tick must not rewind the receiver.
        MatchSnapshotDelta stale = SnapshotDelta.Compute(snapshot, snapshot);
        Assert.Equal(SnapshotApplyResult.Stale, receiver.Apply(MatchProtocol.EncodeDelta(stale)));
        Assert.Equal(snapshot.Tick, receiver.Current!.Tick);
    }

    [Fact]
    public void Receiver_IgnoresNonSnapshotMessages()
    {
        var receiver = new SnapshotReceiver();

        Assert.Equal(
            SnapshotApplyResult.Invalid,
            receiver.Apply(MatchProtocol.EncodeWelcome(combatantId: 1, tick: 0)));

        Assert.Equal(
            SnapshotApplyResult.Invalid,
            receiver.Apply(MatchProtocol.EncodeKeyframeRequest()));
    }

    [Fact]
    public void Broadcaster_RejectsUnregisteredPlayer()
    {
        var broadcaster = new SnapshotBroadcaster();
        MatchSimulation sim = CreateSimulation(seed: 59);

        Assert.Throws<InvalidOperationException>(
            () => broadcaster.Build(playerId: 4, SnapshotCapture.From(sim)));
    }

    private static MatchSimulation CreateSimulation(int seed)
    {
        var sim = new MatchSimulation(seed, scoreLimit: 30, hitConeDegrees: 3f, headshotChance: 0.1f);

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

    private static void RunTicks(MatchSimulation sim, int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            sim.Tick(CreateInputs(sim.TickCount));
        }
    }

    private static InputCommand[] CreateInputs(int tick)
    {
        var inputs = new InputCommand[4];
        for (int i = 0; i < inputs.Length; i++)
        {
            bool teamA = i < 2;
            inputs[i] = new InputCommand(
                i + 1,
                MathF.Sin((tick + i * 9) * 0.07f),
                teamA ? 1f : -1f,
                InputCommand.NormalizeYaw(tick * 6f + i * 90f),
                0f,
                fire: (tick + i) % 3 == 0);
        }

        return inputs;
    }
}
