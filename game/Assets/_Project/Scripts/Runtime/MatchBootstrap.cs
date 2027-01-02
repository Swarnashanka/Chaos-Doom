#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;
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
        [Tooltip("Distance from the aim pivot behind the hero (GDD 4.1: 4.2 m).")]
        public float cameraDistance = 4.2f;
        [Tooltip("Vertical offset of the boom above the aim pivot.")]
        public float cameraHeight = 0.55f;
        [Tooltip("Over-the-shoulder offset to the right of the aim pivot.")]
        public float cameraShoulder = 0.55f;

        private MatchSimulation _simulation = null!;
        private HeroCatalogData _heroes = null!;
        private WeaponCatalogData _weapons = null!;
        private AbilityCatalogData _abilities = null!;
        private string? _loadError;
        private bool _ready;
        private bool _networkSessionActive;
        private bool _abortToMenuAfterBoot;
        private bool _ffaMode;
        private BotDifficulty _botDifficulty = BotDifficulty.Normal;
        private string _localHeroId = "hero.rook";
        private int _scoreLimit;
        private float _durationSeconds = 300f;

        private readonly Dictionary<int, GameObject> _views = new();
        private readonly Dictionary<int, CombatantHuman> _humans = new();
        private readonly List<InputCommand> _inputs = new();
        private GameObject? _humanPrefab;
        private GameObject? _rookPrefab;
        private GameObject? _kestrelPrefab;
        private GameObject? _wispPrefab;
        private GameObject? _lumenPrefab;
        private bool _characterPrefabsChecked;

        private const string RookHeroId = "hero.rook";
        private const string RookPrefabResource = "Characters/Rook_Rigged";
        private const string KestrelHeroId = "hero.kestrel";
        private const string KestrelPrefabResource = "Characters/Kestrel_Rigged";
        private const string WispHeroId = "hero.wisp";
        private const string WispPrefabResource = "Characters/Wisp_Rigged";
        private const string LumenHeroId = "hero.lumen";
        private const string LumenPrefabResource = "Characters/Lumen_Rigged";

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
        private GUIStyle? _fpsLabel;
        private GUIStyle? _bannerStyle;
        private GUIStyle? _pauseButton;
        private GUIStyle? _hudPillButton;
        private GUIStyle? _hudPillButtonOpen;
        private GUIStyle? _hudBarText;
        private GUIStyle? _hudBarTextShadow;
        private GUIStyle? _hudBarTextSmall;
        private GUIStyle? _hudBarTextSmallShadow;
        private GUIStyle? _hudWeaponCaption;
        private GUIStyle? _hudWeaponCaptionShadow;
        private GUIStyle? _scoreTitle;
        private GUIStyle? _scoreHeader;
        private GUIStyle? _scoreHeaderRight;
        private GUIStyle? _scoreRow;
        private GUIStyle? _scoreRowRight;
        private GUIStyle? _scoreRowLocal;
        private GUIStyle? _scoreRowLocalRight;

        private Texture2D? _hudBarBgTex;
        private Texture2D? _hudBarFillTex;
        private Texture2D? _hudButtonNormal;
        private Texture2D? _hudButtonHover;
        private Texture2D? _hudButtonActive;
        private Texture2D? _hudButtonOpenNormal;
        private Texture2D? _hudButtonOpenHover;
        private Texture2D? _hudButtonOpenActive;
        private Texture2D? _hudSheetTex;
        private bool _hudTexturesReady;

        private const int WeaponPreviewLayer = 30;
        private const int WeaponPreviewWidth = 480;
        private const int WeaponPreviewHeight = 200;
        private const float HudCornerButtonWidth = 112f;
        private const float HudCornerButtonHeight = 44f;
        private const float HudScreenMargin = 12f;
        private const float ScoreSheetWidth = 392f;
        private const float ScoreSheetTop = 64f;
        private const float HudBottomMargin = 14f;
        private const float HudHealthHeight = 32f;
        private const float HudFuelHeight = 24f;
        private const float HudBarGap = 6f;
        private const float HudPreviewGap = 8f;
        private const float HudInset = 8f;
        private const float HudCaptionHeight = 24f;
        private RenderTexture? _weaponPreviewTexture;
        private Camera? _weaponPreviewCamera;
        private GameObject? _weaponPreviewRig;
        private Transform? _weaponPreviewPivot;
        private Transform? _weaponPreviewModelRoot;
        private GameObject? _weaponPreviewInstance;
        private string _weaponPreviewWeaponId = string.Empty;
        private bool _weaponPreviewRigBuilt;
        private bool _showScoreSheet;

        private Texture2D? _loadingLogo;
        private bool _loadingLogoOwned;
        private Texture2D? _loadingArt;
        private Texture2D? _loadingGlowAmber;
        private Texture2D? _loadingGlowCyan;
        private Texture2D? _loadingBg;
        private Texture2D? _loadingVignette;
        private Texture2D? _loadingGrid;
        private Texture2D? _loadingHazard;
        private Texture2D? _loadingSegOn;
        private Texture2D? _loadingSegCyan;
        private Texture2D? _loadingSegOff;
        private Texture2D? _loadingCardTex;
        private Texture2D? _loadingBottomFade;
        private GUIStyle? _loadingCardStyle;
        private GUIStyle? _loadingWordChaos;
        private GUIStyle? _loadingWordDoom;
        private GUIStyle? _loadingWordShadow;
        private GUIStyle? _loadingTagline;
        private GUIStyle? _loadingStatus;
        private GUIStyle? _loadingStatusCenter;
        private GUIStyle? _loadingDetailCenter;
        private GUIStyle? _loadingTipTag;
        private GUIStyle? _loadingTipText;
        private GUIStyle? _loadingErrorHeading;
        private GUIStyle? _loadingErrorText;
        private GUIStyle? _loadingCornerLeft;
        private GUIStyle? _loadingCornerRight;
        private float _loadingStartedAt;

        private bool _paused;
        private bool _pauseSettings;
        private GraphicsPreset? _pendingPauseGraphics;
        private float _smoothedFps = 60f;
        private bool _pendingPause;
        private bool _pendingResume;
        private bool _pendingRestart;
        private bool _pendingExitToMenu;

        private const float GridCellSize = 0.5f;
        // Advanced Riftyard: an octagonal rig (apothem 35 m) with cardinal
        // sectors, a central ring plaza and a sunken compactor pit. The coarse
        // grid covers the bounding square; the four corners beyond the chamfered
        // deck are clipped by the playable octagon set in BuildWorldGrid.
        private const float ArenaMinX = -35f;
        private const float ArenaMinZ = -35f;
        private const float ArenaWidth = 70f;
        private const float ArenaDepth = 70f;
        private const float ArenaApothem = 35f;
        // The rendered deck octagon has vertices at (+-35, +-14.4975), i.e.
        // diagonal faces x+z = 49.4975. The playable polygon is expanded to
        // (+-35, +-15) / (+-15, +-35) (diagonal x+z = 50) so every painted
        // deck cell (including the cell whose footprint is cut by the visual
        // rim) is fully inside the playable area.
        private const float ArenaVertexOffset = 15f;
        private const float ArenaVisualDiagonal = 35f * 1.41421356f;
        private const float WaterTopY = -8.75f;
        private const float CatwalkSpokeOpeningHalfWidth = 1.6f;

        private WorldGrid? _worldGrid;

        // Presses are latched in Update and only cleared when a simulation tick
        // actually consumes them, so a 60 Hz display never drops a tap between
        // two 30 Hz ticks.
        private bool _pendingReload;
        private bool _pendingAbility1;
        private bool _pendingAbility2;
        private bool _pendingUltimate;
        private bool _pendingSwap;
        private bool _pendingMelee;
        private bool _pendingGrenade;
        private bool _pendingAirSlam;

        private ProceduralSfx? _sfx;
        private bool _wasBlinded;
        private bool _wasGrounded = true;
        private bool _wasReloading;
        private bool _wasThrusting;
        private float _stepDistance;
        private bool _resultSoundPlayed;
        private LineRenderer? _arcPreview;
        private bool _arcPreviewFailed;
        private readonly Vector3[] _arcPoints = new Vector3[64];
        private readonly Dictionary<int, GameObject> _projectileViews = new();
        private readonly Dictionary<int, GameObject> _pickupViews = new();
        private readonly Dictionary<int, PickupViewState> _pickupViewStates = new();
        private readonly HashSet<int> _aliveIds = new();
        private readonly List<int> _staleIds = new();

        private string _bannerText = string.Empty;
        private float _bannerRemaining;
        private Color _bannerColor = Color.white;
        private float _hitMarkerRemaining;
        private bool _hitMarkerKill;
        private float _swapFlashRemaining;
        private readonly List<CastFlash> _castFlashes = new();
        private Texture2D? _ringTexture;

        private readonly List<TracerFx> _tracerPool = new();
        private readonly List<TracerFx> _activeTracers = new();
        private readonly List<FlashFx> _flashPool = new();
        private readonly List<FlashFx> _activeFlashes = new();
        private Material? _tracerMaterial;

        private sealed class TracerFx
        {
            public LineRenderer Line = null!;
            public float Age;
            public float Duration;
            public Color Color;
            public bool Active;
        }

        private sealed class FlashFx
        {
            public GameObject Root = null!;
            public Material Material = null!;
            public float Age;
            public float Duration;
            public float StartScale;
            public Color Color;
            public bool Active;
        }

        private sealed class PickupViewState
        {
            public GameObject Root = null!;
            public GameObject Icon = null!;
            public GameObject Pad = null!;
            public float Phase;
            public bool LastAvailable;
            public bool LastLocked;
        }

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
            // The front-end menu owns the first screen in normal play; network
            // and headless switches bypass it and start a match directly.
            if (AppFlow.MenuEnabled) return;
            if (FindAnyObjectByType<MatchBootstrap>() is not null) return;

            var root = new GameObject("Chaos Doom Match");
            root.AddComponent<MatchBootstrap>();
        }

        private void Awake()
        {
            AppSettings.Initialize();
            Input.multiTouchEnabled = true;
            Application.targetFrameRate = 60;
            _loadingStartedAt = Time.unscaledTime;
            _touch = new TouchControls();
            _sfx = ProceduralSfx.Instance;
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

            NetworkConfigData network = LoadNetworkConfig();
            MatchLaunchSettings.ApplyTo(network);
            MatchLaunchSettings.ClearPending();
            _ffaMode = network.IsFreeForAll;
            _localHeroId = string.IsNullOrWhiteSpace(network.Hero) ? "hero.rook" : network.Hero.Trim();
            _durationSeconds = Mathf.Clamp(
                network.DurationSeconds <= 0f ? MatchLaunchSettings.DefaultDurationSeconds : network.DurationSeconds,
                MatchLaunchSettings.MinDurationSeconds,
                MatchLaunchSettings.MaxDurationSeconds);
            _scoreLimit = Mathf.Max(0, network.ScoreLimit);

            if (TryStartNetworkedMatch(network))
            {
                if (_abortToMenuAfterBoot)
                {
                    _abortToMenuAfterBoot = false;
                    ExitToMenu();
                    yield break;
                }
                _ready = true;
                PlayFabSession.LoginInBackground();
                yield break;
            }

            StartMatch(seed);

            // Give the branded loading screen a beat to register on devices and
            // in the editor instead of flashing for a single frame. Headless
            // batch jobs skip it so automated runs stay snappy.
            if (!Application.isBatchMode)
            {
                const float minimumSplashSeconds = 0.70f;
                float elapsed = Time.unscaledTime - _loadingStartedAt;
                if (elapsed < minimumSplashSeconds)
                {
                    float remaining = minimumSplashSeconds - elapsed;
                    while (remaining > 0f)
                    {
                        remaining -= Time.unscaledDeltaTime;
                        yield return null;
                    }
                }
            }

            _ready = true;

            // Backend login is non-blocking: the match is already playable if
            // PlayFab is unreachable or the device is offline.
            PlayFabSession.LoginInBackground();
        }

        private static NetworkConfigData LoadNetworkConfig()
        {
            try
            {
                return ContentCatalog.LoadNetwork();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not read network.json; using offline play. {exception.Message}");
                return new NetworkConfigData();
            }
        }

        /// <summary>
        /// Starts the Fusion session when <c>network.json</c> or a command-line
        /// switch selects host, server, or client mode. Returns false to run the
        /// offline match, including when the netcode assembly is not present.
        /// </summary>
        private bool TryStartNetworkedMatch(NetworkConfigData network)
        {
            string? overrideMode = CommandLineOptions.Value("-chaosMode");
            if (CommandLineOptions.Has("-chaosLanHost")) overrideMode = "lanhost";
            else if (CommandLineOptions.Has("-chaosLanClient")) overrideMode = "lanclient";
            else if (CommandLineOptions.Has("-chaosHost")) overrideMode = "host";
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

            if (CommandLineOptions.Value("-chaosLanAddress") is { Length: > 0 } lanAddress)
            {
                network.LanHost = lanAddress.Trim();
            }

            if (int.TryParse(CommandLineOptions.Value("-chaosLanPort"), out int lanPort) &&
                lanPort > 0 && lanPort <= 65535)
            {
                network.LanPort = lanPort;
            }

            if (int.TryParse(CommandLineOptions.Value("-chaosLanDiscoveryPort"), out int discoveryPort) &&
                discoveryPort > 0 && discoveryPort <= 65535)
            {
                network.LanDiscoveryPort = discoveryPort;
            }

            if (int.TryParse(CommandLineOptions.Value("-chaosSeed"), out int seedOverride))
            {
                seed = seedOverride;
            }

            bool lanLaunch = mode is "lanhost" or "lanclient";
            if (NetworkBoot.StartNetworked is null)
            {
                Debug.LogWarning(
                    "A networked mode was requested but the Fusion adapter is not loaded; " +
                    "starting an offline match instead.");
                if (lanLaunch && Application.platform != RuntimePlatform.WebGLPlayer)
                {
                    // Explicit LAN launches must never silently turn into an
                    // offline bot match on a platform that can host sockets.
                    MatchLaunchSettings.SetLastLanFailure(
                        "LAN networking is unavailable in this build. Rebuild with the networking assembly.");
                    _abortToMenuAfterBoot = true;
                    return true;
                }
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

            bool started;
            try
            {
                started = NetworkBoot.StartNetworked(request);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                started = false;
            }

            if (!started)
            {
                Debug.LogWarning("The Fusion adapter declined to start.");
                if (lanLaunch)
                {
                    MatchLaunchSettings.SetLastLanFailure(
                        "Could not start the LAN session. Check the host address or port and try again.");
                    _abortToMenuAfterBoot = true;
                    return true;
                }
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

        private void SetPaused(bool paused)
        {
            if (_paused == paused) return;
            _paused = paused;
            _pauseSettings = false;
            if (paused) _showScoreSheet = false;
            _touch.ResetInput();
            ClearPendingPresses();
            if (paused)
            {
                _wasThrusting = false;
                _sfx?.StopLoop(SfxKind.Jetpack, 0.08f);
                _sfx?.StopLoop(SfxKind.Ambience, 0.18f);
            }
            else if (_ready && _simulation is not null && !_simulation.IsOver)
            {
                _sfx?.PlayLoop(SfxKind.Ambience, 0.30f);
            }

            if (!TouchMode)
            {
                SetCursorLocked(!paused);
            }
        }

        private void StopMatchAudio()
        {
            _wasThrusting = false;
            _sfx?.StopLoop(SfxKind.Jetpack, 0.08f);
            _sfx?.StopLoop(SfxKind.Ambience, 0.12f);
        }

        /// <summary>
        /// Destroys this match object so the front-end menu can rebuild its
        /// backdrop. Everything the match spawned is parented under this root.
        /// A networked session is stopped explicitly first because it lives on
        /// its own root object outside the match hierarchy.
        /// </summary>
        public void ExitToMenu()
        {
            SetCursorLocked(false);
            if (_touch is not null) _touch.ResetInput();
            StopNetworkedSession();
            StopMatchAudio();
            Destroy(gameObject);
        }

        private void StopNetworkedSession()
        {
            if (!_networkSessionActive) return;
            _networkSessionActive = false;
            NetworkBoot.StopNetworked?.Invoke();
        }

        private bool TouchMode => _touch is not null && _touch.UiVisible;

        private void Update()
        {
            float fpsDelta = Time.unscaledDeltaTime;
            if (fpsDelta > 0.0001f)
            {
                _smoothedFps = Mathf.Lerp(_smoothedFps, 1f / fpsDelta, 0.08f);
            }

            if (_pendingPauseGraphics.HasValue)
            {
                AppSettings.Graphics = _pendingPauseGraphics.Value;
                _pendingPauseGraphics = null;
            }

            // The networked session owns its own input and HUD; this bootstrap
            // only hosts the scene/camera and waits to be torn down.
            if (_networkSessionActive) return;

            if (_pendingExitToMenu)
            {
                _pendingExitToMenu = false;
                ExitToMenu();
                return;
            }

            if (_pendingRestart)
            {
                _pendingRestart = false;
                SetPaused(false);
                StartMatch(seed + 1);
                return;
            }

            if (_pendingResume)
            {
                _pendingResume = false;
                SetPaused(false);
            }

            if (_pendingPause)
            {
                _pendingPause = false;
                SetPaused(true);
            }

            if (_paused)
            {
                if (!TouchMode && Input.GetKeyDown(KeyCode.Escape))
                {
                    if (_pauseSettings) _pauseSettings = false;
                    else SetPaused(false);
                }
                return;
            }

            _touch.Update();
            TickFeedback(Time.deltaTime);

            bool inMatch = _ready && _simulation is not null && !_simulation.IsOver;
            if (inMatch && Input.GetKeyDown(KeyCode.H))
            {
                ToggleScoreSheet();
            }
            if (!TouchMode)
            {
                if (Input.GetKeyDown(KeyCode.Escape) && inMatch)
                {
                    SetPaused(true);
                    return;
                }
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
                _showScoreSheet = false;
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
            else if (player is not null)
            {
                LatchPresses(player);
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
            UpdateWeaponPreviewModel(_simulation.Find(_playerId));
            UpdateCamera();
        }

        private void ToggleScoreSheet()
        {
            _showScoreSheet = !_showScoreSheet;
            _sfx?.Play(SfxKind.UiToggle, 0.34f, 0.03f);
        }

        private bool IsPointerOverHud()
        {
            float ui = TouchControls.UiScale;
            if (_simulation is null || ui <= 0f) return false;
            float viewW = Screen.width / ui;
            float viewH = Screen.height / ui;
            var pointer = new Vector2(
                Input.mousePosition.x / ui,
                (Screen.height - Input.mousePosition.y) / ui);
            if (new Rect(HudScreenMargin, HudScreenMargin,
                    HudCornerButtonWidth, HudCornerButtonHeight).Contains(pointer))
            {
                return true;
            }
            if (new Rect(viewW - HudScreenMargin - HudCornerButtonWidth, HudScreenMargin,
                    HudCornerButtonWidth, HudCornerButtonHeight).Contains(pointer))
            {
                return true;
            }
            if (GetCenterHudBounds(viewW, viewH).Contains(pointer))
            {
                return true;
            }
            if (_showScoreSheet)
            {
                float panelWidth = Mathf.Min(ScoreSheetWidth, viewW - 24f);
                float panelHeight = 78f + _simulation.Combatants.Count * 24f + 10f;
                if (new Rect(viewW - panelWidth - 12f, ScoreSheetTop, panelWidth, panelHeight).Contains(pointer))
                {
                    return true;
                }
            }
            return false;
        }

        private void UpdateWeaponPreviewModel(CombatantState? player)
        {
            if (player is null) return;
            string weaponId = player.Weapon.WeaponId;
            if (string.IsNullOrEmpty(weaponId)) return;

            if (!_weaponPreviewRigBuilt) EnsureWeaponPreviewRig();
            if (!_weaponPreviewRigBuilt || _weaponPreviewModelRoot is null || _weaponPreviewPivot is null) return;

            AnimateWeaponPreview();
            if (string.Equals(weaponId, _weaponPreviewWeaponId, StringComparison.Ordinal) &&
                _weaponPreviewInstance is not null)
            {
                return;
            }

            if (_weaponPreviewInstance is not null)
            {
                Destroy(_weaponPreviewInstance);
                _weaponPreviewInstance = null;
            }

            GameObject? model = CreateWeaponPreviewModel(weaponId);
            if (model is null)
            {
                _weaponPreviewWeaponId = string.Empty;
                return;
            }

            _weaponPreviewWeaponId = weaponId;
            _weaponPreviewInstance = model;
            model.name = "Preview Weapon";
            model.transform.SetParent(_weaponPreviewModelRoot, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            SetLayerRecursive(model, WeaponPreviewLayer);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            {
                Destroy(collider);
            }
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            _weaponPreviewModelRoot.localPosition = Vector3.zero;
            _weaponPreviewModelRoot.localRotation = Quaternion.identity;
            _weaponPreviewModelRoot.localScale = Vector3.one;
            if (TryGetModelLocalBounds(_weaponPreviewModelRoot, model, out Bounds bounds))
            {
                float maxExtent = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                if (maxExtent < 0.0001f) maxExtent = 1f;
                float scale = 1.90f / maxExtent;
                _weaponPreviewModelRoot.localScale = new Vector3(scale, scale, scale);
                _weaponPreviewModelRoot.localPosition = -bounds.center * scale;
            }

            AnimateWeaponPreview();
        }

        private void EnsureWeaponPreviewRig()
        {
            if (_weaponPreviewRigBuilt) return;
            _weaponPreviewRigBuilt = true;

            var texture = new RenderTexture(WeaponPreviewWidth, WeaponPreviewHeight, 16, RenderTextureFormat.ARGB32)
            {
                name = "WeaponPreview",
                antiAliasing = 2,
                useMipMap = false,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.Create();
            _weaponPreviewTexture = texture;

            var rig = new GameObject("Weapon Preview Rig");
            rig.layer = WeaponPreviewLayer;
            rig.transform.SetParent(transform, false);
            rig.transform.localPosition = new Vector3(0f, -2000f, 0f);
            _weaponPreviewRig = rig;

            var pivot = new GameObject("Preview Pivot");
            pivot.layer = WeaponPreviewLayer;
            pivot.transform.SetParent(rig.transform, false);
            _weaponPreviewPivot = pivot.transform;

            var modelRoot = new GameObject("Preview Model");
            modelRoot.layer = WeaponPreviewLayer;
            modelRoot.transform.SetParent(pivot.transform, false);
            _weaponPreviewModelRoot = modelRoot.transform;

            var cameraObject = new GameObject("Weapon Preview Camera");
            cameraObject.layer = WeaponPreviewLayer;
            cameraObject.transform.SetParent(rig.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 0.14f, -2.45f);
            cameraObject.transform.localRotation = Quaternion.LookRotation(
                new Vector3(0f, -0.02f, 0f) - cameraObject.transform.localPosition, Vector3.up);
            Camera previewCamera = cameraObject.AddComponent<Camera>();
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            previewCamera.cullingMask = 1 << WeaponPreviewLayer;
            previewCamera.depth = -50;
            previewCamera.fieldOfView = 26f;
            previewCamera.nearClipPlane = 0.05f;
            previewCamera.farClipPlane = 12f;
            previewCamera.allowHDR = false;
            previewCamera.allowMSAA = true;
            previewCamera.targetTexture = texture;
            _weaponPreviewCamera = previewCamera;

            AddWeaponPreviewLight(rig.transform, "Preview Key", Quaternion.Euler(34f, 152f, 0f),
                new Color(1f, 0.92f, 0.80f), 1.45f);
            AddWeaponPreviewLight(rig.transform, "Preview Fill", Quaternion.Euler(22f, -42f, 0f),
                new Color(0.42f, 0.64f, 1f), 0.60f);
            AddWeaponPreviewLight(rig.transform, "Preview Rim", Quaternion.Euler(-16f, 28f, 0f),
                new Color(1f, 0.58f, 0.28f), 0.40f);
        }

        private static void AddWeaponPreviewLight(
            Transform parent, string lightName, Quaternion localRotation, Color color, float intensity)
        {
            var lightObject = new GameObject(lightName);
            lightObject.layer = WeaponPreviewLayer;
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.localRotation = localRotation;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.cullingMask = 1 << WeaponPreviewLayer;
            light.renderMode = LightRenderMode.ForcePixel;
        }

        private static GameObject? CreateWeaponPreviewModel(string weaponId)
        {
            WeaponGripProfile profile = WeaponGripProfiles.Resolve(weaponId);
            if (profile.ProceduralSidearm)
            {
                return CombatantHuman.BuildProceduralSidearm();
            }

            string resourcePath = string.IsNullOrEmpty(profile.ResourcePath)
                ? WeaponGripProfiles.Vk7Resource
                : profile.ResourcePath;
            GameObject? prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab is null &&
                !string.Equals(resourcePath, WeaponGripProfiles.Vk7Resource, StringComparison.Ordinal))
            {
                prefab = Resources.Load<GameObject>(WeaponGripProfiles.Vk7Resource);
            }
            return prefab is null ? null : Instantiate(prefab);
        }

        private void AnimateWeaponPreview()
        {
            if (_weaponPreviewPivot is null) return;
            float time = Time.unscaledTime;
            Quaternion display = Quaternion.Euler(-4f, -18f, 7f) * Quaternion.LookRotation(Vector3.up, Vector3.forward);
            float sway = Mathf.Sin(time * 0.85f) * 6f;
            _weaponPreviewPivot.localRotation = Quaternion.AngleAxis(sway, Vector3.up) * display;
            _weaponPreviewPivot.localPosition = new Vector3(0f, Mathf.Sin(time * 1.3f) * 0.018f, 0f);
        }

        private static bool TryGetModelLocalBounds(Transform space, GameObject model, out Bounds bounds)
        {
            bounds = default;
            bool hasBounds = false;
            Matrix4x4 spaceInverse = space.worldToLocalMatrix;
            MeshFilter[] filters = model.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                if (filter is null || filter.sharedMesh is null) continue;
                Matrix4x4 toSpace = spaceInverse * filter.transform.localToWorldMatrix;
                Bounds meshBounds = filter.sharedMesh.bounds;
                Vector3 min = meshBounds.min;
                Vector3 max = meshBounds.max;
                for (int cornerIndex = 0; cornerIndex < 8; cornerIndex++)
                {
                    var corner = new Vector3(
                        (cornerIndex & 1) == 0 ? min.x : max.x,
                        (cornerIndex & 2) == 0 ? min.y : max.y,
                        (cornerIndex & 4) == 0 ? min.z : max.z);
                    Vector3 local = toSpace.MultiplyPoint3x4(corner);
                    if (!hasBounds)
                    {
                        bounds = new Bounds(local, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(local);
                    }
                }
            }

            if (hasBounds) return true;

            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer is null) continue;
                Bounds world = renderer.bounds;
                Vector3 min = world.min;
                Vector3 max = world.max;
                for (int cornerIndex = 0; cornerIndex < 8; cornerIndex++)
                {
                    var corner = new Vector3(
                        (cornerIndex & 1) == 0 ? min.x : max.x,
                        (cornerIndex & 2) == 0 ? min.y : max.y,
                        (cornerIndex & 4) == 0 ? min.z : max.z);
                    Vector3 local = space.InverseTransformPoint(corner);
                    if (!hasBounds)
                    {
                        bounds = new Bounds(local, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(local);
                    }
                }
            }
            return hasBounds;
        }

        private static void SetLayerRecursive(GameObject root, int layer)
        {
            root.layer = layer;
            Transform rootTransform = root.transform;
            for (int i = 0; i < rootTransform.childCount; i++)
            {
                SetLayerRecursive(rootTransform.GetChild(i).gameObject, layer);
            }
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

            float sensitivity = mouseSensitivity * AppSettings.AimSensitivity;
            float mouseX = Input.GetAxisRaw("Mouse X") * sensitivity;
            float mouseY = Input.GetAxisRaw("Mouse Y") * sensitivity;
            _yaw = InputCommand.NormalizeYaw(_yaw + mouseX);
            _pitch = Mathf.Clamp(_pitch + mouseY, -80f, 80f);
        }

        private void StartMatch(int newSeed)
        {
            seed = newSeed;
            _paused = false;
            _pauseSettings = false;
            _pendingPause = false;
            _pendingResume = false;
            _pendingRestart = false;
            _pendingExitToMenu = false;
            _botDifficulty = AppSettings.BotDifficulty;
            _simulation = MatchRoster.CreateSimulation(
                seed,
                _heroes,
                _weapons,
                _abilities,
                scoreLimit: _scoreLimit,
                durationSeconds: _durationSeconds,
                ffaMode: _ffaMode,
                localHeroId: _localHeroId);
            if (_worldGrid is not null) _simulation.World = _worldGrid;

            _simulation.AbilityCast += OnAbilityCast;
            _simulation.AbilityCastFailed += OnAbilityCastFailed;
            _simulation.Damaged += OnDamaged;
            _simulation.ShotFired += OnShotFired;
            _simulation.MeleeAttack += OnMeleeAttack;
            _simulation.WeaponSwapped += OnWeaponSwapped;
            _simulation.Explosion += OnExplosion;
            _simulation.GrenadeThrown += OnGrenadeThrown;
            _simulation.PickupCollected += OnPickupCollected;
            _simulation.PickupRespawned += OnPickupRespawned;
            _wasBlinded = false;

            _playerId = MatchRoster.CombatantIdForSlot(0, _ffaMode);
            _yaw = 90f;
            _pitch = 0f;
            _accumulator = 0f;
            _cameraSnapped = false;
            _touch.ShowRematch = false;

            _wasGrounded = true;
            _wasReloading = false;
            _wasThrusting = false;
            _stepDistance = 0f;
            _resultSoundPlayed = false;
            _sfx?.StopLoop(SfxKind.Jetpack, 0.05f);
            _sfx?.PlayLoop(SfxKind.Ambience, 0.30f);

            _bannerText = string.Empty;
            _bannerRemaining = 0f;
            _hitMarkerRemaining = 0f;
            _swapFlashRemaining = 0f;
            _castFlashes.Clear();
            ClearTransientFx();
            ClearPendingPresses();
            _touch.DiscardPresses();
            _showScoreSheet = false;
            _weaponPreviewWeaponId = string.Empty;

            RebuildViews();
            UpdateWeaponPreviewModel(_simulation.Find(_playerId));
        }

        private void LatchPresses(CombatantState player)
        {
            // Single | so both the keyboard key and a queued touch tap are
            // drained in the same frame.
            _pendingReload |= Input.GetKeyDown(KeyCode.R) | _touch.ConsumeReload();
            _pendingAbility1 |= Input.GetKeyDown(KeyCode.Q) | _touch.ConsumeAbility1();
            _pendingAbility2 |= Input.GetKeyDown(KeyCode.E) | _touch.ConsumeAbility2();
            _pendingUltimate |= Input.GetKeyDown(KeyCode.F) | _touch.ConsumeUltimate();
            _pendingMelee |= Input.GetKeyDown(KeyCode.V) | _touch.ConsumeMelee();
            _pendingGrenade |= Input.GetKeyDown(KeyCode.G) | _touch.ConsumeGrenade();
            _pendingAirSlam |= Input.GetKeyDown(KeyCode.C) | _touch.ConsumeAirSlam();

            // Tab toggles; 1 / 2 select a slot directly by only requesting a
            // swap when the requested slot is not already raised.
            bool swap = Input.GetKeyDown(KeyCode.Tab);
            if (Input.GetKeyDown(KeyCode.Alpha1) && player.ActiveWeaponSlot != WeaponSlot.Primary) swap = true;
            if (Input.GetKeyDown(KeyCode.Alpha2) && player.ActiveWeaponSlot != WeaponSlot.Sidearm) swap = true;
            _pendingSwap |= swap | _touch.ConsumeSwap();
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
            if (_swapFlashRemaining > 0f) _swapFlashRemaining = Mathf.Max(0f, _swapFlashRemaining - deltaTime);
            UpdateTracers(deltaTime);
            UpdateFlashes(deltaTime);

            for (int i = _castFlashes.Count - 1; i >= 0; i--)
            {
                CastFlash flash = _castFlashes[i];
                flash.Age += deltaTime;
                if (flash.Age >= flash.Duration) _castFlashes.RemoveAt(i);
                else _castFlashes[i] = flash;
            }

            if (_ready && _simulation is not null)
            {
                if (_simulation.IsOver)
                {
                    if (!_resultSoundPlayed)
                    {
                        _resultSoundPlayed = true;
                        CombatantState? local = _simulation.Find(_playerId);
                        int? winningTeam = _simulation.Match.WinningTeam;
                        bool victory = local is not null &&
                                       winningTeam.HasValue &&
                                       winningTeam.Value == local.Team;
                        _wasThrusting = false;
                        _sfx?.StopLoop(SfxKind.Jetpack, 0.08f);
                        _sfx?.StopLoop(SfxKind.Ambience, 0.6f);
                        _sfx?.Play(victory ? SfxKind.Victory : SfxKind.Defeat,
                            victory ? 0.55f : 0.5f, 0.2f);
                    }
                }

                CombatantState? player = _simulation.Find(_playerId);
                bool blinded = player is not null && player.IsAlive && player.Statuses.IsBlinded;
                if (blinded && !_wasBlinded)
                {
                    _sfx?.Play(SfxKind.BlindRing, 0.55f, 0.5f);
                    ShowBanner("BLINDED", new Color(1f, 1f, 1f), 1.2f);
                }
                _wasBlinded = blinded;

                if (player is not null && player.IsAlive && !_simulation.IsOver)
                {
                    bool reloading = player.Weapon.IsReloading;
                    if (reloading && !_wasReloading)
                    {
                        _sfx?.Play(SfxKind.Reload, 0.42f, 0.15f);
                    }
                    _wasReloading = reloading;

                    bool grounded = player.IsGrounded;
                    if (grounded && !_wasGrounded)
                    {
                        _sfx?.Play(SfxKind.Land, 0.42f, 0.08f);
                    }
                    else if (!grounded && _wasGrounded && player.Velocity.Y > 1.5f)
                    {
                        _sfx?.Play(SfxKind.Jump, 0.36f, 0.08f);
                    }
                    _wasGrounded = grounded;

                    bool thrusting = player.Jetpack.IsThrusting;
                    if (thrusting != _wasThrusting)
                    {
                        if (thrusting) _sfx?.PlayLoop(SfxKind.Jetpack, 0.30f, 0.08f);
                        else _sfx?.StopLoop(SfxKind.Jetpack, 0.12f);
                        _wasThrusting = thrusting;
                    }

                    if (grounded && !thrusting)
                    {
                        float speed = Mathf.Sqrt(
                            player.Velocity.X * player.Velocity.X +
                            player.Velocity.Z * player.Velocity.Z);
                        if (speed > 1.2f)
                        {
                            _stepDistance += speed * deltaTime;
                            if (_stepDistance >= 2.45f)
                            {
                                _stepDistance = 0f;
                                _sfx?.Play(SfxKind.Step, 0.28f, 0.12f);
                            }
                        }
                        else
                        {
                            _stepDistance = 0f;
                        }
                    }
                    else
                    {
                        _stepDistance = 0f;
                    }
                }
                else
                {
                    _wasReloading = false;
                    _stepDistance = 0f;
                    if (_wasThrusting)
                    {
                        _wasThrusting = false;
                        _sfx?.StopLoop(SfxKind.Jetpack, 0.1f);
                    }
                    _wasGrounded = player is null || player.IsGrounded || !player.IsAlive;
                }
            }
        }

        private void OnAbilityCast(AbilityCastEvent cast)
        {
            CombatantState? caster = _simulation.Find(cast.CasterId);
            if (caster is null) return;

            var castPoint = new Vector3(caster.Position.X, caster.Position.Y + 1.2f, caster.Position.Z);
            _sfx?.PlayAt(SfxKind.Ability, castPoint, cast.IsUltimate ? 0.62f : 0.48f, 0.08f);

            if (cast.CasterId != _playerId) return;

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
            _sfx?.Play(SfxKind.Hit, _hitMarkerKill ? 0.5f : 0.32f, 0.03f);
        }

        private void OnWeaponSwapped(WeaponSwappedEvent swap)
        {
            if (swap.CombatantId != _playerId) return;
            _swapFlashRemaining = 0.45f;
            _wasReloading = false;
            _sfx?.Play(SfxKind.Swap, 0.42f, 0.1f);
        }

        private void OnMeleeAttack(MeleeAttackEvent melee)
        {
            CombatantState? attacker = _simulation.Find(melee.AttackerId);
            if (attacker is null) return;

            float yaw = attacker.YawDegrees * Mathf.Deg2Rad;
            var forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            Vector3 feet = new Vector3(attacker.Position.X, attacker.Position.Y, attacker.Position.Z);
            Vector3 front = new Vector3(
                attacker.Position.X,
                attacker.Position.Y + 1.15f,
                attacker.Position.Z) + forward * 0.95f;

            if (melee.Step == 5)
            {
                // Air slam: shockwave ring on the ground around the landing spot.
                _castFlashes.Add(new CastFlash(
                    new Vec3(feet.x, feet.y + 0.1f, feet.z),
                    CombatantState.AirSlamRadius,
                    0f,
                    0.42f,
                    new Color(1f, 0.55f, 0.82f, 0.95f)));
                SpawnFlash(feet + Vector3.up * 0.35f, new Color(1f, 0.72f, 0.9f, 0.75f), 1.6f, 0.3f);
                _sfx?.PlayAt(SfxKind.AirSlam, feet, 0.85f, 0.06f);
                return;
            }

            if (melee.Step == 4)
            {
                // Heavy strike: longer reach, gold shock ring and a weighty thump.
                Vector3 heavyFront = new Vector3(
                    attacker.Position.X,
                    attacker.Position.Y + 1.15f,
                    attacker.Position.Z) + forward * 1.25f;
                _castFlashes.Add(new CastFlash(
                    new Vec3(heavyFront.x, heavyFront.y - 0.2f, heavyFront.z),
                    1.65f,
                    0f,
                    0.28f,
                    new Color(1f, 0.82f, 0.4f, 0.95f)));
                SpawnFlash(heavyFront, new Color(1f, 0.86f, 0.5f, 0.85f), 0.75f, 0.15f);
                _sfx?.PlayAt(SfxKind.MeleeHeavy, heavyFront, 0.8f, 0.05f);
                return;
            }

            bool finisher = melee.Step >= 3;
            Color color = finisher
                ? new Color(1f, 0.80f, 0.42f, 0.95f)
                : new Color(0.62f, 0.96f, 1f, 0.9f);
            _castFlashes.Add(new CastFlash(
                new Vec3(front.x, front.y - 0.2f, front.z),
                finisher ? 1.35f : 1.0f,
                0f,
                finisher ? 0.24f : 0.18f,
                color));
            _sfx?.PlayAt(SfxKind.MeleeSwing, front, 0.5f, 0.05f);
        }

        private void OnExplosion(ExplosionEvent blast)
        {
            var center = new Vector3(blast.X, blast.Y, blast.Z);
            bool flash = blast.SourceId == "grenade.flash";
            bool sticky = blast.SourceId == "grenade.sticky";
            bool grenade = blast.SourceId.StartsWith("grenade.", StringComparison.Ordinal);

            Color ring = flash
                ? new Color(1f, 0.98f, 0.88f, 0.95f)
                : sticky
                    ? new Color(0.78f, 0.55f, 1f, 0.95f)
                    : new Color(1f, 0.58f, 0.22f, 0.95f);
            _castFlashes.Add(new CastFlash(
                new Vec3(blast.X, blast.Y, blast.Z),
                Mathf.Max(blast.Radius, 1.5f),
                0f,
                flash ? 0.30f : 0.38f,
                ring));

            Color core = flash
                ? new Color(1f, 1f, 0.94f, 0.9f)
                : sticky
                    ? new Color(0.72f, 0.45f, 1f, 0.85f)
                    : new Color(1f, 0.72f, 0.34f, 0.9f);
            SpawnFlash(center, core, Mathf.Clamp(blast.Radius * 0.55f, 0.8f, 2.4f), flash ? 0.22f : 0.3f);

            if (blast.DirectTargetId >= 0)
            {
                SpawnFlash(center, new Color(1f, 0.92f, 0.7f, 0.95f), 0.6f, 0.14f);
            }

            if (flash)
            {
                _sfx?.PlayAt(SfxKind.FlashBang, center, 0.85f, 0.05f);
            }
            else
            {
                _sfx?.PlayAt(SfxKind.Explosion, center, grenade ? 0.8f : 0.9f, 0.05f);
            }
        }

        private void OnGrenadeThrown(GrenadeThrownEvent thrown)
        {
            CombatantState? thrower = _simulation.Find(thrown.OwnerId);
            if (thrower is null) return;

            Vector3 origin = new Vector3(thrower.Position.X, thrower.Position.Y + 1.4f, thrower.Position.Z);
            _sfx?.PlayAt(SfxKind.GrenadeThrow, origin, 0.55f, 0.05f);
            SpawnFlash(origin, new Color(1f, 0.9f, 0.7f, 0.5f), 0.32f, 0.08f);

            // A thrower always hears the pin-pull, even when far from the camera.
            if (thrown.OwnerId == _playerId)
            {
                string name = GrenadeRules.DisplayName(thrown.Kind);
                ShowBanner($"{name} out!", new Color(1f, 0.86f, 0.55f), 0.9f);
            }
        }

        private void OnPickupCollected(PickupCollectedEvent collected)
        {
            var at = new Vector3(collected.X, collected.Y + 1.0f, collected.Z);
            Color color = PickupColor(collected.Kind);
            SpawnFlash(at, color, 0.75f, 0.25f);
            _sfx?.PlayAt(SfxKind.Pickup, at, 0.6f, 0.05f);

            if (collected.CombatantId != _playerId) return;

            string label = collected.Kind switch
            {
                PickupKind.Ammo => "AMMO REFILL",
                PickupKind.Health => "HEALTH +50",
                PickupKind.Fuel => "FUEL +50",
                _ => "PICKUP"
            };
            ShowBanner(label, color, 1.1f);
        }

        private void OnPickupRespawned(PickupRespawnedEvent respawned)
        {
            var at = new Vector3(respawned.X, respawned.Y + 1.0f, respawned.Z);
            SpawnFlash(at, PickupColor(respawned.Kind), 0.55f, 0.3f);
        }

        private static Color PickupColor(PickupKind kind) => kind switch
        {
            PickupKind.Ammo => new Color(1f, 0.74f, 0.24f, 0.95f),
            PickupKind.Health => new Color(0.32f, 0.94f, 0.52f, 0.95f),
            PickupKind.Fuel => new Color(0.28f, 0.78f, 1f, 0.95f),
            _ => Color.white
        };

        private void OnShotFired(ShotFiredEvent shot)
        {
            CombatantState? attacker = _simulation.Find(shot.AttackerId);
            if (attacker is null) return;

            var aim = new Vector3(attacker.AimDirection.X, attacker.AimDirection.Y, attacker.AimDirection.Z);
            if (aim.sqrMagnitude < 0.001f) aim = Vector3.forward;
            aim.Normalize();

            Vector3 start = FallbackMuzzle(attacker);
            if (_humans.TryGetValue(shot.AttackerId, out CombatantHuman human) &&
                human is not null &&
                human.TryGetMuzzle(out Vector3 muzzle))
            {
                start = muzzle;
            }

            _sfx?.PlayAt(WeaponSfxFor(shot.WeaponId), start, 0.62f, 0.025f);

            Color color = TraceColor(attacker);
            CombatantState? target = shot.TargetId >= 0 ? _simulation.Find(shot.TargetId) : null;
            Vector3 end;
            if (shot.Hit && target is not null)
            {
                var targetPoint = new Vector3(
                    target.Position.X,
                    target.Position.Y + 1.15f,
                    target.Position.Z);
                Vector3 toTarget = targetPoint - start;
                float distance = toTarget.magnitude;
                end = distance > 0.4f ? targetPoint : start + aim * distance;
            }
            else
            {
                end = start + aim * TraceLength(start, aim, 28f);
            }

            if ((end - start).sqrMagnitude < 0.09f) end = start + aim * 1.5f;

            SpawnTracer(start, end, color);
            SpawnFlash(start, color, 0.22f, 0.055f);
            if (shot.Hit && target is not null)
            {
                SpawnFlash(end, new Color(1f, 0.9f, 0.62f, 1f), 0.17f, 0.11f);
            }
        }

        private static SfxKind WeaponSfxFor(string weaponId)
        {
            string id = weaponId ?? string.Empty;
            if (id.StartsWith("weapon.", StringComparison.Ordinal)) id = id.Substring(7);
            return id switch
            {
                "double_trouble" => SfxKind.WeaponShotgun,
                "longlook" or "whisper" => SfxKind.WeaponSniper,
                "pulsebow" or "ricochet" or "needler" or "arc_coil" => SfxKind.WeaponEnergy,
                "boomtube" or "lobber" => SfxKind.WeaponLauncher,
                _ => SfxKind.WeaponRifle
            };
        }

        private Vector3 FallbackMuzzle(CombatantState attacker)
        {
            float yaw = attacker.YawDegrees * Mathf.Deg2Rad;
            var forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            var right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            return new Vector3(attacker.Position.X, attacker.Position.Y + 1.38f, attacker.Position.Z)
                   + forward * 0.55f
                   + right * 0.22f;
        }

        private Color TraceColor(CombatantState shooter)
        {
            // GDD 02 8.3: ally tracers are cyan/white, enemy tracers are
            // orange/red. The local player's own tracers use VK-7 amber.
            if (shooter.Id == _playerId) return new Color(1f, 0.76f, 0.32f, 1f);
            return shooter.Team == TdmMatch.TeamA
                ? new Color(0.58f, 0.93f, 1f, 1f)
                : new Color(1f, 0.42f, 0.22f, 1f);
        }

        private float TraceLength(Vector3 start, Vector3 direction, float maxDistance)
        {
            if (_worldGrid is null) return maxDistance;

            for (float distance = 1f; distance <= maxDistance; distance += 0.75f)
            {
                Vector3 point = start + direction * distance;
                if (_worldGrid.IsSolidAt(point.x, point.y, point.z))
                {
                    return Mathf.Max(0.6f, distance - 0.6f);
                }
            }

            return maxDistance;
        }

        private void SpawnTracer(Vector3 start, Vector3 end, Color color)
        {
            TracerFx? fx = null;
            for (int i = 0; i < _tracerPool.Count; i++)
            {
                if (!_tracerPool[i].Active)
                {
                    fx = _tracerPool[i];
                    break;
                }
            }

            if (fx is null)
            {
                if (_tracerPool.Count >= 48) return;
                fx = CreateTracer();
                _tracerPool.Add(fx);
            }

            fx.Active = true;
            fx.Age = 0f;
            fx.Duration = 0.075f;
            fx.Color = color;
            fx.Line.enabled = true;
            fx.Line.SetPosition(0, start);
            fx.Line.SetPosition(1, end);
            ApplyTracerColor(fx, 1f);
            _activeTracers.Add(fx);
        }

        private TracerFx CreateTracer()
        {
            var go = new GameObject("ShotTracer");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.startWidth = 0.055f;
            line.endWidth = 0.028f;

            Material? material = EnsureTracerMaterial();
            if (material is not null) line.sharedMaterial = material;
            line.enabled = false;
            return new TracerFx { Line = line };
        }

        private Material? EnsureTracerMaterial()
        {
            if (_tracerMaterial is not null) return _tracerMaterial;

            Shader? shader = Shader.Find("Sprites/Default")
                             ?? Shader.Find("Unlit/Color")
                             ?? Shader.Find("Standard");
            if (shader is null) return null;

            _tracerMaterial = new Material(shader)
            {
                name = "ChaosDoomTracer",
                hideFlags = HideFlags.HideAndDontSave
            };
            if (_tracerMaterial.HasProperty("_Color")) _tracerMaterial.SetColor("_Color", Color.white);
            return _tracerMaterial;
        }

        private static void ApplyTracerColor(TracerFx fx, float alpha)
        {
            Color color = fx.Color;
            color.a = Mathf.Clamp01(alpha);
            fx.Line.startColor = color;
            Color tail = color;
            tail.a *= 0.35f;
            fx.Line.endColor = tail;
        }

        private void UpdateTracers(float deltaTime)
        {
            for (int i = _activeTracers.Count - 1; i >= 0; i--)
            {
                TracerFx fx = _activeTracers[i];
                fx.Age += deltaTime;
                if (fx.Age >= fx.Duration)
                {
                    fx.Active = false;
                    fx.Line.enabled = false;
                    _activeTracers.RemoveAt(i);
                    continue;
                }

                ApplyTracerColor(fx, 1f - fx.Age / fx.Duration);
            }
        }

        private void SpawnFlash(Vector3 position, Color color, float scale, float duration)
        {
            FlashFx? fx = null;
            for (int i = 0; i < _flashPool.Count; i++)
            {
                if (!_flashPool[i].Active)
                {
                    fx = _flashPool[i];
                    break;
                }
            }

            if (fx is null)
            {
                if (_flashPool.Count >= 48) return;
                fx = CreateFlash();
                _flashPool.Add(fx);
            }

            fx.Active = true;
            fx.Age = 0f;
            fx.Duration = duration;
            fx.StartScale = scale;
            fx.Color = color;
            fx.Root.transform.position = position;
            fx.Root.transform.localScale = Vector3.one * scale;
            fx.Root.SetActive(true);
            SetFlashColor(fx.Material, color);
            _activeFlashes.Add(fx);
        }

        private FlashFx CreateFlash()
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Collider collider = go.GetComponent<Collider>();
            if (collider is not null) Destroy(collider);
            go.name = "ShotFlash";
            go.transform.SetParent(transform, false);

            Shader? shader = Shader.Find("Unlit/Color")
                             ?? Shader.Find("Sprites/Default")
                             ?? Shader.Find("Standard");
            var material = new Material(shader)
            {
                name = "ChaosDoomFlash",
                hideFlags = HideFlags.HideAndDontSave
            };
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer is not null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            go.SetActive(false);
            return new FlashFx { Root = go, Material = material };
        }

        private static void SetFlashColor(Material material, Color color)
        {
            material.color = color;
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }

        private void UpdateFlashes(float deltaTime)
        {
            for (int i = _activeFlashes.Count - 1; i >= 0; i--)
            {
                FlashFx fx = _activeFlashes[i];
                fx.Age += deltaTime;
                if (fx.Age >= fx.Duration)
                {
                    fx.Active = false;
                    fx.Root.SetActive(false);
                    _activeFlashes.RemoveAt(i);
                    continue;
                }

                float t = fx.Age / fx.Duration;
                fx.Root.transform.localScale = Vector3.one * (fx.StartScale * Mathf.Lerp(1f, 0.45f, t));
                Color color = fx.Color;
                color.a = 1f - t;
                SetFlashColor(fx.Material, color);
            }
        }

        private void ClearTransientFx()
        {
            for (int i = 0; i < _activeTracers.Count; i++)
            {
                TracerFx fx = _activeTracers[i];
                fx.Active = false;
                fx.Line.enabled = false;
            }
            _activeTracers.Clear();

            for (int i = 0; i < _activeFlashes.Count; i++)
            {
                FlashFx fx = _activeFlashes[i];
                fx.Active = false;
                fx.Root.SetActive(false);
            }
            _activeFlashes.Clear();
            if (_arcPreview is not null) _arcPreview.enabled = false;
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
                    _inputs.Add(SimpleBot.Decide(_simulation, combatant, _simulation.TickCount, _botDifficulty));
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
            bool fire = (!TouchMode && Input.GetMouseButton(0) && !IsPointerOverHud()) | _touch.FireHeld;
            bool reload = TakePending(ref _pendingReload);
            bool ability1 = TakePending(ref _pendingAbility1);
            bool ability2 = TakePending(ref _pendingAbility2);
            bool ultimate = TakePending(ref _pendingUltimate);
            // Melee, grenade and jetpack are held inputs: tap V for a light
            // swing, hold V for the heavy wind-up; hold G to cook, release to
            // throw; C triggers the airborne slam.
            bool melee = TakePending(ref _pendingMelee) | Input.GetKey(KeyCode.V) | _touch.MeleeHeld;
            bool grenade = TakePending(ref _pendingGrenade) | Input.GetKey(KeyCode.G) | _touch.GrenadeHeld;
            bool airSlam = TakePending(ref _pendingAirSlam);
            bool swap = TakePending(ref _pendingSwap);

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
                ultimate: ultimate,
                melee: melee,
                swap: swap,
                airSlam: airSlam,
                grenade: grenade);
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
            Vector3 boom = -aim * cameraDistance + Vector3.up * cameraHeight + flatRight * cameraShoulder;
            Vector3 desired = pivot + boom;

            if (_worldGrid is not null)
            {
                // Pull the third-person boom in before it enters terrain, a
                // container, the crane, a catwalk, a plaza deck or the press.
                const int probes = 14;
                float reach = 1f;
                for (int i = 1; i <= probes; i++)
                {
                    float t = i / (float)probes;
                    Vector3 probe = pivot + boom * t;
                    if (_worldGrid.IsSolidAt(probe.x, probe.y, probe.z))
                    {
                        reach = Mathf.Max(0.12f, (i - 1) / (float)probes);
                        break;
                    }
                }

                desired = pivot + boom * reach;

                // Keep the lens above the terrain at its own horizontal
                // position, so it follows the hero down into the Riftyard pit
                // instead of snapping up to the old fixed world-height floor.
                float floor = _worldGrid.HeightAt(desired.x, desired.z) + 0.35f;
                if (desired.y < floor) desired.y = floor;
            }
            else if (desired.y < 0.35f)
            {
                desired.y = 0.35f;
            }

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
                cameraObject.transform.SetParent(transform, false);
                _camera = cameraObject.AddComponent<Camera>();
            }

            _camera.fieldOfView = 65f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 400f;
            _camera.clearFlags = CameraClearFlags.Skybox;
            _camera.backgroundColor = new Color(0.03f, 0.035f, 0.05f);

            GameObject? yard = null;
            GameObject? mapPrefab = Resources.Load<GameObject>("Riftyard_Blockout");
            if (mapPrefab is not null)
            {
                yard = Instantiate(mapPrefab, transform);
                yard.name = "Riftyard";
                yard.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                // Swap the blockout's sector dressing for the user-exported
                // object models and their footprint colliders before materials
                // and the collision grid are baked.
                RiftyardProps.Build(yard, includeCollisionProxies: true);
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
            // simulation matches what the player sees: the octagonal rig deck,
            // the sunken compactor pit and its two ramps, raised cover, the
            // central crane mast and service deck, the catwalk wheel, hanging
            // containers, the tram canopy, freight gantry and outer rails.
            _worldGrid = BuildWorldGrid(yard);

            // Atmosphere and lighting rig (skybox, fog, ambient, sun, fill and the
            // cyan rift glow lights) are shared with the menu backdrop.
            RiftyardArt.CreateLighting(transform);
        }

        /// <summary>
        /// Builds the coarse collision world from the advanced Riftyard renderers.
        ///
        /// <para><b>Terrain (heightfield):</b> the octagonal rig deck sits at
        /// y=0. Inside the central compactor pit (octagon apothem 9 m) the floor
        /// drops to -4.7 m, with two ramps along +/-X climbing from |x|=2.4 to
        /// |x|=9 between z=+-2.6. Cells outside the octagonal deck fall to the
        /// water plane; the playable polygon clips the rectangular grid corners
        /// so falling off a chamfered edge is out of bounds. Columns flagged
        /// <c>RF_SolidColumn_*</c> (cover, crates, tanks, posts, crane bases) and
        /// container bodies (<c>RF_Container_*</c>) raise their footprint cells.</para>
        ///
        /// <para><b>Floating solids (boxes with a vertical extent):</b> every
        /// <c>RF_SolidBox_*</c> mesh becomes a 3D solid box: outer railings, the
        /// crane plinth/mast/service deck/turntable/cab, the hanging containers,
        /// the catwalk wheel (spokes, outer spans and rails), the tram station
        /// canopy roof, the freight gantry beams and hoist, and the outer docks.
        /// Combatants can walk under them, collide with them and land on them.</para>
        ///
        /// The playable area is the octagon bounded by the grid rectangle; leaving
        /// it is allowed and drains health in the simulation.
        /// </summary>
        private static WorldGrid BuildWorldGrid(GameObject? yard)
        {
            var grid = new WorldGrid(
                ArenaMinX,
                ArenaMinZ,
                GridCellSize,
                Mathf.RoundToInt(ArenaWidth / GridCellSize),
                Mathf.RoundToInt(ArenaDepth / GridCellSize));

            // Playable deck boundary, expanded by half a grid cell on the
            // diagonal faces so every supported deck cell is inside the zone.
            grid.SetPlayablePolygon(
                ArenaApothem, ArenaVertexOffset,
                ArenaVertexOffset, ArenaApothem,
                -ArenaVertexOffset, ArenaApothem,
                -ArenaApothem, ArenaVertexOffset,
                -ArenaApothem, -ArenaVertexOffset,
                -ArenaVertexOffset, -ArenaApothem,
                ArenaVertexOffset, -ArenaApothem,
                ArenaApothem, -ArenaVertexOffset);

            if (yard is null) return grid;

            // Heightfield first so the structures raised/shaped below win.
            PaintArenaTerrain(grid);

            foreach (Renderer renderer in yard.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is null) continue;
                string objectName = renderer.gameObject.name;
                Bounds bounds = renderer.bounds;

                if (IsSolidBoxMapObject(objectName))
                {
                    if (TryAddCatwalkSplitRail(grid, renderer, objectName, bounds)) continue;
                    if (IsPrismSolidMapObject(objectName) && TryAddMeshHullPrism(grid, renderer)) continue;
                    grid.AddSolidBox(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z, bounds.min.y, bounds.max.y);
                    continue;
                }

                if (objectName.StartsWith("RF_DiagRail_", StringComparison.Ordinal))
                {
                    if (TryAddMeshHullPrism(grid, renderer)) continue;
                }

                if (IsSolidMapObject(objectName))
                {
                    grid.RaiseRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z, bounds.max.y);
                }
            }

            // The user-exported arena models are rasterized from their actual
            // triangles: low plinths and ramps stay walkable, walls become
            // solid cells and roofs/crane jibs become overhead boxes.
            RiftyardProps.ApplyModelCollision(grid, yard);

            return grid;
        }

        // Advanced Riftyard pit dimensions from the blockout: the compactor pit
        // is an octagonal opening of apothem 9 m in the middle of the ring
        // plaza (floor at -4.7 m). Two ramps inside the pit climb along +/-X
        // from |x|=2.4 to the main deck at |x|=9.0, 5.2 m wide in Z.
        private const float PitFloorY = -4.7f;
        private const float PitApothem = 9.0f;
        private const float PitRampInnerX = 2.4f;
        private const float PitRampOuterX = 9.0f;
        private const float PitRampHalfWidth = 2.6f;

        private static void PaintArenaTerrain(WorldGrid grid)
        {
            float rampSlope = (0f - PitFloorY) / (PitRampOuterX - PitRampInnerX);
            float halfCell = grid.CellSize * 0.5f;
            for (int column = 0; column < grid.Columns; column++)
            {
                float cx = grid.OriginX + (column + 0.5f) * grid.CellSize;
                float ax = Mathf.Abs(cx);
                for (int row = 0; row < grid.Rows; row++)
                {
                    float cz = grid.OriginZ + (row + 0.5f) * grid.CellSize;
                    float az = Mathf.Abs(cz);

                    // A cell belongs to the deck if its footprint intersects the
                    // visible octagon (conservative minimum-corner test), so no
                    // rendered deck triangle is left without a platform. The
                    // playable polygon covers these cells completely.
                    float minAbsX = Mathf.Max(0f, ax - halfCell);
                    float minAbsZ = Mathf.Max(0f, az - halfCell);
                    bool deckCell = minAbsX <= ArenaApothem && minAbsZ <= ArenaApothem &&
                                    minAbsX + minAbsZ <= ArenaVisualDiagonal + 0.001f;

                    // The pit floor is painted only when the whole cell lies
                    // inside the pit opening; rim cells stay at deck height so
                    // the visible deck lip never falls through to the pit.
                    float maxAbsX = ax + halfCell;
                    float maxAbsZ = az + halfCell;
                    float maxOctDist = Mathf.Max(maxAbsX,
                        Mathf.Max(maxAbsZ, (maxAbsX + maxAbsZ) * 0.70710678f));

                    float height;
                    if (maxOctDist <= PitApothem + 0.001f)
                    {
                        height = PitFloorY;
                    }
                    else if (deckCell)
                    {
                        height = 0f;
                    }
                    else
                    {
                        // Off the chamfered deck: fall into the drowned city.
                        height = WaterTopY;
                    }

                    // Pit ramps raise the heightfield back to deck level along +/-X.
                    if (az <= PitRampHalfWidth && ax >= PitRampInnerX && ax <= PitRampOuterX)
                    {
                        float ramp = PitFloorY + (ax - PitRampInnerX) * rampSlope;
                        if (ramp > height) height = ramp;
                    }

                    grid.SetHeightAt(cx, cz, height);
                }
            }
        }

        /// <summary>Heightfield column solids raised to the top of their rendered bounds.</summary>
        private static bool IsSolidMapObject(string objectName)
        {
            // Cover, crates, tanks, station/gantry posts and container bodies.
            // Container ribs are named RF_ContainerRib_* and do not match the
            // underscore after RF_Container.
            return objectName.StartsWith("RF_SolidColumn_", StringComparison.Ordinal) ||
                   objectName.StartsWith("RF_Container_", StringComparison.Ordinal);
        }

        /// <summary>Overhanging or floating solids stored as boxes with a vertical extent.</summary>
        private static bool IsSolidBoxMapObject(string objectName)
        {
            return objectName.StartsWith("RF_SolidBox_", StringComparison.Ordinal);
        }

        /// <summary>
        /// Blockout solids with an octagonal / non-rectangular plan footprint.
        /// Their collision is extracted from the readable mesh hull so it
        /// matches the visible prism instead of an oversized AABB.
        /// </summary>
        private static bool IsPrismSolidMapObject(string objectName)
        {
            switch (objectName)
            {
                case "RF_SolidBox_CranePlinth":
                case "RF_SolidBox_CraneMast":
                case "RF_SolidBox_CraneMastUpper":
                case "RF_SolidBox_CraneServiceDeck":
                case "RF_SolidBox_CraneTurntable":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The inner rails of the four outer catwalk spans must leave an
        /// opening where the spoke bridges meet them. The blockout mesh is one
        /// rendered object per rail (hidden under the catwalk models), so its
        /// full-span renderer bounds are split into two collision boxes around
        /// the spoke mouth here.
        /// </summary>
        private static bool TryAddCatwalkSplitRail(WorldGrid grid, Renderer renderer, string objectName, Bounds bounds)
        {
            if (!objectName.StartsWith("RF_SolidBox_CatwalkRail_", StringComparison.Ordinal) ||
                !objectName.EndsWith("_Inner", StringComparison.Ordinal))
            {
                return false;
            }

            float gap = CatwalkSpokeOpeningHalfWidth;
            if (bounds.size.x >= bounds.size.z)
            {
                if (bounds.min.x < -gap)
                {
                    grid.AddSolidBox(bounds.min.x, bounds.min.z, -gap, bounds.max.z, bounds.min.y, bounds.max.y);
                }
                if (bounds.max.x > gap)
                {
                    grid.AddSolidBox(gap, bounds.min.z, bounds.max.x, bounds.max.z, bounds.min.y, bounds.max.y);
                }
            }
            else
            {
                if (bounds.min.z < -gap)
                {
                    grid.AddSolidBox(bounds.min.x, bounds.min.z, bounds.max.x, -gap, bounds.min.y, bounds.max.y);
                }
                if (bounds.max.z > gap)
                {
                    grid.AddSolidBox(bounds.min.x, gap, bounds.max.x, bounds.max.z, bounds.min.y, bounds.max.y);
                }
            }
            return true;
        }

        private static bool TryAddMeshHullPrism(WorldGrid grid, Renderer renderer)
        {
            MeshFilter? filter = renderer.GetComponent<MeshFilter>();
            Mesh? mesh = filter is not null ? filter.sharedMesh : null;
            if (mesh is null || !mesh.isReadable) return false;
            Vector3[] vertices = mesh.vertices;
            if (vertices.Length < 3 || vertices.Length > 4096) return false;

            Matrix4x4 matrix = renderer.transform.localToWorldMatrix;
            var points = new List<Vector2>(vertices.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 world = matrix.MultiplyPoint3x4(vertices[i]);
                points.Add(new Vector2(world.x, world.z));
            }

            List<Vector2> hull = ComputeConvexHull(points);
            if (hull.Count < 3) return false;
            var xz = new float[hull.Count * 2];
            for (int i = 0; i < hull.Count; i++)
            {
                xz[i * 2] = hull[i].x;
                xz[i * 2 + 1] = hull[i].y;
            }

            Bounds bounds = renderer.bounds;
            grid.AddSolidPrism(bounds.min.y, bounds.max.y, xz);
            return true;
        }

        private static List<Vector2> ComputeConvexHull(List<Vector2> points)
        {
            points.Sort((a, b) =>
            {
                int cmp = a.x.CompareTo(b.x);
                return cmp != 0 ? cmp : a.y.CompareTo(b.y);
            });

            const float epsilon = 1e-5f;
            var unique = new List<Vector2>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 p = points[i];
                if (unique.Count == 0 ||
                    (p - unique[unique.Count - 1]).sqrMagnitude > epsilon * epsilon)
                {
                    unique.Add(p);
                }
            }
            if (unique.Count <= 2) return unique;

            var hull = new List<Vector2>(unique.Count * 2);
            for (int i = 0; i < unique.Count; i++)
            {
                Vector2 p = unique[i];
                while (hull.Count >= 2 &&
                       CrossXz(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 1e-7f)
                {
                    hull.RemoveAt(hull.Count - 1);
                }
                hull.Add(p);
            }

            int lowerCount = hull.Count;
            for (int i = unique.Count - 2; i >= 0; i--)
            {
                Vector2 p = unique[i];
                while (hull.Count > lowerCount &&
                       CrossXz(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 1e-7f)
                {
                    hull.RemoveAt(hull.Count - 1);
                }
                hull.Add(p);
            }
            hull.RemoveAt(hull.Count - 1);
            return hull;
        }

        private static float CrossXz(Vector2 a, Vector2 b, Vector2 c)
        {
            return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        }

        private void RebuildViews()
        {
            foreach (GameObject view in _views.Values)
            {
                if (view is not null) Destroy(view);
            }

            _views.Clear();
            _humans.Clear();

            foreach (GameObject projectileView in _projectileViews.Values)
            {
                if (projectileView is not null) Destroy(projectileView);
            }
            _projectileViews.Clear();

            foreach (GameObject pickupView in _pickupViews.Values)
            {
                if (pickupView is not null) Destroy(pickupView);
            }
            _pickupViews.Clear();
            _pickupViewStates.Clear();

            if (!_characterPrefabsChecked)
            {
                _characterPrefabsChecked = true;
                _humanPrefab = Resources.Load<GameObject>("Characters/Human_Base");
                _rookPrefab = Resources.Load<GameObject>(RookPrefabResource);
                _kestrelPrefab = Resources.Load<GameObject>(KestrelPrefabResource);
                _wispPrefab = Resources.Load<GameObject>(WispPrefabResource);
                _lumenPrefab = Resources.Load<GameObject>(LumenPrefabResource);
                if (_humanPrefab is null)
                {
                    Debug.LogWarning("Human_Base prefab not found in Resources/Characters; falling back to capsule views.");
                }
                else
                {
                    if (_rookPrefab is null)
                    {
                        Debug.LogWarning("Rook_Rigged prefab not found in Resources/Characters; Rook uses the Human_Base dummy.");
                    }
                    if (_wispPrefab is null)
                    {
                        Debug.LogWarning("Wisp_Rigged prefab not found in Resources/Characters; Wisp uses the Human_Base dummy.");
                    }
                    if (_kestrelPrefab is null)
                    {
                        Debug.LogWarning("Kestrel_Rigged prefab not found in Resources/Characters; Kestrel uses the Human_Base dummy.");
                    }
                    if (_lumenPrefab is null)
                    {
                        Debug.LogWarning("Lumen_Rigged prefab not found in Resources/Characters; Lumen uses the Human_Base dummy.");
                    }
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

                Color teamColor = CombatantTint(combatant, new Color(1f, 0.45f, 0.15f), new Color(0.15f, 0.8f, 0.9f), 0.35f);
                ApplyColor(capsule, teamColor);

                _views[combatant.Id] = capsule;
            }

            SyncViews();
        }

        private GameObject? CreateHumanView(CombatantState combatant)
        {
            // Rook, Kestrel, Wisp and Lumen ship with rigged hero models; the
            // other heroes keep the shared humanoid dummy until their own rigs land.
            GameObject? prefab = _humanPrefab;
            if (_rookPrefab is not null && string.Equals(combatant.HeroId, RookHeroId, StringComparison.Ordinal))
            {
                prefab = _rookPrefab;
            }
            else if (_kestrelPrefab is not null && string.Equals(combatant.HeroId, KestrelHeroId, StringComparison.Ordinal))
            {
                prefab = _kestrelPrefab;
            }
            else if (_wispPrefab is not null && string.Equals(combatant.HeroId, WispHeroId, StringComparison.Ordinal))
            {
                prefab = _wispPrefab;
            }
            else if (_lumenPrefab is not null && string.Equals(combatant.HeroId, LumenHeroId, StringComparison.Ordinal))
            {
                prefab = _lumenPrefab;
            }
            if (prefab is null) return null;

            GameObject view = Instantiate(prefab, transform);
            view.name = $"{combatant.Name} [{combatant.Team}]";
            view.transform.SetPositionAndRotation(
                new Vector3(combatant.Position.X, combatant.Position.Y, combatant.Position.Z),
                Quaternion.Euler(0f, combatant.YawDegrees, 0f));

            CombatantHuman? human = view.GetComponent<CombatantHuman>();
            if (human is null) return view;

            _humans[combatant.Id] = human;
            Color tint = CombatantTint(combatant, new Color(1f, 0.62f, 0.30f), new Color(0.35f, 0.82f, 1f), 0.45f);
            human.SetTeamTint(tint);
            return view;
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

        private Color CombatantTint(CombatantState combatant, Color teamA, Color teamB, float localWhiten)
        {
            Color tint;
            if (_ffaMode)
            {
                int index = Mathf.Abs(combatant.Team) % FfaPalette.Length;
                tint = FfaPalette[index];
            }
            else
            {
                tint = combatant.Team == TdmMatch.TeamA ? teamA : teamB;
            }

            if (combatant.Id == _playerId)
            {
                tint = Color.Lerp(tint, Color.white, localWhiten);
            }

            return tint;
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

            UpdateProjectileViews();
            UpdatePickupViews();
            UpdateGrenadeArc(_simulation.Find(_playerId));
        }

        /// <summary>
        /// Local-player-only landing arc while a grenade is cooked: samples the
        /// same ballistic launch the simulation uses so the landing spot shown
        /// matches where the bomb actually goes. Hidden for every other state.
        /// </summary>
        private void UpdateGrenadeArc(CombatantState? player)
        {
            bool show = player is not null && player.IsAlive && player.IsCookingGrenade && player.Grenades > 0;
            if (!show)
            {
                if (_arcPreview is not null) _arcPreview.enabled = false;
                return;
            }

            if (_arcPreview is null && !_arcPreviewFailed)
            {
                Shader? shader = Shader.Find("Sprites/Default")
                                 ?? Shader.Find("Standard")
                                 ?? Shader.Find("Unlit/Color");
                if (shader is null)
                {
                    _arcPreviewFailed = true;
                    return;
                }

                var go = new GameObject("Grenade Arc Preview");
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.textureMode = LineTextureMode.Stretch;
                line.numCornerVertices = 2;
                line.numCapVertices = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.material = new Material(shader)
                {
                    name = "GrenadeArcPreview",
                    hideFlags = HideFlags.HideAndDontSave
                };
                _arcPreview = line;
            }
            if (_arcPreview is null) return;

            float charge = Mathf.Clamp01(player!.GrenadeChargeSeconds / GrenadeRules.FullChargeSeconds);
            float range = GrenadeRules.ThrowRange(charge);

            Vec3 aim = player.AimDirection;
            float ax = aim.X;
            float az = aim.Z;
            float length = Mathf.Sqrt(ax * ax + az * az);
            if (length < 0.0001f)
            {
                ax = 0f;
                az = 1f;
                length = 1f;
            }
            ax /= length;
            az /= length;

            float ox = player.Position.X + ax * 0.55f;
            float oy = player.Position.Y + 1.45f;
            float oz = player.Position.Z + az * 0.55f;

            float tx = player.Position.X + ax * range;
            float tz = player.Position.Z + az * range;
            if (_worldGrid is not null)
            {
                tx = Mathf.Clamp(tx, _worldGrid.OriginX, _worldGrid.MaxX);
                tz = Mathf.Clamp(tz, _worldGrid.OriginZ, _worldGrid.MaxZ);
            }
            float ty = PreviewGroundHeight(tx, tz, player.Position.Y + 4f) + 0.05f;

            float flight = 0.45f + range * 0.03f;
            float vx = (tx - ox) / flight;
            float vy = (ty - oy) / flight + 0.5f * GrenadeRules.ThrowGravity * flight;
            float vz = (tz - oz) / flight;

            const float step = 0.04f;
            int count = 0;
            float px = ox, py = oy, pz = oz;
            float cvx = vx, cvy = vy, cvz = vz;
            _arcPoints[count++] = new Vector3(px, py, pz);
            for (int i = 0; i < 58 && count < _arcPoints.Length; i++)
            {
                cvy -= GrenadeRules.ThrowGravity * step;
                px += cvx * step;
                py += cvy * step;
                pz += cvz * step;

                bool outside = _worldGrid is not null && _worldGrid.IsOutOfBounds(px, pz);
                if (outside)
                {
                    px = Mathf.Clamp(px, _worldGrid!.OriginX, _worldGrid.MaxX);
                    pz = Mathf.Clamp(pz, _worldGrid.OriginZ, _worldGrid.MaxZ);
                    py = PreviewGroundHeight(px, pz, py) + 0.06f;
                    _arcPoints[count++] = new Vector3(px, py, pz);
                    break;
                }

                float ground = PreviewGroundHeight(px, pz, py);
                if (cvy <= 0f && py <= ground + 0.06f)
                {
                    py = ground + 0.06f;
                    _arcPoints[count++] = new Vector3(px, py, pz);
                    break;
                }

                _arcPoints[count++] = new Vector3(px, py, pz);
            }

            Color color = player.GrenadeKind switch
            {
                GrenadeKind.Flash => new Color(1f, 0.98f, 0.86f, 0.95f),
                GrenadeKind.Sticky => new Color(0.78f, 0.55f, 1f, 0.95f),
                _ => new Color(1f, 0.62f, 0.28f, 0.95f)
            };

            _arcPreview.enabled = true;
            _arcPreview.positionCount = count;
            for (int i = 0; i < count; i++) _arcPreview.SetPosition(i, _arcPoints[i]);
            _arcPreview.startWidth = 0.08f;
            _arcPreview.endWidth = 0.035f;
            _arcPreview.startColor = color;
            _arcPreview.endColor = new Color(color.r, color.g, color.b, 0.3f);
            Material material = _arcPreview.material;
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        }

        private float PreviewGroundHeight(float x, float z, float referenceY)
        {
            if (_worldGrid is null) return 0f;
            return Mathf.Max(_worldGrid.HeightAt(x, z), _worldGrid.SupportHeightAt(x, z, referenceY, 0f));
        }

        /// <summary>
        /// Mirrors the simulation's live explosive rounds and grenades with
        /// lightweight primitives. One view per projectile id: rockets and
        /// lobber bombs stretch along their flight path, grenades read as
        /// coloured spheres (frag green, flash white, sticky violet).
        /// </summary>
        private void UpdateProjectileViews()
        {
            IReadOnlyList<ProjectileState> projectiles = _simulation.Projectiles;
            _aliveIds.Clear();
            for (int i = 0; i < projectiles.Count; i++)
            {
                ProjectileState projectile = projectiles[i];
                if (projectile.Detonated) continue;
                _aliveIds.Add(projectile.Id);

                if (!_projectileViews.TryGetValue(projectile.Id, out GameObject? view) || view is null)
                {
                    view = CreateProjectileView(projectile);
                    _projectileViews[projectile.Id] = view;
                }

                view.transform.position = new Vector3(projectile.Position.X, projectile.Position.Y, projectile.Position.Z);
                if (!projectile.IsGrenade)
                {
                    Vec3 v = projectile.Velocity;
                    if (v.SqrMagnitude > 0.01f)
                    {
                        view.transform.rotation = Quaternion.LookRotation(new Vector3(v.X, v.Y, v.Z));
                    }
                }
            }

            RemoveStaleViews(_projectileViews);
        }

        private GameObject CreateProjectileView(ProjectileState projectile)
        {
            var root = new GameObject($"Projectile {projectile.Kind} {projectile.Id}");
            root.transform.SetParent(transform, false);

            switch (projectile.Kind)
            {
                case ProjectileKind.Rocket:
                    // Capsule's long axis is local Y; rotate it onto +Z so it lies along the aim.
                    CreatePrimitiveVisual(PrimitiveType.Capsule, root.transform, Vector3.zero, new Vector3(90f, 0f, 0f),
                        new Vector3(0.15f, 0.30f, 0.15f), new Color(1f, 0.44f, 0.16f), "RocketBody");
                    CreatePrimitiveVisual(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0f, 0.32f), Vector3.zero,
                        new Vector3(0.16f, 0.16f, 0.22f), new Color(1f, 0.86f, 0.5f), "RocketTip");
                    break;
                case ProjectileKind.LobberBomb:
                    CreatePrimitiveVisual(PrimitiveType.Sphere, root.transform, Vector3.zero, Vector3.zero,
                        new Vector3(0.26f, 0.26f, 0.26f), new Color(0.86f, 0.78f, 0.22f), "Bomb");
                    break;
                case ProjectileKind.FlashGrenade:
                    CreatePrimitiveVisual(PrimitiveType.Sphere, root.transform, Vector3.zero, Vector3.zero,
                        new Vector3(0.28f, 0.28f, 0.28f), new Color(0.96f, 0.97f, 1f), "FlashGrenade");
                    break;
                case ProjectileKind.StickyGrenade:
                    CreatePrimitiveVisual(PrimitiveType.Sphere, root.transform, Vector3.zero, Vector3.zero,
                        new Vector3(0.28f, 0.28f, 0.28f), new Color(0.72f, 0.42f, 1f), "StickyGrenade");
                    break;
                case ProjectileKind.FragGrenade:
                    CreatePrimitiveVisual(PrimitiveType.Sphere, root.transform, Vector3.zero, Vector3.zero,
                        new Vector3(0.30f, 0.30f, 0.30f), new Color(0.4f, 0.62f, 0.3f), "FragGrenade");
                    break;
                default:
                    CreatePrimitiveVisual(PrimitiveType.Sphere, root.transform, Vector3.zero, Vector3.zero,
                        new Vector3(0.24f, 0.24f, 0.24f), Color.white, "Projectile");
                    break;
            }

            return root;
        }

        /// <summary>
        /// Mirrors map pickups: a flat pad on the floor and a floating icon
        /// that bobs and turns. Collected pickups hide their icon and dim their
        /// pad; freshly (re)spawned pickups still locked for 2 s show a grey
        /// icon at reduced size so players can see they are not yet claimable.
        /// </summary>
        private void UpdatePickupViews()
        {
            IReadOnlyList<PickupState> pickups = _simulation.Pickups;
            _aliveIds.Clear();
            float time = Time.time;

            for (int i = 0; i < pickups.Count; i++)
            {
                PickupState pickup = pickups[i];
                _aliveIds.Add(pickup.Id);

                if (!_pickupViewStates.TryGetValue(pickup.Id, out PickupViewState? state) || state is null)
                {
                    state = CreatePickupView(pickup);
                    _pickupViewStates[pickup.Id] = state;
                    _pickupViews[pickup.Id] = state.Root;
                }

                Color baseColor = PickupColor(pickup.Kind);
                if (state.LastAvailable != pickup.IsAvailable || state.LastLocked != pickup.IsLocked)
                {
                    state.LastAvailable = pickup.IsAvailable;
                    state.LastLocked = pickup.IsLocked;

                    Color iconColor = pickup.IsLocked
                        ? new Color(0.55f, 0.57f, 0.62f, 1f)
                        : baseColor;
                    SetVisualColor(state.Icon, iconColor);
                    Color padColor = pickup.IsAvailable
                        ? new Color(baseColor.r * 0.42f, baseColor.g * 0.42f, baseColor.b * 0.42f, 1f)
                        : new Color(0.12f, 0.13f, 0.16f, 1f);
                    SetVisualColor(state.Pad, padColor);
                }

                bool visible = pickup.IsAvailable;
                if (state.Icon.activeSelf != visible) state.Icon.SetActive(visible);

                if (!visible) continue;

                float speed = pickup.IsLocked ? 1.6f : 2.8f;
                float bob = Mathf.Sin(time * speed + state.Phase) * 0.12f;
                state.Icon.transform.position = new Vector3(
                    pickup.Position.X,
                    pickup.Position.Y + 1.1f + bob,
                    pickup.Position.Z);
                float spin = pickup.IsLocked ? 26f : 70f;
                state.Icon.transform.rotation = Quaternion.Euler(0f, time * spin + state.Phase * 57.3f, 0f);
                float scale = pickup.IsLocked ? 0.72f : 1f + 0.05f * Mathf.Sin(time * 5f + state.Phase);
                state.Icon.transform.localScale = Vector3.one * scale;
            }

            foreach (int id in _pickupViews.Keys)
            {
                if (!_aliveIds.Contains(id)) _staleIds.Add(id);
            }
            for (int i = 0; i < _staleIds.Count; i++)
            {
                int id = _staleIds[i];
                if (_pickupViews.TryGetValue(id, out GameObject? view) && view is not null) Destroy(view);
                _pickupViews.Remove(id);
                _pickupViewStates.Remove(id);
            }
            _staleIds.Clear();
        }

        private PickupViewState CreatePickupView(PickupState pickup)
        {
            var root = new GameObject($"Pickup {pickup.Kind} {pickup.Id}");
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(pickup.Position.X, pickup.Position.Y, pickup.Position.Z);

            Color baseColor = PickupColor(pickup.Kind);
            Color padColor = new Color(baseColor.r * 0.42f, baseColor.g * 0.42f, baseColor.b * 0.42f, 1f);
            GameObject pad = CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.025f, 0f), Vector3.zero,
                new Vector3(pickup.Radius * 2f, 0.025f, pickup.Radius * 2f), padColor, "Pad");

            var icon = new GameObject("Icon");
            icon.transform.SetParent(root.transform, false);

            switch (pickup.Kind)
            {
                case PickupKind.Health:
                    // 3D cross: one bar on each axis so it reads from any angle.
                    CreatePrimitiveVisual(PrimitiveType.Cube, icon.transform, Vector3.zero, Vector3.zero,
                        new Vector3(0.62f, 0.20f, 0.20f), baseColor, "CrossX");
                    CreatePrimitiveVisual(PrimitiveType.Cube, icon.transform, Vector3.zero, Vector3.zero,
                        new Vector3(0.20f, 0.62f, 0.20f), baseColor, "CrossY");
                    CreatePrimitiveVisual(PrimitiveType.Cube, icon.transform, Vector3.zero, Vector3.zero,
                        new Vector3(0.20f, 0.20f, 0.62f), baseColor, "CrossZ");
                    break;
                case PickupKind.Ammo:
                    CreatePrimitiveVisual(PrimitiveType.Cube, icon.transform, new Vector3(0f, -0.08f, 0f), Vector3.zero,
                        new Vector3(0.62f, 0.28f, 0.38f), new Color(0.82f, 0.55f, 0.18f), "Crate");
                    for (int i = -1; i <= 1; i++)
                    {
                        CreatePrimitiveVisual(PrimitiveType.Capsule, icon.transform,
                            new Vector3(i * 0.19f, 0.19f, 0f), Vector3.zero,
                            new Vector3(0.13f, 0.16f, 0.13f), baseColor, "Round");
                    }
                    break;
                default:
                    CreatePrimitiveVisual(PrimitiveType.Capsule, icon.transform, Vector3.zero, Vector3.zero,
                        new Vector3(0.32f, 0.34f, 0.32f), baseColor, "FuelCell");
                    CreatePrimitiveVisual(PrimitiveType.Cube, icon.transform, Vector3.zero, Vector3.zero,
                        new Vector3(0.36f, 0.08f, 0.36f), new Color(0.9f, 0.97f, 1f), "FuelBand");
                    break;
            }

            icon.SetActive(pickup.IsAvailable);
            var state = new PickupViewState
            {
                Root = root,
                Icon = icon,
                Pad = pad,
                Phase = pickup.Id * 1.7f,
                LastAvailable = true,
                LastLocked = false
            };
            if (pickup.IsLocked)
            {
                SetVisualColor(icon, new Color(0.55f, 0.57f, 0.62f, 1f));
            }
            state.LastAvailable = pickup.IsAvailable;
            state.LastLocked = pickup.IsLocked;
            return state;
        }

        private GameObject CreatePrimitiveVisual(
            PrimitiveType type,
            Transform parent,
            Vector3 localPosition,
            Vector3 localEuler,
            Vector3 localScale,
            Color color,
            string name)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Collider collider = go.GetComponent<Collider>();
            if (collider is not null) Destroy(collider);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            ApplyColor(go, color);
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer is not null)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return go;
        }

        private static void SetVisualColor(GameObject root, Color color)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is null) continue;
                Material material = renderer.material;
                material.color = color;
                if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            }
        }

        private void RemoveStaleViews(Dictionary<int, GameObject> views)
        {
            _staleIds.Clear();
            foreach (int id in views.Keys)
            {
                if (!_aliveIds.Contains(id)) _staleIds.Add(id);
            }
            for (int i = 0; i < _staleIds.Count; i++)
            {
                int id = _staleIds[i];
                if (views.TryGetValue(id, out GameObject? view) && view is not null) Destroy(view);
                views.Remove(id);
            }
            _staleIds.Clear();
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
            "RF_PitRed", "RF_RiftCyan", "RF_Rust", "RF_Steel", "RF_VoidWater"
        };

        /// <summary>
        /// The Riftyard FBX carries its own flat materials. When the built-in
        /// pipeline is active this swaps in the baked textured Standard
        /// materials from Resources/Maps/Riftyard (see Editor/RiftyardArtSetup.cs);
        /// if those assets are absent it rebuilds flat colours with the
        /// always-included lit/unlit shaders so the arena still renders the same
        /// on WebGL and desktop and survives shader stripping.
        /// </summary>
        internal static void RecolorMap(GameObject yard)
        {
            Shader? litShader = Shader.Find("Universal Render Pipeline/Lit")
                                ?? Shader.Find("Legacy Shaders/Diffuse")
                                ?? Shader.Find("Unlit/Color")
                                ?? Shader.Find("Sprites/Default");
            Shader? glowShader = Shader.Find("Unlit/Color") ?? litShader;
            if (litShader is null) return;

            RiftyardAmbience ambience = yard.GetComponent<RiftyardAmbience>() ?? yard.AddComponent<RiftyardAmbience>();
            bool useTextures = RiftyardArt.TexturedMaterialsSupported;

            var materials = new Dictionary<string, Material>();
            foreach (Renderer renderer in yard.GetComponentsInChildren<Renderer>(true))
            {
                string key = ResolveMaterialKey(renderer);

                if (!materials.TryGetValue(key, out Material? material) || material is null)
                {
                    material = useTextures ? ambience.CreateTexturedMaterial(key) : null;
                    if (material is null)
                    {
                        (Color color, bool glow) = MapColor(key);
                        material = ambience.Own(new Material(glow && glowShader is not null ? glowShader : litShader));
                        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                        material.color = color;
                    }
                    materials[key] = material;
                }

                renderer.sharedMaterial = material;
            }

            materials.TryGetValue("RF_RiftCyan", out Material? rift);
            materials.TryGetValue("RF_PitRed", out Material? pit);
            materials.TryGetValue("RF_VoidWater", out Material? water);
            ambience.Bind(rift, pit, water);
        }

        private static string ResolveMaterialKey(Renderer renderer)
        {
            string sourceName = renderer.sharedMaterial is not null ? renderer.sharedMaterial.name : string.Empty;
            for (int i = 0; i < MapMaterialNames.Length; i++)
            {
                if (sourceName.IndexOf(MapMaterialNames[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return MapMaterialNames[i];
                }
            }

            // Extra Riftyard models carry RF_Model_<Name> materials/objects and
            // resolve to the baked M_Model_<Name> Standard materials.
            string modelKey = ExtractModelKey(sourceName);
            if (modelKey is not null) return modelKey;
            return ExtractModelKey(renderer.gameObject.name) ?? "default";
        }

        private static string? ExtractModelKey(string text)
        {
            // Handles material/object names like RF_Model_TramStation[_Suffix]
            // and legacy proxy names RF_SolidColumn_Model_TramStation.
            const string proxyMarker = "RF_SolidColumn_Model_";
            int start = text.IndexOf(proxyMarker, StringComparison.OrdinalIgnoreCase);
            int markerLength = proxyMarker.Length;
            if (start < 0)
            {
                const string modelMarker = "RF_Model_";
                start = text.IndexOf(modelMarker, StringComparison.OrdinalIgnoreCase);
                markerLength = modelMarker.Length;
            }
            if (start < 0) return null;

            int end = start + markerLength;
            while (end < text.Length && char.IsLetterOrDigit(text[end])) end++;
            if (end <= start + markerLength) return null;
            return "RF_Model_" + text.Substring(start + markerLength, end - start - markerLength);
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
                case "RF_PitRed": return (new Color(1.0f, 0.28f, 0.08f), true);
                case "RF_RiftCyan": return (new Color(0.30f, 0.86f, 0.94f), true);
                case "RF_Rust": return (new Color(0.48f, 0.30f, 0.18f), false);
                case "RF_Steel": return (new Color(0.36f, 0.40f, 0.46f), false);
                case "RF_VoidWater": return (new Color(0.04f, 0.09f, 0.13f), false);
                default:
                    if (key.StartsWith("RF_Model_", StringComparison.Ordinal))
                    {
                        return (new Color(0.36f, 0.40f, 0.46f), false);
                    }
                    return (new Color(0.5f, 0.5f, 0.55f), false);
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
                DrawLoadingScreen(viewW, viewH);
                GUI.matrix = previousMatrix;
                return;
            }

            DrawCastFlashes(viewW, viewH);
            DrawBlindOverlay(viewW, viewH, _simulation.Find(_playerId));
            DrawHud(viewW, viewH);
            DrawCrosshair(viewW, viewH);

            if (_simulation.IsOver)
            {
                DrawResult(viewW, viewH);
            }

            if (_touch.UiVisible && !_paused)
            {
                _touch.Draw();
            }

            if (_showScoreSheet && !_paused && !_simulation.IsOver)
            {
                DrawScoreSheet(viewW);
            }

            if (_paused)
            {
                DrawPause(viewW, viewH);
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

        private void DrawHud(float viewW, float viewH)
        {
            EnsureHudTextures();
            bool interactive = !_paused && !_simulation.IsOver;

            if (interactive)
            {
                if (GUI.Button(new Rect(HudScreenMargin, HudScreenMargin, HudCornerButtonWidth, HudCornerButtonHeight),
                        "MENU", _hudPillButton!))
                {
                    _sfx?.Play(SfxKind.UiClick, 0.35f, 0.03f);
                    _pendingPause = true;
                }

                Rect scoreRect = new Rect(viewW - HudScreenMargin - HudCornerButtonWidth, HudScreenMargin,
                    HudCornerButtonWidth, HudCornerButtonHeight);
                if (GUI.Button(scoreRect, _showScoreSheet ? "CLOSE" : "SCORE",
                        _showScoreSheet ? _hudPillButtonOpen! : _hudPillButton!))
                {
                    ToggleScoreSheet();
                }
            }

            CombatantState? player = _simulation.Find(_playerId);
            if (player is not null)
            {
                float hudW = ResolveHudWidth(viewW);
                float x = viewW * 0.5f - hudW * 0.5f;
                float previewHeight = hudW * (WeaponPreviewHeight / (float)WeaponPreviewWidth);
                float fuelY = viewH - HudBottomMargin - HudFuelHeight;
                float healthY = fuelY - HudBarGap - HudHealthHeight;
                float previewY = healthY - HudPreviewGap - previewHeight;

                DrawWeaponPreview(new Rect(x, previewY, hudW, previewHeight), player);

                float healthNorm = player.Health.MaxHealth > 0f
                    ? Mathf.Clamp01(player.Health.CurrentHealth / player.Health.MaxHealth)
                    : 0f;
                float fuelNorm = player.Jetpack.Capacity > 0f
                    ? Mathf.Clamp01(player.Jetpack.Fuel / player.Jetpack.Capacity)
                    : 0f;

                Color healthFill = HudHealthColor(healthNorm);
                if (healthNorm < 0.28f && player.IsAlive)
                {
                    healthFill = Color.Lerp(healthFill, Color.white, 0.18f + 0.18f * Mathf.Sin(Time.unscaledTime * 9f));
                }

                DrawHudBar(new Rect(x, healthY, hudW, HudHealthHeight), healthNorm, healthFill,
                    $"HEALTH  {Mathf.CeilToInt(player.Health.CurrentHealth)} / {Mathf.CeilToInt(player.Health.MaxHealth)}",
                    _hudBarTextShadow!, _hudBarText!);
                DrawHudBar(new Rect(x, fuelY, hudW, HudFuelHeight), fuelNorm, ChaosDoomBrand.Cyan,
                    $"FUEL  {Mathf.CeilToInt(player.Jetpack.Fuel)} / {Mathf.CeilToInt(player.Jetpack.Capacity)}",
                    _hudBarTextSmallShadow!, _hudBarTextSmall!);
            }

            if (_bannerRemaining > 0f && !string.IsNullOrEmpty(_bannerText))
            {
                float bannerW = Mathf.Min(520f, viewW - 24f);
                float bannerX = (viewW - bannerW) * 0.5f;
                const float bannerY = 68f;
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
                GUI.Label(new Rect(viewW * 0.5f - 220f, viewH * 0.36f, 440f, 36f), respawn, _centerLabel);
                GUI.color = previous;
            }
        }

        private float ResolveHudWidth(float viewW)
        {
            if (!TouchMode)
            {
                return Mathf.Clamp(viewW * 0.34f, 250f, 420f);
            }

            float target = Mathf.Clamp(viewW * 0.22f, 200f, 320f);
            // Mirror TouchControls.Layout so the centre-bottom column stays
            // between MELEE (left) and A1 (right) with breathing room.
            float meleeX = viewW >= 1400f ? 0.30f * viewW : 0.1375f * viewW + 250f;
            float ability1X = viewW >= 1400f ? 0.705f * viewW : viewW - 438f;
            float gap = (ability1X - 56f) - (meleeX + 54f);
            return Mathf.Max(160f, Mathf.Min(target, gap - 20f));
        }

        private Rect GetCenterHudBounds(float viewW, float viewH)
        {
            float hudW = ResolveHudWidth(viewW);
            float previewHeight = hudW * (WeaponPreviewHeight / (float)WeaponPreviewWidth);
            float totalHeight = previewHeight + HudPreviewGap + HudHealthHeight +
                                HudBarGap + HudFuelHeight + HudBottomMargin;
            return new Rect(viewW * 0.5f - hudW * 0.5f, viewH - totalHeight, hudW, totalHeight);
        }

        private void DrawWeaponPreview(Rect card, CombatantState player)
        {
            // The preview RenderTexture is transparent, so the held weapon
            // floats directly over the scene instead of sitting in a panel.
            Rect previewRect = new Rect(card.x, card.y + 2f,
                card.width, card.height - HudCaptionHeight - 2f);
            if (_weaponPreviewTexture is not null)
            {
                Color previousColor = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(previewRect, _weaponPreviewTexture, ScaleMode.ScaleToFit, true);
                GUI.color = previousColor;
            }

            WeaponState weapon = player.Weapon;
            string slotTag = player.ActiveWeaponSlot == WeaponSlot.Sidearm ? "SIDEARM" : "PRIMARY";
            string state = player.IsSwapping
                ? "RAISING"
                : weapon.IsReloading
                    ? $"RELOAD {weapon.ReloadRemaining:0.0}s"
                    : weapon.Ammo == 0 ? "EMPTY" : string.Empty;
            float captionW = card.width - 20f;
            string caption = $"{slotTag}  ·  {weapon.DisplayName}  ·  {weapon.Ammo}/{weapon.MagazineSize}";
            if (!string.IsNullOrEmpty(state))
            {
                string withState = $"{caption}  ·  {state}";
                string compact = $"{weapon.DisplayName}  ·  {weapon.Ammo}/{weapon.MagazineSize}  ·  {state}";
                string minimal = $"{weapon.Ammo}/{weapon.MagazineSize}  ·  {state}";
                if (_hudWeaponCaption!.CalcSize(new GUIContent(withState)).x <= captionW)
                {
                    caption = withState;
                }
                else if (_hudWeaponCaption.CalcSize(new GUIContent(compact)).x <= captionW)
                {
                    caption = compact;
                }
                else if (_hudWeaponCaption.CalcSize(new GUIContent(minimal)).x <= captionW)
                {
                    caption = minimal;
                }
                else
                {
                    caption = state;
                }
            }

            Color stateTint = Color.white;
            if (_swapFlashRemaining > 0f)
            {
                float flash = Mathf.Clamp01(_swapFlashRemaining / 0.45f);
                stateTint = Color.Lerp(Color.white, new Color(1f, 0.82f, 0.42f, 1f), flash);
            }
            else if (weapon.IsReloading || weapon.Ammo == 0)
            {
                stateTint = new Color(1f, 0.78f, 0.52f, 1f);
            }

            string fitted = Fit(caption, _hudWeaponCaption!, captionW);
            float captionY = card.yMax - HudCaptionHeight - 1f;
            Color previous = GUI.color;
            GUI.color = Color.white;
            GUI.Label(new Rect(card.x + 11f, captionY + 1f, captionW, HudCaptionHeight),
                fitted, _hudWeaponCaptionShadow!);
            GUI.color = stateTint;
            GUI.Label(new Rect(card.x + 10f, captionY, captionW, HudCaptionHeight),
                fitted, _hudWeaponCaption);
            GUI.color = previous;
        }

        private void DrawHudBar(Rect rect, float value, Color fill, string label, GUIStyle shadow, GUIStyle text)
        {
            GUI.DrawTexture(rect, _hudBarBgTex!, ScaleMode.StretchToFill, true);
            const float pad = 3f;
            Rect inner = new Rect(rect.x + pad, rect.y + pad, rect.width - pad * 2f, rect.height - pad * 2f);
            if (value > 0f && _hudBarFillTex is not null)
            {
                float width = Mathf.Min(inner.width, Mathf.Max(4f, inner.width * Mathf.Clamp01(value)));
                Color previous = GUI.color;
                GUI.color = fill;
                GUI.DrawTexture(new Rect(inner.x, inner.y, width, inner.height),
                    _hudBarFillTex, ScaleMode.StretchToFill, true);
                GUI.color = previous;
            }

            Color previousText = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), label, shadow);
            GUI.color = previousText;
            GUI.Label(rect, label, text);
        }

        private static Color HudHealthColor(float normalized)
        {
            if (normalized >= 0.5f)
            {
                return Color.Lerp(ChaosDoomBrand.Amber, ChaosDoomBrand.Positive,
                    Mathf.InverseLerp(0.5f, 0.85f, normalized));
            }
            return Color.Lerp(ChaosDoomBrand.Danger, ChaosDoomBrand.Amber,
                Mathf.InverseLerp(0f, 0.5f, normalized));
        }

        /// <summary>
        /// Flash-bang whiteout for the local player: a pulsing full-screen
        /// wash plus a bright vignette rim and a countdown tag, fading out as
        /// the Blind status expires.
        /// </summary>
        private void DrawBlindOverlay(float viewW, float viewH, CombatantState? player)
        {
            if (player is null || !player.IsAlive || !player.Statuses.IsBlinded) return;

            float remaining = 0f;
            IReadOnlyList<ActiveStatusEffect> active = player.Statuses.Active;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].Kind == StatusEffectKind.Blind && active[i].RemainingSeconds > remaining)
                {
                    remaining = active[i].RemainingSeconds;
                }
            }
            if (remaining <= 0f) remaining = 0.1f;

            Color previous = GUI.color;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f);
            float strength = Mathf.Clamp01(remaining / GrenadeRules.FlashBlindSeconds);
            GUI.color = new Color(1f, 0.99f, 0.94f, (0.30f + 0.16f * pulse) * (0.55f + 0.45f * strength));
            GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);

            EnsureRingTexture();
            if (_ringTexture is not null)
            {
                float size = Mathf.Max(viewW, viewH) * 1.25f;
                GUI.color = new Color(1f, 1f, 0.97f, 0.55f * strength);
                GUI.DrawTexture(new Rect((viewW - size) * 0.5f, (viewH - size) * 0.5f, size, size), _ringTexture);
            }

            GUI.color = new Color(1f, 1f, 1f, 0.92f);
            GUI.Label(new Rect(viewW * 0.5f - 200f, viewH * 0.62f, 400f, 28f),
                $"FLASHED  {remaining:0.0}s", _centerSmall);
            GUI.color = previous;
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

        private void DrawPause(float viewW, float viewH)
        {
            if (_pauseSettings)
            {
                DrawPauseSettings(viewW, viewH);
                return;
            }

            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.62f);
            GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);
            GUI.color = previous;

            GUI.Box(new Rect(cx - 230f, cy - 198f, 460f, 396f), GUIContent.none);
            GUI.Label(new Rect(cx - 210f, cy - 182f, 420f, 42f), "PAUSED", _centerLabel);
            GUI.Label(new Rect(cx - 210f, cy - 136f, 420f, 24f),
                _ffaMode ? "Riftyard  ·  16-Player Free For All" : "Riftyard  ·  4v4 Team Deathmatch",
                _centerSmall);

            if (GUI.Button(new Rect(cx - 150f, cy - 92f, 300f, 50f), "RESUME", _pauseButton))
            {
                _sfx?.Play(SfxKind.UiClick, 0.38f, 0.03f);
                _pendingResume = true;
            }
            if (GUI.Button(new Rect(cx - 150f, cy - 30f, 300f, 50f), "SETTINGS", _pauseButton))
            {
                _sfx?.Play(SfxKind.UiOpen, 0.38f, 0.03f);
                _pauseSettings = true;
            }
            if (GUI.Button(new Rect(cx - 150f, cy + 32f, 300f, 50f), "RESTART MATCH", _pauseButton))
            {
                _sfx?.Play(SfxKind.UiToggle, 0.38f, 0.03f);
                _pendingRestart = true;
            }
            if (GUI.Button(new Rect(cx - 150f, cy + 94f, 300f, 50f), "MAIN MENU", _pauseButton))
            {
                _sfx?.Play(SfxKind.UiBack, 0.38f, 0.03f);
                _pendingExitToMenu = true;
            }
            GUI.Label(new Rect(cx - 210f, cy + 156f, 420f, 22f),
                TouchMode ? "Tap a button to continue" : "Esc  resume",
                _centerSmall);
        }

        private bool PauseSegment(Rect rect, string label, bool selected)
        {
            Color previous = GUI.backgroundColor;
            if (selected) GUI.backgroundColor = new Color(1f, 0.66f, 0.28f, 1f);
            bool clicked = GUI.Button(rect, label, _pauseButton);
            GUI.backgroundColor = previous;
            return clicked;
        }

        private void DrawPauseSettings(float viewW, float viewH)
        {
            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.68f);
            GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);
            GUI.color = previous;

            const float w = 640f;
            const float h = 486f;
            float x = cx - w * 0.5f;
            float y = cy - h * 0.5f;
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUI.Label(new Rect(x + 30f, y + 16f, w - 60f, 40f), "SETTINGS", _centerLabel);
            GUI.Label(new Rect(x + 30f, y + 56f, w - 60f, 22f),
                "Paused match - changes apply immediately", _centerSmall);

            float px = x + 40f;
            float pw = w - 80f;
            float rowY = y + 96f;
            const float rowH = 52f;

            // Graphics preset.
            GUI.Label(new Rect(px, rowY + 8f, 240f, 24f), "GRAPHICS PRESET", _small);
            float gx = px + pw - 292f;
            GraphicsPreset currentGraphics = AppSettings.Graphics;
            for (int i = 0; i <= (int)GraphicsPreset.High; i++)
            {
                GraphicsPreset preset = (GraphicsPreset)i;
                if (PauseSegment(new Rect(gx + i * 100f, rowY, 92f, 38f), AppSettings.DisplayName(preset), preset == currentGraphics))
                {
                    _pendingPauseGraphics = preset;
                }
            }
            rowY += rowH;

            // Aim sensitivity.
            GUI.Label(new Rect(px, rowY + 8f, 240f, 24f), "AIM SENSITIVITY", _small);
            if (PauseSegment(new Rect(px + pw - 190f, rowY, 48f, 38f), "-", false))
            {
                AppSettings.AimSensitivity = Mathf.Clamp(
                    AppSettings.AimSensitivity - 0.1f,
                    AppSettings.MinAimSensitivity,
                    AppSettings.MaxAimSensitivity);
            }
            GUI.Label(new Rect(px + pw - 138f, rowY, 84f, 38f),
                $"{AppSettings.AimSensitivity:0.0}x", _centerSmall);
            if (PauseSegment(new Rect(px + pw - 50f, rowY, 48f, 38f), "+", false))
            {
                AppSettings.AimSensitivity = Mathf.Clamp(
                    AppSettings.AimSensitivity + 0.1f,
                    AppSettings.MinAimSensitivity,
                    AppSettings.MaxAimSensitivity);
            }
            rowY += rowH;

            // Touch button size.
            GUI.Label(new Rect(px, rowY + 8f, 240f, 24f), "BUTTON SIZE", _small);
            if (PauseSegment(new Rect(px + pw - 190f, rowY, 48f, 38f), "-", false))
            {
                AppSettings.TouchButtonScale = Mathf.Clamp(
                    AppSettings.TouchButtonScale - 0.05f,
                    AppSettings.MinTouchButtonScale,
                    AppSettings.MaxTouchButtonScale);
            }
            GUI.Label(new Rect(px + pw - 138f, rowY, 84f, 38f),
                $"{Mathf.RoundToInt(AppSettings.TouchButtonScale * 100f)}%", _centerSmall);
            if (PauseSegment(new Rect(px + pw - 50f, rowY, 48f, 38f), "+", false))
            {
                AppSettings.TouchButtonScale = Mathf.Clamp(
                    AppSettings.TouchButtonScale + 0.05f,
                    AppSettings.MinTouchButtonScale,
                    AppSettings.MaxTouchButtonScale);
            }
            rowY += rowH;

            // Touch button opacity.
            GUI.Label(new Rect(px, rowY + 8f, 240f, 24f), "BUTTON OPACITY", _small);
            if (PauseSegment(new Rect(px + pw - 190f, rowY, 48f, 38f), "-", false))
            {
                AppSettings.TouchButtonOpacity = Mathf.Clamp(
                    AppSettings.TouchButtonOpacity - 0.1f,
                    AppSettings.MinTouchButtonOpacity,
                    AppSettings.MaxTouchButtonOpacity);
            }
            GUI.Label(new Rect(px + pw - 138f, rowY, 84f, 38f),
                $"{Mathf.RoundToInt(AppSettings.TouchButtonOpacity * 100f)}%", _centerSmall);
            if (PauseSegment(new Rect(px + pw - 50f, rowY, 48f, 38f), "+", false))
            {
                AppSettings.TouchButtonOpacity = Mathf.Clamp(
                    AppSettings.TouchButtonOpacity + 0.1f,
                    AppSettings.MinTouchButtonOpacity,
                    AppSettings.MaxTouchButtonOpacity);
            }
            rowY += rowH;

            // Left-handed toggle.
            GUI.Label(new Rect(px, rowY + 8f, 240f, 24f), "LEFT-HANDED LAYOUT", _small);
            bool left = AppSettings.LeftHanded;
            if (PauseSegment(new Rect(px + pw - 160f, rowY, 76f, 38f), "RIGHT", !left))
            {
                AppSettings.LeftHanded = false;
            }
            if (PauseSegment(new Rect(px + pw - 76f, rowY, 76f, 38f), "LEFT", left))
            {
                AppSettings.LeftHanded = true;
            }
            rowY += rowH;

            // Show FPS toggle.
            GUI.Label(new Rect(px, rowY + 8f, 240f, 24f), "SHOW FPS", _small);
            bool showFps = AppSettings.ShowFps;
            if (PauseSegment(new Rect(px + pw - 160f, rowY, 76f, 38f), "OFF", !showFps))
            {
                AppSettings.ShowFps = false;
            }
            if (PauseSegment(new Rect(px + pw - 76f, rowY, 76f, 38f), "ON", showFps))
            {
                AppSettings.ShowFps = true;
            }

            if (GUI.Button(new Rect(cx - 150f, y + h - 58f, 300f, 44f), "BACK", _pauseButton))
            {
                _sfx?.Play(SfxKind.UiBack, 0.38f, 0.03f);
                _pauseSettings = false;
            }
        }

        private void DrawResult(float viewW, float viewH)
        {
            string result;
            if (_simulation.Match.IsFreeForAll)
            {
                int? winnerTeam = _simulation.Match.WinningTeam;
                CombatantState? winner = winnerTeam.HasValue ? _simulation.FindByTeam(winnerTeam.Value) : null;
                result = winner is not null
                    ? $"{winner.Name.ToUpperInvariant()} WINS"
                    : "DRAW";
            }
            else
            {
                result = _simulation.Match.WinningTeam switch
                {
                    TdmMatch.TeamA => "TEAM A WINS",
                    TdmMatch.TeamB => "TEAM B WINS",
                    _ => "DRAW"
                };
            }

            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;
            GUI.Box(new Rect(cx - 230f, cy - 96f, 460f, 184f), GUIContent.none);
            GUI.Label(new Rect(cx - 220f, cy - 84f, 440f, 38f), result, _centerLabel);
            GUI.Label(new Rect(cx - 220f, cy - 44f, 440f, 24f),
                _touch.UiVisible ? "Tap REMATCH to play again" : "Enter or REMATCH for another match",
                _centerSmall);

            if (GUI.Button(new Rect(cx - 196f, cy + 4f, 184f, 48f), "REMATCH", _pauseButton))
            {
                _sfx?.Play(SfxKind.UiOpen, 0.4f, 0.03f);
                _pendingRestart = true;
            }
            if (GUI.Button(new Rect(cx + 12f, cy + 4f, 184f, 48f), "MAIN MENU", _pauseButton))
            {
                _sfx?.Play(SfxKind.UiBack, 0.38f, 0.03f);
                _pendingExitToMenu = true;
            }
            GUI.Label(new Rect(cx - 220f, cy + 62f, 440f, 20f),
                "Esc pauses during a match",
                _centerSmall);
        }

        private void DrawScoreSheet(float viewW)
        {
            float panelWidth = Mathf.Min(ScoreSheetWidth, viewW - 24f);
            float x = viewW - panelWidth - 12f;
            float y = ScoreSheetTop;
            bool ffa = _simulation.Match.IsFreeForAll;
            int count = _simulation.Combatants.Count;
            const float headerY = 54f;
            const float rowsStartY = 78f;
            const float rowHeight = 24f;
            float panelHeight = rowsStartY + count * rowHeight + 10f;
            GUI.DrawTexture(new Rect(x, y, panelWidth, panelHeight), _hudSheetTex!, ScaleMode.StretchToFill, true);

            string summary = ffa
                ? $"FREE FOR ALL  ·  {count} PLAYERS  ·  {FormatClock(_simulation.Match.RemainingSeconds)}"
                : $"TEAM A  {_simulation.Match.TeamAScore}  -  {_simulation.Match.TeamBScore}  TEAM B  ·  {FormatClock(_simulation.Match.RemainingSeconds)}";
            GUI.Label(new Rect(x + 14f, y + 6f, panelWidth - 28f, 24f), "SCORE SHEET", _scoreTitle!);
            GUI.Label(new Rect(x + 14f, y + 29f, panelWidth - 28f, 20f), summary, _small);

            Color previous = GUI.color;
            GUI.color = new Color(ChaosDoomBrand.Amber.r, ChaosDoomBrand.Amber.g, ChaosDoomBrand.Amber.b, 0.85f);
            GUI.DrawTexture(new Rect(x + 14f, y + headerY + 20f, panelWidth - 28f, 1.5f), Texture2D.whiteTexture);
            GUI.color = previous;

            float pad = 14f;
            float col1X = x + pad;
            float col1W = ffa ? 44f : 42f;
            float nameX = col1X + col1W;
            float nameW = 140f;
            float kX = nameX + nameW;
            float kdW = 34f;
            float dX = kX + kdW;
            float dmgX = dX + kdW;
            float dmgW = Mathf.Max(48f, panelWidth - (dmgX - x) - pad);

            float headerLabelY = y + headerY;
            string col1Header = ffa ? "RANK" : "TEAM";
            GUI.Label(new Rect(col1X, headerLabelY, col1W, 20f), col1Header, _scoreHeader!);
            GUI.Label(new Rect(nameX, headerLabelY, nameW, 20f), "HERO", _scoreHeader!);
            GUI.Label(new Rect(kX, headerLabelY, kdW, 20f), "K", _scoreHeaderRight!);
            GUI.Label(new Rect(dX, headerLabelY, kdW, 20f), "D", _scoreHeaderRight!);
            GUI.Label(new Rect(dmgX, headerLabelY, dmgW, 20f), "DMG", _scoreHeaderRight!);

            if (ffa)
            {
                var ranked = new List<CombatantState>(_simulation.Combatants);
                ranked.Sort((a, b) =>
                {
                    int kills = b.Kills.CompareTo(a.Kills);
                    if (kills != 0) return kills;
                    int deaths = a.Deaths.CompareTo(b.Deaths);
                    return deaths != 0 ? deaths : b.DamageDealt.CompareTo(a.DamageDealt);
                });

                for (int i = 0; i < ranked.Count; i++)
                {
                    DrawScoreRow(ranked[i], (i + 1).ToString(), x, y + rowsStartY + i * rowHeight, rowHeight,
                        panelWidth, pad, col1X, col1W, nameX, nameW, kX, dX, kdW, dmgX, dmgW);
                }
                return;
            }

            for (int i = 0; i < count; i++)
            {
                CombatantState c = _simulation.Combatants[i];
                string team = c.Team == TdmMatch.TeamA ? "A" : "B";
                DrawScoreRow(c, team, x, y + rowsStartY + i * rowHeight, rowHeight,
                    panelWidth, pad, col1X, col1W, nameX, nameW, kX, dX, kdW, dmgX, dmgW);
            }
        }

        private void DrawScoreRow(
            CombatantState combatant,
            string firstColumn,
            float panelX,
            float rowY,
            float rowHeight,
            float panelWidth,
            float pad,
            float col1X,
            float col1W,
            float nameX,
            float nameW,
            float kX,
            float dX,
            float kdW,
            float dmgX,
            float dmgW)
        {
            bool local = combatant.Id == _playerId;
            Color previous = GUI.color;
            if (local)
            {
                GUI.color = new Color(ChaosDoomBrand.Amber.r, ChaosDoomBrand.Amber.g, ChaosDoomBrand.Amber.b, 0.14f);
                GUI.DrawTexture(new Rect(panelX + 8f, rowY + 1f, panelWidth - 16f, rowHeight - 2f), Texture2D.whiteTexture);
            }
            GUI.color = previous;

            GUIStyle rowStyle = local ? _scoreRowLocal! : _scoreRow!;
            GUIStyle numberStyle = local ? _scoreRowLocalRight! : _scoreRowRight!;
            GUI.Label(new Rect(col1X, rowY, col1W, rowHeight), firstColumn, rowStyle);
            GUI.Label(new Rect(nameX, rowY, nameW, rowHeight), Fit(combatant.Name, rowStyle, nameW - 4f), rowStyle);
            GUI.Label(new Rect(kX, rowY, kdW, rowHeight), combatant.Kills.ToString(), numberStyle);
            GUI.Label(new Rect(dX, rowY, kdW, rowHeight), combatant.Deaths.ToString(), numberStyle);
            GUI.Label(new Rect(dmgX, rowY, dmgW, rowHeight), $"{combatant.DamageDealt:0}", numberStyle);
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

        // ------------------------------------------------------------------
        // Branded pre-ready loading / error screen
        // ------------------------------------------------------------------

        private static readonly string[] LoadingTips =
        {
            "Cook grenades by holding the throw key, then release to arc them over cover.",
            "Hold V to charge a heavy Rift Fist - light combos keep pressure on.",
            "Aim for the head: every hero shares the same hitbox rules and headshot bonus.",
            "Jetpack fuel refills on the ground. Bait a jump, then drop and re-engage.",
            "The air slam hits everything beneath you - save it for crowded platforms."
        };

        private void EnsureLoadingStyles()
        {
            if (_loadingCardStyle is not null) return;

            _loadingArt = ChaosDoomBrand.TryLoadLoadingArt();
            Texture2D? prototypeLogo = ChaosDoomBrand.TryLoadLogo();
            if (prototypeLogo is not null)
            {
                _loadingLogo = prototypeLogo;
                _loadingLogoOwned = false;
            }
            else
            {
                _loadingLogo = ChaosDoomBrand.CreateEmblem(256);
                _loadingLogoOwned = true;
            }

            _loadingBottomFade = ChaosDoomBrand.MakeVerticalGradient(64,
                new Color(ChaosDoomBrand.Ink.r, ChaosDoomBrand.Ink.g, ChaosDoomBrand.Ink.b, 0f),
                new Color(ChaosDoomBrand.Ink.r, ChaosDoomBrand.Ink.g, ChaosDoomBrand.Ink.b, 0.98f));
            _loadingGlowAmber = ChaosDoomBrand.MakeRadialGlow(128,
                new Color(ChaosDoomBrand.Amber.r, ChaosDoomBrand.Amber.g, ChaosDoomBrand.Amber.b, 0.85f));
            _loadingGlowCyan = ChaosDoomBrand.MakeRadialGlow(128,
                new Color(ChaosDoomBrand.Cyan.r, ChaosDoomBrand.Cyan.g, ChaosDoomBrand.Cyan.b, 0.80f));
            _loadingBg = ChaosDoomBrand.MakeVerticalGradient(64,
                ChaosDoomBrand.Ink,
                new Color(0.030f, 0.048f, 0.082f, 1f));
            _loadingVignette = ChaosDoomBrand.MakeVignette(128, 0.66f);
            _loadingGrid = ChaosDoomBrand.MakeGrid(64, 0.055f);
            _loadingHazard = ChaosDoomBrand.MakeStripes(32, 8,
                new Color(ChaosDoomBrand.Amber.r, ChaosDoomBrand.Amber.g, ChaosDoomBrand.Amber.b, 0.88f));
            _loadingSegOn = ChaosDoomBrand.MakeRounded(24, 5f, 0f,
                new Color(ChaosDoomBrand.AmberHot.r, ChaosDoomBrand.AmberHot.g, ChaosDoomBrand.AmberHot.b, 1f),
                new Color(ChaosDoomBrand.AmberHot.r, ChaosDoomBrand.AmberHot.g, ChaosDoomBrand.AmberHot.b, 1f));
            _loadingSegCyan = ChaosDoomBrand.MakeRounded(24, 5f, 0f,
                new Color(ChaosDoomBrand.Cyan.r, ChaosDoomBrand.Cyan.g, ChaosDoomBrand.Cyan.b, 1f),
                new Color(ChaosDoomBrand.Cyan.r, ChaosDoomBrand.Cyan.g, ChaosDoomBrand.Cyan.b, 1f));
            _loadingSegOff = ChaosDoomBrand.MakeRounded(24, 5f, 0f,
                new Color(0.18f, 0.23f, 0.32f, 0.55f),
                new Color(0.18f, 0.23f, 0.32f, 0.55f));
            _loadingCardTex = ChaosDoomBrand.MakeRounded(64, 18f, 1.5f,
                new Color(0.050f, 0.068f, 0.105f, 0.86f),
                new Color(0.42f, 0.52f, 0.66f, 0.36f));

            _loadingCardStyle = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(18, 18, 18, 18),
                padding = new RectOffset(20, 20, 16, 16),
                normal = { background = _loadingCardTex }
            };
            _loadingWordChaos = new GUIStyle(GUI.skin.label)
            {
                fontSize = 58,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = ChaosDoomBrand.Cream }
            };
            _loadingWordDoom = new GUIStyle(_loadingWordChaos)
            {
                normal = { textColor = ChaosDoomBrand.Amber }
            };
            _loadingWordShadow = new GUIStyle(_loadingWordChaos)
            {
                normal = { textColor = new Color(0f, 0f, 0f, 0.55f) }
            };
            _loadingTagline = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.86f, 0.92f, 0.98f, 0.95f) }
            };
            _loadingStatus = new GUIStyle(GUI.skin.label)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = ChaosDoomBrand.Cream }
            };
            _loadingStatusCenter = new GUIStyle(_loadingStatus)
            {
                fontSize = 20,
                alignment = TextAnchor.MiddleCenter
            };
            _loadingDetailCenter = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                wordWrap = false,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = ChaosDoomBrand.Muted }
            };
            _loadingTipTag = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = ChaosDoomBrand.Amber }
            };
            _loadingTipText = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                wordWrap = true,
                normal = { textColor = ChaosDoomBrand.Cream }
            };
            _loadingErrorHeading = new GUIStyle(GUI.skin.label)
            {
                fontSize = 25,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = ChaosDoomBrand.Danger }
            };
            _loadingErrorText = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                wordWrap = true,
                normal = { textColor = ChaosDoomBrand.Cream }
            };
            _loadingCornerLeft = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(ChaosDoomBrand.Muted.r, ChaosDoomBrand.Muted.g, ChaosDoomBrand.Muted.b, 0.85f) }
            };
            _loadingCornerRight = new GUIStyle(_loadingCornerLeft)
            {
                alignment = TextAnchor.MiddleRight
            };
        }

        private static void DrawLoadingCover(Rect rect, Texture2D texture)
        {
            float texAspect = texture.width / (float)texture.height;
            float rectAspect = rect.width / Mathf.Max(1f, rect.height);
            Rect coords;
            if (texAspect > rectAspect)
            {
                float w = rectAspect / texAspect;
                coords = new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            else
            {
                float h = texAspect / rectAspect;
                coords = new Rect(0f, (1f - h) * 0.5f, 1f, h);
            }

            GUI.DrawTextureWithTexCoords(rect, texture, coords, true);
        }

        private void DrawLoadingSweep(float barX, float barY, float barW)
        {
            const int segmentCount = 18;
            const float gap = 6f;
            float segW = Mathf.Max(1f, (barW - gap * (segmentCount - 1)) / segmentCount);
            float sweep = Mathf.Repeat(Time.unscaledTime * 0.85f, 1.55f) / 1.55f;
            for (int i = 0; i < segmentCount; i++)
            {
                float segPos = (i + 0.5f) / segmentCount;
                float lit = Mathf.Clamp01(1f - (sweep - segPos) * 1.4f);
                if (sweep < segPos) lit = 0f;
                bool cool = i < segmentCount / 2;
                Texture2D? tex = lit > 0.02f ? (cool ? _loadingSegCyan : _loadingSegOn) : _loadingSegOff;
                if (tex is null) continue;
                Color segColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, lit > 0.02f ? Mathf.Lerp(0.35f, 1f, lit) : 0.75f);
                GUI.DrawTexture(new Rect(barX + i * (segW + gap), barY, segW, 8f), tex);
                GUI.color = segColor;
            }
        }

        private void DrawLoadingScreen(float viewW, float viewH)
        {
            EnsureLoadingStyles();

            bool hasArt = _loadingArt is not null;
            if (hasArt)
            {
                // Prototype loading key art (logo + cast) with a bottom scrim for
                // the live progress bar, status line and rotating gameplay tip.
                DrawLoadingCover(new Rect(0f, 0f, viewW, viewH), _loadingArt!);
                if (_loadingBottomFade is not null)
                {
                    GUI.DrawTexture(new Rect(0f, viewH * 0.60f, viewW, viewH * 0.40f), _loadingBottomFade);
                }

                if (_loadingVignette is not null)
                {
                    Color previous = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, 0.70f);
                    GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), _loadingVignette);
                    GUI.color = previous;
                }
            }
            else
            {
                // Fallback: deep ink backdrop with warm and cool brand glows, a
                // faint grid and a vignette so the generated lockup sits center frame.
                if (_loadingBg is not null)
                {
                    GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), _loadingBg);
                }
                else
                {
                    Color previous = GUI.color;
                    GUI.color = ChaosDoomBrand.Ink;
                    GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);
                    GUI.color = previous;
                }

                DrawLoadingGlow(new Rect(-viewH * 0.42f, viewH * 0.28f, viewH * 1.05f, viewH * 1.05f), _loadingGlowAmber, 0.32f);
                DrawLoadingGlow(new Rect(viewW - viewH * 0.60f, -viewH * 0.42f, viewH * 1.05f, viewH * 1.05f), _loadingGlowCyan, 0.24f);

                if (_loadingGrid is not null)
                {
                    Color previous = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, 0.50f);
                    GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, viewW, viewH), _loadingGrid,
                        new Rect(0f, 0f, viewW / 64f, viewH / 64f));
                    GUI.color = previous;
                }

                if (_loadingVignette is not null)
                {
                    GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), _loadingVignette);
                }

                DrawLoadingStripes(new Rect(0f, 0f, viewW, 5f), 0.90f);
                DrawLoadingStripes(new Rect(0f, viewH - 5f, viewW, 5f), 0.90f);
            }

            bool hasError = _loadError is not null;
            float cx = viewW * 0.5f;
            float barW = Mathf.Min(560f, viewW - 120f);
            float barX = cx - barW * 0.5f;

            // Centered emblem + wordmark fallback lockup when no art is present.
            float logoSize = Mathf.Clamp(viewH * 0.19f, 96f, 136f);
            const float wordW = 248f;
            float lockupW = logoSize + 22f + wordW;
            float lockupX = cx - lockupW * 0.5f;
            float lockupY = viewH * 0.22f;

            if (!hasArt)
            {
                if (_loadingLogo is not null)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 1.6f);
                    if (_loadingGlowAmber is not null)
                    {
                        Color previous = GUI.color;
                        GUI.color = new Color(1f, 1f, 1f, 0.40f + 0.18f * pulse);
                        float pad = logoSize * 0.62f;
                        GUI.DrawTexture(new Rect(lockupX - pad, lockupY - pad, logoSize + pad * 2f, logoSize + pad * 2f),
                            _loadingGlowAmber);
                        GUI.color = previous;
                    }

                    GUI.DrawTexture(new Rect(lockupX, lockupY, logoSize, logoSize), _loadingLogo, ScaleMode.ScaleToFit, true);
                }

                float textX = lockupX + logoSize + 22f;
                float textY = lockupY + logoSize * 0.5f - 64f;
                GUI.Label(new Rect(textX + 2f, textY + 4f, wordW, 60f), "CHAOS", _loadingWordShadow!);
                GUI.Label(new Rect(textX, textY, wordW, 60f), "CHAOS", _loadingWordChaos!);
                GUI.Label(new Rect(textX + 2f, textY + 56f, wordW, 60f), "DOOM", _loadingWordShadow!);
                GUI.Label(new Rect(textX, textY + 52f, wordW, 60f), "DOOM", _loadingWordDoom!);

                GUI.Label(new Rect(0f, lockupY + logoSize + 10f, viewW, 22f),
                    ChaosDoomBrand.Tagline, _loadingTagline!);
            }

            float barY = hasArt ? viewH - 82f : lockupY + logoSize + 62f;

            if (hasError)
            {
                if (hasArt)
                {
                    Color fadePrevious = GUI.color;
                    GUI.color = new Color(0f, 0f, 0f, 0.58f);
                    GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);
                    GUI.color = fadePrevious;
                }

                // Branded error card replacing the progress area.
                float errW = Mathf.Min(720f, viewW - 80f);
                float errH = 154f;
                float errY = hasArt ? viewH * 0.5f - errH * 0.5f : barY - 4f;
                var errRect = new Rect(cx - errW * 0.5f, errY, errW, errH);
                GUI.Box(errRect, GUIContent.none, _loadingCardStyle!);

                Color previous = GUI.color;
                GUI.color = ChaosDoomBrand.Danger;
                GUI.DrawTexture(new Rect(errRect.x + 20f, errRect.y + 20f, 5f, errH - 40f), Texture2D.whiteTexture);
                GUI.color = previous;

                GUI.Label(new Rect(errRect.x + 40f, errRect.y + 18f, errW - 64f, 32f),
                    "COULD NOT LOAD CONTENT", _loadingErrorHeading!);
                GUI.Label(new Rect(errRect.x + 40f, errRect.y + 56f, errW - 64f, 56f),
                    _loadError ?? "Unknown content error.", _loadingErrorText!);
                GUI.Label(new Rect(errRect.x + 40f, errRect.y + errH - 34f, errW - 64f, 20f),
                    "Verify StreamingAssets/Data is present, then restart the game.", _loadingCornerLeft!);
            }
            else if (hasArt)
            {
                // Prototype-style gameplay tip card above the progress bar.
                float cardW = Mathf.Min(700f, viewW - 72f);
                float cardH = 68f;
                var cardRect = new Rect(cx - cardW * 0.5f, viewH - 160f, cardW, cardH);
                GUI.Box(cardRect, GUIContent.none, _loadingCardStyle!);

                Color previous = GUI.color;
                GUI.color = ChaosDoomBrand.Amber;
                GUI.DrawTexture(new Rect(cardRect.x + 16f, cardRect.y + 12f, 4f, cardH - 24f), Texture2D.whiteTexture);
                GUI.color = previous;

                int tipIndex = Mathf.FloorToInt(Time.unscaledTime / 4.5f) % LoadingTips.Length;
                GUI.Label(new Rect(cardRect.x + 32f, cardRect.y + 8f, cardW - 48f, 16f), "GAMEPLAY TIP", _loadingTipTag!);
                GUI.Label(new Rect(cardRect.x + 32f, cardRect.y + 24f, cardW - 48f, 40f),
                    LoadingTips[tipIndex], _loadingTipText!);

                DrawLoadingSweep(barX, barY, barW);

                int dots = 1 + Mathf.FloorToInt(Time.unscaledTime * 2f) % 3;
                string loadingText = "LOADING ASSETS" + new string('.', dots);
                GUI.Label(new Rect(0f, barY + 16f, viewW, 26f), loadingText, _loadingStatusCenter!);
            }
            else
            {
                DrawLoadingSweep(barX, barY, barW);

                float statusY = barY + 26f;
                GUI.Label(new Rect(0f, statusY, viewW, 28f), "PREPARING RIFTYARD ARENA", _loadingStatusCenter!);
                GUI.Label(new Rect(0f, statusY + 28f, viewW, 22f),
                    "Loading arenas, heroes, weapons and abilities...", _loadingDetailCenter!);

                // Rotating field note card near the bottom.
                float cardW = Mathf.Min(700f, viewW - 72f);
                float cardH = 86f;
                var cardRect = new Rect(cx - cardW * 0.5f, viewH - 128f, cardW, cardH);
                GUI.Box(cardRect, GUIContent.none, _loadingCardStyle!);

                Color previous = GUI.color;
                GUI.color = ChaosDoomBrand.Amber;
                GUI.DrawTexture(new Rect(cardRect.x + 20f, cardRect.y + 20f, 4f, cardH - 40f), Texture2D.whiteTexture);
                GUI.color = previous;

                int tipIndex = Mathf.FloorToInt(Time.unscaledTime / 4.5f) % LoadingTips.Length;
                GUI.Label(new Rect(cardRect.x + 38f, cardRect.y + 16f, cardW - 60f, 16f), "GAMEPLAY TIP", _loadingTipTag!);
                GUI.Label(new Rect(cardRect.x + 38f, cardRect.y + 36f, cardW - 60f, 40f),
                    LoadingTips[tipIndex], _loadingTipText!);
            }

            GUI.Label(new Rect(28f, viewH - 34f, 360f, 18f),
                "CHAOS DOOM  /  " + ChaosDoomBrand.VersionLabel, _loadingCornerLeft!);
            GUI.Label(new Rect(viewW - 388f, viewH - 34f, 360f, 18f),
                "RIFTYARD ARENA  /  HOTSPOT LAN - NO INTERNET", _loadingCornerRight!);
        }

        private static void DrawLoadingGlow(Rect rect, Texture2D? texture, float alpha)
        {
            if (texture is null) return;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(rect, texture);
            GUI.color = previous;
        }

        private void DrawLoadingStripes(Rect rect, float alpha)
        {
            if (_loadingHazard is null) return;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(rect, _loadingHazard, new Rect(0f, 0f, rect.width / 22f, 1f));
            GUI.color = previous;
        }

        private void OnDestroy()
        {
            StopNetworkedSession();
            StopMatchAudio();
            if (_weaponPreviewCamera is not null)
            {
                _weaponPreviewCamera.targetTexture = null;
                _weaponPreviewCamera = null;
            }
            if (_weaponPreviewTexture is not null)
            {
                _weaponPreviewTexture.Release();
                Destroy(_weaponPreviewTexture);
                _weaponPreviewTexture = null;
            }
            if (_weaponPreviewRig is not null)
            {
                Destroy(_weaponPreviewRig);
                _weaponPreviewRig = null;
            }
            _weaponPreviewPivot = null;
            _weaponPreviewModelRoot = null;
            _weaponPreviewInstance = null;
            DestroyLoadingTexture(ref _hudBarBgTex);
            DestroyLoadingTexture(ref _hudBarFillTex);
            DestroyLoadingTexture(ref _hudButtonNormal);
            DestroyLoadingTexture(ref _hudButtonHover);
            DestroyLoadingTexture(ref _hudButtonActive);
            DestroyLoadingTexture(ref _hudButtonOpenNormal);
            DestroyLoadingTexture(ref _hudButtonOpenHover);
            DestroyLoadingTexture(ref _hudButtonOpenActive);
            DestroyLoadingTexture(ref _hudSheetTex);
            if (_loadingLogoOwned) DestroyLoadingTexture(ref _loadingLogo);
            DestroyLoadingTexture(ref _loadingGlowAmber);
            DestroyLoadingTexture(ref _loadingGlowCyan);
            DestroyLoadingTexture(ref _loadingBg);
            DestroyLoadingTexture(ref _loadingVignette);
            DestroyLoadingTexture(ref _loadingGrid);
            DestroyLoadingTexture(ref _loadingHazard);
            DestroyLoadingTexture(ref _loadingSegOn);
            DestroyLoadingTexture(ref _loadingSegCyan);
            DestroyLoadingTexture(ref _loadingSegOff);
            DestroyLoadingTexture(ref _loadingCardTex);
            DestroyLoadingTexture(ref _loadingBottomFade);
        }

        private static void DestroyLoadingTexture(ref Texture2D? texture)
        {
            if (texture is not null) Destroy(texture);
            texture = null;
        }

        private void EnsureStyles()
        {
            if (_label is not null) return;
            EnsureHudTextures();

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

            _fpsLabel = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                normal = { textColor = new Color(1f, 0.9f, 0.78f) }
            };

            _bannerStyle = new GUIStyle(_small)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false
            };

            _pauseButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold
            };

            _hudPillButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(18, 18, 12, 12),
                padding = new RectOffset(8, 8, 4, 4),
                normal = { background = _hudButtonNormal!, textColor = ChaosDoomBrand.Cream },
                hover = { background = _hudButtonHover!, textColor = Color.white },
                active = { background = _hudButtonActive!, textColor = Color.white }
            };

            _hudPillButtonOpen = new GUIStyle(_hudPillButton)
            {
                normal = { background = _hudButtonOpenNormal!, textColor = ChaosDoomBrand.Ink },
                hover = { background = _hudButtonOpenHover!, textColor = ChaosDoomBrand.Ink },
                active = { background = _hudButtonOpenActive!, textColor = ChaosDoomBrand.Ink }
            };

            _hudBarText = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = ChaosDoomBrand.Cream }
            };

            _hudBarTextShadow = new GUIStyle(_hudBarText)
            {
                fontStyle = FontStyle.Normal,
                normal = { textColor = new Color(0f, 0f, 0f, 0.55f) }
            };

            _hudBarTextSmall = new GUIStyle(_hudBarText)
            {
                fontSize = 14
            };

            _hudBarTextSmallShadow = new GUIStyle(_hudBarTextSmall)
            {
                fontStyle = FontStyle.Normal,
                normal = { textColor = new Color(0f, 0f, 0f, 0.55f) }
            };

            _hudWeaponCaption = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = new Color(1f, 0.90f, 0.70f) }
            };

            _hudWeaponCaptionShadow = new GUIStyle(_hudWeaponCaption)
            {
                fontStyle = FontStyle.Normal,
                normal = { textColor = new Color(0f, 0f, 0f, 0.78f) }
            };

            _scoreTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                normal = { textColor = ChaosDoomBrand.AmberHot }
            };

            _scoreHeader = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                normal = { textColor = ChaosDoomBrand.Muted }
            };

            _scoreHeaderRight = new GUIStyle(_scoreHeader)
            {
                alignment = TextAnchor.MiddleRight
            };

            _scoreRow = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = new Color(0.88f, 0.91f, 0.96f) }
            };

            _scoreRowRight = new GUIStyle(_scoreRow)
            {
                alignment = TextAnchor.MiddleRight
            };

            _scoreRowLocal = new GUIStyle(_scoreRow)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = ChaosDoomBrand.AmberHot }
            };

            _scoreRowLocalRight = new GUIStyle(_scoreRowLocal)
            {
                alignment = TextAnchor.MiddleRight
            };
        }

        private void EnsureHudTextures()
        {
            if (_hudTexturesReady) return;
            _hudTexturesReady = true;

            _hudSheetTex = ChaosDoomBrand.MakeGlossyRounded(64, 18f, 1.6f,
                new Color(0.072f, 0.098f, 0.154f, 0.95f),
                new Color(0.026f, 0.038f, 0.066f, 0.97f),
                new Color(0.38f, 0.50f, 0.66f, 0.52f), 0.08f);
            _hudBarBgTex = ChaosDoomBrand.MakeGlossyRounded(64, 11f, 1.6f,
                new Color(0.065f, 0.088f, 0.135f, 0.90f),
                new Color(0.022f, 0.032f, 0.055f, 0.94f),
                new Color(0.42f, 0.54f, 0.70f, 0.46f), 0.08f);
            _hudBarFillTex = ChaosDoomBrand.MakeGlossyRounded(64, 9f, 0f,
                Color.white, new Color(0.76f, 0.76f, 0.76f, 1f), Color.white, 0.22f);

            _hudButtonNormal = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 1.5f,
                new Color(0.115f, 0.155f, 0.235f, 0.96f),
                new Color(0.050f, 0.070f, 0.115f, 0.98f),
                new Color(0.42f, 0.53f, 0.68f, 0.48f), 0.14f);
            _hudButtonHover = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 2f,
                new Color(0.170f, 0.220f, 0.320f, 1f),
                new Color(0.075f, 0.100f, 0.160f, 1f),
                new Color(ChaosDoomBrand.Amber.r, ChaosDoomBrand.Amber.g, ChaosDoomBrand.Amber.b, 0.92f), 0.18f);
            _hudButtonActive = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 2f,
                new Color(0.220f, 0.260f, 0.340f, 1f),
                new Color(0.110f, 0.130f, 0.190f, 1f),
                new Color(ChaosDoomBrand.AmberHot.r, ChaosDoomBrand.AmberHot.g, ChaosDoomBrand.AmberHot.b, 0.96f), 0.18f);

            _hudButtonOpenNormal = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 2f,
                new Color(0.240f, 0.800f, 0.900f, 0.98f),
                new Color(0.100f, 0.520f, 0.680f, 1f),
                new Color(0.780f, 0.980f, 1f, 0.96f), 0.24f);
            _hudButtonOpenHover = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 2f,
                new Color(0.320f, 0.860f, 0.960f, 1f),
                new Color(0.140f, 0.600f, 0.760f, 1f),
                new Color(0.94f, 1f, 1f, 1f), 0.26f);
            _hudButtonOpenActive = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 2f,
                new Color(0.170f, 0.700f, 0.800f, 1f),
                new Color(0.070f, 0.430f, 0.570f, 1f),
                new Color(0.700f, 0.950f, 1f, 1f), 0.18f);
        }

        private static string FormatClock(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
