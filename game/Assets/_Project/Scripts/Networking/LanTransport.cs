#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using ChaosDoom.Core.Networking;
using ChaosDoom.Core.Replication;
using UnityEngine;

namespace ChaosDoom.Networking
{
    public enum LanTransportEventKind
    {
        Connected,
        Data,
        Disconnected,
        Error
    }

    public readonly struct LanTransportEvent
    {
        public LanTransportEvent(
            LanTransportEventKind kind,
            int peerId = 0,
            byte[]? payload = null,
            string message = "",
            NetworkSessionFailure failure = NetworkSessionFailure.None)
        {
            Kind = kind;
            PeerId = peerId;
            Payload = payload ?? Array.Empty<byte>();
            Message = message ?? string.Empty;
            Failure = failure;
        }

        public LanTransportEventKind Kind { get; }
        public int PeerId { get; }
        public byte[] Payload { get; }
        public string Message { get; }
        public NetworkSessionFailure Failure { get; }
    }

    /// <summary>
    /// Direct TCP transport for hotspot/LAN matches with no internet or cloud
    /// service. The host listens on a local port and the client connects to the
    /// host's hotspot/LAN address. Gameplay messages are framed with
    /// <see cref="LanFrameBuffer"/> and are byte-for-byte the same
    /// <see cref="ChaosDoom.Core.Replication.MatchProtocol"/> packets used by the
    /// Fusion adapter. Socket threads only move bytes and enqueue events; the
    /// Unity main thread drains them and drives the authoritative simulation.
    /// </summary>
    public sealed class LanTransport : IDisposable
    {
        private sealed class PeerConnection
        {
            private readonly object _writeLock = new();
            private volatile bool _closed;

            public PeerConnection(int peerId, TcpClient client)
            {
                PeerId = peerId;
                Client = client;
                Stream = client.GetStream();
            }

            public int PeerId { get; }
            public TcpClient Client { get; }
            public NetworkStream Stream { get; }

            public bool Send(byte[] payload)
            {
                if (_closed) return false;
                try
                {
                    byte[] frame = LanFrameBuffer.EncodeFrame(payload);
                    lock (_writeLock)
                    {
                        if (_closed) return false;
                        Stream.Write(frame, 0, frame.Length);
                        Stream.Flush();
                        return true;
                    }
                }
                catch (Exception)
                {
                    Close();
                    return false;
                }
            }

            public void Close()
            {
                if (_closed) return;
                _closed = true;
                try
                {
                    Client.Close();
                }
                catch (Exception)
                {
                    // Already closed by the receive loop or shutdown.
                }
            }
        }

        private const int ConnectTimeoutMilliseconds = 5000;

        private readonly bool _isHost;
        private readonly ConcurrentQueue<LanTransportEvent> _events = new();
        private readonly ConcurrentDictionary<int, PeerConnection> _peers = new();
        private readonly CancellationTokenSource _cts = new();
        private readonly object _lifecycleLock = new();

        private TcpListener? _listener;
        private UdpClient? _discoveryListener;
        private volatile PeerConnection? _serverConnection;
        private bool _disposed;
        private bool _discoveryLockHeld;

        private string _hostAddress = string.Empty;
        private string _advertisementSession = string.Empty;
        private string _advertisementMode = string.Empty;
        private float _advertisementDuration;
        private int _port;
        private int _discoveryPort;
        private int _maxPlayers = 16;
        private int _advertisedPlayerCount;

        public LanTransport(bool isHost)
        {
            _isHost = isHost;
        }

        public bool IsHost => _isHost;
        public int Port => _port;
        public int PeerCount => _isHost ? _peers.Count : (_serverConnection is not null ? 1 : 0);

        public bool TryDequeueEvent(out LanTransportEvent transportEvent) =>
            _events.TryDequeue(out transportEvent);

