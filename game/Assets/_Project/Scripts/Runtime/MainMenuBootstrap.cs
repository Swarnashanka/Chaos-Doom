#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Networking;
using ChaosDoom.Core.Simulation;
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Front-end menu for the prototype. Runs before a match starts, shows the
    /// Riftyard arena as a slowly orbiting backdrop and lays out a branded
    /// landscape UI in the same 720-unit-tall logical space as the HUD and touch
    /// controls. Portrait viewports get a rotate prompt.
    ///
    /// The visual identity lives in <see cref="ChaosDoomBrand"/>: the segmented
    /// ring and chaos-star emblem, the ink/amber/cyan palette and the generated
    /// glass surfaces. Launch switches used by the headless/network paths
    /// (<c>-chaosMode</c>, <c>-chaosHost</c>, <c>-chaosClient</c>,
    /// <c>-chaosServer</c>, <c>-chaosLanHost</c>, <c>-chaosLanClient</c> or
    /// <c>-chaosSkipMenu</c>) bypass this menu and boot straight into a match.
    /// </summary>
    [DefaultExecutionOrder(-1010)]
    public sealed class MainMenuBootstrap : MonoBehaviour
    {
        private enum MenuPage
        {
            Main,
            Settings,
            Lan
        }

        private enum SettingsCategory
        {
            Graphics,
            Controls,
            Audio,
            InMatch
        }

        private const float LogicalHeight = TouchControls.LogicalHeight;

        private static readonly Color Cream = ChaosDoomBrand.Cream;
        private static readonly Color Amber = ChaosDoomBrand.Amber;
        private static readonly Color Cyan = ChaosDoomBrand.Cyan;
        private static readonly Color Muted = ChaosDoomBrand.Muted;
        private static readonly Color Dark = ChaosDoomBrand.Ink;
        private static readonly Color Hot = ChaosDoomBrand.AmberHot;

        private MenuPage _page = MenuPage.Main;
        private SettingsCategory _settingsCategory = SettingsCategory.Graphics;
        private bool _inMatch;
        private GameObject? _matchObject;
        private GameObject? _backdrop;
        private Camera? _camera;
        private ProceduralSfx? _sfx;
        private Vector2 _logicalMouse;
        private int _hoverCounter;
        private int _hoverCandidate;
        private int _lastHoverId;

        private bool _pendingPlay;
        private bool _pendingQuit;
        private GraphicsPreset? _pendingGraphics;
        private string _pendingRole = "offline";

        private int _selectedModeIndex;
        private string _selectedHeroId = MatchLaunchSettings.DefaultHero;
        private float _durationSeconds = MatchLaunchSettings.DefaultDurationSeconds;
        private string _sessionName = string.Empty;
        private string _lanHostAddress = string.Empty;
        private string _lanMessage = string.Empty;
        private bool _lanHasFailure;
        private bool _lanDiscoveryStarted;
        private float _nextLanScanTime;
        private readonly List<LanDiscoveredHost> _lanHosts = new();
        private HeroCatalogData? _heroCatalog;

        private Texture2D? _logoEmblem;
        private bool _logoOwned;
        private Texture2D? _keyArt;
        private Texture2D? _leftFade;
        private Texture2D? _glowAmber;
        private Texture2D? _glowCyan;
        private Texture2D? _vignette;
        private Texture2D? _bottomFade;
        private Texture2D? _grid;
        private Texture2D? _hazard;
        private Texture2D? _dotTex;
        private Texture2D? _panelTex;
        private Texture2D? _cardTex;
        private Texture2D? _cardSelectedTex;
        private Texture2D? _pillTex;
        private Texture2D? _amberSolid;
        private Texture2D? _cyanSolid;
        private Texture2D? _creamSolid;
        private Texture2D? _dividerAmber;
        private Texture2D? _dividerCyan;
        private Texture2D? _btnNormal;
        private Texture2D? _btnHover;
        private Texture2D? _btnActive;
        private Texture2D? _btnPrimary;
        private Texture2D? _btnPrimaryHover;
        private Texture2D? _btnPrimaryActive;
        private Texture2D? _btnCyan;
        private Texture2D? _btnCyanHover;
        private Texture2D? _btnCyanActive;
        private Texture2D? _btnGhost;
        private Texture2D? _btnGhostHover;
        private Texture2D? _btnSelected;
        private Texture2D? _inputTex;
        private Texture2D? _inputFocusTex;
        private Texture2D? _railScrim;
        private Texture2D? _topFade;
        private Texture2D? _playNormal;
        private Texture2D? _playHover;
        private Texture2D? _playActive;
        private Texture2D? _tileNormal;
        private Texture2D? _tileHover;
        private Texture2D? _tileActive;
        private Texture2D? _tileSelected;
        private Texture2D? _hudPlateTex;
        private Texture2D? _avatarTex;
        private Texture2D? _barTex;
        private Texture2D? _iconPlay;
        private Texture2D? _iconUser;
        private Texture2D? _iconCrosshair;
        private Texture2D? _iconGamepad;
        private Texture2D? _iconSliders;
        private Texture2D? _iconWifi;
        private Texture2D? _iconPower;
        private Texture2D? _iconGear;
        private Texture2D? _iconLeft;
        private Texture2D? _iconRight;
        private Texture2D? _iconClock;
        private Texture2D? _iconShield;
        private Texture2D? _iconStar;

        private GUIStyle? _titleCream;
        private GUIStyle? _titleAmber;
        private GUIStyle? _titleShadow;
        private GUIStyle? _heading;
        private GUIStyle? _subheading;
        private GUIStyle? _subheadingSmall;
        private GUIStyle? _eyebrow;
        private GUIStyle? _tagline;
        private GUIStyle? _body;
        private GUIStyle? _bodyWrap;
        private GUIStyle? _bodyMuted;
        private GUIStyle? _bodyMutedWrap;
        private GUIStyle? _small;
        private GUIStyle? _smallCaps;
        private GUIStyle? _key;
        private GUIStyle? _value;
        private GUIStyle? _centerLabel;
        private GUIStyle? _centerValue;
        private GUIStyle? _centerSmall;
        private GUIStyle? _primaryButton;
        private GUIStyle? _primaryButtonSmall;
        private GUIStyle? _primaryCaption;
        private GUIStyle? _button;
        private GUIStyle? _buttonSmall;
        private GUIStyle? _selectedButton;
        private GUIStyle? _selectedButtonSmall;
        private GUIStyle? _cyanButton;
        private GUIStyle? _ghostButton;
        private GUIStyle? _lanButton;
        private GUIStyle? _invisibleButton;
        private GUIStyle? _cardBox;
        private GUIStyle? _cardSelectedBox;
        private GUIStyle? _panelBox;
        private GUIStyle? _pillBox;
        private GUIStyle? _pillLabel;
        private GUIStyle? _textField;
        private GUIStyle? _heroName;
        private GUIStyle? _heroRole;
        private GUIStyle? _statValue;
        private GUIStyle? _statLabel;
        private GUIStyle? _modeTitle;
        private GUIStyle? _modeSub;
        private GUIStyle? _presetName;
        private GUIStyle? _presetNameSelected;
        private GUIStyle? _hintCyan;
        private GUIStyle? _footer;
        private GUIStyle? _buttonHint;
        private GUIStyle? _tileButton;
        private GUIStyle? _playButtonStyle;
        private GUIStyle? _modeButton;
        private GUIStyle? _modeSelectedButton;
        private GUIStyle? _tileLabel;
        private GUIStyle? _tileSub;
        private GUIStyle? _playTitle;
        private GUIStyle? _playCaption;
        private GUIStyle? _profileName;
        private GUIStyle? _profileLevel;
        private GUIStyle? _profileXp;
        private GUIStyle? _hudPlateBox;
        private GUIStyle? _eyebrowAmber;
        private GUIStyle? _heroPlateName;
        private GUIStyle? _heroPlateRole;
        private GUIStyle? _heroPlateStats;
        private bool _stylesReady;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!AppFlow.MenuEnabled) return;
            if (FindAnyObjectByType<MainMenuBootstrap>() is not null) return;
            if (FindAnyObjectByType<MatchBootstrap>() is not null) return;

            var root = new GameObject("Chaos Doom Menu");
            root.AddComponent<MainMenuBootstrap>();
        }

        public bool InMatch => _inMatch;
        public bool MenuVisible => !_inMatch;

        private void Awake()
        {
            AppSettings.Initialize();
            _sfx = ProceduralSfx.Instance;
            _sfx?.PlayLoop(SfxKind.MenuMusic, 0.30f);
            _selectedModeIndex = MatchLaunchSettings.IndexOfGameMode(MatchLaunchSettings.SavedGameMode);
            _selectedHeroId = MatchLaunchSettings.SavedHero;
            _durationSeconds = MatchLaunchSettings.SavedDurationSeconds;
            _lanHostAddress = MatchLaunchSettings.SavedLanHost;
            _sessionName = "chaos-lan-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            BuildTextures();
            BuildBackdrop();
            UnlockCursor();
            StartCoroutine(LoadHeroCatalogRoutine());
        }

        private IEnumerator LoadHeroCatalogRoutine()
        {
            yield return ContentCatalog.Prepare(_ => { });
            try
            {
                _heroCatalog = ContentCatalog.LoadHeroes();
                if (_heroCatalog.Find(_selectedHeroId) is null && _heroCatalog.Heroes.Count > 0)
                {
                    _selectedHeroId = _heroCatalog.Heroes[0].Id;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not load hero catalog for the menu: {exception.Message}");
            }
        }

        private void OnDestroy()
        {
            _sfx?.StopLoop(SfxKind.MenuMusic, 0.05f);
            StopLanDiscovery();
            DestroyBackdrop();
            if (_logoOwned) DestroyTexture(ref _logoEmblem);
            DestroyTexture(ref _leftFade);
            DestroyTexture(ref _glowAmber);
            DestroyTexture(ref _glowCyan);
            DestroyTexture(ref _vignette);
            DestroyTexture(ref _bottomFade);
            DestroyTexture(ref _grid);
            DestroyTexture(ref _hazard);
            DestroyTexture(ref _dotTex);
            DestroyTexture(ref _panelTex);
            DestroyTexture(ref _cardTex);
            DestroyTexture(ref _cardSelectedTex);
            DestroyTexture(ref _pillTex);
            DestroyTexture(ref _amberSolid);
            DestroyTexture(ref _cyanSolid);
            DestroyTexture(ref _creamSolid);
            DestroyTexture(ref _dividerAmber);
            DestroyTexture(ref _dividerCyan);
            DestroyTexture(ref _btnNormal);
            DestroyTexture(ref _btnHover);
            DestroyTexture(ref _btnActive);
            DestroyTexture(ref _btnPrimary);
            DestroyTexture(ref _btnPrimaryHover);
            DestroyTexture(ref _btnPrimaryActive);
            DestroyTexture(ref _btnCyan);
            DestroyTexture(ref _btnCyanHover);
            DestroyTexture(ref _btnCyanActive);
            DestroyTexture(ref _btnGhost);
            DestroyTexture(ref _btnGhostHover);
            DestroyTexture(ref _btnSelected);
            DestroyTexture(ref _inputTex);
            DestroyTexture(ref _inputFocusTex);
            DestroyTexture(ref _railScrim);
            DestroyTexture(ref _topFade);
            DestroyTexture(ref _playNormal);
            DestroyTexture(ref _playHover);
            DestroyTexture(ref _playActive);
            DestroyTexture(ref _tileNormal);
            DestroyTexture(ref _tileHover);
            DestroyTexture(ref _tileActive);
            DestroyTexture(ref _tileSelected);
            DestroyTexture(ref _hudPlateTex);
            DestroyTexture(ref _avatarTex);
            DestroyTexture(ref _barTex);
            DestroyTexture(ref _iconPlay);
            DestroyTexture(ref _iconUser);
            DestroyTexture(ref _iconCrosshair);
            DestroyTexture(ref _iconGamepad);
            DestroyTexture(ref _iconSliders);
            DestroyTexture(ref _iconWifi);
            DestroyTexture(ref _iconPower);
            DestroyTexture(ref _iconGear);
            DestroyTexture(ref _iconLeft);
            DestroyTexture(ref _iconRight);
            DestroyTexture(ref _iconClock);
            DestroyTexture(ref _iconShield);
            DestroyTexture(ref _iconStar);
        }

        private static void DestroyTexture(ref Texture2D? texture)
        {
            if (texture is not null) Destroy(texture);
            texture = null;
        }

        private string SelectedGameModeId =>
            MatchLaunchSettings.GameModeIds[Mathf.Clamp(_selectedModeIndex, 0, MatchLaunchSettings.GameModeIds.Length - 1)];

        private string SelectedGameModeLabel => MatchLaunchSettings.LabelForGameMode(SelectedGameModeId);

        private HeroEntryData? SelectedHero
        {
            get
            {
                if (_heroCatalog is null || _heroCatalog.Heroes.Count == 0) return null;
                return _heroCatalog.Find(_selectedHeroId) ?? _heroCatalog.Heroes[0];
            }
        }

        private string SelectedHeroName => SelectedHero?.Name ?? "Rook";

        /// <summary>Starts the offline solo match using the menu's current selections.</summary>
        public void StartSoloMatch()
        {
            BeginMatch("offline");
        }

        private void BeginMatch(string role)
        {
            if (_inMatch) return;
            _pendingPlay = false;
            _pendingRole = "offline";
            _page = MenuPage.Main;
            _lanMessage = string.Empty;
            _lanHasFailure = false;
            MatchLaunchSettings.ClearLastLanFailure();
            StopLanDiscovery();

            MatchLaunchSettings.RequestLaunch(
                role,
                SelectedGameModeId,
                _selectedHeroId,
                _durationSeconds,
                scoreLimit: 0,
                maxPlayers: MatchLaunchSettings.MaxPlayersLimit,
                sessionName: role == "offline" ? string.Empty : _sessionName,
                lanHost: role == "lanclient" ? _lanHostAddress : string.Empty);

            _sfx?.StopLoop(SfxKind.MenuMusic, 0.22f);
            _lastHoverId = 0;
            DestroyBackdrop();
            _inMatch = true;
            UnlockCursor();

            var go = new GameObject("Chaos Doom Match");
            _matchObject = go;
            go.AddComponent<MatchBootstrap>();
        }

        private void Update()
        {
            if (_pendingQuit)
            {
                _pendingQuit = false;
                Application.Quit();
                return;
            }

            if (_pendingGraphics.HasValue)
            {
                AppSettings.Graphics = _pendingGraphics.Value;
                _pendingGraphics = null;
            }

            if (_pendingPlay)
            {
                string role = _pendingRole;
                _pendingRole = "offline";
                BeginMatch(role);
                return;
            }

            if (_inMatch)
            {
                if (_matchObject != null) return;

                // MatchBootstrap destroyed itself (Main Menu from the pause
                // overlay or the result screen): rebuild the front-end.
                _inMatch = false;
                _lastHoverId = 0;
                string lanFailure = MatchLaunchSettings.ConsumeLastLanFailure();
                if (!string.IsNullOrEmpty(lanFailure))
                {
                    _page = MenuPage.Lan;
                    _lanMessage = lanFailure;
                    _lanHasFailure = true;
                    string savedHost = MatchLaunchSettings.SavedLanHost;
                    if (!string.IsNullOrWhiteSpace(savedHost))
                    {
                        _lanHostAddress = savedHost;
                    }
                }
                else
                {
                    _page = MenuPage.Main;
                }
                BuildBackdrop();
                _sfx?.PlayLoop(SfxKind.MenuMusic, 0.30f);
            }

            UnlockCursor();
            if (_backdrop != null && _camera != null)
            {
                UpdateBackdropCamera();
            }

            if (_page == MenuPage.Main)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    PlayUi(SfxKind.UiOpen, 0.42f);
                    StartSoloMatch();
                }
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                PlayUi(SfxKind.UiBack, 0.38f);
                _lastHoverId = 0;
                StopLanDiscovery();
                _page = MenuPage.Main;
            }

            if (_page != MenuPage.Lan)
            {
                StopLanDiscovery();
            }
        }

        private void EnsureLanDiscovery()
        {
            if (!LanDiscoveryBridge.IsAvailable)
            {
                _lanHosts.Clear();
                return;
            }

            if (!_lanDiscoveryStarted)
            {
                _lanDiscoveryStarted = true;
                if (!_lanHasFailure)
                {
                    _lanMessage = "Scanning the local hotspot/LAN...";
                }
                _lanHosts.Clear();
                _nextLanScanTime = 0f;
                LanDiscoveryBridge.Start?.Invoke();
            }

            if (Time.unscaledTime < _nextLanScanTime) return;
            _nextLanScanTime = Time.unscaledTime + 0.4f;

            IReadOnlyList<LanDiscoveredHost> found = LanDiscoveryBridge.Discovered?.Invoke()
                ?? Array.Empty<LanDiscoveredHost>();
            _lanHosts.Clear();
            for (int i = 0; i < found.Count && _lanHosts.Count < 3; i++)
            {
                _lanHosts.Add(found[i]);
            }

            if (_lanHosts.Count > 0 && string.Equals(_lanMessage, "Scanning the local hotspot/LAN...", StringComparison.Ordinal))
            {
                _lanMessage = string.Empty;
                _lanHasFailure = false;
            }
        }

        private void StopLanDiscovery()
        {
            if (!_lanDiscoveryStarted) return;
            _lanDiscoveryStarted = false;
            LanDiscoveryBridge.Stop?.Invoke();
            _lanHosts.Clear();
        }

        private static void UnlockCursor()
        {
#if !UNITY_WEBGL
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
#endif
        }

        // ------------------------------------------------------------------
        // Backdrop: live Riftyard arena with a slow orbit camera.
        // ------------------------------------------------------------------

        private void BuildBackdrop()
        {
            if (_backdrop is not null) return;

            _backdrop = new GameObject("Menu Backdrop");

            GameObject? prefab = Resources.Load<GameObject>("Riftyard_Blockout");
            if (prefab is not null)
            {
                GameObject yard = Instantiate(prefab, _backdrop.transform);
                yard.name = "Riftyard";
                yard.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                RiftyardProps.Build(yard, includeCollisionProxies: false);
                MatchBootstrap.RecolorMap(yard);
            }

            var camGo = new GameObject("Menu Camera");
            camGo.transform.SetParent(_backdrop.transform, false);
            _camera = camGo.AddComponent<Camera>();
            _camera.fieldOfView = 52f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 400f;
            _camera.clearFlags = CameraClearFlags.Skybox;
            _camera.backgroundColor = new Color(0.03f, 0.035f, 0.05f);

            RiftyardArt.CreateLighting(_backdrop.transform);
            UpdateBackdropCamera();
        }

        private void UpdateBackdropCamera()
        {
            if (_camera is null) return;

            float t = Time.unscaledTime;
            float angle = 0.85f + t * 0.045f;
            const float radius = 42f;
            var center = new Vector3(0f, 5f, 0f);
            float height = 19f + Mathf.Sin(t * 0.12f) * 1.8f;
            var position = center + new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            _camera.transform.position = position;
            _camera.transform.rotation = Quaternion.LookRotation(center - position, Vector3.up);
        }

        private void DestroyBackdrop()
        {
            if (_backdrop is not null) Destroy(_backdrop);
            _backdrop = null;
            _camera = null;
        }

        // ------------------------------------------------------------------
        // Styles and generated UI textures.
        // ------------------------------------------------------------------

        private void BuildTextures()
        {
            Texture2D? prototypeLogo = ChaosDoomBrand.TryLoadLogo();
            if (prototypeLogo is not null)
            {
                _logoEmblem = prototypeLogo;
                _logoOwned = false;
            }
            else
            {
                _logoEmblem = ChaosDoomBrand.CreateEmblem(320);
                _logoOwned = true;
            }

            _keyArt = ChaosDoomBrand.TryLoadKeyArt();
            _leftFade = ChaosDoomBrand.MakeHorizontalGradient(64,
                new Color(Dark.r, Dark.g, Dark.b, 0.95f),
                new Color(Dark.r, Dark.g, Dark.b, 0f));
            _railScrim = ChaosDoomBrand.MakeHorizontalScrim(192,
                new Color(Dark.r, Dark.g, Dark.b, 0.96f), 0.62f);
            _topFade = ChaosDoomBrand.MakeVerticalGradient(64,
                new Color(Dark.r, Dark.g, Dark.b, 0.88f),
                new Color(Dark.r, Dark.g, Dark.b, 0f));
            _glowAmber = ChaosDoomBrand.MakeRadialGlow(128, new Color(Amber.r, Amber.g, Amber.b, 0.9f));
            _glowCyan = ChaosDoomBrand.MakeRadialGlow(128, new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f));
            _vignette = ChaosDoomBrand.MakeVignette(128, 0.72f);
            _bottomFade = ChaosDoomBrand.MakeVerticalGradient(64,
                new Color(Dark.r, Dark.g, Dark.b, 0f),
                new Color(Dark.r, Dark.g, Dark.b, 0.90f));
            _grid = ChaosDoomBrand.MakeGrid(64, 0.06f);
            _hazard = ChaosDoomBrand.MakeStripes(32, 8, new Color(Amber.r, Amber.g, Amber.b, 0.85f));
            _dotTex = ChaosDoomBrand.MakeRounded(16, 8f, 1f, Color.white, Color.white);

            _panelTex = ChaosDoomBrand.MakeGlossyRounded(64, 22f, 1.6f,
                new Color(0.072f, 0.098f, 0.154f, 0.95f),
                new Color(0.026f, 0.038f, 0.066f, 0.97f),
                new Color(0.38f, 0.50f, 0.66f, 0.52f), 0.08f);
            _cardTex = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 1.5f,
                new Color(0.082f, 0.110f, 0.170f, 0.87f),
                new Color(0.032f, 0.046f, 0.076f, 0.91f),
                new Color(0.40f, 0.51f, 0.66f, 0.42f), 0.10f);
            _cardSelectedTex = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 2.2f,
                new Color(0.072f, 0.205f, 0.265f, 0.94f),
                new Color(0.026f, 0.100f, 0.150f, 0.97f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.95f), 0.12f);
            _pillTex = ChaosDoomBrand.MakeGlossyRounded(48, 16f, 1.2f,
                new Color(0.086f, 0.116f, 0.172f, 0.90f),
                new Color(0.034f, 0.050f, 0.082f, 0.93f),
                new Color(0.50f, 0.61f, 0.76f, 0.42f), 0.08f);

            _hudPlateTex = ChaosDoomBrand.MakeGlossyRounded(64, 18f, 1.4f,
                new Color(0.088f, 0.120f, 0.180f, 0.88f),
                new Color(0.030f, 0.044f, 0.074f, 0.93f),
                new Color(0.42f, 0.54f, 0.70f, 0.46f), 0.10f);
            _avatarTex = ChaosDoomBrand.MakeRounded(64, 32f, 2.4f,
                new Color(0.055f, 0.095f, 0.155f, 0.98f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.90f));
            _barTex = ChaosDoomBrand.MakeRounded(32, 5f, 0f, Color.white, Color.white);

            _tileNormal = ChaosDoomBrand.MakeGlossyRounded(64, 14f, 1.5f,
                new Color(0.118f, 0.162f, 0.242f, 0.97f),
                new Color(0.046f, 0.064f, 0.104f, 0.98f),
                new Color(0.38f, 0.49f, 0.64f, 0.50f), 0.18f);
            _tileHover = ChaosDoomBrand.MakeGlossyRounded(64, 14f, 2.0f,
                new Color(0.185f, 0.245f, 0.355f, 1f),
                new Color(0.072f, 0.096f, 0.152f, 1f),
                new Color(Amber.r, Amber.g, Amber.b, 0.92f), 0.22f);
            _tileActive = ChaosDoomBrand.MakeGlossyRounded(64, 14f, 2.0f,
                new Color(0.255f, 0.285f, 0.365f, 1f),
                new Color(0.102f, 0.122f, 0.184f, 1f),
                new Color(Hot.r, Hot.g, Hot.b, 0.98f), 0.20f);
            _tileSelected = ChaosDoomBrand.MakeGlossyRounded(64, 14f, 2.2f,
                new Color(0.085f, 0.305f, 0.405f, 0.98f),
                new Color(0.028f, 0.142f, 0.222f, 0.99f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.98f), 0.18f);

            _playNormal = ChaosDoomBrand.MakeGlossyRounded(64, 22f, 2.4f,
                new Color(1f, 0.660f, 0.155f, 1f),
                new Color(0.960f, 0.330f, 0.050f, 1f),
                new Color(1f, 0.880f, 0.560f, 0.98f), 0.28f);
            _playHover = ChaosDoomBrand.MakeGlossyRounded(64, 22f, 2.4f,
                new Color(1f, 0.745f, 0.250f, 1f),
                new Color(1f, 0.405f, 0.080f, 1f),
                new Color(1f, 0.960f, 0.760f, 1f), 0.30f);
            _playActive = ChaosDoomBrand.MakeGlossyRounded(64, 22f, 2.4f,
                new Color(0.900f, 0.470f, 0.080f, 1f),
                new Color(0.820f, 0.245f, 0.025f, 1f),
                new Color(1f, 0.780f, 0.420f, 1f), 0.22f);

            _iconPlay = ChaosDoomBrand.MakeIcon(BrandIcon.Play);
            _iconUser = ChaosDoomBrand.MakeIcon(BrandIcon.User);
            _iconCrosshair = ChaosDoomBrand.MakeIcon(BrandIcon.Crosshair);
            _iconGamepad = ChaosDoomBrand.MakeIcon(BrandIcon.Gamepad);
            _iconSliders = ChaosDoomBrand.MakeIcon(BrandIcon.Sliders);
            _iconWifi = ChaosDoomBrand.MakeIcon(BrandIcon.Wifi);
            _iconPower = ChaosDoomBrand.MakeIcon(BrandIcon.Power);
            _iconGear = ChaosDoomBrand.MakeIcon(BrandIcon.Gear);
            _iconLeft = ChaosDoomBrand.MakeIcon(BrandIcon.ChevronLeft);
            _iconRight = ChaosDoomBrand.MakeIcon(BrandIcon.ChevronRight);
            _iconClock = ChaosDoomBrand.MakeIcon(BrandIcon.Clock);
            _iconShield = ChaosDoomBrand.MakeIcon(BrandIcon.Shield);
            _iconStar = ChaosDoomBrand.MakeIcon(BrandIcon.Star);

            _amberSolid = ChaosDoomBrand.MakeSolid(Amber);
            _cyanSolid = ChaosDoomBrand.MakeSolid(Cyan);
            _creamSolid = ChaosDoomBrand.MakeSolid(Cream);
            _dividerAmber = ChaosDoomBrand.MakeHorizontalGradient(64,
                new Color(Amber.r, Amber.g, Amber.b, 0.85f),
                new Color(Amber.r, Amber.g, Amber.b, 0f));
            _dividerCyan = ChaosDoomBrand.MakeHorizontalGradient(64,
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.65f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0f));

            _btnNormal = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 1.5f,
                new Color(0.115f, 0.155f, 0.235f, 0.96f),
                new Color(0.050f, 0.070f, 0.115f, 0.98f),
                new Color(0.42f, 0.53f, 0.68f, 0.48f), 0.14f);
            _btnHover = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 2.0f,
                new Color(0.170f, 0.220f, 0.320f, 1f),
                new Color(0.075f, 0.100f, 0.160f, 1f),
                new Color(Amber.r, Amber.g, Amber.b, 0.92f), 0.18f);
            _btnActive = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 2.0f,
                new Color(0.220f, 0.260f, 0.340f, 1f),
                new Color(0.110f, 0.130f, 0.190f, 1f),
                new Color(Hot.r, Hot.g, Hot.b, 0.96f), 0.18f);
            _btnSelected = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 2.2f,
                new Color(0.070f, 0.270f, 0.360f, 0.97f),
                new Color(0.025f, 0.140f, 0.220f, 0.98f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.96f), 0.16f);

            _btnPrimary = ChaosDoomBrand.MakeGlossyRounded(64, 18f, 2.0f,
                new Color(1f, 0.620f, 0.150f, 1f),
                new Color(0.940f, 0.320f, 0.045f, 1f),
                new Color(1f, 0.870f, 0.560f, 0.98f), 0.26f);
            _btnPrimaryHover = ChaosDoomBrand.MakeGlossyRounded(64, 18f, 2.0f,
                new Color(1f, 0.720f, 0.240f, 1f),
                new Color(1f, 0.390f, 0.075f, 1f),
                new Color(1f, 0.940f, 0.720f, 1f), 0.28f);
            _btnPrimaryActive = ChaosDoomBrand.MakeGlossyRounded(64, 18f, 2.0f,
                new Color(0.880f, 0.460f, 0.080f, 1f),
                new Color(0.820f, 0.245f, 0.025f, 1f),
                new Color(1f, 0.760f, 0.420f, 1f), 0.20f);

            _btnCyan = ChaosDoomBrand.MakeGlossyRounded(64, 18f, 2.0f,
                new Color(0.240f, 0.800f, 0.900f, 0.98f),
                new Color(0.100f, 0.520f, 0.680f, 1f),
                new Color(0.780f, 0.980f, 1f, 0.96f), 0.24f);
            _btnCyanHover = ChaosDoomBrand.MakeGlossyRounded(64, 18f, 2.0f,
                new Color(0.320f, 0.860f, 0.960f, 1f),
                new Color(0.140f, 0.600f, 0.760f, 1f),
                new Color(0.940f, 1f, 1f, 1f), 0.26f);
            _btnCyanActive = ChaosDoomBrand.MakeGlossyRounded(64, 18f, 2.0f,
                new Color(0.170f, 0.700f, 0.800f, 1f),
                new Color(0.070f, 0.430f, 0.570f, 1f),
                new Color(0.700f, 0.950f, 1f, 1f), 0.18f);

            _btnGhost = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 1.3f,
                new Color(0.070f, 0.090f, 0.140f, 0.60f),
                new Color(0.030f, 0.040f, 0.070f, 0.65f),
                new Color(0.45f, 0.55f, 0.68f, 0.32f), 0.08f);
            _btnGhostHover = ChaosDoomBrand.MakeGlossyRounded(64, 16f, 1.6f,
                new Color(0.135f, 0.170f, 0.240f, 0.88f),
                new Color(0.058f, 0.078f, 0.125f, 0.90f),
                new Color(1f, 0.660f, 0.360f, 0.78f), 0.14f);

            _inputTex = ChaosDoomBrand.MakeGlossyRounded(32, 10f, 1.4f,
                new Color(0.032f, 0.045f, 0.072f, 0.96f),
                new Color(0.015f, 0.022f, 0.038f, 0.98f),
                new Color(0.42f, 0.52f, 0.65f, 0.42f), 0.06f);
            _inputFocusTex = ChaosDoomBrand.MakeGlossyRounded(32, 10f, 2.0f,
                new Color(0.036f, 0.060f, 0.095f, 0.98f),
                new Color(0.018f, 0.032f, 0.052f, 1f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.96f), 0.08f);
        }

        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _titleCream = new GUIStyle(GUI.skin.label)
            {
                fontSize = 46,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Cream }
            };
            _titleAmber = new GUIStyle(_titleCream)
            {
                normal = { textColor = Amber }
            };
            _titleShadow = new GUIStyle(_titleCream)
            {
                normal = { textColor = new Color(0f, 0f, 0f, 0.55f) }
            };
            _heading = new GUIStyle(GUI.skin.label)
            {
                fontSize = 30,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Cream }
            };
            _subheading = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = Cyan }
            };
            _subheadingSmall = new GUIStyle(_subheading) { fontSize = 12 };
            _eyebrow = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = Cyan }
            };
            _tagline = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = new Color(0.88f, 0.91f, 0.95f, 1f) }
            };
            _body = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                wordWrap = false,
                normal = { textColor = Cream }
            };
            _bodyWrap = new GUIStyle(_body) { wordWrap = true };
            _bodyMuted = new GUIStyle(_body)
            {
                fontSize = 14,
                normal = { textColor = Muted }
            };
            _bodyMutedWrap = new GUIStyle(_bodyMuted) { wordWrap = true };
            _small = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = false,
                normal = { textColor = Muted }
            };
            _smallCaps = new GUIStyle(_eyebrow) { fontSize = 11 };
            _key = new GUIStyle(_body)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Amber }
            };
            _value = new GUIStyle(_body) { fontSize = 14 };
            _centerLabel = new GUIStyle(_body)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Muted }
            };
            _centerValue = new GUIStyle(_body)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Cream }
            };
            _centerSmall = new GUIStyle(_small)
            {
                alignment = TextAnchor.MiddleCenter
            };

            _primaryButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(30, 24, 12, 12),
                border = new RectOffset(20, 20, 20, 20),
                clipping = TextClipping.Clip,
                normal = { background = _btnPrimary, textColor = Dark },
                hover = { background = _btnPrimaryHover, textColor = Dark },
                active = { background = _btnPrimaryActive, textColor = Dark }
            };
            _primaryButtonSmall = new GUIStyle(_primaryButton)
            {
                fontSize = 20,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(12, 12, 8, 8)
            };
            _primaryCaption = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Clip,
                normal = { textColor = new Color(0.20f, 0.09f, 0.02f, 0.78f) }
            };

            _button = new GUIStyle(GUI.skin.button)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(12, 12, 8, 8),
                border = new RectOffset(16, 16, 16, 16),
                clipping = TextClipping.Clip,
                normal = { background = _btnNormal, textColor = Cream },
                hover = { background = _btnHover, textColor = Color.white },
                active = { background = _btnActive, textColor = Amber }
            };
            _buttonSmall = new GUIStyle(_button)
            {
                fontSize = 13,
                padding = new RectOffset(10, 10, 4, 4),
                border = new RectOffset(14, 14, 14, 14)
            };
            _selectedButton = new GUIStyle(_button)
            {
                normal = { background = _btnSelected, textColor = Cream },
                hover = { background = _btnSelected, textColor = Color.white }
            };
            _selectedButtonSmall = new GUIStyle(_buttonSmall)
            {
                normal = { background = _btnSelected, textColor = Cream },
                hover = { background = _btnSelected, textColor = Color.white }
            };
            _cyanButton = new GUIStyle(_button)
            {
                fontSize = 17,
                padding = new RectOffset(12, 12, 8, 8),
                border = new RectOffset(20, 20, 20, 20),
                normal = { background = _btnCyan, textColor = Dark },
                hover = { background = _btnCyanHover, textColor = Dark },
                active = { background = _btnCyanActive, textColor = Dark }
            };
            _ghostButton = new GUIStyle(_button)
            {
                fontSize = 13,
                padding = new RectOffset(10, 10, 6, 6),
                border = new RectOffset(16, 16, 16, 16),
                normal = { background = _btnGhost, textColor = new Color(0.84f, 0.88f, 0.94f, 1f) },
                hover = { background = _btnGhostHover, textColor = Cream },
                active = { background = _btnGhostHover, textColor = Amber }
            };
            _lanButton = new GUIStyle(_button)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(26, 12, 8, 8)
            };
            _invisibleButton = new GUIStyle
            {
                normal = { background = null },
                hover = { background = null },
                active = { background = null },
                focused = { background = null }
            };
            _buttonHint = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(Cyan.r, Cyan.g, Cyan.b, 0.92f) }
            };
            _hintCyan = new GUIStyle(_small)
            {
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f) }
            };
            _footer = new GUIStyle(_small) { fontSize = 11 };

            _cardBox = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(18, 18, 18, 18),
                padding = new RectOffset(18, 18, 18, 18),
                normal = { background = _cardTex }
            };
            _cardSelectedBox = new GUIStyle(_cardBox)
            {
                normal = { background = _cardSelectedTex }
            };
            _panelBox = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(24, 24, 24, 24),
                normal = { background = _panelTex }
            };
            _pillBox = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(12, 12, 12, 12),
                normal = { background = _pillTex }
            };
            _pillLabel = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                normal = { textColor = Cream }
            };

            _textField = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(12, 12, 8, 8),
                border = new RectOffset(10, 10, 10, 10),
                clipping = TextClipping.Clip,
                normal = { background = _inputTex, textColor = Cream },
                focused = { background = _inputFocusTex, textColor = Cream },
                hover = { background = _inputFocusTex, textColor = Cream },
                active = { background = _inputFocusTex, textColor = Cream }
            };

            _heroName = new GUIStyle(GUI.skin.label)
            {
                fontSize = 32,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                normal = { textColor = Cream }
            };
            _heroRole = new GUIStyle(_eyebrow)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Cream }
            };
            _statValue = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = Cream }
            };
            _statLabel = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = Muted }
            };
            _modeTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                normal = { textColor = Cream }
            };
            _modeSub = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                normal = { textColor = Muted }
            };
            _presetName = new GUIStyle(GUI.skin.label)
            {
                fontSize = 30,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                normal = { textColor = Cream }
            };
            _presetNameSelected = new GUIStyle(_presetName)
            {
                normal = { textColor = Amber }
            };

            _eyebrowAmber = new GUIStyle(_eyebrow) { fontSize = 12, normal = { textColor = Amber } };

            _hudPlateBox = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(18, 18, 18, 18),
                normal = { background = _hudPlateTex }
            };
            _tileButton = new GUIStyle(GUI.skin.button)
            {
                border = new RectOffset(16, 16, 16, 16),
                padding = new RectOffset(0, 0, 0, 0),
                normal = { background = _tileNormal },
                hover = { background = _tileHover },
                active = { background = _tileActive },
                focused = { background = _tileNormal }
            };
            _playButtonStyle = new GUIStyle(GUI.skin.button)
            {
                border = new RectOffset(22, 22, 22, 22),
                padding = new RectOffset(0, 0, 0, 0),
                normal = { background = _playNormal },
                hover = { background = _playHover },
                active = { background = _playActive },
                focused = { background = _playNormal }
            };
            _modeButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 4, 4),
                border = new RectOffset(14, 14, 14, 14),
                clipping = TextClipping.Clip,
                normal = { background = _tileNormal, textColor = Cream },
                hover = { background = _tileHover, textColor = Color.white },
                active = { background = _tileActive, textColor = Amber },
                focused = { background = _tileNormal, textColor = Cream }
            };
            _modeSelectedButton = new GUIStyle(_modeButton)
            {
                normal = { background = _tileSelected, textColor = Color.white },
                hover = { background = _tileSelected, textColor = Color.white },
                active = { background = _tileSelected, textColor = Amber },
                focused = { background = _tileSelected, textColor = Color.white }
            };
            _tileLabel = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = Cream }
            };
            _tileSub = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = Muted }
            };
            _playTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 46,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                normal = { textColor = new Color(0.09f, 0.035f, 0.010f, 0.96f) }
            };
            _playCaption = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = new Color(0.20f, 0.080f, 0.015f, 0.82f) }
            };
            _profileName = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = Cream }
            };
            _profileLevel = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                wordWrap = false,
                normal = { textColor = Amber }
            };
            _profileXp = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = Muted }
            };
            _heroPlateName = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                normal = { textColor = Cream }
            };
            _heroPlateRole = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = Amber }
            };
            _heroPlateStats = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = new Color(0.84f, 0.89f, 0.95f, 1f) }
            };
        }

        // ------------------------------------------------------------------
        // OnGUI
        // ------------------------------------------------------------------

        private void OnGUI()
        {
            if (_inMatch) return;
            EnsureStyles();

            float ui = TouchControls.UiScale;
            Vector2 rawMouse = Input.mousePosition;
            _logicalMouse = new Vector2(rawMouse.x / ui, (Screen.height - rawMouse.y) / ui);
            _hoverCounter = 0;
            _hoverCandidate = 0;
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(ui, ui, 1f));
            float viewW = Screen.width / ui;
            float viewH = Screen.height / ui;

            if (Screen.height > Screen.width)
            {
                Color previous = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.86f);
                GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);
                GUI.color = previous;

                float size = 84f;
                Rect logoRect = new Rect(viewW * 0.5f - size * 0.5f, viewH * 0.5f - 120f, size, size);
                DrawEmblem(logoRect, 0.95f);
                GUI.Label(new Rect(0f, viewH * 0.5f - 18f, viewW, 48f),
                    "Rotate your device to landscape",
                    new GUIStyle(_heading) { alignment = TextAnchor.MiddleCenter });
                GUI.Label(new Rect(0f, viewH * 0.5f + 32f, viewW, 24f),
                    "Chaos Doom is played in landscape.",
                    new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
                GUI.matrix = previousMatrix;
                return;
            }

            switch (_page)
            {
                case MenuPage.Settings:
                    DrawSubpageFrame(viewW, viewH, "SETTINGS", "Graphics, touch layout, audio and in-match options. Saved on this device.");
                    DrawSettings(viewW, viewH);
                    break;
                case MenuPage.Lan:
                    DrawSubpageFrame(viewW, viewH, "HOTSPOT LAN", "Host or join over the same Wi-Fi hotspot or local network - no internet, no cloud relay.");
                    DrawLan(viewW, viewH);
                    break;
                default:
                    DrawMain(viewW, viewH);
                    break;
            }

            if (Event.current.type == EventType.Repaint && _hoverCandidate != _lastHoverId)
            {
                if (_hoverCandidate != 0) PlayUi(SfxKind.UiHover, 0.28f);
                _lastHoverId = _hoverCandidate;
            }

            GUI.matrix = previousMatrix;
        }

        private void PlayUi(SfxKind kind, float volume = 0.42f)
        {
            _sfx?.Play(kind, volume, 0.02f);
        }

        private void RegisterHover(Rect rect)
        {
            int id = ++_hoverCounter;
            if (_hoverCandidate != 0) return;
            if (rect.Contains(_logicalMouse))
            {
                _hoverCandidate = ((int)_page + 1) * 1000 + id;
            }
        }

        private bool Button(Rect rect, GUIContent content, GUIStyle style, SfxKind sound = SfxKind.UiClick)
        {
            RegisterHover(rect);
            if (!GUI.Button(rect, content, style)) return false;
            PlayUi(sound);
            return true;
        }

        private bool Button(Rect rect, string text, GUIStyle style, SfxKind sound = SfxKind.UiClick)
        {
            RegisterHover(rect);
            if (!GUI.Button(rect, text, style)) return false;
            PlayUi(sound);
            return true;
        }

        private static void DrawCover(Rect rect, Texture2D texture, float alignX = 0.5f, float alignY = 0.5f)
        {
            float texAspect = texture.width / (float)texture.height;
            float rectAspect = rect.width / Mathf.Max(1f, rect.height);
            Rect coords;
            if (texAspect > rectAspect)
            {
                float w = rectAspect / texAspect;
                coords = new Rect((1f - w) * alignX, 0f, w, 1f);
            }
            else
            {
                float h = texAspect / rectAspect;
                coords = new Rect(0f, (1f - h) * alignY, 1f, h);
            }

            GUI.DrawTextureWithTexCoords(rect, texture, coords, true);
        }

        private void DrawEmblem(Rect rect, float glowAlpha = 1f)
        {
            if (_logoEmblem is null) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 1.7f);
            float pad = rect.width * 0.40f;
            Color previous = GUI.color;
            if (_glowCyan is not null)
            {
                // Left half glow echoes the ice side of the prototype logo.
                GUI.color = new Color(1f, 1f, 1f, glowAlpha * (0.30f + 0.10f * pulse));
                GUI.DrawTexture(new Rect(rect.x - pad * 0.75f, rect.y - pad, rect.width + pad * 1.4f, rect.height + pad * 2f), _glowCyan);
            }

            if (_glowAmber is not null)
            {
                // Right half glow echoes the fire side of the prototype logo.
                GUI.color = new Color(1f, 1f, 1f, glowAlpha * (0.34f + 0.12f * pulse));
                GUI.DrawTexture(new Rect(rect.x - pad * 0.25f, rect.y - pad, rect.width + pad * 1.4f, rect.height + pad * 2f), _glowAmber);
            }

            GUI.color = previous;
            GUI.DrawTexture(rect, _logoEmblem, ScaleMode.ScaleToFit, true);
        }

        private void DrawPill(Rect rect, string text, Color accent, GUIStyle? style = null)
        {
            if (_pillBox is null || _pillLabel is null) return;
            GUI.Box(rect, GUIContent.none, _pillBox);
            Color previous = GUI.color;
            GUI.color = accent;
            float dotY = rect.y + rect.height * 0.5f - 3.5f;
            if (_dotTex is not null)
            {
                GUI.DrawTexture(new Rect(rect.x + 10f, dotY, 7f, 7f), _dotTex);
            }

            GUI.color = previous;
            GUI.Label(new Rect(rect.x + 22f, rect.y, rect.width - 26f, rect.height), text, style ?? _pillLabel!);
        }

        private void DrawPillRight(float rightX, float y, string text, Color accent, GUIStyle? style = null)
        {
            GUIStyle useStyle = style ?? _pillLabel!;
            float width = Mathf.Ceil(useStyle.CalcSize(new GUIContent(text)).x) + 40f;
            DrawPill(new Rect(rightX - width, y, width, 26f), text, accent, useStyle);
        }

        private void DrawDivider(float x, float y, float width, Texture2D? texture, float alpha = 1f)
        {
            if (texture is null) return;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(x, y, width, 2f), texture);
            GUI.color = previous;
        }

        private void DrawPattern(Rect rect, float alpha)
        {
            if (_grid is null) return;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(rect, _grid, new Rect(0f, 0f, rect.width / 64f, rect.height / 64f));
            GUI.color = previous;
        }

        private void DrawGlow(Rect rect, Texture2D? texture, float alpha)
        {
            if (texture is null) return;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(rect, texture);
            GUI.color = previous;
        }

        private void DrawHazardBar(Rect rect, float alpha)
        {
            if (_hazard is null) return;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(rect, _hazard, new Rect(0f, 0f, rect.width / 24f, 1f));
            GUI.color = previous;
        }

        // ------------------------------------------------------------------
        // Main page
        // ------------------------------------------------------------------

        private void DrawMain(float viewW, float viewH)
        {
            float railW = Mathf.Clamp(viewW * 0.38f, 450f, 520f);
            float x = 30f;
            float contentW = railW - x * 2f;

            // Full-bleed prototype key art on the right, faded into the dark
            // rail scrim on the left. When the image is missing the live arena
            // (rendered by the menu camera) stays visible behind the scrim.
            if (_keyArt is not null)
            {
                Color bgPrevious = GUI.color;
                GUI.color = new Color(Dark.r, Dark.g, Dark.b, 1f);
                GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);
                GUI.color = bgPrevious;

                float artX = Mathf.Max(0f, railW - 70f);
                DrawCover(new Rect(artX, 0f, Mathf.Max(1f, viewW - artX), viewH), _keyArt, 0.56f, 0.42f);
                if (_railScrim is not null)
                {
                    GUI.DrawTexture(new Rect(0f, 0f, railW + 200f, viewH), _railScrim);
                }
            }
            else if (_leftFade is not null)
            {
                GUI.DrawTexture(new Rect(0f, 0f, railW + 220f, viewH), _leftFade);
            }

            DrawPattern(new Rect(0f, 0f, viewW, viewH), _keyArt is null ? 0.30f : 0.10f);
            if (_topFade is not null) GUI.DrawTexture(new Rect(0f, 0f, viewW, 150f), _topFade);
            if (_bottomFade is not null) GUI.DrawTexture(new Rect(0f, viewH - 190f, viewW, 190f), _bottomFade);
            if (_vignette is not null) GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), _vignette);

            DrawTopHud(viewW);

            float y = 126f;
            DrawHeroPlate(new Rect(x, y, contentW, 128f));
            y += 138f;
            DrawModeStrip(new Rect(x, y, contentW, 124f));
            y += 136f;
            if (DrawPlayButton(new Rect(x, y, contentW, 112f)))
            {
                _pendingRole = "offline";
                _pendingPlay = true;
            }

            y += 124f;
            DrawNavTiles(new Rect(x, y, contentW, 112f));

            DrawDivider(x, y + 132f, contentW, _dividerAmber, 0.65f);
            GUI.Label(new Rect(x, y + 142f, contentW, 18f),
                "ENTER  PLAY    /    CLICK OR TAP TO SELECT    /    " + ChaosDoomBrand.VersionLabel,
                _footer!);

            // Compact match briefing card pinned to the lower-right corner.
            float cardW = Mathf.Clamp(viewW * 0.26f, 300f, 360f);
            float cardH = 156f;
            float cardX = viewW - cardW - 26f;
            // Leave clearance for the web shell's fixed Fullscreen pill at the
            // bottom-right corner of the viewport.
            float cardY = viewH - cardH - 42f;
            if (cardX > railW + 20f)
            {
                DrawBriefingCard(new Rect(cardX, cardY, cardW, cardH));
            }
        }

        private void DrawTopHud(float viewW)
        {
            float x = 30f;
            float top = 14f;
            float logoSize = 84f;
            DrawEmblem(new Rect(x, top, logoSize, logoSize), 0.85f);

            float tx = x + logoSize + 4f;
            GUI.Label(new Rect(tx, top + 12f, 230f, 18f), "RIFTYARD ARENA", _eyebrow!);
            GUI.Label(new Rect(tx, top + 31f, 250f, 20f), "THE WORLD ENDED.", _tagline!);
            GUI.Label(new Rect(tx, top + 49f, 250f, 20f), "THE PARTY STARTED.", _tagline!);
            GUI.Label(new Rect(tx, top + 69f, 250f, 16f),
                Fit(ChaosDoomBrand.VersionLabel + "  /  " + AppSettings.DisplayName(AppSettings.Graphics) + " GRAPHICS", _small!, 250f),
                _small);

            float right = viewW - 24f;
            const float gearSize = 44f;
            var gearRect = new Rect(right - gearSize, top + 18f, gearSize, gearSize);
            if (Button(gearRect, GUIContent.none, _tileButton!, SfxKind.UiToggle))
            {
                _page = MenuPage.Settings;
            }

            DrawIcon(_iconGear, new Rect(gearRect.x + 10f, gearRect.y + 10f, 24f, 24f), Cream);
            right -= gearSize + 10f;

            bool networkingReady = NetworkBoot.IsAvailable;
            string networkLabel = networkingReady ? "HOTSPOT LAN READY" : "OFFLINE BOT MATCH";
            float pillW = Mathf.Ceil(_pillLabel!.CalcSize(new GUIContent(networkLabel)).x) + 44f;
            DrawPill(new Rect(right - pillW, top + 23f, pillW, 34f), networkLabel,
                networkingReady ? Cyan : Amber, _pillLabel);
            right -= pillW + 10f;

            const float profileW = 248f;
            var profileRect = new Rect(right - profileW, top + 4f, profileW, 72f);
            GUI.Box(profileRect, GUIContent.none, _hudPlateBox!);

            if (_avatarTex is not null)
            {
                Color avatarPrevious = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(profileRect.x + 10f, profileRect.y + 11f, 50f, 50f), _avatarTex, ScaleMode.ScaleToFit, true);
                GUI.color = avatarPrevious;
            }

            DrawIcon(_iconUser, new Rect(profileRect.x + 21f, profileRect.y + 22f, 28f, 28f), Cream);

            float px = profileRect.x + 70f;
            float rightPad = profileRect.xMax - 12f;
            GUI.Label(new Rect(px, profileRect.y + 8f, 130f, 20f), "RECRUIT", _profileName!);
            GUI.Label(new Rect(rightPad - 70f, profileRect.y + 9f, 70f, 18f), "LV 1", _profileLevel!);

            var barRect = new Rect(px, profileRect.y + 34f, rightPad - px, 8f);
            if (_barTex is not null)
            {
                Color barPrevious = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.14f);
                GUI.DrawTexture(barRect, _barTex, ScaleMode.StretchToFill, true);
                GUI.color = Amber;
                GUI.DrawTexture(new Rect(barRect.x, barRect.y, barRect.width * 0.18f, barRect.height), _barTex, ScaleMode.StretchToFill, true);
                GUI.color = barPrevious;
            }

            GUI.Label(new Rect(px, profileRect.y + 46f, rightPad - px, 16f), "0 / 1000 XP  /  OPERATIVE", _profileXp!);
        }

        private void DrawHeroPlate(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, _cardBox!);
            Color previous = GUI.color;
            GUI.color = new Color(Amber.r, Amber.g, Amber.b, 0.9f);
            if (_amberSolid is not null) GUI.DrawTexture(new Rect(rect.x + 16f, rect.y, 62f, 3f), _amberSolid);
            GUI.color = previous;

            GUI.Label(new Rect(rect.x + 16f, rect.y + 11f, rect.width * 0.5f, 16f), "SELECTED HERO", _eyebrow!);

            HeroEntryData? hero = SelectedHero;
            string role = hero?.Role ?? "Tank";
            float health = hero?.Health ?? 280f;
            float speed = hero?.Speed ?? 5.6f;
            int difficulty = hero?.Difficulty ?? 1;

            int heroIndex = 0;
            int heroCount = 1;
            if (_heroCatalog is not null && _heroCatalog.Heroes.Count > 0)
            {
                heroCount = _heroCatalog.Heroes.Count;
                for (int i = 0; i < heroCount; i++)
                {
                    if (string.Equals(_heroCatalog.Heroes[i].Id, _selectedHeroId, StringComparison.Ordinal))
                    {
                        heroIndex = i;
                        break;
                    }
                }
            }

            string roster = _heroCatalog is null ? "LOADING..." : $"{heroIndex + 1} / {heroCount}";
            GUI.Label(new Rect(rect.xMax - 110f, rect.y + 11f, 94f, 16f), roster, _hintCyan!);

            var leftRect = new Rect(rect.x + 12f, rect.y + 46f, 42f, 56f);
            var rightRect = new Rect(rect.xMax - 54f, rect.y + 46f, 42f, 56f);
            if (Button(leftRect, GUIContent.none, _tileButton!)) CycleHero(-1);
            DrawIcon(_iconLeft, new Rect(leftRect.x + 11f, leftRect.y + 16f, 20f, 24f), Cream);
            if (Button(rightRect, GUIContent.none, _tileButton!)) CycleHero(1);
            DrawIcon(_iconRight, new Rect(rightRect.x + 11f, rightRect.y + 16f, 20f, 24f), Cream);

            float cx = leftRect.xMax + 10f;
            float cw = rightRect.x - 10f - cx;
            GUI.Label(new Rect(cx, rect.y + 30f, cw, 34f), SelectedHeroName.ToUpperInvariant(), _heroPlateName!);
            string roleLine = $"{role.ToUpperInvariant()}   /   DEFAULT KIT + M1 TAP";
            GUI.Label(new Rect(cx, rect.y + 64f, cw, 16f), Fit(roleLine, _heroPlateRole!, cw), _heroPlateRole!);
            string statLine = $"{health:0} HP   /   {speed:0.0} SPD   /   DIFF {difficulty}/5";
            GUI.Label(new Rect(cx, rect.y + 90f, cw, 18f), Fit(statLine, _heroPlateStats!, cw), _heroPlateStats!);
        }

        private void DrawModeStrip(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, _cardBox!);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 8f, 200f, 16f), "MATCH SETUP", _eyebrow!);
            GUI.Label(new Rect(rect.xMax - 160f, rect.y + 8f, 146f, 16f), "CLICK TO CHANGE", _hintCyan!);

            const float pad = 12f;
            const float gap = 8f;
            float bw = (rect.width - pad * 2f - gap * 2f) / 3f;
            float by = rect.y + 30f;
            const float bh = 38f;

            bool tdmSelected = _selectedModeIndex == 0;
            if (Button(new Rect(rect.x + pad, by, bw, bh), "TDM  4v4", tdmSelected ? _modeSelectedButton! : _modeButton!))
            {
                _selectedModeIndex = 0;
            }

            bool ffaSelected = _selectedModeIndex == 1;
            if (Button(new Rect(rect.x + pad + bw + gap, by, bw, bh), "FFA  16P", ffaSelected ? _modeSelectedButton! : _modeButton!))
            {
                _selectedModeIndex = 1;
            }

            float timeX = rect.x + pad + (bw + gap) * 2f;
            if (Button(new Rect(timeX, by, bw, bh), "TIME  " + MatchLaunchSettings.FormatDuration(_durationSeconds), _modeButton!, SfxKind.UiToggle))
            {
                _durationSeconds = NextDurationPreset(_durationSeconds);
            }

            // Solo bot difficulty. The same deterministic SimpleBot rules run on
            // both sides; the tier only scales aim error, cadence, movement and
            // ability timing, never hero stats or match rules.
            const float botHeight = 34f;
            float botY = by + bh + 8f;
            int firstTier = (int)BotDifficulty.Easy;
            int lastTier = (int)BotDifficulty.Hard;
            for (int tier = firstTier; tier <= lastTier; tier++)
            {
                BotDifficulty difficulty = (BotDifficulty)tier;
                bool selected = AppSettings.BotDifficulty == difficulty;
                var botRect = new Rect(
                    rect.x + pad + (tier - firstTier) * (bw + gap),
                    botY,
                    bw,
                    botHeight);
                if (Button(botRect, "BOT  " + BotProfile.For(difficulty).DisplayName,
                        selected ? _modeSelectedButton! : _modeButton!, SfxKind.UiToggle))
                {
                    AppSettings.BotDifficulty = difficulty;
                }
            }
        }

        private static float NextDurationPreset(float current)
        {
            float[] presets = { 120f, 300f, 600f };
            for (int i = 0; i < presets.Length; i++)
            {
                if (Mathf.Approximately(current, presets[i])) return presets[(i + 1) % presets.Length];
            }

            if (current < 120f) return 120f;
            if (current < 300f) return 300f;
            if (current < 600f) return 600f;
            return 120f;
        }

        private bool DrawPlayButton(Rect rect)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.1f);
            if (_glowAmber is not null)
            {
                Color glowPrevious = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.20f + 0.10f * pulse);
                GUI.DrawTexture(new Rect(rect.x - 42f, rect.y - 34f, rect.width + 84f, rect.height + 68f), _glowAmber);
                GUI.color = glowPrevious;
            }

            bool pressed = Button(rect, GUIContent.none, _playButtonStyle!, SfxKind.UiOpen);
            DrawIcon(_iconPlay, new Rect(rect.x + 24f, rect.y + rect.height * 0.5f - 21f, 42f, 42f),
                new Color(0.09f, 0.035f, 0.010f, 0.94f));
            GUI.Label(new Rect(rect.x + 78f, rect.y + 13f, rect.width - 150f, 56f), "PLAY", _playTitle!);
            string caption = SelectedGameModeId == "mode.ffa"
                ? "OFFLINE BOTS  /  16P FFA"
                : "OFFLINE BOTS  /  4v4 TDM";
            GUI.Label(new Rect(rect.x + 80f, rect.y + 72f, rect.width - 150f, 18f), caption, _playCaption!);
            DrawIcon(_iconRight, new Rect(rect.xMax - 48f, rect.y + rect.height * 0.5f - 13f, 26f, 26f),
                new Color(0.09f, 0.035f, 0.010f, 0.70f));
            return pressed;
        }

        private void DrawNavTiles(Rect rect)
        {
#if UNITY_WEBGL
            const int count = 2;
#else
            const int count = 3;
#endif
            const float gap = 10f;
            float w = (rect.width - gap * (count - 1)) / count;
            float tx = rect.x;

            if (DrawIconTile(new Rect(tx, rect.y, w, rect.height), _iconSliders, "SETTINGS", "GRAPHICS / TOUCH / AUDIO", Amber))
            {
                _page = MenuPage.Settings;
            }

            tx += w + gap;
            if (DrawIconTile(new Rect(tx, rect.y, w, rect.height), _iconWifi, "HOTSPOT LAN", "NO INTERNET NEEDED", Cyan))
            {
                _page = MenuPage.Lan;
            }

#if !UNITY_WEBGL
            tx += w + gap;
            if (DrawIconTile(new Rect(tx, rect.y, w, rect.height), _iconPower, "QUIT", "EXIT GAME", new Color(1f, 0.62f, 0.56f, 1f)))
            {
                _pendingQuit = true;
            }
#endif
        }

        private bool DrawIconTile(Rect rect, Texture2D? icon, string label, string sub, Color iconTint)
        {
            bool pressed = Button(rect, GUIContent.none, _tileButton!);
            DrawIcon(icon, new Rect(rect.x + rect.width * 0.5f - 19f, rect.y + 14f, 38f, 38f), iconTint);
            GUI.Label(new Rect(rect.x + 3f, rect.y + 60f, rect.width - 6f, 18f), label, _tileLabel!);
            GUI.Label(new Rect(rect.x + 3f, rect.y + 80f, rect.width - 6f, 16f), Fit(sub, _tileSub!, rect.width - 6f), _tileSub!);
            return pressed;
        }

        private void DrawIcon(Texture2D? icon, Rect rect, Color color)
        {
            if (icon is null) return;
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit, true);
            GUI.color = previous;
        }

        private void DrawBriefingCard(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, _cardBox!);

            Color previous = GUI.color;
            GUI.color = new Color(Amber.r, Amber.g, Amber.b, 0.88f);
            if (_amberSolid is not null) GUI.DrawTexture(new Rect(rect.x + 18f, rect.y + 0f, 58f, 3f), _amberSolid);
            GUI.color = previous;

            HeroEntryData? hero = SelectedHero;
            string role = hero?.Role ?? "Tank";
            float health = hero?.Health ?? 280f;
            float speed = hero?.Speed ?? 5.6f;
            int difficulty = hero?.Difficulty ?? 1;

            GUI.Label(new Rect(rect.x + 18f, rect.y + 12f, rect.width - 140f, 16f), "MATCH BRIEFING", _eyebrowAmber!);
            GUI.Label(new Rect(rect.xMax - 126f, rect.y + 12f, 108f, 16f), "RIFTYARD", _hintCyan!);

            GUI.Label(new Rect(rect.x + 18f, rect.y + 28f, rect.width - 120f, 38f),
                Fit(SelectedHeroName.ToUpperInvariant(), _heroName!, rect.width - 120f), _heroName!);

            if (_pillBox is not null)
            {
                string roleText = role.ToUpperInvariant();
                float roleW = Mathf.Max(66f, _pillLabel!.CalcSize(new GUIContent(roleText)).x + 30f);
                Rect roleRect = new Rect(rect.xMax - roleW - 16f, rect.y + 34f, roleW, 24f);
                GUI.Box(roleRect, GUIContent.none, _pillBox);
                GUI.Label(new Rect(roleRect.x, roleRect.y, roleRect.width, roleRect.height), roleText, _heroRole!);
            }

            float statY = rect.y + 68f;
            float colW = (rect.width - 36f) / 3f;
            DrawStat(rect.x + 18f, statY, colW, "HEALTH", $"{health:0} HP");
            DrawStat(rect.x + 18f + colW, statY, colW, "SPEED", $"{speed:0.0} M/S");
            DrawStat(rect.x + 18f + colW * 2f, statY, colW, "DIFFICULTY", $"{difficulty} / 5");

            DrawDivider(rect.x + 18f, rect.y + 112f, rect.width - 36f, _dividerCyan, 0.7f);

            string modeLine = (SelectedGameModeId == "mode.ffa" ? "FFA 16P" : "TDM 4v4")
                + "  /  " + MatchLaunchSettings.FormatDuration(_durationSeconds);
            GUI.Label(new Rect(rect.x + 18f, rect.y + 120f, rect.width - 130f, 18f), modeLine, _small);
            GUI.Label(new Rect(rect.xMax - 128f, rect.y + 120f, 112f, 18f),
                "BOTS " + BotProfile.For(AppSettings.BotDifficulty).DisplayName, _hintCyan!);
        }

        private void DrawStat(float x, float y, float width, string label, string value, GUIStyle? valueStyle = null)
        {
            GUI.Label(new Rect(x, y, width, 14f), label, _statLabel!);
            GUI.Label(new Rect(x, y + 14f, width, 24f), value, valueStyle ?? _statValue!);
        }

        // ------------------------------------------------------------------
        // Subpage frame: dimmed arena, glass dashboard card and brand header.
        // ------------------------------------------------------------------

        private void DrawSubpageFrame(float viewW, float viewH, string title, string subtitle)
        {
            Color previous = GUI.color;

            // Dimmed key art sits behind the dashboard; the ink wash keeps the
            // subpages readable. Fall back to the live arena when art is absent.
            if (_keyArt is not null)
            {
                DrawCover(new Rect(0f, 0f, viewW, viewH), _keyArt);
            }

            GUI.color = new Color(Dark.r, Dark.g, Dark.b, _keyArt is not null ? 0.86f : 0.88f);
            GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);

            DrawGlow(new Rect(-viewH * 0.35f, viewH * 0.42f, viewH * 0.95f, viewH * 0.95f), _glowCyan, 0.26f);
            DrawGlow(new Rect(viewW - viewH * 0.55f, -viewH * 0.35f, viewH * 0.95f, viewH * 0.95f), _glowAmber, 0.26f);
            DrawPattern(new Rect(0f, 0f, viewW, viewH), 0.55f);
            if (_vignette is not null) GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), _vignette);

            GUI.color = previous;

            float cardW = Mathf.Min(viewW - 56f, 1120f);
            if (cardW < 700f) cardW = viewW - 28f;
            float cardH = viewH - 52f;
            float cardX = (viewW - cardW) * 0.5f;
            float cardY = 26f;
            float contentX = cardX + 34f;
            float contentW = cardW - 68f;

            GUI.Box(new Rect(cardX, cardY, cardW, cardH), GUIContent.none, _panelBox!);

            // Header: prototype logo mark, title, subtitle and a compact back button.
            DrawEmblem(new Rect(cardX + 26f, cardY + 8f, 72f, 72f), 0.85f);
            float titleX = cardX + 116f;
            float titleW = Mathf.Max(200f, cardW - 296f);
            GUI.Label(new Rect(titleX, cardY + 14f, titleW, 38f), title, _heading!);
            GUI.Label(new Rect(titleX, cardY + 52f, titleW, 22f),
                Fit(subtitle, _small!, titleW), _small);

            if (Button(new Rect(cardX + cardW - 164f, cardY + 25f, 132f, 42f), "<  BACK", _ghostButton!, SfxKind.UiBack))
            {
                StopLanDiscovery();
                _page = MenuPage.Main;
            }

            DrawDivider(contentX, cardY + 88f, contentW, _dividerAmber, 0.9f);
            DrawHazardBar(new Rect(contentX, cardY + 91f, Mathf.Min(120f, contentW), 3f), 0.35f);
        }

        private void GetSubpageContent(float viewW, float viewH, out float contentX, out float contentY, out float contentW, out float contentH, out float cardX, out float cardY, out float cardW, out float cardH)
        {
            cardW = Mathf.Min(viewW - 56f, 1120f);
            if (cardW < 700f) cardW = viewW - 28f;
            cardH = viewH - 52f;
            cardX = (viewW - cardW) * 0.5f;
            cardY = 26f;
            contentX = cardX + 34f;
            contentW = cardW - 68f;
            contentY = cardY + 106f;
            contentH = cardH - 106f - 44f;
        }

        // ------------------------------------------------------------------
        // Unified Settings hub: left category sidebar + content pane.
        // ------------------------------------------------------------------

        private void DrawSettings(float viewW, float viewH)
        {
            GetSubpageContent(viewW, viewH, out float contentX, out float contentY, out float contentW, out float contentH, out _, out _, out _, out _);

            float sideW = Mathf.Clamp(contentW * 0.22f, 176f, 224f);
            const float gap = 18f;
            float paneW = contentW - sideW - gap;

            DrawSettingsSidebar(new Rect(contentX, contentY, sideW, contentH));
            var pane = new Rect(contentX + sideW + gap, contentY, paneW, contentH);
            switch (_settingsCategory)
            {
                case SettingsCategory.Controls:
                    DrawTouchLayoutPanel(pane);
                    break;
                case SettingsCategory.Audio:
                    DrawAudioPanel(pane);
                    break;
                case SettingsCategory.InMatch:
                    DrawInMatchPanel(pane);
                    break;
                default:
                    DrawGraphicsPanel(pane);
                    break;
            }

            GUI.Label(new Rect(contentX, contentY + contentH + 12f, contentW, 20f),
                "ESC  BACK    /    Changes save automatically and apply immediately    /    " + ChaosDoomBrand.VersionLabel,
                _footer!);
        }

        private void DrawSettingsSidebar(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, _cardBox!);
            float x = rect.x + 14f;
            float y = rect.y + 14f;
            float w = rect.width - 28f;

            GUI.Label(new Rect(x, y, w, 18f), "CATEGORIES", _subheadingSmall!);
            DrawDivider(x, y + 24f, w, _dividerCyan, 0.7f);

            string[] labels = { "GRAPHICS", "CONTROLS", "AUDIO", "IN-MATCH" };
            string[] subs = { "PRESET / PERFORMANCE", "LAYOUT / BINDINGS", "MASTER / MUSIC / SFX", "FPS / SCREEN / RESET" };
            float rowY = y + 36f;
            for (int i = 0; i < labels.Length; i++)
            {
                bool selected = (int)_settingsCategory == i;
                var row = new Rect(x, rowY, w, 62f);
                if (Button(row, GUIContent.none, selected ? _selectedButton! : _button!, SfxKind.UiToggle))
                {
                    _settingsCategory = (SettingsCategory)i;
                }

                GUI.Label(new Rect(row.x + 10f, row.y + 10f, row.width - 20f, 20f), labels[i],
                    selected ? _subheading! : _subheadingSmall!);
                GUI.Label(new Rect(row.x + 10f, row.y + 34f, row.width - 20f, 16f),
                    Fit(subs[i], _small!, row.width - 20f), _small!);
                rowY += 70f;
            }

            GUI.Label(new Rect(x, rect.yMax - 34f, w, 20f), "SAVED ON THIS DEVICE", _eyebrow!);
        }

        private void DrawGraphicsPanel(Rect pane)
        {
            const float gap = 12f;
            float cardW = (pane.width - gap * 2f) / 3f;
            float cardH = Mathf.Min(282f, pane.height - 150f);
            GraphicsPreset current = AppSettings.Graphics;

            for (int i = 0; i <= (int)GraphicsPreset.High; i++)
            {
                GraphicsPreset preset = (GraphicsPreset)i;
                bool selected = preset == current;
                var rect = new Rect(pane.x + i * (cardW + gap), pane.y + 2f, cardW, cardH);
                GUI.Box(rect, GUIContent.none, selected ? _cardSelectedBox! : _cardBox!);

                float ix = rect.x + 16f;
                float iy = rect.y + 14f;
                float iw = rect.width - 32f;

                Color previous = GUI.color;
                GUI.color = selected ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                Texture2D? accentTex = selected ? _cyanSolid : _creamSolid;
                if (accentTex is not null)
                {
                    GUI.DrawTexture(new Rect(ix, iy, 32f, 3f), accentTex);
                }
                GUI.color = previous;

                GUI.Label(new Rect(ix, iy + 10f, iw, 16f), $"PRESET 0{i + 1}", _eyebrow!);
                GUI.Label(new Rect(ix, iy + 26f, iw, 38f), AppSettings.DisplayName(preset),
                    selected ? _presetNameSelected! : _presetName!);

                DrawPill(new Rect(ix, iy + 72f, 96f, 24f),
                    selected ? "ACTIVE" : "AVAILABLE",
                    selected ? Cyan : Muted,
                    _pillLabel);

                GUI.Label(new Rect(ix, iy + 106f, iw, 88f), AppSettings.Describe(preset), _bodyMutedWrap!);

                string target = preset switch
                {
                    GraphicsPreset.Low => "OLDER PHONES",
                    GraphicsPreset.Medium => "DEFAULT / MOST DEVICES",
                    _ => "DESKTOPS + FLAGSHIPS"
                };
                DrawDivider(ix, rect.y + cardH - 54f, iw, selected ? _dividerCyan : _dividerAmber, 0.7f);
                GUI.Label(new Rect(ix, rect.y + cardH - 42f, iw, 18f), target, _smallCaps!);
                GUI.Label(new Rect(ix, rect.y + cardH - 26f, iw, 18f),
                    selected ? "Selected for this device" : "Tap to apply", _small!);

                if (Button(rect, GUIContent.none, _invisibleButton!, SfxKind.UiToggle))
                {
                    _pendingGraphics = preset;
                }
            }

            float infoY = pane.y + cardH + 16f;
            float infoH = Mathf.Min(118f, pane.y + pane.height - infoY);
            if (infoH > 64f)
            {
                var infoRect = new Rect(pane.x, infoY, pane.width, infoH);
                GUI.Box(infoRect, GUIContent.none, _cardBox!);
                Color previous = GUI.color;
                GUI.color = Amber;
                if (_amberSolid is not null) GUI.DrawTexture(new Rect(infoRect.x + 18f, infoRect.y + 16f, 4f, infoH - 32f), _amberSolid);
                GUI.color = previous;

                GUI.Label(new Rect(infoRect.x + 34f, infoRect.y + 14f, infoRect.width - 54f, 16f),
                    "INSTANT APPLY", _eyebrow!);
                GUI.Label(new Rect(infoRect.x + 34f, infoRect.y + 34f, infoRect.width - 54f, 46f),
                    "Changing the preset applies immediately and also affects an active match. It only changes visual cost - every player sees the same arena, heroes and weapons.",
                    _bodyMutedWrap!);
                GUI.Label(new Rect(infoRect.x + 34f, infoRect.y + infoH - 28f, infoRect.width - 54f, 18f),
                    "Saved automatically and reused on the next launch.", _small!);
            }
        }

        private static readonly string[,] BindingRows =
        {
            { "Move", "W A S D", "Left stick" },
            { "Aim", "Mouse", "Drag / FIRE + drag" },
            { "Fire", "Left click", "FIRE (both sides)" },
            { "Jump / Jetpack", "Space / Shift", "JUMP / JET" },
            { "Abilities", "Q / E / F", "A1 / A2 / ULT" },
            { "Reload", "R", "RELOAD" },
            { "Rift Fist", "V / hold V", "MELEE" },
            { "Grenade", "G hold, release", "GRENADE hold" },
            { "Air Slam", "C", "SLAM" },
            { "Swap weapon", "Tab / 1 / 2", "SWAP" },
            { "Rematch", "Enter", "REMATCH" },
            { "Pause / Menu", "Esc", "MENU (top-left)" }
        };

        private void DrawTouchLayoutPanel(Rect pane)
        {
            const float gap = 16f;
            float leftW = Mathf.Clamp(pane.width * 0.38f, 248f, 330f);
            float rightW = pane.width - leftW - gap;
            var leftRect = new Rect(pane.x, pane.y, leftW, pane.height);
            var rightRect = new Rect(pane.x + leftW + gap, pane.y, rightW, pane.height);

            DrawTouchTuningCard(leftRect);
            DrawBindingsCard(rightRect);
        }

        private void DrawTouchTuningCard(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, _cardBox!);
            float x = rect.x + 16f;
            float y = rect.y + 14f;
            float w = rect.width - 32f;

            GUI.Label(new Rect(x, y, w - 80f, 18f), "TOUCH CONTROLS", _subheading!);
            GUI.Label(new Rect(x + w - 80f, y + 2f, 80f, 16f), "LIVE", _hintCyan!);
            DrawDivider(x, y + 26f, w, _dividerCyan, 0.7f);
            float rowY = y + 38f;

            int sensitivityStep = DrawStepperRow(new Rect(x, rowY, w, 72f), "LOOK SENSITIVITY",
                $"{AppSettings.AimSensitivity:0.0}x", "Touch drag and mouse look speed.");
            if (sensitivityStep != 0)
            {
                AppSettings.AimSensitivity = Mathf.Clamp(
                    AppSettings.AimSensitivity + sensitivityStep * 0.1f,
                    AppSettings.MinAimSensitivity,
                    AppSettings.MaxAimSensitivity);
            }
            rowY += 74f;

            int scaleStep = DrawStepperRow(new Rect(x, rowY, w, 72f), "BUTTON SIZE",
                $"{Mathf.RoundToInt(AppSettings.TouchButtonScale * 100f)}%", "Scales every on-screen button.");
            if (scaleStep != 0)
            {
                AppSettings.TouchButtonScale = Mathf.Clamp(
                    AppSettings.TouchButtonScale + scaleStep * 0.05f,
                    AppSettings.MinTouchButtonScale,
                    AppSettings.MaxTouchButtonScale);
            }
            rowY += 74f;

            int opacityStep = DrawStepperRow(new Rect(x, rowY, w, 72f), "BUTTON OPACITY",
                $"{Mathf.RoundToInt(AppSettings.TouchButtonOpacity * 100f)}%", "Lower keeps more of the arena visible.");
            if (opacityStep != 0)
            {
                AppSettings.TouchButtonOpacity = Mathf.Clamp(
                    AppSettings.TouchButtonOpacity + opacityStep * 0.1f,
                    AppSettings.MinTouchButtonOpacity,
                    AppSettings.MaxTouchButtonOpacity);
            }
            rowY += 74f;

            GUI.Label(new Rect(x, rowY, w, 16f), "HANDEDNESS", _subheadingSmall!);
            float btnW = (w - 8f) * 0.5f;
            bool left = AppSettings.LeftHanded;
            if (Button(new Rect(x, rowY + 22f, btnW, 36f), "RIGHT-HAND", left ? _buttonSmall! : _selectedButtonSmall!, SfxKind.UiToggle))
            {
                AppSettings.LeftHanded = false;
            }
            if (Button(new Rect(x + btnW + 8f, rowY + 22f, btnW, 36f), "LEFT-HAND", left ? _selectedButtonSmall! : _buttonSmall!, SfxKind.UiToggle))
            {
                AppSettings.LeftHanded = true;
            }
            rowY += 70f;

            float noteH = rect.yMax - 14f - rowY;
            if (noteH > 64f)
            {
                DrawDivider(x, rowY, w, _dividerAmber, 0.6f);
                GUI.Label(new Rect(x, rowY + 8f, w, 16f), "LIVE LAYOUT PREVIEW", _eyebrow!);
                float previewH = Mathf.Clamp(noteH - 34f, 54f, 88f);
                float previewW = Mathf.Min(w * 0.62f, previewH * 16f / 9f);
                var previewRect = new Rect(x, rowY + 28f, previewW, previewH);
                DrawTouchLayoutPreview(previewRect);
                float captionX = previewRect.xMax + 10f;
                float captionW = x + w - captionX;
                if (captionW > 48f)
                {
                    GUI.Label(new Rect(captionX, previewRect.y + 2f, captionW, previewH - 4f),
                        "Mirrors live with hand, size and opacity settings.",
                        _bodyMutedWrap!);
                }
            }
        }

        private void DrawTouchLayoutPreview(Rect rect)
        {
            if (rect.width < 24f || rect.height < 16f) return;

            Color previous = GUI.color;
            GUI.color = new Color(0.02f, 0.04f, 0.06f, 0.86f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;

            bool left = AppSettings.LeftHanded;
            float opacity = AppSettings.TouchButtonOpacity;
            float pixelRatio = rect.height / TouchControls.LogicalHeight;

            float MapX(float nx) => left ? 1f - nx : nx;
            float X(float nx) => rect.x + MapX(nx) * rect.width;
            float Y(float ny) => rect.yMax - ny * rect.height;

            if (_dotTex is not null)
            {
                // Movement stick (ring + inner nub).
                float stickR = 118f * pixelRatio;
                float sx = X(0.11f);
                float sy = Y(0.175f);
                GUI.color = new Color(1f, 1f, 1f, 0.10f * opacity);
                GUI.DrawTexture(new Rect(sx - stickR, sy - stickR, stickR * 2f, stickR * 2f), _dotTex);
                GUI.color = new Color(1f, 1f, 1f, 0.42f * opacity);
                GUI.DrawTexture(new Rect(sx - stickR, sy - stickR, stickR * 2f, stickR * 2f), _dotTex);
                float innerR = stickR * 0.78f;
                GUI.color = new Color(0.02f, 0.04f, 0.06f, 0.95f);
                GUI.DrawTexture(new Rect(sx - innerR, sy - innerR, innerR * 2f, innerR * 2f), _dotTex);
                float nubR = 48f * pixelRatio;
                GUI.color = new Color(1f, 1f, 1f, 0.52f * opacity);
                GUI.DrawTexture(new Rect(sx - nubR, sy - nubR, nubR * 2f, nubR * 2f), _dotTex);

                // Action cluster from the wide (18:9+) layout; mirrored when left-handed.
                DrawPreviewButton(rect, 0.935f, 0.135f, 84f, new Color(1f, 0.42f, 0.16f));
                DrawPreviewButton(rect, 0.11f, 0.44f, 60f, new Color(1f, 0.42f, 0.16f));
                DrawPreviewButton(rect, 0.950f, 0.345f, 56f, new Color(0.30f, 0.55f, 0.95f));
                DrawPreviewButton(rect, 0.960f, 0.530f, 56f, new Color(0.30f, 0.75f, 0.80f));
                DrawPreviewButton(rect, 0.615f, 0.125f, 46f, new Color(0.55f, 0.55f, 0.60f));
                DrawPreviewButton(rect, 0.830f, 0.125f, 50f, new Color(0.82f, 0.74f, 0.52f));
                DrawPreviewButton(rect, 0.300f, 0.160f, 54f, new Color(0.35f, 0.80f, 0.62f));
                DrawPreviewButton(rect, 0.500f, 0.400f, 52f, new Color(0.95f, 0.52f, 0.22f));
                DrawPreviewButton(rect, 0.470f, 0.620f, 46f, new Color(0.92f, 0.36f, 0.62f));
                DrawPreviewButton(rect, 0.705f, 0.205f, 54f, new Color(0.95f, 0.78f, 0.25f));
                DrawPreviewButton(rect, 0.755f, 0.415f, 54f, new Color(0.75f, 0.45f, 0.95f));
                DrawPreviewButton(rect, 0.845f, 0.575f, 60f, new Color(1f, 0.25f, 0.35f));
            }

            GUI.color = previous;
        }

        private void DrawPreviewButton(Rect rect, float nx, float ny, float logicalRadius, Color tint)
        {
            bool left = AppSettings.LeftHanded;
            float scale = AppSettings.TouchButtonScale;
            float opacity = AppSettings.TouchButtonOpacity;
            float pixelRatio = rect.height / TouchControls.LogicalHeight;
            if (left) nx = 1f - nx;

            float x = rect.x + nx * rect.width;
            float y = rect.yMax - ny * rect.height;
            float r = logicalRadius * pixelRatio * scale;
            GUI.color = new Color(tint.r, tint.g, tint.b, 0.62f * opacity);
            GUI.DrawTexture(new Rect(x - r, y - r, r * 2f, r * 2f), _dotTex!);
        }

        private int DrawStepperRow(Rect rect, string label, string value, string sub)
        {
            GUI.Label(new Rect(rect.x, rect.y, rect.width, 16f), label, _subheadingSmall!);
            var minusRect = new Rect(rect.x, rect.y + 22f, 44f, 34f);
            var plusRect = new Rect(rect.xMax - 44f, rect.y + 22f, 44f, 34f);
            var valueRect = new Rect(rect.x + 48f, rect.y + 22f, rect.width - 96f, 34f);
            int step = 0;
            if (Button(minusRect, "-", _buttonSmall!, SfxKind.UiToggle)) step = -1;
            GUI.Label(valueRect, value, _centerValue!);
            if (Button(plusRect, "+", _buttonSmall!, SfxKind.UiToggle)) step = 1;
            GUI.Label(new Rect(rect.x, rect.y + 56f, rect.width, 14f), Fit(sub, _small!, rect.width), _small!);
            return step;
        }

        private void DrawBindingsCard(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, _cardBox!);
            float x = rect.x + 16f;
            float y = rect.y + 14f;
            float w = rect.width - 32f;

            GUI.Label(new Rect(x, y, w - 130f, 18f), "CONTROLS & BINDINGS", _subheading!);
            GUI.Label(new Rect(x + w - 130f, y + 2f, 130f, 16f), "DESKTOP  /  TOUCH", _hintCyan!);
            DrawDivider(x, y + 26f, w, _dividerCyan, 0.7f);

            float actionW = w * 0.28f;
            float desktopW = w * 0.36f;
            float touchX = x + actionW + desktopW + 10f;
            float touchW = w - actionW - desktopW - 10f;
            float headerY = y + 34f;
            GUI.Label(new Rect(x, headerY, actionW, 16f), "ACTION", _smallCaps!);
            GUI.Label(new Rect(x + actionW + 4f, headerY, desktopW, 16f), "KEYBOARD + MOUSE", _smallCaps!);
            GUI.Label(new Rect(touchX, headerY, touchW, 16f), "TOUCH", _smallCaps!);

            float rowH = 27f;
            float rowY = headerY + 22f;
            Color previous = GUI.color;
            for (int i = 0; i < BindingRows.GetLength(0); i++)
            {
                if ((i & 1) == 0)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.028f);
                    GUI.DrawTexture(new Rect(x - 6f, rowY - 1f, w + 12f, rowH - 2f), Texture2D.whiteTexture);
                    GUI.color = previous;
                }

                GUI.Label(new Rect(x, rowY + 3f, actionW, 20f),
                    Fit(BindingRows[i, 0], _value!, actionW - 4f), _value!);
                GUI.Label(new Rect(x + actionW + 4f, rowY + 3f, desktopW - 6f, 20f),
                    Fit(BindingRows[i, 1], _key!, desktopW - 6f), _key!);
                GUI.Label(new Rect(touchX, rowY + 3f, touchW, 20f),
                    Fit(BindingRows[i, 2], _bodyMuted!, touchW), _bodyMuted!);
                rowY += rowH;
            }

            GUI.Label(new Rect(x, rect.yMax - 32f, w, 18f),
                Fit("Touch controls replace the keyboard layout automatically on phones and tablets.", _small!, w),
                _small!);
        }

        private void DrawAudioPanel(Rect rect)
        {
            float cardW = Mathf.Min(rect.width, 760f);
            var card = new Rect(rect.x, rect.y, cardW, Mathf.Min(rect.height, 392f));
            GUI.Box(card, GUIContent.none, _cardBox!);
            float x = card.x + 18f;
            float y = card.y + 16f;
            float w = card.width - 36f;

            GUI.Label(new Rect(x, y, w - 140f, 18f), "AUDIO", _subheading!);
            GUI.Label(new Rect(x + w - 140f, y + 2f, 140f, 16f), "APPLIES IMMEDIATELY", _hintCyan!);
            DrawDivider(x, y + 26f, w, _dividerCyan, 0.7f);
            float rowY = y + 38f;

            int master = DrawVolumeRow(new Rect(x, rowY, w, 92f), "MASTER VOLUME", "Overall gain for music and effects.", AppSettings.MasterVolume);
            if (master >= 0) AppSettings.MasterVolume = master / 100f;
            rowY += 96f;

            int music = DrawVolumeRow(new Rect(x, rowY, w, 92f), "MUSIC", "Menu music bed.", AppSettings.MusicVolume);
            if (music >= 0) AppSettings.MusicVolume = music / 100f;
            rowY += 96f;

            int sfx = DrawVolumeRow(new Rect(x, rowY, w, 92f), "SOUND EFFECTS", "Weapons, abilities, footsteps and UI blips.", AppSettings.SfxVolume);
            if (sfx >= 0) AppSettings.SfxVolume = sfx / 100f;

            float actionsY = card.yMax - 58f;
            // The button helper plays the success blip itself at the current
            // master/SFX volume, so it doubles as the level preview.
            _ = Button(new Rect(x, actionsY, 184f, 38f), "TEST SOUND", _buttonSmall!, SfxKind.UiSuccess);

            GUI.Label(new Rect(x + 200f, actionsY + 8f, w - 200f, 20f),
                "Volume changes affect the active menu loop and in-match audio.", _small!);
        }

        private int DrawVolumeRow(Rect rect, string label, string sub, float value)
        {
            int currentPercent = Mathf.Clamp(Mathf.RoundToInt(value * 100f), 0, 100);
            GUI.Label(new Rect(rect.x, rect.y, rect.width - 100f, 16f), label, _subheadingSmall!);
            GUI.Label(new Rect(rect.x + rect.width - 100f, rect.y + 1f, 100f, 16f),
                $"{currentPercent}%", _hintCyan!);

            int[] steps = { 0, 25, 50, 75, 100 };
            const float gap = 8f;
            float bw = (rect.width - gap * (steps.Length - 1)) / steps.Length;
            int chosen = -1;
            for (int i = 0; i < steps.Length; i++)
            {
                bool selected = currentPercent == steps[i];
                var btn = new Rect(rect.x + i * (bw + gap), rect.y + 24f, bw, 36f);
                if (Button(btn, $"{steps[i]}%", selected ? _selectedButtonSmall! : _buttonSmall!, SfxKind.UiToggle))
                {
                    chosen = steps[i];
                }
            }

            GUI.Label(new Rect(rect.x, rect.y + 66f, rect.width, 14f), Fit(sub, _small!, rect.width), _small!);
            return chosen;
        }

        private void DrawInMatchPanel(Rect rect)
        {
            float cardW = Mathf.Min(rect.width, 760f);
            var card = new Rect(rect.x, rect.y, cardW, 264f);
            GUI.Box(card, GUIContent.none, _cardBox!);
            float x = card.x + 18f;
            float y = card.y + 16f;
            float w = card.width - 36f;

            GUI.Label(new Rect(x, y, w - 140f, 18f), "IN-MATCH", _subheading!);
            GUI.Label(new Rect(x + w - 140f, y + 2f, 140f, 16f), "SOLO + LAN", _hintCyan!);
            DrawDivider(x, y + 26f, w, _dividerCyan, 0.7f);

            DrawToggleRow(new Rect(x, y + 42f, w, 86f), "SHOW FPS",
                "Draws a small frame-rate counter in the corner during matches.",
                AppSettings.ShowFps, value => AppSettings.ShowFps = value);
            DrawToggleRow(new Rect(x, y + 138f, w, 86f), "KEEP SCREEN AWAKE",
                "Prevents the display from sleeping during solo and LAN matches.",
                AppSettings.KeepAwake, value => AppSettings.KeepAwake = value);

            var resetCard = new Rect(rect.x, card.yMax + 16f, cardW, Mathf.Max(96f, rect.yMax - (card.yMax + 16f)));
            GUI.Box(resetCard, GUIContent.none, _cardBox!);
            float rx = resetCard.x + 18f;
            float ry = resetCard.y + 14f;
            float rw = resetCard.width - 36f;
            GUI.Label(new Rect(rx, ry, rw, 16f), "RESTORE DEFAULTS", _eyebrow!);
            GUI.Label(new Rect(rx, ry + 22f, rw - 190f, 42f),
                "Resets graphics, audio, touch layout and in-match options on this device. Menu selections and LAN host history are kept.",
                _bodyMutedWrap!);
            if (Button(new Rect(resetCard.xMax - 190f, resetCard.y + 22f, 172f, 42f),
                    "RESTORE", _buttonSmall!, SfxKind.UiToggle))
            {
                _pendingGraphics = GraphicsPreset.Medium;
                AppSettings.ResetToDefaults();
            }
        }

        private void DrawToggleRow(Rect rect, string label, string sub, bool current, Action<bool> apply)
        {
            GUI.Label(new Rect(rect.x, rect.y, rect.width - 170f, 16f), label, _subheadingSmall!);
            float bw = 78f;
            float bx = rect.xMax - bw * 2f - 8f;
            if (Button(new Rect(bx, rect.y - 2f, bw, 34f), "OFF", current ? _buttonSmall! : _selectedButtonSmall!, SfxKind.UiToggle))
            {
                apply(false);
            }
            if (Button(new Rect(bx + bw + 8f, rect.y - 2f, bw, 34f), "ON", current ? _selectedButtonSmall! : _buttonSmall!, SfxKind.UiToggle))
            {
                apply(true);
            }
            GUI.Label(new Rect(rect.x, rect.y + 36f, rect.width, 34f), sub, _bodyMutedWrap!);
        }

        // ------------------------------------------------------------------
        // Hotspot LAN page
        // ------------------------------------------------------------------

        private void DrawLan(float viewW, float viewH)
        {
            EnsureLanDiscovery();

            GetSubpageContent(viewW, viewH, out float contentX, out float contentY, out float contentW, out float contentH, out _, out _, out _, out _);

            float colH = contentH - 88f;
            float actionY = contentY + colH + 14f;
            float gap = 22f;
            float leftW = (contentW - gap) * 0.51f;
            float rightW = contentW - gap - leftW;

            DrawLanSetupColumn(new Rect(contentX, contentY, leftW, colH));
            DrawLanConnectionColumn(new Rect(contentX + leftW + gap, contentY, rightW, colH));

            float bx = contentX;
            float bw = 236f;
            if (Button(new Rect(bx, actionY, bw, 54f), "HOST HOTSPOT", _primaryButtonSmall!, SfxKind.UiOpen))
            {
                _pendingRole = "lanhost";
                _pendingPlay = true;
            }

            bx += bw + 12f;
            if (Button(new Rect(bx, actionY, bw, 54f), "JOIN HOTSPOT", _cyanButton!, SfxKind.UiOpen))
            {
                string address = (_lanHostAddress ?? string.Empty).Trim();
                if (!LanDiscoveryProtocol.TryParseHostPort(address, LanDiscoveryProtocol.DefaultTcpPort, out _, out _))
                {
                    _lanMessage = "Enter the host IP (like 192.168.43.1) or pick a discovered host.";
                    _lanHasFailure = true;
                    PlayUi(SfxKind.UiError, 0.4f);
                }
                else
                {
                    _lanHostAddress = address;
                    _lanHasFailure = false;
                    _pendingRole = "lanclient";
                    _pendingPlay = true;
                }
            }

            bx += bw + 12f;
            if (Button(new Rect(bx, actionY, 140f, 54f), "<  BACK", _ghostButton!, SfxKind.UiBack))
            {
                StopLanDiscovery();
                _page = MenuPage.Main;
            }

            float rightTextX = bx + 140f + 16f;
            float rightTextW = contentX + contentW - rightTextX;
            if (rightTextW > 130f && !NetworkBoot.IsAvailable)
            {
                GUI.Label(new Rect(rightTextX, actionY + 10f, rightTextW, 18f), "WEBGL BUILD", _hintCyan!);
                GUI.Label(new Rect(rightTextX, actionY + 28f, rightTextW, 18f), "Host/Join fall back to offline bots.", _footer!);
            }
            else if (rightTextW > 130f)
            {
                GUI.Label(new Rect(rightTextX, actionY + 10f, rightTextW, 18f), "LOCAL NETWORK", _hintCyan!);
                GUI.Label(new Rect(rightTextX, actionY + 28f, rightTextW, 18f), "TCP 47800 / UDP 47801", _footer!);
            }

            GUI.Label(new Rect(contentX, actionY + 64f, contentW, 20f),
                "ESC  BACK    /    CLI: -chaosLanHost & -chaosLanClient    /    " + ChaosDoomBrand.VersionLabel,
                _footer!);
        }

        private void DrawLanSetupColumn(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, _cardBox!);
            float x = rect.x + 18f;
            float y = rect.y + 14f;
            float w = rect.width - 36f;

            // Mode
            GUI.Label(new Rect(x, y, w, 18f), "MODE", _subheadingSmall!);
            int modeCount = MatchLaunchSettings.GameModeIds.Length;
            const float modeGap = 10f;
            float modeW = (w - modeGap * (modeCount - 1)) / modeCount;
            for (int i = 0; i < modeCount; i++)
            {
                bool selected = i == _selectedModeIndex;
                var modeRect = new Rect(x + i * (modeW + modeGap), y + 24f, modeW, 54f);
                if (Button(modeRect, GUIContent.none, selected ? _selectedButton! : _button!))
                {
                    _selectedModeIndex = i;
                }

                GUI.Label(new Rect(modeRect.x + 6f, modeRect.y + 8f, modeRect.width - 12f, 22f),
                    MatchLaunchSettings.GameModeLabels[i].ToUpperInvariant(), _modeTitle!);
                GUI.Label(new Rect(modeRect.x + 6f, modeRect.y + 29f, modeRect.width - 12f, 16f),
                    i == 0 ? "4v4 / TEAM" : "16 SOLO / FFA", _modeSub!);
            }

            string modeLine = SelectedGameModeId == "mode.ffa"
                ? "Solo free-for-all. Most kills when the timer expires wins."
                : "Two squads of four. Most kills when the timer expires wins.";
            GUI.Label(new Rect(x, y + 84f, w, 20f), Fit(modeLine, _small!, w), _small);

            // Hero
            float heroY = y + 120f;
            GUI.Label(new Rect(x, heroY, w, 18f), "HERO", _subheadingSmall!);
            GUI.Label(new Rect(x + w - 150f, heroY + 2f, 150f, 16f),
                _heroCatalog is null ? "LOADING..." : $"{_heroCatalog.Heroes.Count} HEROES", _hintCyan!);

            var leftArrow = new Rect(x, heroY + 24f, 46f, 54f);
            var rightArrow = new Rect(x + w - 46f, heroY + 24f, 46f, 54f);
            var heroBox = new Rect(x + 54f, heroY + 24f, w - 108f, 54f);
            if (Button(leftArrow, "<", _button!)) CycleHero(-1);
            if (Button(rightArrow, ">", _button!)) CycleHero(1);
            GUI.Box(heroBox, GUIContent.none, _cardBox!);

            HeroEntryData? hero = SelectedHero;
            string role = hero?.Role ?? "Tank";
            float health = hero?.Health ?? 280f;
            float speed = hero?.Speed ?? 5.6f;
            int difficulty = hero?.Difficulty ?? 1;
            GUI.Label(new Rect(heroBox.x + 7f, heroBox.y + 8f, heroBox.width - 14f, 22f),
                SelectedHeroName.ToUpperInvariant(), _centerValue!);
            GUI.Label(new Rect(heroBox.x + 7f, heroBox.y + 30f, heroBox.width - 14f, 18f),
                Fit($"{role.ToUpperInvariant()} / {health:0} HP / SPD {speed:0.0}", _centerSmall!, heroBox.width - 14f),
                _centerSmall);

            GUI.Label(new Rect(x, heroY + 84f, w, 18f),
                Fit($"Default kit + M1 Tap  /  Difficulty {difficulty} of 5", _small!, w), _small);

            // Duration
            float durY = heroY + 122f;
            GUI.Label(new Rect(x, durY, w - 120f, 18f), "DURATION", _subheadingSmall!);
            GUI.Label(new Rect(x + w - 120f, durY + 2f, 120f, 16f), "TIME LIMIT", _hintCyan!);

            var minusRect = new Rect(x, durY + 24f, 106f, 46f);
            var plusRect = new Rect(x + w - 106f, durY + 24f, 106f, 46f);
            var timeRect = new Rect(x + 114f, durY + 24f, w - 228f, 46f);
            if (Button(minusRect, "- 60s", _buttonSmall!))
            {
                _durationSeconds = Mathf.Clamp(_durationSeconds - 60f,
                    MatchLaunchSettings.MinDurationSeconds, MatchLaunchSettings.MaxDurationSeconds);
            }

            if (Button(plusRect, "+ 60s", _buttonSmall!))
            {
                _durationSeconds = Mathf.Clamp(_durationSeconds + 60f,
                    MatchLaunchSettings.MinDurationSeconds, MatchLaunchSettings.MaxDurationSeconds);
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.4f);
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.10f + 0.06f * pulse);
            if (_glowCyan is not null) GUI.DrawTexture(new Rect(timeRect.x - 16f, timeRect.y - 16f, timeRect.width + 32f, timeRect.height + 32f), _glowCyan);
            GUI.color = previous;
            GUI.Label(timeRect, MatchLaunchSettings.FormatDuration(_durationSeconds), _centerValue!);

            float presetY = durY + 78f;
            float presetW = (w - 12f) / 3f;
            float[] presets = { 120f, 300f, 600f };
            string[] presetLabels = { "2 MIN", "5 MIN", "10 MIN" };
            for (int i = 0; i < presets.Length; i++)
            {
                bool selected = Mathf.Approximately(_durationSeconds, presets[i]);
                if (Button(new Rect(x + i * (presetW + 6f), presetY, presetW, 32f), presetLabels[i],
                        selected ? _selectedButtonSmall! : _buttonSmall!, SfxKind.UiToggle))
                {
                    _durationSeconds = presets[i];
                }
            }

            GUI.Label(new Rect(x, presetY + 42f, w, 18f),
                Fit("60-600 seconds. Most kills when the timer expires wins.", _small!, w), _small);
        }

        private void DrawLanConnectionColumn(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, _cardBox!);
            float x = rect.x + 18f;
            float y = rect.y + 14f;
            float w = rect.width - 36f;

            GUI.Label(new Rect(x, y, w, 18f), "SESSION NAME", _subheadingSmall!);
            _sessionName = GUI.TextField(new Rect(x, y + 22f, w, 36f), _sessionName ?? string.Empty, 64, _textField!);

            float joinY = y + 72f;
            GUI.Label(new Rect(x, joinY, w, 18f), "HOST IP  /  JOIN", _subheadingSmall!);
            var scanRect = new Rect(x + w - 124f, joinY + 22f, 124f, 36f);
            _lanHostAddress = GUI.TextField(new Rect(x, joinY + 22f, w - 134f, 36f),
                _lanHostAddress ?? string.Empty, 64, _textField!);
            if (Button(scanRect, "SCAN LAN", _buttonSmall!, SfxKind.UiToggle))
            {
                StopLanDiscovery();
                _lanHasFailure = false;
                _lanMessage = "Scanning the local hotspot/LAN...";
                EnsureLanDiscovery();
            }

            // Discovered hosts
            float listY = joinY + 70f;
            GUI.Label(new Rect(x, listY, w - 130f, 18f), "DISCOVERED HOSTS", _subheadingSmall!);
            bool scanning = _lanDiscoveryStarted && _lanHosts.Count == 0;
            string scanState = _lanHosts.Count > 0
                ? $"{_lanHosts.Count} FOUND"
                : scanning
                    ? "SCANNING..."
                    : LanDiscoveryBridge.IsAvailable ? "NONE YET" : "UNAVAILABLE";
            GUI.Label(new Rect(x + w - 130f, listY + 2f, 130f, 16f), scanState,
                _lanHosts.Count > 0 ? _hintCyan! : _smallCaps!);

            float areaTop = listY + 24f;
            float areaHeight = 116f;
            if (_lanHosts.Count > 0)
            {
                for (int i = 0; i < _lanHosts.Count && i < 3; i++)
                {
                    LanDiscoveredHost host = _lanHosts[i];
                    string endpoint = $"{host.Address}:{host.Advertisement.TcpPort}";
                    bool selected = string.Equals(_lanHostAddress, endpoint, StringComparison.Ordinal) ||
                                    string.Equals(_lanHostAddress, host.Address, StringComparison.Ordinal);
                    string hostLabel = $"{endpoint}  /  {LanDiscoveryProtocol.ModeLabel(host.Advertisement.GameMode)}  /  {host.Advertisement.SessionName}";
                    if (Button(new Rect(x, areaTop + i * 36f, w, 31f),
                            Fit(hostLabel, selected ? _selectedButtonSmall! : _buttonSmall!, w - 16f),
                            selected ? _selectedButtonSmall! : _buttonSmall!))
                    {
                        _lanHostAddress = endpoint;
                        _lanHasFailure = false;
                        _lanMessage = $"Selected {host.Address} - press JOIN HOTSPOT.";
                    }
                }
            }
            else
            {
                string emptyText;
                if (!LanDiscoveryBridge.IsAvailable)
                {
                    emptyText = "LAN discovery is unavailable in this build (WebGL falls back to offline play).";
                }
                else if (!string.IsNullOrEmpty(_lanMessage))
                {
                    emptyText = _lanMessage;
                }
                else if (scanning)
                {
                    emptyText = "Scanning the local hotspot/LAN for hosts...";
                }
                else
                {
                    emptyText = "No hosts found yet. Start a host on the same hotspot or type its IP above.";
                }

                GUI.Box(new Rect(x, areaTop, w, 66f), GUIContent.none, _cardBox!);
                GUI.Label(new Rect(x + 14f, areaTop + 12f, w - 28f, 46f), emptyText, _bodyMutedWrap!);
            }

            float statusY = areaTop + areaHeight + 2f;
            if (string.IsNullOrEmpty(_lanMessage) ||
                (_lanHosts.Count == 0 && _lanMessage.StartsWith("Scanning", StringComparison.Ordinal)))
            {
                GUI.Label(new Rect(x, statusY, w, 18f),
                    LanDiscoveryBridge.IsAvailable
                        ? "Hosts answer UDP discovery on the local hotspot."
                        : "No network sockets in WebGL - offline bot fallback.",
                    _small);
            }
            else
            {
                GUI.Label(new Rect(x, statusY, w, 18f), Fit(_lanMessage, _small!, w), _small);
            }

            float infoY = statusY + 26f;
            float infoH = rect.y + rect.height - 14f - infoY;
            if (infoH > 54f)
            {
                DrawDivider(x, infoY, w, _dividerCyan, 0.6f);
                GUI.Label(new Rect(x, infoY + 8f, w, 16f), "HOW HOTSPOT PLAY WORKS", _eyebrow!);
                GUI.Label(new Rect(x, infoY + 26f, w, Mathf.Min(60f, infoH - 30f)),
                    "1. Host taps HOST HOTSPOT and shares the shown IP.\n2. Friends scan the LAN or type the IP.\n3. Everyone on the same hotspot fights - no internet needed.",
                    _bodyMutedWrap!);
            }
        }

        private void CycleHero(int direction)
        {
            if (_heroCatalog is null || _heroCatalog.Heroes.Count == 0) return;

            int index = 0;
            for (int i = 0; i < _heroCatalog.Heroes.Count; i++)
            {
                if (string.Equals(_heroCatalog.Heroes[i].Id, _selectedHeroId, StringComparison.Ordinal))
                {
                    index = i;
                    break;
                }
            }

            int count = _heroCatalog.Heroes.Count;
            index = ((index + direction) % count + count) % count;
            _selectedHeroId = _heroCatalog.Heroes[index].Id;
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
    }
}
