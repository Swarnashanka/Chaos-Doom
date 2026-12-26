#nullable enable
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Collections;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Loading screen that shows progress while ContentCatalog prepares
    /// and the match boots. Transitions to MainMenu when ready.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] Text progressText = null!;
        [SerializeField] Image progressFill = null!;
        [SerializeField] GameObject loadingPanel = null!;
        [SerializeField] Text loadingMessageText = null!;

        [Header("Settings")]
        [SerializeField] float minimumLoadTime = 1.5f;
        [SerializeField] string nextScene = "MainMenu";

        static bool _hasShown = false;

        void Awake()
        {
            if (_hasShown) Destroy(gameObject);
            else _hasShown = true;
            DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
            StartCoroutine(LoadContentRoutine());
        }

        IEnumerator LoadContentRoutine()
        {
            // Show loading panel
            loadingPanel.SetActive(true);
            progressText.text = "0%";
            progressFill.fillAmount = 0f;
            loadingMessageText.text = "Preparing content…

";

            // Prepare content catalogs
            float startTime = Time.time;
            yield return ContentCatalog.Prepare((message) =>
            {
                loadingMessageText.text = message ?? "Preparing content…
";
            });

            // Ensure minimum load time for visual coherence
            float elapsed = Time.time - startTime;
            if (elapsed < minimumLoadTime)
                yield return new WaitForSeconds(minimumLoadTime - elapsed);

            // Load the main menu scene
            AsyncOperation op = SceneManager.LoadSceneAsync(nextScene);
            op.allowSceneActivation = false;

            // Wait for user interaction or timeout
            float waitTime = 5f;
            float timer = 0f;
            while (!Input.anyKeyDown && timer < waitTime)
            {
                timer += Time.unscaledDeltaTime;
                // Optionally show a countdown
                loadingMessageText.text = $"Click or press any key to continue… ({Mathf.CeilToInt(waitTime - timer)}s)";
                yield return null;
            }

            // Activate the scene
            op.allowSceneActivation = true;
        }
    }
}