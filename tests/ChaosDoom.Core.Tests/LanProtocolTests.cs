using System.Buffers.Binary;
using System.Text;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Networking;

namespace ChaosDoom.Core.Tests;

/// <summary>
/// Verifies the codecs behind hotspot/LAN play: TCP framing, UDP discovery
/// request/response packets, host address parsing and lanhost/lanclient mode
/// resolution. These are engine-independent so they can be exercised without
/// sockets or Unity.
/// </summary>
public sealed class LanProtocolTests
{
    [Fact]
    public void Frame_RoundTripsSinglePayload()
    {
        byte[] payload = { 1, 2, 3, 4, 5 };
        byte[] framed = LanFrameBuffer.EncodeFrame(payload);

        Assert.Equal(payload.Length + LanFrameBuffer.HeaderBytes, framed.Length);
        Assert.Equal(payload.Length, BinaryPrimitives.ReadInt32LittleEndian(framed));

        var buffer = new LanFrameBuffer();
        buffer.Append(framed, 0, framed.Length);
        Assert.True(buffer.TryReadFrame(out byte[] decoded));
        Assert.Equal(payload, decoded);
        Assert.Equal(0, buffer.BufferedBytes);
        Assert.False(buffer.TryReadFrame(out _));
    }

    [Fact]
    public void Frame_ReassemblesAcrossPartialAndCoalescedReads()
    {
        byte[] first = Encoding.UTF8.GetBytes("first packet");
        byte[] second = Encoding.UTF8.GetBytes("second packet is longer than the first");
        byte[] wire = LanFrameBuffer.EncodeFrame(first)
            .Concat(LanFrameBuffer.EncodeFrame(second))
            .ToArray();

        var buffer = new LanFrameBuffer();
        var decoded = new List<byte[]>();

        // Feed byte-by-byte to mimic arbitrary TCP segmentation.
        for (int i = 0; i < wire.Length; i++)
        {
            buffer.Append(wire, i, 1);
            while (buffer.TryReadFrame(out byte[] frame))
            {
                decoded.Add(frame);
            }
        }

        Assert.Equal(2, decoded.Count);
        Assert.Equal(first, decoded[0]);
        Assert.Equal(second, decoded[1]);
        Assert.Equal(0, buffer.BufferedBytes);
    }

