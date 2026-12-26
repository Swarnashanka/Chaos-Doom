#nullable enable
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Main menu with Play, Controls, Graphics, and Quit options.
    /// Loaded after the loading screen finishes.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] GameObject mainMenuPanel = null!;
        [SerializeField] GameObject controlsPanel = null!;
        [SerializeField] GameObject graphicsPanel = null!;
        [SerializeField] Button playButton = null!;
        [SerializeField] Button controlsButton = null!;
        [SerializeField] Button graphicsButton = null!;
        [SerializeField] Button quitButton = null!;
        [SerializeField] LANMultiplayerMenu lanMenu = null!;

        [Header("Graphics Presets")]
        [SerializeField] GraphicsPreset[] presets = null!;

        static bool _hasInitialized = false;

        void Awake()
        {
            if (_hasInitialized) Destroy(gameObject);
            else _hasInitialized = true;
            DontDestroyOnLoad(gameObject);

            // Ensure only the main menu panel is active initially
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (graphicsPanel != null) graphicsPanel.SetActive(false);
        }

        void Start()
        {
            SetupButtonListeners();
            ApplyDefaultGraphics();
        }

        void SetupButtonListeners()
        {
            playButton.onClick.AddListener(OnPlay);
            controlsButton.onClick.AddListener(OnControls);
            graphicsButton.onClick.AddListener(OnGraphics);
            quitButton.onClick.AddListener(OnQuit);

            // LAN multiplayer button listener
            if (lanMenu != null)
            {
                lanMenu.HostButton.onClick.AddListener(OnHostLAN);
                lanMenu.JoinButton.onClick.AddListener(OnJoinLAN);
            }
        }

        void OnPlay()
        {
            LoadMatch();
        }

        void OnControls()
        {
            mainMenuPanel.SetActive(false);
            controlsPanel.SetActive(true);
        }

        void OnGraphics()
        {
            mainMenuPanel.SetActive(false);
            graphicsPanel.SetActive(true);
        }

        void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void LoadMatch()
        {
            // Save the current seed or settings here if needed
            SceneManager.LoadScene("Match");
        }

        /// <summary>
        /// Show the LAN multiplayer menu and hide the main menu.
        /// </summary>
        public void ShowLANMenu()
        {
            mainMenuPanel.SetActive(false);
            lanMenu.gameObject.SetActive(true);
            lanMenu.Initialize();
        }

        /// <summary>
        /// Hide the LAN multiplayer menu and show the main menu.
        /// </summary>
        public void HideLANMenu()
        {
            lanMenu.gameObject.SetActive(false);
            mainMenuPanel.SetActive(true);
        }

        /// <summary>
        /// Start a LAN host game with the specified session name.
        /// </summary>
        void OnHostLAN()
        {
            string sessionName = lanMenu.SessionNameInput;
            if (string.IsNullOrEmpty(sessionName))
            {
                sessionName = "chaos-lan-" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
            }

            // Write host mode to network config
            var dict = new System.Collections.Generic.Dictionary<string, object>
            {
                ["mode"] = "host",
                ["sessionName"] = sessionName,
                ["maxPlayers"] = 8
            };
            string json = System.Text.Json.JsonSerializer.Serialize(dict);
            System.IO.File.WriteAllText("game/Assets/_Project/Data/network.json", json);

            Debug.Log($"Starting LAN host session: {sessionName}");

            // Fall back to offline match with bots (Fusion not available in this build)
            SceneManager.LoadScene("Match");
        }

        /// <summary>
        /// Join a LAN game with the specified session name.
        /// </summary>
        void OnJoinLAN()
        {
            string sessionName = lanMenu.SessionNameInput;
            if (string.IsNullOrEmpty(sessionName))
            {
                sessionName = "chaos-lan-" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
            }

            // Write client mode to network config
            var dict = new System.Collections.Generic.Dictionary<string, object>
            {
                ["mode"] = "client",
                ["sessionName"] = sessionName,
                ["maxPlayers"] = 8
            };
            string json = System.Text.Json.JsonSerializer.Serialize(dict);
            System.IO.File.WriteAllText("game/Assets/_Project/Data/network.json", json);

            Debug.Log($"Starting LAN client session: {sessionName}");

            // Fall back to offline match with bots (Fusion not available in this build)
            SceneManager.LoadScene("Match");
        }

        void ApplyDefaultGraphics()
        {
            if (presets != null && presets.Length > 0)
            {
                // Apply MEDIUM as default
                GraphicsPreset defaultPreset = GraphicsPreset.Medium;
                SetGraphicsPreset(defaultPreset);
            }
        }

        void SetGraphicsPreset(GraphicsPreset preset)
        {
            // Apply quality settings based on the preset
            QualitySettings.vSyncCount = preset == GraphicsPreset.High ? 1 : 0;
            Application.targetFrameRate = (int)preset;

            // Adjust other quality settings
            switch (preset)
            {
                case GraphicsPreset.Low:
                    QualitySettings.masterTextureLimit = 2;
                    break;
                case GraphicsPreset.Medium:
                    QualitySettings.masterTextureLimit = 1;
                    break;
                case GraphicsPreset.High:
                    QualitySettings.masterTextureLimit = 0;
                    break;
            }
        }
    }
}