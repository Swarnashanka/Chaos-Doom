using System.Linq;
using ChaosDoom.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ChaosDoom.Tests
{
    /// <summary>
    /// The prototype Rook ships rigged to the shared Humanoid stack: a valid
    /// Unity humanoid avatar, the HumanAnimator controller, Standard PBR
    /// material and a 1.8 m Resource prefab that MatchBootstrap swaps in for
    /// hero.rook.
    /// </summary>
    public sealed class RookRigTests
    {
        private const string ModelPath = "Assets/_Project/Art/Characters/Rook/Rook_Rigged.fbx";
        private const string MaterialPath = "Assets/_Project/Art/Characters/Rook/Materials/Rook_Armor.mat";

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
            Assert.IsNotNull(importer, "Rook_Rigged.fbx importer missing");
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType);
            Assert.IsFalse(importer.importAnimation, "The rig should reuse the shared UAL clips, not embed its own.");

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
            Assert.IsNotNull(avatar, "Rook avatar missing");
            Assert.IsTrue(avatar.isValid, "Rook avatar is not valid");
            Assert.IsTrue(avatar.isHuman, "Rook avatar is not humanoid");

            HumanBone[] human = avatar.humanDescription.human;
            foreach (string required in RequiredHumanBones)
            {
                Assert.IsTrue(
                    human.Any(h => h.humanName == required && !string.IsNullOrEmpty(h.boneName)),
                    "Rook avatar is missing required bone " + required);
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
            Assert.IsNotNull(material, "Rook_Armor material missing");
            Assert.AreEqual("Standard", material.shader.name);
            Assert.IsNotNull(material.GetTexture("_MainTex"), "albedo map");
            Assert.IsNotNull(material.GetTexture("_BumpMap"), "normal map");
            Assert.IsTrue(material.IsKeywordEnabled("_NORMALMAP"), "normal keyword");
            Assert.IsNotNull(material.GetTexture("_MetallicGlossMap"), "metallic/smoothness map");
            Assert.IsTrue(material.IsKeywordEnabled("_METALLICGLOSSMAP"), "metallic keyword");

            var baseImporter = AssetImporter.GetAtPath("Assets/_Project/Art/Characters/Rook/Textures/T_Rook_BaseColor.jpg") as TextureImporter;
            var normalImporter = AssetImporter.GetAtPath("Assets/_Project/Art/Characters/Rook/Textures/T_Rook_Normal.png") as TextureImporter;
            var maskImporter = AssetImporter.GetAtPath("Assets/_Project/Art/Characters/Rook/Textures/T_Rook_MetallicSmoothness.png") as TextureImporter;
            Assert.IsNotNull(baseImporter);
            Assert.IsNotNull(normalImporter);
            Assert.IsNotNull(maskImporter);
            Assert.AreEqual(TextureImporterType.NormalMap, normalImporter.textureType);
            Assert.IsFalse(maskImporter.sRGBTexture, "Metallic/smoothness data must stay linear.");
            Assert.AreEqual(TextureImporterAlphaSource.FromInput, maskImporter.alphaSource);
        }

        [Test]
        public void Prefab_IsAHumanSizedHumanoidRookView()
        {
            GameObject prefab = Resources.Load<GameObject>("Characters/Rook_Rigged");
            Assert.IsNotNull(prefab, "Resources/Characters/Rook_Rigged prefab missing");

            CombatantHuman human = prefab.GetComponent<CombatantHuman>();
            Assert.IsNotNull(human, "Rook prefab needs CombatantHuman");
            Assert.IsNotNull(human.animator, "Rook prefab needs an Animator");
            Assert.IsNotNull(human.animator.avatar);
            Assert.IsTrue(human.animator.avatar.isValid && human.animator.avatar.isHuman, "Prefab avatar must be a valid humanoid");
            Assert.AreEqual("HumanAnimator", human.animator.runtimeAnimatorController.name);
            Assert.AreEqual("Weapons/VK7_Chatter", human.defaultWeaponResource);
            Assert.AreEqual(6.2f, human.referenceSpeed, 0.01f);
            Assert.Greater(human.weaponHandPosition.y, 0.05f, "Weapon should sit forward in the right palm, not at the wrist.");

            Transform model = prefab.transform.Find("Model");
            Assert.IsNotNull(model, "Rook prefab needs a Model child");
            SkinnedMeshRenderer smr = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(smr, "Rook model should be skinned");
            Assert.AreEqual("Rook_Armor", smr.sharedMaterial.name);

            Bounds bounds = new Bounds();
            bool first = true;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }

            Assert.AreEqual(1.8f, bounds.size.y, 0.05f, "Rook must match the 1.8 m simulation height.");
            Assert.Greater(bounds.size.x, 0.9f, "Rook rest-pose width");
            Assert.Less(bounds.size.x, 1.4f, "Rook rest-pose width");
        }
    }
}
