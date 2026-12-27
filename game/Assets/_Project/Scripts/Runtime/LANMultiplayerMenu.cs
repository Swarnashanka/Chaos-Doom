#nullable enable
using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using ChaosDoom.Core.Content;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// LAN multiplayer menu for hosting or joining LAN games via hotspot or local network.
    /// Choices are handed to <see cref="MatchBootstrap"/> through
    /// <see cref="MatchLaunchSettings"/>; Fusion is used when available and the
    /// match falls back to a local bot match otherwise.
    /// </summary>
    public sealed class LANMultiplayerMenu : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] GameObject hostPanel = null!;
        [SerializeField] GameObject joinPanel = null!;
        [SerializeField] InputField sessionNameInput = null!;
        [SerializeField] InputField joinSessionInput = null!;
        [SerializeField] InputField matchDurationInput = null!;
        [SerializeField] Dropdown modeDropdown = null!;
        [SerializeField] Dropdown heroDropdown = null!;
        [SerializeField] public Button hostButton = null!;
        [SerializeField] public Button joinButton = null!;
        [SerializeField] Button backButton = null!;

        static bool _hasInitialized = false;

        // Modes implemented by the match simulation (catalog ids use mode. prefix)
        static readonly string[] ModeNames = { "TDM", "FFA" };
        static readonly string[] ModeValues = { "mode.tdm", "mode.ffa" };

        readonly List<string> _heroNames = new();
        readonly List<string> _heroIds = new();

        const float MinMatchDuration = MatchLaunchSettings.MinDurationSeconds;
        const float MaxMatchDuration = MatchLaunchSettings.MaxDurationSeconds;
        const float DefaultMatchDuration = MatchLaunchSettings.DefaultDurationSeconds;

        void Awake()
        {
            if (_hasInitialized) Destroy(gameObject);
            else _hasInitialized = true;
            DontDestroyOnLoad(gameObject);

            // Initialize UI state
            if (hostPanel != null) hostPanel.SetActive(false);
            if (joinPanel != null) joinPanel.SetActive(false);
            if (backButton != null) backButton.gameObject.SetActive(false);
        }

        void Start()
        {
            SetupButtonListeners();
            Initialize();
        }

        void SetupButtonListeners()
        {
            if (hostButton != null) hostButton.onClick.AddListener(OnHost);
            if (joinButton != null) joinButton.onClick.AddListener(OnJoin);
            if (backButton != null) backButton.onClick.AddListener(OnBack);
        }

        public void Initialize()
        {
            InitializeModeDropdown();
            InitializeHeroDropdown();

            // Show host panel by default, hide join panel
            if (hostPanel != null) hostPanel.SetActive(true);
            if (joinPanel != null) joinPanel.SetActive(false);

            // Default session name only when the field is empty.
            if (sessionNameInput != null && string.IsNullOrWhiteSpace(sessionNameInput.text))
            {
                sessionNameInput.text = "chaos-lan-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            }

            if (matchDurationInput != null && string.IsNullOrWhiteSpace(matchDurationInput.text))
            {
                SetMatchDuration(MatchLaunchSettings.SavedDurationSeconds);
            }

            if (modeDropdown != null)
            {
                int modeIndex = MatchLaunchSettings.IndexOfGameMode(MatchLaunchSettings.SavedGameMode);
                if (modeIndex >= 0 && modeIndex < ModeValues.Length)
                {
                    modeDropdown.value = modeIndex;
                }
            }

            if (heroDropdown != null)
            {
                string savedHero = MatchLaunchSettings.SavedHero;
                for (int i = 0; i < _heroIds.Count; i++)
                {
                    if (string.Equals(_heroIds[i], savedHero, StringComparison.Ordinal))
                    {
                        heroDropdown.value = i;
                        break;
                    }
                }
            }
        }

        void InitializeModeDropdown()
        {
            if (modeDropdown == null) return;

            int selected = Mathf.Clamp(modeDropdown.value, 0, ModeValues.Length - 1);
            modeDropdown.ClearOptions();
            modeDropdown.AddOptions(new List<string>(ModeNames));
            modeDropdown.value = selected;
            modeDropdown.onValueChanged.RemoveAllListeners();
            modeDropdown.onValueChanged.AddListener(OnModeChanged);
        }

        void OnModeChanged(int index)
        {
            // Mode selection handled when starting host/join
        }

        void InitializeHeroDropdown()
        {
            LoadHeroOptions();
            if (heroDropdown == null) return;

            heroDropdown.ClearOptions();
            heroDropdown.AddOptions(new List<string>(_heroNames));
            heroDropdown.value = 0;
            heroDropdown.onValueChanged.RemoveAllListeners();
            heroDropdown.onValueChanged.AddListener(OnHeroChanged);
        }

        void LoadHeroOptions()
        {
            _heroNames.Clear();
            _heroIds.Clear();

            try
            {
                HeroCatalogData heroes = ContentCatalog.LoadHeroes();
                for (int i = 0; i < heroes.Heroes.Count; i++)
                {
                    HeroEntryData hero = heroes.Heroes[i];
                    if (string.IsNullOrWhiteSpace(hero.Id)) continue;
                    _heroIds.Add(hero.Id);
                    _heroNames.Add(string.IsNullOrWhiteSpace(hero.Name) ? hero.Id : hero.Name);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not load heroes.json for LAN menu: {exception.Message}");
            }

            if (_heroIds.Count == 0)
            {
                // Fallback list of heroes that exist in the shipped catalog.
                string[] ids =
                {
                    "hero.rook", "hero.magmara", "hero.tusk", "hero.aegis",
                    "hero.kestrel", "hero.volt", "hero.wisp", "hero.shade",
                    "hero.lumen", "hero.oasis"
                };
                string[] names =
                {
                    "Rook", "Magmara", "Tusk", "Aegis",
                    "Kestrel", "Volt", "Wisp", "Shade",
                    "Lumen", "Oasis"
                };
                _heroIds.AddRange(ids);
                _heroNames.AddRange(names);
            }
        }

        void OnHeroChanged(int index)
        {
            // Hero selection handled when starting host/join
        }

        /// <summary>Get the session name input value (for host).</summary>
        public string SessionNameInput => sessionNameInput?.text ?? "";

        /// <summary>Get the session name input value (for join).</summary>
        public string JoinSessionInput => joinSessionInput?.text ?? "";

        public string SessionName
        {
            get => SessionNameInput;
            set => SetSessionName(value);
        }

        public Button HostButton => hostButton;
        public Button JoinButton => joinButton;

        /// <summary>Get the selected game mode id (`mode.tdm`, `mode.ffa`, ...).</summary>
        public string SelectedMode
        {
            get
            {
                int index = Mathf.Clamp(modeDropdown != null ? modeDropdown.value : 0, 0, ModeValues.Length - 1);
                return ModeValues[index];
            }
        }

        /// <summary>Get the selected hero id.</summary>
        public string SelectedHero
        {
            get
            {
                if (_heroIds.Count == 0) LoadHeroOptions();
                int index = Mathf.Clamp(heroDropdown != null ? heroDropdown.value : 0, 0, _heroIds.Count - 1);
                return _heroIds[Mathf.Max(0, index)];
            }
        }

        /// <summary>Get the requested match duration in seconds (60-600).</summary>
        public float SelectedDuration
        {
            get
            {
                if (matchDurationInput != null &&
                    float.TryParse(matchDurationInput.text, NumberStyles.Float, CultureInfo.InvariantCulture,
                        out float parsed))
                {
                    return Mathf.Clamp(parsed, MinMatchDuration, MaxMatchDuration);
                }

                return DefaultMatchDuration;
            }
        }

        /// <summary>Set the host session name.</summary>
        public void SetSessionName(string name)
        {
            if (sessionNameInput != null) sessionNameInput.text = name ?? string.Empty;
        }

        /// <summary>Set the join session name.</summary>
        public void SetJoinSessionName(string name)
        {
            if (joinSessionInput != null) joinSessionInput.text = name ?? string.Empty;
        }

        public void SetDurationSeconds(float duration) => SetMatchDuration(duration);

        /// <summary>Set the selected game mode by id.</summary>
        public void SetSelectedMode(string? modeId)
        {
            if (modeDropdown == null) return;
            string normalized = NetworkConfigData.NormalizeGameMode(modeId);
            for (int i = 0; i < ModeValues.Length; i++)
            {
                if (string.Equals(ModeValues[i], normalized, StringComparison.Ordinal))
                {
                    modeDropdown.value = i;
                    return;
                }
            }
        }

        /// <summary>Set the selected hero by id.</summary>
        public void SetSelectedHero(string? heroId)
        {
            if (heroDropdown == null || string.IsNullOrWhiteSpace(heroId)) return;
            if (_heroIds.Count == 0) LoadHeroOptions();
            for (int i = 0; i < _heroIds.Count; i++)
            {
                if (string.Equals(_heroIds[i], heroId, StringComparison.Ordinal))
                {
                    heroDropdown.value = i;
                    return;
                }
            }
        }

        /// <summary>Set the match duration in seconds (60-600).</summary>
        public void SetMatchDuration(float duration)
        {
            if (matchDurationInput == null) return;
            float clamped = Mathf.Clamp(duration, MinMatchDuration, MaxMatchDuration);
            matchDurationInput.text = Mathf.RoundToInt(clamped).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Start a LAN host game.</summary>
        private void OnHost()
        {
            string sessionName = sessionNameInput?.text.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(sessionName))
            {
                sessionName = "chaos-lan-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                SetSessionName(sessionName);
            }

            Launch("host", sessionName);
        }

        private void OnJoin()
        {
            string sessionName = joinSessionInput?.text.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(sessionName))
            {
                sessionName = SessionNameInput.Trim();
            }

            if (string.IsNullOrEmpty(sessionName))
            {
                sessionName = "chaos-lan-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                SetJoinSessionName(sessionName);
            }

            Launch("client", sessionName);
        }

        private void Launch(string role, string sessionName)
        {
            MatchLaunchSettings.RequestLaunch(
                role,
                SelectedMode,
                SelectedHero,
                SelectedDuration,
                scoreLimit: 0,
                maxPlayers: MatchLaunchSettings.MaxPlayersLimit,
                sessionName: sessionName);

            Debug.Log(
                $"{(role == "host" ? "Hosting" : "Joining")} LAN game: session={sessionName}, " +
                $"mode={SelectedMode}, hero={SelectedHero}, duration={SelectedDuration}s");
            StartMatchBootstrap();
        }

        private static void StartMatchBootstrap()
        {
            if (UnityEngine.Object.FindAnyObjectByType<MatchBootstrap>() != null) return;
            var root = new GameObject("Chaos Doom Match");
            root.AddComponent<MatchBootstrap>();
        }

        /// <summary>Go back to the main menu.</summary>
        void OnBack()
        {
            MainMenu? mainMenu = UnityEngine.Object.FindAnyObjectByType<MainMenu>();
            if (mainMenu != null)
            {
                mainMenu.HideLANMenu();
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        /// <summary>Switch to the join panel and hide the host panel.</summary>
        public void ShowJoinPanel()
        {
            if (hostPanel != null) hostPanel.SetActive(false);
            if (joinPanel != null) joinPanel.SetActive(true);
        }

        /// <summary>Switch to the host panel and hide the join panel.</summary>
        public void ShowHostPanel()
        {
            if (hostPanel != null) hostPanel.SetActive(true);
            if (joinPanel != null) joinPanel.SetActive(false);
        }
    }
}