    [Fact]
    public void Frame_RejectsZeroAndOversizedLengthPrefixes()
    {
        var buffer = new LanFrameBuffer();
        buffer.Append(new byte[] { 0, 0, 0, 0 }, 0, 4);
        Assert.Throws<FormatException>(() => buffer.TryReadFrame(out _));

        byte[] header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, LanFrameBuffer.MaxFrameBytes + 1);
        buffer.Reset();
        buffer.Append(header, 0, header.Length);
        Assert.Throws<FormatException>(() => buffer.TryReadFrame(out _));
    }

    [Fact]
    public void Frame_EncodeRejectsEmptyAndOversizedPayloads()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LanFrameBuffer.EncodeFrame(Array.Empty<byte>()));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => LanFrameBuffer.EncodeFrame(new byte[LanFrameBuffer.MaxFrameBytes + 1]));
    }

    [Fact]
    public void Discovery_RequestRoundTripsAndRejectsGarbage()
    {
        byte[] request = LanDiscoveryProtocol.EncodeRequest();

        Assert.Equal(LanDiscoveryProtocol.HeaderBytes, request.Length);
        Assert.True(LanDiscoveryProtocol.TryDecodeRequest(request));
        Assert.False(LanDiscoveryProtocol.TryDecodeRequest(null));
        Assert.False(LanDiscoveryProtocol.TryDecodeRequest(Array.Empty<byte>()));
        Assert.False(LanDiscoveryProtocol.TryDecodeRequest(request.Concat(new byte[] { 0 }).ToArray()));

        byte[] wrongMagic = (byte[])request.Clone();
        wrongMagic[0] ^= 0xFF;
        Assert.False(LanDiscoveryProtocol.TryDecodeRequest(wrongMagic));

        byte[] wrongVersion = (byte[])request.Clone();
        wrongVersion[4]++;
        Assert.False(LanDiscoveryProtocol.TryDecodeRequest(wrongVersion));

        byte[] wrongKind = (byte[])request.Clone();
        wrongKind[5] = 2;
        Assert.False(LanDiscoveryProtocol.TryDecodeRequest(wrongKind));

        // A response is not a valid request.
        byte[] response = LanDiscoveryProtocol.EncodeResponse(new LanAdvertisement(
            "session", "mode.ffa", 420f, 16, 3, 47800));
        Assert.False(LanDiscoveryProtocol.TryDecodeRequest(response));
    }

    [Fact]
    public void Discovery_ResponseRoundTripsEveryField()
    {
        var advertisement = new LanAdvertisement(
            sessionName: "chaos-lan-abc123",
            gameMode: "mode.ffa",
            durationSeconds: 420f,
            maxPlayers: 16,
            playerCount: 3,
            tcpPort: 47999);

        byte[] response = LanDiscoveryProtocol.EncodeResponse(advertisement);

        Assert.True(LanDiscoveryProtocol.TryDecodeResponse(response, out LanAdvertisement decoded));
        Assert.Equal(advertisement.SessionName, decoded.SessionName);
        Assert.Equal(advertisement.GameMode, decoded.GameMode);
        Assert.Equal(advertisement.DurationSeconds, decoded.DurationSeconds);
        Assert.Equal(advertisement.MaxPlayers, decoded.MaxPlayers);
        Assert.Equal(advertisement.PlayerCount, decoded.PlayerCount);
        Assert.Equal(advertisement.TcpPort, decoded.TcpPort);

        // A request is not a valid response.
        Assert.False(LanDiscoveryProtocol.TryDecodeResponse(
            LanDiscoveryProtocol.EncodeRequest(),
            out _));
    }

    [Fact]
    public void Discovery_ResponseRejectsInvalidPortsAndTruncation()
    {
        byte[] invalidPort = LanDiscoveryProtocol.EncodeResponse(new LanAdvertisement(
            "session", "mode.tdm", 300f, 16, 1, 70000));
        Assert.False(LanDiscoveryProtocol.TryDecodeResponse(invalidPort, out _));

        byte[] zeroPort = LanDiscoveryProtocol.EncodeResponse(new LanAdvertisement(
            "session", "mode.tdm", 300f, 16, 1, 0));
        Assert.False(LanDiscoveryProtocol.TryDecodeResponse(zeroPort, out _));

        byte[] valid = LanDiscoveryProtocol.EncodeResponse(new LanAdvertisement(
            "session", "mode.tdm", 300f, 16, 1, 47800));
        for (int length = 0; length < valid.Length; length++)
        {
            byte[] truncated = valid.AsSpan(0, length).ToArray();
            if (LanDiscoveryProtocol.TryDecodeResponse(truncated, out _))
            {
                Assert.Fail($"Truncated response of length {length} should not decode.");
            }
        }

        byte[] trailing = valid.Concat(new byte[] { 0x7F }).ToArray();
        Assert.False(LanDiscoveryProtocol.TryDecodeResponse(trailing, out _));
    }

    [Fact]
    public void Discovery_ResponseRejectsZeroPlayers()
    {
        byte[] response = LanDiscoveryProtocol.EncodeResponse(new LanAdvertisement(
            "session", "mode.tdm", 300f, 0, 1, 47800));
        Assert.False(LanDiscoveryProtocol.TryDecodeResponse(response, out _));
    }

    [Theory]
    [InlineData("192.168.43.1", 47800, "192.168.43.1", 47800)]
    [InlineData("  192.168.43.1:48000  ", 47800, "192.168.43.1", 48000)]
    [InlineData("localhost", 47800, "localhost", 47800)]
    [InlineData("my-host.local:50000", 47800, "my-host.local", 50000)]
    [InlineData("::1", 47800, "::1", 47800)]
    public void TryParseHostPort_AcceptsHostAndOptionalPort(
        string input,
        int defaultPort,
        string expectedHost,
        int expectedPort)
    {
        Assert.True(LanDiscoveryProtocol.TryParseHostPort(input, defaultPort, out string host, out int port));
        Assert.Equal(expectedHost, host);
        Assert.Equal(expectedPort, port);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(":47800")]
    [InlineData("192.168.43.1:")]
    [InlineData("192.168.43.1:0")]
    [InlineData("192.168.43.1:65536")]
    [InlineData("192.168.43.1:abc")]
    [InlineData("192.168.43.1: 48000")]
    [InlineData("192.168.43.1:+48000")]
    [InlineData("192.168.43.1:-1")]
    [InlineData("192.168.43.1:48000:1")]
    [InlineData("host name")]
    [InlineData("192.168.43.1 extra")]
    [InlineData("192.168.1")]
    [InlineData("192.168.1.1.1")]
    [InlineData("192.168.1.")]
    [InlineData(".192.168.1.1")]
    [InlineData("256.168.1.1")]
    [InlineData("192.168.1.999")]
    [InlineData("192.168..1")]
    [InlineData("192.168.1.1:48000 trailing")]
    public void TryParseHostPort_RejectsMalformedAddresses(string? input)
    {
        Assert.False(LanDiscoveryProtocol.TryParseHostPort(input, 47800, out _, out _));
    }

    [Theory]
    [InlineData("10.0.0.1", 47800, "10.0.0.1", 47800)]
    [InlineData("10.0.0.1:1", 47800, "10.0.0.1", 1)]
    [InlineData("10.0.0.1:65535", 47800, "10.0.0.1", 65535)]
    [InlineData("00.00.00.00", 47800, "00.00.00.00", 47800)]
    [InlineData("FE80::1", 47800, "FE80::1", 47800)]
    public void TryParseHostPort_AcceptsBoundaryAddresses(
        string input,
        int defaultPort,
        string expectedHost,
        int expectedPort)
    {
        Assert.True(LanDiscoveryProtocol.TryParseHostPort(input, defaultPort, out string host, out int port));
        Assert.Equal(expectedHost, host);
        Assert.Equal(expectedPort, port);
    }

    [Fact]
    public void TryParseHostPort_RejectsInvalidDefaultPort()
    {
        Assert.False(LanDiscoveryProtocol.TryParseHostPort("192.168.43.1", 0, out _, out _));
        Assert.False(LanDiscoveryProtocol.TryParseHostPort("192.168.43.1:48000", 70000, out _, out _));
    }

    [Theory]
    [InlineData("mode.ffa", "FFA")]
    [InlineData("mode.tdm", "TDM")]
    [InlineData("mode.ctf", "CTF")]
    [InlineData("", "")]
    public void ModeLabel_FormatsCatalogModes(string mode, string expected)
    {
        Assert.Equal(expected, LanDiscoveryProtocol.ModeLabel(mode));
    }

    [Theory]
    [InlineData("lanhost", "lanhost")]
    [InlineData("  LANHOST ", "lanhost")]
    [InlineData("LanClient", "lanclient")]
    public void ResolveMode_AcceptsLanRoles(string overrideMode, string expected)
    {
        Assert.Equal(expected, new NetworkConfigData().ResolveMode(overrideMode));
    }

    [Fact]
    public void NetworkConfig_DeclaresLanDefaults()
    {
        var config = TestData.Load<NetworkConfigData>("network.json");

        Assert.Equal(LanDiscoveryProtocol.DefaultTcpPort, config.LanPort);
        Assert.Equal(LanDiscoveryProtocol.DefaultDiscoveryPort, config.LanDiscoveryPort);
        Assert.NotEqual(config.LanPort, config.LanDiscoveryPort);
        Assert.Equal(string.Empty, config.LanHost);
        Assert.InRange(config.LanPort, 1024, 65535);
        Assert.InRange(config.LanDiscoveryPort, 1024, 65535);
    }
}
