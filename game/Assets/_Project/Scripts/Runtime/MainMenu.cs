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
        [SerializeField] Button lanButton = null!;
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
            if (playButton != null) playButton.onClick.AddListener(OnPlay);
            if (controlsButton != null) controlsButton.onClick.AddListener(OnControls);
            if (graphicsButton != null) graphicsButton.onClick.AddListener(OnGraphics);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuit);
            if (lanButton != null) lanButton.onClick.AddListener(ShowLANMenu);

            if (lanMenu != null)
            {
                if (lanMenu.hostButton != null) lanMenu.hostButton.onClick.AddListener(OnHostLAN);
                if (lanMenu.joinButton != null) lanMenu.joinButton.onClick.AddListener(OnJoinLAN);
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
            MatchLaunchSettings.RequestLaunch(
                "offline",
                MatchLaunchSettings.SavedGameMode,
                MatchLaunchSettings.SavedHero,
                MatchLaunchSettings.SavedDurationSeconds,
                scoreLimit: 0,
                maxPlayers: MatchLaunchSettings.MaxPlayersLimit);

            RestartBootScene();
        }

        /// <summary>
        /// Show the LAN multiplayer menu and hide the main menu.
        /// </summary>
        public void ShowLANMenu()
        {
            if (lanMenu == null) return;
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            lanMenu.gameObject.SetActive(true);
            lanMenu.Initialize();
        }

        /// <summary>
        /// Hide the LAN multiplayer menu and show the main menu.
        /// </summary>
        public void HideLANMenu()
        {
            if (lanMenu != null) lanMenu.gameObject.SetActive(false);
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        }

        /// <summary>
        /// Start a LAN host game with the LAN menu's current selections.
        /// </summary>
        void OnHostLAN()
        {
            if (lanMenu == null) return;

            string sessionName = lanMenu.SessionNameInput.Trim();
            if (string.IsNullOrEmpty(sessionName))
            {
                sessionName = "chaos-lan-" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
                lanMenu.SetSessionName(sessionName);
            }

            MatchLaunchSettings.RequestLaunch(
                "host",
                lanMenu.SelectedMode,
                lanMenu.SelectedHero,
                lanMenu.SelectedDuration,
                scoreLimit: 0,
                maxPlayers: MatchLaunchSettings.MaxPlayersLimit,
                sessionName: sessionName);

            Debug.Log(
                $"Starting LAN host session: {sessionName}, mode={lanMenu.SelectedMode}, " +
                $"hero={lanMenu.SelectedHero}, duration={lanMenu.SelectedDuration}s");

            RestartBootScene();
        }

        /// <summary>
        /// Join a LAN game with the LAN menu's current selections.
        /// </summary>
        void OnJoinLAN()
        {
            if (lanMenu == null) return;

            string sessionName = lanMenu.JoinSessionInput.Trim();
            if (string.IsNullOrEmpty(sessionName)) sessionName = lanMenu.SessionNameInput.Trim();
            if (string.IsNullOrEmpty(sessionName))
            {
                sessionName = "chaos-lan-" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
                lanMenu.SetJoinSessionName(sessionName);
            }

            MatchLaunchSettings.RequestLaunch(
                "client",
                lanMenu.SelectedMode,
                lanMenu.SelectedHero,
                lanMenu.SelectedDuration,
                scoreLimit: 0,
                maxPlayers: MatchLaunchSettings.MaxPlayersLimit,
                sessionName: sessionName);

            Debug.Log(
                $"Starting LAN client session: {sessionName}, mode={lanMenu.SelectedMode}, " +
                $"hero={lanMenu.SelectedHero}, duration={lanMenu.SelectedDuration}s");

            RestartBootScene();
        }

        private static void RestartBootScene()
        {
            string activeScene = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(activeScene) && activeScene != "Boot"
                && SceneManager.GetSceneByName("Boot").IsValid())
            {
                SceneManager.LoadScene("Boot");
                return;
            }

            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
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
                    QualitySettings.globalTextureMipmapLimit = 2;
                    break;
                case GraphicsPreset.Medium:
                    QualitySettings.globalTextureMipmapLimit = 1;
                    break;
                case GraphicsPreset.High:
                    QualitySettings.globalTextureMipmapLimit = 0;
                    break;
            }
        }
    }
}