#nullable enable
using System;
using ChaosDoom.Core.Networking;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Replication
{
    /// <summary>
    /// Reliable-data message kinds exchanged by the match server and its clients.
    /// The byte values are part of the wire contract; append new kinds instead of
    /// renumbering existing ones.
    /// </summary>
    public enum MatchMessageKind : byte
    {
        /// <summary>Full snapshot used on join, resync, and periodic keyframes.</summary>
        Keyframe = 1,

        /// <summary>Snapshot delta computed against the previous packet.</summary>
        Delta = 2,

        /// <summary>Server assignment of the local combatant id.</summary>
        Welcome = 3,

        /// <summary>Client input for one simulation tick.</summary>
        Input = 4,

        /// <summary>Client asks the server for a fresh keyframe.</summary>
        KeyframeRequest = 5,

        /// <summary>Client announces its selected hero id before/at join.</summary>
        HeroSelect = 6,

        /// <summary>Server refuses a join with a player-facing reason (for example full session).</summary>
        SessionRejected = 7,

        /// <summary>Server notifies peers that it is closing the session cleanly.</summary>
        HostClosing = 8,

        /// <summary>Server starts a fresh rematch and tells clients to reset snapshot state.</summary>
        MatchRestart = 9,

        /// <summary>Client asks the host to start a rematch once the match is over.</summary>
        RematchRequest = 10
    }

    /// <summary>
    /// Envelope for the reliable data channel. Every packet starts with a kind
    /// byte and a protocol version byte, followed by the payload. Snapshot and
    /// delta payloads already carry their own codec version and checksum; the
    /// envelope version lets the two sides reject an incompatible transport
    /// before trying to parse gameplay data.
    ///
    /// Version 3 adds client input sequence numbers and carries the server's
    /// acknowledged input sequence on every keyframe/delta packet. Version 4
    /// appends session lifecycle messages (rejection, host closing, rematch
    /// restart/request) used by the P0-5 failure recovery and rematch flow.
    /// </summary>
    public static class MatchProtocol
    {
        public const byte Version = 4;
        public const int HeaderBytes = 2;

        public static byte[] EncodeKeyframe(MatchSnapshot snapshot, uint ackSequence = 0)
        {
            if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));
            return WrapSnapshot(MatchMessageKind.Keyframe, ackSequence, SnapshotCodec.Encode(snapshot));
        }

        public static byte[] EncodeDelta(MatchSnapshotDelta delta, uint ackSequence = 0)
        {
            if (delta is null) throw new ArgumentNullException(nameof(delta));
            return WrapSnapshot(MatchMessageKind.Delta, ackSequence, SnapshotDelta.Encode(delta));
        }

        public static byte[] EncodeWelcome(int combatantId, int tick, string? heroId = null)
        {
            if (combatantId < 0) throw new ArgumentOutOfRangeException(nameof(combatantId));
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));

            var writer = new SnapshotWriter(24);
            writer.WriteByte((byte)MatchMessageKind.Welcome);
            writer.WriteByte(Version);
            writer.WriteVarUInt((uint)combatantId);
            writer.WriteVarUInt((uint)tick);
            writer.WriteString(heroId);
            return writer.ToArray();
        }

        public static byte[] EncodeInput(in InputCommand input, uint sequence = 0)
        {
            var writer = new SnapshotWriter(32);
            writer.WriteByte((byte)MatchMessageKind.Input);
            writer.WriteByte(Version);
            writer.WriteVarUInt(sequence);
            InputCommandCodec.Write(writer, input);
            return writer.ToArray();
        }

        public static byte[] EncodeKeyframeRequest()
        {
            return new[] { (byte)MatchMessageKind.KeyframeRequest, Version };
        }

        public static byte[] EncodeHeroSelect(string heroId)
        {
            if (string.IsNullOrWhiteSpace(heroId))
            {
                throw new ArgumentException("A hero id is required.", nameof(heroId));
            }

            var writer = new SnapshotWriter(32);
            writer.WriteByte((byte)MatchMessageKind.HeroSelect);
            writer.WriteByte(Version);
            writer.WriteString(heroId.Trim());
            return writer.ToArray();
        }

        public static byte[] EncodeSessionRejected(
            NetworkSessionFailure reason,
            string? detail = null)
        {
            var writer = new SnapshotWriter(48);
            writer.WriteByte((byte)MatchMessageKind.SessionRejected);
            writer.WriteByte(Version);
            writer.WriteByte((byte)(reason == NetworkSessionFailure.None
                ? NetworkSessionFailure.ConnectionFailed
                : reason));
            writer.WriteString(detail ?? string.Empty);
            return writer.ToArray();
        }

        public static byte[] EncodeHostClosing()
        {
            return new[] { (byte)MatchMessageKind.HostClosing, Version };
        }

        public static byte[] EncodeMatchRestart(int seed)
        {
            var writer = new SnapshotWriter(16);
            writer.WriteByte((byte)MatchMessageKind.MatchRestart);
            writer.WriteByte(Version);
            writer.WriteVarInt(seed);
            return writer.ToArray();
        }

        public static byte[] EncodeRematchRequest()
        {
            return new[] { (byte)MatchMessageKind.RematchRequest, Version };
        }

        public static string ReadHeroSelect(byte[] data)
        {
            RequireKind(data, MatchMessageKind.HeroSelect);

            var reader = new SnapshotReader(Payload(data));
            string heroId = reader.ReadString();
            reader.EnsureFullyRead();
            if (string.IsNullOrWhiteSpace(heroId))
            {
                throw new FormatException("Hero selection packet is missing a hero id.");
            }

            return heroId;
        }

        public static SessionRejectedMessage ReadSessionRejected(byte[] data)
        {
            RequireKind(data, MatchMessageKind.SessionRejected);

            var reader = new SnapshotReader(Payload(data));
            int reasonByte = reader.ReadByte();
            string detail = reader.ReadString();
            reader.EnsureFullyRead();
            NetworkSessionFailure reason = Enum.IsDefined(typeof(NetworkSessionFailure), reasonByte)
                ? (NetworkSessionFailure)reasonByte
                : NetworkSessionFailure.ConnectionFailed;
            if (reason == NetworkSessionFailure.None)
            {
                reason = NetworkSessionFailure.ConnectionFailed;
            }

            return new SessionRejectedMessage(reason, detail);
        }

        public static int ReadMatchRestart(byte[] data)
        {
            RequireKind(data, MatchMessageKind.MatchRestart);

            var reader = new SnapshotReader(Payload(data));
            int seed = reader.ReadVarInt();
            reader.EnsureFullyRead();
            return seed;
        }

        public static bool IsHostClosing(byte[] data)
        {
            RequireKind(data, MatchMessageKind.HostClosing);
            if (data.Length != HeaderBytes) throw new FormatException("Host closing packet has trailing data.");
            return true;
        }

        public static bool IsRematchRequest(byte[] data)
        {
            RequireKind(data, MatchMessageKind.RematchRequest);
            if (data.Length != HeaderBytes) throw new FormatException("Rematch request packet has trailing data.");
            return true;
        }

        public static MatchMessageKind ReadKind(byte[] data)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (data.Length < HeaderBytes) throw new FormatException("Network packet is too short.");
            if (data[1] != Version)
            {
                throw new FormatException($"Unsupported match protocol version {data[1]}.");
            }

            var kind = (MatchMessageKind)data[0];
            if (kind < MatchMessageKind.Keyframe || kind > MatchMessageKind.RematchRequest)
            {
                throw new FormatException($"Unknown match message kind {data[0]}.");
            }

            return kind;
        }

        public static KeyframePacket ReadKeyframePacket(byte[] data)
        {
            RequireKind(data, MatchMessageKind.Keyframe);

            var reader = new SnapshotReader(Payload(data));
            uint ackSequence = reader.ReadVarUInt();
            return new KeyframePacket(ackSequence, SnapshotCodec.Decode(reader.ReadRemainingBytes()));
        }

        public static DeltaPacket ReadDeltaPacket(byte[] data)
        {
            RequireKind(data, MatchMessageKind.Delta);

            var reader = new SnapshotReader(Payload(data));
            uint ackSequence = reader.ReadVarUInt();
            return new DeltaPacket(ackSequence, SnapshotDelta.Decode(reader.ReadRemainingBytes()));
        }

        public static MatchSnapshot ReadKeyframe(byte[] data)
        {
            return ReadKeyframePacket(data).Snapshot;
        }

        public static MatchSnapshotDelta ReadDelta(byte[] data)
        {
            return ReadDeltaPacket(data).Delta;
        }

        public static WelcomeMessage ReadWelcome(byte[] data)
        {
            RequireKind(data, MatchMessageKind.Welcome);

            var reader = new SnapshotReader(Payload(data));
            int combatantId = (int)reader.ReadVarUInt();
            int tick = (int)reader.ReadVarUInt();
            string heroId = reader.ReadString();
            reader.EnsureFullyRead();
            return new WelcomeMessage(combatantId, tick, heroId);
        }

        public static SequencedInput ReadSequencedInput(byte[] data)
        {
            RequireKind(data, MatchMessageKind.Input);

            var reader = new SnapshotReader(Payload(data));
            uint sequence = reader.ReadVarUInt();
            InputCommand input = InputCommandCodec.Read(reader);
            reader.EnsureFullyRead();
            return new SequencedInput(sequence, input);
        }

        public static InputCommand ReadInput(byte[] data)
        {
            return ReadSequencedInput(data).Input;
        }

        public static bool IsKeyframeRequest(byte[] data)
        {
            RequireKind(data, MatchMessageKind.KeyframeRequest);
            if (data.Length != HeaderBytes) throw new FormatException("Keyframe request has trailing data.");
            return true;
        }

        private static void RequireKind(byte[] data, MatchMessageKind expected)
        {
            MatchMessageKind actual = ReadKind(data);
            if (actual != expected)
            {
                throw new FormatException($"Expected {expected} packet but received {actual}.");
            }
        }

        private static byte[] WrapSnapshot(MatchMessageKind kind, uint ackSequence, byte[] payload)
        {
            var writer = new SnapshotWriter(HeaderBytes + 8 + payload.Length);
            writer.WriteByte((byte)kind);
            writer.WriteByte(Version);
            writer.WriteVarUInt(ackSequence);
            writer.WriteBytes(payload, 0, payload.Length);
            return writer.ToArray();
        }

        private static byte[] Payload(byte[] data)
        {
            var payload = new byte[data.Length - HeaderBytes];
            Buffer.BlockCopy(data, HeaderBytes, payload, 0, payload.Length);
            return payload;
        }
    }

    /// <summary>Combatant id and hero assigned to a client when it joins.</summary>
    public readonly struct WelcomeMessage
    {
        public WelcomeMessage(int combatantId, int tick, string? heroId = null)
        {
            CombatantId = combatantId;
            Tick = tick;
            HeroId = heroId ?? string.Empty;
        }

        public int CombatantId { get; }
        public int Tick { get; }
        public string HeroId { get; }
    }

    /// <summary>Client input plus its monotonic sequence number.</summary>
    public readonly struct SequencedInput
    {
        public SequencedInput(uint sequence, in InputCommand input)
        {
            Sequence = sequence;
            Input = input;
        }

        public uint Sequence { get; }
        public InputCommand Input { get; }
    }

    /// <summary>Keyframe snapshot plus the input sequence acknowledged at its tick.</summary>
    public readonly struct KeyframePacket
    {
        public KeyframePacket(uint ackSequence, MatchSnapshot snapshot)
        {
            AckSequence = ackSequence;
            Snapshot = snapshot;
        }

        public uint AckSequence { get; }
        public MatchSnapshot Snapshot { get; }
    }

    /// <summary>Delta snapshot plus the input sequence acknowledged at its tick.</summary>
    public readonly struct DeltaPacket
    {
        public DeltaPacket(uint ackSequence, MatchSnapshotDelta delta)
        {
            AckSequence = ackSequence;
            Delta = delta;
        }

        public uint AckSequence { get; }
        public MatchSnapshotDelta Delta { get; }
    }

    /// <summary>Server rejection of a join, with a player-facing reason.</summary>
    public readonly struct SessionRejectedMessage
    {
        public SessionRejectedMessage(NetworkSessionFailure reason, string? detail = null)
        {
            Reason = reason;
            Detail = detail ?? string.Empty;
        }

        public NetworkSessionFailure Reason { get; }
        public string Detail { get; }
    }
}
