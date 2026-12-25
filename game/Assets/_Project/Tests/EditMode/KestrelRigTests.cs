using System.Linq;
using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// The prototype Kestrel ships rigged to the shared Humanoid stack: a valid
    /// Unity humanoid avatar, the HumanAnimator controller, Standard PBR
    /// material, her own right-hand grip profile and a 1.8 m Resource prefab
    /// that MatchBootstrap swaps in for hero.kestrel.
    /// </summary>
    public sealed class KestrelRigTests
    {
        private const string ModelPath = "Assets/_Project/Art/Characters/Kestrel/Kestrel_Rigged.fbx";
        private const string MaterialPath = "Assets/_Project/Art/Characters/Kestrel/Materials/Kestrel_Armor.mat";

        private static readonly string[] RequiredHumanBones =
        {
            "Hips", "Spine", "Head",
            "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot",
        };

        [Test]
        public void RiggedModel_HasValidHumanoidAvatarWithRequiredBones()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            Assert.IsNotNull(importer, "Kestrel_Rigged.fbx importer missing");
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType);
            Assert.IsFalse(importer.importAnimation, "The rig should reuse the shared UAL clips, not embed its own.");

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
            Assert.IsNotNull(avatar, "Kestrel avatar missing");
            Assert.IsTrue(avatar.isValid, "Kestrel avatar is not valid");
            Assert.IsTrue(avatar.isHuman, "Kestrel avatar is not humanoid");

            HumanBone[] human = avatar.humanDescription.human;
            foreach (string required in RequiredHumanBones)
            {
                Assert.IsTrue(
                    human.Any(h => h.humanName == required && !string.IsNullOrEmpty(h.boneName)),
                    "Kestrel avatar is missing required bone " + required);
            }

            Assert.AreEqual("pelvis", human.First(h => h.humanName == "Hips").boneName);
            Assert.AreEqual("spine_01", human.First(h => h.humanName == "Spine").boneName);
            Assert.AreEqual("spine_02", human.First(h => h.humanName == "Chest").boneName);
            Assert.AreEqual("spine_03", human.First(h => h.humanName == "UpperChest").boneName);
            Assert.AreEqual("hand_l", human.First(h => h.humanName == "LeftHand").boneName);
            Assert.AreEqual("hand_r", human.First(h => h.humanName == "RightHand").boneName);
        }

        [Test]
        public void ArmorMaterial_UsesStandardShaderWithBakedPbrMaps()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(material, "Kestrel_Armor material missing");
            Assert.AreEqual("Standard", material.shader.name);
            Assert.IsNotNull(material.GetTexture("_MainTex"), "albedo map");
            Assert.IsNotNull(material.GetTexture("_BumpMap"), "normal map");
            Assert.IsTrue(material.IsKeywordEnabled("_NORMALMAP"), "normal keyword");
            Assert.IsNotNull(material.GetTexture("_MetallicGlossMap"), "metallic/smoothness map");
            Assert.IsTrue(material.IsKeywordEnabled("_METALLICGLOSSMAP"), "metallic keyword");

            var baseImporter = AssetImporter.GetAtPath("Assets/_Project/Art/Characters/Kestrel/Textures/T_Kestrel_BaseColor.jpg") as TextureImporter;
            var normalImporter = AssetImporter.GetAtPath("Assets/_Project/Art/Characters/Kestrel/Textures/T_Kestrel_Normal.png") as TextureImporter;
            var maskImporter = AssetImporter.GetAtPath("Assets/_Project/Art/Characters/Kestrel/Textures/T_Kestrel_MetallicSmoothness.png") as TextureImporter;
            Assert.IsNotNull(baseImporter);
            Assert.IsNotNull(normalImporter);
            Assert.IsNotNull(maskImporter);
            Assert.AreEqual(TextureImporterType.NormalMap, normalImporter.textureType);
            Assert.IsFalse(maskImporter.sRGBTexture, "Metallic/smoothness data must stay linear.");
            Assert.AreEqual(TextureImporterAlphaSource.FromInput, maskImporter.alphaSource);
        }

        [Test]
        public void Prefab_IsAHumanSizedHumanoidKestrelView()
        {
            GameObject prefab = Resources.Load<GameObject>("Characters/Kestrel_Rigged");
            Assert.IsNotNull(prefab, "Resources/Characters/Kestrel_Rigged prefab missing");

            CombatantHuman human = prefab.GetComponent<CombatantHuman>();
            Assert.IsNotNull(human, "Kestrel prefab needs CombatantHuman");
            Assert.IsNotNull(human.animator, "Kestrel prefab needs an Animator");
            Assert.IsNotNull(human.animator.avatar);
            Assert.IsTrue(human.animator.avatar.isValid && human.animator.avatar.isHuman, "Prefab avatar must be a valid humanoid");
            Assert.AreEqual("HumanAnimator", human.animator.runtimeAnimatorController.name);
            Assert.AreEqual("Weapons/VK7_Chatter", human.defaultWeaponResource);
            Assert.AreEqual(6.2f, human.referenceSpeed, 0.01f);
            Assert.AreEqual(HeroGripRig.Kestrel, human.gripRig, "Kestrel prefab must resolve her own grip profile.");
            Assert.AreEqual(WeaponGripProfiles.KestrelHandPosition, human.weaponHandPosition);
            Assert.AreEqual(WeaponGripProfiles.KestrelHandEuler, human.weaponHandEuler);
            Assert.Greater(human.weaponHandPosition.y, 0.05f, "Weapon should sit forward in the right palm, not at the wrist.");

            WeaponGripProfile profile = WeaponGripProfiles.Resolve("weapon.vk7_chatter", human.gripRig);
            Assert.AreEqual(WeaponGripProfiles.KestrelHandPosition, profile.HandPosition);
            Assert.AreEqual(WeaponGripProfiles.KestrelHandEuler, profile.HandEuler);
            Assert.AreNotEqual(WeaponGripProfiles.RookHandEuler, profile.HandEuler, "Kestrel has her own solved aim frame.");

            Transform model = prefab.transform.Find("Model");
            Assert.IsNotNull(model, "Kestrel prefab needs a Model child");
            SkinnedMeshRenderer smr = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(smr, "Kestrel model should be skinned");
            Assert.AreEqual("Kestrel_Armor", smr.sharedMaterial.name);
            Assert.GreaterOrEqual(smr.bones.Length, 22, "Kestrel should bind all deform bones plus the root.");

            Bounds bounds = new Bounds();
            bool first = true;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }

            Assert.AreEqual(1.8f, bounds.size.y, 0.05f, "Kestrel must match the 1.8 m simulation height.");
            Assert.Greater(bounds.size.x, 0.6f, "Kestrel rest-pose width");
            Assert.Less(bounds.size.x, 1.1f, "Kestrel rest-pose width");
            Assert.Greater(bounds.size.z, 0.3f, "Folded jet wings should give the model depth.");
        }
    }
}
