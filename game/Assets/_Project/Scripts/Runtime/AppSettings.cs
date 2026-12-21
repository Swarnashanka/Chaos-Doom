#nullable enable
using System;
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Player-selectable graphics tiers. These are performance/quality presets
    /// only: every player sees the same arena, heroes, weapons and animations;
    /// the preset changes shadow, texture, LOD, anti-aliasing and lighting cost.
    /// </summary>
    public enum GraphicsPreset
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    /// <summary>
    /// Persisted player preferences (device-local PlayerPrefs). No external
    /// files or user-supplied content are ever loaded; visuals come from the
    /// build and the developers' catalog data only.
    /// </summary>
    public static class AppSettings
    {
        private const string GraphicsPresetKey = "chaos.graphicsPreset";
        private static bool _initialized;

        public static GraphicsPreset Graphics
        {
            get => (GraphicsPreset)Mathf.Clamp(
                PlayerPrefs.GetInt(GraphicsPresetKey, (int)GraphicsPreset.Medium),
                0,
                (int)GraphicsPreset.High);
            set
            {
                GraphicsPreset clamped = (GraphicsPreset)Mathf.Clamp((int)value, 0, (int)GraphicsPreset.High);
                PlayerPrefs.SetInt(GraphicsPresetKey, (int)clamped);
                PlayerPrefs.Save();
                GraphicsQuality.Apply(clamped);
            }
        }

        /// <summary>
        /// Called by both the menu and the match bootstrap. Locks the game to
        /// landscape and applies the saved graphics preset once per launch.
        /// </summary>
        public static void Initialize()
        {
            EnforceLandscape();
            if (_initialized) return;
            _initialized = true;
            GraphicsQuality.Apply(Graphics);
        }

        /// <summary>
        /// The whole game (menu and match) runs in landscape. Both landscape
        /// orientations are allowed so either way a phone is held works, while
        /// portrait is refused at the OS level.
        /// </summary>
        public static void EnforceLandscape()
        {
            try
            {
                Screen.autorotateToPortrait = false;
                Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }
            catch (Exception)
            {
                // Screen orientation is unsupported on some desktop/web players.
            }
        }

        public static string DisplayName(GraphicsPreset preset) => preset switch
        {
            GraphicsPreset.Low => "LOW",
            GraphicsPreset.Medium => "MEDIUM",
            _ => "HIGH"
        };

        public static string Describe(GraphicsPreset preset) => preset switch
        {
            GraphicsPreset.Low =>
                "Fastest. Shadows off, quarter-resolution textures, no anti-aliasing, short LOD distance.",
            GraphicsPreset.Medium =>
                "Balanced. Basic shadows, half-resolution textures, 2x anti-aliasing, standard LOD distance.",
            _ =>
                "Best visuals. Cascaded shadows, full-resolution textures, 4x anti-aliasing, extended LOD distance."
        };
    }

    /// <summary>
    /// Applies a <see cref="GraphicsPreset"/> to Unity's runtime quality
    /// settings. Values are chosen for the built-in render pipeline used by
    /// the Riftyard blockout and the current human/weapon placeholders.
    /// </summary>
    public static class GraphicsQuality
    {
        public static void Apply(GraphicsPreset preset)
        {
            switch (preset)
            {
                case GraphicsPreset.Low:
                    QualitySettings.shadows = ShadowQuality.Disable;
                    QualitySettings.shadowResolution = ShadowResolution.Low;
                    QualitySettings.shadowDistance = 30f;
                    QualitySettings.shadowCascades = 0;
                    QualitySettings.antiAliasing = 0;
                    QualitySettings.pixelLightCount = 1;
                    QualitySettings.lodBias = 0.7f;
                    QualitySettings.globalTextureMipmapLimit = 2;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                    QualitySettings.realtimeReflectionProbes = false;
                    QualitySettings.vSyncCount = 1;
                    break;
                case GraphicsPreset.Medium:
                    QualitySettings.shadows = ShadowQuality.HardOnly;
                    QualitySettings.shadowResolution = ShadowResolution.Medium;
                    QualitySettings.shadowDistance = 55f;
                    QualitySettings.shadowCascades = 2;
                    QualitySettings.antiAliasing = 2;
                    QualitySettings.pixelLightCount = 2;
                    QualitySettings.lodBias = 1.2f;
                    QualitySettings.globalTextureMipmapLimit = 1;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                    QualitySettings.realtimeReflectionProbes = false;
                    QualitySettings.vSyncCount = 1;
                    break;
                default:
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
                    QualitySettings.shadowDistance = 90f;
                    QualitySettings.shadowCascades = 4;
                    QualitySettings.antiAliasing = 4;
                    QualitySettings.pixelLightCount = 4;
                    QualitySettings.lodBias = 2f;
                    QualitySettings.globalTextureMipmapLimit = 0;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                    QualitySettings.realtimeReflectionProbes = true;
                    QualitySettings.vSyncCount = 1;
                    break;
            }

            Application.targetFrameRate = 60;
        }
    }

    /// <summary>
    /// Decides whether the front-end menu runs. Dedicated/network launch
    /// switches keep the old behaviour of dropping straight into a match so
    /// the headless server and two-process network tests still work.
    /// </summary>
    public static class AppFlow
    {
        private static bool? _menuEnabled;

        public static bool MenuEnabled
        {
            get
            {
                if (_menuEnabled.HasValue) return _menuEnabled.Value;
                _menuEnabled = ResolveMenuEnabled();
                return _menuEnabled.Value;
            }
        }

        private static bool ResolveMenuEnabled()
        {
            if (CommandLineOptions.Has("-chaosSkipMenu")) return false;
            if (CommandLineOptions.Has("-chaosHost") ||
                CommandLineOptions.Has("-chaosClient") ||
                CommandLineOptions.Has("-chaosServer"))
            {
                return false;
            }

            string? overrideMode = CommandLineOptions.Value("-chaosMode");
            if (!string.IsNullOrEmpty(overrideMode) &&
                !string.Equals(overrideMode, "offline", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            try
            {
                var config = ContentCatalog.LoadNetwork();
                string mode = config.ResolveMode(overrideMode);
                return string.Equals(mode, "offline", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                // Before ContentCatalog.Prepare (e.g. on WebGL/Android launch)
                // network.json may not be readable yet; default to the menu.
                return true;
            }
        }
    }
}
