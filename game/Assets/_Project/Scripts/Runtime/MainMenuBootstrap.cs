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
    /// Front-end menu for the offline demo. Runs before a match starts, shows
    /// the Riftyard arena as a slowly orbiting backdrop, and offers Play,
    /// Controls and Graphics (Low / Medium / High performance presets). The
    /// whole screen is laid out in the same 720-unit-tall landscape space as
    /// the HUD and touch controls; portrait viewports get a rotate prompt.
    ///
    /// Launch switches used by the headless/network paths (<c>-chaosMode</c>,
    /// <c>-chaosHost</c>, <c>-chaosClient</c>, <c>-chaosServer</c> or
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

        private static readonly Color Cream = new Color(0.957f, 0.937f, 0.902f, 1f);
        private static readonly Color Amber = new Color(1f, 0.48f, 0.10f, 1f);
        private static readonly Color Cyan = new Color(0.23f, 0.85f, 0.92f, 1f);
        private static readonly Color Muted = new Color(0.62f, 0.70f, 0.77f, 1f);
        private static readonly Color Dark = new Color(0.07f, 0.05f, 0.03f, 1f);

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

        private Texture2D? _panelTex;
        private Texture2D? _cardTex;
        private Texture2D? _amberSolid;
        private Texture2D? _cyanSolid;
        private Texture2D? _btnNormal;
        private Texture2D? _btnHover;
        private Texture2D? _btnActive;
        private Texture2D? _btnPrimary;
        private Texture2D? _btnPrimaryHover;
        private Texture2D? _btnPrimaryActive;
        private Texture2D? _btnSelected;

        private GUIStyle? _titleCream;
        private GUIStyle? _titleAmber;
        private GUIStyle? _tagline;
        private GUIStyle? _heading;
        private GUIStyle? _subheading;
        private GUIStyle? _body;
        private GUIStyle? _bodyWrap;
        private GUIStyle? _bodyMuted;
        private GUIStyle? _bodyMutedWrap;
        private GUIStyle? _small;
        private GUIStyle? _key;
        private GUIStyle? _value;
        private GUIStyle? _centerLabel;
        private GUIStyle? _centerValue;
        private GUIStyle? _primaryButton;
        private GUIStyle? _button;
        private GUIStyle? _selectedButton;
        private GUIStyle? _cardBox;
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
            DestroyTexture(ref _panelTex);
            DestroyTexture(ref _cardTex);
            DestroyTexture(ref _amberSolid);
            DestroyTexture(ref _cyanSolid);
            DestroyTexture(ref _btnNormal);
            DestroyTexture(ref _btnHover);
            DestroyTexture(ref _btnActive);
            DestroyTexture(ref _btnPrimary);
            DestroyTexture(ref _btnPrimaryHover);
            DestroyTexture(ref _btnPrimaryActive);
            DestroyTexture(ref _btnSelected);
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
            _panelTex = MakeRoundedTexture(64, 16f, 2, new Color(0.045f, 0.058f, 0.085f, 0.90f), new Color(0.42f, 0.52f, 0.64f, 0.42f));
            _cardTex = MakeRoundedTexture(64, 16f, 2, new Color(0.045f, 0.058f, 0.085f, 0.76f), new Color(1f, 0.48f, 0.10f, 0.50f));

            _amberSolid = MakeSolidTexture(Amber);
            _cyanSolid = MakeSolidTexture(Cyan);

            _btnNormal = MakeRoundedTexture(64, 14f, 2, new Color(0.10f, 0.13f, 0.19f, 0.92f), new Color(0.45f, 0.55f, 0.68f, 0.50f));
            _btnHover = MakeRoundedTexture(64, 14f, 2, new Color(0.16f, 0.20f, 0.28f, 0.97f), new Color(1f, 0.48f, 0.10f, 0.90f));
            _btnActive = MakeRoundedTexture(64, 14f, 2, new Color(0.22f, 0.26f, 0.34f, 0.99f), new Color(1f, 0.70f, 0.35f, 0.95f));
            _btnPrimary = MakeRoundedTexture(64, 16f, 2, new Color(1f, 0.48f, 0.10f, 0.97f), new Color(1f, 0.76f, 0.38f, 0.95f));
            _btnPrimaryHover = MakeRoundedTexture(64, 16f, 2, new Color(1f, 0.58f, 0.20f, 1f), new Color(1f, 0.90f, 0.62f, 1f));
            _btnPrimaryActive = MakeRoundedTexture(64, 16f, 2, new Color(0.90f, 0.39f, 0.06f, 1f), new Color(1f, 0.72f, 0.42f, 1f));
            _btnSelected = MakeRoundedTexture(64, 14f, 3, new Color(0.10f, 0.22f, 0.26f, 0.98f), new Color(0.23f, 0.85f, 0.92f, 0.98f));
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeRoundedTexture(int size, float radius, int borderPx, Color fill, Color border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float py = y + 0.5f - half;
                    float qx = Mathf.Abs(px) - (half - radius);
                    float qy = Mathf.Abs(py) - (half - radius);
                    float ox = Mathf.Max(qx, 0f);
                    float oy = Mathf.Max(qy, 0f);
                    float dist = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    Color color = dist > -borderPx ? border : fill;
                    color.a *= alpha;
                    pixels[y * size + x] = color;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _titleCream = new GUIStyle(GUI.skin.label)
            {
                fontSize = 72,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                normal = { textColor = Cream }
            };
            _titleAmber = new GUIStyle(_titleCream)
            {
                normal = { textColor = Amber }
            };
            _heading = new GUIStyle(GUI.skin.label)
            {
                fontSize = 38,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = Amber }
            };
            _subheading = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = Cyan }
            };
            _tagline = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = Cream }
            };
            _body = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                wordWrap = false,
                normal = { textColor = Cream }
            };
            _bodyWrap = new GUIStyle(_body) { wordWrap = true };
            _bodyMuted = new GUIStyle(_body) { normal = { textColor = Muted } };
            _bodyMutedWrap = new GUIStyle(_bodyWrap) { normal = { textColor = Muted } };
            _small = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = false,
                normal = { textColor = Muted }
            };
            _key = new GUIStyle(_body)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Amber }
            };
            _value = new GUIStyle(_body) { fontSize = 15 };
            _centerLabel = new GUIStyle(_body)
            {
                fontSize = 18,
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

            _primaryButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 30,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(18, 18, 18, 18),
                normal = { background = _btnPrimary, textColor = Dark },
                hover = { background = _btnPrimaryHover, textColor = Dark },
                active = { background = _btnPrimaryActive, textColor = Dark }
            };

            _button = new GUIStyle(GUI.skin.button)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(18, 18, 18, 18),
                normal = { background = _btnNormal, textColor = Cream },
                hover = { background = _btnHover, textColor = Color.white },
                active = { background = _btnActive, textColor = Amber }
            };

            _selectedButton = new GUIStyle(_button)
            {
                normal = { background = _btnSelected, textColor = Cream },
                hover = { background = _btnSelected, textColor = Color.white }
            };

            _cardBox = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(18, 18, 18, 18),
                normal = { background = _cardTex }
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
                GUI.color = new Color(0f, 0f, 0f, 0.80f);
                GUI.DrawTexture(new Rect(0f, 0f, viewW, viewH), Texture2D.whiteTexture);
                GUI.color = previous;
                GUI.Label(new Rect(0f, viewH * 0.5f - 24f, viewW, 48f),
                    "Rotate your device to landscape",
                    new GUIStyle(_heading) { fontSize = 26, alignment = TextAnchor.MiddleCenter });
                GUI.matrix = previousMatrix;
                return;
            }

            switch (_page)
            {
                case MenuPage.Controls:
                    DrawPanel(viewW, viewH, Mathf.Min(920f, viewW * 0.72f));
                    DrawControls(viewW, viewH);
                    break;
                case MenuPage.Graphics:
                    DrawPanel(viewW, viewH, Mathf.Min(920f, viewW * 0.72f));
                    DrawGraphics(viewW, viewH);
                    break;
                case MenuPage.Lan:
                    DrawPanel(viewW, viewH, Mathf.Min(920f, viewW * 0.72f));
                    DrawLan(viewW, viewH);
                    break;
                default:
                    DrawPanel(viewW, viewH, Mathf.Min(680f, viewW * 0.54f));
                    DrawMain(viewW, viewH);
                    break;
            }

            GUI.matrix = previousMatrix;
        }

        private void DrawPanel(float viewW, float viewH, float panelW)
        {
            // Slightly oversized so only the right-hand corners are rounded.
            GUI.Box(new Rect(-20f, -20f, panelW + 20f, viewH + 40f), GUIContent.none, _cardBox);
            Color previous = GUI.color;
            GUI.color = Amber;
            GUI.DrawTexture(new Rect(panelW - 4f, 0f, 4f, viewH), _amberSolid);
            GUI.color = previous;
        }

        private void DrawMain(float viewW, float viewH)
        {
            float panelW = Mathf.Min(680f, viewW * 0.54f);
            float x = 54f;

            Color previousColor = GUI.color;
            GUI.color = Amber;
            GUI.DrawTexture(new Rect(x, 78f, 6f, 122f), _amberSolid);
            GUI.color = previousColor;

            GUI.Label(new Rect(x + 24f, 70f, panelW - x - 30f, 84f), "CHAOS", _titleCream);
            GUI.Label(new Rect(x + 24f, 136f, panelW - x - 30f, 84f), "DOOM", _titleAmber);

            GUI.color = Cyan;
            GUI.DrawTexture(new Rect(x + 26f, 224f, 92f, 4f), _cyanSolid);
            GUI.color = previousColor;

            GUI.Label(new Rect(x + 26f, 238f, panelW - x - 40f, 24f),
                "THE WORLD ENDED. THE PARTY STARTED.",
                _tagline);
            string flavor = SelectedGameModeId == "mode.ffa"
                ? "RIFTYARD  ·  16-PLAYER FREE FOR ALL  ·  SOLO VS BOTS"
                : $"RIFTYARD  ·  {SelectedGameModeLabel}  ·  SOLO VS BOTS";
            GUI.Label(new Rect(x + 26f, 266f, panelW - x - 40f, 22f), flavor, _small);

            float bx = x + 2f;
            float bw = Mathf.Min(370f, panelW - bx - 44f);
            float by = 306f;

            if (GUI.Button(new Rect(bx, by, bw, 82f), "PLAY", _primaryButton))
            {
                _pendingRole = "offline";
                _pendingPlay = true;
            }

            by += 92f;
            if (GUI.Button(new Rect(bx, by, bw, 52f), "CONTROLS", _button))
            {
                _page = MenuPage.Controls;
            }

            by += 62f;
            if (GUI.Button(new Rect(bx, by, bw, 52f), "GRAPHICS", _button))
            {
                _page = MenuPage.Graphics;
            }

            by += 62f;
            if (GUI.Button(new Rect(bx, by, bw, 52f), "LAN / CUSTOM", _button))
            {
                _page = MenuPage.Lan;
            }

#if !UNITY_WEBGL
            by += 62f;
            if (GUI.Button(new Rect(bx, by, 190f, 44f), "QUIT", _button))
            {
                _pendingQuit = true;
            }
#endif

            // Status column beside PLAY.
            float sx = bx + bw + 22f;
            float sw = panelW - sx - 30f;
            if (sw > 110f)
            {
                GUI.Label(new Rect(sx, 308f, sw, 20f), "GRAPHICS", _small);
                GUI.Label(new Rect(sx, 326f, sw, 26f), AppSettings.DisplayName(AppSettings.Graphics), _subheading);
                GUI.Label(new Rect(sx, 358f, sw, 20f), "MATCH", _small);
                GUI.Label(new Rect(sx, 376f, sw, 22f),
                    Fit($"{SelectedGameModeLabel} · {SelectedHeroName}", _body!, sw), _body);
                GUI.Label(new Rect(sx, 400f, sw, 20f),
                    $"{MatchLaunchSettings.FormatDuration(_durationSeconds)}  ·  MOST KILLS", _small);
            }

            // Hero card on the right side over the arena when there is room.
            if (viewW - panelW > 380f)
            {
                HeroEntryData? hero = SelectedHero;
                string role = hero?.Role ?? "Tank";
                float health = hero?.Health ?? 280f;
                float cw = 324f;
                float cx = viewW - cw - 28f;
                float cy = viewH - 150f;
                GUI.Box(new Rect(cx, cy, cw, 118f), GUIContent.none, _cardBox);
                GUI.Label(new Rect(cx + 18f, cy + 12f, cw - 36f, 26f),
                    $"{SelectedHeroName.ToUpperInvariant()} · {role.ToUpperInvariant()}", _subheading);
                GUI.Label(new Rect(cx + 18f, cy + 40f, cw - 36f, 22f), $"{role}  ·  {health:0} HP", _body);
                GUI.Label(new Rect(cx + 18f, cy + 64f, cw - 36f, 22f), "Default kit + M1 Tap", _bodyMuted);
                GUI.Label(new Rect(cx + 18f, cy + 88f, cw - 36f, 20f),
                    $"{SelectedGameModeLabel}  ·  {MatchLaunchSettings.FormatDuration(_durationSeconds)}  ·  Riftyard", _small);
            }

            GUI.Label(new Rect(x + 26f, viewH - 40f, panelW - x - 40f, 22f),
                "ENTER  play    ·    click or tap to choose    ·    v0.2 offline demo",
                _small);
        }

        private void DrawControls(float viewW, float viewH)
        {
            float panelW = Mathf.Min(920f, viewW * 0.72f);
            float x = 54f;
            float contentW = panelW - x - 46f;

            GUI.Label(new Rect(x, 46f, contentW, 48f), "CONTROLS", _heading);
            GUI.Label(new Rect(x, 96f, contentW, 22f),
                "Play with keyboard and mouse on desktop, or the on-screen touch controls on a phone or tablet.",
                _bodyMuted);

            float colW = (contentW - 30f) * 0.5f;
            DrawControlColumn(x, 146f, colW, "DESKTOP", DesktopControls);
            DrawControlColumn(x + colW + 30f, 146f, colW, "TOUCH", TouchControlRows);

            if (GUI.Button(new Rect(x, viewH - 96f, 240f, 52f), "BACK", _button))
            {
                _page = MenuPage.Main;
            }
            GUI.Label(new Rect(x + 264f, viewH - 76f, contentW - 264f, 22f),
                "Esc also goes back",
                _small);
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

        private void DrawControlColumn(float x, float y, float width, string title, string[,] rows)
        {
            GUI.Label(new Rect(x, y, width, 26f), title, _subheading);

            float keyW = Mathf.Min(138f, width * 0.44f);
            float rowY = y + 34f;
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                GUI.Label(new Rect(x, rowY, keyW, 24f), rows[i, 0], _key);
                GUI.Label(new Rect(x + keyW + 8f, rowY, width - keyW - 8f, 24f),
                    Fit(rows[i, 1], _value!, width - keyW - 8f),
                    _value);
                rowY += 32f;
            }
        }

        private void DrawGraphics(float viewW, float viewH)
        {
            float panelW = Mathf.Min(920f, viewW * 0.72f);
            float x = 54f;
            float contentW = panelW - x - 46f;

            GUI.Label(new Rect(x, 46f, contentW, 48f), "GRAPHICS", _heading);
            GUI.Label(new Rect(x, 96f, contentW, 46f),
                "Performance and quality preference for this device. It only changes visual cost. Every player sees the same arena, heroes and weapons. Saved automatically.",
                _bodyMutedWrap);

            GraphicsPreset current = AppSettings.Graphics;
            float by = 160f;
            const float buttonW = 300f;
            for (int i = 0; i <= (int)GraphicsPreset.High; i++)
            {
                GraphicsPreset preset = (GraphicsPreset)i;
                bool selected = preset == current;
                string label = selected ? $"{AppSettings.DisplayName(preset)}  ·  ACTIVE" : AppSettings.DisplayName(preset);
                GUIStyle style = selected ? _selectedButton! : _button!;
                if (GUI.Button(new Rect(x, by, buttonW, 60f), label, style))
                {
                    _pendingGraphics = preset;
                }

                GUI.Label(new Rect(x + buttonW + 24f, by + 6f, contentW - buttonW - 24f, 24f),
                    AppSettings.DisplayName(preset),
                    selected ? _subheading : _value);
                GUI.Label(new Rect(x + buttonW + 24f, by + 28f, contentW - buttonW - 24f, 42f),
                    AppSettings.Describe(preset),
                    _bodyMutedWrap);
                by += 80f;
            }

            GUI.Label(new Rect(x, by + 12f, contentW, 66f),
                "LOW is for older phones, MEDIUM is the default for most devices, HIGH is for desktops and recent flagship phones. Changing the preset applies immediately and also affects an active match.",
                _bodyMutedWrap);

            if (GUI.Button(new Rect(x, viewH - 96f, 240f, 52f), "BACK", _button))
            {
                _page = MenuPage.Main;
            }
            GUI.Label(new Rect(x + 264f, viewH - 76f, contentW - 264f, 22f),
                "Changes save for the next launch",
                _small);
        }

        private void DrawLan(float viewW, float viewH)
        {
            EnsureLanDiscovery();

            float panelW = Mathf.Min(920f, viewW * 0.72f);
            float x = 54f;
            float contentW = panelW - x - 46f;

            GUI.Label(new Rect(x, 32f, contentW, 48f), "HOTSPOT LAN / CUSTOM MATCH", _heading);
            GUI.Label(new Rect(x, 78f, contentW, 42f),
                "Host or join directly over the same Wi-Fi hotspot/local network with no internet or cloud service. Select mode, hero and match length; if a network session cannot start it falls back to a local bot match.",
                _bodyMutedWrap);

            // Mode selector
            GUI.Label(new Rect(x, 126f, contentW, 22f), "MODE", _subheading);
            int modeCount = MatchLaunchSettings.GameModeIds.Length;
            const float modeGap = 10f;
            float modeW = (contentW - modeGap * (modeCount - 1)) / modeCount;
            for (int i = 0; i < modeCount; i++)
            {
                bool selected = i == _selectedModeIndex;
                GUIStyle style = selected ? _selectedButton! : _button!;
                string label = MatchLaunchSettings.GameModeLabels[i] + (selected ? "  -  ACTIVE" : string.Empty);
                if (GUI.Button(new Rect(x + i * (modeW + modeGap), 148f, modeW, 42f), label, style))
                {
                    _selectedModeIndex = i;
                }
            }

            // Hero selector
            GUI.Label(new Rect(x, 198f, contentW, 22f), "HERO", _subheading);
            if (GUI.Button(new Rect(x, 220f, 58f, 50f), "<", _button))
            {
                CycleHero(-1);
            }
            if (GUI.Button(new Rect(x + contentW - 58f, 220f, 58f, 50f), ">", _button))
            {
                CycleHero(1);
            }
            GUI.Box(new Rect(x + 68f, 220f, contentW - 136f, 50f), GUIContent.none, _cardBox);
            HeroEntryData? hero = SelectedHero;
            string heroLine = hero is null
                ? $"{SelectedHeroName.ToUpperInvariant()}  -  DEFAULT KIT + M1 TAP"
                : $"{hero.Name.ToUpperInvariant()}  -  {hero.Role.ToUpperInvariant()}  -  {hero.Health:0} HP";
            GUI.Label(new Rect(x + 78f, 220f, contentW - 156f, 50f), Fit(heroLine, _centerValue!, contentW - 156f), _centerValue);
            GUI.Label(new Rect(x, 274f, contentW, 20f),
                _heroCatalog is null
                    ? "Loading hero catalog..."
                    : $"{_heroCatalog.Heroes.Count} heroes from heroes.json  -  Default kit + M1 Tap",
                _small);

            // Duration selector
            GUI.Label(new Rect(x, 296f, contentW, 22f), "DURATION", _subheading);
            if (GUI.Button(new Rect(x, 318f, 132f, 44f), "- 60s", _button))
            {
                _durationSeconds = Mathf.Clamp(_durationSeconds - 60f,
                    MatchLaunchSettings.MinDurationSeconds, MatchLaunchSettings.MaxDurationSeconds);
            }
            if (GUI.Button(new Rect(x + 142f, 318f, 132f, 44f), "+ 60s", _button))
            {
                _durationSeconds = Mathf.Clamp(_durationSeconds + 60f,
                    MatchLaunchSettings.MinDurationSeconds, MatchLaunchSettings.MaxDurationSeconds);
            }
            GUI.Label(new Rect(x + 290f, 318f, 180f, 44f),
                MatchLaunchSettings.FormatDuration(_durationSeconds), _centerValue);
            GUI.Label(new Rect(x + 486f, 320f, contentW - 486f, 40f),
                SelectedGameModeId == "mode.ffa"
                    ? "Time-based: most kills when time expires wins. 60-600 seconds."
                    : "Most kills when time expires wins. 60-600 seconds.",
                _bodyMutedWrap);

            // Session name (host / join)
            GUI.Label(new Rect(x, 370f, contentW, 22f), "SESSION NAME", _subheading);
            _sessionName = GUI.TextField(new Rect(x, 392f, contentW, 34f), _sessionName ?? string.Empty, 64, _body);

            // Host address (join)
            GUI.Label(new Rect(x, 432f, contentW, 22f), "HOST IP (JOIN HOTSPOT LAN)", _subheading);
            _lanHostAddress = GUI.TextField(
                new Rect(x, 454f, contentW - 150f, 34f),
                _lanHostAddress ?? string.Empty,
                64,
                _body);
            if (GUI.Button(new Rect(x + contentW - 140f, 454f, 140f, 34f), "SCAN LAN", _button))
            {
                StopLanDiscovery();
                _lanMessage = "Scanning the local hotspot/LAN...";
                EnsureLanDiscovery();
            }

            // Discovered hosts / status
            if (_lanHosts.Count > 0)
            {
                const float hostGap = 8f;
                float hostW = (contentW - hostGap * 2f) / 3f;
                for (int i = 0; i < _lanHosts.Count && i < 3; i++)
                {
                    LanDiscoveredHost host = _lanHosts[i];
                    string hostLabel = $"{host.Address}:{host.Advertisement.TcpPort}  " +
                                       $"{LanDiscoveryProtocol.ModeLabel(host.Advertisement.GameMode)}  " +
                                       $"{host.Advertisement.SessionName}";
                    if (GUI.Button(
                            new Rect(x + i * (hostW + hostGap), 496f, hostW, 28f),
                            Fit(hostLabel, _button!, hostW - 12f),
                            _button))
                    {
                        _lanHostAddress = $"{host.Address}:{host.Advertisement.TcpPort}";
                        _lanMessage = $"Selected {host.Address} - press JOIN HOTSPOT";
                    }
                }
            }
            else
            {
                GUI.Label(new Rect(x, 498f, contentW, 24f),
                    string.IsNullOrEmpty(_lanMessage)
                        ? (LanDiscoveryBridge.IsAvailable
                            ? "No hotspot hosts discovered yet. Start a host on the same hotspot or type its IP."
                            : "LAN discovery is unavailable in this build (WebGL falls back to offline play).")
                        : _lanMessage,
                    _small);
            }

            if (!NetworkBoot.IsAvailable)
            {
                GUI.Label(new Rect(x, 526f, contentW, 20f),
                    "Hotspot LAN networking is not available in this WebGL build; Host/Join fall back to offline bots.",
                    _small);
            }
            else if (_lanHosts.Count > 0 && !string.IsNullOrEmpty(_lanMessage))
            {
                GUI.Label(new Rect(x, 526f, contentW, 20f), _lanMessage, _small);
            }

            // Mode summary
            string modeSummary = SelectedGameModeId == "mode.ffa"
                ? "FREE FOR ALL  -  16 PLAYERS  -  SOLO PLAYERS + BOTS"
                : SelectedGameModeId == "mode.tdm"
                    ? "TEAM DEATHMATCH  -  4v4  -  SOLO + BOTS"
                    : $"{SelectedGameModeLabel}  -  TEAM RULES  -  4v4";
            GUI.Label(new Rect(x, 548f, contentW, 22f),
                Fit($"{modeSummary}  |  {MatchLaunchSettings.FormatDuration(_durationSeconds)}  |  Local TCP, no internet", _body!, contentW),
                _body);

            float bottom = viewH - 112f;
            if (GUI.Button(new Rect(x, bottom, 230f, 54f), "HOST HOTSPOT", _primaryButton))
            {
                _pendingRole = "lanhost";
                _pendingPlay = true;
            }
            if (GUI.Button(new Rect(x + 246f, bottom, 230f, 54f), "JOIN HOTSPOT", _button))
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
            if (GUI.Button(new Rect(x + 492f, bottom, 170f, 54f), "BACK", _button))
            {
                StopLanDiscovery();
                _page = MenuPage.Main;
            }
            GUI.Label(new Rect(x, viewH - 48f, contentW, 22f),
                "Hotspot LAN uses local TCP + UDP discovery  |  Esc goes back  |  -chaosLanHost / -chaosLanClient for CLI",
                _small);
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
