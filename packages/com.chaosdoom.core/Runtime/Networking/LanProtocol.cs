#nullable enable
using System;
using System.Globalization;
using System.Net;
using ChaosDoom.Core.Replication;

namespace ChaosDoom.Core.Networking
{
    /// <summary>
    /// Length-prefixed framing for the local hotspot/LAN TCP transport. Every
    /// frame is a 4-byte little-endian payload length followed by one reliable
    /// match packet (<see cref="Replication.MatchProtocol"/> envelope). TCP
    /// already delivers bytes in order, so the framing only separates message
    /// boundaries for the receive buffer.
    /// </summary>
    public sealed class LanFrameBuffer
    {
        public const int HeaderBytes = 4;
        public const int MaxFrameBytes = 1024 * 1024;

        private byte[] _buffer = new byte[4096];
        private int _length;

        public int BufferedBytes => _length;

        public void Append(byte[] data, int offset, int count)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (offset < 0 || count < 0 || offset + count > data.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (count == 0) return;
            EnsureCapacity(_length + count);
            Buffer.BlockCopy(data, offset, _buffer, _length, count);
            _length += count;
        }

        /// <summary>
        /// Extracts the next complete frame, if the buffer holds one. Throws
        /// <see cref="FormatException"/> when the length prefix is invalid so
        /// the caller can close the connection instead of buffering forever.
        /// </summary>
        public bool TryReadFrame(out byte[] frame)
        {
            frame = Array.Empty<byte>();
            if (_length < HeaderBytes) return false;

            uint length = (uint)(_buffer[0]
                                 | (_buffer[1] << 8)
                                 | (_buffer[2] << 16)
                                 | (_buffer[3] << 24));
            if (length == 0 || length > MaxFrameBytes)
            {
                throw new FormatException($"Invalid LAN frame length {length}.");
            }

            int total = HeaderBytes + (int)length;
            if (_length < total) return false;

            frame = new byte[(int)length];
            Buffer.BlockCopy(_buffer, HeaderBytes, frame, 0, (int)length);
            int remaining = _length - total;
            if (remaining > 0)
            {
                Buffer.BlockCopy(_buffer, total, _buffer, 0, remaining);
            }
            _length = remaining;
            return true;
        }

        public void Reset() => _length = 0;

        public static byte[] EncodeFrame(byte[] payload)
        {
            if (payload is null) throw new ArgumentNullException(nameof(payload));
            if (payload.Length == 0 || payload.Length > MaxFrameBytes)
            {
                throw new ArgumentOutOfRangeException(nameof(payload));
            }

            var framed = new byte[HeaderBytes + payload.Length];
            int length = payload.Length;
            framed[0] = (byte)length;
            framed[1] = (byte)(length >> 8);
            framed[2] = (byte)(length >> 16);
            framed[3] = (byte)(length >> 24);
            Buffer.BlockCopy(payload, 0, framed, HeaderBytes, payload.Length);
            return framed;
        }

        private void EnsureCapacity(int required)
        {
            if (required <= _buffer.Length) return;
            int size = _buffer.Length;
            while (size < required) size *= 2;
            Array.Resize(ref _buffer, size);
        }
    }

    /// <summary>What a LAN host advertises in reply to a discovery probe.</summary>
    public readonly struct LanAdvertisement
    {
        public LanAdvertisement(
            string sessionName,
            string gameMode,
            float durationSeconds,
            int maxPlayers,
            int playerCount,
            int tcpPort)
        {
            SessionName = sessionName ?? string.Empty;
            GameMode = gameMode ?? string.Empty;
            DurationSeconds = durationSeconds;
            MaxPlayers = maxPlayers;
            PlayerCount = playerCount;
            TcpPort = tcpPort;
        }

        public string SessionName { get; }
        public string GameMode { get; }
        public float DurationSeconds { get; }
        public int MaxPlayers { get; }
        public int PlayerCount { get; }
        public int TcpPort { get; }
    }

    /// <summary>A host address returned from a UDP discovery reply.</summary>
    public readonly struct LanDiscoveredHost
    {
        public LanDiscoveredHost(string address, LanAdvertisement advertisement)
        {
            Address = address ?? string.Empty;
            Advertisement = advertisement;
        }

        public string Address { get; }
        public LanAdvertisement Advertisement { get; }
    }

    /// <summary>
    /// UDP broadcast discovery codec used by the LAN menu. The host listens on
    /// <see cref="DefaultDiscoveryPort"/> and answers probes for its local
    /// network; no internet or cloud service is involved.
    /// </summary>
    public static class LanDiscoveryProtocol
    {
        public const int DefaultTcpPort = 47800;
        public const int DefaultDiscoveryPort = 47801;
        public const byte Version = 1;
        public const int HeaderBytes = 6;

        private const byte KindRequest = 1;
        private const byte KindResponse = 2;
        // 4-byte magic + version byte + kind byte = 6-byte header.
        private static readonly byte[] Magic = { (byte)'C', (byte)'D', (byte)'L', (byte)'A' };

        public static byte[] EncodeRequest()
        {
            var packet = new byte[HeaderBytes];
            for (int i = 0; i < Magic.Length; i++) packet[i] = Magic[i];
            packet[4] = Version;
            packet[5] = KindRequest;
            return packet;
        }

