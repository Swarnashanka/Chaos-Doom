using ChaosDoom.Core.Simulation;
using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// Device-local settings for audio, controls, touch layout and in-match
    /// options. Every value must clamp to its documented range, persist through
    /// PlayerPrefs and reset cleanly to defaults.
    /// </summary>
    public sealed class AppSettingsTests
    {
        private static readonly string[] Keys =
        {
            "chaos.graphicsPreset",
            "chaos.audio.master",
            "chaos.audio.music",
            "chaos.audio.sfx",
            "chaos.controls.aimSensitivity",
            "chaos.controls.buttonScale",
            "chaos.controls.buttonOpacity",
            "chaos.controls.leftHanded",
            "chaos.hud.showFps",
            "chaos.hud.keepAwake",
            "chaos.bots.difficulty"
        };

        private float[] _beforeFloats;
        private int[] _beforeInts;
        private bool[] _hadFloat;
        private bool[] _hadInt;
        private float[] _qualitySnapshot;
        private int _sleepTimeout;

        [SetUp]
        public void CaptureState()
        {
            _sleepTimeout = Screen.sleepTimeout;
            _beforeFloats = new float[Keys.Length];
            _beforeInts = new int[Keys.Length];
            _hadFloat = new bool[Keys.Length];
            _hadInt = new bool[Keys.Length];
            for (int i = 0; i < Keys.Length; i++)
            {
                if (PlayerPrefs.HasKey(Keys[i]))
                {
                    _hadFloat[i] = true;
                    _hadInt[i] = true;
                    if (Keys[i] == "chaos.graphicsPreset" ||
                        Keys[i].EndsWith("leftHanded", System.StringComparison.Ordinal) ||
                        Keys[i].EndsWith("showFps", System.StringComparison.Ordinal) ||
                        Keys[i].EndsWith("keepAwake", System.StringComparison.Ordinal) ||
                        Keys[i].EndsWith("difficulty", System.StringComparison.Ordinal))
                    {
                        _beforeInts[i] = PlayerPrefs.GetInt(Keys[i]);
                    }
                    else
                    {
                        _beforeFloats[i] = PlayerPrefs.GetFloat(Keys[i]);
                    }
                }
                PlayerPrefs.DeleteKey(Keys[i]);
            }
            PlayerPrefs.Save();
            AppSettings.ReloadFromPlayerPrefs();

            _qualitySnapshot = new[]
            {
                (float)QualitySettings.shadows,
                (float)QualitySettings.shadowResolution,
                QualitySettings.shadowDistance,
                QualitySettings.shadowCascades,
                QualitySettings.antiAliasing,
                QualitySettings.pixelLightCount,
                QualitySettings.lodBias,
                QualitySettings.globalTextureMipmapLimit,
                (float)QualitySettings.anisotropicFiltering,
                QualitySettings.realtimeReflectionProbes ? 1f : 0f,
                QualitySettings.vSyncCount,
                Application.targetFrameRate
            };
        }

        [TearDown]
        public void RestoreState()
        {
            for (int i = 0; i < Keys.Length; i++)
            {
                if (!_hadFloat[i])
                {
                    PlayerPrefs.DeleteKey(Keys[i]);
                    continue;
                }

                bool isInt = Keys[i] == "chaos.graphicsPreset" ||
                             Keys[i].EndsWith("leftHanded", System.StringComparison.Ordinal) ||
                             Keys[i].EndsWith("showFps", System.StringComparison.Ordinal) ||
                             Keys[i].EndsWith("keepAwake", System.StringComparison.Ordinal) ||
                             Keys[i].EndsWith("difficulty", System.StringComparison.Ordinal);
                if (isInt) PlayerPrefs.SetInt(Keys[i], _beforeInts[i]);
                else PlayerPrefs.SetFloat(Keys[i], _beforeFloats[i]);
            }
            PlayerPrefs.Save();
            AppSettings.ReloadFromPlayerPrefs();

            QualitySettings.shadows = (ShadowQuality)(int)_qualitySnapshot[0];
            QualitySettings.shadowResolution = (ShadowResolution)(int)_qualitySnapshot[1];
            QualitySettings.shadowDistance = _qualitySnapshot[2];
            QualitySettings.shadowCascades = (int)_qualitySnapshot[3];
            QualitySettings.antiAliasing = (int)_qualitySnapshot[4];
            QualitySettings.pixelLightCount = (int)_qualitySnapshot[5];
            QualitySettings.lodBias = _qualitySnapshot[6];
            QualitySettings.globalTextureMipmapLimit = (int)_qualitySnapshot[7];
            QualitySettings.anisotropicFiltering = (AnisotropicFiltering)(int)_qualitySnapshot[8];
            QualitySettings.realtimeReflectionProbes = _qualitySnapshot[9] > 0.5f;
            QualitySettings.vSyncCount = (int)_qualitySnapshot[10];
            Application.targetFrameRate = (int)_qualitySnapshot[11];
            Screen.sleepTimeout = _sleepTimeout;
        }

        [Test]
        public void Defaults_MatchDocumentedValues()
        {
            Assert.AreEqual(GraphicsPreset.Medium, AppSettings.Graphics);
            Assert.AreEqual(AppSettings.DefaultMasterVolume, AppSettings.MasterVolume);
            Assert.AreEqual(AppSettings.DefaultMusicVolume, AppSettings.MusicVolume);
            Assert.AreEqual(AppSettings.DefaultSfxVolume, AppSettings.SfxVolume);
            Assert.AreEqual(AppSettings.DefaultAimSensitivity, AppSettings.AimSensitivity);
            Assert.AreEqual(AppSettings.DefaultTouchButtonScale, AppSettings.TouchButtonScale);
            Assert.AreEqual(AppSettings.DefaultTouchButtonOpacity, AppSettings.TouchButtonOpacity);
            Assert.AreEqual(AppSettings.DefaultLeftHanded, AppSettings.LeftHanded);
            Assert.AreEqual(AppSettings.DefaultShowFps, AppSettings.ShowFps);
            Assert.AreEqual(AppSettings.DefaultKeepAwake, AppSettings.KeepAwake);
            Assert.AreEqual(BotDifficulty.Normal, AppSettings.BotDifficulty);
        }

        [Test]
        public void NumericSettings_ClampToSupportedRanges()
        {
            AppSettings.MasterVolume = 9f;
            AppSettings.MusicVolume = -3f;
            AppSettings.SfxVolume = 0.42f;
            AppSettings.AimSensitivity = 99f;
            AppSettings.TouchButtonScale = -1f;
            AppSettings.TouchButtonOpacity = 5f;

            Assert.AreEqual(1f, AppSettings.MasterVolume);
            Assert.AreEqual(0f, AppSettings.MusicVolume);
            Assert.AreEqual(0.42f, AppSettings.SfxVolume, 0.0001f);
            Assert.AreEqual(AppSettings.MaxAimSensitivity, AppSettings.AimSensitivity);
            Assert.AreEqual(AppSettings.MinTouchButtonScale, AppSettings.TouchButtonScale);
            Assert.AreEqual(AppSettings.MaxTouchButtonOpacity, AppSettings.TouchButtonOpacity);

            AppSettings.AimSensitivity = 0f;
            AppSettings.TouchButtonOpacity = 0f;
            Assert.AreEqual(AppSettings.MinAimSensitivity, AppSettings.AimSensitivity);
            Assert.AreEqual(AppSettings.MinTouchButtonOpacity, AppSettings.TouchButtonOpacity);
        }

        [Test]
        public void Settings_PersistThroughPlayerPrefsReload()
        {
            AppSettings.MasterVolume = 0.75f;
            AppSettings.MusicVolume = 0.25f;
            AppSettings.SfxVolume = 0.5f;
            AppSettings.AimSensitivity = 1.6f;
            AppSettings.TouchButtonScale = 1.2f;
            AppSettings.TouchButtonOpacity = 0.6f;
            AppSettings.LeftHanded = true;
            AppSettings.ShowFps = true;
            AppSettings.KeepAwake = false;
            AppSettings.BotDifficulty = BotDifficulty.Hard;

            Assert.IsTrue(PlayerPrefs.HasKey("chaos.audio.master"));
            Assert.AreEqual(0.75f, PlayerPrefs.GetFloat("chaos.audio.master"), 0.0001f);
            Assert.AreEqual(1, PlayerPrefs.GetInt("chaos.controls.leftHanded"));
            Assert.AreEqual(1, PlayerPrefs.GetInt("chaos.hud.showFps"));
            Assert.AreEqual(0, PlayerPrefs.GetInt("chaos.hud.keepAwake"));
            Assert.AreEqual((int)BotDifficulty.Hard, PlayerPrefs.GetInt("chaos.bots.difficulty"));

            AppSettings.ReloadFromPlayerPrefs();
            Assert.AreEqual(0.75f, AppSettings.MasterVolume, 0.0001f);
            Assert.AreEqual(0.25f, AppSettings.MusicVolume, 0.0001f);
            Assert.AreEqual(0.5f, AppSettings.SfxVolume, 0.0001f);
            Assert.AreEqual(1.6f, AppSettings.AimSensitivity, 0.0001f);
            Assert.AreEqual(1.2f, AppSettings.TouchButtonScale, 0.0001f);
            Assert.AreEqual(0.6f, AppSettings.TouchButtonOpacity, 0.0001f);
            Assert.IsTrue(AppSettings.LeftHanded);
            Assert.IsTrue(AppSettings.ShowFps);
            Assert.IsFalse(AppSettings.KeepAwake);
            Assert.AreEqual(BotDifficulty.Hard, AppSettings.BotDifficulty);
        }

        [Test]
        public void ResetToDefaults_RestoresEverySetting()
        {
            AppSettings.Graphics = GraphicsPreset.High;
            AppSettings.MasterVolume = 0.2f;
            AppSettings.MusicVolume = 0.3f;
            AppSettings.SfxVolume = 0.4f;
            AppSettings.AimSensitivity = 2.2f;
            AppSettings.TouchButtonScale = 1.3f;
            AppSettings.TouchButtonOpacity = 0.5f;
            AppSettings.LeftHanded = true;
            AppSettings.ShowFps = true;
            AppSettings.KeepAwake = false;
            AppSettings.BotDifficulty = BotDifficulty.Easy;

            AppSettings.ResetToDefaults();

            Assert.AreEqual(GraphicsPreset.Medium, AppSettings.Graphics);
            Assert.AreEqual(AppSettings.DefaultMasterVolume, AppSettings.MasterVolume);
            Assert.AreEqual(AppSettings.DefaultMusicVolume, AppSettings.MusicVolume);
            Assert.AreEqual(AppSettings.DefaultSfxVolume, AppSettings.SfxVolume);
            Assert.AreEqual(AppSettings.DefaultAimSensitivity, AppSettings.AimSensitivity);
            Assert.AreEqual(AppSettings.DefaultTouchButtonScale, AppSettings.TouchButtonScale);
            Assert.AreEqual(AppSettings.DefaultTouchButtonOpacity, AppSettings.TouchButtonOpacity);
            Assert.AreEqual(AppSettings.DefaultLeftHanded, AppSettings.LeftHanded);
            Assert.AreEqual(AppSettings.DefaultShowFps, AppSettings.ShowFps);
            Assert.AreEqual(AppSettings.DefaultKeepAwake, AppSettings.KeepAwake);
            Assert.AreEqual(BotDifficulty.Normal, AppSettings.BotDifficulty);
        }

        [Test]
        public void OutOfRangePersistedValues_AreClampedOnLoad()
        {
            PlayerPrefs.SetFloat("chaos.audio.master", 4f);
            PlayerPrefs.SetFloat("chaos.controls.aimSensitivity", -2f);
            PlayerPrefs.SetFloat("chaos.controls.buttonScale", 9f);
            PlayerPrefs.SetFloat("chaos.controls.buttonOpacity", 0.1f);
            PlayerPrefs.SetInt("chaos.bots.difficulty", 99);
            PlayerPrefs.Save();
            AppSettings.ReloadFromPlayerPrefs();

            Assert.AreEqual(1f, AppSettings.MasterVolume);
            Assert.AreEqual(AppSettings.MinAimSensitivity, AppSettings.AimSensitivity);
            Assert.AreEqual(AppSettings.MaxTouchButtonScale, AppSettings.TouchButtonScale);
            Assert.AreEqual(AppSettings.MinTouchButtonOpacity, AppSettings.TouchButtonOpacity);
            Assert.AreEqual(BotDifficulty.Hard, AppSettings.BotDifficulty);
        }
    }
}
