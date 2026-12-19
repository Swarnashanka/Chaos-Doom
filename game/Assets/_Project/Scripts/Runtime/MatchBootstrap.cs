#nullable enable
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
    /// Desktop players use WASD + mouse; phones and tablets get the on-screen
    /// <see cref="TouchControls"/> (left stick, drag to aim, button cluster).
    /// The HUD is laid out in 720-unit logical space so it is the same size on
    /// a phone and a desktop monitor.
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

        private MatchSimulation _simulation = null!;
        private HeroCatalogData _heroes = null!;
        private WeaponCatalogData _weapons = null!;
        private AbilityCatalogData _abilities = null!;
        private string? _loadError;
        private bool _ready;
        private bool _networkSessionActive;

        private readonly Dictionary<int, GameObject> _views = new();
        private readonly Dictionary<int, CombatantHuman> _humans = new();
        private readonly List<InputCommand> _inputs = new();
        private GameObject? _humanPrefab;
        private bool _humanPrefabChecked;

        private int _playerId;
        private float _yaw = 90f;
        private float _pitch;
        private float _accumulator;
        private bool _cameraSnapped;
        private Camera _camera = null!;
        private TouchControls _touch = null!;
        private GUIStyle? _label;
        private GUIStyle? _small;
        private GUIStyle? _centerLabel;
        private GUIStyle? _centerSmall;
        private GUIStyle? _bannerStyle;

        private const float GridCellSize = 0.5f;
        private const float ArenaMinX = -31f;
        private const float ArenaMinZ = -22f;
        private const float ArenaWidth = 62f;
        private const float ArenaDepth = 44f;

        private WorldGrid? _worldGrid;

        // Presses are latched in Update and only cleared when a simulation tick
        // actually consumes them, so a 60 Hz display never drops a tap between
        // two 30 Hz ticks.
        private bool _pendingReload;
        private bool _pendingAbility1;
        private bool _pendingAbility2;
        private bool _pendingUltimate;

        private string _bannerText = string.Empty;
        private float _bannerRemaining;
        private Color _bannerColor = Color.white;
        private float _hitMarkerRemaining;
        private bool _hitMarkerKill;
        private readonly List<CastFlash> _castFlashes = new();
        private Texture2D? _ringTexture;

        private struct CastFlash
        {
            public Vec3 Position;
            public float Radius;
            public float Age;
            public float Duration;
            public Color Color;

            public CastFlash(Vec3 position, float radius, float age, float duration, Color color)
            {
                Position = position;
                Radius = radius;
                Age = age;
                Duration = duration;
                Color = color;
            }
        }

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
            Input.multiTouchEnabled = true;
            Application.targetFrameRate = 60;
            _touch = new TouchControls();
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
            if (lockCursor && !TouchMode)
            {
                SetCursorLocked(true);
            }
        }

        private void SetCursorLocked(bool locked)
        {
#if !UNITY_WEBGL
            if (!lockCursor) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
#endif
        }

        private bool TouchMode => _touch is not null && _touch.UiVisible;

        private void Update()
        {
            _touch.Update();
            TickFeedback(Time.deltaTime);

            if (!TouchMode)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    SetCursorLocked(false);
                }
                else if (lockCursor && Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
                {
                    SetCursorLocked(true);
                }
            }

            if (!_ready || _simulation is null) return;

            bool over = _simulation.IsOver;
            _touch.ShowRematch = over && _touch.UiVisible;

            if (over)
            {
                if (Input.GetKeyDown(KeyCode.Return) || _touch.ConsumeRematch())
                {
                    StartMatch(seed + 1);
                }
                return;
            }

            UpdateAim();

            CombatantState player = _simulation.Find(_playerId);
            if (player is not null && !player.IsAlive)
            {
                _touch.DiscardPresses();
                ClearPendingPresses();
            }
            else
            {
                LatchPresses();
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

        private void UpdateAim()
        {
            if (TouchMode)
            {
                _touch.ConsumeLook(out float lookYaw, out float lookPitch);
                _yaw = InputCommand.NormalizeYaw(_yaw + lookYaw);
                _pitch = Mathf.Clamp(_pitch + lookPitch, -80f, 80f);
                return;
            }

            float mouseX = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxisRaw("Mouse Y") * mouseSensitivity;
            _yaw = InputCommand.NormalizeYaw(_yaw + mouseX);
            _pitch = Mathf.Clamp(_pitch + mouseY, -80f, 80f);
        }

        private void StartMatch(int newSeed)
        {
            seed = newSeed;
            _simulation = MatchRoster.CreateSimulation(seed, _heroes, _weapons, _abilities);
            if (_worldGrid is not null) _simulation.World = _worldGrid;

            _simulation.AbilityCast += OnAbilityCast;
            _simulation.AbilityCastFailed += OnAbilityCastFailed;
            _simulation.Damaged += OnDamaged;

            _playerId = MatchRoster.CombatantIdForSlot(0);
            _yaw = 90f;
            _pitch = 0f;
            _accumulator = 0f;
            _cameraSnapped = false;
            _touch.ShowRematch = false;

            _bannerText = string.Empty;
            _bannerRemaining = 0f;
            _hitMarkerRemaining = 0f;
            _castFlashes.Clear();
            ClearPendingPresses();
            _touch.DiscardPresses();

            RebuildViews();
        }

        private void LatchPresses()
        {
            // Single | so both the keyboard key and a queued touch tap are
            // drained in the same frame.
            _pendingReload |= Input.GetKeyDown(KeyCode.R) | _touch.ConsumeReload();
            _pendingAbility1 |= Input.GetKeyDown(KeyCode.Q) | _touch.ConsumeAbility1();
            _pendingAbility2 |= Input.GetKeyDown(KeyCode.E) | _touch.ConsumeAbility2();
            _pendingUltimate |= Input.GetKeyDown(KeyCode.F) | _touch.ConsumeUltimate();
        }

        private void ClearPendingPresses()
        {
            _pendingReload = false;
            _pendingAbility1 = false;
            _pendingAbility2 = false;
            _pendingUltimate = false;
        }

        private static bool TakePending(ref bool pending)
        {
            bool value = pending;
            pending = false;
            return value;
        }

        private void TickFeedback(float deltaTime)
        {
            if (_bannerRemaining > 0f) _bannerRemaining = Mathf.Max(0f, _bannerRemaining - deltaTime);
            if (_hitMarkerRemaining > 0f) _hitMarkerRemaining = Mathf.Max(0f, _hitMarkerRemaining - deltaTime);

            for (int i = _castFlashes.Count - 1; i >= 0; i--)
            {
                CastFlash flash = _castFlashes[i];
                flash.Age += deltaTime;
                if (flash.Age >= flash.Duration) _castFlashes.RemoveAt(i);
                else _castFlashes[i] = flash;
            }
        }

        private void OnAbilityCast(AbilityCastEvent cast)
        {
            if (cast.CasterId != _playerId) return;

            CombatantState? caster = _simulation.Find(cast.CasterId);
            if (caster is null) return;

            AbilitySpec? spec = caster.Abilities.Get((AbilitySlot)cast.Slot)?.Spec;
            string name = spec?.DisplayName ?? cast.AbilityId;
            bool ultimate = spec?.IsUltimate == true;
            ShowBanner(ultimate ? $"{name} — ULTIMATE!" : name, new Color(1f, 0.9f, 0.6f), 1.3f);

            // Area and self abilities pulse around the caster; targeted ones
            // pulse on the victim. The ring expands to the real effect radius.
            Vec3 center = caster.Position;
            if (cast.PrimaryTargetId >= 0 && spec?.TargetType != AbilityTargetType.Area)
            {
                CombatantState? target = _simulation.Find(cast.PrimaryTargetId);
                if (target is not null) center = target.Position;
            }

            float radius = Mathf.Max(spec?.Radius ?? 0f, spec?.TargetType == AbilityTargetType.Self ? 2.5f : 1.8f);
            Color ring = ultimate
                ? new Color(1f, 0.84f, 0.34f, 0.95f)
                : new Color(0.5f, 0.93f, 1f, 0.9f);
            _castFlashes.Add(new CastFlash(center, radius, 0f, 0.45f, ring));
        }

        private void OnAbilityCastFailed(AbilityCastFailedEvent failed)
        {
            if (failed.CasterId != _playerId) return;

            CombatantState? caster = _simulation.Find(failed.CasterId);
            AbilitySpec? spec = caster?.Abilities.Get((AbilitySlot)failed.Slot)?.Spec;
            string name = spec?.DisplayName ?? "Ability";
            string reason = failed.Reason switch
            {
                AbilityCastFailure.Cooldown => "ON COOLDOWN",
                AbilityCastFailure.UltimateNotCharged =>
                    $"CHARGING {(caster is null ? 0f : caster.NormalizedUltimate * 100f):0}%",
                AbilityCastFailure.RequiresAirborne => "AIRBORNE ONLY",
                AbilityCastFailure.NoTarget => "NO TARGET IN RANGE",
                AbilityCastFailure.InvalidTarget => "INVALID TARGET",
                AbilityCastFailure.Stunned => "STUNNED",
                AbilityCastFailure.Silenced => "SILENCED",
                AbilityCastFailure.OutOfRange => "OUT OF RANGE",
                AbilityCastFailure.NoLineOfSight => "NO LINE OF SIGHT",
                _ => "CANNOT CAST"
            };

            ShowBanner($"{name}: {reason}", new Color(1f, 0.58f, 0.46f), 1.6f);
        }

        private void OnDamaged(DamageEvent damage)
        {
            if (damage.AttackerId != _playerId || damage.Amount <= 0f) return;
            _hitMarkerKill = damage.VictimHealthAfter <= 0f;
            _hitMarkerRemaining = _hitMarkerKill ? 0.35f : 0.2f;
        }

        private void ShowBanner(string text, Color color, float seconds)
        {
            _bannerText = text;
            _bannerColor = color;
            _bannerRemaining = seconds;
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
            float moveX = Mathf.Clamp(Input.GetAxisRaw("Horizontal") + _touch.MoveX, -1f, 1f);
            float moveZ = Mathf.Clamp(Input.GetAxisRaw("Vertical") + _touch.MoveY, -1f, 1f);

            // Non-short-circuit | so touch presses are always drained in the
            // same tick even when the keyboard equivalent is also held.
            bool jump = Input.GetKey(KeyCode.Space) | _touch.JumpHeld;
            bool jetpack = Input.GetKey(KeyCode.LeftShift) | _touch.JetHeld;
            bool fire = (!TouchMode && Input.GetMouseButton(0)) | _touch.FireHeld;
            bool reload = TakePending(ref _pendingReload);
            bool ability1 = TakePending(ref _pendingAbility1);
            bool ability2 = TakePending(ref _pendingAbility2);
            bool ultimate = TakePending(ref _pendingUltimate);

            return new InputCommand(
                player.Id,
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
                ultimate: ultimate);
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
            float pitchRadians = _pitch * Mathf.Deg2Rad;
            var aim = new Vector3(
                Mathf.Sin(yawRadians) * Mathf.Cos(pitchRadians),
                Mathf.Sin(pitchRadians),
                Mathf.Cos(yawRadians) * Mathf.Cos(pitchRadians));
            var flatRight = new Vector3(Mathf.Cos(yawRadians), 0f, -Mathf.Sin(yawRadians));

            Vector3 pivot = new(player.Position.X, player.Position.Y + 1.55f, player.Position.Z);
            Vector3 desired = pivot - aim * cameraDistance + Vector3.up * 1.6f + flatRight * 0.9f;
            if (desired.y < 0.5f) desired.y = 0.5f;

            if (!_cameraSnapped)
            {
                _cameraSnapped = true;
                _camera.transform.position = desired;
            }
            else
            {
                _camera.transform.position = Vector3.Lerp(
                    _camera.transform.position,
                    desired,
                    1f - Mathf.Exp(-16f * Time.deltaTime));
            }

            // Converge the camera on the player's aim ray so the centre
            // crosshair sits on the line shots actually travel.
            Vector3 lookTarget = pivot + aim * 30f;
            _camera.transform.rotation = Quaternion.LookRotation(lookTarget - _camera.transform.position, Vector3.up);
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
            _camera.farClipPlane = 400f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.03f, 0.035f, 0.05f);

            GameObject? yard = null;
            GameObject? mapPrefab = Resources.Load<GameObject>("Riftyard_Blockout");
            if (mapPrefab is not null)
            {
                yard = Instantiate(mapPrefab, transform);
                yard.name = "Riftyard";
                yard.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                RecolorMap(yard);
            }
            else
            {
                // Fallback when the blockout is stripped: a plain arena floor.
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.name = "Riftyard Floor";
                ground.transform.SetParent(transform);
                ground.transform.position = Vector3.zero;
                ground.transform.localScale = new Vector3(6f, 1f, 6f);
                ApplyColor(ground, new Color(0.10f, 0.11f, 0.14f));
            }

            // Solid collision is baked from the rendered blockout itself so the
            // simulation matches what the player sees (containers, crane mast,
            // magnet container). Decks, ramps and the central pit stay visual.
            _worldGrid = BuildWorldGrid(yard);

            var sun = new GameObject("Sun");
            sun.transform.SetParent(transform);
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.93f, 0.82f);

            RenderSettings.ambientLight = new Color(0.24f, 0.27f, 0.34f);
        }

        /// <summary>
        /// Builds the coarse solid-surface grid from the Riftyard renderers.
        /// Each named prop raises its footprint to the top of its world-space
        /// bounds; the arena rectangle is always clamped to [-31,31] x [-22,22].
        /// </summary>
        private static WorldGrid BuildWorldGrid(GameObject? yard)
        {
            var grid = new WorldGrid(
                ArenaMinX,
                ArenaMinZ,
                GridCellSize,
                Mathf.RoundToInt(ArenaWidth / GridCellSize),
                Mathf.RoundToInt(ArenaDepth / GridCellSize));

            if (yard is null) return grid;

            foreach (Renderer renderer in yard.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is null) continue;
                if (!IsSolidMapObject(renderer.gameObject.name)) continue;

                Bounds bounds = renderer.bounds;
                grid.RaiseRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z, bounds.max.y);
            }

            return grid;
        }

        private static bool IsSolidMapObject(string objectName)
        {
            if (objectName == "RF_MagnetContainer" || objectName == "RF_CraneMast") return true;
            if (objectName.StartsWith("RF_ContainerBase_", StringComparison.Ordinal)) return true;
            if (objectName.StartsWith("RF_Container_", StringComparison.Ordinal))
            {
                // Rib strips lie within their container's bounds; skip duplicates.
                return objectName.IndexOf("_Rib", StringComparison.Ordinal) < 0;
            }

            return false;
        }

        private void RebuildViews()
        {
            foreach (GameObject view in _views.Values)
            {
                if (view is not null) Destroy(view);
            }

            _views.Clear();
            _humans.Clear();

            if (!_humanPrefabChecked)
            {
                _humanPrefabChecked = true;
                _humanPrefab = Resources.Load<GameObject>("Characters/Human_Base");
                if (_humanPrefab is null)
                {
                    Debug.LogWarning("Human_Base prefab not found in Resources/Characters; falling back to capsule views.");
                }
            }

            for (int i = 0; i < _simulation.Combatants.Count; i++)
            {
                CombatantState combatant = _simulation.Combatants[i];
                GameObject? humanView = CreateHumanView(combatant);
                if (humanView is not null)
                {
                    _views[combatant.Id] = humanView;
                    continue;
                }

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

        private GameObject? CreateHumanView(CombatantState combatant)
        {
            if (_humanPrefab is null) return null;

            GameObject view = Instantiate(_humanPrefab, transform);
            view.name = $"{combatant.Name} [{combatant.Team}]";
            view.transform.SetPositionAndRotation(
                new Vector3(combatant.Position.X, combatant.Position.Y, combatant.Position.Z),
                Quaternion.Euler(0f, combatant.YawDegrees, 0f));

            CombatantHuman? human = view.GetComponent<CombatantHuman>();
            if (human is null) return view;

            _humans[combatant.Id] = human;
            Color tint = combatant.Team == TdmMatch.TeamA
                ? new Color(1f, 0.62f, 0.30f)
                : new Color(0.35f, 0.82f, 1f);
            if (combatant.Id == _playerId) tint = Color.Lerp(tint, Color.white, 0.45f);
            human.SetTeamTint(tint);
            return view;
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

                var feet = new Vector3(combatant.Position.X, combatant.Position.Y, combatant.Position.Z);
                if (_humans.TryGetValue(combatant.Id, out CombatantHuman human) && human is not null)
                {
                    // The human faces its authoritative aim yaw so the held
                    // weapon points along the simulated shot ray.
                    view.transform.SetPositionAndRotation(
                        feet,
                        Quaternion.Euler(0f, combatant.YawDegrees, 0f));
                    human.TickVisual(combatant, Time.deltaTime);
                    continue;
                }

                view.transform.position = feet + Vector3.up * 0.9f;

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

            // Legacy Shaders/Diffuse is in the project's always-included shaders
            // so it survives player stripping on WebGL and desktop. Unlit/Color
            // and Sprites/Default are fallbacks.
            Shader? shader = Shader.Find("Universal Render Pipeline/Lit")
                             ?? Shader.Find("Legacy Shaders/Diffuse")
                             ?? Shader.Find("Unlit/Color")
                             ?? Shader.Find("Sprites/Default");
            if (shader is null) return;

            var material = new Material(shader) { color = color };
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            renderer.material = material;
        }

        private static readonly string[] MapMaterialNames =
        {
            "RF_ContainerOrange", "RF_ContainerRed", "RF_ContainerTeal", "RF_ContainerYellow",
            "RF_CraneYellow", "RF_Deck", "RF_DeckDark", "RF_Hazard", "RF_Label",
            "RF_RiftCyan", "RF_Rust", "RF_Steel", "RF_VoidWater"
        };

        /// <summary>
        /// The Riftyard blockout FBX carries its own flat materials; rebuild them
        /// with the always-included lit/unlit shaders so the whole arena renders
        /// the same on WebGL and desktop and survives shader stripping.
        /// </summary>
        private static void RecolorMap(GameObject yard)
        {
            Shader? litShader = Shader.Find("Universal Render Pipeline/Lit")
                                ?? Shader.Find("Legacy Shaders/Diffuse")
                                ?? Shader.Find("Unlit/Color")
                                ?? Shader.Find("Sprites/Default");
            Shader? glowShader = Shader.Find("Unlit/Color") ?? litShader;
            if (litShader is null) return;

            var materials = new Dictionary<string, Material>();
            foreach (Renderer renderer in yard.GetComponentsInChildren<Renderer>(true))
            {
                string sourceName = renderer.sharedMaterial is not null ? renderer.sharedMaterial.name : string.Empty;
                string key = "default";
                for (int i = 0; i < MapMaterialNames.Length; i++)
                {
                    if (sourceName.IndexOf(MapMaterialNames[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        key = MapMaterialNames[i];
                        break;
                    }
                }

                if (!materials.TryGetValue(key, out Material? material))
                {
                    (Color color, bool glow) = MapColor(key);
                    material = new Material(glow && glowShader is not null ? glowShader : litShader);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                    material.color = color;
                    materials[key] = material;
                }

                renderer.sharedMaterial = material;
            }
        }

        private static (Color Color, bool Glow) MapColor(string key)
        {
            switch (key)
            {
                case "RF_ContainerOrange": return (new Color(0.80f, 0.45f, 0.18f), false);
                case "RF_ContainerRed": return (new Color(0.66f, 0.30f, 0.20f), false);
                case "RF_ContainerTeal": return (new Color(0.16f, 0.58f, 0.58f), false);
                case "RF_ContainerYellow": return (new Color(0.82f, 0.68f, 0.26f), false);
                case "RF_CraneYellow": return (new Color(0.95f, 0.72f, 0.18f), false);
                case "RF_Deck": return (new Color(0.42f, 0.45f, 0.50f), false);
                case "RF_DeckDark": return (new Color(0.18f, 0.20f, 0.24f), false);
                case "RF_Hazard": return (new Color(0.95f, 0.42f, 0.12f), true);
                case "RF_Label": return (new Color(0.90f, 0.94f, 0.97f), false);
                case "RF_RiftCyan": return (new Color(0.30f, 0.86f, 0.94f), true);
                case "RF_Rust": return (new Color(0.48f, 0.30f, 0.18f), false);
                case "RF_Steel": return (new Color(0.36f, 0.40f, 0.46f), false);
                case "RF_VoidWater": return (new Color(0.04f, 0.09f, 0.13f), false);
                default: return (new Color(0.5f, 0.5f, 0.55f), false);
            }
        }

        private void OnGUI()
        {
            if (_networkSessionActive) return;
            EnsureStyles();

            float ui = TouchControls.UiScale;
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(ui, ui, 1f));
            float viewW = Screen.width / ui;
            float viewH = Screen.height / ui;

            if (!_ready || _simulation is null)
            {
                GUI.Box(new Rect(12f, 12f, 460f, 60f), GUIContent.none);
                GUI.Label(new Rect(24f, 24f, 440f, 36f),
                    _loadError is null ? "Loading Chaos Doom content..." : $"Content error: {_loadError}",
                    _small);
                GUI.matrix = previousMatrix;
                return;
            }

            DrawCastFlashes(viewW, viewH);
            DrawHud(viewW, viewH);
            DrawScoreboard(viewW);
            DrawCrosshair(viewW, viewH);

            if (_simulation.IsOver)
            {
                DrawResult(viewW, viewH);
            }

            if (_touch.UiVisible)
            {
                _touch.Draw();
            }

            GUI.matrix = previousMatrix;
        }

        private void DrawHud(float viewW, float viewH)
        {
            bool touch = _touch.UiVisible;
            float width = Mathf.Min(420f, viewW - 24f);
            float x = 12f;
            float y = 12f;
            float textX = x + 14f;
            float textW = width - 24f;

            GUI.Box(new Rect(x, y, width, 152f), GUIContent.none);

            GUI.Label(new Rect(textX, y + 6f, textW, 32f),
                $"CHAOS DOOM   A {_simulation.Match.TeamAScore} - {_simulation.Match.TeamBScore} B",
                _label);

            GUI.Label(new Rect(textX, y + 40f, textW, 22f),
                $"Time {FormatClock(_simulation.Match.RemainingSeconds)}   Tick {_simulation.TickCount:N0}   Seed {seed}",
                _small);

            CombatantState? player = _simulation.Find(_playerId);
            if (player is not null)
            {
                GUI.Label(new Rect(textX, y + 64f, textW, 22f),
                    $"{player.Name}   HP {player.Health.CurrentHealth:0}/{player.Health.MaxHealth:0}   SH {player.TotalShield:0}",
                    _small);

                GUI.Label(new Rect(textX, y + 88f, textW, 22f),
                    $"Fuel {player.Jetpack.Fuel:0}   A1 {Cooldown(player, AbilitySlot.Ability1)}   " +
                    $"A2 {Cooldown(player, AbilitySlot.Ability2)}   ULT {Cooldown(player, AbilitySlot.Ultimate)}",
                    _small);
            }

            GUI.Label(new Rect(textX, y + 112f, textW, 22f), Fit(PlayFabSession.Status, _small, textW), _small);

            if (_bannerRemaining > 0f && !string.IsNullOrEmpty(_bannerText))
            {
                float bannerW = Mathf.Min(540f, viewW - 24f);
                float bannerX = (viewW - bannerW) * 0.5f;
                float bannerY = y + 164f;
                float fade = Mathf.Clamp01(_bannerRemaining / 0.3f);
                Color previous = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.92f * fade);
                GUI.Box(new Rect(bannerX, bannerY, bannerW, 40f), GUIContent.none);
                GUI.color = new Color(_bannerColor.r, _bannerColor.g, _bannerColor.b, fade);
                GUI.Label(new Rect(bannerX + 8f, bannerY + 6f, bannerW - 16f, 28f),
                    Fit(_bannerText, _bannerStyle!, bannerW - 20f), _bannerStyle);
                GUI.color = previous;
            }

            if (player is not null && !player.IsAlive && !_simulation.IsOver)
            {
                string respawn = player.RespawnRemaining > 0f
                    ? $"RESPAWNING IN {player.RespawnRemaining:0.0}s"
                    : "RESPAWNING";
                Color previous = GUI.color;
                GUI.color = new Color(1f, 0.85f, 0.7f, 1f);
                GUI.Label(new Rect(viewW * 0.5f - 220f, viewH * 0.40f, 440f, 36f), respawn, _centerLabel);
                GUI.color = previous;
            }

            if (!touch)
            {
                GUI.Label(new Rect(viewW * 0.5f - 420f, viewH - 30f, 840f, 24f),
                    "WASD move  ·  Space jump  ·  Shift jet  ·  Mouse aim & fire  ·  Q / E / F abilities  ·  R reload",
                    _centerSmall);
            }
        }

        private void DrawCrosshair(float viewW, float viewH)
        {
            CombatantState? player = _simulation.Find(_playerId);
            if (player is null || !player.IsAlive) return;

            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 0.95f, 0.86f, 0.88f);
            GUI.DrawTexture(new Rect(cx - 10f, cy - 1.5f, 7f, 3f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + 3f, cy - 1.5f, 7f, 3f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1.5f, cy - 10f, 3f, 7f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1.5f, cy + 3f, 3f, 7f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), Texture2D.whiteTexture);

            if (_hitMarkerRemaining > 0f)
            {
                float alpha = Mathf.Clamp01(_hitMarkerRemaining / 0.18f);
                GUI.color = _hitMarkerKill
                    ? new Color(1f, 0.36f, 0.3f, alpha)
                    : new Color(1f, 0.96f, 0.86f, alpha);
                float offset = _hitMarkerKill ? 15f : 11f;
                float tick = _hitMarkerKill ? 6f : 4f;
                GUI.DrawTexture(new Rect(cx - offset - tick * 0.5f, cy - offset - tick * 0.5f, tick, tick), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx + offset - tick * 0.5f, cy - offset - tick * 0.5f, tick, tick), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - offset - tick * 0.5f, cy + offset - tick * 0.5f, tick, tick), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx + offset - tick * 0.5f, cy + offset - tick * 0.5f, tick, tick), Texture2D.whiteTexture);
            }

            GUI.color = previous;
        }

        private void DrawCastFlashes(float viewW, float viewH)
        {
            if (_castFlashes.Count == 0 || _camera is null) return;
            EnsureRingTexture();
            if (_ringTexture is null) return;

            float halfFovTan = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Color previous = GUI.color;
            for (int i = 0; i < _castFlashes.Count; i++)
            {
                CastFlash flash = _castFlashes[i];
                Vector3 world = new Vector3(flash.Position.X, flash.Position.Y + 0.2f, flash.Position.Z);
                Vector3 viewport = _camera.WorldToViewportPoint(world);
                if (viewport.z <= 0.1f) continue;

                float t = Mathf.Clamp01(flash.Age / flash.Duration);
                float radius = Mathf.Lerp(flash.Radius * 0.35f, flash.Radius, 1f - Mathf.Pow(1f - t, 2f));
                float pixelsPerMeter = (viewH * 0.5f) / Mathf.Max(0.01f, halfFovTan * viewport.z);
                float size = Mathf.Clamp(radius * pixelsPerMeter, 8f, Mathf.Max(viewW, viewH) * 1.5f);
                float cx = viewport.x * viewW;
                float cy = (1f - viewport.y) * viewH;

                Color color = flash.Color;
                color.a *= 1f - t;
                GUI.color = color;
                GUI.DrawTexture(new Rect(cx - size, cy - size, size * 2f, size * 2f), _ringTexture);
            }

            GUI.color = previous;
        }

        private void EnsureRingTexture()
        {
            if (_ringTexture is not null) return;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "ChaosDoomCastRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float disc = Mathf.Clamp01((0.98f - distance) / 0.05f) * 0.16f;
                    float rim = Mathf.Exp(-Mathf.Pow((distance - 0.9f) / 0.065f, 2f));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(disc + rim));
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            _ringTexture = texture;
        }

        private void DrawResult(float viewW, float viewH)
        {
            string result = _simulation.Match.WinningTeam switch
            {
                TdmMatch.TeamA => "TEAM A WINS",
                TdmMatch.TeamB => "TEAM B WINS",
                _ => "DRAW"
            };

            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;
            GUI.Box(new Rect(cx - 190f, cy - 72f, 380f, 124f), GUIContent.none);
            GUI.Label(new Rect(cx - 180f, cy - 62f, 360f, 36f), result, _centerLabel);
            GUI.Label(new Rect(cx - 180f, cy - 20f, 360f, 26f),
                _touch.UiVisible ? "Tap REMATCH to play again" : "Press Enter for a rematch",
                _centerSmall);
        }

        private void DrawScoreboard(float viewW)
        {
            if (viewW < 820f) return;

            const float width = 340f;
            float x = viewW - width - 12f;
            float y = 12f;
            const float lineHeight = 22f;
            int count = _simulation.Combatants.Count;

            GUI.Box(new Rect(x, y, width, 34f + lineHeight * count), GUIContent.none);
            GUI.Label(new Rect(x + 10f, y + 7f, width - 20f, 24f), "TEAM   HERO          K / D / DMG", _small);

            float rowY = y + 32f;
            for (int i = 0; i < count; i++)
            {
                CombatantState c = _simulation.Combatants[i];
                string team = c.Team == TdmMatch.TeamA ? "A" : "B";
                GUI.Label(new Rect(x + 10f, rowY, width - 20f, lineHeight),
                    $"{team}   {c.Name,-8}  {c.Kills,2} / {c.Deaths,2} / {c.DamageDealt,5:0}",
                    _small);
                rowY += lineHeight;
            }
        }

        private static string Fit(string text, GUIStyle style, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || style.CalcSize(new GUIContent(text)).x <= maxWidth) return text;

            const string ellipsis = "...";
            int length = text.Length;
            while (length > 0)
            {
                string candidate = text.Substring(0, length).TrimEnd() + ellipsis;
                if (style.CalcSize(new GUIContent(candidate)).x <= maxWidth) return candidate;
                length--;
            }
            return ellipsis;
        }

        private static string Cooldown(CombatantState combatant, AbilitySlot slot)
        {
            AbilityState? state = combatant.Abilities.Get(slot);
            if (state is null) return "--";

            // Ultimates are gated by charge, not just the 1 s cooldown: show
            // the charge percentage until the bar is full.
            if (state.Spec.IsUltimate && !combatant.UltimateReady)
            {
                return $"{combatant.NormalizedUltimate * 100f:0}%";
            }

            if (state.IsReady) return "READY";
            return $"{state.Cooldown.RechargeRemaining:0.0}s";
        }

        private void EnsureStyles()
        {
            if (_label is not null) return;

            _label = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.88f, 0.72f) }
            };

            _small = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                normal = { textColor = new Color(0.88f, 0.91f, 0.96f) }
            };

            _centerLabel = new GUIStyle(_label)
            {
                alignment = TextAnchor.MiddleCenter
            };

            _centerSmall = new GUIStyle(_small)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false
            };

            _bannerStyle = new GUIStyle(_small)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false
            };
        }

        private static string FormatClock(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
