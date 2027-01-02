using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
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
        private const string AndroidAabName = "ChaosDoom.aab";
        private const string AndroidApplicationId = "com.chaosdoom.game";
        private const string AndroidBrandingDir = "Assets/_Project/Branding/Android";
        private const string SplashBackgroundPath = AndroidBrandingDir + "/splash_background.jpg";
        private const string SplashLogoPath = AndroidBrandingDir + "/splash_logo.png";
        private const string DefaultAndroidVersion = "0.1.0";
        private const int DefaultAndroidVersionCode = 1;
        private const AndroidSdkVersions AndroidMinSdk = AndroidSdkVersions.AndroidApiLevel26;
        private const AndroidSdkVersions AndroidTargetSdk = AndroidSdkVersions.AndroidApiLevel36;

        private static readonly int[] AndroidAdaptiveIconSizes = { 432, 324, 216, 162, 108, 81 };

        private sealed class AndroidSigningConfig
        {
            public string KeystorePath = string.Empty;
            public string KeystorePassword = string.Empty;
            public string Keyalias = string.Empty;
            public string KeyaliasPassword = string.Empty;
        }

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
        /// Android release APK for phones and tablets. Requires the Unity Android
        /// Build Support module plus SDK/NDK/OpenJDK
        /// (tools/android/Install-UnityAndroidModule.ps1) and release signing
        /// credentials supplied through environment variables (see README.md).
        /// </summary>
        [MenuItem("Chaos Doom/Build Android APK")]
        public static void BuildAndroid()
        {
            BuildAndroidArtifact(appBundle: false);
        }

        /// <summary>
        /// Android release App Bundle (AAB) for Google Play. Uses the same
        /// release configuration and signing requirements as <see cref="BuildAndroid"/>.
        /// </summary>
        [MenuItem("Chaos Doom/Build Android App Bundle (AAB)")]
        public static void BuildAndroidAppBundle()
        {
            BuildAndroidArtifact(appBundle: true);
        }

        /// <summary>
        /// Applies and saves the persistent Android release settings (branding,
        /// stripping, R8 minification, API levels, IL2CPP code generation) without
        /// needing signing credentials or running a build.
        /// </summary>
        [MenuItem("Chaos Doom/Configure Android Release Settings")]
        public static void ConfigureAndroidRelease()
        {
            bool batch = Application.isBatchMode;

            try
            {
                string version = ResolveAndroidVersion();
                int versionCode = ResolveAndroidVersionCode();
                ApplyAndroidReleaseConfiguration(version, versionCode);
                AssetDatabase.SaveAssets();
                Debug.Log(
                    $"[ChaosDoom] Android release settings applied: IL2CPP/ARM64, " +
                    $"minSdk {AndroidMinSdk}, targetSdk {AndroidTargetSdk}, " +
                    $"managed stripping {ManagedStrippingLevel.Medium}, R8 minify, " +
                    $"IL2CPP {Il2CppCodeGeneration.OptimizeSize}, version {version} ({versionCode}), " +
                    "adaptive icon and splash configured");
                if (batch) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (batch) EditorApplication.Exit(1);
                throw;
            }
        }

        private static void BuildAndroidArtifact(bool appBundle)
        {
            bool batch = Application.isBatchMode;
            string kind = appBundle ? "AAB" : "APK";

            try
            {
                EnsureBootScene();
                ContentBuildSync.Sync();

                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    if (batch)
                    {
                        throw new InvalidOperationException(
                            "Android builds in batch mode must be launched with -buildTarget Android " +
                            "so the editor compiles with the Android scripting defines.");
                    }

                    if (!EditorUserBuildSettings.SwitchActiveBuildTarget(
                            BuildTargetGroup.Android, BuildTarget.Android))
                    {
                        throw new InvalidOperationException(
                            "Could not switch the active build target to Android.");
                    }
                }

                string version = ResolveAndroidVersion();
                int versionCode = ResolveAndroidVersionCode();
                AndroidSigningConfig signing = ResolveAndroidSigning();

                ApplyAndroidReleaseConfiguration(version, versionCode);

                string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", AndroidOutputDir));
                EnsureDirectory(outputDir);
                string output = Path.Combine(outputDir, appBundle ? AndroidAabName : AndroidApkName);
                if (File.Exists(output)) File.Delete(output);

                bool previousBuildAppBundle = EditorUserBuildSettings.buildAppBundle;
                bool previousUseCustomKeystore = PlayerSettings.Android.useCustomKeystore;
                string previousKeystoreName = PlayerSettings.Android.keystoreName;
                string previousKeystorePass = PlayerSettings.Android.keystorePass;
                string previousKeyaliasName = PlayerSettings.Android.keyaliasName;
                string previousKeyaliasPass = PlayerSettings.Android.keyaliasPass;

                BuildReport report;
                try
                {
                    PlayerSettings.Android.useCustomKeystore = true;
                    PlayerSettings.Android.keystoreName = signing.KeystorePath;
                    PlayerSettings.Android.keystorePass = signing.KeystorePassword;
                    PlayerSettings.Android.keyaliasName = signing.Keyalias;
                    PlayerSettings.Android.keyaliasPass = signing.KeyaliasPassword;
                    EditorUserBuildSettings.buildAppBundle = appBundle;

                    var options = new BuildPlayerOptions
                    {
                        scenes = new[] { BootScenePath },
                        locationPathName = output,
                        target = BuildTarget.Android,
                        targetGroup = BuildTargetGroup.Android,
                        options = BuildOptions.None
                    };

                    report = BuildPipeline.BuildPlayer(options);
                }
                finally
                {
                    // Signing credentials must never be written to tracked ProjectSettings.
                    PlayerSettings.Android.useCustomKeystore = previousUseCustomKeystore;
                    PlayerSettings.Android.keystoreName = previousKeystoreName;
                    PlayerSettings.Android.keystorePass = previousKeystorePass;
                    PlayerSettings.Android.keyaliasName = previousKeyaliasName;
                    PlayerSettings.Android.keyaliasPass = previousKeyaliasPass;
                    EditorUserBuildSettings.buildAppBundle = previousBuildAppBundle;
                    AssetDatabase.SaveAssets();
                }

                BuildSummary summary = report.summary;

                if (summary.result == BuildResult.Succeeded)
                {
                    if (!File.Exists(output))
                    {
                        throw new BuildFailedException(
                            $"Android {kind} build reported success but the artifact is missing: {output}");
                    }

                    long bytes = new FileInfo(output).Length;
                    Debug.Log(
                        $"[ChaosDoom] Android {kind} built: {output} " +
                        $"({bytes:N0} bytes / {bytes / (1024.0 * 1024.0):F2} MiB; " +
                        $"version {version} ({versionCode}); minSdk {AndroidMinSdk}, targetSdk {AndroidTargetSdk}; " +
                        $"arm64-v8a; R8 minify; managed stripping {ManagedStrippingLevel.Medium}; " +
                        $"IL2CPP {Il2CppCodeGeneration.OptimizeSize}; " +
                        $"buildReportSize={summary.totalSize} bytes, buildTime={summary.totalTime})");
                    if (batch) EditorApplication.Exit(0);
                }
                else
                {
                    Debug.LogError(
                        $"[ChaosDoom] Android {kind} build failed: {summary.result} " +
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

        private static void ApplyAndroidReleaseConfiguration(string version, int versionCode)
        {
            PlayerSettings.productName = "Chaos Doom";
            PlayerSettings.companyName = "Chaos Doom Team";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, AndroidApplicationId);
            PlayerSettings.bundleVersion = version;
            PlayerSettings.Android.bundleVersionCode = versionCode;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidMinSdk;
            PlayerSettings.Android.targetSdkVersion = AndroidTargetSdk;
            PlayerSettings.Android.minifyRelease = true;
            PlayerSettings.Android.minifyDebug = false;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Medium);
            PlayerSettings.SetIl2CppCompilerConfiguration(
                BuildTargetGroup.Android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(
                NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
            ApplyLandscapeSettings();
            ApplyAndroidBranding();
        }

        private static void ApplyAndroidBranding()
        {
            EnsureAndroidBrandingImporter(
                SplashBackgroundPath, TextureImporterType.Sprite, false, TextureImporterCompression.Compressed);
            EnsureAndroidBrandingImporter(
                SplashLogoPath, TextureImporterType.Sprite, true, TextureImporterCompression.Uncompressed);

            foreach (int size in AndroidAdaptiveIconSizes)
            {
                EnsureAndroidBrandingImporter(
                    $"{AndroidBrandingDir}/icon_foreground_{size}.png",
                    TextureImporterType.Default, true, TextureImporterCompression.Uncompressed);
                EnsureAndroidBrandingImporter(
                    $"{AndroidBrandingDir}/icon_background_{size}.png",
                    TextureImporterType.Default, false, TextureImporterCompression.Uncompressed);
            }

            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(
                BuildTargetGroup.Android, AndroidPlatformIconKind.Adaptive);
            if (icons.Length == 0)
            {
                throw new InvalidOperationException(
                    "Unity returned no Android adaptive icon slots; Android Build Support may be missing.");
            }

            foreach (PlatformIcon icon in icons)
            {
                if (icon.maxLayerCount < 2)
                {
                    throw new InvalidOperationException(
                        $"Android adaptive icon {icon.width}x{icon.height} expects two layers, " +
                        $"but Unity reported max {icon.maxLayerCount}.");
                }

                // Unity's adaptive icon layer 0 becomes Android's <background>
                // layer and layer 1 becomes <foreground> in the generated
                // mipmap XML, so background must be set first.
                Texture2D foreground = LoadBrandTexture(
                    $"{AndroidBrandingDir}/icon_foreground_{icon.width}.png");
                Texture2D background = LoadBrandTexture(
                    $"{AndroidBrandingDir}/icon_background_{icon.width}.png");
                icon.SetTexture(background, 0);
                icon.SetTexture(foreground, 1);
            }

            PlayerSettings.SetPlatformIcons(
                BuildTargetGroup.Android, AndroidPlatformIconKind.Adaptive, icons);

            Sprite splashBackground = LoadBrandSprite(SplashBackgroundPath);
            Sprite splashLogo = LoadBrandSprite(SplashLogoPath);
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = true;
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Static;
            PlayerSettings.SplashScreen.background = splashBackground;
            PlayerSettings.SplashScreen.backgroundPortrait = splashBackground;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.07f, 0.07f, 0.08f, 1f);
            PlayerSettings.SplashScreen.blurBackgroundImage = false;
            PlayerSettings.SplashScreen.overlayOpacity = 0.55f;
            PlayerSettings.SplashScreen.logos = new[]
            {
                PlayerSettings.SplashScreenLogo.Create(2.5f, splashLogo)
            };
        }

        private static void EnsureAndroidBrandingImporter(
            string assetPath,
            TextureImporterType textureType,
            bool alphaIsTransparency,
            TextureImporterCompression compression)
        {
            if (AssetImporter.GetAtPath(assetPath) is not TextureImporter importer)
            {
                throw new InvalidOperationException(
                    $"Missing Android branding texture '{assetPath}'. " +
                    "Restore Assets/_Project/Branding/Android before building.");
            }

            bool changed = false;
            if (importer.textureType != textureType)
            {
                importer.textureType = textureType;
                changed = true;
            }

            if (textureType == TextureImporterType.Sprite &&
                importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }

            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                changed = true;
            }
            if (importer.alphaIsTransparency != alphaIsTransparency)
            {
                importer.alphaIsTransparency = alphaIsTransparency;
                changed = true;
            }
            if (importer.textureCompression != compression)
            {
                importer.textureCompression = compression;
                changed = true;
            }
            if (importer.maxTextureSize < 2048)
            {
                importer.maxTextureSize = 2048;
                changed = true;
            }
            if (importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                changed = true;
            }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
            if (importer.isReadable) { importer.isReadable = false; changed = true; }

            if (changed) importer.SaveAndReimport();
        }

        private static Texture2D LoadBrandTexture(string assetPath)
        {
            Texture2D? texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (texture is null)
            {
                throw new InvalidOperationException(
                    $"Could not load Android branding texture '{assetPath}'.");
            }

            return texture;
        }

        private static Sprite LoadBrandSprite(string assetPath)
        {
            Sprite? sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite is null)
            {
                throw new InvalidOperationException(
                    $"Could not load Android branding sprite '{assetPath}' as a Sprite.");
            }

            return sprite;
        }

        private static string ResolveAndroidVersion()
        {
            string value = (ReadSetting("CHAOSDOOM_VERSION", "-chaosVersion") ?? DefaultAndroidVersion).Trim();
            if (!Regex.IsMatch(value, @"^[0-9]+\.[0-9]+\.[0-9]+([+-][0-9A-Za-z.-]+)?$"))
            {
                throw new InvalidOperationException(
                    $"Invalid Android version '{value}'. Set CHAOSDOOM_VERSION " +
                    "(or -chaosVersion) to a semantic version such as 0.1.0 or 1.0.0-beta.1.");
            }

            return value;
        }

        private static int ResolveAndroidVersionCode()
        {
            string? value = ReadSetting("CHAOSDOOM_VERSION_CODE", "-chaosVersionCode");
            if (string.IsNullOrWhiteSpace(value)) return DefaultAndroidVersionCode;

            if (!int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int code) ||
                code < 1 || code > 2100000000)
            {
                throw new InvalidOperationException(
                    $"Invalid Android version code '{value}'. Set CHAOSDOOM_VERSION_CODE " +
                    "(or -chaosVersionCode) to an integer between 1 and 2100000000.");
            }

            return code;
        }

        private static AndroidSigningConfig ResolveAndroidSigning()
        {
            string keystore = RequireSetting(
                "CHAOSDOOM_ANDROID_KEYSTORE", "-chaosAndroidKeystore", "keystore path");
            if (!File.Exists(keystore))
            {
                throw new InvalidOperationException(
                    $"Android release keystore was not found: {keystore}");
            }

            string keystorePassword = RequireSetting(
                "CHAOSDOOM_ANDROID_KEYSTORE_PASSWORD", "-chaosAndroidKeystorePassword", "keystore password");
            string alias = RequireSetting(
                "CHAOSDOOM_ANDROID_KEYALIAS", "-chaosAndroidKeyalias", "key alias");
            string keyaliasPassword =
                ReadSetting("CHAOSDOOM_ANDROID_KEYALIAS_PASSWORD", "-chaosAndroidKeyaliasPassword") ??
                keystorePassword;

            return new AndroidSigningConfig
            {
                KeystorePath = Path.GetFullPath(keystore),
                KeystorePassword = keystorePassword,
                Keyalias = alias,
                KeyaliasPassword = keyaliasPassword
            };
        }

        private static string RequireSetting(string envName, string argName, string description)
        {
            string? value = ReadSetting(envName, argName);
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"Android release builds require signing credentials: {description} is missing. " +
                    $"Set the {envName} environment variable (or pass {argName}). " +
                    "Keep the keystore and passwords outside the repository; see README.md section 14.");
            }

            return value;
        }

        private static string? ReadSetting(string envName, string argName)
        {
            string? environmentValue = Environment.GetEnvironmentVariable(envName);
            if (!string.IsNullOrEmpty(environmentValue)) return environmentValue;

            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], argName, StringComparison.OrdinalIgnoreCase)) continue;
                if (i + 1 >= args.Length)
                {
                    throw new InvalidOperationException($"Build option {argName} is missing its value.");
                }

                return args[i + 1];
            }

            return null;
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
