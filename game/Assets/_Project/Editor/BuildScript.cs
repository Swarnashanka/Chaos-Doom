using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Builds a player from the command line so the same binary can run a
    /// headless authority and a client for two-process network verification.
    /// The project has no authored scene yet, so the build script creates an
    /// empty boot scene; <c>MatchBootstrap</c> creates the match, camera, and
    /// light after the scene loads.
    /// </summary>
    public static class BuildScript
    {
        private const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";
        private const string WindowsOutput = "Builds/Windows/ChaosDoom.exe";

        [MenuItem("Chaos Doom/Build Windows Player")]
        public static void BuildWindows()
        {
            bool batch = Application.isBatchMode;

            try
            {
                EnsureBootScene();
                EnsureDirectory(Path.GetDirectoryName(WindowsOutput)!);

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { BootScenePath },
                    locationPathName = WindowsOutput,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;

                if (summary.result == BuildResult.Succeeded)
                {
                    Debug.Log(
                        $"[ChaosDoom] Windows player built: {WindowsOutput} " +
                        $"({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime})");
                    if (batch) EditorApplication.Exit(0);
                }
                else
                {
                    Debug.LogError(
                        $"[ChaosDoom] Windows player build failed: {summary.result} " +
                        $"({summary.totalErrors} errors)");
                    if (batch) EditorApplication.Exit(1);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (batch) EditorApplication.Exit(1);
                throw;
            }
        }

        private static void EnsureBootScene()
        {
            if (!File.Exists(BootScenePath))
            {
                EnsureDirectory(Path.GetDirectoryName(BootScenePath)!);
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, BootScenePath);
                AssetDatabase.Refresh();
                Debug.Log($"[ChaosDoom] Created boot scene {BootScenePath}");
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootScenePath, true)
            };
        }

        private static void EnsureDirectory(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        }
    }
}
