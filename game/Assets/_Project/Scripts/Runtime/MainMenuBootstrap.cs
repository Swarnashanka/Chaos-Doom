#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Networking;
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
            Controls,
            Graphics,
            Lan
        }

        private const float LogicalHeight = TouchControls.LogicalHeight;

        private static readonly Color Cream = ChaosDoomBrand.Cream;
        private static readonly Color Amber = ChaosDoomBrand.Amber;
        private static readonly Color Cyan = ChaosDoomBrand.Cyan;
        private static readonly Color Muted = ChaosDoomBrand.Muted;
        private static readonly Color Dark = ChaosDoomBrand.Ink;
        private static readonly Color Hot = ChaosDoomBrand.AmberHot;

        private MenuPage _page = MenuPage.Main;
        private bool _inMatch;
        private GameObject? _matchObject;
        private GameObject? _backdrop;
        private Camera? _camera;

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
                _page = MenuPage.Main;
                BuildBackdrop();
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
                    StartSoloMatch();
                }
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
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
                _lanMessage = "Scanning the local hotspot/LAN...";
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
            _glowAmber = ChaosDoomBrand.MakeRadialGlow(128, new Color(Amber.r, Amber.g, Amber.b, 0.9f));
            _glowCyan = ChaosDoomBrand.MakeRadialGlow(128, new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f));
            _vignette = ChaosDoomBrand.MakeVignette(128, 0.72f);
            _bottomFade = ChaosDoomBrand.MakeVerticalGradient(64,
                new Color(Dark.r, Dark.g, Dark.b, 0f),
                new Color(Dark.r, Dark.g, Dark.b, 0.90f));
            _grid = ChaosDoomBrand.MakeGrid(64, 0.06f);
            _hazard = ChaosDoomBrand.MakeStripes(32, 8, new Color(Amber.r, Amber.g, Amber.b, 0.85f));
            _dotTex = ChaosDoomBrand.MakeRounded(16, 8f, 1f, Color.white, Color.white);

            _panelTex = ChaosDoomBrand.MakeRounded(64, 22f, 1.6f,
                new Color(0.032f, 0.044f, 0.072f, 0.94f),
                new Color(0.34f, 0.44f, 0.58f, 0.45f));
            _cardTex = ChaosDoomBrand.MakeRounded(64, 16f, 1.5f,
                new Color(0.050f, 0.068f, 0.105f, 0.80f),
                new Color(0.42f, 0.52f, 0.66f, 0.34f));
            _cardSelectedTex = ChaosDoomBrand.MakeRounded(64, 16f, 2.2f,
                new Color(0.045f, 0.130f, 0.160f, 0.92f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.95f));
            _pillTex = ChaosDoomBrand.MakeRounded(32, 15f, 1.2f,
                new Color(0.070f, 0.095f, 0.140f, 0.82f),
                new Color(0.52f, 0.62f, 0.76f, 0.34f));

            _amberSolid = ChaosDoomBrand.MakeSolid(Amber);
            _cyanSolid = ChaosDoomBrand.MakeSolid(Cyan);
            _creamSolid = ChaosDoomBrand.MakeSolid(Cream);
            _dividerAmber = ChaosDoomBrand.MakeHorizontalGradient(64,
                new Color(Amber.r, Amber.g, Amber.b, 0.85f),
                new Color(Amber.r, Amber.g, Amber.b, 0f));
            _dividerCyan = ChaosDoomBrand.MakeHorizontalGradient(64,
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.65f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0f));

            _btnNormal = ChaosDoomBrand.MakeRounded(64, 16f, 1.5f,
                new Color(0.072f, 0.096f, 0.145f, 0.94f),
                new Color(0.45f, 0.55f, 0.68f, 0.45f));
            _btnHover = ChaosDoomBrand.MakeRounded(64, 16f, 2.0f,
                new Color(0.112f, 0.148f, 0.215f, 0.98f),
                new Color(Amber.r, Amber.g, Amber.b, 0.92f));
            _btnActive = ChaosDoomBrand.MakeRounded(64, 16f, 2.0f,
                new Color(0.162f, 0.192f, 0.255f, 1f),
                new Color(Hot.r, Hot.g, Hot.b, 0.96f));
            _btnSelected = ChaosDoomBrand.MakeRounded(64, 16f, 2.2f,
                new Color(0.052f, 0.155f, 0.190f, 0.96f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.96f));

            _btnPrimary = ChaosDoomBrand.MakeRounded(64, 18f, 2.0f,
                new Color(1f, 0.480f, 0.100f, 0.98f),
                new Color(1f, 0.780f, 0.400f, 0.95f));
            _btnPrimaryHover = ChaosDoomBrand.MakeRounded(64, 18f, 2.0f,
                new Color(1f, 0.580f, 0.200f, 1f),
                new Color(1f, 0.920f, 0.680f, 1f));
            _btnPrimaryActive = ChaosDoomBrand.MakeRounded(64, 18f, 2.0f,
                new Color(0.900f, 0.390f, 0.060f, 1f),
                new Color(1f, 0.740f, 0.440f, 1f));

            _btnCyan = ChaosDoomBrand.MakeRounded(64, 18f, 2.0f,
                new Color(0.190f, 0.760f, 0.850f, 0.98f),
                new Color(0.780f, 0.980f, 1f, 0.96f));
            _btnCyanHover = ChaosDoomBrand.MakeRounded(64, 18f, 2.0f,
                new Color(0.270f, 0.840f, 0.930f, 1f),
                new Color(0.940f, 1f, 1f, 1f));
            _btnCyanActive = ChaosDoomBrand.MakeRounded(64, 18f, 2.0f,
                new Color(0.130f, 0.650f, 0.750f, 1f),
                new Color(0.700f, 0.950f, 1f, 1f));

            _btnGhost = ChaosDoomBrand.MakeRounded(64, 16f, 1.3f,
                new Color(0.048f, 0.062f, 0.092f, 0.55f),
                new Color(0.45f, 0.55f, 0.68f, 0.32f));
            _btnGhostHover = ChaosDoomBrand.MakeRounded(64, 16f, 1.6f,
                new Color(0.100f, 0.122f, 0.170f, 0.85f),
                new Color(1f, 0.660f, 0.360f, 0.78f));

            _inputTex = ChaosDoomBrand.MakeRounded(32, 10f, 1.4f,
                new Color(0.022f, 0.032f, 0.052f, 0.94f),
                new Color(0.42f, 0.52f, 0.65f, 0.42f));
            _inputFocusTex = ChaosDoomBrand.MakeRounded(32, 10f, 2.0f,
                new Color(0.026f, 0.045f, 0.072f, 0.98f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.96f));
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
        }

        // ------------------------------------------------------------------
        // OnGUI
        // ------------------------------------------------------------------

        private void OnGUI()
        {
            if (_inMatch) return;
            EnsureStyles();

            float ui = TouchControls.UiScale;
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
                case MenuPage.Controls:
                    DrawSubpageFrame(viewW, viewH, "CONTROLS", "Keyboard + mouse on desktop, on-screen touch controls on phones and tablets.");
                    DrawControls(viewW, viewH);
                    break;
                case MenuPage.Graphics:
                    DrawSubpageFrame(viewW, viewH, "GRAPHICS", "Performance is local to this device. Every player still sees the same arena, heroes and weapons.");
                    DrawGraphics(viewW, viewH);
                    break;
                case MenuPage.Lan:
                    DrawSubpageFrame(viewW, viewH, "HOTSPOT LAN", "Host or join over the same Wi-Fi hotspot or local network - no internet, no cloud relay.");
                    DrawLan(viewW, viewH);
                    break;
                default:
                    DrawMain(viewW, viewH);
                    break;
            }

            GUI.matrix = previousMatrix;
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
            float panelW = Mathf.Clamp(viewW * 0.47f, 520f, 660f);
            float x = 44f;
            float contentW = panelW - x * 2f;
            float top = 26f;

            // Prototype key art fills the open side when present; otherwise the
            // live textured Riftyard arena remains visible behind the menu.
            if (_keyArt is not null)
            {
                Color bgPrevious = GUI.color;
                GUI.color = new Color(Dark.r, Dark.g, Dark.b, 0.94f);
                GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);
                GUI.color = bgPrevious;

                float artX = Mathf.Max(0f, panelW - 2f);
                DrawCover(new Rect(artX, 0f, Mathf.Max(1f, viewW - artX), viewH), _keyArt, 0.5f, 0.35f);
            }

            // Scrims keep the sidebar copy readable while the heroes stay bright
            // on the right half, mirroring the prototype main menu composition.
            if (_leftFade is not null)
            {
                GUI.DrawTexture(new Rect(0f, 0f, panelW + 210f, viewH), _leftFade);
            }

            DrawPattern(new Rect(0f, 0f, viewW, viewH), _keyArt is null ? 0.35f : 0.14f);
            if (_bottomFade is not null) GUI.DrawTexture(new Rect(0f, viewH - 230f, viewW, 230f), _bottomFade);
            if (_vignette is not null) GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), _vignette);

            // Glass side panel with a subtle grid and split ice/fire edge accents.
            if (_panelBox is not null)
            {
                GUI.Box(new Rect(-24f, -24f, panelW + 24f, viewH + 48f), GUIContent.none, _panelBox);
            }

            DrawPattern(new Rect(0f, 0f, panelW, viewH), 0.55f);
            Color previousColor = GUI.color;
            GUI.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f);
            if (_cyanSolid is not null) GUI.DrawTexture(new Rect(panelW - 3f, 0f, 3f, viewH * 0.5f), _cyanSolid);
            GUI.color = new Color(Amber.r, Amber.g, Amber.b, 0.92f);
            if (_amberSolid is not null) GUI.DrawTexture(new Rect(panelW - 3f, viewH * 0.5f, 3f, viewH * 0.5f), _amberSolid);
            GUI.color = previousColor;

            // Moving scanline inside the panel.
            float scanY = Mathf.Repeat(Time.unscaledTime * 42f, viewH);
            previousColor = GUI.color;
            GUI.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.055f);
            if (_cyanSolid is not null) GUI.DrawTexture(new Rect(0f, scanY, panelW - 3f, 2f), _cyanSolid);
            GUI.color = previousColor;

            // Prototype logo lockup: the supplied CHAOS DOOM mark already carries
            // the metallic wordmark, so only the strapline and match summary sit
            // beside it instead of repeating the title text.
            float logoSize = 172f;
            DrawEmblem(new Rect(x, top, logoSize, logoSize));
            float textX = x + logoSize + 10f;
            float textW = Mathf.Max(120f, panelW - 24f - textX);
            DrawPillRight(panelW - 24f, top + 4f, ChaosDoomBrand.VersionLabel, Cyan, _pillLabel);

            string tagline = ChaosDoomBrand.Tagline;
            int splitIndex = tagline.IndexOf(". ", StringComparison.Ordinal);
            string taglineA = splitIndex > 0 ? tagline.Substring(0, splitIndex + 1) : tagline;
            string taglineB = splitIndex > 0 ? tagline.Substring(splitIndex + 2) : string.Empty;
            GUI.Label(new Rect(textX, top + 46f, textW, 18f), "RIFTYARD ARENA", _eyebrow!);
            GUI.Label(new Rect(textX, top + 68f, textW, 20f), Fit(taglineA, _tagline!, textW), _tagline);
            if (!string.IsNullOrEmpty(taglineB))
            {
                GUI.Label(new Rect(textX, top + 87f, textW, 20f), Fit(taglineB, _tagline!, textW), _tagline);
            }

            GUI.Label(new Rect(textX, top + 116f, textW, 18f),
                Fit($"{SelectedGameModeLabel.ToUpperInvariant()}  /  {MatchLaunchSettings.FormatDuration(_durationSeconds)}", _smallCaps!, textW),
                _smallCaps);

            DrawDivider(x, top + 190f, contentW, _dividerAmber, 0.9f);

            // Primary CTA.
            float by = top + 204f;
            float primaryW = Mathf.Min(404f, contentW);
            var playRect = new Rect(x, by, primaryW, 86f);
            if (GUI.Button(playRect, "PLAY", _primaryButton!))
            {
                _pendingRole = "offline";
                _pendingPlay = true;
            }

            string playCaption = SelectedGameModeId == "mode.ffa" ? "16P FFA  >" : "SOLO VS BOTS  >";
            GUI.Label(new Rect(playRect.x + 120f, playRect.y + 32f, playRect.width - 146f, 22f),
                playCaption, _primaryCaption!);

            by += 98f;
            float halfW = (contentW - 12f) * 0.5f;
            if (GUI.Button(new Rect(x, by, halfW, 48f), "CONTROLS", _button!))
            {
                _page = MenuPage.Controls;
            }

            if (GUI.Button(new Rect(x + halfW + 12f, by, halfW, 48f), "GRAPHICS", _button!))
            {
                _page = MenuPage.Graphics;
            }

            by += 60f;
            var lanRect = new Rect(x, by, contentW, 54f);
            if (GUI.Button(lanRect, "HOTSPOT LAN", _lanButton!))
            {
                _page = MenuPage.Lan;
            }

            GUI.Label(new Rect(lanRect.x + lanRect.width - 132f, lanRect.y + 18f, 112f, 20f),
                "NO INTERNET", _buttonHint!);

