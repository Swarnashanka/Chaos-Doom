using System;
using System.Collections.Generic;
using System.Linq;
using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// The Riftyard arena art pipeline is fully baked: every blockout material
    /// key resolves to a textured Standard material in Resources, the imported
    /// arena models carry baked PBR materials, the skybox material exists, and
    /// the geometry FBX keeps the authored yard bounds.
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

        [Test]
        public void EveryImportedModel_HasBakedPrefabAndTexturedMaterial()
        {
            Assert.AreEqual(RiftyardProps.UniqueModelCount, RiftyardProps.ModelNames.Length);
            Assert.AreEqual(22, RiftyardProps.ModelNames.Length, "all Riftyard New + Old models integrated");
            foreach (string model in RiftyardProps.ModelNames)
            {
                GameObject prefab = Resources.Load<GameObject>(RiftyardProps.ModelResourceRoot + model);
                Assert.IsNotNull(prefab, "Missing model prefab " + model);
                Assert.Greater(prefab.GetComponentsInChildren<MeshRenderer>(true).Length, 0, model + " renderers");

                Material mat = RiftyardArt.LoadMaterial("Model_" + model);
                Assert.IsNotNull(mat, "Missing M_Model_" + model);
                Assert.AreEqual("Standard", mat.shader.name, model);
                Assert.IsNotNull(mat.GetTexture("_MainTex"), model + " albedo");
                Assert.IsNotNull(mat.GetTexture("_BumpMap"), model + " normal");
                Assert.IsTrue(mat.IsKeywordEnabled("_NORMALMAP"), model + " normal keyword");
                Assert.IsNotNull(mat.GetTexture("_MetallicGlossMap"), model + " mask");
                Assert.IsTrue(mat.IsKeywordEnabled("_METALLICGLOSSMAP"), model + " mask keyword");
            }
        }

        [Test]
        public void ArenaModelProps_ReplaceBlockoutDressingAndKeepCollisionProxies()
        {
            GameObject prefab = Resources.Load<GameObject>("Riftyard_Blockout");
            Assert.IsNotNull(prefab);
            GameObject yard = UnityEngine.Object.Instantiate(prefab);
            try
            {
                RiftyardProps.Build(yard, includeCollisionProxies: true);
                Transform root = yard.transform.Find("RF_UserModels");
                Assert.IsNotNull(root);

                var placed = new HashSet<string>();
                int proxies = 0;
                foreach (Transform child in root)
                {
                    if (child.name.StartsWith("RF_SolidColumn_Model_", StringComparison.Ordinal))
                    {
                        proxies++;
                        continue;
                    }

                    string rest = child.name.Substring("RF_Model_".Length);
                    int separator = rest.IndexOf('_');
                    Assert.Greater(separator, 0, "Unexpected model wrapper " + child.name);
                    placed.Add(rest.Substring(0, separator));
                }

                foreach (string model in RiftyardProps.ModelNames)
                {
                    Assert.IsTrue(placed.Contains(model), "Placed model " + model);
                }

                Assert.GreaterOrEqual(proxies, 19, "solid collision proxies for the placed set pieces");
                Assert.AreEqual(0, yard.GetComponentsInChildren<Renderer>(true)
                    .Count(r => r.gameObject.name.StartsWith("RF_Replaced", StringComparison.Ordinal)),
                    "replaced blockout dressing still present");
                Assert.IsTrue(yard.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r.gameObject.name.StartsWith("RF_SolidBox_CatwalkOuter_", StringComparison.Ordinal))
                    .All(r => !r.enabled), "old outer catwalk deck still visible under the model modules");

                Bounds ModelBounds(string model)
                {
                    Transform wrapper = root.Cast<Transform>().First(t => t.name.StartsWith("RF_Model_" + model + "_", StringComparison.Ordinal));
                    Renderer[] renderers = wrapper.GetComponentsInChildren<Renderer>(true);
                    Bounds bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    return bounds;
                }

                // The pit landmarks sit on the -4.7 m pit floor and stay low enough
                // that the two ramp lanes over the pit remain walkable.
                Bounds crystal = ModelBounds("RiftCrystal");
                Assert.AreEqual(-4.7f, crystal.min.y, 0.05f, "rift crystal base on pit floor");
                Assert.Less(crystal.max.y, 2.2f, "rift crystal height");
                Bounds compactor = ModelBounds("Compactor");
                Assert.Less(compactor.max.y, -1.2f, "compactor stays below deck inside the pit");
                Bounds rotor = ModelBounds("MagneticCrane");
                Assert.GreaterOrEqual(rotor.min.y, 18f, "magnetic rotor caps the crane mast above play height");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(yard);
            }
        }
    }
}
