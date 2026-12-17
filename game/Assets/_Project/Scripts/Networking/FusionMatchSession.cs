#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Numerics;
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
    /// Fusion transport for the authoritative match. The host runs the same
    /// <see cref="MatchSimulation"/> as offline play and streams keyframe/delta
    /// snapshots over Fusion's reliable data channel. Clients send their intent
    /// as input packets, apply snapshots, and render the replicated state.
    ///
    /// Gameplay logic stays in <c>ChaosDoom.Core</c>; this class only owns the
    /// session, the per-player assignment, and the view sync. Client-side
    /// prediction and reconciliation are the next networking milestone.
    /// </summary>
    public sealed class FusionMatchSession : MonoBehaviour, INetworkRunnerCallbacks
    {
        private const int SnapshotRate = 20;
        private const int KeyframeEverySnapshots = SnapshotRate * 3;

        private static readonly ReliableKey SnapshotKey = ReliableKey.FromInts(100, 0, 0, 0);
        private static readonly ReliableKey InputKey = ReliableKey.FromInts(101, 0, 0, 0);

        [Header("Session")]
        public MatchNetworkRole role = MatchNetworkRole.Host;
        public string sessionName = "chaos-doom-dev";
        public int maxPlayers = 8;
        public int snapshotRate = SnapshotRate;

        [Header("Input")]
        public bool playerControlled = true;
        public float mouseSensitivity = 2.2f;

        [Header("Camera")]
        public float cameraDistance = 9f;
        public float cameraHeight = 5f;

        private NetworkRunner? _runner;
        private MatchSimulation? _simulation;
        private SnapshotBroadcaster? _broadcaster;
        private readonly SnapshotReceiver _receiver = new();

        private readonly Dictionary<int, GameObject> _views = new();
        private readonly Dictionary<int, GameObject> _zoneViews = new();
        private readonly Dictionary<PlayerRef, int> _playerCombatant = new();
        private readonly Dictionary<int, InputCommand> _remoteInputs = new();
        private readonly bool[] _slotUsed = new bool[MatchRoster.PlayerSlots];
        private readonly List<InputCommand> _inputs = new();

        private MatchSnapshot? _latestSnapshot;
        private bool _initialized;
        private bool _connected;
        private bool _dedicated;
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
        private int _rejectedInputs;
        private long _bytesSent;

        private Camera? _camera;
        private GUIStyle? _label;
        private GUIStyle? _small;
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
        public int RejectedInputs => _rejectedInputs;
        public long BytesSent => _bytesSent;
        public string Status => _status;

        public void Initialize(NetworkBootRequest request)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            if (_initialized) throw new InvalidOperationException("The session is already initialized.");

            _initialized = true;
            _seed = request.Seed;
            _dedicated = string.Equals(request.Config.Mode, "server", StringComparison.OrdinalIgnoreCase);
            role = ParseRole(request.Config.Mode);
            if (role == MatchNetworkRole.Offline) role = MatchNetworkRole.Host;

            sessionName = string.IsNullOrWhiteSpace(request.Config.SessionName)
                ? "chaos-doom-dev"
                : request.Config.SessionName;
            maxPlayers = Math.Clamp(request.Config.MaxPlayers, 2, MatchRoster.PlayerSlots);

            if (role == MatchNetworkRole.Host)
            {
                _simulation = MatchRoster.CreateSimulation(
                    _seed,
                    request.Heroes,
                    request.Weapons,
                    request.Abilities);
                _broadcaster = new SnapshotBroadcaster
                {
                    KeyframeInterval = Math.Max(1, KeyframeEverySnapshots)
                };
            }

            _status = $"starting {(_dedicated ? "server" : role.ToString().ToLowerInvariant())}...";
            _ = StartSessionAsync();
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

                if (!result.Ok)
                {
                    _status = $"Fusion {role} failed: {result.ShutdownReason}";
                    Debug.LogError($"Chaos Doom Fusion session failed: {_status}");
                    return;
                }

                _connected = true;
                if (role == MatchNetworkRole.Host
                    && !_dedicated
                    && !_playerCombatant.ContainsKey(_runner.LocalPlayer))
                {
                    OnPlayerJoined(_runner, _runner.LocalPlayer);
                }

                _status = $"{role} '{sessionName}' as {_runner.LocalPlayer}";
                Debug.Log($"Chaos Doom {(_dedicated ? "Server" : role.ToString())} session: {_status}");
            }
            catch (Exception exception)
            {
                _status = $"Fusion error: {exception.Message}";
                Debug.LogException(exception);
            }
        }

        private void Start()
        {
            _camera = Camera.main;
        }

        private void Update()
        {
            if (!_initialized) return;

            if (!_dedicated && Input.GetKeyDown(KeyCode.Escape))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (!_connected || _runner is null) return;

            float deltaTime = Mathf.Min(Time.deltaTime, 0.25f);

            if (role == MatchNetworkRole.Host)
            {
                // A dedicated server has no local view or combatant; it only
                // accepts remote input and advances the simulation.
                if (!_dedicated) UpdateAim();
                TickServer(deltaTime);
            }
            else
            {
                UpdateAim();
                SendClientInput(deltaTime);
            }

            if (!_dedicated)
            {
                SyncViews();
                UpdateCamera();
            }

            LogTelemetry();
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
                    $"[ChaosDoom] {(_dedicated ? "server" : "host")} tick {_simulation?.TickCount ?? 0} " +
                    $"snapshots {_snapshotsCaptured} packets {_snapshotPacketsSent} " +
                    $"players {_runner?.SessionInfo.PlayerCount ?? 0} tx {_bytesSent} B");
            }
            else
            {
                Debug.Log(
                    $"[ChaosDoom] client tick {_latestSnapshot?.Tick ?? 0} " +
                    $"keyframes {_receiver.KeyframesApplied} deltas {_receiver.DeltasApplied} " +
                    $"rejected {_receiver.RejectedPackets} rx {_receiver.BytesReceived} B");
            }
        }

        private void UpdateAim()
        {
            if (!playerControlled) return;

            float mouseX = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxisRaw("Mouse Y") * mouseSensitivity;
            _yaw = InputCommand.NormalizeYaw(_yaw + mouseX);
            _pitch = Mathf.Clamp(_pitch - mouseY, -80f, 80f);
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
                    _inputs.Add(SimpleBot.Decide(_simulation, combatant, _simulation.TickCount));
                }
            }

            _simulation.Tick(_inputs);
        }

        private void BroadcastSnapshot(bool forceKeyframe)
        {
            if (_simulation is null || _broadcaster is null || _runner is null) return;

            MatchSnapshot snapshot = SnapshotCapture.From(_simulation);
            _latestSnapshot = snapshot;
            _snapshotsCaptured++;

            foreach (KeyValuePair<PlayerRef, int> pair in _playerCombatant)
            {
                if (pair.Key == _runner.LocalPlayer) continue;
                if (!_broadcaster.HasPlayer(pair.Key.PlayerId)) continue;
                if (!_runner.IsRunning) return;

                byte[] packet = _broadcaster.Build(
                    pair.Key.PlayerId,
                    snapshot,
                    forceKeyframe);
                _runner.SendReliableDataToPlayer(pair.Key, SnapshotKey, packet);
                _snapshotPacketsSent++;
                _bytesSent += packet.Length;
            }
        }

        private void SendKeyframe(PlayerRef player)
        {
            if (_simulation is null || _broadcaster is null || _runner is null) return;
            if (!_broadcaster.HasPlayer(player.PlayerId) || !_runner.IsRunning) return;

            byte[] packet = _broadcaster.Build(
                player.PlayerId,
                SnapshotCapture.From(_simulation),
                forceKeyframe: true);
            _runner.SendReliableDataToPlayer(player, SnapshotKey, packet);
            _snapshotPacketsSent++;
            _bytesSent += packet.Length;
        }

        private void SendClientInput(float deltaTime)
        {
            if (_runner is null || _localCombatantId < 0) return;

            _clientAccumulator += deltaTime;
            int steps = 0;
            while (_clientAccumulator >= MatchSimulation.TickSeconds && steps < 5)
            {
                InputCommand input = ReadLocalInput(_localCombatantId);
                byte[] packet = MatchProtocol.EncodeInput(input);
                _runner.SendReliableDataToServer(InputKey, packet);
                _inputPacketsSent++;
                _bytesSent += packet.Length;
                _clientAccumulator -= MatchSimulation.TickSeconds;
                steps++;
            }

            if (_receiver.NeedsKeyframe && Time.unscaledTime - _lastKeyframeRequest > 1f)
            {
                _lastKeyframeRequest = Time.unscaledTime;
                _runner.SendReliableDataToServer(InputKey, MatchProtocol.EncodeKeyframeRequest());
            }
        }

        private InputCommand ReadLocalInput(int combatantId)
        {
            return new InputCommand(
                combatantId,
                Input.GetAxisRaw("Horizontal"),
                Input.GetAxisRaw("Vertical"),
                _yaw,
                _pitch,
                jump: Input.GetKey(KeyCode.Space),
                jetpack: Input.GetKey(KeyCode.LeftShift),
                fire: Input.GetMouseButton(0),
                reload: Input.GetKey(KeyCode.R),
                ability1: Input.GetKey(KeyCode.Q),
                ability2: Input.GetKey(KeyCode.E),
                ultimate: Input.GetKey(KeyCode.F));
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (role != MatchNetworkRole.Host || _simulation is null || _broadcaster is null) return;
            if (_playerCombatant.ContainsKey(player)) return;

            int slot = FindFreeSlot();
            if (slot < 0)
            {
                _status = $"session full: {player} could not be assigned";
                return;
            }

            int combatantId = MatchRoster.CombatantIdForSlot(slot);
            _slotUsed[slot] = true;
            _playerCombatant[player] = combatantId;

            if (player == runner.LocalPlayer)
            {
                _localCombatantId = combatantId;
                _status = $"hosting as combatant {combatantId}";
                return;
            }

            _broadcaster.AddPlayer(player.PlayerId);
            byte[] welcome = MatchProtocol.EncodeWelcome(combatantId, _simulation.TickCount);
            runner.SendReliableDataToPlayer(player, SnapshotKey, welcome);
            _bytesSent += welcome.Length;
            SendKeyframe(player);
            _status = $"{player} joined as combatant {combatantId}";
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (!_playerCombatant.TryGetValue(player, out int combatantId)) return;

            _playerCombatant.Remove(player);
            _remoteInputs.Remove(combatantId);
            _broadcaster?.RemovePlayer(player.PlayerId);

            try
            {
                _slotUsed[MatchRoster.SlotForCombatantId(combatantId)] = false;
            }
            catch (ArgumentOutOfRangeException)
            {
                // A malformed assignment should not break the match loop.
            }

            _status = $"{player} left; bot takes combatant {combatantId}";
        }

        public void OnReliableDataReceived(
            NetworkRunner runner,
            PlayerRef player,
            ReliableKey key,
            ReadOnlySpan<byte> data)
        {
            byte[] packet = data.ToArray();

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
            if (!_playerCombatant.TryGetValue(player, out int assignedId)) return;

            if (kind == MatchMessageKind.Input)
            {
                InputCommand input = MatchProtocol.ReadInput(packet);
                if (input.CombatantId != assignedId)
                {
                    _rejectedInputs++;
                    return;
                }

                _remoteInputs[assignedId] = input;
                return;
            }

            if (kind == MatchMessageKind.KeyframeRequest)
            {
                SendKeyframe(player);
            }
        }

        private void HandleClientPacket(MatchMessageKind kind, byte[] packet)
        {
            if (kind == MatchMessageKind.Welcome)
            {
                WelcomeMessage welcome = MatchProtocol.ReadWelcome(packet);
                _localCombatantId = welcome.CombatantId;
                _status = $"joined as combatant {welcome.CombatantId}";
                _lastKeyframeRequest = Time.unscaledTime;
                return;
            }

            if (kind is MatchMessageKind.Keyframe or MatchMessageKind.Delta)
            {
                SnapshotApplyResult result = _receiver.Apply(packet);
                _latestSnapshot = _receiver.Current;
                if (result == SnapshotApplyResult.Applied)
                {
                    _status = $"snapshot tick {_receiver.Current?.Tick ?? 0}";
                }
                else if (result != SnapshotApplyResult.Stale)
                {
                    _status = $"snapshot {result.ToString().ToLowerInvariant()}; requesting keyframe";
                }
            }
        }

        private int FindFreeSlot()
        {
            for (int slot = 0; slot < _slotUsed.Length; slot++)
            {
                if (!_slotUsed[slot]) return slot;
            }

            return -1;
        }

        private static MatchNetworkRole ParseRole(string? value)
        {
            return value?.Trim().ToLowerInvariant() switch
            {
                "host" or "server" or "dedicated" => MatchNetworkRole.Host,
                "client" => MatchNetworkRole.Client,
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
                        combatant.IsAlive);
                }

                for (int i = 0; i < _simulation.Zones.Count; i++)
                {
                    ZoneState zone = _simulation.Zones[i];
                    SyncZoneView(zone.Id, zone.Team, zone.Center, zone.Radius);
                }

                return;
            }

            if (_latestSnapshot is null) return;

            HashSet<int> zoneIds = new();
            for (int i = 0; i < _latestSnapshot.Combatants.Count; i++)
            {
                CombatantSnapshot combatant = _latestSnapshot.Combatants[i];
                SyncCombatantView(
                    combatant.Id,
                    combatant.Team,
                    combatant.Position.X,
                    combatant.Position.Y,
                    combatant.Position.Z,
                    combatant.YawDegrees,
                    combatant.IsAlive);
            }

            for (int i = 0; i < _latestSnapshot.Zones.Count; i++)
            {
                ZoneSnapshot zone = _latestSnapshot.Zones[i];
                SyncZoneView(zone.Id, zone.Team, zone.Center, zone.Radius);
                zoneIds.Add(zone.Id);
            }

            RemoveMissingZones(zoneIds);
        }

        private void SyncCombatantView(
            int id,
            int team,
            float x,
            float y,
            float z,
            float yawDegrees,
            bool alive)
        {
            if (!_views.TryGetValue(id, out GameObject view) || view is null)
            {
                view = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                view.name = $"Combatant {id}";
                view.transform.SetParent(transform);
                view.transform.localScale = new Vector3(0.75f, 0.9f, 0.75f);

                Collider collider = view.GetComponent<Collider>();
                if (collider is not null) Destroy(collider);

                Color color = team == 0
                    ? new Color(1f, 0.45f, 0.15f)
                    : new Color(0.15f, 0.8f, 0.9f);
                if (id == _localCombatantId) color = Color.Lerp(color, Color.white, 0.35f);
                ApplyColor(view, color);
                _views[id] = view;
            }

            if (view.activeSelf != alive) view.SetActive(alive);
            if (!alive) return;

            view.transform.position = new Vector3(x, y + 0.9f, z);
            view.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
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

                Color color = team == 0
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
                    x = player.Position.X;
                    y = player.Position.Y;
                    z = player.Position.Z;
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

            float width = 420f;
            GUI.Box(new Rect(12f, 12f, width, 168f), GUIContent.none);
            GUI.Label(new Rect(24f, 18f, width - 24f, 26f),
                $"CHAOS DOOM  {role.ToString().ToUpperInvariant()}  {sessionName}", _label!);

            MatchSnapshot? snapshot = _latestSnapshot;

            if (snapshot is not null)
            {
                GUI.Label(new Rect(24f, 46f, width - 24f, 20f),
                    $"A {snapshot.TeamAScore} - {snapshot.TeamBScore} B   " +
                    $"Time {FormatClock(snapshot.RemainingSeconds)}   Tick {snapshot.Tick:N0}",
                    _small!);
            }

            GUI.Label(new Rect(24f, 68f, width - 24f, 20f),
                $"Players {(_runner?.SessionInfo.PlayerCount ?? 0)}/{maxPlayers}   " +
                $"Combatant {_localCombatantId}   {(role == MatchNetworkRole.Client ? "snapshot client" : "authoritative host")}",
                _small!);

            if (role == MatchNetworkRole.Client)
            {
                GUI.Label(new Rect(24f, 90f, width - 24f, 20f),
                    $"Snapshots {_receiver.KeyframesApplied}K/{_receiver.DeltasApplied}D   " +
                    $"RX {_receiver.BytesReceived:N0} B   Rejected {_receiver.RejectedPackets}",
                    _small!);
            }
            else
            {
                GUI.Label(new Rect(24f, 90f, width - 24f, 20f),
                    $"Snapshots {_snapshotsCaptured:N0}   Packets {_snapshotPacketsSent:N0}   " +
                    $"TX {_bytesSent:N0} B",
                    _small!);
            }

            string playerLine = "No local combatant";
            if (role == MatchNetworkRole.Host && _simulation is not null)
            {
                CombatantState? player = _simulation.Find(_localCombatantId);
                if (player is not null)
                {
                    playerLine = $"{player.Name}  HP {player.Health.CurrentHealth:0}/{player.Health.MaxHealth:0}  " +
                                 $"SH {player.TotalShield:0}  Fuel {player.Jetpack.Fuel:0}  Ult {player.NormalizedUltimate * 100f:0}%";
                }
            }
            else if (_latestSnapshot is not null && _localCombatantId >= 0)
            {
                CombatantSnapshot? player = _latestSnapshot.Find(_localCombatantId);
                if (player is not null)
                {
                    playerLine = $"C{player.Id}  HP {player.Health:0}  SH {player.Shield:0}  " +
                                 $"Ammo {player.Ammo}  Ult {player.UltimateNormalized * 100f:0}%";
                }
            }

            GUI.Label(new Rect(24f, 112f, width - 24f, 20f), playerLine, _small!);
            GUI.Label(new Rect(24f, 134f, width - 24f, 20f),
                "WASD move  Space jump  Shift jet  Mouse fire  Q/E/F abilities  R reload", _small!);
            GUI.Label(new Rect(24f, 154f, width - 24f, 20f), _status, _small!);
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
                normal = { textColor = new Color(0.86f, 0.9f, 0.96f) }
            };
        }

        public void OnConnectedToServer(NetworkRunner runner)
        {
            _status = "connected to server";
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            _connected = false;
            _status = $"disconnected: {reason}";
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