        public static bool TryDecodeRequest(byte[]? data)
        {
            if (data is null || data.Length != HeaderBytes) return false;
            return HasMagic(data)
                   && data[4] == Version
                   && data[5] == KindRequest;
        }

        public static byte[] EncodeResponse(in LanAdvertisement advertisement)
        {
            var writer = new SnapshotWriter(96);
            for (int i = 0; i < Magic.Length; i++) writer.WriteByte(Magic[i]);
            writer.WriteByte(Version);
            writer.WriteByte(KindResponse);
            writer.WriteString(advertisement.SessionName);
            writer.WriteString(advertisement.GameMode);
            writer.WriteVarUInt((uint)Math.Max(0, advertisement.MaxPlayers));
            writer.WriteVarUInt((uint)Math.Max(0, advertisement.PlayerCount));
            writer.WriteVarUInt((uint)Math.Max(0, advertisement.TcpPort));
            writer.WriteVarInt(BitConverter.SingleToInt32Bits(advertisement.DurationSeconds));
            return writer.ToArray();
        }

        public static bool TryDecodeResponse(byte[]? data, out LanAdvertisement advertisement)
        {
            advertisement = default;
            if (data is null || data.Length < HeaderBytes) return false;
            if (!HasMagic(data) || data[4] != Version || data[5] != KindResponse)
            {
                return false;
            }

            try
            {
                var payload = new byte[data.Length - HeaderBytes];
                Buffer.BlockCopy(data, HeaderBytes, payload, 0, payload.Length);
                var reader = new SnapshotReader(payload);
                string sessionName = reader.ReadString();
                string gameMode = reader.ReadString();
                int maxPlayers = (int)Math.Min(reader.ReadVarUInt(), int.MaxValue);
                int playerCount = (int)Math.Min(reader.ReadVarUInt(), int.MaxValue);
                int tcpPort = (int)Math.Min(reader.ReadVarUInt(), int.MaxValue);
                float duration = BitConverter.Int32BitsToSingle(reader.ReadVarInt());
                reader.EnsureFullyRead();

                if (tcpPort <= 0 || tcpPort > 65535 || maxPlayers < 1 || playerCount < 0)
                {
                    return false;
                }

                advertisement = new LanAdvertisement(
                    sessionName,
                    gameMode,
                    duration,
                    maxPlayers,
                    playerCount,
                    tcpPort);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        /// <summary>
        /// Human-readable mode label for the discovery list, keeping the wire
        /// catalog ids out of the LAN menu.
        /// </summary>
        public static string ModeLabel(string? gameMode)
        {
            string normalized = (gameMode ?? string.Empty).Trim().ToLowerInvariant();
            if (normalized == "mode.ffa") return "FFA";
            if (normalized == "mode.tdm") return "TDM";
            return normalized.StartsWith("mode.", StringComparison.Ordinal)
                ? normalized.Substring(5).ToUpperInvariant()
                : normalized.ToUpperInvariant();
        }

        /// <summary>
        /// Parses a manually entered host address. Supports <c>host</c> and
        /// <c>host:port</c> (IPv4 or local hostname) so a host on a custom port
        /// can still be joined without changing network.json.
        /// </summary>
        public static bool TryParseHostPort(string? value, int defaultPort, out string host, out int port)
        {
            host = string.Empty;
            port = defaultPort;
            string text = (value ?? string.Empty).Trim();
            if (text.Length == 0) return false;

            int colon = text.LastIndexOf(':');
            int firstColon = text.IndexOf(':');
            bool hasPort = colon >= 0 && firstColon == colon;
            if (hasPort)
            {
                string portText = text.Substring(colon + 1);
                text = text.Substring(0, colon).Trim();
                if (portText.Length == 0 ||
                    !int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out port) ||
                    port <= 0 || port > 65535)
                {
                    return false;
                }
            }

            if (text.Length == 0) return false;
            if (HasWhitespace(text)) return false;
            if (IsNumericIpv4Like(text) && !IsValidIpv4(text)) return false;
            if (!hasPort && firstColon >= 0)
            {
                // Multiple colons without a port split are only valid for an
                // IPv6 literal (for example ::1); reject host:port:extra junk.
                if (!IPAddress.TryParse(text, out IPAddress? ipv6) ||
                    ipv6.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
                {
                    return false;
                }
            }
            if (defaultPort <= 0 || defaultPort > 65535)
            {
                return false;
            }

            host = text;
            return true;
        }

        private static bool HasWhitespace(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                if (char.IsWhiteSpace(value[i])) return true;
            }

            return false;
        }

        private static bool IsNumericIpv4Like(string value)
        {
            bool hasDot = false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '.')
                {
                    hasDot = true;
                    continue;
                }

                if (c < '0' || c > '9') return false;
            }

            return hasDot;
        }

        private static bool IsValidIpv4(string value)
        {
            string[] parts = value.Split('.');
            if (parts.Length != 4) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (part.Length == 0 || part.Length > 3) return false;
                if (!int.TryParse(part, out int octet) || octet < 0 || octet > 255) return false;
            }

            return true;
        }

        private static bool HasMagic(byte[] data)
        {
            if (data.Length < Magic.Length) return false;
            for (int i = 0; i < Magic.Length; i++)
            {
                if (data[i] != Magic[i]) return false;
            }

            return true;
        }
    }
}
