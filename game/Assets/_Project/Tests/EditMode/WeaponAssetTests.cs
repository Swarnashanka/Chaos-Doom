using System.Collections.Generic;
using System.Linq;
using ChaosDoom.Core.Content;
using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// All twelve prototype primary weapons ship on the shared held-weapon
    /// stack: baked Standard PBR materials, 1024 px maps for VK-7 Chatter and
    /// Lobber (512 px for the other ten primaries), Resource prefabs with the
    /// muzzle at -X and the top rail at +Z, and a grip profile per rig. The M1
    /// Tap sidearm stays procedural.
    /// </summary>
    public sealed class WeaponAssetTests
    {
        private sealed class WeaponCase
        {
            public string ResourceName = string.Empty;
            public string CatalogId = string.Empty;
            public string Folder = string.Empty;
            public string MaterialName = string.Empty;
            public string MaterialPath = string.Empty;
            public string TexturePrefix = string.Empty;
            public int TextureSize = 512;
            public int Triangles = 50000;
            public float Length = 0f;
            public float Height = 0f;
            public bool Upright = true;
        }

        private static readonly WeaponCase[] Cases =
        {
            new()
            {
                ResourceName = "VK7_Chatter",
                CatalogId = "weapon.vk7_chatter",
                Folder = "VK7_Chatter",
                MaterialName = "VK7_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/VK7_Chatter/Materials/VK7_Armor.mat",
                TexturePrefix = "T_VK7",
                TextureSize = 1024,
                Triangles = 50000,
                Length = 0.82f,
                Height = 0.299f,
            },
            new()
            {
                ResourceName = "Lobber",
                CatalogId = "weapon.lobber",
                Folder = "Lobber",
                MaterialName = "Lobber_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Lobber/Materials/Lobber_Armor.mat",
                TexturePrefix = "T_Lobber",
                TextureSize = 1024,
                Triangles = 50000,
                Length = 0.36f,
                Height = 0.264f,
            },
            new()
            {
                ResourceName = "Pocket_Storm",
                CatalogId = "weapon.pocket_storm",
                Folder = "Pocket_Storm",
                MaterialName = "PocketStorm_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Pocket_Storm/Materials/PocketStorm_Armor.mat",
                TexturePrefix = "T_PocketStorm",
                Triangles = 50000,
                Length = 0.58f,
                Height = 0.189f,
            },
            new()
            {
                ResourceName = "Double_Trouble",
                CatalogId = "weapon.double_trouble",
                Folder = "Double_Trouble",
                MaterialName = "DoubleTrouble_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Double_Trouble/Materials/DoubleTrouble_Armor.mat",
                TexturePrefix = "T_DoubleTrouble",
                Triangles = 49532,
                Length = 0.72f,
                Height = 0.392f,
            },
            new()
            {
                ResourceName = "Longlook",
                CatalogId = "weapon.longlook",
                Folder = "Longlook",
                MaterialName = "Longlook_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Longlook/Materials/Longlook_Armor.mat",
                TexturePrefix = "T_Longlook",
                Triangles = 49880,
                Length = 1.12f,
                Height = 0.256f,
            },
            new()
            {
                ResourceName = "Naildriver",
                CatalogId = "weapon.naildriver",
                Folder = "Naildriver",
                MaterialName = "Naildriver_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Naildriver/Materials/Naildriver_Armor.mat",
                TexturePrefix = "T_Naildriver",
                Triangles = 50000,
                Length = 1.05f,
                Height = 0.371f,
            },
            new()
            {
                ResourceName = "Whisper",
                CatalogId = "weapon.whisper",
                Folder = "Whisper",
                MaterialName = "Whisper_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Whisper/Materials/Whisper_Armor.mat",
                TexturePrefix = "T_Whisper",
                Triangles = 50004,
                Length = 1.20f,
                Height = 0.251f,
            },
            new()
            {
                ResourceName = "Pulsebow",
                CatalogId = "weapon.pulsebow",
                Folder = "Pulsebow",
                MaterialName = "Pulsebow_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Pulsebow/Materials/Pulsebow_Armor.mat",
                TexturePrefix = "T_Pulsebow",
                Triangles = 50000,
                Length = 0.306f,
                Height = 0.920f,
                Upright = false,
            },
            new()
            {
                ResourceName = "Ricochet",
                CatalogId = "weapon.ricochet",
                Folder = "Ricochet",
                MaterialName = "Ricochet_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Ricochet/Materials/Ricochet_Armor.mat",
                TexturePrefix = "T_Ricochet",
                Triangles = 49874,
                Length = 0.48f,
                Height = 0.229f,
            },
            new()
            {
                ResourceName = "Needler",
                CatalogId = "weapon.needler",
                Folder = "Needler",
                MaterialName = "Needler_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Needler/Materials/Needler_Armor.mat",
                TexturePrefix = "T_Needler",
                Triangles = 49988,
                Length = 0.82f,
                Height = 0.232f,
            },
            new()
            {
                ResourceName = "Arc_Coil",
                CatalogId = "weapon.arc_coil",
                Folder = "Arc_Coil",
                MaterialName = "ArcCoil_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Arc_Coil/Materials/ArcCoil_Armor.mat",
                TexturePrefix = "T_ArcCoil",
                Triangles = 49874,
                Length = 1.00f,
                Height = 0.384f,
            },
            new()
            {
                ResourceName = "Boomtube",
                CatalogId = "weapon.boomtube",
                Folder = "Boomtube",
                MaterialName = "Boomtube_Armor",
                MaterialPath = "Assets/_Project/Art/Weapons/Boomtube/Materials/Boomtube_Armor.mat",
                TexturePrefix = "T_Boomtube",
                Triangles = 49874,
                Length = 1.05f,
                Height = 0.434f,
            },
        };

        [Test]
        public void Materials_UseStandardShaderWithBakedPbrMaps()
        {
            foreach (WeaponCase c in Cases)
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>(c.MaterialPath);
                Assert.IsNotNull(material, c.ResourceName + " material missing");
                Assert.AreEqual(c.MaterialName, material.name, c.ResourceName + " material name");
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
                Assert.AreEqual(c.TextureSize, baseImporter.maxTextureSize, c.ResourceName + " base colour budget");
                Assert.AreEqual(c.TextureSize, normalImporter.maxTextureSize, c.ResourceName + " normal budget");
                Assert.AreEqual(c.TextureSize, maskImporter.maxTextureSize, c.ResourceName + " mask budget");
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
                Assert.AreEqual(c.MaterialName, renderers[0].sharedMaterial.name, c.ResourceName + " armor material");

                MeshFilter filter = prefab.GetComponentInChildren<MeshFilter>(true);
                Assert.IsNotNull(filter, c.ResourceName + " mesh filter missing");
                Mesh mesh = filter.sharedMesh;
                Assert.IsNotNull(mesh, c.ResourceName + " mesh missing");
                Assert.AreEqual(c.Triangles, mesh.triangles.Length / 3, c.ResourceName + " keeps its prototype triangle count");

                Bounds bounds = mesh.bounds;
                Assert.AreEqual(c.Length, bounds.size.x, 0.01f, c.ResourceName + " overall length");
                Assert.AreEqual(c.Height, bounds.size.z, 0.01f, c.ResourceName + " height runs along +Z");
                Assert.Less(bounds.size.y, bounds.size.z + 0.02f, c.ResourceName + " thickness runs along Y");

                // The palm point is the prefab origin: the muzzle extends ahead
                // of it along -X and the stock/grip extends behind it along +X.
                Assert.Less(bounds.min.x, -0.1f, c.ResourceName + " muzzle extends past the palm along -X");
                Assert.Greater(bounds.max.x, 0.05f, c.ResourceName + " stock/beavertail extends behind the palm along +X");
                Assert.Greater(Mathf.Abs(bounds.center.z), 0.01f, c.ResourceName + " sits above the palm at +Z");

                if (c.Upright)
                {
                    // Guns are held level: length dominates, the barrel sticks
                    // further ahead of the grip than the stock behind it.
                    Assert.Greater(bounds.size.x, bounds.size.z, c.ResourceName + " is longer than it is tall");
                    Assert.Greater(-bounds.min.x, bounds.max.x, c.ResourceName + " barrel ahead of the palm is longer than the stock behind it");
                }
                else
                {
                    // The Pulsebow stands vertical: height dominates and the
                    // limbs reach forward of the grip with the string behind.
                    Assert.Greater(bounds.size.z, bounds.size.x * 2f, c.ResourceName + " bow stands taller than it is deep");
                    Assert.Greater(bounds.size.z, bounds.size.y * 5f, c.ResourceName + " bow is tall and thin");
                }
            }
        }

        [Test]
        public void CatalogWeapons_ResolveToTheirOwnPrefabAtUnitScale()
        {
            Assert.IsNull(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Weapons/VK7_Chatter.fbx"),
                "The old placeholder VK7_Chatter.fbx should be replaced by the prefab");

            var seen = new HashSet<string>();
            foreach (WeaponCase c in Cases)
            {
                WeaponGripProfile profile = WeaponGripProfiles.Resolve(c.CatalogId);
                Assert.AreEqual("Weapons/" + c.ResourceName, profile.ResourcePath, c.CatalogId + " uses its own prefab");
                Assert.IsTrue(seen.Add(profile.ResourcePath), c.CatalogId + " should not share a prefab with another weapon");
                Assert.IsFalse(string.IsNullOrEmpty(profile.ResourcePath), c.CatalogId + " needs a resource path");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(profile.ResourcePath),
                    $"{c.CatalogId} points at missing Resources/{profile.ResourcePath}");
                Assert.AreEqual(Vector3.one, profile.Scale, c.ResourceName + " is already real-world sized");
                Assert.IsFalse(profile.ProceduralSidearm, c.CatalogId + " ships an authored mesh");
                Assert.AreEqual(WeaponGripProfiles.HumanHandPosition, profile.HandPosition, c.ResourceName + " human grip position");
                Assert.AreEqual(WeaponGripProfiles.HumanHandEuler, profile.HandEuler, c.ResourceName + " human grip rotation");
            }

            Assert.AreEqual(Cases.Length, seen.Count, "Every catalog primary should resolve to a distinct prefab");
        }

        [Test]
        public void EveryWeaponAndRigGetsASolvedGrip()
        {
            foreach (WeaponCase c in Cases)
            {
                string expectedResource = "Weapons/" + c.ResourceName;
                (HeroGripRig Rig, Vector3 Position, Vector3 Euler)[] rigs =
                {
                    (HeroGripRig.Rook, WeaponGripProfiles.RookHandPosition, WeaponGripProfiles.RookHandEuler),
                    (HeroGripRig.Kestrel, WeaponGripProfiles.KestrelHandPosition, WeaponGripProfiles.KestrelHandEuler),
                    (HeroGripRig.Wisp, WeaponGripProfiles.WispHandPosition, WeaponGripProfiles.WispHandEuler),
                    (HeroGripRig.Lumen, WeaponGripProfiles.LumenHandPosition, WeaponGripProfiles.LumenHandEuler),
                };
                foreach ((HeroGripRig rig, Vector3 position, Vector3 euler) in rigs)
                {
                    WeaponGripProfile profile = WeaponGripProfiles.Resolve(c.CatalogId, rig);
                    Assert.AreEqual(expectedResource, profile.ResourcePath, $"{c.CatalogId} on {rig}");
                    Assert.AreEqual(Vector3.one, profile.Scale, $"{c.CatalogId} on {rig}");
                    Assert.AreEqual(position, profile.HandPosition, $"{c.CatalogId} on {rig}");
                    Assert.AreEqual(euler, profile.HandEuler, $"{c.CatalogId} on {rig}");
                }
            }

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
    }
}
