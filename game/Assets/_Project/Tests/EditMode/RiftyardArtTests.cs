using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// The Riftyard arena art pipeline is fully baked: every blockout material
    /// key resolves to a textured Standard material in Resources, the skybox
    /// material exists, and the geometry FBX keeps the authored yard bounds.
    /// </summary>
    public sealed class RiftyardArtTests
    {
        private static readonly string[] Keys =
        {
            "Deck", "DeckDark", "Steel", "Rust", "CraneYellow", "Hazard", "RiftCyan", "PitRed", "VoidWater", "Label",
            "ContainerOrange", "ContainerRed", "ContainerTeal", "ContainerYellow",
        };

        [Test]
        public void EveryArenaKey_HasABakedStandardMaterial()
        {
            foreach (string key in Keys)
            {
                Material mat = RiftyardArt.LoadMaterial(key);
                Assert.IsNotNull(mat, "Missing baked Riftyard material for " + key);
                Assert.AreEqual("Standard", mat.shader.name, key);
            }
        }

        [Test]
        public void TexturedMaterials_CarryAlbedoNormalAndMaskMaps()
        {
            foreach (string key in new[] { "Deck", "DeckDark", "Steel", "Rust", "ContainerOrange", "CraneYellow", "Hazard" })
            {
                Material mat = RiftyardArt.LoadMaterial(key);
                Assert.IsNotNull(mat, key);
                Assert.IsNotNull(mat.GetTexture("_MainTex"), key + " albedo");
                Assert.IsNotNull(mat.GetTexture("_BumpMap"), key + " normal");
                Assert.IsTrue(mat.IsKeywordEnabled("_NORMALMAP"), key + " normal keyword");
                Assert.IsNotNull(mat.GetTexture("_MetallicGlossMap"), key + " mask");
                Assert.IsTrue(mat.IsKeywordEnabled("_METALLICGLOSSMAP"), key + " mask keyword");
            }
        }

        [Test]
        public void EmissiveMaterials_HaveEmissionMapsAndColour()
        {
            foreach (string key in new[] { "RiftCyan", "PitRed", "Hazard" })
            {
                Material mat = RiftyardArt.LoadMaterial(key);
                Assert.IsNotNull(mat, key);
                Assert.IsTrue(mat.IsKeywordEnabled("_EMISSION"), key + " emission keyword");
                Assert.IsNotNull(mat.GetTexture("_EmissionMap"), key + " emission map");
                Assert.Greater(mat.GetColor("_EmissionColor").maxColorComponent, 0f, key + " emission colour");
            }
        }

        [Test]
        public void Water_HasDriftingRippleNormal()
        {
            Material mat = RiftyardArt.LoadMaterial("VoidWater");
            Assert.IsNotNull(mat);
            Assert.IsNotNull(mat.GetTexture("_MainTex"), "water albedo");
            Assert.IsNotNull(mat.GetTexture("_BumpMap"), "water normal");
            Assert.Greater(mat.GetFloat("_Glossiness"), 0.8f);
        }

        [Test]
        public void SkyMaterial_UsesRiftyardSkyboxShader()
        {
            var sky = Resources.Load<Material>("Maps/Riftyard/M_Sky");
            Assert.IsNotNull(sky);
            Assert.AreEqual("ChaosDoom/Riftyard Sky", sky.shader.name);
            Assert.Greater(sky.GetColor("_Glow").maxColorComponent, 0f, "horizon glow colour");
            Assert.Greater(sky.GetColor("_VortexColor").maxColorComponent, 0f, "rift vortex colour");
            Assert.Greater(sky.GetFloat("_VortexStrength"), 0f, "rift vortex strength");
            Assert.Greater(sky.GetColor("_CloudColor").maxColorComponent, 0f, "storm cloud colour");
            Assert.Greater(sky.GetFloat("_CloudStrength"), 0f, "storm cloud strength");
        }

        [Test]
        public void BlockoutPrefab_KeepsAuthoredGeometryAndBounds()
        {
            var prefab = Resources.Load<GameObject>("Riftyard_Blockout");
            Assert.IsNotNull(prefab);
            MeshRenderer[] renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            Assert.AreEqual(853, renderers.Length);

            bool first = true;
            Bounds bounds = new Bounds();
            foreach (MeshRenderer renderer in renderers)
            {
                if (first)
                {
                    bounds = renderer.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }
            Assert.AreEqual(170f, bounds.size.x, 0.5f, "yard width");
            Assert.AreEqual(150f, bounds.size.z, 0.5f, "yard depth");
            Assert.AreEqual(39.1f, bounds.size.y, 0.5f, "yard height");
        }
    }
}
