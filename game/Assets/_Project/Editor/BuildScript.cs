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
        private const string WebGLTemplate = "PROJECT:ChaosDoomMobile";
        private const string AndroidOutputDir = "Builds/Android";
        private const string AndroidApkName = "ChaosDoom.apk";
        private const string AndroidApplicationId = "com.chaosdoom.game";

        /// <summary>
        /// WebGL build published to the repository's docs/play folder so GitHub
        /// Pages can serve it as a link that opens on phones and desktops.
        /// </summary>
        [MenuItem("Chaos Doom/Build WebGL (mobile browser)")]
        public static void BuildWebGL()
        {
            bool batch = Application.isBatchMode;

            try
            {
                EnsureBootScene();
                ContentBuildSync.Sync();

                ApplyWebGLTextureBudget();
                ApplyLandscapeSettings();
                PlayerSettings.WebGL.template = WebGLTemplate;
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.dataCaching = true;
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
                PlayerSettings.WebGL.nameFilesAsHashes = false;
                PlayerSettings.runInBackground = true;
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;

                string output = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "play"));
                if (Directory.Exists(output)) Directory.Delete(output, true);
                EnsureDirectory(output);

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { BootScenePath },
                    locationPathName = output,
                    target = BuildTarget.WebGL,
                    targetGroup = BuildTargetGroup.WebGL,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;

                if (summary.result == BuildResult.Succeeded)
                {
                    File.WriteAllText(Path.Combine(output, ".nojekyll"), string.Empty);
                    Debug.Log(
                        $"[ChaosDoom] WebGL player built: {output} " +
                        $"({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime})");
                    if (batch) EditorApplication.Exit(0);
                }
                else
                {
                    Debug.LogError(
                        $"[ChaosDoom] WebGL player build failed: {summary.result} " +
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

        [MenuItem("Chaos Doom/Build Windows Player")]
        public static void BuildWindows()
        {
            bool batch = Application.isBatchMode;

            try
            {
                EnsureBootScene();
                ApplyLandscapeSettings();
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

        /// <summary>
        /// Android APK for phones and tablets. Requires the Unity Android Build
        /// Support module plus SDK/NDK/OpenJDK (tools/android/Install-UnityAndroidModule.ps1).
        /// </summary>
        [MenuItem("Chaos Doom/Build Android APK")]
        public static void BuildAndroid()
        {
            bool batch = Application.isBatchMode;

            try
            {
                EnsureBootScene();
                ContentBuildSync.Sync();

                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                }

                PlayerSettings.productName = "Chaos Doom";
                PlayerSettings.companyName = "Chaos Doom Team";
                PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, AndroidApplicationId);
                PlayerSettings.bundleVersion = "0.1.0";
                PlayerSettings.Android.bundleVersionCode = 1;
                ApplyLandscapeSettings();
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                EditorUserBuildSettings.buildAppBundle = false;

                string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", AndroidOutputDir));
                EnsureDirectory(outputDir);
                string output = Path.Combine(outputDir, AndroidApkName);

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { BootScenePath },
                    locationPathName = output,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;

                if (summary.result == BuildResult.Succeeded)
                {
                    Debug.Log(
                        $"[ChaosDoom] Android APK built: {output} " +
                        $"({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime})");
                    if (batch) EditorApplication.Exit(0);
                }
                else
                {
                    Debug.LogError(
                        $"[ChaosDoom] Android build failed: {summary.result} " +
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

        /// <summary>
        /// The WebGL player ships over the network, so its texture budget is
        /// tighter than the desktop/mobile-native import settings: 2048 px art
        /// (heroes and the biggest weapons) is downscaled to 1024 px for WebGL
        /// only and every baked map uses Crunch compression. That keeps the
        /// data archive small enough for GitHub Pages' 100 MB per-file limit
        /// and for fast loading on a phone browser. Other build targets keep
        /// their original import settings.
        /// </summary>
        private static void ApplyWebGLTextureBudget()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Art" });
            int changed = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer) continue;

                TextureImporterPlatformSettings webgl = importer.GetPlatformTextureSettings("WebGL");
                int targetSize = importer.maxTextureSize >= 2048 ? 1024 : importer.maxTextureSize;
                bool dirty = false;
                if (!webgl.overridden) { webgl.overridden = true; dirty = true; }
                if (webgl.maxTextureSize != targetSize) { webgl.maxTextureSize = targetSize; dirty = true; }
                if (!webgl.crunchedCompression) { webgl.crunchedCompression = true; dirty = true; }
                if (webgl.compressionQuality != 50) { webgl.compressionQuality = 50; dirty = true; }
                if (webgl.format != TextureImporterFormat.Automatic) { webgl.format = TextureImporterFormat.Automatic; dirty = true; }
                if (!dirty) continue;

                importer.SetPlatformTextureSettings(webgl);
                importer.SaveAndReimport();
                changed++;
            }

            Debug.Log($"[ChaosDoom] WebGL texture budget applied to {changed} texture(s)");
        }

        /// <summary>
        /// The whole game (menu and match) is landscape only. Portrait is
        /// refused at the OS level on phones; both landscape directions stay
        /// allowed so either way the device is held works.
        /// </summary>
        private static void ApplyLandscapeSettings()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            // Runtime fog needs its shader variants in the player; keep them.
            RiftyardArtSetup.ConfigureStripping();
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
