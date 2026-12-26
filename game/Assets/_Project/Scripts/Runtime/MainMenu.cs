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