#nullable enable
using System;
using ChaosDoom.Core.Content;
using UnityEngine;
using BotTier = ChaosDoom.Core.Simulation.BotDifficulty;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Player-selectable graphics tiers. These are performance/quality presets
    /// only: every player sees the same arena, heroes, weapons and animations;
    /// the preset changes shadow, texture, LOD, anti-aliasing and lighting cost.
    /// Persisted player preferences (device-local PlayerPrefs). No external
    /// files or user-supplied content are ever loaded; visuals come from the
    /// build and the developers' catalog data only.
    /// </summary>
    public static class AppSettings
    {
        private const string GraphicsPresetKey = "chaos.graphicsPreset";
        private const string MasterVolumeKey = "chaos.audio.master";
        private const string MusicVolumeKey = "chaos.audio.music";
        private const string SfxVolumeKey = "chaos.audio.sfx";
        private const string AimSensitivityKey = "chaos.controls.aimSensitivity";
        private const string TouchButtonScaleKey = "chaos.controls.buttonScale";
        private const string TouchButtonOpacityKey = "chaos.controls.buttonOpacity";
        private const string LeftHandedKey = "chaos.controls.leftHanded";
        private const string ShowFpsKey = "chaos.hud.showFps";
        private const string KeepAwakeKey = "chaos.hud.keepAwake";
        private const string BotDifficultyKey = "chaos.bots.difficulty";

        public const float MinAimSensitivity = 0.4f;
        public const float MaxAimSensitivity = 2.5f;
        public const float DefaultAimSensitivity = 1f;
        public const float MinTouchButtonScale = 0.75f;
        public const float MaxTouchButtonScale = 1.35f;
        public const float DefaultTouchButtonScale = 1f;
        public const float MinTouchButtonOpacity = 0.4f;
        public const float MaxTouchButtonOpacity = 1f;
        public const float DefaultTouchButtonOpacity = 1f;
        public const float DefaultMasterVolume = 1f;
        public const float DefaultMusicVolume = 1f;
        public const float DefaultSfxVolume = 1f;
        public const bool DefaultLeftHanded = false;
        public const bool DefaultShowFps = false;
        public const bool DefaultKeepAwake = true;
        public const BotTier DefaultBotDifficulty = BotTier.Normal;

        private static bool _initialized;
        private static bool _prefsLoaded;
        private static float _masterVolume = DefaultMasterVolume;
        private static float _musicVolume = DefaultMusicVolume;
        private static float _sfxVolume = DefaultSfxVolume;
        private static float _aimSensitivity = DefaultAimSensitivity;
        private static float _touchButtonScale = DefaultTouchButtonScale;
        private static float _touchButtonOpacity = DefaultTouchButtonOpacity;
        private static bool _leftHanded = DefaultLeftHanded;
        private static bool _showFps = DefaultShowFps;
        private static bool _keepAwake = DefaultKeepAwake;
        private static BotTier _botDifficulty = DefaultBotDifficulty;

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

        public static float MasterVolume
        {
            get { EnsureLoaded(); return _masterVolume; }
            set
            {
                EnsureLoaded();
                _masterVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MasterVolumeKey, _masterVolume);
                PlayerPrefs.Save();
            }
        }

        public static float MusicVolume
        {
            get { EnsureLoaded(); return _musicVolume; }
            set
            {
                EnsureLoaded();
                _musicVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume);
                PlayerPrefs.Save();
            }
        }

        public static float SfxVolume
        {
            get { EnsureLoaded(); return _sfxVolume; }
            set
            {
                EnsureLoaded();
                _sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SfxVolumeKey, _sfxVolume);
                PlayerPrefs.Save();
            }
        }

        public static float AimSensitivity
        {
            get { EnsureLoaded(); return _aimSensitivity; }
            set
            {
                EnsureLoaded();
                _aimSensitivity = Mathf.Clamp(value, MinAimSensitivity, MaxAimSensitivity);
                PlayerPrefs.SetFloat(AimSensitivityKey, _aimSensitivity);
                PlayerPrefs.Save();
            }
        }

        public static float TouchButtonScale
        {
            get { EnsureLoaded(); return _touchButtonScale; }
            set
            {
                EnsureLoaded();
                _touchButtonScale = Mathf.Clamp(value, MinTouchButtonScale, MaxTouchButtonScale);
                PlayerPrefs.SetFloat(TouchButtonScaleKey, _touchButtonScale);
                PlayerPrefs.Save();
            }
        }

        public static float TouchButtonOpacity
        {
            get { EnsureLoaded(); return _touchButtonOpacity; }
            set
            {
                EnsureLoaded();
                _touchButtonOpacity = Mathf.Clamp(value, MinTouchButtonOpacity, MaxTouchButtonOpacity);
                PlayerPrefs.SetFloat(TouchButtonOpacityKey, _touchButtonOpacity);
                PlayerPrefs.Save();
            }
        }

        public static bool LeftHanded
        {
            get { EnsureLoaded(); return _leftHanded; }
            set
            {
                EnsureLoaded();
                _leftHanded = value;
                PlayerPrefs.SetInt(LeftHandedKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static bool ShowFps
        {
            get { EnsureLoaded(); return _showFps; }
            set
            {
                EnsureLoaded();
                _showFps = value;
                PlayerPrefs.SetInt(ShowFpsKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static BotTier BotDifficulty
        {
            get { EnsureLoaded(); return _botDifficulty; }
            set
            {
                EnsureLoaded();
                _botDifficulty = ChaosDoom.Core.Simulation.BotProfile.Clamp((int)value);
                PlayerPrefs.SetInt(BotDifficultyKey, (int)_botDifficulty);
                PlayerPrefs.Save();
            }
        }

        public static bool KeepAwake
        {
            get { EnsureLoaded(); return _keepAwake; }
            set
            {
                EnsureLoaded();
                _keepAwake = value;
                PlayerPrefs.SetInt(KeepAwakeKey, value ? 1 : 0);
                PlayerPrefs.Save();
                ApplySleepPolicy();
            }
        }

        /// <summary>
        /// Called by both the menu and the match bootstrap. Locks the game to
        /// landscape and applies the saved graphics preset once per launch.
        /// </summary>
        public static void Initialize()
        {
            EnforceLandscape();
            EnsureLoaded();
            ApplySleepPolicy();
            if (_initialized) return;
            _initialized = true;
            GraphicsQuality.Apply(Graphics);
        }

        private static void EnsureLoaded()
        {
            if (_prefsLoaded) return;
            _prefsLoaded = true;
            _masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, DefaultMasterVolume));
            _musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, DefaultMusicVolume));
            _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, DefaultSfxVolume));
            _aimSensitivity = Mathf.Clamp(
                PlayerPrefs.GetFloat(AimSensitivityKey, DefaultAimSensitivity),
                MinAimSensitivity,
                MaxAimSensitivity);
            _touchButtonScale = Mathf.Clamp(
                PlayerPrefs.GetFloat(TouchButtonScaleKey, DefaultTouchButtonScale),
                MinTouchButtonScale,
                MaxTouchButtonScale);
            _touchButtonOpacity = Mathf.Clamp(
                PlayerPrefs.GetFloat(TouchButtonOpacityKey, DefaultTouchButtonOpacity),
                MinTouchButtonOpacity,
                MaxTouchButtonOpacity);
            _leftHanded = PlayerPrefs.GetInt(LeftHandedKey, DefaultLeftHanded ? 1 : 0) != 0;
            _showFps = PlayerPrefs.GetInt(ShowFpsKey, DefaultShowFps ? 1 : 0) != 0;
            _keepAwake = PlayerPrefs.GetInt(KeepAwakeKey, DefaultKeepAwake ? 1 : 0) != 0;
            _botDifficulty = ChaosDoom.Core.Simulation.BotProfile.Clamp(
                PlayerPrefs.GetInt(BotDifficultyKey, (int)DefaultBotDifficulty));
        }

        /// <summary>Forces a re-read of PlayerPrefs; used by tests after direct prefs edits.</summary>
        public static void ReloadFromPlayerPrefs()
        {
            _prefsLoaded = false;
            EnsureLoaded();
            ApplySleepPolicy();
        }

        private static void ApplySleepPolicy()
        {
            try
            {
                Screen.sleepTimeout = _keepAwake ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            }
            catch (Exception)
            {
                // Not every player platform exposes a sleep timeout.
            }
        }

        /// <summary>Restores every persisted player setting to its documented default.</summary>
        public static void ResetToDefaults()
        {
            Graphics = GraphicsPreset.Medium;
            MasterVolume = DefaultMasterVolume;
            MusicVolume = DefaultMusicVolume;
            SfxVolume = DefaultSfxVolume;
            AimSensitivity = DefaultAimSensitivity;
            TouchButtonScale = DefaultTouchButtonScale;
            TouchButtonOpacity = DefaultTouchButtonOpacity;
            LeftHanded = DefaultLeftHanded;
            ShowFps = DefaultShowFps;
            KeepAwake = DefaultKeepAwake;
            BotDifficulty = DefaultBotDifficulty;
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
    /// One-shot launch request handed from the menu (or LAN menu) to
    /// <see cref="MatchBootstrap"/>. Stored in memory so the same process can
    /// start a custom match on Android, WebGL and desktop without rewriting the
    /// read-only StreamingAssets copy of network.json. Player selections are
    /// also persisted to PlayerPrefs so the menu remembers them next launch.
    /// </summary>
    public sealed class MatchLaunchRequest
    {
        public string Role { get; set; } = "offline";
        public string GameMode { get; set; } = MatchLaunchSettings.DefaultGameMode;
        public string Hero { get; set; } = MatchLaunchSettings.DefaultHero;
        public float DurationSeconds { get; set; } = MatchLaunchSettings.DefaultDurationSeconds;
        public int ScoreLimit { get; set; }
        public int MaxPlayers { get; set; } = MatchLaunchSettings.MaxPlayersLimit;
        public string SessionName { get; set; } = string.Empty;
        public string LanHost { get; set; } = string.Empty;
    }

    public static class MatchLaunchSettings
    {
        public const float MinDurationSeconds = 60f;
        public const float MaxDurationSeconds = 600f;
        public const int MaxPlayersLimit = 16;
        public const string DefaultGameMode = "mode.tdm";
        public const string DefaultHero = "hero.rook";
        public const float DefaultDurationSeconds = 300f;

        public static readonly string[] GameModeIds =
        {
            "mode.tdm", "mode.ffa"
        };

        public static readonly string[] GameModeLabels =
        {
            "TDM", "FFA"
        };

        private const string GameModeKey = "chaos.launch.gameMode";
        private const string HeroKey = "chaos.launch.hero";
        private const string DurationKey = "chaos.launch.duration";
        private const string ScoreLimitKey = "chaos.launch.scoreLimit";
        private const string MaxPlayersKey = "chaos.launch.maxPlayers";
        private const string LanHostKey = "chaos.launch.lanHost";

        private static MatchLaunchRequest? _pending;

        public static MatchLaunchRequest? Pending => _pending;

        public static string SavedGameMode =>
            NetworkConfigData.NormalizeGameMode(PlayerPrefs.GetString(GameModeKey, DefaultGameMode));

        public static string SavedHero => PlayerPrefs.GetString(HeroKey, DefaultHero);

        public static string SavedLanHost => PlayerPrefs.GetString(LanHostKey, string.Empty);

        /// <summary>Remembers the last manual host address for retry/menu prefill.</summary>
        public static void SaveLanHost(string? address)
        {
            string normalized = address?.Trim() ?? string.Empty;
            PlayerPrefs.SetString(LanHostKey, normalized);
            PlayerPrefs.Save();
        }

        private static string _lastLanFailure = string.Empty;

        /// <summary>
        /// Records a LAN failure so the front-end can reopen the LAN page with
        /// the failure message instead of dropping the player on a blank menu.
        /// </summary>
        public static void SetLastLanFailure(string? message)
        {
            _lastLanFailure = message?.Trim() ?? string.Empty;
        }

        public static string ConsumeLastLanFailure()
        {
            string message = _lastLanFailure;
            _lastLanFailure = string.Empty;
            return message;
        }

        public static void ClearLastLanFailure()
        {
            _lastLanFailure = string.Empty;
        }

        public static float SavedDurationSeconds => Mathf.Clamp(
            PlayerPrefs.GetFloat(DurationKey, DefaultDurationSeconds),
            MinDurationSeconds,
            MaxDurationSeconds);

        public static int IndexOfGameMode(string? gameModeId)
        {
            string normalized = NetworkConfigData.NormalizeGameMode(gameModeId);
            for (int i = 0; i < GameModeIds.Length; i++)
            {
                if (string.Equals(GameModeIds[i], normalized, StringComparison.Ordinal)) return i;
            }

            return 0;
        }

        public static string LabelForGameMode(string? gameModeId)
        {
            int index = IndexOfGameMode(gameModeId);
            return index >= 0 && index < GameModeLabels.Length ? GameModeLabels[index] : GameModeLabels[0];
        }

        /// <summary>Persists menu choices and queues a match launch for this process.</summary>
        public static void RequestLaunch(
            string role,
            string gameMode,
            string hero,
            float durationSeconds,
            int scoreLimit,
            int maxPlayers,
            string sessionName = "",
            string lanHost = "")
        {
            string normalizedRole = string.IsNullOrWhiteSpace(role)
                ? "offline"
                : role.Trim().ToLowerInvariant();
            string normalizedMode = NetworkConfigData.NormalizeGameMode(gameMode);
            string normalizedHero = string.IsNullOrWhiteSpace(hero) ? DefaultHero : hero.Trim();
            float clampedDuration = Mathf.Clamp(durationSeconds, MinDurationSeconds, MaxDurationSeconds);
            int clampedScore = Mathf.Max(0, scoreLimit);
            int clampedPlayers = Mathf.Clamp(maxPlayers, 2, MaxPlayersLimit);
            string normalizedLanHost = lanHost?.Trim() ?? string.Empty;

            PlayerPrefs.SetString(GameModeKey, normalizedMode);
            PlayerPrefs.SetString(HeroKey, normalizedHero);
            PlayerPrefs.SetFloat(DurationKey, clampedDuration);
            PlayerPrefs.SetInt(ScoreLimitKey, clampedScore);
            PlayerPrefs.SetInt(MaxPlayersKey, clampedPlayers);
            PlayerPrefs.SetString(LanHostKey, normalizedLanHost);
            PlayerPrefs.Save();

            AppFlow.ResetMenuGate();

            _pending = new MatchLaunchRequest
            {
                Role = normalizedRole,
                GameMode = normalizedMode,
                Hero = normalizedHero,
                DurationSeconds = clampedDuration,
                ScoreLimit = clampedScore,
                MaxPlayers = clampedPlayers,
                SessionName = sessionName?.Trim() ?? string.Empty,
                LanHost = normalizedLanHost
            };
        }

        /// <summary>
        /// Applies the queued launch request to a loaded network config. When no
        /// request was queued (command-line launches, tests) the config file is
        /// left untouched.
        /// </summary>
        public static void ApplyTo(NetworkConfigData config)
        {
            if (config is null) throw new ArgumentNullException(nameof(config));
            MatchLaunchRequest? pending = _pending;
            if (pending is null) return;

            config.Mode = pending.Role;
            config.GameMode = pending.GameMode;
            config.Hero = pending.Hero;
            config.DurationSeconds = pending.DurationSeconds;
            config.ScoreLimit = pending.ScoreLimit;
            config.MaxPlayers = pending.MaxPlayers;
            if (!string.IsNullOrWhiteSpace(pending.SessionName))
            {
                config.SessionName = pending.SessionName;
            }
            config.LanHost = pending.LanHost ?? string.Empty;
        }

        public static string FormatDuration(float seconds)
        {
            int total = Mathf.RoundToInt(Mathf.Clamp(seconds, MinDurationSeconds, MaxDurationSeconds));
            return $"{total / 60}:{total % 60:00}";
        }

        public static void ClearPending() => _pending = null;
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

        public static void ResetMenuGate() => _menuEnabled = null;

        private static bool ResolveMenuEnabled()
        {
            if (MatchLaunchSettings.Pending is not null) return false;
            if (CommandLineOptions.Has("-chaosSkipMenu")) return false;
            if (CommandLineOptions.Has("-chaosHost") ||
                CommandLineOptions.Has("-chaosClient") ||
                CommandLineOptions.Has("-chaosServer") ||
                CommandLineOptions.Has("-chaosLanHost") ||
                CommandLineOptions.Has("-chaosLanClient"))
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
