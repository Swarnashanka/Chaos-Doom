#nullable enable
using System;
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
        HeroSelect = 6
    }

    /// <summary>
    /// Envelope for the reliable data channel. Every packet starts with a kind
    /// byte and a protocol version byte, followed by the payload. Snapshot and
    /// delta payloads already carry their own codec version and checksum; the
    /// envelope version lets the two sides reject an incompatible transport
    /// before trying to parse gameplay data.
    /// </summary>
    public static class MatchProtocol
    {
        public const byte Version = 2;
        public const int HeaderBytes = 2;

        public static byte[] EncodeKeyframe(MatchSnapshot snapshot)
        {
            if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));
            return Wrap(MatchMessageKind.Keyframe, SnapshotCodec.Encode(snapshot));
        }

        public static byte[] EncodeDelta(MatchSnapshotDelta delta)
        {
            if (delta is null) throw new ArgumentNullException(nameof(delta));
            return Wrap(MatchMessageKind.Delta, SnapshotDelta.Encode(delta));
        }

        public static byte[] EncodeWelcome(int combatantId, int tick)
        {
            if (combatantId < 0) throw new ArgumentOutOfRangeException(nameof(combatantId));
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));

            var writer = new SnapshotWriter(16);
            writer.WriteByte((byte)MatchMessageKind.Welcome);
            writer.WriteByte(Version);
            writer.WriteVarUInt((uint)combatantId);
            writer.WriteVarUInt((uint)tick);
            return writer.ToArray();
        }

        public static byte[] EncodeInput(in InputCommand input)
        {
            var writer = new SnapshotWriter(32);
            writer.WriteByte((byte)MatchMessageKind.Input);
            writer.WriteByte(Version);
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

        public static MatchMessageKind ReadKind(byte[] data)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (data.Length < HeaderBytes) throw new FormatException("Network packet is too short.");
            if (data[1] != Version)
            {
                throw new FormatException($"Unsupported match protocol version {data[1]}.");
            }

            var kind = (MatchMessageKind)data[0];
            if (kind < MatchMessageKind.Keyframe || kind > MatchMessageKind.HeroSelect)
            {
                throw new FormatException($"Unknown match message kind {data[0]}.");
            }

            return kind;
        }

        public static MatchSnapshot ReadKeyframe(byte[] data)
        {
            RequireKind(data, MatchMessageKind.Keyframe);
            return SnapshotCodec.Decode(Payload(data));
        }

        public static MatchSnapshotDelta ReadDelta(byte[] data)
        {
            RequireKind(data, MatchMessageKind.Delta);
            return SnapshotDelta.Decode(Payload(data));
        }

        public static WelcomeMessage ReadWelcome(byte[] data)
        {
            RequireKind(data, MatchMessageKind.Welcome);

            var reader = new SnapshotReader(Payload(data));
            int combatantId = (int)reader.ReadVarUInt();
            int tick = (int)reader.ReadVarUInt();
            reader.EnsureFullyRead();
            return new WelcomeMessage(combatantId, tick);
        }

        public static InputCommand ReadInput(byte[] data)
        {
            RequireKind(data, MatchMessageKind.Input);

            var reader = new SnapshotReader(Payload(data));
            InputCommand input = InputCommandCodec.Read(reader);
            reader.EnsureFullyRead();
            return input;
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

        private static byte[] Wrap(MatchMessageKind kind, byte[] payload)
        {
            var packet = new byte[HeaderBytes + payload.Length];
            packet[0] = (byte)kind;
            packet[1] = Version;
            Buffer.BlockCopy(payload, 0, packet, HeaderBytes, payload.Length);
            return packet;
        }

        private static byte[] Payload(byte[] data)
        {
            var payload = new byte[data.Length - HeaderBytes];
            Buffer.BlockCopy(data, HeaderBytes, payload, 0, payload.Length);
            return payload;
        }
    }

    /// <summary>Combatant id assigned to a client when it joins the session.</summary>
    public readonly struct WelcomeMessage
    {
        public WelcomeMessage(int combatantId, int tick)
        {
            CombatantId = combatantId;
            Tick = tick;
        }

        public int CombatantId { get; }
        public int Tick { get; }
    }
}