        public bool StartHost(
            string sessionName,
            string gameMode,
            float durationSeconds,
            int maxPlayers,
            int tcpPort,
            int discoveryPort)
        {
            if (!_isHost) throw new InvalidOperationException("Only a host transport can listen.");
            if (tcpPort <= 0 || tcpPort > 65535) throw new ArgumentOutOfRangeException(nameof(tcpPort));

            _port = tcpPort;
            _discoveryPort = discoveryPort;
            _maxPlayers = Math.Clamp(maxPlayers, 2, 16);
            _advertisementSession = sessionName ?? string.Empty;
            _advertisementMode = gameMode ?? string.Empty;
            _advertisementDuration = durationSeconds;
            _advertisedPlayerCount = 1;

            try
            {
                _listener = new TcpListener(IPAddress.Any, _port);
                _listener.Start();
            }
            catch (Exception exception)
            {
                _events.Enqueue(new LanTransportEvent(
                    LanTransportEventKind.Error,
                    message: $"LAN host could not listen on port {_port}: {exception.Message}",
                    failure: NetworkSessionFailure.HostStartFailed));
                return false;
            }

            StartThread(AcceptLoop, "ChaosDoom Lan Accept");
            StartDiscoveryHost();
            return true;
        }

        public void StartClient(string host, int tcpPort)
        {
            if (_isHost) throw new InvalidOperationException("Only a client transport can connect.");
            if (string.IsNullOrWhiteSpace(host)) throw new ArgumentException("A host address is required.", nameof(host));
            if (tcpPort <= 0 || tcpPort > 65535) throw new ArgumentOutOfRangeException(nameof(tcpPort));

            _hostAddress = host.Trim();
            _port = tcpPort;
            StartThread(ClientConnectLoop, "ChaosDoom Lan Connect");
        }

        public void SetAdvertisedPlayerCount(int count)
        {
            Volatile.Write(ref _advertisedPlayerCount, Math.Max(0, count));
        }

        public bool SendToPeer(int peerId, byte[] payload)
        {
            if (payload is null || payload.Length == 0) return false;
            return _peers.TryGetValue(peerId, out PeerConnection? connection) && connection.Send(payload);
        }

        public bool SendToServer(byte[] payload)
        {
            if (payload is null || payload.Length == 0) return false;
            PeerConnection? connection = _serverConnection;
            return connection is not null && connection.Send(payload);
        }

        public void DisconnectPeer(int peerId)
        {
            if (_peers.TryRemove(peerId, out PeerConnection? connection))
            {
                connection.Close();
            }
        }

        public static string GetLocalIPv4Address()
        {
            try
            {
                IPAddress? fallback = null;
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < interfaces.Length; i++)
                {
                    NetworkInterface network = interfaces[i];
                    if (network.OperationalStatus != OperationalStatus.Up) continue;
                    if (network.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    foreach (UnicastIPAddressInformation address in network.GetIPProperties().UnicastAddresses)
                    {
                        if (address.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(address.Address)) continue;

                        string text = address.Address.ToString();
                        if (text.StartsWith("169.254.", StringComparison.Ordinal))
                        {
                            fallback ??= address.Address;
                            continue;
                        }

                        return text;
                    }
                }

                if (fallback is not null) return fallback.ToString();
            }
            catch (Exception)
            {
                // Network interfaces can be unavailable in restricted players.
            }

            return "127.0.0.1";
        }

