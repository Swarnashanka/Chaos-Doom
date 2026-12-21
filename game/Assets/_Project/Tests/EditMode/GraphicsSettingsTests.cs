using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// Graphics preferences are performance/quality presets only. Each tier
    /// must apply its defined runtime quality settings and describe itself.
    /// </summary>
    public sealed class GraphicsSettingsTests
    {
        private QualitySnapshot _before;

        [SetUp]
        public void CaptureProjectQuality()
        {
            _before = QualitySnapshot.Capture();
        }

        [TearDown]
        public void RestoreProjectQuality()
        {
            // Applying presets in the editor dirties the active quality level
            // asset; put it back so tests never rewrite project settings.
            _before.Restore();
        }

        [Test]
        public void LowPreset_DisablesShadowsAndHalvesTextureDetailMost()
        {
            GraphicsQuality.Apply(GraphicsPreset.Low);
            Assert.AreEqual(ShadowQuality.Disable, QualitySettings.shadows);
            Assert.AreEqual(0, QualitySettings.antiAliasing);
            Assert.AreEqual(2, QualitySettings.globalTextureMipmapLimit);
            Assert.AreEqual(1, QualitySettings.pixelLightCount);
        }

        [Test]
        public void MediumPreset_IsBalanced()
        {
            GraphicsQuality.Apply(GraphicsPreset.Medium);
            Assert.AreEqual(ShadowQuality.HardOnly, QualitySettings.shadows);
            Assert.AreEqual(2, QualitySettings.antiAliasing);
            Assert.AreEqual(1, QualitySettings.globalTextureMipmapLimit);
            Assert.AreEqual(2, QualitySettings.pixelLightCount);
        }

        [Test]
        public void HighPreset_EnablesFullQuality()
        {
            GraphicsQuality.Apply(GraphicsPreset.High);
            Assert.AreEqual(ShadowQuality.All, QualitySettings.shadows);
            Assert.AreEqual(4, QualitySettings.antiAliasing);
            Assert.AreEqual(0, QualitySettings.globalTextureMipmapLimit);
            Assert.AreEqual(4, QualitySettings.pixelLightCount);
        }

        [Test]
        public void EveryPreset_HasNameAndDescription()
        {
            foreach (GraphicsPreset preset in new[]
                     {
                         GraphicsPreset.Low,
                         GraphicsPreset.Medium,
                         GraphicsPreset.High
                     })
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(AppSettings.DisplayName(preset)));
                Assert.IsFalse(string.IsNullOrWhiteSpace(AppSettings.Describe(preset)));
            }
        }

        private struct QualitySnapshot
        {
            private ShadowQuality _shadows;
            private ShadowResolution _shadowResolution;
            private float _shadowDistance;
            private int _shadowCascades;
            private int _antiAliasing;
            private int _pixelLightCount;
            private float _lodBias;
            private int _textureLimit;
            private AnisotropicFiltering _anisotropic;
            private bool _reflectionProbes;
            private int _vSyncCount;
            private int _targetFrameRate;

            public static QualitySnapshot Capture() => new QualitySnapshot
            {
                _shadows = QualitySettings.shadows,
                _shadowResolution = QualitySettings.shadowResolution,
                _shadowDistance = QualitySettings.shadowDistance,
                _shadowCascades = QualitySettings.shadowCascades,
                _antiAliasing = QualitySettings.antiAliasing,
                _pixelLightCount = QualitySettings.pixelLightCount,
                _lodBias = QualitySettings.lodBias,
                _textureLimit = QualitySettings.globalTextureMipmapLimit,
                _anisotropic = QualitySettings.anisotropicFiltering,
                _reflectionProbes = QualitySettings.realtimeReflectionProbes,
                _vSyncCount = QualitySettings.vSyncCount,
                _targetFrameRate = Application.targetFrameRate
            };

            public void Restore()
            {
                QualitySettings.shadows = _shadows;
                QualitySettings.shadowResolution = _shadowResolution;
                QualitySettings.shadowDistance = _shadowDistance;
                QualitySettings.shadowCascades = _shadowCascades;
                QualitySettings.antiAliasing = _antiAliasing;
                QualitySettings.pixelLightCount = _pixelLightCount;
                QualitySettings.lodBias = _lodBias;
                QualitySettings.globalTextureMipmapLimit = _textureLimit;
                QualitySettings.anisotropicFiltering = _anisotropic;
                QualitySettings.realtimeReflectionProbes = _reflectionProbes;
                QualitySettings.vSyncCount = _vSyncCount;
                Application.targetFrameRate = _targetFrameRate;
            }
        }
    }
}
