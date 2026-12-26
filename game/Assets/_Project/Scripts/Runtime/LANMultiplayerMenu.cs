#nullable enable
using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// LAN multiplayer menu for hosting or joining LAN games via hotspot or local network.
    /// Uses command-line args and network.json config for Fusion fallback.
    /// </summary>
    public sealed class LANMultiplayerMenu : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] GameObject hostPanel = null!;
        [SerializeField] GameObject joinPanel = null!;
        [SerializeField] InputField sessionNameInput = null!;
        [SerializeField] InputField joinSessionInput = null!;
        [SerializeField] Dropdown modeDropdown = null!;
        [SerializeField] Button hostButton = null!;
        [SerializeField] Button joinButton = null!;
        [SerializeField] Button backButton = null!;

        static bool _hasInitialized = false;

        // Mode options: TDM, FFA, CTF, Chaos, KOTH
        static readonly string[] ModeNames = { "TDM", "FFA", "CTF", "Chaos", "KOTH" };
        static readonly string[] ModeValues = { "tdm", "ffa", "ctf", "chaos", "koth" };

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
            InitializeModeDropdown();
            // Set default session name
            sessionNameInput?.text = "chaos-lan-" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
        }

        void SetupButtonListeners()
        {
            if (hostButton != null) hostButton.onClick.AddListener(OnHost);
            if (joinButton != null) joinButton.onClick.AddListener(OnJoin);
            if (backButton != null) backButton.onClick.AddListener(OnBack);
        }

        void InitializeModeDropdown()
        {
            if (modeDropdown == null) return;

            modeDropdown.ClearOptions();
            modeDropdown.AddOptions(new List<string>(ModeNames));

            // Select TDM (index 0) by default
            modeDropdown.value = 0;
            modeDropdown.onValueChanged.RemoveAllListeners();
            modeDropdown.onValueChanged.AddListener(OnModeChanged);
        }

        void OnModeChanged(int index)
        {
            // Mode selection handled when starting host/join
        }

        public void Initialize()
        {
            // Show host panel by default, hide join panel
            if (hostPanel != null) hostPanel.SetActive(true);
            if (joinPanel != null) joinPanel.SetActive(false);

            // Focus session name input
            sessionNameInput?.Select();
            sessionNameInput?.OnFocus();
        }

        /// <summary>
        /// Start a LAN host game.
        /// </summary>
        void OnHost()
        {
            string sessionName = sessionNameInput?.text.Trim();
            if (string.IsNullOrEmpty(sessionName))
            {
                sessionName = "chaos-lan-" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
            }

            string mode = ModeValues[modeDropdown.value];

            // Write network config for host mode
            var dict = new Dictionary<string, object>
            {
                ["mode"] = "host",
                ["sessionName"] = sessionName,
                ["maxPlayers"] = 8,
                ["gameMode"] = mode
            };
            string json = System.Text.Json.JsonSerializer.Serialize(dict);
            System.IO.File.WriteAllText("game/Assets/_Project/Data/network.json", json);

            // Set command-line arg for host (desktop only)
            // On WebGL/Android, the bootstrap reads from network.json
            #if UNITY_EDITOR || UNITY_STANDALONE
            Environment.SetEnvironmentVariable("CHAOS_MODE", "host");
            #endif

            Debug.Log($"Hosting LAN game: session={sessionName}, mode={mode}");

            // Load the match scene (offline fallback with bots)
            // In a full Fusion build, this would connect to a Fusion 2.1 session
            Loader.LoadScene("Match");
        }

        /// <summary>
        /// Join a LAN game.
        /// </summary>
        void OnJoin()
        {
            string sessionName = joinSessionInput?.text.Trim();
            if (string.IsNullOrEmpty(sessionName))
            {
                sessionName = "chaos-lan-" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
            }

            string mode = ModeValues[modeDropdown.value];

            // Write network config for client mode
            var dict = new Dictionary<string, object>
            {
                ["mode"] = "client",
                ["sessionName"] = sessionName,
                ["maxPlayers"] = 8,
                ["gameMode"] = mode
            };
            string json = System.Text.Json.JsonSerializer.Serialize(dict);
            System.IO.File.WriteAllText("game/Assets/_Project/Data/network.json", json);

            // Set command-line arg for client (desktop only)
            #if UNITY_EDITOR || UNITY_STANDALONE
            Environment.SetEnvironmentVariable("CHAOS_MODE", "client");
            #endif

            Debug.Log($"Joining LAN game: session={sessionName}, mode={mode}");

            // Load the match scene (offline fallback with bots)
            Loader.LoadScene("Match");
        }

        /// <summary>
        /// Go back to the main menu.
        /// </summary>
        void OnBack()
        {
            // Return to main menu via the MainMenu component
            var mainMenu = Object.FindObjectOfType<MainMenu>();
            if (mainMenu != null)
            {
                mainMenu.HideLANMenu();
            }
            else
            {
                // Fallback: load main menu scene
                Loader.LoadScene("MainMenu");
            }
        }

        /// <summary>
        /// Switch to the join panel and hide the host panel.
        /// </summary>
        public void ShowJoinPanel()
        {
            if (hostPanel != null) hostPanel.SetActive(false);
            if (joinPanel != null) joinPanel.SetActive(true);
        }

        /// <summary>
        /// Switch to the host panel and hide the join panel.
        /// </summary>
        public void ShowHostPanel()
        {
            if (hostPanel != null) hostPanel.SetActive(true);
            if (joinPanel != null) joinPanel.SetActive(false);
        }

        /// <summary>
        /// Get the session name input value (for host).
        /// </summary>
        public string SessionNameInput => sessionNameInput?.text ?? "";

        /// <summary>
        /// Get the session name input value (for join).
        /// </summary>
        public string JoinSessionInput => joinSessionInput?.text ?? "";

        /// <summary>
        /// Get the selected game mode.
        /// </summary>
        public string SelectedMode => ModeValues[modeDropdown.value];

        /// <summary>
        /// Set the session name input.
        /// </summary>
        public void SetSessionName(string name)
        {
            sessionNameInput?.text = name;
        }

        /// <summary>
        /// Set the join session name.
        /// </summary>
        public void SetJoinSessionName(string name)
        {
            joinSessionInput?.text = name;
        }
    }
}