#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Movement;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Networking;
using ChaosDoom.Core.Prediction;
using ChaosDoom.Core.Replication;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Runtime;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace ChaosDoom.Networking
{
    public enum MatchNetworkRole
    {
        Offline,
        Host,
        Client
    }

    /// <summary>
    /// Authoritative match session. Host simulation, per-player assignment and
    /// view sync are shared by two transports: the Photon Fusion reliable data
    /// channel (online host/client/server) and the direct TCP hotspot/LAN
    /// transport (<c>lanhost</c>/<c>lanclient</c>) which works on a local
    /// hotspot or Wi-Fi network with no internet or cloud service.
    ///
    /// Gameplay logic stays in <c>ChaosDoom.Core</c>; this class only owns the
    /// session, the per-player assignment, and the view sync. Clients send
    /// sequenced inputs, predict local movement with the shared deterministic
    /// core step, reconcile against acknowledged snapshots with bounded visual
    /// smoothing, and interpolate remote combatants between 20 Hz snapshots.
    /// </summary>
    public sealed class FusionMatchSession : MonoBehaviour, INetworkRunnerCallbacks
    {
        private const int SnapshotRate = 20;
        private const int KeyframeEverySnapshots = SnapshotRate * 3;
        private const float InterpolationDelayTicks = 1.5f;
        private const float ReorderExtraDelaySeconds = 0.08f;
        private const float ClientConnectTimeoutSeconds = 5f;
        private const float ClientJoinTimeoutSeconds = 8f;

        private static readonly ReliableKey SnapshotKey = ReliableKey.FromInts(100, 0, 0, 0);
        private static readonly ReliableKey InputKey = ReliableKey.FromInts(101, 0, 0, 0);

        [Header("Session")]
        public MatchNetworkRole role = MatchNetworkRole.Host;
        public string sessionName = "chaos-doom-dev";
        public int maxPlayers = 16;
        public int snapshotRate = SnapshotRate;

        [Header("Input")]
        public bool playerControlled = true;
        public float mouseSensitivity = 2.2f;

        [Header("Camera")]
        public float cameraDistance = 9f;
        public float cameraHeight = 5f;

        [Header("Simulated network (tests)")]
        public float simulatedLatencySeconds;
        public float simulatedJitterSeconds;
        public bool simulatedReorder;

        private NetworkRunner? _runner;
        private LanTransport? _lanTransport;
        private MatchSimulation? _simulation;
        private SnapshotBroadcaster? _broadcaster;
        private readonly SnapshotReceiver _receiver = new();
        private HeroCatalogData? _heroes;
        private WeaponCatalogData? _weapons;
        private AbilityCatalogData? _abilities;
        private ClientPrediction? _prediction;
        private float _weaponMoveSpeedMultiplier = 1f;
        private float _renderTick;
        private bool _renderClockInitialized;
        private readonly Dictionary<int, RemoteInterpolationBuffer> _remoteInterpolation = new();

        private readonly Dictionary<int, uint> _remoteLastReceivedSequence = new();
        private readonly Dictionary<int, uint> _remoteInputSequence = new();
        private readonly Dictionary<int, uint> _remoteAppliedAck = new();

        private sealed class DelayedLanPacket
        {
            public float ReleaseAt;
            public long ArrivalIndex;
            public int PeerId;
            public byte[] Payload = Array.Empty<byte>();
        }

        private readonly List<DelayedLanPacket> _delayedLanPackets = new();
        private long _lanArrivalIndex;
        private long _lastDeliveredLanArrival = -1;
        private uint _simulationRandomState = 0x9E3779B9u;
        private int _simulatedPacketsDelayed;
        private int _simulatedOutOfOrderPackets;

        private readonly Dictionary<int, GameObject> _views = new();
        private readonly Dictionary<int, ViewWeaponState> _viewWeapons = new();
        private readonly Dictionary<int, GameObject> _zoneViews = new();
        private readonly Dictionary<int, GameObject> _projectileViews = new();
        private readonly Dictionary<int, GameObject> _pickupViews = new();
        private readonly HashSet<int> _aliveIds = new();
        private bool _pendingMelee;
        private bool _pendingSwap;
        private bool _pendingGrenade;
        private bool _pendingAirSlam;
        private bool _pendingReload;
        private bool _pendingAbility1;
        private bool _pendingAbility2;
        private bool _pendingUltimate;

        private sealed class ViewWeaponState
        {
            public GameObject Weapon = null!;
            public Renderer WeaponRenderer = null!;
            public GameObject MeleeFlash = null!;
            public Renderer FlashRenderer = null!;
            public int LastMeleeCount;
            public int LastHeavyCount;
            public int LastAirSlamCount;
            public int ComboStep;
            public float FlashRemaining;
            public WeaponSlot Slot = WeaponSlot.Primary;
            public string WeaponId = string.Empty;
        }
        private readonly Dictionary<PlayerRef, int> _playerCombatant = new();
        private readonly Dictionary<int, InputCommand> _remoteInputs = new();
        private readonly bool[] _slotUsed = new bool[MatchRoster.PlayerSlots];
        private readonly List<InputCommand> _inputs = new();

        private MatchSnapshot? _latestSnapshot;
        private bool _initialized;
        private bool _connected;
        private bool _shutdownRequested;
        private bool _dedicated;
        private bool _lanMode;
        private bool _ffaMode;
        private string _localHeroId = "hero.rook";
        private string _gameModeId = "mode.tdm";
        private readonly NetworkSessionFlow _flow = new();
        private string _lanHost = string.Empty;
        private string _lanLocalAddress = string.Empty;
        private string _retryAddress = string.Empty;
        private float _stateEnteredAt;
        private float _smoothedFps = 60f;
        private bool _rematchRequested;
        private int _lanPort = LanDiscoveryProtocol.DefaultTcpPort;
        private int _lanDiscoveryPort = LanDiscoveryProtocol.DefaultDiscoveryPort;
        private int _scoreLimit;
        private int _matchNumber;
        private string _assignedHeroId = string.Empty;
        private float _durationSeconds = 300f;
        private readonly Dictionary<PlayerRef, float> _pendingJoins = new();
        private readonly Dictionary<PlayerRef, string> _requestedHeroes = new();
        private int _localCombatantId = -1;
        private int _seed;

        private float _yaw = 90f;
        private float _pitch;
        private float _serverAccumulator;
        private float _snapshotAccumulator;
        private float _clientAccumulator;
        private float _lastKeyframeRequest = -10f;
        private float _lastTelemetry = -10f;

        private int _snapshotsCaptured;
        private int _snapshotPacketsSent;
        private int _inputPacketsSent;
        private int _remoteInputsReceived;
        private int _rejectedInputs;
        private long _bytesSent;

        private Camera? _camera;
        private TouchControls? _touch;
        private GUIStyle? _label;
        private GUIStyle? _small;
        private GUIStyle? _hudStatus;
        private GUIStyle? _hudSmall;
        private GUIStyle? _hudScore;
        private GUIStyle? _overlayTitle;
        private GUIStyle? _overlaySub;
        private GUIStyle? _overlayScore;
        private GUIStyle? _overlayBody;
        private GUIStyle? _overlayHint;
        private GUIStyle? _overlayButton;
        private GUIStyle? _overlayField;
        private GUIStyle? _fpsLabel;
        private string _status = "idle";

        public NetworkRunner? Runner => _runner;
        public MatchSimulation? Simulation => _simulation;
        public MatchSnapshot? LatestSnapshot => _latestSnapshot;
        public SnapshotReceiver Receiver => _receiver;
        public bool IsConnected => _connected;
        public MatchNetworkRole Role => role;
        public int LocalCombatantId => _localCombatantId;
        public int SnapshotsCaptured => _snapshotsCaptured;
        public int SnapshotPacketsSent => _snapshotPacketsSent;
        public int InputPacketsSent => _inputPacketsSent;
        public int RemoteInputsReceived => _remoteInputsReceived;
        public int RejectedInputs => _rejectedInputs;
        public long BytesSent => _bytesSent;
        public string Status => _status;
        public NetworkSessionFlow Flow => _flow;
        public NetworkSessionState SessionState => _flow.State;
        public NetworkSessionFailure Failure => _flow.Failure;
        public bool CanRetry => _flow.CanRetry;
        public string RetryAddress
        {
            get => _retryAddress;
            set => _retryAddress = value ?? string.Empty;
        }
        public bool IsLanSession => _lanMode;
        public string LanLocalAddress => _lanLocalAddress;
        public int LanPort => _lanPort;
        public int MatchNumber => _matchNumber;
        public int Seed => _seed;
        public bool RematchRequested => _rematchRequested;
        public float StateAgeSeconds => Time.unscaledTime - _stateEnteredAt;
        public bool InLobby =>
            _lanMode && role == MatchNetworkRole.Host && _flow.State == NetworkSessionState.Connected;
        public int ConnectedPlayers => ConnectedPlayerCount;
        public TouchControls? Touch => _touch;
        public ClientPrediction? Prediction => _prediction;
        public float RenderTick => _renderTick;
        public int SimulatedPacketsDelayed => _simulatedPacketsDelayed;
        public int SimulatedOutOfOrderPackets => _simulatedOutOfOrderPackets;

        /// <summary>
        /// Test seam: delays and optionally reorders incoming LAN data events to
        /// exercise prediction, reconciliation and receiver recovery offline.
        /// Latency is applied to packets this session receives.
        /// </summary>
        public void ConfigureSimulatedNetwork(float latencySeconds, float jitterSeconds, bool reorder)
        {
            simulatedLatencySeconds = Mathf.Max(0f, latencySeconds);
            simulatedJitterSeconds = Mathf.Max(0f, jitterSeconds);
            simulatedReorder = reorder;
            _delayedLanPackets.Clear();
        }

        /// <summary>Rendered world position/yaw of one combatant view, for tests and debug tools.</summary>
        public bool TryGetRenderedCombatant(int combatantId, out Vector3 position, out float yawDegrees)
        {
            position = default;
            yawDegrees = 0f;
            if (!_views.TryGetValue(combatantId, out GameObject view) || view is null || !view.activeSelf)
            {
                return false;
            }

            position = view.transform.position;
            yawDegrees = view.transform.eulerAngles.y;
            return true;
        }

        public void Initialize(NetworkBootRequest request)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            if (_initialized) throw new InvalidOperationException("The session is already initialized.");

            _initialized = true;
            _seed = request.Seed;
            _heroes = request.Heroes;
            _weapons = request.Weapons;
            _abilities = request.Abilities;
            string requestedMode = (request.Config.Mode ?? string.Empty).Trim().ToLowerInvariant();
            _lanMode = requestedMode is "lanhost" or "lanclient";
            _dedicated = string.Equals(requestedMode, "server", StringComparison.OrdinalIgnoreCase);
            role = ParseRole(requestedMode);
            if (role == MatchNetworkRole.Offline) role = MatchNetworkRole.Host;

            // Hotspot LAN is played on phones/tablets without a keyboard, so
            // non-dedicated sessions own a TouchControls instance alongside the
            // keyboard/mouse path. Dedicated servers never create UI or input.
            if (!_dedicated)
            {
                Input.multiTouchEnabled = true;
                _touch = new TouchControls();
            }

            sessionName = string.IsNullOrWhiteSpace(request.Config.SessionName)
                ? "chaos-doom-dev"
                : request.Config.SessionName;
            _ffaMode = request.Config.IsFreeForAll;
            _gameModeId = NetworkConfigData.NormalizeGameMode(request.Config.GameMode);
            _localHeroId = string.IsNullOrWhiteSpace(request.Config.Hero)
                ? "hero.rook"
                : request.Config.Hero.Trim();
            _lanHost = request.Config.LanHost?.Trim() ?? string.Empty;
            _lanPort = request.Config.LanPort > 0 && request.Config.LanPort <= 65535
                ? request.Config.LanPort
                : LanDiscoveryProtocol.DefaultTcpPort;
            _lanDiscoveryPort = request.Config.LanDiscoveryPort > 0 && request.Config.LanDiscoveryPort <= 65535
                ? request.Config.LanDiscoveryPort
                : LanDiscoveryProtocol.DefaultDiscoveryPort;

            int slotCapacity = MatchRoster.SlotCountFor(_ffaMode);
            maxPlayers = Math.Clamp(request.Config.MaxPlayers, 2, slotCapacity);
            float durationSeconds = request.Config.DurationSeconds <= 0f
                ? 300f
                : Mathf.Clamp(request.Config.DurationSeconds, 60f, 600f);
            _durationSeconds = durationSeconds;
            int scoreLimit = Math.Max(0, request.Config.ScoreLimit);
            _scoreLimit = scoreLimit;

            if (role == MatchNetworkRole.Host)
            {
                _simulation = MatchRoster.CreateSimulation(
                    _seed,
                    request.Heroes,
                    request.Weapons,
                    request.Abilities,
                    scoreLimit: scoreLimit,
                    durationSeconds: durationSeconds,
                    ffaMode: _ffaMode,
                    localHeroId: _localHeroId);
                _broadcaster = new SnapshotBroadcaster
                {
                    KeyframeInterval = Math.Max(1, KeyframeEverySnapshots)
                };
            }

            _status = _lanMode
                ? $"starting LAN {role.ToString().ToLowerInvariant()}..."
                : $"starting {(_dedicated ? "server" : role.ToString().ToLowerInvariant())}...";

            _matchNumber = 0;
            _rematchRequested = false;
            _retryAddress = string.Empty;
            _flow.Reset();
            _flow.BeginConnecting();
            _stateEnteredAt = Time.unscaledTime;

            if (_lanMode)
            {
                StartLanSession();
            }
            else
            {
                _ = StartSessionAsync();
            }
        }

        private void StartLanSession()
        {
            if (role == MatchNetworkRole.Host)
            {
                StartLanHost();
            }
            else
            {
                StartLanClient();
            }
        }

        private bool StartLanHost()
        {
            if (_simulation is null || _broadcaster is null)
            {
                FailSession(NetworkSessionFailure.HostStartFailed, "Host simulation is unavailable.");
                return false;
            }

            var transport = new LanTransport(isHost: true);
            if (!transport.StartHost(
                    sessionName,
                    _gameModeId,
                    _durationSeconds,
                    maxPlayers,
                    _lanPort,
                    _lanDiscoveryPort))
            {
                string detail = NetworkSessionFlow.DefaultDetailFor(NetworkSessionFailure.HostStartFailed);
                while (transport.TryDequeueEvent(out LanTransportEvent failure))
                {
                    if (failure.Kind == LanTransportEventKind.Error && !string.IsNullOrWhiteSpace(failure.Message))
                    {
                        detail = failure.Message;
                    }
                }
                transport.Dispose();
                FailSession(NetworkSessionFailure.HostStartFailed, detail);
                Debug.LogError($"Chaos Doom LAN host failed: {_status}");
                return false;
            }

            _lanTransport = transport;
            _lanLocalAddress = LanTransport.GetLocalIPv4Address();
            _connected = true;
            HandlePlayerJoined(LocalPlayer);
            _flow.MarkConnected();
            _stateEnteredAt = Time.unscaledTime;
            _status = $"LAN host {_lanLocalAddress}:{_lanPort} ready; waiting for players";
            UpdateLanAdvertisedCount();
            Debug.Log($"Chaos Doom LAN host '{sessionName}' listening on {_lanLocalAddress}:{_lanPort}");
            return true;
        }

        private bool StartLanClient()
        {
            if (!LanDiscoveryProtocol.TryParseHostPort(_lanHost, _lanPort, out string host, out int port))
            {
                string message = "LAN join needs a host IP (for example 192.168.43.1 or 192.168.43.1:47800).";
                _retryAddress = _lanHost?.Trim() ?? string.Empty;
                FailSession(NetworkSessionFailure.InvalidAddress, message);
                Debug.LogWarning($"Chaos Doom LAN join failed: {message}");
                return false;
            }

            _lanHost = host;
            _lanPort = port;
            _retryAddress = port == LanDiscoveryProtocol.DefaultTcpPort
                ? host
                : $"{host}:{port}";
            MatchLaunchSettings.SaveLanHost(_retryAddress);
            var transport = new LanTransport(isHost: false);
            _lanTransport = transport;
            _status = $"connecting to LAN host {host}:{port}...";
            _flow.BeginConnecting();
            _stateEnteredAt = Time.unscaledTime;
            transport.StartClient(host, port);
            return true;
        }

        private PlayerRef LocalPlayer => _runner is not null ? _runner.LocalPlayer : PlayerRef.FromIndex(0);

        private int ConnectedPlayerCount =>
            _lanMode
                ? (role == MatchNetworkRole.Host ? _playerCombatant.Count : (_connected ? 1 : 0))
                : (_runner?.SessionInfo.PlayerCount ?? _playerCombatant.Count);

        private bool TransportRunning =>
            _lanMode
                ? _lanTransport is not null && _connected
                : _runner is not null && _runner.IsRunning;

        private bool SendPacketToPlayer(PlayerRef player, byte[] packet)
        {
            if (packet is null || packet.Length == 0) return false;
            if (_lanMode)
            {
                if (_lanTransport is null || player == LocalPlayer) return false;
                return _lanTransport.SendToPeer(player.PlayerId, packet);
            }

            if (_runner is null || !_runner.IsRunning) return false;
            _runner.SendReliableDataToPlayer(player, SnapshotKey, packet);
            return true;
        }

        private bool SendPacketToServer(byte[] packet)
        {
            if (packet is null || packet.Length == 0) return false;
            if (_lanMode)
            {
                return _lanTransport is not null && _lanTransport.SendToServer(packet);
            }

            if (_runner is null) return false;
            _runner.SendReliableDataToServer(InputKey, packet);
            return true;
        }

        private void UpdateLanAdvertisedCount()
        {
            if (_lanTransport is null) return;
            _lanTransport.SetAdvertisedPlayerCount(Math.Max(1, _playerCombatant.Count));
        }

        private void ProcessLanEvents()
        {
            if (!_lanMode) return;

            LanTransport? transport = _lanTransport;
            if (transport is not null)
            {
                while (transport.TryDequeueEvent(out LanTransportEvent transportEvent))
                {
                    HandleLanEvent(transportEvent);
                }
            }

            if (!_flow.IsTerminal)
            {
                DeliverDueLanPackets();
            }
        }

        private void HandleLanEvent(in LanTransportEvent transportEvent)
        {
            switch (transportEvent.Kind)
            {
                case LanTransportEventKind.Connected:
                    if (role == MatchNetworkRole.Host)
                    {
                        if (transportEvent.PeerId <= 0 || _flow.IsTerminal) break;
                        HandlePlayerJoined(PlayerRef.FromIndex(transportEvent.PeerId));
                        UpdateLanAdvertisedCount();
                        if (_flow.State == NetworkSessionState.Connected)
                        {
                            StartHostMatchInternal();
                        }
                    }
                    else
                    {
                        if (_flow.State != NetworkSessionState.Connecting) break;
                        _connected = true;
                        _flow.MarkConnected();
                        _stateEnteredAt = Time.unscaledTime;
                        _status = $"connected to LAN host {_lanHost}:{_lanPort}; joining...";
                        SendPacketToServer(MatchProtocol.EncodeHeroSelect(_localHeroId));
                    }
                    break;

                case LanTransportEventKind.Data:
                    if (_flow.IsTerminal || !_connected) break;
                    EnqueueOrDeliverLanData(transportEvent.PeerId, transportEvent.Payload);
                    break;

                case LanTransportEventKind.Disconnected:
                    if (role == MatchNetworkRole.Host)
                    {
                        if (transportEvent.PeerId <= 0 || _flow.IsTerminal) break;
                        HandlePlayerLeft(PlayerRef.FromIndex(transportEvent.PeerId));
                        UpdateLanAdvertisedCount();
                        if (_flow.State is NetworkSessionState.InMatch or NetworkSessionState.MatchOver)
                        {
                            _status = $"player {transportEvent.PeerId} disconnected; bot takes over";
                        }
                    }
                    else
                    {
                        if (_flow.IsTerminal || _flow.State == NetworkSessionState.Connecting) break;
                        DisconnectSession(
                            NetworkSessionFailure.ConnectionLost,
                            "Connection to the host was lost.");
                    }
                    break;

                case LanTransportEventKind.Error:
                    if (_flow.IsTerminal) break;
                    NetworkSessionFailure failure = transportEvent.Failure == NetworkSessionFailure.None
                        ? NetworkSessionFailure.ConnectionFailed
                        : transportEvent.Failure;
                    string detail = string.IsNullOrWhiteSpace(transportEvent.Message)
                        ? NetworkSessionFlow.DefaultDetailFor(failure)
                        : transportEvent.Message;
                    FailSession(failure, detail);
                    break;
            }
        }

        private void CloseLanTransport()
        {
            LanTransport? transport = _lanTransport;
            _lanTransport = null;
            if (transport is null) return;
            try
            {
                transport.Dispose();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ChaosDoom] LAN transport dispose failed: {exception.Message}");
            }
        }

        private void FailSession(NetworkSessionFailure failure, string? detail = null)
        {
            if (_flow.IsTerminal) return;
            _flow.Fail(failure, detail);
            AfterTerminalTransition();
            Debug.LogWarning($"[ChaosDoom] LAN session failed: {_flow.Message}");
        }

        private void DisconnectSession(NetworkSessionFailure failure, string? detail = null)
        {
            if (_flow.IsTerminal) return;
            _flow.Disconnect(failure, detail);
            AfterTerminalTransition();
            Debug.LogWarning($"[ChaosDoom] LAN session ended: {_flow.Message}");
        }

        private void AfterTerminalTransition()
        {
            _stateEnteredAt = Time.unscaledTime;
            _connected = false;
            _rematchRequested = false;
            _status = _flow.Message;
            _delayedLanPackets.Clear();
            ClearPendingPresses();
            _touch?.ResetInput();
            CloseLanTransport();
        }

        /// <summary>Starts the match from the host LAN lobby (or joins as first client).</summary>
        public bool StartHostMatch()
        {
            if (!_lanMode || role != MatchNetworkRole.Host || _flow.State != NetworkSessionState.Connected)
            {
                return false;
            }

            StartHostMatchInternal();
            return true;
        }

        private void StartHostMatchInternal()
        {
            _flow.MarkInMatch();
            _stateEnteredAt = Time.unscaledTime;
            _status = "match live";
            _serverAccumulator = 0f;
            _snapshotAccumulator = 0f;
            _lastKeyframeRequest = -10f;
            ClearPendingPresses();
            _touch?.ResetInput();
        }

        /// <summary>
        /// Clears client-only transport state before a retry or rematch so stale
        /// snapshots and predictions cannot leak into the new session.
        /// </summary>
        private void ResetClientConnectionState()
        {
            _localCombatantId = -1;
            _assignedHeroId = string.Empty;
            _receiver.Reset();
            _latestSnapshot = null;
            _prediction = null;
            _remoteInterpolation.Clear();
            _renderClockInitialized = false;
            _renderTick = 0f;
            _clientAccumulator = 0f;
            _lastKeyframeRequest = -10f;
            _weaponMoveSpeedMultiplier = 1f;
            _matchNumber = 0;
        }

        /// <summary>
        /// Retries the failed/disconnected LAN session. The old transport is
        /// disposed before the new socket or listener is created so retries never
        /// leak sockets or bind the same port twice.
        /// </summary>
        public bool Retry()
        {
            if (!_lanMode || !_flow.CanRetry) return false;

            CloseLanTransport();
            _delayedLanPackets.Clear();
            _connected = false;
            _rematchRequested = false;
            _touch?.ResetInput();
            ClearPendingPresses();

            if (role == MatchNetworkRole.Client)
            {
                string candidate = _retryAddress?.Trim() ?? string.Empty;
                if (candidate.Length > 0) _lanHost = candidate;
                ResetClientConnectionState();
            }

            _flow.BeginConnecting();
            _stateEnteredAt = Time.unscaledTime;
            if (role == MatchNetworkRole.Host)
            {
                return StartLanHost() && !_flow.IsTerminal;
            }

            _status = $"connecting to LAN host {_lanHost}:{_lanPort}...";
            return StartLanClient() && !_flow.IsTerminal;
        }

        /// <summary>
        /// Requests a fresh match. The host starts it immediately (new seed) and
        /// broadcasts a restart; clients ask the host and wait for that restart.
        /// </summary>
        public bool RequestRematch()
        {
            if (!_lanMode) return false;
            if (role == MatchNetworkRole.Host)
            {
                if (_flow.State != NetworkSessionState.MatchOver && !IsMatchOver()) return false;
                StartHostRematch();
                return true;
            }

            if (_flow.State != NetworkSessionState.MatchOver) return false;
            if (_rematchRequested) return true;
            if (!SendPacketToServer(MatchProtocol.EncodeRematchRequest()))
            {
                _status = "rematch request could not be sent";
                return false;
            }

            _rematchRequested = true;
            _status = "rematch requested; waiting for host...";
            return true;
        }

        private void StartHostRematch()
        {
            if (role != MatchNetworkRole.Host ||
                _simulation is null ||
                _heroes is null ||
                _weapons is null ||
                _abilities is null)
            {
                return;
            }

            _matchNumber++;
            _seed = unchecked(_seed + 7919 * _matchNumber);
            _simulation = MatchRoster.CreateSimulation(
                _seed,
                _heroes,
                _weapons,
                _abilities,
                scoreLimit: _scoreLimit,
                durationSeconds: _durationSeconds,
                ffaMode: _ffaMode,
                localHeroId: _localHeroId);
            _broadcaster = new SnapshotBroadcaster
            {
                KeyframeInterval = Math.Max(1, KeyframeEverySnapshots)
            };
            foreach (KeyValuePair<PlayerRef, int> pair in _playerCombatant)
            {
                if (pair.Key != LocalPlayer)
                {
                    _broadcaster.AddPlayer(pair.Key.PlayerId);
                }
            }

            _remoteInputs.Clear();
            _remoteLastReceivedSequence.Clear();
            _remoteInputSequence.Clear();
            _remoteAppliedAck.Clear();
            _pendingJoins.Clear();
            _remoteInterpolation.Clear();
            _latestSnapshot = null;
            _serverAccumulator = 0f;
            _snapshotAccumulator = 0f;
            _lastKeyframeRequest = -10f;
            _delayedLanPackets.Clear();
            _simulationRandomState = 0x9E3779B9u;
            _yaw = 90f;
            _pitch = 0f;
            _rematchRequested = false;
            ClearPendingPresses();
            _touch?.ResetInput();

            byte[] restart = MatchProtocol.EncodeMatchRestart(_seed);
            foreach (KeyValuePair<PlayerRef, int> pair in _playerCombatant)
            {
                if (pair.Key == LocalPlayer) continue;
                if (SendPacketToPlayer(pair.Key, restart))
                {
                    _bytesSent += restart.Length;
                }
            }

            BroadcastSnapshot(forceKeyframe: true);
            _flow.MarkInMatch();
            _stateEnteredAt = Time.unscaledTime;
            _status = $"rematch {_matchNumber} started";
            Debug.Log($"[ChaosDoom] LAN rematch {_matchNumber} started with seed {_seed}");
        }

        private void OnHostMatchRestart(int seed)
        {
            if (role == MatchNetworkRole.Host) return;

            _seed = seed;
            _matchNumber++;
            _rematchRequested = false;
            _delayedLanPackets.Clear();
            _receiver.Reset();
            _latestSnapshot = null;
            _remoteInterpolation.Clear();
            _renderClockInitialized = false;
            _renderTick = 0f;
            _clientAccumulator = 0f;
            _lastKeyframeRequest = Time.unscaledTime;
            _weaponMoveSpeedMultiplier = 1f;
            ClearPendingPresses();
            _touch?.ResetInput();

            if (_localCombatantId >= 0)
            {
                ResetClientPrediction(
                    _localCombatantId,
                    string.IsNullOrWhiteSpace(_assignedHeroId)
                        ? ResolveHeroIdFallback(_localCombatantId)
                        : _assignedHeroId);
            }

            _flow.MarkInMatch();
            _stateEnteredAt = Time.unscaledTime;
            _status = $"rematch {_matchNumber} started";
            Debug.Log($"[ChaosDoom] LAN client reset for rematch {_matchNumber} (seed {seed})");
        }

        private void EnqueueOrDeliverLanData(int peerId, byte[] payload)
        {
            if (simulatedLatencySeconds <= 0f && simulatedJitterSeconds <= 0f && !simulatedReorder)
            {
                HandleIncomingLanData(peerId, payload);
                return;
            }

            float delay = Mathf.Max(0f, simulatedLatencySeconds);
            if (simulatedJitterSeconds > 0f)
            {
                delay += NextSimulationRandom01() * simulatedJitterSeconds;
            }
            if (simulatedReorder && (_lanArrivalIndex % 7) == 3)
            {
                delay += ReorderExtraDelaySeconds;
            }

            _delayedLanPackets.Add(new DelayedLanPacket
            {
                ReleaseAt = Time.unscaledTime + delay,
                ArrivalIndex = _lanArrivalIndex++,
                PeerId = peerId,
                Payload = payload
            });
            _simulatedPacketsDelayed++;
        }

        private void DeliverDueLanPackets()
        {
            if (_delayedLanPackets.Count == 0) return;
            float now = Time.unscaledTime;

            while (true)
            {
                int best = -1;
                for (int i = 0; i < _delayedLanPackets.Count; i++)
                {
                    DelayedLanPacket candidate = _delayedLanPackets[i];
                    if (candidate.ReleaseAt > now) continue;
                    if (best < 0)
                    {
                        best = i;
                        continue;
                    }

                    DelayedLanPacket current = _delayedLanPackets[best];
                    if (candidate.ReleaseAt < current.ReleaseAt ||
                        (candidate.ReleaseAt == current.ReleaseAt &&
                         candidate.ArrivalIndex < current.ArrivalIndex))
                    {
                        best = i;
                    }
                }

                if (best < 0) return;

                DelayedLanPacket packet = _delayedLanPackets[best];
                _delayedLanPackets.RemoveAt(best);
                if (packet.ArrivalIndex < _lastDeliveredLanArrival)
                {
                    _simulatedOutOfOrderPackets++;
                }
                _lastDeliveredLanArrival = packet.ArrivalIndex;
                HandleIncomingLanData(packet.PeerId, packet.Payload);
            }
        }

        private void HandleIncomingLanData(int peerId, byte[] payload)
        {
            if (role == MatchNetworkRole.Host)
            {
                HandleIncomingPacket(PlayerRef.FromIndex(peerId), payload);
            }
            else
            {
                HandleIncomingPacket(PlayerRef.FromIndex(0), payload);
            }
        }

        private float NextSimulationRandom01()
        {
            uint x = _simulationRandomState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _simulationRandomState = x;
            return (x & 0x00FFFFFFu) / 16777216f;
        }

        private async Task StartSessionAsync()
        {
            try
            {
                _runner = gameObject.AddComponent<NetworkRunner>();
                _runner.ProvideInput = true;
                _runner.AddCallbacks(this);

                StartGameResult result = await _runner.StartGame(new StartGameArgs
                {
                    GameMode = role == MatchNetworkRole.Client
                        ? GameMode.Client
                        : _dedicated ? GameMode.Server : GameMode.Host,
                    SessionName = sessionName,
                    PlayerCount = maxPlayers
                });

                if (_shutdownRequested)
                {
                    if (_runner is not null && _runner.IsRunning)
                    {
                        _ = ShutdownRunnerAsync(_runner);
                    }
                    return;
                }

                if (!result.Ok)
                {
                    _status = $"Fusion {role} failed: {result.ShutdownReason}";
                    if (!_flow.IsTerminal)
                    {
                        _flow.Fail(NetworkSessionFailure.ConnectionFailed, _status);
                        _stateEnteredAt = Time.unscaledTime;
                    }
                    Debug.LogError($"Chaos Doom Fusion session failed: {_status}");
                    return;
                }

                _connected = true;
                _flow.MarkConnected();
                _stateEnteredAt = Time.unscaledTime;
                if (role == MatchNetworkRole.Client)
                {
                    _runner.SendReliableDataToServer(
                        InputKey,
                        MatchProtocol.EncodeHeroSelect(_localHeroId));
                }

                if (role == MatchNetworkRole.Host
                    && !_dedicated
                    && !_playerCombatant.ContainsKey(_runner.LocalPlayer))
                {
                    OnPlayerJoined(_runner, _runner.LocalPlayer);
                }

                if (role == MatchNetworkRole.Host || _dedicated)
                {
                    _flow.MarkInMatch();
                    _stateEnteredAt = Time.unscaledTime;
                }

                _status = $"{role} '{sessionName}' as {_runner.LocalPlayer}";
                Debug.Log($"Chaos Doom {(_dedicated ? "Server" : role.ToString())} session: {_status}");
            }
            catch (Exception exception)
            {
                _status = $"Fusion error: {exception.Message}";
                if (!_flow.IsTerminal)
                {
                    _flow.Fail(NetworkSessionFailure.ConnectionFailed, _status);
                    _stateEnteredAt = Time.unscaledTime;
                }
                Debug.LogException(exception);
            }
        }

        private void Start()
        {
            _camera = Camera.main;
        }

        /// <summary>
        /// Stops the active transport or Fusion runner and destroys this session
        /// object. Safe to call more than once, for example when the match
        /// bootstrap leaves for the front-end menu.
        /// </summary>
        public void Shutdown()
        {
            if (_shutdownRequested) return;
            _shutdownRequested = true;
            _initialized = false;
            _connected = false;
            _status = "session closed";
            _flow.Close();
            _delayedLanPackets.Clear();

            CloseLanTransport();

            _touch?.Dispose();
            _touch = null;

            if (_runner is not null && _runner.IsRunning)
            {
                _ = ShutdownRunnerAsync(_runner);
            }

            if (gameObject != null)
            {
                enabled = false;
                Destroy(gameObject);
            }
        }

        private static async Task ShutdownRunnerAsync(NetworkRunner runner)
        {
            try
            {
                await runner.Shutdown();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ChaosDoom] Network runner shutdown failed: {exception.Message}");
            }
        }

        private void OnDestroy()
        {
            _shutdownRequested = true;
            _initialized = false;
            _connected = false;
            _flow.Close();
            CloseLanTransport();

            _touch?.Dispose();
            _touch = null;
            _delayedLanPackets.Clear();
            _remoteInterpolation.Clear();
        }

        private void Update()
        {
            if (!_initialized) return;

            float fpsDelta = Time.unscaledDeltaTime;
            if (fpsDelta > 0.0001f)
            {
                _smoothedFps = Mathf.Lerp(_smoothedFps, 1f / fpsDelta, 0.08f);
            }

            ProcessLanEvents();

            if (!_dedicated && Input.GetKeyDown(KeyCode.Escape))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            UpdateFlowTransitions();

            if (_flow.IsTerminal)
            {
                _touch?.ResetInput();
                return;
            }

            if (!_connected)
            {
                _touch?.ResetInput();
                return;
            }
            if (!_lanMode && _runner is null) return;

            bool hostLobby = InLobby;
            bool matchOver = _flow.State == NetworkSessionState.MatchOver;
            bool activePlay = !matchOver && !hostLobby;

            if (!_dedicated)
            {
                if (!activePlay)
                {
                    _touch?.ResetInput();
                }
                else
                {
                    _touch?.Update();
                    if (LocalCombatantAlive())
                    {
                        LatchActionPresses();
                    }
                    else
                    {
                        _touch?.DiscardPresses();
                        ClearPendingPresses();
                    }
                }
            }

            float deltaTime = Mathf.Min(Time.deltaTime, 0.25f);

            if (role == MatchNetworkRole.Host)
            {
                // The host waits in the LAN lobby until the host starts the
                // match or the first client joins (which starts it immediately).
                if (!hostLobby)
                {
                    FlushPendingJoins();
                    // A dedicated server has no local view or combatant; it only
                    // accepts remote input and advances the simulation.
                    if (!_dedicated && activePlay) UpdateAim();
                    TickServer(deltaTime);
                }
            }
            else if (activePlay)
            {
                UpdateAim();
                SendClientInput(deltaTime);
                _prediction?.DecayVisualOffset(deltaTime);
                AdvanceRenderClock(deltaTime);
            }

            if (!_dedicated)
            {
                SyncViews();
                UpdateCamera();
            }

            LogTelemetry();
        }

        private void UpdateFlowTransitions()
        {
            if (_flow.State == NetworkSessionState.InMatch && IsMatchOver())
            {
                _flow.MarkMatchOver();
                _stateEnteredAt = Time.unscaledTime;
                _rematchRequested = false;
                ClearPendingPresses();
                _touch?.ResetInput();
                _status = "match over";
            }

            if (_lanMode && role == MatchNetworkRole.Client &&
                _flow.State == NetworkSessionState.Connected &&
                Time.unscaledTime - _stateEnteredAt > ClientJoinTimeoutSeconds)
            {
                FailSession(
                    NetworkSessionFailure.Timeout,
                    "Host accepted the connection but did not send match state.");
            }
        }

        /// <summary>
        /// Emits a periodic line so a headless server, a playtest build, or a
        /// two-process run can be verified from its log without a HUD.
        /// </summary>
        private void LogTelemetry()
        {
            if (Time.unscaledTime - _lastTelemetry < 5f) return;
            _lastTelemetry = Time.unscaledTime;

            if (role == MatchNetworkRole.Host)
            {
                Debug.Log(
                    $"[ChaosDoom] {(_lanMode ? "lanhost" : _dedicated ? "server" : "host")} " +
                    $"tick {_simulation?.TickCount ?? 0} " +
                    $"snapshots {_snapshotsCaptured} packets {_snapshotPacketsSent} " +
                    $"players {ConnectedPlayerCount} inputs {_remoteInputsReceived} " +
                    $"rejected {_rejectedInputs} tx {_bytesSent} B");
            }
            else
            {
                Debug.Log(
                    $"[ChaosDoom] client tick {_latestSnapshot?.Tick ?? 0} " +
                    $"keyframes {_receiver.KeyframesApplied} deltas {_receiver.DeltasApplied} " +
                    $"rejected {_receiver.RejectedPackets} ack {_receiver.CurrentAckSequence} " +
                    $"pred {_prediction?.PendingCount ?? 0}p {_prediction?.ReplayedTicks ?? 0}r " +
                    $"{_prediction?.HardSnapCount ?? 0}s rx {_receiver.BytesReceived} B");
            }
        }

        private bool IsMatchOver()
        {
            if (role == MatchNetworkRole.Host && _simulation is not null) return _simulation.IsOver;
            return _latestSnapshot?.IsOver ?? false;
        }

        private bool LocalCombatantAlive()
        {
            if (_localCombatantId < 0) return false;
            if (role == MatchNetworkRole.Host && _simulation is not null)
            {
                CombatantState? state = _simulation.Find(_localCombatantId);
                return state is not null && state.IsAlive;
            }

            if (_latestSnapshot is not null)
            {
                CombatantSnapshot? state = _latestSnapshot.Find(_localCombatantId);
                return state is not null && state.IsAlive;
            }

            return false;
        }

        private void ClearPendingPresses()
        {
            _pendingReload = false;
            _pendingAbility1 = false;
            _pendingAbility2 = false;
            _pendingUltimate = false;
            _pendingSwap = false;
            _pendingMelee = false;
            _pendingGrenade = false;
            _pendingAirSlam = false;
        }

        private void UpdateAim()
        {
            if (!playerControlled) return;

            float touchYaw = 0f;
            float touchPitch = 0f;
            if (_touch is not null) _touch.ConsumeLook(out touchYaw, out touchPitch);

            if (_touch is not null && _touch.UiVisible)
            {
                _yaw = InputCommand.NormalizeYaw(_yaw + touchYaw);
                _pitch = Mathf.Clamp(_pitch + touchPitch, -80f, 80f);
                return;
            }

            float sensitivity = mouseSensitivity * AppSettings.AimSensitivity;
            float mouseX = Input.GetAxisRaw("Mouse X") * sensitivity;
            float mouseY = Input.GetAxisRaw("Mouse Y") * sensitivity;
            _yaw = InputCommand.NormalizeYaw(_yaw + mouseX + touchYaw);
            _pitch = Mathf.Clamp(_pitch - mouseY + touchPitch, -80f, 80f);
        }

        private void TickServer(float deltaTime)
        {
            if (_simulation is null) return;

            _serverAccumulator += deltaTime;
            int steps = 0;
            while (_serverAccumulator >= MatchSimulation.TickSeconds
                   && steps < 5
                   && !_simulation.IsOver)
            {
                TickServerOnce();
                _serverAccumulator -= MatchSimulation.TickSeconds;
                steps++;
            }

            float interval = 1f / Math.Clamp(snapshotRate, 5, 30);
            _snapshotAccumulator += deltaTime;
            if (_snapshotAccumulator >= interval)
            {
                _snapshotAccumulator %= interval;
                BroadcastSnapshot(forceKeyframe: false);
            }
        }

        private void TickServerOnce()
        {
            if (_simulation is null) return;

            _inputs.Clear();
            for (int i = 0; i < _simulation.Combatants.Count; i++)
            {
                CombatantState combatant = _simulation.Combatants[i];
                if (_remoteInputs.TryGetValue(combatant.Id, out InputCommand remote))
                {
                    _inputs.Add(remote);
                }
                else if (playerControlled && combatant.Id == _localCombatantId && combatant.IsAlive)
                {
                    _inputs.Add(ReadLocalInput(combatant.Id));
                }
                else
                {
                    _inputs.Add(SimpleBot.Decide(_simulation, combatant, _simulation.TickCount, AppSettings.BotDifficulty));
                }
            }

            _simulation.Tick(_inputs);

            // Only acknowledge an input once the tick that consumed it has
            // completed, so a snapshot carrying the ack reflects that input.
            for (int i = 0; i < _simulation.Combatants.Count; i++)
            {
                int id = _simulation.Combatants[i].Id;
                if (_remoteInputs.ContainsKey(id) &&
                    _remoteInputSequence.TryGetValue(id, out uint sequence))
                {
                    _remoteAppliedAck[id] = sequence;
                }
            }
        }

        private void BroadcastSnapshot(bool forceKeyframe)
        {
            if (_simulation is null || _broadcaster is null) return;

            MatchSnapshot snapshot = SnapshotCapture.From(_simulation);
            _latestSnapshot = snapshot;
            _snapshotsCaptured++;

            foreach (KeyValuePair<PlayerRef, int> pair in _playerCombatant)
            {
                if (pair.Key == LocalPlayer) continue;
                if (!_broadcaster.HasPlayer(pair.Key.PlayerId)) continue;
                if (!TransportRunning) return;

                byte[] packet = _broadcaster.Build(
                    pair.Key.PlayerId,
                    snapshot,
                    forceKeyframe,
                    AckForCombatant(pair.Value));
                if (!SendPacketToPlayer(pair.Key, packet)) continue;
                _snapshotPacketsSent++;
                _bytesSent += packet.Length;
            }
        }

        private void ClearRemoteInput(int combatantId)
        {
            _remoteInputs.Remove(combatantId);
            _remoteLastReceivedSequence.Remove(combatantId);
            _remoteInputSequence.Remove(combatantId);
            _remoteAppliedAck.Remove(combatantId);
        }

        private uint AckForCombatant(int combatantId)
        {
            return _remoteAppliedAck.TryGetValue(combatantId, out uint ack) ? ack : 0u;
        }

        private uint AckForPlayer(PlayerRef player)
        {
            return _playerCombatant.TryGetValue(player, out int combatantId)
                ? AckForCombatant(combatantId)
                : 0u;
        }

        private void SendKeyframe(PlayerRef player)
        {
            if (_simulation is null || _broadcaster is null) return;
            if (!_broadcaster.HasPlayer(player.PlayerId) || !TransportRunning) return;

            byte[] packet = _broadcaster.Build(
                player.PlayerId,
                SnapshotCapture.From(_simulation),
                forceKeyframe: true,
                AckForPlayer(player));
            if (!SendPacketToPlayer(player, packet)) return;
            _snapshotPacketsSent++;
            _bytesSent += packet.Length;
        }

        private void SendClientInput(float deltaTime)
        {
            if (_localCombatantId < 0) return;
            if (!_lanMode && _runner is null) return;

            _clientAccumulator += deltaTime;
            int steps = 0;
            while (_clientAccumulator >= MatchSimulation.TickSeconds && steps < 5)
            {
                InputCommand input = ReadLocalInput(_localCombatantId);
                bool predicting = _prediction is not null &&
                                  _prediction.HasAuthoritativeBase &&
                                  _prediction.IsAlive;
                uint sequence = 0;
                if (_prediction is not null)
                {
                    // While dead we still send fresh input so the host does not
                    // replay the last movement command on respawn, but we do not
                    // queue it for local replay until the respawn snapshot lands.
                    sequence = predicting || !_prediction.HasAuthoritativeBase
                        ? _prediction.RecordInput(input)
                        : _prediction.AllocateSequence();
                }

                byte[] packet = MatchProtocol.EncodeInput(input, sequence);
                if (SendPacketToServer(packet))
                {
                    _inputPacketsSent++;
                    _bytesSent += packet.Length;
                }

                if (predicting && _prediction is not null)
                {
                    _prediction.Predict(input, MatchSimulation.TickSeconds, _weaponMoveSpeedMultiplier);
                }

                _clientAccumulator -= MatchSimulation.TickSeconds;
                steps++;
            }

            if (_receiver.NeedsKeyframe && Time.unscaledTime - _lastKeyframeRequest > 1f)
            {
                _lastKeyframeRequest = Time.unscaledTime;
                SendPacketToServer(MatchProtocol.EncodeKeyframeRequest());
            }
        }

        /// <summary>
        /// Latches one-shot weapon actions (V melee, Tab / 1 / 2 swap) so the
        /// catch-up tick loop consumes a press exactly once.
        /// </summary>
        private void LatchActionPresses()
        {
            if (Input.GetKeyDown(KeyCode.R)) _pendingReload = true;
            if (Input.GetKeyDown(KeyCode.Q)) _pendingAbility1 = true;
            if (Input.GetKeyDown(KeyCode.E)) _pendingAbility2 = true;
            if (Input.GetKeyDown(KeyCode.F)) _pendingUltimate = true;
            if (Input.GetKeyDown(KeyCode.V)) _pendingMelee = true;
            if (Input.GetKeyDown(KeyCode.G)) _pendingGrenade = true;
            if (Input.GetKeyDown(KeyCode.C)) _pendingAirSlam = true;
            if (Input.GetKeyDown(KeyCode.Tab)) _pendingSwap = true;

            if (_touch is not null)
            {
                _pendingReload |= _touch.ConsumeReload();
                _pendingAbility1 |= _touch.ConsumeAbility1();
                _pendingAbility2 |= _touch.ConsumeAbility2();
                _pendingUltimate |= _touch.ConsumeUltimate();
                _pendingMelee |= _touch.ConsumeMelee();
                _pendingGrenade |= _touch.ConsumeGrenade();
                _pendingAirSlam |= _touch.ConsumeAirSlam();
                _pendingSwap |= _touch.ConsumeSwap();
            }

            WeaponSlot slot = LocalActiveSlot();
            if (Input.GetKeyDown(KeyCode.Alpha1) && slot != WeaponSlot.Primary) _pendingSwap = true;
            if (Input.GetKeyDown(KeyCode.Alpha2) && slot != WeaponSlot.Sidearm) _pendingSwap = true;
        }

        private WeaponSlot LocalActiveSlot()
        {
            if (role == MatchNetworkRole.Host && _simulation is not null)
            {
                CombatantState? state = _simulation.Find(_localCombatantId);
                if (state is not null) return state.ActiveWeaponSlot;
            }
            else if (_latestSnapshot is not null)
            {
                CombatantSnapshot? snapshot = _latestSnapshot.Find(_localCombatantId);
                if (snapshot is not null) return snapshot.ActiveWeaponSlot;
            }

            return WeaponSlot.Primary;
        }

        private InputCommand ReadLocalInput(int combatantId)
        {
            // Melee and grenade are held inputs (hold V for the heavy wind-up,
            // hold G to cook); the latched press guarantees a tap reaches at
            // least one tick even when a frame runs several ticks. The same
            // latches cover the one-shot touch buttons.
            bool reload = _pendingReload;
            bool ability1 = _pendingAbility1;
            bool ability2 = _pendingAbility2;
            bool ultimate = _pendingUltimate;
            bool melee = _pendingMelee | Input.GetKey(KeyCode.V) | (_touch?.MeleeHeld ?? false);
            bool grenade = _pendingGrenade | Input.GetKey(KeyCode.G) | (_touch?.GrenadeHeld ?? false);
            bool airSlam = _pendingAirSlam;
            bool swap = _pendingSwap;
            ClearPendingPresses();

            float moveX = Mathf.Clamp(Input.GetAxisRaw("Horizontal") + (_touch?.MoveX ?? 0f), -1f, 1f);
            float moveZ = Mathf.Clamp(Input.GetAxisRaw("Vertical") + (_touch?.MoveY ?? 0f), -1f, 1f);
            bool touchMode = _touch is not null && _touch.UiVisible;
            bool jump = Input.GetKey(KeyCode.Space) | (_touch?.JumpHeld ?? false);
            bool jetpack = Input.GetKey(KeyCode.LeftShift) | (_touch?.JetHeld ?? false);
            bool fire = (!touchMode && Input.GetMouseButton(0)) | (_touch?.FireHeld ?? false);

            return new InputCommand(
                combatantId,
                moveX,
                moveZ,
                _yaw,
                _pitch,
                jump: jump,
                jetpack: jetpack,
                fire: fire,
                reload: reload,
                ability1: ability1,
                ability2: ability2,
                ultimate: ultimate,
                melee: melee,
                swap: swap,
                airSlam: airSlam,
                grenade: grenade);
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            HandlePlayerJoined(player);
        }

        private void HandlePlayerJoined(PlayerRef player)
        {
            if (role != MatchNetworkRole.Host || _simulation is null || _broadcaster is null) return;
            if (_playerCombatant.ContainsKey(player) || _pendingJoins.ContainsKey(player)) return;

            // The host player is assigned immediately; remote players get a
            // short grace window for their HeroSelect packet so their chosen
            // hero slot is honoured before falling back to any free slot.
            if (player == LocalPlayer)
            {
                AssignPlayer(player, requestedHero: null, allowFallback: true);
                return;
            }

            if (_requestedHeroes.TryGetValue(player, out string? requestedHero))
            {
                AssignPlayer(player, requestedHero, allowFallback: true);
                return;
            }

            _pendingJoins[player] = Time.unscaledTime + 1.5f;
            _status = $"{player} connected; waiting for hero selection";
        }

        private void FlushPendingJoins()
        {
            if (_pendingJoins.Count == 0) return;

            List<PlayerRef>? due = null;
            foreach (KeyValuePair<PlayerRef, float> pair in _pendingJoins)
            {
                if (Time.unscaledTime >= pair.Value)
                {
                    (due ??= new List<PlayerRef>()).Add(pair.Key);
                }
            }

            if (due is null) return;

            for (int i = 0; i < due.Count; i++)
            {
                PlayerRef player = due[i];
                _pendingJoins.Remove(player);
                if (_playerCombatant.ContainsKey(player)) continue;

                string? requestedHero = _requestedHeroes.TryGetValue(player, out string? hero) ? hero : null;
                AssignPlayer(player, requestedHero, allowFallback: true);
            }
        }

        private void AssignPlayer(
            PlayerRef player,
            string? requestedHero,
            bool allowFallback)
        {
            if (role != MatchNetworkRole.Host || _simulation is null || _broadcaster is null) return;
            if (_playerCombatant.ContainsKey(player)) return;

            int slot = FindFreeSlotForHero(requestedHero, allowFallback);
            if (slot < 0)
            {
                _pendingJoins.Remove(player);
                _status = allowFallback
                    ? $"session full: {player} could not be assigned"
                    : $"{player} keeps the fallback hero; requested hero is already taken";
                return;
            }

            int combatantId = MatchRoster.CombatantIdForSlot(slot, _ffaMode);
            _slotUsed[slot] = true;
            _playerCombatant[player] = combatantId;
            _pendingJoins.Remove(player);

            if (player == LocalPlayer)
            {
                _localCombatantId = combatantId;
                _status = $"hosting as combatant {combatantId} ({HeroIdOf(combatantId) ?? "hero"})";
                return;
            }

            _broadcaster.AddPlayer(player.PlayerId);
            SendWelcome(player, combatantId);
            UpdateLanAdvertisedCount();
            _status = $"{player} joined as combatant {combatantId} ({HeroIdOf(combatantId) ?? "hero"})";
        }

        private void SendWelcome(PlayerRef player, int combatantId)
        {
            if (_simulation is null) return;

            byte[] welcome = MatchProtocol.EncodeWelcome(
                combatantId,
                _simulation.TickCount,
                HeroIdOf(combatantId));
            if (SendPacketToPlayer(player, welcome))
            {
                _bytesSent += welcome.Length;
            }
            SendKeyframe(player);
        }

        private void TryReassignForHero(PlayerRef player, string requestedHero, int currentCombatantId)
        {
            if (role != MatchNetworkRole.Host || _simulation is null) return;
            if (string.Equals(HeroIdOf(currentCombatantId), requestedHero, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            int targetSlot = FindFreeSlotForHero(requestedHero, allowFallback: false);
            if (targetSlot < 0) return;

            int currentSlot;
            try
            {
                currentSlot = MatchRoster.SlotForCombatantId(currentCombatantId, _ffaMode);
            }
            catch (ArgumentOutOfRangeException)
            {
                return;
            }

            if (targetSlot == currentSlot) return;

            int combatantId = MatchRoster.CombatantIdForSlot(targetSlot, _ffaMode);
            if (currentSlot >= 0 && currentSlot < _slotUsed.Length) _slotUsed[currentSlot] = false;
            ClearRemoteInput(currentCombatantId);
            ClearRemoteInput(combatantId);
            _slotUsed[targetSlot] = true;
            _playerCombatant[player] = combatantId;
            SendWelcome(player, combatantId);
            _status = $"{player} switched to combatant {combatantId} ({HeroIdOf(combatantId) ?? "hero"})";
        }

        private string? HeroIdOf(int combatantId)
        {
            return _simulation?.Find(combatantId)?.HeroId;
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            HandlePlayerLeft(player);
        }

        private void HandlePlayerLeft(PlayerRef player)
        {
            _pendingJoins.Remove(player);
            _requestedHeroes.Remove(player);
            if (!_playerCombatant.TryGetValue(player, out int combatantId)) return;

            _playerCombatant.Remove(player);
            ClearRemoteInput(combatantId);
            _broadcaster?.RemovePlayer(player.PlayerId);

            try
            {
                _slotUsed[MatchRoster.SlotForCombatantId(combatantId, _ffaMode)] = false;
            }
            catch (ArgumentOutOfRangeException)
            {
                // A malformed assignment should not break the match loop.
            }

            UpdateLanAdvertisedCount();
            _status = $"{player} left; bot takes combatant {combatantId}";
        }

        public void OnReliableDataReceived(
            NetworkRunner runner,
            PlayerRef player,
            ReliableKey key,
            ReadOnlySpan<byte> data)
        {
            HandleIncomingPacket(player, data.ToArray());
        }

        private void HandleIncomingPacket(PlayerRef player, byte[] packet)
        {
            if (packet is null || packet.Length < MatchProtocol.HeaderBytes)
            {
                _status = "discarded short packet";
                return;
            }

            if (packet[1] != MatchProtocol.Version)
            {
                if (role == MatchNetworkRole.Client)
                {
                    if (_lanMode)
                    {
                        FailSession(
                            NetworkSessionFailure.ProtocolMismatch,
                            $"Host uses protocol v{packet[1]}; this build uses v{MatchProtocol.Version}.");
                    }
                    else
                    {
                        _status = $"protocol mismatch: host v{packet[1]}, local v{MatchProtocol.Version}";
                    }
                }
                else if (_lanMode)
                {
                    byte[] rejection = MatchProtocol.EncodeSessionRejected(
                        NetworkSessionFailure.ProtocolMismatch,
                        $"Host uses protocol v{MatchProtocol.Version}; client uses v{packet[1]}.");
                    SendPacketToPlayer(player, rejection);
                    _lanTransport?.DisconnectPeer(player.PlayerId);
                    _status = $"rejected incompatible client (protocol v{packet[1]})";
                }
                else
                {
                    _status = $"discarded incompatible packet (protocol v{packet[1]})";
                }
                return;
            }

            try
            {
                MatchMessageKind kind = MatchProtocol.ReadKind(packet);
                if (role == MatchNetworkRole.Host)
                {
                    HandleServerPacket(player, kind, packet);
                }
                else
                {
                    HandleClientPacket(kind, packet);
                }
            }
            catch (FormatException exception)
            {
                _status = $"discarded packet: {exception.Message}";
            }
        }

        private void HandleServerPacket(PlayerRef player, MatchMessageKind kind, byte[] packet)
        {
            if (kind == MatchMessageKind.HeroSelect)
            {
                string requestedHero = MatchProtocol.ReadHeroSelect(packet);
                _requestedHeroes[player] = requestedHero;

                if (_playerCombatant.TryGetValue(player, out int currentId))
                {
                    TryReassignForHero(player, requestedHero, currentId);
                }
                else
                {
                    _pendingJoins.Remove(player);
                    AssignPlayer(player, requestedHero, allowFallback: true);
                }

                return;
            }

            if (kind == MatchMessageKind.RematchRequest)
            {
                MatchProtocol.IsRematchRequest(packet);
                if (_flow.State == NetworkSessionState.MatchOver || IsMatchOver())
                {
                    StartHostRematch();
                }
                return;
            }

            if (kind is MatchMessageKind.SessionRejected or MatchMessageKind.HostClosing or MatchMessageKind.MatchRestart)
            {
                return;
            }

            if (!_playerCombatant.TryGetValue(player, out int assignedId)) return;

            if (kind == MatchMessageKind.Input)
            {
                SequencedInput sequenced = MatchProtocol.ReadSequencedInput(packet);
                InputCommand input = sequenced.Input;
                bool staleSequence =
                    _remoteLastReceivedSequence.TryGetValue(assignedId, out uint last) &&
                    sequenced.Sequence <= last;
                if (input.CombatantId != assignedId || sequenced.Sequence == 0 || staleSequence)
                {
                    _rejectedInputs++;
                    return;
                }

                _remoteLastReceivedSequence[assignedId] = sequenced.Sequence;
                _remoteInputSequence[assignedId] = sequenced.Sequence;
                _remoteInputs[assignedId] = input;
                _remoteInputsReceived++;
                return;
            }

            if (kind == MatchMessageKind.KeyframeRequest)
            {
                SendKeyframe(player);
            }
        }

        private void HandleClientPacket(MatchMessageKind kind, byte[] packet)
        {
            if (kind == MatchMessageKind.SessionRejected)
            {
                SessionRejectedMessage rejected = MatchProtocol.ReadSessionRejected(packet);
                if (_lanMode)
                {
                    FailSession(
                        rejected.Reason,
                        string.IsNullOrWhiteSpace(rejected.Detail) ? null : rejected.Detail);
                }
                else
                {
                    _status = $"session rejected: {rejected.Reason}";
                    if (!_flow.IsTerminal)
                    {
                        _flow.Fail(rejected.Reason, rejected.Detail);
                        _stateEnteredAt = Time.unscaledTime;
                    }
                }
                return;
            }

            if (kind == MatchMessageKind.HostClosing)
            {
                MatchProtocol.IsHostClosing(packet);
                if (_lanMode)
                {
                    DisconnectSession(NetworkSessionFailure.HostClosed, "The host closed the session.");
                }
                return;
            }

            if (kind == MatchMessageKind.MatchRestart)
            {
                int restartSeed = MatchProtocol.ReadMatchRestart(packet);
                OnHostMatchRestart(restartSeed);
                return;
            }

            if (kind == MatchMessageKind.Welcome)
            {
                WelcomeMessage welcome = MatchProtocol.ReadWelcome(packet);
                bool assignmentChanged = _localCombatantId != welcome.CombatantId;
                _localCombatantId = welcome.CombatantId;
                string heroId = !string.IsNullOrWhiteSpace(welcome.HeroId)
                    ? welcome.HeroId
                    : ResolveHeroIdFallback(welcome.CombatantId);
                _assignedHeroId = heroId;
                if (assignmentChanged || _prediction is null)
                {
                    ResetClientPrediction(welcome.CombatantId, heroId);
                }

                // Seed the accumulator so the first input tick (and its local
                // prediction) runs on the next frame instead of waiting a full
                // 30 Hz interval after assignment.
                _clientAccumulator = MatchSimulation.TickSeconds;
                _status = $"joined as combatant {welcome.CombatantId}";
                _lastKeyframeRequest = Time.unscaledTime;
                if (_flow.State is NetworkSessionState.Connecting or NetworkSessionState.Connected)
                {
                    _flow.MarkInMatch();
                    _stateEnteredAt = Time.unscaledTime;
                }
                return;
            }

            if (kind is MatchMessageKind.Keyframe or MatchMessageKind.Delta)
            {
                SnapshotApplyResult result = _receiver.Apply(packet);
                _latestSnapshot = _receiver.Current;
                if (result == SnapshotApplyResult.Applied && _latestSnapshot is not null)
                {
                    if (_flow.State is NetworkSessionState.Connecting or NetworkSessionState.Connected)
                    {
                        _flow.MarkInMatch();
                        _stateEnteredAt = Time.unscaledTime;
                    }
                    OnClientSnapshotApplied(_latestSnapshot);
                    _status = "match live";
                }
                else if (result != SnapshotApplyResult.Stale)
                {
                    _status = "re-syncing match...";
                }
            }
        }

        private string ResolveHeroIdFallback(int combatantId)
        {
            if (_heroes is not null)
            {
                try
                {
                    return MatchRoster.FindHero(_heroes, combatantId, _ffaMode, _localHeroId).Id;
                }
                catch (ArgumentOutOfRangeException)
                {
                    // A malformed assignment falls through to the configured hero.
                }
            }

            return _localHeroId;
        }

        private void ResetClientPrediction(int combatantId, string? heroId)
        {
            HeroEntryData? hero = !string.IsNullOrWhiteSpace(heroId) && _heroes is not null
                ? _heroes.Find(heroId!)
                : null;
            float baseSpeed = hero?.Speed ?? 6.5f;
            if (baseSpeed <= 0f) baseSpeed = 6.5f;
            MovementTuning tuning = CombatantMovement.CreateTuning(baseSpeed);

            if (_prediction is null)
            {
                _prediction = new ClientPrediction(combatantId, tuning);
            }
            else
            {
                _prediction.Reassign(combatantId, tuning);
            }

            _remoteInterpolation.Clear();
            _renderClockInitialized = false;
            _renderTick = 0f;
            _weaponMoveSpeedMultiplier = 1f;
        }

        private void OnClientSnapshotApplied(MatchSnapshot snapshot)
        {
            float targetTick = snapshot.Tick - InterpolationDelayTicks;
            if (!_renderClockInitialized)
            {
                _renderTick = targetTick;
                _renderClockInitialized = true;
            }
            else
            {
                float drift = targetTick - _renderTick;
                if (Mathf.Abs(drift) > 8f)
                {
                    _renderTick = targetTick;
                }
                else
                {
                    _renderTick += drift * 0.1f;
                }
            }

            for (int i = 0; i < snapshot.Combatants.Count; i++)
            {
                CombatantSnapshot combatant = snapshot.Combatants[i];
                if (combatant.Id == _localCombatantId) continue;
                if (!_remoteInterpolation.TryGetValue(combatant.Id, out RemoteInterpolationBuffer? buffer))
                {
                    buffer = new RemoteInterpolationBuffer();
                    _remoteInterpolation[combatant.Id] = buffer;
                }
                buffer.Push(snapshot.Tick, combatant);
            }

            if (_localCombatantId < 0 || _prediction is null) return;
            CombatantSnapshot? local = snapshot.Find(_localCombatantId);
            if (local is null) return;

            _weaponMoveSpeedMultiplier = ResolveWeaponSpeedMultiplier(local);
            _prediction.Reconcile(
                local,
                snapshot.Tick,
                _receiver.CurrentAckSequence,
                _weaponMoveSpeedMultiplier);
        }

        private float ResolveWeaponSpeedMultiplier(CombatantSnapshot local)
        {
            if (_weapons is not null)
            {
                WeaponEntryData? weapon = _weapons.Find(local.ActiveWeaponId);
                if (weapon is not null)
                {
                    float multiplier = HeroLoadoutFactory.MoveSpeedMultiplier(weapon);
                    if (multiplier > 0f) return multiplier;
                }
            }

            return _weaponMoveSpeedMultiplier > 0f ? _weaponMoveSpeedMultiplier : 1f;
        }

        private void AdvanceRenderClock(float deltaTime)
        {
            if (!_renderClockInitialized || _latestSnapshot is null) return;
            _renderTick += deltaTime * MatchSimulation.TickRate;
        }

        private int FindFreeSlotForHero(string? requestedHero, bool allowFallback)
        {
            int limit = Math.Min(MatchRoster.SlotCountFor(_ffaMode), _slotUsed.Length);
            limit = Math.Min(limit, Math.Max(1, maxPlayers));
            string? wanted = string.IsNullOrWhiteSpace(requestedHero) ? null : requestedHero.Trim();
            int firstFree = -1;

            for (int slot = 0; slot < limit; slot++)
            {
                if (_slotUsed[slot]) continue;
                if (wanted is null) return slot;
                if (firstFree < 0) firstFree = slot;

                int combatantId = MatchRoster.CombatantIdForSlot(slot, _ffaMode);
                if (string.Equals(HeroIdOf(combatantId), wanted, StringComparison.OrdinalIgnoreCase))
                {
                    return slot;
                }
            }

            return allowFallback ? firstFree : -1;
        }

        private static MatchNetworkRole ParseRole(string? value)
        {
            return value?.Trim().ToLowerInvariant() switch
            {
                "host" or "lanhost" or "server" or "dedicated" => MatchNetworkRole.Host,
                "client" or "lanclient" => MatchNetworkRole.Client,
                _ => MatchNetworkRole.Offline
            };
        }

        private void SyncViews()
        {
            if (role == MatchNetworkRole.Host && _simulation is not null)
            {
                for (int i = 0; i < _simulation.Combatants.Count; i++)
                {
                    CombatantState combatant = _simulation.Combatants[i];
                    SyncCombatantView(
                        combatant.Id,
                        combatant.Team,
                        combatant.Position.X,
                        combatant.Position.Y,
                        combatant.Position.Z,
                        combatant.YawDegrees,
                        combatant.IsAlive,
                        combatant.ActiveWeaponSlot,
                        combatant.Weapon.WeaponId,
                        combatant.SwapRemaining,
                        combatant.MeleeCooldownRemaining,
                        combatant.MeleeComboStep,
                        combatant.MeleeAttackCount,
                        combatant.Weapon.IsReloading,
                        combatant.HeavyAttackCount,
                        combatant.AirSlamCount,
                        combatant.IsAirSlamming);
                }

                for (int i = 0; i < _simulation.Zones.Count; i++)
                {
                    ZoneState zone = _simulation.Zones[i];
                    SyncZoneView(zone.Id, zone.Team, zone.Center, zone.Radius);
                }

                _aliveIds.Clear();
                IReadOnlyList<ProjectileState> projectiles = _simulation.Projectiles;
                for (int i = 0; i < projectiles.Count; i++)
                {
                    ProjectileState projectile = projectiles[i];
                    if (projectile.Detonated) continue;
                    _aliveIds.Add(projectile.Id);
                    SyncProjectileView(
                        projectile.Id,
                        projectile.Kind,
                        projectile.Position,
                        projectile.Velocity);
                }
                RemoveStale(_projectileViews);

                _aliveIds.Clear();
                IReadOnlyList<PickupState> pickups = _simulation.Pickups;
                for (int i = 0; i < pickups.Count; i++)
                {
                    PickupState pickup = pickups[i];
                    _aliveIds.Add(pickup.Id);
                    SyncPickupView(
                        pickup.Id,
                        pickup.Kind,
                        pickup.Position,
                        pickup.Radius,
                        pickup.IsAvailable,
                        pickup.IsLocked);
                }
                RemoveStale(_pickupViews);

                return;
            }

            if (_latestSnapshot is null) return;

            HashSet<int> zoneIds = new();
            float renderTick = _renderTick;
            for (int i = 0; i < _latestSnapshot.Combatants.Count; i++)
            {
                CombatantSnapshot combatant = _latestSnapshot.Combatants[i];
                float x = combatant.Position.X;
                float y = combatant.Position.Y;
                float z = combatant.Position.Z;
                float yaw = combatant.YawDegrees;

                if (combatant.Id == _localCombatantId &&
                    _prediction is not null &&
                    _prediction.HasAuthoritativeBase)
                {
                    // The local body renders from predicted state plus the
                    // decaying correction offset, never from the older snapshot.
                    Vec3 predicted = _prediction.RenderPosition;
                    x = predicted.X;
                    y = predicted.Y;
                    z = predicted.Z;
                    yaw = _yaw;
                }
                else if (combatant.Id != _localCombatantId &&
                         _remoteInterpolation.TryGetValue(combatant.Id, out RemoteInterpolationBuffer? buffer) &&
                         buffer.TryEvaluate(renderTick, out Vec3 interpolated, out float interpolatedYaw))
                {
                    x = interpolated.X;
                    y = interpolated.Y;
                    z = interpolated.Z;
                    yaw = interpolatedYaw;
                }

                SyncCombatantView(
                    combatant.Id,
                    combatant.Team,
                    x,
                    y,
                    z,
                    yaw,
                    combatant.IsAlive,
                    combatant.ActiveWeaponSlot,
                    combatant.ActiveWeaponId,
                    combatant.SwapRemaining,
                    combatant.MeleeCooldownRemaining,
                    combatant.MeleeComboStep,
                    combatant.MeleeAttackCount,
                    combatant.IsReloading,
                    combatant.HeavyAttackCount,
                    combatant.AirSlamCount,
                    combatant.IsAirSlamming);
            }

            for (int i = 0; i < _latestSnapshot.Zones.Count; i++)
            {
                ZoneSnapshot zone = _latestSnapshot.Zones[i];
                SyncZoneView(zone.Id, zone.Team, zone.Center, zone.Radius);
                zoneIds.Add(zone.Id);
            }

            RemoveMissingZones(zoneIds);

            _aliveIds.Clear();
            for (int i = 0; i < _latestSnapshot.Projectiles.Count; i++)
            {
                ProjectileSnapshot projectile = _latestSnapshot.Projectiles[i];
                _aliveIds.Add(projectile.Id);
                SyncProjectileView(
                    projectile.Id,
                    projectile.Kind,
                    projectile.Position,
                    projectile.Velocity);
            }
            RemoveStale(_projectileViews);

            _aliveIds.Clear();
            for (int i = 0; i < _latestSnapshot.Pickups.Count; i++)
            {
                PickupSnapshot pickup = _latestSnapshot.Pickups[i];
                _aliveIds.Add(pickup.Id);
                SyncPickupView(
                    pickup.Id,
                    pickup.Kind,
                    pickup.Position,
                    pickup.Radius,
                    pickup.IsAvailable,
                    pickup.IsLocked);
            }
            RemoveStale(_pickupViews);
        }

        private void SyncProjectileView(int id, ProjectileKind kind, Vec3 position, Vec3 velocity)
        {
            if (!_projectileViews.TryGetValue(id, out GameObject view) || view is null)
            {
                view = GameObject.CreatePrimitive(
                    kind == ProjectileKind.Rocket ? PrimitiveType.Capsule : PrimitiveType.Sphere);
                view.name = $"Projectile {kind} {id}";
                view.transform.SetParent(transform);
                Collider collider = view.GetComponent<Collider>();
                if (collider is not null) Destroy(collider);

                Color color = kind switch
                {
                    ProjectileKind.Rocket => new Color(1f, 0.44f, 0.16f),
                    ProjectileKind.LobberBomb => new Color(0.86f, 0.78f, 0.22f),
                    ProjectileKind.FlashGrenade => new Color(0.96f, 0.97f, 1f),
                    ProjectileKind.StickyGrenade => new Color(0.72f, 0.42f, 1f),
                    ProjectileKind.FragGrenade => new Color(0.4f, 0.62f, 0.3f),
                    _ => Color.white
                };
                view.transform.localScale = kind == ProjectileKind.Rocket
                    ? new Vector3(0.16f, 0.36f, 0.16f)
                    : new Vector3(0.26f, 0.26f, 0.26f);
                ApplyColor(view, color);
                _projectileViews[id] = view;
            }

            view.transform.position = new Vector3(position.X, position.Y, position.Z);
            if (kind == ProjectileKind.Rocket && velocity.SqrMagnitude > 0.01f)
            {
                var direction = new Vector3(velocity.X, velocity.Y, velocity.Z);
                if (direction.sqrMagnitude > 0.0001f)
                {
                    view.transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(90f, 0f, 0f);
                }
            }
        }

        private void SyncPickupView(
            int id,
            PickupKind kind,
            Vec3 position,
            float radius,
            bool available,
            bool locked)
        {
            if (!_pickupViews.TryGetValue(id, out GameObject view) || view is null)
            {
                view = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                view.name = $"Pickup {kind} {id}";
                view.transform.SetParent(transform);
                Collider collider = view.GetComponent<Collider>();
                if (collider is not null) Destroy(collider);
                view.transform.position = new Vector3(position.X, position.Y + 0.05f, position.Z);
                view.transform.localScale = new Vector3(radius * 1.6f, 0.05f, radius * 1.6f);
                _pickupViews[id] = view;
            }

            Color color = kind switch
            {
                PickupKind.Ammo => new Color(1f, 0.74f, 0.24f),
                PickupKind.Health => new Color(0.32f, 0.94f, 0.52f),
                PickupKind.Fuel => new Color(0.28f, 0.78f, 1f),
                _ => Color.white
            };
            if (locked) color = new Color(0.5f, 0.52f, 0.58f);
            if (!available) color = new Color(0.16f, 0.17f, 0.2f);
            ApplyColor(view, color);
        }

        private void RemoveStale(Dictionary<int, GameObject> views)
        {
            var stale = new List<int>();
            foreach (int id in views.Keys)
            {
                if (!_aliveIds.Contains(id)) stale.Add(id);
            }

            for (int i = 0; i < stale.Count; i++)
            {
                if (views[stale[i]] is not null) Destroy(views[stale[i]]);
                views.Remove(stale[i]);
            }
        }

        private void SyncCombatantView(
            int id,
            int team,
            float x,
            float y,
            float z,
            float yawDegrees,
            bool alive,
            WeaponSlot activeSlot,
            string? weaponId,
            float swapRemaining,
            float meleeCooldownRemaining,
            int meleeComboStep,
            int meleeAttackCount,
            bool reloading,
            int heavyAttackCount,
            int airSlamCount,
            bool airSlamming)
        {
            if (!_views.TryGetValue(id, out GameObject view) || view is null)
            {
                view = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                view.name = $"Combatant {id}";
                view.transform.SetParent(transform);
                view.transform.localScale = new Vector3(0.75f, 0.9f, 0.75f);

                Collider collider = view.GetComponent<Collider>();
                if (collider is not null) Destroy(collider);

                Color color = _ffaMode
                    ? FfaColor(team)
                    : team == 0
                        ? new Color(1f, 0.45f, 0.15f)
                        : new Color(0.15f, 0.8f, 0.9f);
                if (id == _localCombatantId) color = Color.Lerp(color, Color.white, 0.35f);
                ApplyColor(view, color);
                _views[id] = view;
                _viewWeapons[id] = CreateViewWeapon(view);
            }

            if (view.activeSelf != alive) view.SetActive(alive);
            if (!alive) return;

            view.transform.position = new Vector3(x, y + 0.9f, z);
            view.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            if (_viewWeapons.TryGetValue(id, out ViewWeaponState? weapon) && weapon is not null)
            {
                UpdateViewWeapon(
                    weapon,
                    activeSlot,
                    weaponId,
                    swapRemaining,
                    meleeComboStep,
                    meleeAttackCount,
                    reloading,
                    heavyAttackCount,
                    airSlamCount,
                    airSlamming);
            }
        }

        private static ViewWeaponState CreateViewWeapon(GameObject view)
        {
            // Tiny placeholder silhouette so the Fusion capsule view still
            // reads the raised slot, reload dip, swap raise and melee jab.
            var weapon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Collider collider = weapon.GetComponent<Collider>();
            if (collider is not null) Destroy(collider);
            weapon.name = "HeldWeapon";
            weapon.transform.SetParent(view.transform, false);

            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Collider flashCollider = flash.GetComponent<Collider>();
            if (flashCollider is not null) Destroy(flashCollider);
            flash.name = "MeleeFlash";
            flash.transform.SetParent(view.transform, false);
            flash.transform.localPosition = new Vector3(0f, 0.22f, 0.62f);
            flash.transform.localScale = new Vector3(0.35f, 0.22f, 0.45f);
            ApplyUnlitColor(flash, new Color(0.62f, 0.96f, 1f, 0.95f));
            flash.SetActive(false);

            return new ViewWeaponState
            {
                Weapon = weapon,
                WeaponRenderer = weapon.GetComponent<Renderer>(),
                MeleeFlash = flash,
                FlashRenderer = flash.GetComponent<Renderer>(),
                LastMeleeCount = -1,
                LastHeavyCount = -1,
                LastAirSlamCount = -1
            };
        }

        private static void UpdateViewWeapon(
            ViewWeaponState weapon,
            WeaponSlot slot,
            string? weaponId,
            float swapRemaining,
            int comboStep,
            int meleeAttackCount,
            bool reloading,
            int heavyAttackCount,
            int airSlamCount,
            bool airSlamming)
        {
            string id = weaponId ?? string.Empty;
            bool sidearm = slot == WeaponSlot.Sidearm;
            if (weapon.Slot != slot || !string.Equals(weapon.WeaponId, id, StringComparison.Ordinal))
            {
                weapon.Slot = slot;
                weapon.WeaponId = id;
                Color color = sidearm
                    ? new Color(1f, 0.62f, 0.22f)
                    : new Color(0.32f, 0.35f, 0.42f);
                if (weapon.WeaponRenderer is not null) ApplyColor(weapon.WeaponRenderer.gameObject, color);
            }

            Transform t = weapon.Weapon.transform;
            // During the raise lock lower the gun and tilt it down; reload dips it too.
            float lower = swapRemaining > 0f
                ? Mathf.Clamp01(swapRemaining / CombatantState.SwapSeconds)
                : reloading ? 0.35f : 0f;
            float reach = sidearm ? 0.36f : 0.62f;
            t.localPosition = new Vector3(0.28f, 0.18f - 0.30f * lower - (airSlamming ? 0.12f : 0f), reach * 0.55f + 0.10f);
            t.localRotation = Quaternion.Euler(20f + 55f * lower + (airSlamming ? 25f : 0f), 0f, 0f);
            t.localScale = sidearm
                ? new Vector3(0.10f, 0.12f, 0.30f)
                : new Vector3(0.10f, 0.14f, 0.58f);

            if (weapon.LastMeleeCount < 0)
            {
                weapon.LastMeleeCount = meleeAttackCount;
            }
            else if (meleeAttackCount > weapon.LastMeleeCount)
            {
                weapon.LastMeleeCount = meleeAttackCount;
                weapon.ComboStep = comboStep <= 0 ? 3 : Mathf.Clamp(comboStep, 1, 3);
                weapon.FlashRemaining = weapon.ComboStep >= 3 ? 0.24f : 0.16f;
                if (weapon.MeleeFlash.activeSelf) weapon.MeleeFlash.SetActive(true);
                if (weapon.FlashRenderer is not null)
                {
                    Color flashColor = weapon.ComboStep >= 3
                        ? new Color(1f, 0.80f, 0.42f, 1f)
                        : new Color(0.62f, 0.96f, 1f, 1f);
                    ApplyColor(weapon.MeleeFlash, flashColor);
                }
                weapon.MeleeFlash.transform.localPosition = new Vector3(0f, 0.20f, weapon.ComboStep >= 3 ? 0.78f : 0.62f);
                weapon.MeleeFlash.transform.localScale = weapon.ComboStep >= 3
                    ? new Vector3(0.62f, 0.34f, 0.70f)
                    : new Vector3(0.40f, 0.24f, 0.50f);
            }

            if (weapon.LastHeavyCount < 0)
            {
                weapon.LastHeavyCount = heavyAttackCount;
            }
            else if (heavyAttackCount > weapon.LastHeavyCount)
            {
                weapon.LastHeavyCount = heavyAttackCount;
                ShowMeleeFlash(weapon, 3, 0.34f, 0.86f, 0.45f, 0.82f, new Color(1f, 0.80f, 0.42f, 1f));
            }

            if (weapon.LastAirSlamCount < 0)
            {
                weapon.LastAirSlamCount = airSlamCount;
            }
            else if (airSlamCount > weapon.LastAirSlamCount)
            {
                weapon.LastAirSlamCount = airSlamCount;
                ShowMeleeFlash(weapon, 3, 0.44f, 0.40f, 0.94f, 0.94f, new Color(1f, 0.55f, 0.82f, 1f));
            }

            if (weapon.FlashRemaining > 0f)
            {
                weapon.FlashRemaining = Mathf.Max(0f, weapon.FlashRemaining - Time.deltaTime);
                if (weapon.FlashRemaining <= 0f && weapon.MeleeFlash.activeSelf)
                {
                    weapon.MeleeFlash.SetActive(false);
                }
            }
        }

        private static void ShowMeleeFlash(
            ViewWeaponState weapon,
            int step,
            float duration,
            float scaleX,
            float scaleY,
            float scaleZ,
            Color color)
        {
            weapon.ComboStep = step;
            weapon.FlashRemaining = duration;
            if (!weapon.MeleeFlash.activeSelf) weapon.MeleeFlash.SetActive(true);
            if (weapon.FlashRenderer is not null) ApplyColor(weapon.MeleeFlash, color);
            weapon.MeleeFlash.transform.localPosition = new Vector3(0f, 0.20f, 0.78f);
            weapon.MeleeFlash.transform.localScale = new Vector3(scaleX, scaleY, scaleZ);
        }

        private void SyncZoneView(int id, int team, Vec3 center, float radius)
        {
            if (!_zoneViews.TryGetValue(id, out GameObject view) || view is null)
            {
                view = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                view.name = $"Zone {id}";
                view.transform.SetParent(transform);

                Collider collider = view.GetComponent<Collider>();
                if (collider is not null) Destroy(collider);

                Color color = _ffaMode
                    ? FfaColor(team, 0.20f)
                    : team == 0
                        ? new Color(1f, 0.35f, 0.1f, 0.20f)
                        : new Color(0.1f, 0.7f, 1f, 0.20f);
                ApplyUnlitColor(view, color);
                _zoneViews[id] = view;
            }

            view.transform.position = new Vector3(center.X, center.Y + 0.04f, center.Z);
            view.transform.localScale = new Vector3(
                Mathf.Max(radius * 2f, 0.1f),
                0.04f,
                Mathf.Max(radius * 2f, 0.1f));
        }

        private void RemoveMissingZones(HashSet<int> active)
        {
            var stale = new List<int>();
            foreach (int id in _zoneViews.Keys)
            {
                if (!active.Contains(id)) stale.Add(id);
            }

            for (int i = 0; i < stale.Count; i++)
            {
                if (_zoneViews[stale[i]] is not null) Destroy(_zoneViews[stale[i]]);
                _zoneViews.Remove(stale[i]);
            }
        }

        private void UpdateCamera()
        {
            if (_camera is null) _camera = Camera.main;
            if (_camera is null) return;

            float x = 0f;
            float y = 0f;
            float z = 0f;
            bool found = false;

            if (role == MatchNetworkRole.Host && _simulation is not null)
            {
                CombatantState? player = _simulation.Find(_localCombatantId);
                if (player is not null && player.IsAlive)
                {
                    x = player.Position.X;
                    y = player.Position.Y;
                    z = player.Position.Z;
                    found = true;
                }
            }
            else if (_latestSnapshot is not null && _localCombatantId >= 0)
            {
                CombatantSnapshot? player = _latestSnapshot.Find(_localCombatantId);
                if (player is not null && player.IsAlive)
                {
                    if (_prediction is not null &&
                        _prediction.HasAuthoritativeBase &&
                        _prediction.IsAlive)
                    {
                        Vec3 predicted = _prediction.RenderPosition;
                        x = predicted.X;
                        y = predicted.Y;
                        z = predicted.Z;
                    }
                    else
                    {
                        x = player.Position.X;
                        y = player.Position.Y;
                        z = player.Position.Z;
                    }
                    found = true;
                }
            }

            if (!found)
            {
                _camera.transform.position = new Vector3(0f, 24f, -30f);
                _camera.transform.LookAt(Vector3.zero);
                return;
            }

            float yawRadians = _yaw * Mathf.Deg2Rad;
            var forward = new Vector3(Mathf.Sin(yawRadians), 0f, Mathf.Cos(yawRadians));
            var focus = new Vector3(x, y + 1.3f, z);
            Vector3 desired = focus - forward * cameraDistance + Vector3.up * cameraHeight;

            _camera.transform.position = Vector3.Lerp(
                _camera.transform.position,
                desired,
                1f - Mathf.Exp(-12f * Time.deltaTime));
            _camera.transform.rotation = Quaternion.LookRotation(focus - _camera.transform.position);
        }

        private static readonly Color[] FfaPalette =
        {
            new Color(1f, 0.45f, 0.15f),
            new Color(0.15f, 0.8f, 0.9f),
            new Color(0.55f, 0.90f, 0.30f),
            new Color(0.95f, 0.35f, 0.70f),
            new Color(0.95f, 0.85f, 0.25f),
            new Color(0.60f, 0.45f, 1f),
            new Color(0.25f, 0.90f, 0.65f),
            new Color(1f, 0.55f, 0.55f)
        };

        private static Color FfaColor(int team, float alpha = 1f)
        {
            Color color = FfaPalette[Math.Abs(team) % FfaPalette.Length];
            color.a = alpha;
            return color;
        }

        private static void ApplyColor(GameObject target, Color color)
        {
            Renderer renderer = target.GetComponent<Renderer>();
            if (renderer is null) return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Unlit/Color")
                            ?? Shader.Find("Sprites/Default");
            renderer.material = new Material(shader) { color = color };
        }

        private static void ApplyUnlitColor(GameObject target, Color color)
        {
            Renderer renderer = target.GetComponent<Renderer>();
            if (renderer is null) return;

            Shader shader = Shader.Find("Sprites/Default")
                            ?? Shader.Find("Unlit/Color")
                            ?? Shader.Find("Universal Render Pipeline/Lit");
            renderer.material = new Material(shader) { color = color };
        }

        private void OnGUI()
        {
            if (!_initialized || _dedicated) return;
            EnsureStyles();

            float ui = TouchControls.UiScale;
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(ui, ui, 1f));
            float viewW = Screen.width / ui;
            float viewH = Screen.height / ui;

            NetworkSessionState state = _flow.State;
            if (state is NetworkSessionState.Failed or NetworkSessionState.Disconnected or NetworkSessionState.Closed)
            {
                DrawFailureOverlay(viewW, viewH);
            }
            else if (InLobby)
            {
                DrawLobbyOverlay(viewW, viewH);
            }
            else if (state == NetworkSessionState.Connecting ||
                     (state == NetworkSessionState.Connected && _lanMode && role == MatchNetworkRole.Client))
            {
                DrawConnectingOverlay(viewW, viewH);
            }
            else if (state == NetworkSessionState.MatchOver)
            {
                bool touchUiOver = _touch is not null && _touch.UiVisible;
                if (touchUiOver) DrawTouchHud(viewW, viewH); else DrawDesktopHud();
                DrawMatchOverOverlay(viewW, viewH);
            }
            else
            {
                bool touchUi = _touch is not null && _touch.UiVisible;
                if (touchUi)
                {
                    DrawTouchHud(viewW, viewH);
                }
                else
                {
                    DrawDesktopHud();
                }

                // Gameplay controls sit above the HUD only while the match is live;
                // the status panel's LEAVE MATCH button stays available when the
                // match ends or the connection drops.
                if (touchUi && _connected && state == NetworkSessionState.InMatch && !IsMatchOver())
                {
                    _touch!.ShowRematch = false;
                    _touch.Draw();
                }
            }

            DrawFpsCounter(viewW);
            GUI.matrix = previousMatrix;
        }

        private void DrawFpsCounter(float viewW)
        {
            if (!AppSettings.ShowFps || _fpsLabel is null) return;
            const float w = 92f;
            var rect = new Rect(viewW * 0.5f - w * 0.5f, 12f, w, 24f);
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(rect, $"{Mathf.RoundToInt(_smoothedFps)} FPS", _fpsLabel);
        }

        private static void DrawOverlayDim(float viewW, float viewH, float alpha)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0.02f, 0.03f, 0.05f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private bool DrawOverlayButton(Rect rect, string label, bool primary = true)
        {
            Color previous = GUI.backgroundColor;
            if (primary) GUI.backgroundColor = new Color(1f, 0.58f, 0.24f, 1f);
            bool clicked = GUI.Button(rect, label, _overlayButton!);
            GUI.backgroundColor = previous;
            return clicked;
        }

        private void DrawLobbyOverlay(float viewW, float viewH)
        {
            DrawOverlayDim(viewW, viewH, 0.88f);
            float panelW = Mathf.Min(780f, viewW - 48f);
            float panelH = Mathf.Min(540f, viewH - 40f);
            float x = (viewW - panelW) * 0.5f;
            float y = (viewH - panelH) * 0.5f;
            GUI.Box(new Rect(x, y, panelW, panelH), GUIContent.none);

            float pad = 28f;
            float w = panelW - pad * 2f;
            float cy = y + 22f;
            GUI.Label(new Rect(x + pad, cy, w, 44f), "LAN HOST LOBBY", _overlayTitle!);
            cy += 48f;
            GUI.Label(new Rect(x + pad, cy, w, 26f),
                "SHARE THIS ADDRESS WITH PLAYERS ON THE SAME HOTSPOT / WI-FI", _overlaySub!);
            cy += 34f;
            GUI.Label(new Rect(x + pad, cy, w, 54f), $"{_lanLocalAddress}:{_lanPort}", _overlayScore!);
            cy += 60f;
            GUI.Label(new Rect(x + pad, cy, w, 28f),
                $"PLAYERS {ConnectedPlayerCount}/{maxPlayers}   SESSION {sessionName}", _overlayBody!);
            cy += 42f;

            string instructions =
                "1. Both devices join the same Wi-Fi hotspot (no internet needed).\n" +
                "2. Other players tap JOIN HOTSPOT, then enter the address above or pick it from SCAN LAN.\n" +
                "3. Tap START MATCH now, or the match starts automatically when the first player joins.";
            GUI.Label(new Rect(x + pad, cy, w, 110f), instructions, _overlayHint!);
            cy += 120f;
            GUI.Label(new Rect(x + pad, cy, w, 24f), _status, _overlayBody!);

            float buttonY = y + panelH - 86f;
            float gap = 14f;
            float buttonW = (w - gap) * 0.5f;
            if (DrawOverlayButton(new Rect(x + pad, buttonY, buttonW, 56f), "START MATCH"))
            {
                StartHostMatch();
            }
            if (DrawOverlayButton(new Rect(x + pad + buttonW + gap, buttonY, buttonW, 56f), "LEAVE LOBBY", primary: false))
            {
                RequestLeaveMatch();
            }
        }

        private void DrawConnectingOverlay(float viewW, float viewH)
        {
            DrawOverlayDim(viewW, viewH, 0.88f);
            float panelW = Mathf.Min(660f, viewW - 48f);
            float panelH = Mathf.Min(360f, viewH - 40f);
            float x = (viewW - panelW) * 0.5f;
            float y = (viewH - panelH) * 0.5f;
            GUI.Box(new Rect(x, y, panelW, panelH), GUIContent.none);

            float pad = 28f;
            float w = panelW - pad * 2f;
            float cy = y + 24f;
            bool joining = _flow.State == NetworkSessionState.Connected;
            GUI.Label(new Rect(x + pad, cy, w, 44f), joining ? "JOINING MATCH" : "CONNECTING TO HOST", _overlayTitle!);
            cy += 52f;
            string target = _lanMode ? $"{_lanHost}:{_lanPort}" : sessionName;
            GUI.Label(new Rect(x + pad, cy, w, 40f), target, _overlayScore!);
            cy += 48f;

            int dots = 1 + ((int)(Time.unscaledTime * 3f) % 3);
            string progress = new string('.', dots);
            float limit = joining ? ClientJoinTimeoutSeconds : ClientConnectTimeoutSeconds;
            float remaining = Mathf.Max(0f, limit - StateAgeSeconds);
            GUI.Label(new Rect(x + pad, cy, w, 26f),
                $"{_status} {progress}   TIMEOUT IN {remaining:0.0}s", _overlayBody!);
            cy += 34f;
            GUI.Label(new Rect(x + pad, cy, w, 52f),
                "Both devices must be on the same Wi-Fi or hotspot. If this fails you can retry or edit the host IP.",
                _overlayHint!);

            float buttonY = y + panelH - 84f;
            if (DrawOverlayButton(new Rect(x + pad, buttonY, w, 54f), "CANCEL", primary: false))
            {
                RequestLeaveMatch();
            }
        }

        private void DrawFailureOverlay(float viewW, float viewH)
        {
            DrawOverlayDim(viewW, viewH, 0.9f);
            bool client = _lanMode && role == MatchNetworkRole.Client;
            float panelW = Mathf.Min(720f, viewW - 48f);
            float panelH = Mathf.Min(client ? 520f : 430f, viewH - 36f);
            float x = (viewW - panelW) * 0.5f;
            float y = (viewH - panelH) * 0.5f;
            GUI.Box(new Rect(x, y, panelW, panelH), GUIContent.none);

            float pad = 28f;
            float w = panelW - pad * 2f;
            float cy = y + 22f;
            GUI.Label(new Rect(x + pad, cy, w, 46f), _flow.Title, _overlayTitle!);
            cy += 54f;

            string detail = string.IsNullOrWhiteSpace(_flow.Detail) ? _status : _flow.Detail;
            GUI.Label(new Rect(x + pad, cy, w, 60f), detail, _overlayBody!);
            cy += 66f;
            string hint = _flow.RecoveryHint;
            if (!string.IsNullOrWhiteSpace(hint))
            {
                GUI.Label(new Rect(x + pad, cy, w, 60f), hint, _overlayHint!);
                cy += 66f;
            }

            if (client)
            {
                GUI.Label(new Rect(x + pad, cy, w, 22f), "HOST IP / ADDRESS (editable)", _overlaySub!);
                cy += 28f;
                string edited = GUI.TextField(
                    new Rect(x + pad, cy, w, 46f),
                    _retryAddress ?? string.Empty,
                    64,
                    _overlayField!);
                if (!string.Equals(edited, _retryAddress, StringComparison.Ordinal))
                {
                    _retryAddress = edited;
                }
                cy += 56f;
            }

            float buttonY = y + panelH - 84f;
            float gap = 14f;
            bool canRetry = _flow.CanRetry && _lanMode;
            if (canRetry && client)
            {
                float buttonW = (w - gap) * 0.5f;
                if (DrawOverlayButton(new Rect(x + pad, buttonY, buttonW, 56f), "RETRY"))
                {
                    Retry();
                }
                if (DrawOverlayButton(new Rect(x + pad + buttonW + gap, buttonY, buttonW, 56f), "LEAVE TO LOBBY", primary: false))
                {
                    RequestLeaveMatch();
                }
            }
            else if (canRetry)
            {
                float buttonW = (w - gap) * 0.5f;
                if (DrawOverlayButton(new Rect(x + pad, buttonY, buttonW, 56f), "RETRY"))
                {
                    Retry();
                }
                if (DrawOverlayButton(new Rect(x + pad + buttonW + gap, buttonY, buttonW, 56f), "LEAVE TO LOBBY", primary: false))
                {
                    RequestLeaveMatch();
                }
            }
            else
            {
                if (DrawOverlayButton(new Rect(x + pad, buttonY, w, 56f), "LEAVE TO LOBBY", primary: false))
                {
                    RequestLeaveMatch();
                }
            }
        }

        private void DrawMatchOverOverlay(float viewW, float viewH)
        {
            DrawOverlayDim(viewW, viewH, 0.74f);
            float panelW = Mathf.Min(700f, viewW - 48f);
            float panelH = Mathf.Min(450f, viewH - 40f);
            float x = (viewW - panelW) * 0.5f;
            float y = (viewH - panelH) * 0.5f;
            GUI.Box(new Rect(x, y, panelW, panelH), GUIContent.none);

            float pad = 28f;
            float w = panelW - pad * 2f;
            float cy = y + 22f;
            GUI.Label(new Rect(x + pad, cy, w, 46f), "MATCH OVER", _overlayTitle!);
            cy += 58f;

            BuildMatchResultLines(out string scoreLine, out string winnerLine);
            GUI.Label(new Rect(x + pad, cy, w, 44f), scoreLine, _overlayScore!);
            cy += 48f;
            GUI.Label(new Rect(x + pad, cy, w, 34f), winnerLine, _overlaySub!);
            cy += 44f;

            string hint = role == MatchNetworkRole.Host
                ? "Start a fresh rematch for everyone connected to this lobby."
                : _rematchRequested
                    ? "Rematch requested. Waiting for the host to start a fresh match..."
                    : "Request a rematch from the host, or leave to the lobby.";
            GUI.Label(new Rect(x + pad, cy, w, 48f), hint, _overlayHint!);
            cy += 58f;
            GUI.Label(new Rect(x + pad, cy, w, 24f), _status, _overlayBody!);

            float buttonY = y + panelH - 86f;
            float gap = 14f;
            float buttonW = (w - gap) * 0.5f;
            string rematchLabel = role == MatchNetworkRole.Host
                ? "REMATCH"
                : _rematchRequested ? "WAITING FOR HOST..." : "REQUEST REMATCH";
            if (role == MatchNetworkRole.Host || !_rematchRequested)
            {
                if (DrawOverlayButton(new Rect(x + pad, buttonY, buttonW, 56f), rematchLabel))
                {
                    RequestRematch();
                }
            }
            else
            {
                DrawOverlayButton(new Rect(x + pad, buttonY, buttonW, 56f), rematchLabel, primary: false);
            }

            if (DrawOverlayButton(new Rect(x + pad + buttonW + gap, buttonY, buttonW, 56f), "LEAVE TO LOBBY", primary: false))
            {
                RequestLeaveMatch();
            }
        }

        private void BuildMatchResultLines(out string scoreLine, out string winnerLine)
        {
            MatchSnapshot? snapshot = _latestSnapshot;
            if (snapshot is null && _simulation is not null)
            {
                snapshot = SnapshotCapture.From(_simulation);
            }

            if (snapshot is null)
            {
                scoreLine = "NO RESULT";
                winnerLine = "MATCH OVER";
                return;
            }

            if (_ffaMode)
            {
                int topKills = 0;
                int topId = -1;
                for (int i = 0; i < snapshot.Combatants.Count; i++)
                {
                    CombatantSnapshot c = snapshot.Combatants[i];
                    if (c.Kills > topKills)
                    {
                        topKills = c.Kills;
                        topId = c.Id;
                    }
                }
                int localKills = snapshot.Find(_localCombatantId)?.Kills ?? 0;
                scoreLine = topId >= 0
                    ? $"YOU {localKills} KILLS   -   LEADER C{topId} {topKills} KILLS"
                    : $"YOU {localKills} KILLS";
                winnerLine = topKills <= 0
                    ? "DRAW"
                    : topId == _localCombatantId ? "YOU WIN" : $"PLAYER C{topId} WINS";
                return;
            }

            scoreLine = $"TEAM A {snapshot.TeamAScore}  -  {snapshot.TeamBScore} TEAM B";
            if (snapshot.TeamAScore > snapshot.TeamBScore) winnerLine = "TEAM A WINS";
            else if (snapshot.TeamBScore > snapshot.TeamAScore) winnerLine = "TEAM B WINS";
            else winnerLine = "DRAW";
        }

        private void DrawTouchHud(float viewW, float viewH)
        {
            string roleLabel = _lanMode
                ? (role == MatchNetworkRole.Host ? "LAN HOST" : "LAN CLIENT")
                : role.ToString().ToUpperInvariant();
            float panelW = Mathf.Min(380f, viewW - 24f);
            const float panelH = 148f;
            GUI.Box(new Rect(12f, 12f, panelW, panelH), GUIContent.none);
            GUI.Label(new Rect(24f, 18f, panelW - 24f, 26f),
                $"CHAOS DOOM  {roleLabel}", _label!);
            GUI.Label(new Rect(24f, 46f, panelW - 24f, 20f), _status, _hudSmall!);

            if (_lanMode)
            {
                string endpoint = role == MatchNetworkRole.Host
                    ? $"HOST  {_lanLocalAddress}:{_lanPort}"
                    : $"JOIN  {_lanHost}:{_lanPort}";
                GUI.Label(new Rect(24f, 68f, panelW - 24f, 20f), endpoint, _hudSmall!);
            }

            if (GUI.Button(new Rect(24f, 94f, panelW - 48f, 44f), "LEAVE MATCH"))
            {
                RequestLeaveMatch();
            }

            // Score + clock strip on the opposite top corner.
            float scoreW = Mathf.Max(180f, Mathf.Min(360f, viewW - panelW - 48f));
            float scoreX = viewW - 12f - scoreW;
            GUI.Box(new Rect(scoreX, 12f, scoreW, 58f), GUIContent.none);
            GUI.Label(new Rect(scoreX + 10f, 26f, scoreW - 20f, 30f),
                BuildScoreLine(_latestSnapshot), _hudScore!);

            string line1;
            string line2;
            bool hasPlayer = BuildLocalStatusLines(out line1, out line2);
            if (hasPlayer)
            {
                float hudW = ResolveTouchHudWidth(viewW);
                float hudX = viewW * 0.5f - hudW * 0.5f;
                var box = new Rect(hudX, viewH - 94f, hudW, 80f);
                GUI.Box(box, GUIContent.none);
                GUI.Label(new Rect(box.x + 10f, box.y + 12f, box.width - 20f, 26f),
                    line1, _hudStatus!);
                GUI.Label(new Rect(box.x + 10f, box.y + 42f, box.width - 20f, 24f),
                    line2, _hudSmall!);
            }
        }

        private string BuildScoreLine(MatchSnapshot? snapshot)
        {
            if (snapshot is null) return "Waiting for snapshot...";
            string clock = FormatClock(snapshot.RemainingSeconds);
            if (!_ffaMode)
            {
                return $"A {snapshot.TeamAScore} - {snapshot.TeamBScore} B   {clock}";
            }

            int bestKills = 0;
            int bestId = -1;
            for (int i = 0; i < snapshot.Combatants.Count; i++)
            {
                CombatantSnapshot c = snapshot.Combatants[i];
                if (c.Kills > bestKills)
                {
                    bestKills = c.Kills;
                    bestId = c.Id;
                }
            }

            int localKills = snapshot.Find(_localCombatantId)?.Kills ?? 0;
            return bestId >= 0
                ? $"FFA  You {localKills}  Leader C{bestId} {bestKills}   {clock}"
                : $"FFA  You {localKills}   {clock}";
        }

        private bool BuildLocalStatusLines(out string line1, out string line2)
        {
            line1 = string.Empty;
            line2 = string.Empty;

            if (role == MatchNetworkRole.Host && _simulation is not null)
            {
                CombatantState? player = _simulation.Find(_localCombatantId);
                if (player is null) return false;

                if (!player.IsAlive)
                {
                    line1 = player.RespawnRemaining > 0f
                        ? $"RESPAWNING IN {player.RespawnRemaining:0.0}s"
                        : "RESPAWNING";
                    line2 = $"{player.Name}   {player.Kills} kills";
                    return true;
                }

                line1 = $"HP {Mathf.CeilToInt(player.Health.CurrentHealth)}/{Mathf.CeilToInt(player.Health.MaxHealth)}" +
                        $"  SH {player.TotalShield:0}  FUEL {player.Jetpack.NormalizedFuel * 100f:0}%" +
                        $"  ULT {player.NormalizedUltimate * 100f:0}%";
                WeaponState active = player.Weapon;
                string slotTag = player.ActiveWeaponSlot == WeaponSlot.Sidearm ? "SIDEARM" : "PRIMARY";
                string state = player.IsSwapping
                    ? "RAISING"
                    : active.IsReloading
                        ? $"RELOAD {active.ReloadRemaining:0.0}s"
                        : active.Ammo == 0 ? "EMPTY" : "READY";
                line2 = $"{slotTag}  {active.DisplayName}  {active.Ammo}/{active.MagazineSize}  {state}";
                return true;
            }

            if (_latestSnapshot is not null && _localCombatantId >= 0)
            {
                CombatantSnapshot? player = _latestSnapshot.Find(_localCombatantId);
                if (player is null) return false;

                if (!player.IsAlive)
                {
                    line1 = player.RespawnRemaining > 0f
                        ? $"RESPAWNING IN {player.RespawnRemaining:0.0}s"
                        : "RESPAWNING";
                    line2 = $"C{player.Id}   {player.Kills} kills";
                    return true;
                }

                line1 = $"HP {player.Health:0}  SH {player.Shield:0}" +
                        $"  FUEL {player.JetpackNormalized * 100f:0}%" +
                        $"  ULT {player.UltimateNormalized * 100f:0}%";
                string slotTag = player.ActiveWeaponSlot == WeaponSlot.Sidearm ? "SIDEARM" : "PRIMARY";
                string state = player.SwapRemaining > 0f
                    ? "RAISING"
                    : player.IsReloading
                        ? $"RELOAD {player.ReloadRemaining:0.0}s"
                        : player.Ammo == 0 ? "EMPTY" : "READY";
                string weaponId = player.ActiveWeaponId.Replace("weapon.", string.Empty);
                line2 = $"{slotTag}  {weaponId}  AMMO {player.Ammo}  {state}";
                return true;
            }

            return false;
        }

        private static float ResolveTouchHudWidth(float viewW)
        {
            float target = Mathf.Clamp(viewW * 0.22f, 200f, 320f);
            // Mirror TouchControls.Layout so the centre-bottom column stays
            // between MELEE (left) and A1 (right) with breathing room.
            float meleeX = viewW >= 1400f ? 0.30f * viewW : 0.1375f * viewW + 250f;
            float ability1X = viewW >= 1400f ? 0.705f * viewW : viewW - 438f;
            float gap = (ability1X - 56f) - (meleeX + 54f);
            return Mathf.Max(160f, Mathf.Min(target, gap - 20f));
        }

        private void DrawDesktopHud()
        {
            float width = 460f;
            float leaveButtonY = _lanMode ? 266f : 244f;
            GUI.Box(new Rect(12f, 12f, width, leaveButtonY + 56f), GUIContent.none);
            string roleLabel = _lanMode
                ? (role == MatchNetworkRole.Host ? "LAN HOST" : "LAN CLIENT")
                : role.ToString().ToUpperInvariant();
            GUI.Label(new Rect(24f, 18f, width - 24f, 26f),
                $"CHAOS DOOM  {roleLabel}  {sessionName}", _label!);

            MatchSnapshot? snapshot = _latestSnapshot;

            if (snapshot is not null)
            {
                string scoreLine;
                if (_ffaMode)
                {
                    int bestKills = 0;
                    int bestId = -1;
                    for (int i = 0; i < snapshot.Combatants.Count; i++)
                    {
                        CombatantSnapshot c = snapshot.Combatants[i];
                        if (c.Kills > bestKills)
                        {
                            bestKills = c.Kills;
                            bestId = c.Id;
                        }
                    }

                    int localKills = snapshot.Find(_localCombatantId)?.Kills ?? 0;
                    scoreLine = bestId >= 0
                        ? $"FFA  You {localKills}  Leader C{bestId} {bestKills}   " +
                          $"Time {FormatClock(snapshot.RemainingSeconds)}"
                        : $"FFA  You {localKills}   " +
                          $"Time {FormatClock(snapshot.RemainingSeconds)}";
                }
                else
                {
                    scoreLine = $"A {snapshot.TeamAScore} - {snapshot.TeamBScore} B   " +
                                $"Time {FormatClock(snapshot.RemainingSeconds)}";
                }

                GUI.Label(new Rect(24f, 46f, width - 24f, 20f), scoreLine, _small!);
            }

            GUI.Label(new Rect(24f, 68f, width - 24f, 20f),
                $"Players {ConnectedPlayerCount}/{maxPlayers}   " +
                $"{(role == MatchNetworkRole.Client ? "LAN client" : "Host")}",
                _small!);

            string playerLine = "No local combatant";
            string weaponLine = "Weapon —";
            string combatLine = "Fist —  Heavy —  Slam —  Grenade —";
            if (role == MatchNetworkRole.Host && _simulation is not null)
            {
                CombatantState? player = _simulation.Find(_localCombatantId);
                if (player is not null)
                {
                    playerLine = $"{player.Name}  HP {player.Health.CurrentHealth:0}/{player.Health.MaxHealth:0}  " +
                                 $"SH {player.TotalShield:0}  Fuel {player.Jetpack.Fuel:0}  Ult {player.NormalizedUltimate * 100f:0}%";
                    WeaponState active = player.Weapon;
                    string slotTag = player.ActiveWeaponSlot == WeaponSlot.Sidearm ? "SIDEARM" : "PRIMARY";
                    string state = player.IsSwapping
                        ? "RAISING"
                        : active.IsReloading
                            ? $"RELOAD {active.ReloadRemaining:0.0}s"
                            : active.Ammo == 0 ? "EMPTY" : "READY";
                    string melee = player.MeleeCooldownRemaining > 0f
                        ? $"{player.MeleeCooldownRemaining:0.0}s"
                        : player.MeleeComboStep == 2 ? "COMBO 2" : "READY";
                    weaponLine = $"[{slotTag}] {active.DisplayName} {active.Ammo}/{active.MagazineSize} {state}  Fist {melee}";
                    string heavy = player.HeavyCooldownRemaining > 0f ? $"{player.HeavyCooldownRemaining:0.0}s" : "READY";
                    string slam = player.IsAirSlamming
                        ? "SLAMMING"
                        : player.AirSlamCooldownRemaining > 0f ? $"{player.AirSlamCooldownRemaining:0.0}s" : "READY";
                    string grenade = player.IsCookingGrenade
                        ? $"COOK {Mathf.Clamp01(player.GrenadeChargeSeconds / GrenadeRules.FullChargeSeconds) * 100f:0}%"
                        : player.Grenades <= 0
                            ? (player.GrenadeCooldownRemaining > 0f ? $"EMPTY {player.GrenadeCooldownRemaining:0.0}s" : "EMPTY")
                            : player.GrenadeCooldownRemaining > 0f
                                ? $"{player.GrenadeCooldownRemaining:0.0}s"
                                : "READY";
                    combatLine = $"Heavy {heavy}  Slam {slam}  {GrenadeRules.DisplayName(player.GrenadeKind)} x{player.Grenades} {grenade}";
                }
            }
            else if (_latestSnapshot is not null && _localCombatantId >= 0)
            {
                CombatantSnapshot? player = _latestSnapshot.Find(_localCombatantId);
                if (player is not null)
                {
                    playerLine = $"C{player.Id}  HP {player.Health:0}  SH {player.Shield:0}  " +
                                 $"Ammo {player.Ammo}  Ult {player.UltimateNormalized * 100f:0}%";
                    string slotTag = player.ActiveWeaponSlot == WeaponSlot.Sidearm ? "SIDEARM" : "PRIMARY";
                    string state = player.SwapRemaining > 0f
                        ? "RAISING"
                        : player.IsReloading
                            ? $"RELOAD {player.ReloadRemaining:0.0}s"
                            : player.Ammo == 0 ? "EMPTY" : "READY";
                    string weaponId = player.ActiveWeaponId.Replace("weapon.", string.Empty);
                    weaponLine = $"[{slotTag}] {weaponId} {player.Ammo} {state}  " +
                                 $"Fist {(player.MeleeCooldownRemaining > 0f ? $"{player.MeleeCooldownRemaining:0.0}s" : player.MeleeComboStep == 2 ? "COMBO 2" : "READY")}";
                    string heavy = player.HeavyCooldownRemaining > 0f ? $"{player.HeavyCooldownRemaining:0.0}s" : "READY";
                    string slam = player.IsAirSlamming
                        ? "SLAMMING"
                        : player.AirSlamCooldownRemaining > 0f ? $"{player.AirSlamCooldownRemaining:0.0}s" : "READY";
                    string grenade = player.IsCookingGrenade
                        ? $"COOK {Mathf.Clamp01(player.GrenadeChargeSeconds / GrenadeRules.FullChargeSeconds) * 100f:0}%"
                        : player.Grenades <= 0
                            ? (player.GrenadeCooldownRemaining > 0f ? $"EMPTY {player.GrenadeCooldownRemaining:0.0}s" : "EMPTY")
                            : player.GrenadeCooldownRemaining > 0f
                                ? $"{player.GrenadeCooldownRemaining:0.0}s"
                                : "READY";
                    combatLine = $"Heavy {heavy}  Slam {slam}  {GrenadeRules.DisplayName(player.GrenadeKind)} x{player.Grenades} {grenade}";
                }
            }

            GUI.Label(new Rect(24f, 112f, width - 24f, 20f), playerLine, _small!);
            GUI.Label(new Rect(24f, 134f, width - 24f, 20f), weaponLine, _small!);
            GUI.Label(new Rect(24f, 154f, width - 24f, 20f), combatLine, _small!);
            GUI.Label(new Rect(24f, 174f, width - 24f, 20f),
                "WASD move  Space jump  Shift jet  Mouse aim/fire  Q/E/F abilities", _small!);
            GUI.Label(new Rect(24f, 194f, width - 24f, 20f),
                "R reload  V melee (hold heavy)  G grenade  C air slam  Tab or 1/2 swap", _small!);
            GUI.Label(new Rect(24f, 216f, width - 24f, 20f), _status, _small!);
            if (_lanMode)
            {
                string endpoint = role == MatchNetworkRole.Host
                    ? $"Hotspot LAN host: {_lanLocalAddress}:{_lanPort}   Share this IP with clients"
                    : $"Hotspot LAN client: {_lanHost}:{_lanPort}";
                GUI.Label(new Rect(24f, 238f, width - 24f, 20f), endpoint, _small!);
            }

            if (GUI.Button(new Rect(24f, leaveButtonY, width - 48f, 44f), "LEAVE MATCH"))
            {
                RequestLeaveMatch();
            }
        }

        private void RequestLeaveMatch()
        {
            if (_lanMode &&
                _flow.State is NetworkSessionState.Failed or NetworkSessionState.Disconnected)
            {
                if (role == MatchNetworkRole.Client)
                {
                    string address = !string.IsNullOrWhiteSpace(_retryAddress)
                        ? _retryAddress
                        : _lanHost;
                    if (!string.IsNullOrWhiteSpace(address))
                    {
                        MatchLaunchSettings.SaveLanHost(address);
                    }
                }
                MatchLaunchSettings.SetLastLanFailure(_flow.Message);
            }

            MatchBootstrap? match = UnityEngine.Object.FindAnyObjectByType<MatchBootstrap>();
            if (match != null)
            {
                match.ExitToMenu();
                return;
            }

            Shutdown();
        }

        private void EnsureStyles()
        {
            if (_label is not null) return;

            _label = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.88f, 0.72f) }
            };

            _small = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = false,
                normal = { textColor = new Color(0.86f, 0.9f, 0.96f) }
            };

            _hudStatus = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                normal = { textColor = new Color(1f, 0.9f, 0.78f) }
            };

            _hudSmall = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                normal = { textColor = new Color(0.86f, 0.9f, 0.96f) }
            };

            _hudScore = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                normal = { textColor = new Color(1f, 0.88f, 0.72f) }
            };

            _overlayTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 32,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                normal = { textColor = new Color(1f, 0.88f, 0.72f) }
            };

            _overlaySub = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                normal = { textColor = new Color(0.58f, 0.9f, 0.96f) }
            };

            _overlayScore = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                normal = { textColor = new Color(1f, 0.66f, 0.28f) }
            };

            _overlayBody = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                normal = { textColor = new Color(0.9f, 0.93f, 0.98f) }
            };

            _overlayHint = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.82f, 0.5f) }
            };

            _overlayButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false
            };

            _overlayField = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 20,
                alignment = TextAnchor.MiddleLeft
            };

            _fpsLabel = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                normal = { textColor = new Color(1f, 0.9f, 0.78f) }
            };
        }

        public void OnConnectedToServer(NetworkRunner runner)
        {
            _flow.MarkConnected();
            _stateEnteredAt = Time.unscaledTime;
            _status = "connected to server";
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            _connected = false;
            _status = $"disconnected: {reason}";
            if (!_shutdownRequested && !_flow.IsTerminal)
            {
                _flow.Disconnect(NetworkSessionFailure.ConnectionLost, _status);
                _stateEnteredAt = Time.unscaledTime;
            }
        }

        public void OnConnectRequest(
            NetworkRunner runner,
            NetworkRunnerCallbackArgs.ConnectRequest request,
            byte[] token)
        {
        }

        public void OnConnectFailed(
            NetworkRunner runner,
            NetAddress remoteAddress,
            NetConnectFailedReason reason)
        {
            _status = $"connect failed: {reason}";
            if (!_shutdownRequested && !_flow.IsTerminal)
            {
                _flow.Fail(NetworkSessionFailure.ConnectionFailed, _status);
                _stateEnteredAt = Time.unscaledTime;
            }
        }

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
        }

        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input)
        {
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            _connected = false;
            _status = $"shutdown: {shutdownReason}";
            if (!_shutdownRequested && !_flow.IsTerminal)
            {
                _flow.Disconnect(NetworkSessionFailure.ConnectionLost, _status);
                _stateEnteredAt = Time.unscaledTime;
            }
        }

        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player)
        {
        }

        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player)
        {
        }

        public void OnReliableDataProgress(
            NetworkRunner runner,
            PlayerRef player,
            ReliableKey key,
            float progress)
        {
        }

        public void OnSceneLoadStart(NetworkRunner runner)
        {
        }

        public void OnSceneLoadDone(NetworkRunner runner)
        {
        }

        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
        {
        }

        public void OnCustomAuthenticationResponse(
            NetworkRunner runner,
            Dictionary<string, object> data)
        {
        }

        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken)
        {
        }

        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message)
        {
        }

        private static string FormatClock(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
