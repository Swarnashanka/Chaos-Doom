using System.Linq;
using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// The prototype Lumen ships rigged to the shared Humanoid stack: a valid
    /// Unity humanoid avatar, the HumanAnimator controller, Standard PBR
    /// material, her own right-hand grip profile and a 1.8 m Resource prefab
    /// that MatchBootstrap swaps in for hero.lumen.
    /// </summary>
    public sealed class LumenRigTests
    {
        private const string ModelPath = "Assets/_Project/Art/Characters/Lumen/Lumen_Rigged.fbx";
        private const string MaterialPath = "Assets/_Project/Art/Characters/Lumen/Materials/Lumen_Armor.mat";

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
            Assert.IsNotNull(importer, "Lumen_Rigged.fbx importer missing");
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType);
            Assert.IsFalse(importer.importAnimation, "The rig should reuse the shared UAL clips, not embed its own.");

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
            Assert.IsNotNull(avatar, "Lumen avatar missing");
            Assert.IsTrue(avatar.isValid, "Lumen avatar is not valid");
            Assert.IsTrue(avatar.isHuman, "Lumen avatar is not humanoid");

            HumanBone[] human = avatar.humanDescription.human;
            foreach (string required in RequiredHumanBones)
            {
                Assert.IsTrue(
                    human.Any(h => h.humanName == required && !string.IsNullOrEmpty(h.boneName)),
                    "Lumen avatar is missing required bone " + required);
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
            Assert.IsNotNull(material, "Lumen_Armor material missing");
            Assert.AreEqual("Standard", material.shader.name);
            Assert.IsNotNull(material.GetTexture("_MainTex"), "albedo map");
            Assert.IsNotNull(material.GetTexture("_BumpMap"), "normal map");
            Assert.IsTrue(material.IsKeywordEnabled("_NORMALMAP"), "normal keyword");
            Assert.IsNotNull(material.GetTexture("_MetallicGlossMap"), "metallic/smoothness map");
            Assert.IsTrue(material.IsKeywordEnabled("_METALLICGLOSSMAP"), "metallic keyword");

            var baseImporter = AssetImporter.GetAtPath("Assets/_Project/Art/Characters/Lumen/Textures/T_Lumen_BaseColor.jpg") as TextureImporter;
            var normalImporter = AssetImporter.GetAtPath("Assets/_Project/Art/Characters/Lumen/Textures/T_Lumen_Normal.png") as TextureImporter;
            var maskImporter = AssetImporter.GetAtPath("Assets/_Project/Art/Characters/Lumen/Textures/T_Lumen_MetallicSmoothness.png") as TextureImporter;
            Assert.IsNotNull(baseImporter);
            Assert.IsNotNull(normalImporter);
            Assert.IsNotNull(maskImporter);
            Assert.AreEqual(TextureImporterType.NormalMap, normalImporter.textureType);
            Assert.IsFalse(maskImporter.sRGBTexture, "Metallic/smoothness data must stay linear.");
            Assert.AreEqual(TextureImporterAlphaSource.FromInput, maskImporter.alphaSource);
        }

        [Test]
        public void Prefab_IsAHumanSizedHumanoidLumenView()
        {
            GameObject prefab = Resources.Load<GameObject>("Characters/Lumen_Rigged");
            Assert.IsNotNull(prefab, "Resources/Characters/Lumen_Rigged prefab missing");

            CombatantHuman human = prefab.GetComponent<CombatantHuman>();
            Assert.IsNotNull(human, "Lumen prefab needs CombatantHuman");
            Assert.IsNotNull(human.animator, "Lumen prefab needs an Animator");
            Assert.IsNotNull(human.animator.avatar);
            Assert.IsTrue(human.animator.avatar.isValid && human.animator.avatar.isHuman, "Prefab avatar must be a valid humanoid");
            Assert.AreEqual("HumanAnimator", human.animator.runtimeAnimatorController.name);
            Assert.AreEqual("Weapons/VK7_Chatter", human.defaultWeaponResource);
            Assert.AreEqual(6.2f, human.referenceSpeed, 0.01f);
            Assert.AreEqual(HeroGripRig.Lumen, human.gripRig, "Lumen prefab must resolve her own grip profile.");
            Assert.AreEqual(WeaponGripProfiles.LumenHandPosition, human.weaponHandPosition);
            Assert.AreEqual(WeaponGripProfiles.LumenHandEuler, human.weaponHandEuler);
            Assert.Greater(human.weaponHandPosition.y, 0.05f, "Weapon should sit forward in the right palm, not at the wrist.");

            WeaponGripProfile profile = WeaponGripProfiles.Resolve("weapon.vk7_chatter", human.gripRig);
            Assert.AreEqual(WeaponGripProfiles.LumenHandPosition, profile.HandPosition);
            Assert.AreEqual(WeaponGripProfiles.LumenHandEuler, profile.HandEuler);
            Assert.AreNotEqual(WeaponGripProfiles.WispHandEuler, profile.HandEuler, "Lumen has her own solved aim frame.");

            Transform model = prefab.transform.Find("Model");
            Assert.IsNotNull(model, "Lumen prefab needs a Model child");
            SkinnedMeshRenderer smr = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(smr, "Lumen model should be skinned");
            Assert.AreEqual("Lumen_Armor", smr.sharedMaterial.name);
            Assert.GreaterOrEqual(smr.bones.Length, 22, "Lumen should bind all deform bones plus the root.");

            Bounds bounds = new Bounds();
            bool first = true;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }

            Assert.AreEqual(1.8f, bounds.size.y, 0.05f, "Lumen must match the 1.8 m simulation height.");
            Assert.Greater(bounds.size.x, 0.6f, "Lumen rest-pose width");
            Assert.Less(bounds.size.x, 1.1f, "Lumen rest-pose width");
            Assert.Greater(bounds.size.z, 0.3f, "The lantern pack and coat tails should give the model depth.");
        }
    }
}
