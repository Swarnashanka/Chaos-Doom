using System;
using System.Collections;
using System.Collections.Generic;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Minimal playable bootstrap: loads the JSON catalogs, builds a 4v4 TDM in
    /// the authoritative <see cref="MatchSimulation"/>, ticks it at a fixed 30 Hz,
    /// and renders capsules for the combatants. The first hero on team A is
    /// player-controlled; everyone else is driven by the shared
    /// <see cref="SimpleBot"/>.
    ///
    /// This exists so the project is playable from an empty scene without any
    /// authored assets. A real level will replace the primitive views and camera
    /// while keeping the same simulation and input loop.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class MatchBootstrap : MonoBehaviour
    {
        [Header("Match")]
        public int seed = 20261208;
        [Range(0.1f, 3f)] public float timeScale = 1f;
        public bool playerControlled = true;
        public bool lockCursor = true;

        [Header("Camera")]
        public float mouseSensitivity = 2.2f;
        public float cameraDistance = 9f;
        public float cameraHeight = 5f;

        private MatchSimulation _simulation;
        private HeroCatalogData _heroes;
        private WeaponCatalogData _weapons;
        private AbilityCatalogData _abilities;
        private string _loadError;
        private bool _ready;
        private bool _networkSessionActive;

        private readonly Dictionary<int, GameObject> _views = new();
        private readonly List<InputCommand> _inputs = new();

        private int _playerId;
        private float _yaw = 90f;
        private float _pitch;
        private float _accumulator;
        private Camera _camera;
        private GUIStyle _label;
        private GUIStyle _small;

        public MatchSimulation Simulation => _simulation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindAnyObjectByType<MatchBootstrap>() is not null) return;

            var root = new GameObject("Chaos Doom Match");
            root.AddComponent<MatchBootstrap>();
        }

        private void Awake()
        {
            BuildWorld();
            StartCoroutine(Boot());
        }

        /// <summary>
        /// Prepares catalog access (a no-op except on Android/WebGL, where
        /// StreamingAssets is archived), then loads the content and starts the match.
        /// </summary>
        private IEnumerator Boot()
        {
            yield return ContentCatalog.Prepare(message => _loadError = message);

            if (_loadError is not null)
            {
                Debug.LogError($"Chaos Doom could not prepare content: {_loadError}");
                yield break;
            }

            try
            {
                _heroes = ContentCatalog.LoadHeroes();
                _weapons = ContentCatalog.LoadWeapons();
                _abilities = ContentCatalog.LoadAbilities();
            }
            catch (Exception exception)
            {
                _loadError = exception.Message;
                Debug.LogException(exception);
                yield break;
            }

            if (TryStartNetworkedMatch())
            {
                _ready = true;
                PlayFabSession.LoginInBackground();
                yield break;
            }

            StartMatch(seed);
            _ready = true;

            // Backend login is non-blocking: the match is already playable if
            // PlayFab is unreachable or the device is offline.
            PlayFabSession.LoginInBackground();
        }

        /// <summary>
        /// Starts the Fusion session when <c>network.json</c> or a command-line
        /// switch selects host, server, or client mode. Returns false to run the
        /// offline match, including when the netcode assembly is not present.
        /// </summary>
        private bool TryStartNetworkedMatch()
        {
            NetworkConfigData network;
            try
            {
                network = ContentCatalog.LoadNetwork();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not read network.json; using offline play. {exception.Message}");
                return false;
            }

            string? overrideMode = CommandLineOptions.Value("-chaosMode");
            if (CommandLineOptions.Has("-chaosHost")) overrideMode = "host";
            else if (CommandLineOptions.Has("-chaosClient")) overrideMode = "client";
            else if (CommandLineOptions.Has("-chaosServer")) overrideMode = "server";

            string mode = network.ResolveMode(overrideMode);

            // The adapter reads the resolved mode from the config, so a command
            // line override has to be written back before the request is built.
            network.Mode = mode;
            if (mode == "offline") return false;

            if (CommandLineOptions.Value("-chaosSession") is { Length: > 0 } session)
            {
                network.SessionName = session;
            }

            if (int.TryParse(CommandLineOptions.Value("-chaosSeed"), out int seedOverride))
            {
                seed = seedOverride;
            }

            if (NetworkBoot.StartNetworked is null)
            {
                Debug.LogWarning(
                    "A networked mode was requested but the Fusion adapter is not loaded; " +
                    "starting an offline match instead.");
                return false;
            }

            var request = new NetworkBootRequest
            {
                Config = network,
                Heroes = _heroes,
                Weapons = _weapons,
                Abilities = _abilities,
                Seed = seed
            };

            if (!NetworkBoot.StartNetworked(request))
            {
                Debug.LogWarning("The Fusion adapter declined to start; falling back to offline play.");
                return false;
            }

            _networkSessionActive = true;
            return true;
        }

        private void Start()
        {
            if (lockCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (lockCursor && Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (!_ready || _simulation is null) return;

            if (_simulation.IsOver)
            {
                if (Input.GetKeyDown(KeyCode.Return)) StartMatch(seed + 1);
                return;
            }

            _accumulator += Mathf.Min(Time.deltaTime, 0.25f) * timeScale;

            int steps = 0;
            while (_accumulator >= MatchSimulation.TickSeconds && steps < 5)
            {
                TickOnce();
                _accumulator -= MatchSimulation.TickSeconds;
                steps++;

                if (_simulation.IsOver) break;
            }

            SyncViews();
            UpdateCamera();
        }

        private void StartMatch(int newSeed)
        {
            seed = newSeed;
            _simulation = MatchRoster.CreateSimulation(seed, _heroes, _weapons, _abilities);

            _playerId = MatchRoster.CombatantIdForSlot(0);
            _yaw = 90f;
            _pitch = 0f;
            _accumulator = 0f;

            RebuildViews();
        }

        private void TickOnce()
        {
            _inputs.Clear();

            for (int i = 0; i < _simulation.Combatants.Count; i++)
            {
                CombatantState combatant = _simulation.Combatants[i];
                if (playerControlled && combatant.Id == _playerId && combatant.IsAlive)
                {
                    _inputs.Add(ReadPlayerInput(combatant));
                }
                else
                {
                    _inputs.Add(SimpleBot.Decide(_simulation, combatant, _simulation.TickCount));
                }
            }

            _simulation.Tick(_inputs);
        }

        private InputCommand ReadPlayerInput(CombatantState player)
        {
            float mouseX = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxisRaw("Mouse Y") * mouseSensitivity;
            _yaw = InputCommand.NormalizeYaw(_yaw + mouseX);
            _pitch = Mathf.Clamp(_pitch - mouseY, -80f, 80f);

            float moveX = Input.GetAxisRaw("Horizontal");
            float moveZ = Input.GetAxisRaw("Vertical");

            return new InputCommand(
                player.Id,
                moveX,
                moveZ,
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

        private void UpdateCamera()
        {
            if (_camera is null) return;

            CombatantState player = _simulation.Find(_playerId);
            if (player is null)
            {
                _camera.transform.position = new Vector3(0f, 24f, -30f);
                _camera.transform.LookAt(Vector3.zero);
                return;
            }

            float yawRadians = _yaw * Mathf.Deg2Rad;
            var forward = new Vector3(Mathf.Sin(yawRadians), 0f, Mathf.Cos(yawRadians));
            Vector3 focus = new(player.Position.X, player.Position.Y + 1.3f, player.Position.Z);
            Vector3 desired = focus - forward * cameraDistance + Vector3.up * cameraHeight;

            _camera.transform.position = Vector3.Lerp(
                _camera.transform.position,
                desired,
                1f - Mathf.Exp(-12f * Time.deltaTime));
            _camera.transform.rotation = Quaternion.LookRotation(focus - _camera.transform.position);
        }

        private void BuildWorld()
        {
            _camera = Camera.main;
            if (_camera is null)
            {
                var cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                _camera = cameraObject.AddComponent<Camera>();
            }

            _camera.fieldOfView = 65f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 250f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.03f, 0.035f, 0.05f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Riftyard Floor";
            ground.transform.SetParent(transform);
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            ApplyColor(ground, new Color(0.10f, 0.11f, 0.14f));

            var sun = new GameObject("Sun");
            sun.transform.SetParent(transform);
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.93f, 0.82f);

            RenderSettings.ambientLight = new Color(0.24f, 0.27f, 0.34f);
        }

        private void RebuildViews()
        {
            foreach (GameObject view in _views.Values)
            {
                if (view is not null) Destroy(view);
            }

            _views.Clear();

            for (int i = 0; i < _simulation.Combatants.Count; i++)
            {
                CombatantState combatant = _simulation.Combatants[i];
                GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                capsule.name = $"{combatant.Name} [{combatant.Team}]";
                capsule.transform.SetParent(transform);
                capsule.transform.localScale = new Vector3(0.75f, 0.9f, 0.75f);

                Collider collider = capsule.GetComponent<Collider>();
                if (collider is not null) Destroy(collider);

                Color teamColor = combatant.Team == TdmMatch.TeamA
                    ? new Color(1f, 0.45f, 0.15f)
                    : new Color(0.15f, 0.8f, 0.9f);

                if (combatant.Id == _playerId) teamColor = Color.Lerp(teamColor, Color.white, 0.35f);
                ApplyColor(capsule, teamColor);

                _views[combatant.Id] = capsule;
            }

            SyncViews();
        }

        private void SyncViews()
        {
            for (int i = 0; i < _simulation.Combatants.Count; i++)
            {
                CombatantState combatant = _simulation.Combatants[i];
                if (!_views.TryGetValue(combatant.Id, out GameObject view) || view is null) continue;

                bool visible = combatant.IsAlive;
                if (view.activeSelf != visible) view.SetActive(visible);
                if (!visible) continue;

                view.transform.position = new Vector3(
                    combatant.Position.X,
                    combatant.Position.Y + 0.9f,
                    combatant.Position.Z);

                if (combatant.Velocity.SqrMagnitude > 0.01f)
                {
                    view.transform.rotation = Quaternion.LookRotation(new Vector3(
                        combatant.Velocity.X,
                        0f,
                        combatant.Velocity.Z));
                }
            }
        }

        private static void ApplyColor(GameObject target, Color color)
        {
            Renderer renderer = target.GetComponent<Renderer>();
            if (renderer is null) return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Unlit/Color")
                            ?? Shader.Find("Sprites/Default");

            var material = new Material(shader) { color = color };
            renderer.material = material;
        }

        private void OnGUI()
        {
            if (_networkSessionActive) return;
            EnsureStyles();

            if (!_ready || _simulation is null)
            {
                GUI.Box(new Rect(12f, 12f, 460f, 60f), GUIContent.none);
                GUI.Label(new Rect(24f, 24f, 440f, 36f),
                    _loadError is null ? "Loading Chaos Doom content..." : $"Content error: {_loadError}",
                    _small);
                return;
            }

            float width = 360f;
            GUI.Box(new Rect(12f, 12f, width, 146f), GUIContent.none);

            GUI.Label(new Rect(24f, 18f, width - 24f, 28f),
                $"CHAOS DOOM   A {_simulation.Match.TeamAScore} - {_simulation.Match.TeamBScore} B",
                _label);

            GUI.Label(new Rect(24f, 48f, width - 24f, 20f),
                $"Time {FormatClock(_simulation.Match.RemainingSeconds)}   Tick {_simulation.TickCount:N0}   Seed {seed}",
                _small);

            CombatantState player = _simulation.Find(_playerId);
            if (player is not null)
            {
                GUI.Label(new Rect(24f, 70f, width - 24f, 20f),
                    $"{player.Name}  HP {player.Health.CurrentHealth:0}/{player.Health.MaxHealth:0}  " +
                    $"SH {player.TotalShield:0}  Fuel {player.Jetpack.Fuel:0}  Ult {player.NormalizedUltimate * 100f:0}%",
                    _small);

                GUI.Label(new Rect(24f, 92f, width - 24f, 20f),
                    $"A1 {Cooldown(player, AbilitySlot.Ability1)}  " +
                    $"A2 {Cooldown(player, AbilitySlot.Ability2)}  " +
                    $"ULT {Cooldown(player, AbilitySlot.Ultimate)}",
                    _small);
            }

            GUI.Label(new Rect(24f, 112f, width - 24f, 20f),
                "WASD move  Space jump  Shift jet  Mouse aim/fire  Q/E/F abilities  R reload",
                _small);

            GUI.Label(new Rect(24f, 132f, width - 24f, 20f), PlayFabSession.Status, _small);

            if (_simulation.IsOver)
            {
                string result = _simulation.Match.WinningTeam switch
                {
                    TdmMatch.TeamA => "TEAM A WINS",
                    TdmMatch.TeamB => "TEAM B WINS",
                    _ => "DRAW"
                };

                GUI.Box(new Rect(Screen.width * 0.5f - 180f, Screen.height * 0.5f - 55f, 360f, 110f),
                    GUIContent.none);
                GUI.Label(new Rect(Screen.width * 0.5f - 170f, Screen.height * 0.5f - 42f, 340f, 32f),
                    result, _label);
                GUI.Label(new Rect(Screen.width * 0.5f - 170f, Screen.height * 0.5f, 340f, 24f),
                    "Press Enter for a rematch", _small);
            }

            DrawScoreboard();
        }

        private void DrawScoreboard()
        {
            const float width = 330f;
            float x = Screen.width - width - 12f;
            float y = 12f;
            float lineHeight = 19f;

            GUI.Box(new Rect(x, y, width, 32f + lineHeight * (_simulation.Combatants.Count + 1)), GUIContent.none);
            GUI.Label(new Rect(x + 10f, y + 6f, width - 20f, 22f), "SCOREBOARD  K / D / DMG", _small);

            y += 30f;
            for (int i = 0; i < _simulation.Combatants.Count; i++)
            {
                CombatantState c = _simulation.Combatants[i];
                string team = c.Team == TdmMatch.TeamA ? "A" : "B";
                GUI.Label(new Rect(x + 10f, y, width - 20f, lineHeight),
                    $"{team}  {c.Name,-8}  {c.Kills,2} / {c.Deaths,2} / {c.DamageDealt,5:0}",
                    _small);
                y += lineHeight;
            }
        }

        private static string Cooldown(CombatantState combatant, AbilitySlot slot)
        {
            AbilityState state = combatant.Abilities.Get(slot);
            if (state is null) return "--";
            if (state.IsReady) return "READY";
            return $"{state.Cooldown.RechargeRemaining:0.0}s";
        }

        private void EnsureStyles()
        {
            if (_label is not null) return;

            _label = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.88f, 0.72f) }
            };

            _small = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                normal = { textColor = new Color(0.86f, 0.9f, 0.96f) }
            };
        }

        private static string FormatClock(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{total / 60}:{total % 60:00}";
        }
    }
}


