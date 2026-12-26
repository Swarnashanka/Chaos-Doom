#nullable enable
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Lightweight scene loader utility used by menus and bootstrappers.
    /// Decouples scene management from direct SceneManager calls for testability.
    /// </summary>
    public static class Loader
    {
        /// <summary>
        /// Load a scene by name, optionally showing a loading screen.
        /// </summary>
        /// <param name="sceneName">Name of the scene to load (without .unity extension).</param>
        /// <param name="additive">Whether to load additively or replace current scene.</param>
        public static void LoadScene(string sceneName, bool additive = false)
        {
            // If the scene name doesn't exist, try loading it as-is
            if (!SceneManager.GetSceneByName(sceneName).isValid &&
                !SceneManager.GetSceneByPathName(sceneName).isValid)
            {
                Debug.LogWarning($"Scene '{sceneName}' not found in build settings; attempting load anyway.");
            }

            if (additive)
            {
                SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            }
            else
            {
                SceneManager.LoadScene(sceneName);
            }
        }

        /// <summary>
        /// Load a scene additively and activate it after a minimum time.
        /// Useful for loading screens with progress reporting.
        /// </summary>
        public static AsyncOperation LoadSceneAsync(string sceneName, float minimumLoadTime = 1.5f)
        {
            var op = SceneManager.LoadSceneAsync(sceneName);
            op.allowSceneActivation = false;

            // Wait for minimum load time for visual coherence
            IEnumerator Coroutine()
            {
                float startTime = Time.time;
                while (op.progress < 0.9f && Time.time - startTime < minimumLoadTime)
                {
                    yield return null;
                }

                // If not already complete, allow activation
                if (!op.isDone)
                {
                    op.allowSceneActivation = true;
                }
            }

            // Don't start coroutine automatically; caller should StartCoroutine
            return op;
        }
    }
}