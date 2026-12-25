using System.Linq;
using ChaosDoom.Core.Content;
using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// The two prototype hero weapons ship on the shared held-weapon stack:
    /// baked Standard PBR materials, 2048 texture maps, Resource prefabs with
    /// the muzzle at -X and the top rail at +Z, and a grip profile per rig.
    /// </summary>
    public sealed class WeaponAssetTests
    {
        private sealed class WeaponCase
        {
            public string ResourceName = string.Empty;
            public string CatalogId = string.Empty;
            public string MaterialPath = string.Empty;
            public string TexturePrefix = string.Empty;
            public string Folder = string.Empty;
            public float Length = 0f;
            public float Height = 0f;
        }

        private static readonly WeaponCase[] Cases =
        {
            new()
            {
                ResourceName = "VK7_Chatter",
                CatalogId = "weapon.vk7_chatter",
                Folder = "VK7_Chatter",
                MaterialPath = "Assets/_Project/Art/Weapons/VK7_Chatter/Materials/VK7_Armor.mat",
                TexturePrefix = "T_VK7",
                Length = 0.82f,
                Height = 0.299f,
            },
            new()
            {
                ResourceName = "Lobber",
                CatalogId = "weapon.lobber",
                Folder = "Lobber",
                MaterialPath = "Assets/_Project/Art/Weapons/Lobber/Materials/Lobber_Armor.mat",
                TexturePrefix = "T_Lobber",
                Length = 0.36f,
                Height = 0.264f,
            },
        };

        [Test]
        public void Materials_UseStandardShaderWithBakedPbrMaps()
        {
            foreach (WeaponCase c in Cases)
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>(c.MaterialPath);
                Assert.IsNotNull(material, c.ResourceName + " material missing");
                Assert.AreEqual("Standard", material.shader.name, c.ResourceName + " should use the built-in Standard shader");
                Assert.IsNotNull(material.GetTexture("_MainTex"), c.ResourceName + " albedo map");
                Assert.IsNotNull(material.GetTexture("_BumpMap"), c.ResourceName + " normal map");
                Assert.IsTrue(material.IsKeywordEnabled("_NORMALMAP"), c.ResourceName + " normal keyword");
                Assert.IsNotNull(material.GetTexture("_MetallicGlossMap"), c.ResourceName + " metallic/smoothness map");
                Assert.IsTrue(material.IsKeywordEnabled("_METALLICGLOSSMAP"), c.ResourceName + " metallic keyword");

                string texDir = $"Assets/_Project/Art/Weapons/{c.Folder}/Textures";
                var baseImporter = AssetImporter.GetAtPath($"{texDir}/{c.TexturePrefix}_BaseColor.jpg") as TextureImporter;
                var normalImporter = AssetImporter.GetAtPath($"{texDir}/{c.TexturePrefix}_Normal.png") as TextureImporter;
                var maskImporter = AssetImporter.GetAtPath($"{texDir}/{c.TexturePrefix}_MetallicSmoothness.png") as TextureImporter;
                Assert.IsNotNull(baseImporter, c.ResourceName + " base colour importer");
                Assert.IsNotNull(normalImporter, c.ResourceName + " normal importer");
                Assert.IsNotNull(maskImporter, c.ResourceName + " mask importer");
                Assert.AreEqual(TextureImporterType.NormalMap, normalImporter.textureType, c.ResourceName + " normal map type");
                Assert.IsTrue(baseImporter.sRGBTexture, c.ResourceName + " base colour is sRGB");
                Assert.IsFalse(normalImporter.sRGBTexture, c.ResourceName + " normal map stays linear");
                Assert.IsFalse(maskImporter.sRGBTexture, c.ResourceName + " metallic/smoothness stays linear");
                Assert.AreEqual(TextureImporterAlphaSource.FromInput, maskImporter.alphaSource, c.ResourceName + " smoothness lives in alpha");
                Assert.AreEqual(2048, maskImporter.maxTextureSize, c.ResourceName + " textures saturate the 2048 budget");
            }
        }

        [Test]
        public void ResourcePrefabs_AreSingleMeshWithMuzzleAtMinusXAndTopAtPlusZ()
        {
            foreach (WeaponCase c in Cases)
            {
                GameObject prefab = Resources.Load<GameObject>("Weapons/" + c.ResourceName);
                Assert.IsNotNull(prefab, $"Resources/Weapons/{c.ResourceName} prefab missing");

                Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
                Assert.AreEqual(1, renderers.Length, c.ResourceName + " should be one draw call");
                Assert.AreEqual(c.ResourceName.Contains("VK7") ? "VK7_Armor" : "Lobber_Armor", renderers[0].sharedMaterial.name);

                MeshFilter filter = prefab.GetComponentInChildren<MeshFilter>(true);
                Assert.IsNotNull(filter, c.ResourceName + " mesh filter missing");
                Mesh mesh = filter.sharedMesh;
                Assert.IsNotNull(mesh, c.ResourceName + " mesh missing");
                Assert.AreEqual(50000, mesh.triangles.Length / 3, c.ResourceName + " keeps the prototype triangle budget");

                Bounds bounds = mesh.bounds;
                Assert.AreEqual(c.Length, bounds.size.x, 0.01f, c.ResourceName + " overall length");
                Assert.AreEqual(c.Height, bounds.size.z, 0.01f, c.ResourceName + " height runs along +Z");
                Assert.Less(bounds.size.y, 0.1f, c.ResourceName + " thickness runs along Y");

                // Muzzle convention is -X with +Z up: the barrel end sits high
                // on the weapon while the grip/rear end sits lower.
                float muzzleZ = BandMeanZ(mesh, atMinX: true);
                float rearZ = BandMeanZ(mesh, atMinX: false);
                Assert.Greater(muzzleZ, rearZ + 0.03f, c.ResourceName + " should have its barrel at -X and its low grip at +X");

                // The palm point is the prefab origin: the grip/rear extends
                // behind it (+X) and the barrel extends ahead of it (-X).
                Assert.Less(bounds.min.x, -0.1f, c.ResourceName + " muzzle extends past the palm along -X");
                Assert.Greater(bounds.max.x, 0.05f, c.ResourceName + " stock/beavertail extends behind the palm along +X");
                Assert.Greater(Mathf.Abs(bounds.center.z), 0.01f);
            }
        }

        [Test]
        public void LegacyPlaceholder_IsGoneAndEveryCatalogWeaponResolvesToAResource()
        {
            Assert.IsNull(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Weapons/VK7_Chatter.fbx"),
                "The old placeholder VK7_Chatter.fbx should be replaced by the prefab");

            foreach (string id in new[]
            {
                "weapon.vk7_chatter", "weapon.pocket_storm", "weapon.double_trouble", "weapon.longlook",
                "weapon.naildriver", "weapon.whisper", "weapon.pulsebow", "weapon.ricochet",
                "weapon.needler", "weapon.arc_coil", "weapon.boomtube", "weapon.lobber",
            })
            {
                WeaponGripProfile profile = WeaponGripProfiles.Resolve(id);
                Assert.IsFalse(string.IsNullOrEmpty(profile.ResourcePath), id + " needs a resource path");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(profile.ResourcePath),
                    $"{id} points at missing Resources/{profile.ResourcePath}");
            }
        }

        [Test]
        public void Lobber_UsesItsOwnPrefabAndEachRigGetsASolvedGrip()
        {
            WeaponGripProfile lobber = WeaponGripProfiles.Resolve("weapon.lobber");
            Assert.AreEqual("Weapons/Lobber", lobber.ResourcePath);
            Assert.AreEqual(Vector3.one, lobber.Scale, "The prototyped Lobber is already real-world sized");

            WeaponGripProfile lobberRook = WeaponGripProfiles.Resolve("weapon.lobber", HeroGripRig.Rook);
            Assert.AreEqual("Weapons/Lobber", lobberRook.ResourcePath);
            Assert.AreEqual(WeaponGripProfiles.RookHandPosition, lobberRook.HandPosition);
            Assert.AreEqual(WeaponGripProfiles.RookHandEuler, lobberRook.HandEuler);

            WeaponGripProfile lobberKestrel = WeaponGripProfiles.Resolve("weapon.lobber", HeroGripRig.Kestrel);
            Assert.AreEqual("Weapons/Lobber", lobberKestrel.ResourcePath);
            Assert.AreEqual(WeaponGripProfiles.KestrelHandPosition, lobberKestrel.HandPosition);
            Assert.AreEqual(WeaponGripProfiles.KestrelHandEuler, lobberKestrel.HandEuler);

            WeaponGripProfile lobberWisp = WeaponGripProfiles.Resolve("weapon.lobber", HeroGripRig.Wisp);
            Assert.AreEqual("Weapons/Lobber", lobberWisp.ResourcePath);
            Assert.AreEqual(WeaponGripProfiles.WispHandPosition, lobberWisp.HandPosition);
            Assert.AreEqual(WeaponGripProfiles.WispHandEuler, lobberWisp.HandEuler);

            WeaponGripProfile lobberLumen = WeaponGripProfiles.Resolve("weapon.lobber", HeroGripRig.Lumen);
            Assert.AreEqual("Weapons/Lobber", lobberLumen.ResourcePath);
            Assert.AreEqual(WeaponGripProfiles.LumenHandPosition, lobberLumen.HandPosition);
            Assert.AreEqual(WeaponGripProfiles.LumenHandEuler, lobberLumen.HandEuler);

            WeaponGripProfile vk7 = WeaponGripProfiles.Resolve("weapon.vk7_chatter");
            Assert.AreEqual("Weapons/VK7_Chatter", vk7.ResourcePath);
            Assert.AreEqual(WeaponGripProfiles.HumanHandPosition, vk7.HandPosition);
            Assert.AreEqual(WeaponGripProfiles.HumanHandEuler, vk7.HandEuler);

            WeaponGripProfile sidearm = WeaponGripProfiles.Resolve("weapon.m1_tap");
            WeaponGripProfile sidearmRook = WeaponGripProfiles.Resolve("weapon.m1_tap", HeroGripRig.Rook);
            WeaponGripProfile sidearmKestrel = WeaponGripProfiles.Resolve("weapon.m1_tap", HeroGripRig.Kestrel);
            WeaponGripProfile sidearmWisp = WeaponGripProfiles.Resolve("weapon.m1_tap", HeroGripRig.Wisp);
            WeaponGripProfile sidearmLumen = WeaponGripProfiles.Resolve("weapon.m1_tap", HeroGripRig.Lumen);
            Assert.IsTrue(sidearm.ProceduralSidearm, "M1 Tap stays procedural");
            Assert.AreEqual(sidearm.HandPosition, sidearmRook.HandPosition, "The procedural sidearm keeps its own grip on every rig");
            Assert.AreEqual(sidearm.HandEuler, sidearmRook.HandEuler);
            Assert.AreEqual(sidearm.HandPosition, sidearmKestrel.HandPosition);
            Assert.AreEqual(sidearm.HandEuler, sidearmKestrel.HandEuler);
            Assert.AreEqual(sidearm.HandPosition, sidearmWisp.HandPosition);
            Assert.AreEqual(sidearm.HandEuler, sidearmWisp.HandEuler);
            Assert.AreEqual(sidearm.HandPosition, sidearmLumen.HandPosition);
            Assert.AreEqual(sidearm.HandEuler, sidearmLumen.HandEuler);
        }

        [Test]
        public void SupportHeroes_CarryTheLobberInTheShippedRoster()
        {
            Assert.AreEqual("weapon.lobber", HeroLoadoutFactory.DefaultWeaponId("Support", 0));
            Assert.AreEqual("weapon.lobber", HeroLoadoutFactory.DefaultWeaponId("Support", 3));
            Assert.AreEqual("weapon.vk7_chatter", HeroLoadoutFactory.DefaultWeaponId("Tank", 0));
            Assert.AreEqual("weapon.pocket_storm", HeroLoadoutFactory.DefaultWeaponId("Assassin", 2));

            WeaponCatalogData weapons = ContentCatalog.LoadWeapons();
            WeaponEntryData lobber = weapons.Find("weapon.lobber");
            Assert.IsNotNull(lobber);
            Assert.AreEqual("Explosive", lobber.Category);
            Assert.AreEqual(60f, lobber.SplashDamage);
            Assert.AreEqual(3.5f, lobber.SplashRadius);
            var state = HeroLoadoutFactory.BuildWeapon(lobber);
            Assert.AreEqual("weapon.lobber", state.WeaponId);
            Assert.AreEqual(4, state.MagazineSize);
        }

        private static float BandMeanZ(Mesh mesh, bool atMinX)
        {
            Vector3[] verts = mesh.vertices;
            float minX = verts.Min(v => v.x);
            float maxX = verts.Max(v => v.x);
            float span = (maxX - minX) * 0.10f;
            Vector3[] band = atMinX
                ? verts.Where(v => v.x <= minX + span).ToArray()
                : verts.Where(v => v.x >= maxX - span).ToArray();
            return (float)band.Average(v => v.z);
        }
    }
}
