#nullable enable
using System.Collections;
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
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                Debug.LogError("Loader.LoadScene called with an empty scene name.");
                return;
            }

            if (SceneUtility.GetBuildIndexByScenePath(sceneName) < 0)
            {
                Debug.LogWarning(
                    $"Scene '{sceneName}' is not listed by that path in build settings; attempting to load by name.");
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
        /// <param name="sceneName">Name of the scene to load.</param>
        /// <param name="minimumLoadTime">Minimum time to wait before activating the scene.</param>
        /// <returns>AsyncOperation for the scene load.</returns>
        public static IEnumerator LoadSceneAsyncCoroutine(string sceneName, float minimumLoadTime = 1.5f)
        {
            var op = SceneManager.LoadSceneAsync(sceneName);
            op.allowSceneActivation = false;

            // Wait for minimum load time for visual coherence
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

            // Yield return the operation to complete the coroutine
            yield return op;
        }
    }
}