#if !UNITY_WEBGL
            by += 66f;
            if (GUI.Button(new Rect(x, by, 134f, 38f), "QUIT", _ghostButton!))
            {
                _pendingQuit = true;
            }
#endif

            GUI.Label(new Rect(x, viewH - 34f, contentW, 20f),
                "ENTER  PLAY    /    CLICK OR TAP TO SELECT    /    " + ChaosDoomBrand.VersionLabel,
                _footer!);

            // Top-right connectivity pill.
            bool networkingReady = NetworkBoot.IsAvailable;
            string networkLabel = networkingReady ? "HOTSPOT LAN READY" : "OFFLINE BOT MATCH";
            DrawPillRight(viewW - 28f, 30f, networkLabel, networkingReady ? Cyan : Amber, _pillLabel);

            // Match briefing card on the open key art side.
            float cardW = Mathf.Min(352f, viewW - panelW - 72f);
            if (cardW >= 270f)
            {
                float cardX = viewW - cardW - 28f;
                float cardY = viewH - 262f;
                DrawBriefingCard(new Rect(cardX, cardY, cardW, 230f));
            }
        }

        private void DrawBriefingCard(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, _cardBox!);

            Color previous = GUI.color;
            GUI.color = new Color(Amber.r, Amber.g, Amber.b, 0.85f);
            if (_amberSolid is not null) GUI.DrawTexture(new Rect(rect.x + 20f, rect.y + 0f, 56f, 3f), _amberSolid);
            GUI.color = previous;

            HeroEntryData? hero = SelectedHero;
            string role = hero?.Role ?? "Tank";
            float health = hero?.Health ?? 280f;
            float speed = hero?.Speed ?? 5.6f;
            int difficulty = hero?.Difficulty ?? 1;

            GUI.Label(new Rect(rect.x + 20f, rect.y + 16f, rect.width - 40f, 16f), "MATCH BRIEFING", _eyebrow!);
            GUI.Label(new Rect(rect.x + rect.width - 140f, rect.y + 16f, 120f, 16f),
                "RIFTYARD", _hintCyan!);

            GUI.Label(new Rect(rect.x + 20f, rect.y + 34f, rect.width - 150f, 40f),
                SelectedHeroName.ToUpperInvariant(), _heroName!);

            if (_pillBox is not null)
            {
                string roleText = role.ToUpperInvariant();
                float roleW = Mathf.Max(70f, _pillLabel!.CalcSize(new GUIContent(roleText)).x + 30f);
                Rect roleRect = new Rect(rect.x + rect.width - roleW - 18f, rect.y + 40f, roleW, 24f);
                GUI.Box(roleRect, GUIContent.none, _pillBox);
                GUI.Label(new Rect(roleRect.x, roleRect.y, roleRect.width - 8f, roleRect.height),
                    roleText, _heroRole);
            }

            float statY = rect.y + 88f;
            float colW = (rect.width - 40f) / 3f;
            DrawStat(rect.x + 20f, statY, colW, "HEALTH", $"{health:0} HP");
            DrawStat(rect.x + 20f + colW, statY, colW, "SPEED", $"{speed:0.0} M/S");
            DrawStat(rect.x + 20f + colW * 2f, statY, colW, "DIFFICULTY", $"{difficulty} / 5");

            DrawDivider(rect.x + 20f, rect.y + 140f, rect.width - 40f, _dividerCyan, 0.75f);

            float rowY = rect.y + 152f;
            string modeShort = SelectedGameModeId == "mode.ffa" ? "FFA 16P" : "TDM 4v4";
            DrawStat(rect.x + 20f, rowY, colW, "MODE", modeShort, _statValue!);
            DrawStat(rect.x + 20f + colW, rowY, colW, "TIMER", MatchLaunchSettings.FormatDuration(_durationSeconds), _statValue!);
            DrawStat(rect.x + 20f + colW * 2f, rowY, colW, "GRAPHICS", AppSettings.DisplayName(AppSettings.Graphics), _statValue!);

            GUI.Label(new Rect(rect.x + 20f, rect.y + 200f, rect.width - 40f, 18f),
                Fit("Default kit + M1 Tap  /  Riftyard Arena", _small!, rect.width - 40f), _small);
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

            if (GUI.Button(new Rect(cardX + cardW - 164f, cardY + 25f, 132f, 42f), "<  BACK", _ghostButton!))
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
        // Controls page
        // ------------------------------------------------------------------

        private void DrawControls(float viewW, float viewH)
        {
            GetSubpageContent(viewW, viewH, out float contentX, out float contentY, out float contentW, out float contentH, out _, out _, out _, out _);

            float gap = 20f;
            float colW = (contentW - gap) * 0.5f;
            float colH = contentH;
            DrawControlColumn(new Rect(contentX, contentY, colW, colH), "DESKTOP", "13 BINDINGS", DesktopControls);
            DrawControlColumn(new Rect(contentX + colW + gap, contentY, colW, colH), "TOUCH", "12 BINDINGS", TouchControlRows);

            GUI.Label(new Rect(contentX, contentY + contentH + 12f, contentW, 20f),
                "ESC  BACK    /    On touch devices the on-screen controls replace the keyboard layout automatically.",
                _footer!);
        }

        private static readonly string[,] DesktopControls =
        {
            { "W A S D", "Move" },
            { "Mouse", "Aim" },
            { "Left click", "Fire" },
            { "Space", "Jump" },
            { "Shift", "Jetpack" },
            { "Q / E / F", "Ability 1 / 2 / Ultimate" },
            { "R", "Reload" },
            { "V / hold V", "Rift Fist light combo / heavy" },
            { "G (hold)", "Cook grenade, release to throw" },
            { "C", "Air slam while airborne" },
            { "Tab / 1 / 2", "Swap primary and sidearm" },
            { "Enter", "Rematch after the match" },
            { "Esc", "Pause menu" }
        };

        private static readonly string[,] TouchControlRows =
        {
            { "Left stick", "Move" },
            { "Drag screen", "Aim" },
            { "FIRE (both)", "Shoot, hold + drag" },
            { "JUMP / JET", "Jump / jetpack" },
            { "RELOAD / SWAP", "Reload / swap weapon" },
            { "MELEE", "Rift Fist combo (hold = heavy)" },
            { "GRENADE", "Hold to cook, release to throw" },
            { "SLAM", "Air slam while airborne" },
            { "A1 / A2 / ULT", "Abilities and ultimate" },
            { "MENU", "Pause menu (top-left HUD)" },
            { "REMATCH", "Shown after the match ends" },
            { "Orientation", "Landscape only" }
        };

        private void DrawControlColumn(Rect rect, string title, string countLabel, string[,] rows)
        {
            GUI.Box(rect, GUIContent.none, _cardBox!);

            float x = rect.x + 20f;
            float y = rect.y + 16f;
            float width = rect.width - 40f;
            GUI.Label(new Rect(x, y, width - 110f, 22f), title, _subheading!);
            GUI.Label(new Rect(x + width - 110f, y + 2f, 110f, 18f), countLabel, _hintCyan!);
            DrawDivider(x, y + 28f, width, _dividerCyan, 0.7f);

            float keyW = Mathf.Min(160f, width * 0.42f);
            float rowH = 34f;
            float rowY = y + 40f;
            Color previous = GUI.color;
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                if ((i & 1) == 0)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.028f);
                    GUI.DrawTexture(new Rect(x - 6f, rowY - 2f, width + 12f, rowH - 2f), Texture2D.whiteTexture);
                    GUI.color = previous;
                }

                GUI.Label(new Rect(x, rowY + 5f, keyW, 22f), rows[i, 0], _key!);
                GUI.Label(new Rect(x + keyW + 10f, rowY + 5f, width - keyW - 10f, 22f),
                    Fit(rows[i, 1], _value!, width - keyW - 10f),
                    _value);
                rowY += rowH;
            }
        }

        // ------------------------------------------------------------------
        // Graphics page
        // ------------------------------------------------------------------

        private void DrawGraphics(float viewW, float viewH)
        {
            GetSubpageContent(viewW, viewH, out float contentX, out float contentY, out float contentW, out float contentH, out _, out _, out _, out _);

            const float gap = 16f;
            float cardW = (contentW - gap * 2f) / 3f;
            float cardH = 282f;
            GraphicsPreset current = AppSettings.Graphics;

            for (int i = 0; i <= (int)GraphicsPreset.High; i++)
            {
                GraphicsPreset preset = (GraphicsPreset)i;
                bool selected = preset == current;
                var rect = new Rect(contentX + i * (cardW + gap), contentY + 2f, cardW, cardH);
                GUI.Box(rect, GUIContent.none, selected ? _cardSelectedBox! : _cardBox!);

                float ix = rect.x + 20f;
                float iy = rect.y + 18f;
                float iw = rect.width - 40f;

                Color previous = GUI.color;
                GUI.color = selected ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                Texture2D? accentTex = selected ? _cyanSolid : _creamSolid;
                if (accentTex is not null)
                {
                    GUI.DrawTexture(new Rect(ix, iy, 36f, 3f), accentTex);
                }

                GUI.color = previous;

                GUI.Label(new Rect(ix, iy + 12f, iw, 16f), $"PRESET 0{i + 1}", _eyebrow!);
                GUI.Label(new Rect(ix, iy + 30f, iw, 42f), AppSettings.DisplayName(preset),
                    selected ? _presetNameSelected! : _presetName!);

                DrawPill(new Rect(ix, iy + 78f, 104f, 24f),
                    selected ? "ACTIVE" : "AVAILABLE",
                    selected ? Cyan : Muted,
                    _pillLabel);

                GUI.Label(new Rect(ix, iy + 114f, iw, 88f), AppSettings.Describe(preset), _bodyMutedWrap!);

                string target = preset switch
                {
                    GraphicsPreset.Low => "OLDER PHONES",
                    GraphicsPreset.Medium => "DEFAULT / MOST DEVICES",
                    _ => "DESKTOPS + FLAGSHIPS"
                };
                DrawDivider(ix, rect.y + cardH - 58f, iw, selected ? _dividerCyan : _dividerAmber, 0.7f);
                GUI.Label(new Rect(ix, rect.y + cardH - 44f, iw, 18f), target, _smallCaps!);
                GUI.Label(new Rect(ix, rect.y + cardH - 28f, iw, 18f),
                    selected ? "Selected for this device" : "Tap to apply", _small);

                // Invisible hit target drawn last so the whole card is clickable.
                if (GUI.Button(rect, GUIContent.none, _invisibleButton!))
                {
                    _pendingGraphics = preset;
                }
            }

            float infoY = contentY + cardH + 18f;
            float infoH = Mathf.Min(118f, contentH - cardH - 32f);
            if (infoH > 70f)
            {
                var infoRect = new Rect(contentX, infoY, contentW, infoH);
                GUI.Box(infoRect, GUIContent.none, _cardBox!);
                Color previous = GUI.color;
                GUI.color = Amber;
                if (_amberSolid is not null) GUI.DrawTexture(new Rect(infoRect.x + 18f, infoRect.y + 18f, 4f, infoH - 36f), _amberSolid);
                GUI.color = previous;

                GUI.Label(new Rect(infoRect.x + 34f, infoRect.y + 16f, infoRect.width - 54f, 16f),
                    "INSTANT APPLY", _eyebrow!);
                GUI.Label(new Rect(infoRect.x + 34f, infoRect.y + 36f, infoRect.width - 54f, 46f),
                    "Changing the preset applies immediately and also affects an active match. It only changes visual cost - every player sees the same arena, heroes and weapons.",
                    _bodyMutedWrap!);
                GUI.Label(new Rect(infoRect.x + 34f, infoRect.y + infoH - 30f, infoRect.width - 54f, 18f),
                    "Saved automatically and reused on the next launch.", _small);
            }

            GUI.Label(new Rect(contentX, contentY + contentH + 12f, contentW, 20f),
                "ESC  BACK    /    Changes save for the next launch", _footer!);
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
            if (GUI.Button(new Rect(bx, actionY, bw, 54f), "HOST HOTSPOT", _primaryButtonSmall!))
            {
                _pendingRole = "lanhost";
                _pendingPlay = true;
            }

            bx += bw + 12f;
            if (GUI.Button(new Rect(bx, actionY, bw, 54f), "JOIN HOTSPOT", _cyanButton!))
            {
                string address = (_lanHostAddress ?? string.Empty).Trim();
                if (!LanDiscoveryProtocol.TryParseHostPort(address, LanDiscoveryProtocol.DefaultTcpPort, out _, out _))
                {
                    _lanMessage = "Enter the host IP (like 192.168.43.1) or pick a discovered host.";
                }
                else
                {
                    _lanHostAddress = address;
                    _pendingRole = "lanclient";
                    _pendingPlay = true;
                }
            }

            bx += bw + 12f;
            if (GUI.Button(new Rect(bx, actionY, 140f, 54f), "<  BACK", _ghostButton!))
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
                if (GUI.Button(modeRect, GUIContent.none, selected ? _selectedButton! : _button!))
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
            if (GUI.Button(leftArrow, "<", _button!)) CycleHero(-1);
            if (GUI.Button(rightArrow, ">", _button!)) CycleHero(1);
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
            if (GUI.Button(minusRect, "- 60s", _buttonSmall!))
            {
                _durationSeconds = Mathf.Clamp(_durationSeconds - 60f,
                    MatchLaunchSettings.MinDurationSeconds, MatchLaunchSettings.MaxDurationSeconds);
            }

            if (GUI.Button(plusRect, "+ 60s", _buttonSmall!))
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
                if (GUI.Button(new Rect(x + i * (presetW + 6f), presetY, presetW, 32f), presetLabels[i],
                        selected ? _selectedButtonSmall! : _buttonSmall!))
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
            if (GUI.Button(scanRect, "SCAN LAN", _buttonSmall!))
            {
                StopLanDiscovery();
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
                    if (GUI.Button(new Rect(x, areaTop + i * 36f, w, 31f),
                            Fit(hostLabel, selected ? _selectedButtonSmall! : _buttonSmall!, w - 16f),
                            selected ? _selectedButtonSmall! : _buttonSmall!))
                    {
                        _lanHostAddress = endpoint;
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