        private void AcceptLoop()
        {
            CancellationToken token = _cts.Token;
            while (!token.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    TcpListener? listener = _listener;
                    if (listener is null) break;
                    client = listener.AcceptTcpClient();
                }
                catch (Exception)
                {
                    if (token.IsCancellationRequested) break;
                    // A transient accept failure should not spin at full speed.
                    Thread.Sleep(50);
                    continue;
                }

                int peerId = AllocatePeerId();
                if (peerId < 0)
                {
                    RejectFullPeer(client);
                    continue;
                }

                try
                {
                    client.NoDelay = true;
                    var connection = new PeerConnection(peerId, client);
                    _peers[peerId] = connection;
                    _events.Enqueue(new LanTransportEvent(LanTransportEventKind.Connected, peerId));
                    StartThread(() => HostPeerLoop(connection), $"ChaosDoom Lan Peer {peerId}");
                }
                catch (Exception)
                {
                    try
                    {
                        client.Close();
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        private int AllocatePeerId()
        {
            int maxPeers = Math.Max(0, Math.Min(15, _maxPlayers - 1));
            for (int id = 1; id <= maxPeers; id++)
            {
                if (!_peers.ContainsKey(id)) return id;
            }

            return -1;
        }

        private static void RejectFullPeer(TcpClient client)
        {
            try
            {
                client.NoDelay = true;
                NetworkStream stream = client.GetStream();
                stream.WriteTimeout = 1000;
                byte[] payload = MatchProtocol.EncodeSessionRejected(
                    NetworkSessionFailure.SessionFull,
                    "The host has no free player slots.");
                byte[] frame = LanFrameBuffer.EncodeFrame(payload);
                stream.Write(frame, 0, frame.Length);
                stream.Flush();
            }
            catch (Exception)
            {
                // Best-effort notice; the close below still removes the extra peer.
            }

            try
            {
                client.Close();
            }
            catch (Exception)
            {
            }
        }

        private void HostPeerLoop(PeerConnection connection)
        {
            ReadLoop(connection);
            _peers.TryRemove(connection.PeerId, out _);
            if (!_cts.IsCancellationRequested)
            {
                _events.Enqueue(new LanTransportEvent(
                    LanTransportEventKind.Disconnected,
                    connection.PeerId));
            }
        }

        private void ClientConnectLoop()
        {
            TcpClient? client = null;
            PeerConnection? connection = null;
            bool connected = false;
            try
            {
                client = new TcpClient();
                IAsyncResult result = client.BeginConnect(_hostAddress, _port, null, null);
                WaitHandle[] waits = { result.AsyncWaitHandle, _cts.Token.WaitHandle };
                int signaled = WaitHandle.WaitAny(waits, ConnectTimeoutMilliseconds);
                if (signaled == 1)
                {
                    return;
                }

                if (signaled == WaitHandle.WaitTimeout)
                {
                    throw new TimeoutException("The host did not answer within 5 seconds.");
                }

                client.EndConnect(result);

                if (_cts.IsCancellationRequested)
                {
                    return;
                }

                client.NoDelay = true;
                connection = new PeerConnection(0, client);
                _serverConnection = connection;
                connected = true;
                _events.Enqueue(new LanTransportEvent(LanTransportEventKind.Connected, 0));
                ReadLoop(connection);
            }
            catch (Exception exception)
            {
                if (!_cts.IsCancellationRequested)
                {
                    Exception root = exception is AggregateException aggregate && aggregate.InnerException is not null
                        ? aggregate.InnerException
                        : exception;
                    NetworkSessionFailure failure;
                    string message;
                    if (root is TimeoutException || root is SocketException { SocketErrorCode: SocketError.TimedOut })
                    {
                        failure = NetworkSessionFailure.Timeout;
                        message = $"LAN host at {_hostAddress}:{_port} did not answer.";
                    }
                    else if (root is SocketException socket &&
                             socket.SocketErrorCode == SocketError.ConnectionRefused)
                    {
                        failure = NetworkSessionFailure.HostRefused;
                        message = $"LAN host at {_hostAddress}:{_port} refused the connection.";
                    }
                    else if (root is SocketException unreachable &&
                             unreachable.SocketErrorCode is SocketError.HostUnreachable
                                 or SocketError.NetworkUnreachable
                                 or SocketError.HostDown
                                 or SocketError.NetworkDown)
                    {
                        failure = NetworkSessionFailure.HostUnreachable;
                        message = $"LAN host at {_hostAddress}:{_port} is unreachable.";
                    }
                    else
                    {
                        failure = NetworkSessionFailure.ConnectionFailed;
                        message = $"LAN connect to {_hostAddress}:{_port} failed: {root.Message}";
                    }

                    _events.Enqueue(new LanTransportEvent(
                        LanTransportEventKind.Error,
                        message: message,
                        failure: failure));
                }
            }
            finally
            {
                if (connection is not null)
                {
                    connection.Close();
                    if (ReferenceEquals(_serverConnection, connection))
                    {
                        _serverConnection = null;
                    }
                }
                else
                {
                    try
                    {
                        client?.Close();
                    }
                    catch (Exception)
                    {
                    }
                }

                if (connected && !_cts.IsCancellationRequested)
                {
                    _events.Enqueue(new LanTransportEvent(LanTransportEventKind.Disconnected, 0));
                }
            }
        }

        private void ReadLoop(PeerConnection connection)
        {
            var frameBuffer = new LanFrameBuffer();
            var buffer = new byte[8192];
            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    int read = connection.Stream.Read(buffer, 0, buffer.Length);
                    if (read <= 0) break;

                    frameBuffer.Append(buffer, 0, read);
                    while (frameBuffer.TryReadFrame(out byte[] payload))
                    {
                        _events.Enqueue(new LanTransportEvent(
                            LanTransportEventKind.Data,
                            connection.PeerId,
                            payload));
                    }
                }
            }
            catch (Exception)
            {
                // Socket closed, reset, or malformed framing closes the peer.
            }
            finally
            {
                connection.Close();
            }
        }

        private void StartDiscoveryHost()
        {
            if (_discoveryPort <= 0 || _discoveryPort > 65535) return;
            try
            {
                var udp = new UdpClient(AddressFamily.InterNetwork);
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, _discoveryPort));
                udp.EnableBroadcast = true;
                _discoveryListener = udp;
                _discoveryLockHeld = AndroidLanSupport.AcquireMulticastLock("ChaosDoomLanHost");
                StartThread(DiscoveryHostLoop, "ChaosDoom Lan Discovery Host");
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    $"[ChaosDoom] LAN discovery could not bind UDP {_discoveryPort}: {exception.Message}. " +
                    "Players can still join with the host IP.");
            }
        }

        private void DiscoveryHostLoop()
        {
            CancellationToken token = _cts.Token;
            while (!token.IsCancellationRequested)
            {
                UdpClient? udp = _discoveryListener;
                if (udp is null) break;

                try
                {
                    if (!udp.Client.Poll(500_000, SelectMode.SelectRead)) continue;

                    var remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] request = udp.Receive(ref remote);
                    if (!LanDiscoveryProtocol.TryDecodeRequest(request)) continue;

                    var advertisement = new LanAdvertisement(
                        _advertisementSession,
                        _advertisementMode,
                        _advertisementDuration,
                        _maxPlayers,
                        Volatile.Read(ref _advertisedPlayerCount),
                        _port);
                    byte[] response = LanDiscoveryProtocol.EncodeResponse(advertisement);
                    udp.Send(response, response.Length, remote);
                }
                catch (SocketException)
                {
                    if (token.IsCancellationRequested) break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception)
                {
                    if (token.IsCancellationRequested) break;
                }
            }
        }

        private static void StartThread(ThreadStart action, string name)
        {
            var thread = new Thread(action)
            {
                IsBackground = true,
                Name = name
            };
            thread.Start();
        }

        public void Dispose()
        {
            lock (_lifecycleLock)
            {
                if (_disposed) return;
                _disposed = true;
            }

            try
            {
                if (_isHost && _peers.Count > 0)
                {
                    byte[] closing = MatchProtocol.EncodeHostClosing();
                    foreach (KeyValuePair<int, PeerConnection> pair in _peers)
                    {
                        pair.Value.Send(closing);
                    }
                }
            }
            catch (Exception)
            {
                // Best-effort graceful-close notice before the sockets drop.
            }

            try
            {
                _cts.Cancel();
            }
            catch (Exception)
            {
            }

            try
            {
                _listener?.Stop();
            }
            catch (Exception)
            {
            }
            _listener = null;

            try
            {
                _discoveryListener?.Close();
            }
            catch (Exception)
            {
            }
            _discoveryListener = null;

            if (_discoveryLockHeld)
            {
                AndroidLanSupport.ReleaseMulticastLock("ChaosDoomLanHost");
                _discoveryLockHeld = false;
            }

            PeerConnection? server = _serverConnection;
            _serverConnection = null;
            server?.Close();

            foreach (KeyValuePair<int, PeerConnection> pair in _peers)
            {
                pair.Value.Close();
            }
            _peers.Clear();
            _cts.Dispose();
        }
    }

    /// <summary>
    /// UDP discovery probe used by the LAN menu. Broadcasts a small request on
    /// the local link and collects unicast replies from hosts on the same
    /// hotspot or Wi-Fi network. Never contacts the internet.
    /// </summary>
    public static class LanDiscoveryClient
    {
        private sealed class Entry
        {
            public Entry(string address, LanAdvertisement advertisement, DateTime seenUtc)
            {
                Address = address;
                Advertisement = advertisement;
                SeenUtc = seenUtc;
            }

            public string Address { get; }
            public LanAdvertisement Advertisement { get; }
            public DateTime SeenUtc { get; }
        }

        private static readonly object Gate = new();
        private static readonly ConcurrentDictionary<string, Entry> Hosts = new();
        private static Thread? _thread;
        private static CancellationTokenSource? _cts;
        private static UdpClient? _udp;
        private static bool _multicastLockHeld;

        public static void Start()
        {
            lock (Gate)
            {
                if (_thread is not null) return;

                _cts = new CancellationTokenSource();
                Hosts.Clear();
                try
                {
                    var udp = new UdpClient(AddressFamily.InterNetwork);
                    udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
                    udp.EnableBroadcast = true;
                    _udp = udp;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[ChaosDoom] LAN discovery probe could not start: {exception.Message}");
                    _cts.Dispose();
                    _cts = null;
                    return;
                }

                _multicastLockHeld = AndroidLanSupport.AcquireMulticastLock("ChaosDoomLanProbe");
                CancellationToken token = _cts.Token;
                _thread = new Thread(() => ProbeLoop(token))
                {
                    IsBackground = true,
                    Name = "ChaosDoom Lan Discovery Probe"
                };
                _thread.Start();
            }
        }

        public static void Stop()
        {
            Thread? thread;
            lock (Gate)
            {
                if (_cts is null && _thread is null) return;
                try
                {
                    _cts?.Cancel();
                }
                catch (Exception)
                {
                }

                try
                {
                    _udp?.Close();
                }
                catch (Exception)
                {
                }
                _udp = null;
                thread = _thread;
                _thread = null;
                _cts?.Dispose();
                _cts = null;
                if (_multicastLockHeld)
                {
                    AndroidLanSupport.ReleaseMulticastLock("ChaosDoomLanProbe");
                    _multicastLockHeld = false;
                }
            }

            try
            {
                thread?.Join(300);
            }
            catch (Exception)
            {
            }
        }

        public static IReadOnlyList<LanDiscoveredHost> Discovered()
        {
            DateTime cutoff = DateTime.UtcNow.AddSeconds(-8);
            var list = new List<LanDiscoveredHost>();
            foreach (KeyValuePair<string, Entry> pair in Hosts)
            {
                Entry entry = pair.Value;
                if (entry.SeenUtc >= cutoff)
                {
                    list.Add(new LanDiscoveredHost(entry.Address, entry.Advertisement));
                }
                else if (Hosts.TryRemove(pair.Key, out _))
                {
                    // Expired host that likely left the hotspot.
                }
            }

            list.Sort((left, right) =>
            {
                int address = string.CompareOrdinal(left.Address, right.Address);
                return address != 0
                    ? address
                    : left.Advertisement.TcpPort.CompareTo(right.Advertisement.TcpPort);
            });
            return list;
        }

        private static void ProbeLoop(CancellationToken token)
        {
            byte[] request = LanDiscoveryProtocol.EncodeRequest();
            int iterations = 0;
            while (!token.IsCancellationRequested)
            {
                UdpClient? udp = _udp;
                if (udp is null) break;

                if (iterations++ % 4 == 0)
                {
                    SendProbes(udp, request);
                }

                try
                {
                    if (udp.Client.Poll(200_000, SelectMode.SelectRead))
                    {
                        var remote = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = udp.Receive(ref remote);
                        if (LanDiscoveryProtocol.TryDecodeResponse(data, out LanAdvertisement advertisement))
                        {
                            string address = remote.Address.ToString();
                            string key = address + ":" + advertisement.TcpPort;
                            Hosts[key] = new Entry(address, advertisement, DateTime.UtcNow);
                        }
                    }
                }
                catch (SocketException)
                {
                    if (token.IsCancellationRequested) break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception)
                {
                    if (token.IsCancellationRequested) break;
                }
            }
        }

        private static void SendProbes(UdpClient udp, byte[] request)
        {
            try
            {
                udp.Send(
                    request,
                    request.Length,
                    new IPEndPoint(IPAddress.Broadcast, LanDiscoveryProtocol.DefaultDiscoveryPort));
            }
            catch (Exception)
            {
                // Some Wi-Fi drivers reject limited broadcast; directed probes
                // below still reach the hotspot subnet.
            }

            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < interfaces.Length; i++)
                {
                    NetworkInterface network = interfaces[i];
                    if (network.OperationalStatus != OperationalStatus.Up) continue;
                    if (network.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    foreach (UnicastIPAddressInformation unicast in network.GetIPProperties().UnicastAddresses)
                    {
                        if (unicast.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        IPAddress? maskAddress = unicast.IPv4Mask;
                        if (maskAddress is null) continue;

                        byte[] addressBytes = unicast.Address.GetAddressBytes();
                        byte[] maskBytes = maskAddress.GetAddressBytes();
                        if (addressBytes.Length != 4 || maskBytes.Length != 4) continue;

                        var broadcastBytes = new byte[4];
                        for (int b = 0; b < 4; b++)
                        {
                            broadcastBytes[b] = (byte)(addressBytes[b] | ~maskBytes[b]);
                        }

                        IPAddress broadcast = new IPAddress(broadcastBytes);
                        if (broadcast.Equals(IPAddress.Broadcast)) continue;

                        try
                        {
                            udp.Send(
                                request,
                                request.Length,
                                new IPEndPoint(broadcast, LanDiscoveryProtocol.DefaultDiscoveryPort));
                        }
                        catch (Exception)
                        {
                            // Interface may be IPv4-only or broadcast-disabled.
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Interface enumeration is unavailable on some restricted players.
            }
        }
    }

    internal static class AndroidLanSupport
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private static readonly Dictionary<string, AndroidJavaObject> Locks = new();
#endif

        public static bool AcquireMulticastLock(string tag)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                AndroidJavaClass unityPlayerClass = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                AndroidJavaObject activity = unityPlayerClass.GetStatic<AndroidJavaObject>("currentActivity");
                AndroidJavaObject wifi = activity.Call<AndroidJavaObject>("getSystemService", "wifi");
                if (wifi is null) return false;

                AndroidJavaObject multicastLock = wifi.Call<AndroidJavaObject>("createMulticastLock", tag);
                multicastLock.Call("setReferenceCounted", false);
                multicastLock.Call("acquire");
                Locks[tag] = multicastLock;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ChaosDoom] Could not acquire Android multicast lock: {exception.Message}");
                return false;
            }
#else
            return false;
#endif
        }

        public static void ReleaseMulticastLock(string tag)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!Locks.TryGetValue(tag, out AndroidJavaObject? multicastLock) || multicastLock is null) return;
                multicastLock.Call("release");
                multicastLock.Dispose();
                Locks.Remove(tag);
            }
            catch (Exception)
            {
            }
#endif
        }
    }
}
