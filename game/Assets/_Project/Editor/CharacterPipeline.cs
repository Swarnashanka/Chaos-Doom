#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ChaosDoom.Runtime;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Builds the shared CC0 humanoid dummy ("Human_Base") that every combatant
    /// uses until hero-specific kits are ready. Source art:
    ///   - Quaternius Universal Base Characters (CC0)  -> body mesh + rig
    ///   - Quaternius Universal Animation Library (CC0) -> humanoid clips
    ///   - Chaos Doom VK7_Chatter                       -> held weapon
    ///
    /// The pipeline configures the humanoid importers, creates the masked
    /// upper-body AvatarMask and the AnimatorController, bakes the prefab into
    /// Resources/Characters and copies the weapon into Resources/Weapons.
    ///
    /// Run headless:
    ///   Unity -batchmode -nographics -quit -projectPath game ^
    ///         -executeMethod ChaosDoom.Editor.CharacterPipeline.BuildHuman
    /// Afterwards (+ optional pose sheet):
    ///   Unity -batchmode -quit -projectPath game ^
    ///         -executeMethod ChaosDoom.Editor.CharacterPipeline.RenderPreviewSheet
    /// </summary>
    public static class CharacterPipeline
    {
        public const string ArtCharacters = "Assets/_Project/Art/Characters/Human";
        public const string ModelPath = ArtCharacters + "/Human_Base.fbx";
        public const string AnimDir = "Assets/_Project/Art/Animations/UAL";
        public const string AnimPath = AnimDir + "/AnimationLibrary_Unity_Standard.fbx";

        public const string ResourcesDir = "Assets/_Project/Resources";
        public const string ResourcesCharacters = ResourcesDir + "/Characters";
        public const string ResourcesWeapons = ResourcesDir + "/Weapons";
        public const string ControllerPath = ResourcesCharacters + "/HumanAnimator.controller";
        public const string MaskPath = ResourcesCharacters + "/HumanUpperBody.mask";
        public const string PrefabPath = ResourcesCharacters + "/Human_Base.prefab";

        public const string WeaponSourcePath = "Assets/_Project/Art/Props/FBX/VK7_Chatter.fbx";
        public const string WeaponResourcePath = ResourcesWeapons + "/VK7_Chatter.fbx";
        public const string DefaultWeaponResource = "Weapons/VK7_Chatter";

        public const float TargetHeight = 1.8f;

        // Clip names as they appear after the "Rig|" take prefix.
        private const string ClipIdle = "Idle_Loop";
        private const string ClipWalk = "Walk_Loop";
        private const string ClipJog = "Jog_Fwd_Loop";
        private const string ClipSprint = "Sprint_Loop";
        private const string ClipJumpStart = "Jump_Start";
        private const string ClipJumpLoop = "Jump_Loop";
        private const string ClipJumpLand = "Jump_Land";
        private const string ClipPistolIdle = "Pistol_Idle_Loop";
        private const string ClipPistolShoot = "Pistol_Shoot";
        private const string ClipPistolReload = "Pistol_Reload";
        private const string ClipPunchJab = "Punch_Jab";
        private const string ClipPunchCross = "Punch_Cross";
        private const string ClipPunchFinisher = "Sword_Attack";

        // Animator parameter names (must match CombatantHuman).
        public const string ParamMoveSpeed = "MoveSpeed";
        public const string ParamAirborne = "Airborne";
        public const string ParamJet = "Jet";
        public const string ParamJump = "Jump";
        public const string ParamLand = "Land";
        public const string ParamReloading = "Reloading";
        public const string ParamShoot = "Shoot";
        public const string ParamShootSpeed = "ShootSpeed";
        public const string ParamReloadSpeed = "ReloadSpeed";
        public const string ParamMelee = "Melee";
        public const string ParamMeleeStep = "MeleeStep";
        public const string ParamMeleeSpeed = "MeleeSpeed";

        /// <summary>
        /// Right-hand grip solved against the Pistol_Idle_Loop aim pose: the
        /// gun's muzzle (model -X) points along the character's forward axis
        /// and its pistol grip sits at the hand bone origin. Tuned via the
        /// preview sheet.
        /// </summary>
        public static readonly Vector3 WeaponHandPosition = new(0.019f, 0.180f, 0.029f);
        public static readonly Vector3 WeaponHandEuler = new(354.3f, 272.3f, 12.9f);
        public static readonly Vector3 WeaponHandScale = Vector3.one;

        [MenuItem("Chaos Doom/Characters/Rebuild Human (import, rig, animator, prefab)")]
        public static void BuildHuman()
        {
            bool batch = Application.isBatchMode;
            int exitCode = 0;

            try
            {
                Directory.CreateDirectory(ResourcesCharacters);
                Directory.CreateDirectory(ResourcesWeapons);

                CopyWeapon();
                ConfigureTextureImporters();
                Material bodyMaterial = CreateCharacterMaterial("Human_Body", "T_Superhero_Male_BaseColor.png", "T_Superhero_Male_Normal.png", 0.38f, Color.white);
                Material eyeMaterial = CreateCharacterMaterial("Human_Eyes", "T_Eye_Brown.png", "T_Eye_Normal.png", 0.85f, Color.white);
                Material hairMaterial = CreateCharacterMaterial("Human_Hair", "T_Hair_1_BaseColor.png", "T_Hair_1_Normal.png", 0.4f, new Color(0.35f, 0.28f, 0.22f));
                _bodyMaterial = bodyMaterial;
                _eyeMaterial = eyeMaterial;
                _hairMaterial = hairMaterial;

                Avatar modelAvatar = ConfigureModelImporter(ModelPath);
                Avatar animAvatar = ConfigureAnimationImporter(AnimPath);
                Dictionary<string, AnimationClip> clips = LoadClips();
                Debug.Log($"[ChaosDoom.Character] clip count={clips.Count} names={string.Join(", ", clips.Keys.OrderBy(k => k, StringComparer.Ordinal))}");
                Debug.Log($"[ChaosDoom.Character] model avatar valid={modelAvatar.isValid} human={modelAvatar.isHuman} name={modelAvatar.name} | anim avatar valid={animAvatar.isValid} human={animAvatar.isHuman}");

                AvatarMask mask = BuildUpperBodyMask();
                AnimatorController controller = BuildController(clips, mask);
                BuildPrefab(modelAvatar, controller, clips);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[ChaosDoom.Character] BuildHuman complete");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                exitCode = 1;
            }
            finally
            {
                if (batch) EditorApplication.Exit(exitCode);
            }
        }

        // ------------------------------------------------------------------
        // Importers
        // ------------------------------------------------------------------

        private static Material? _bodyMaterial;
        private static Material? _eyeMaterial;
        private static Material? _hairMaterial;

        private static void ConfigureTextureImporters()
        {
            string[] normals =
            {
                "T_Superhero_Male_Normal.png",
                "T_Eye_Normal.png",
                "T_Hair_1_Normal.png"
            };

            foreach (string normal in normals)
            {
                string path = ArtCharacters + "/Textures/" + normal;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer is null) continue;
                if (importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.maxTextureSize = 2048;
                    importer.SaveAndReimport();
                }
            }
        }

        /// <summary>
        /// The project renders on the built-in pipeline (no SRP asset is
        /// assigned), and the imported art uses Unity's Standard shader.
        /// Note that Shader.Find("Universal Render Pipeline/Lit") still
        /// succeeds in the editor because the URP package is installed, but
        /// URP materials render magenta outside URP — so Standard comes first.
        /// </summary>
        private static Shader FindLitShader()
        {
            return Shader.Find("Standard")
                   ?? Shader.Find("Legacy Shaders/Diffuse")
                   ?? Shader.Find("Unlit/Texture")
                   ?? throw new InvalidOperationException("No lit shader available for character materials.");
        }

        private static Material CreateCharacterMaterial(
            string assetName, string baseMapFile, string? normalMapFile, float smoothness, Color tint)
        {
            string dir = ArtCharacters + "/Materials";
            Directory.CreateDirectory(dir);
            string path = dir + "/" + assetName + ".mat";

            Material? material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = FindLitShader();
            Debug.Log($"[ChaosDoom.Character] shader for {assetName} = '{shader.name}'");
            if (material is null)
            {
                material = new Material(shader) { name = assetName };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            Texture2D? baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtCharacters + "/Textures/" + baseMapFile);
            Texture2D? normalMap = normalMapFile is null
                ? null
                : AssetDatabase.LoadAssetAtPath<Texture2D>(ArtCharacters + "/Textures/" + normalMapFile);

            // Both Standard and fallback shaders share these property names.
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", baseMap);
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", baseMap);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);

            if (normalMap is not null)
            {
                if (material.HasProperty("_BumpMap"))
                {
                    material.SetTexture("_BumpMap", normalMap);
                    material.SetFloat("_BumpScale", 1f);
                }
                material.EnableKeyword("_NORMALMAP");
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ApplyCharacterMaterials(GameObject visual)
        {
            if (_bodyMaterial is null) return;

            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                string sourceName = renderer.sharedMaterial is not null ? renderer.sharedMaterial.name : string.Empty;
                Debug.Log($"[ChaosDoom.Character] material {renderer.name} <- '{sourceName}'");
                Material target = _bodyMaterial;
                if (sourceName.IndexOf("eye", StringComparison.OrdinalIgnoreCase) >= 0 && _eyeMaterial is not null)
                {
                    target = _eyeMaterial;
                }
                else if (sourceName.IndexOf("hair", StringComparison.OrdinalIgnoreCase) >= 0 && _hairMaterial is not null)
                {
                    target = _hairMaterial;
                }

                renderer.sharedMaterial = target;
            }
        }

        private static Avatar ConfigureModelImporter(string path)
        {
            EnsureAssetExists(path);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer is null) throw new InvalidOperationException($"No ModelImporter at {path}");

            importer.bakeAxisConversion = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.optimizeGameObjects = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.SaveAndReimport();

            return LoadAvatar(path);
        }

        private static Avatar ConfigureAnimationImporter(string path)
        {
            EnsureAssetExists(path);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer is null) throw new InvalidOperationException($"No ModelImporter at {path}");

            importer.bakeAxisConversion = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.optimizeGameObjects = false;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            importer.motionNodeName = "Rig/root";

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                ModelImporterClipAnimation clip = clips[i];
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) clip.name = name.Substring(bar + 1);

                bool loop = clip.name.EndsWith("_Loop", StringComparison.OrdinalIgnoreCase);
                if (clip.name == ClipJumpLoop) loop = true;
                clip.loopTime = loop;
                clip.loopPose = loop;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
                clip.heightFromFeet = false;
                clips[i] = clip;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            return LoadAvatar(path);
        }

        private static Avatar LoadAvatar(string path)
        {
            Avatar? avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (avatar is null) throw new InvalidOperationException($"No Avatar was created for {path}");
            if (!avatar.isValid || !avatar.isHuman)
            {
                Debug.LogWarning($"[ChaosDoom.Character] Avatar for {path} is not a valid humanoid (valid={avatar.isValid}, human={avatar.isHuman})");
            }

            return avatar;
        }

        private static Dictionary<string, AnimationClip> LoadClips()
        {
            var result = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath(AnimPath).OfType<AnimationClip>())
            {
                if (clip.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                result[name] = clip;
            }
            return result;
        }

        private static void CopyWeapon()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponSourcePath) is null)
            {
                throw new InvalidOperationException($"Weapon source missing at {WeaponSourcePath}");
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponResourcePath) is null)
            {
                AssetDatabase.CopyAsset(WeaponSourcePath, WeaponResourcePath);
                AssetDatabase.ImportAsset(WeaponResourcePath, ImportAssetOptions.ForceSynchronousImport);
                var importer = (ModelImporter)AssetImporter.GetAtPath(WeaponResourcePath);
                if (importer is not null)
                {
                    importer.importAnimation = false;
                    importer.importCameras = false;
                    importer.importLights = false;
                    importer.addCollider = false;
                    importer.SaveAndReimport();
                }
            }
        }

        // ------------------------------------------------------------------
        // Avatar mask + controller
        // ------------------------------------------------------------------

        private static AvatarMask BuildUpperBodyMask()
        {
            AssetDatabase.DeleteAsset(MaskPath);
            var mask = new AvatarMask { name = "HumanUpperBody" };

            // Only humanoid-spine and arm chains are driven by the combat
            // layer; legs, root and IK stay owned by locomotion.
            foreach (AvatarMaskBodyPart part in Enum.GetValues(typeof(AvatarMaskBodyPart)))
            {
                mask.SetHumanoidBodyPartActive(part, false);
            }

            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);

            AssetDatabase.CreateAsset(mask, MaskPath);
            return mask;
        }

        private static AnimatorController BuildController(Dictionary<string, AnimationClip> clips, AvatarMask mask)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            controller.AddParameter(ParamMoveSpeed, AnimatorControllerParameterType.Float);
            controller.AddParameter(ParamAirborne, AnimatorControllerParameterType.Bool);
            controller.AddParameter(ParamJet, AnimatorControllerParameterType.Bool);
            controller.AddParameter(ParamJump, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(ParamLand, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(ParamReloading, AnimatorControllerParameterType.Bool);
            controller.AddParameter(ParamShoot, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(ParamShootSpeed, AnimatorControllerParameterType.Float);
            controller.AddParameter(ParamReloadSpeed, AnimatorControllerParameterType.Float);
            controller.AddParameter(ParamMelee, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(ParamMeleeStep, AnimatorControllerParameterType.Int);
            controller.AddParameter(ParamMeleeSpeed, AnimatorControllerParameterType.Float);

            // ---- Layer 0: Locomotion -------------------------------------
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].name = "Locomotion";
            controller.layers = layers;

            AnimatorStateMachine locomotionMachine = controller.layers[0].stateMachine;
            AnimatorState locomotion = AddState(locomotionMachine, "Locomotion", new Vector3(300f, 0f, 0f));
            locomotion.motion = BuildLocomotionBlendTree(controller, clips);
            locomotion.writeDefaultValues = false;

            AnimatorState jumpStart = AddState(locomotionMachine, "JumpStart", new Vector3(600f, -110f, 0f));
            SetClip(jumpStart, clips, ClipJumpStart);

            AnimatorState air = AddState(locomotionMachine, "Air", new Vector3(600f, 10f, 0f));
            SetClip(air, clips, ClipJumpLoop);
            air.writeDefaultValues = false;

            AnimatorState land = AddState(locomotionMachine, "Land", new Vector3(600f, 130f, 0f));
            SetClip(land, clips, ClipJumpLand);
            land.writeDefaultValues = false;

            locomotionMachine.defaultState = locomotion;

            // Jump trigger wins over the generic airborne check, so a jump
            // plays its take-off before the looped air pose.
            AnimatorStateTransition toJumpStart = locomotion.AddTransition(jumpStart);
            toJumpStart.hasExitTime = false;
            toJumpStart.duration = 0.04f;
            toJumpStart.AddCondition(AnimatorConditionMode.If, 0f, ParamJump);

            AnimatorStateTransition toAir = locomotion.AddTransition(air);
            toAir.hasExitTime = false;
            toAir.duration = 0.10f;
            toAir.AddCondition(AnimatorConditionMode.If, 0f, ParamAirborne);

            AnimatorStateTransition jumpStartToAir = jumpStart.AddTransition(air);
            jumpStartToAir.hasExitTime = true;
            jumpStartToAir.exitTime = 0.78f;
            jumpStartToAir.duration = 0.08f;

            AnimatorStateTransition airToLand = air.AddTransition(land);
            airToLand.hasExitTime = false;
            airToLand.duration = 0.04f;
            airToLand.AddCondition(AnimatorConditionMode.If, 0f, ParamLand);

            AnimatorStateTransition airToLoco = air.AddTransition(locomotion);
            airToLoco.hasExitTime = false;
            airToLoco.duration = 0.14f;
            airToLoco.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamAirborne);

            AnimatorStateTransition landToLoco = land.AddTransition(locomotion);
            landToLoco.hasExitTime = true;
            landToLoco.exitTime = 0.72f;
            landToLoco.duration = 0.12f;

            // ---- Layer 1: UpperBody (masked) -----------------------------
            var upperStateMachine = new AnimatorStateMachine
            {
                name = "UpperBody",
                hideFlags = HideFlags.HideInHierarchy
            };
            AssetDatabase.AddObjectToAsset(upperStateMachine, controller);

            controller.AddLayer(new AnimatorControllerLayer
            {
                name = "UpperBody",
                defaultWeight = 1f,
                blendingMode = AnimatorLayerBlendingMode.Override,
                avatarMask = mask,
                stateMachine = upperStateMachine
            });

            AnimatorState aim = AddState(upperStateMachine, "Aim", new Vector3(300f, 0f, 0f));
            SetClip(aim, clips, ClipPistolIdle);
            aim.writeDefaultValues = false;

            AnimatorState shoot = AddState(upperStateMachine, "Shoot", new Vector3(560f, -90f, 0f));
            SetClip(shoot, clips, ClipPistolShoot);
            shoot.writeDefaultValues = false;
            shoot.speedParameterActive = true;
            shoot.speedParameter = ParamShootSpeed;

            AnimatorState reload = AddState(upperStateMachine, "Reload", new Vector3(560f, 100f, 0f));
            SetClip(reload, clips, ClipPistolReload);
            reload.writeDefaultValues = false;
            reload.speedParameterActive = true;
            reload.speedParameter = ParamReloadSpeed;

            upperStateMachine.defaultState = aim;

            // Rift Fist light combo: Jab (1), Cross (2), heavy finisher (3).
            // Melee transitions sit above Shoot/Reload so a punch wins while
            // the player is still holding the trigger.
            AnimatorState melee1 = AddState(upperStateMachine, "Melee1", new Vector3(820f, -140f, 0f));
            SetClip(melee1, clips, ClipPunchJab);
            AnimatorState melee2 = AddState(upperStateMachine, "Melee2", new Vector3(820f, 0f, 0f));
            SetClip(melee2, clips, ClipPunchCross);
            AnimatorState melee3 = AddState(upperStateMachine, "Melee3", new Vector3(820f, 140f, 0f));
            SetClip(melee3, clips, ClipPunchFinisher);

            AnimatorState[] meleeStates = { melee1, melee2, melee3 };
            for (int i = 0; i < meleeStates.Length; i++)
            {
                AnimatorState state = meleeStates[i];
                state.writeDefaultValues = false;
                state.speedParameterActive = true;
                state.speedParameter = ParamMeleeSpeed;

                AnimatorStateTransition anyToMelee = upperStateMachine.AddAnyStateTransition(state);
                anyToMelee.hasExitTime = false;
                anyToMelee.canTransitionToSelf = true;
                anyToMelee.duration = 0.04f;
                anyToMelee.AddCondition(AnimatorConditionMode.If, 0f, ParamMelee);
                anyToMelee.AddCondition(AnimatorConditionMode.Equals, i + 1f, ParamMeleeStep);

                AnimatorStateTransition meleeToAim = state.AddTransition(aim);
                meleeToAim.hasExitTime = true;
                meleeToAim.exitTime = 0.82f;
                meleeToAim.duration = 0.08f;
            }

            AnimatorStateTransition anyToShoot = upperStateMachine.AddAnyStateTransition(shoot);
            anyToShoot.hasExitTime = false;
            anyToShoot.canTransitionToSelf = true;
            anyToShoot.duration = 0.03f;
            anyToShoot.AddCondition(AnimatorConditionMode.If, 0f, ParamShoot);
            anyToShoot.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamReloading);

            AnimatorStateTransition shootToAim = shoot.AddTransition(aim);
            shootToAim.hasExitTime = true;
            shootToAim.exitTime = 0.85f;
            shootToAim.duration = 0.08f;

            AnimatorStateTransition anyToReload = upperStateMachine.AddAnyStateTransition(reload);
            anyToReload.hasExitTime = false;
            anyToReload.canTransitionToSelf = false;
            anyToReload.duration = 0.08f;
            anyToReload.AddCondition(AnimatorConditionMode.If, 0f, ParamReloading);

            AnimatorStateTransition reloadToAim = reload.AddTransition(aim);
            reloadToAim.hasExitTime = false;
            reloadToAim.duration = 0.14f;
            reloadToAim.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamReloading);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static BlendTree BuildLocomotionBlendTree(AnimatorController controller, Dictionary<string, AnimationClip> clips)
        {
            var tree = new BlendTree
            {
                name = "LocomotionBlend",
                blendType = BlendTreeType.Simple1D,
                blendParameter = ParamMoveSpeed,
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy
            };
            AssetDatabase.AddObjectToAsset(tree, controller);

            tree.AddChild(RequireClip(clips, ClipIdle), 0f);
            tree.AddChild(RequireClip(clips, ClipWalk), 0.25f);
            tree.AddChild(RequireClip(clips, ClipJog), 0.55f);
            tree.AddChild(RequireClip(clips, ClipSprint), 1.05f);
            return tree;
        }

        private static AnimatorState AddState(AnimatorStateMachine machine, string name, Vector3 position)
        {
            AnimatorState state = machine.AddState(name, position);
            state.writeDefaultValues = false;
            return state;
        }

        private static void SetClip(AnimatorState state, Dictionary<string, AnimationClip> clips, string clipName)
        {
            state.motion = RequireClip(clips, clipName);
        }

        private static AnimationClip RequireClip(Dictionary<string, AnimationClip> clips, string name)
        {
            if (!clips.TryGetValue(name, out AnimationClip? clip) || clip is null)
            {
                throw new InvalidOperationException(
                    $"Animation clip '{name}' was not found. Available: {string.Join(", ", clips.Keys.OrderBy(k => k, StringComparer.Ordinal))}");
            }
            return clip;
        }

        // ------------------------------------------------------------------
        // Prefab
        // ------------------------------------------------------------------

        private static void BuildPrefab(Avatar avatar, AnimatorController controller, Dictionary<string, AnimationClip> clips)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath)
                ?? throw new InvalidOperationException($"Model missing at {ModelPath}");

            var root = new GameObject("Human_Base");
            GameObject visual = UnityEngine.Object.Instantiate(model, root.transform);
            visual.name = "Model";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            ApplyCharacterMaterials(visual);

            // Measure the rest pose and scale to the simulation's 1.8 m body.
            Bounds bounds = ComputeRendererBounds(visual);
            float scale = bounds.size.y > 0.01f ? TargetHeight / bounds.size.y : 1f;
            visual.transform.localScale = Vector3.one * scale;
            Debug.Log($"[ChaosDoom.Character] model raw height={bounds.size.y:0.000} scale={scale:0.0000} scaledHeight={bounds.size.y * scale:0.000} renderers={visual.GetComponentsInChildren<Renderer>(true).Length}");

            Animator animator = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var human = root.AddComponent<CombatantHuman>();
            human.animator = animator;
            human.defaultWeaponResource = DefaultWeaponResource;
            human.weaponHandPosition = WeaponHandPosition;
            human.weaponHandEuler = WeaponHandEuler;
            human.weaponHandScale = WeaponHandScale;
            human.referenceSpeed = 6.2f;
            float shootClip = RequireClip(clips, ClipPistolShoot).length;
            float reloadClip = RequireClip(clips, ClipPistolReload).length;
            human.reloadClipSeconds = reloadClip;
            human.shootClipSeconds = shootClip;
            human.meleeJabClipSeconds = RequireClip(clips, ClipPunchJab).length;
            human.meleeCrossClipSeconds = RequireClip(clips, ClipPunchCross).length;
            human.meleeFinisherClipSeconds = RequireClip(clips, ClipPunchFinisher).length;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log($"[ChaosDoom.Character] prefab saved: {PrefabPath} (shootClip={shootClip:0.00}s reloadClip={reloadClip:0.00}s jab={human.meleeJabClipSeconds:0.00}s cross={human.meleeCrossClipSeconds:0.00}s finisher={human.meleeFinisherClipSeconds:0.00}s)");
        }

        private static Bounds ComputeRendererBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);

            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }

        private static void EnsureAssetExists(string assetPath)
        {
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) is null)
            {
                throw new InvalidOperationException($"Required asset is missing: {assetPath}");
            }
        }

        // ------------------------------------------------------------------
        // Preview sheet (editor-only verification render)
        // ------------------------------------------------------------------

        [MenuItem("Chaos Doom/Characters/Render Human Preview Sheet")]
        public static void RenderPreviewSheet()
        {
            bool batch = Application.isBatchMode;
            int exitCode = 0;
            try
            {
                RenderSheetInternal();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                exitCode = 1;
            }
            finally
            {
                if (batch) EditorApplication.Exit(exitCode);
            }
        }

        private static void RenderSheetInternal()
        {
            const int cellW = 360;
            const int cellH = 460;
            // Written under game/artifacts (gitignored) because this is a local
            // tuning aid. Not under game/Temp, which Unity clears on shutdown.
            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "artifacts", "character-preview"));
            Directory.CreateDirectory(outputDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Preview Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 32f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 50f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.11f, 0.14f, 1f);
            camera.allowHDR = false;

            var sun = new GameObject("Preview Sun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.95f, 0.88f);
            sun.transform.rotation = Quaternion.Euler(42f, -36f, 0f);
            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.40f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = new Vector3(0f, 0f, 0f);
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            Renderer groundRenderer = ground.GetComponent<Renderer>();
            groundRenderer.sharedMaterial = new Material(FindLitShader()) { color = new Color(0.13f, 0.14f, 0.18f) };

            GameObject? prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab is null) throw new InvalidOperationException($"Prefab missing at {PrefabPath}");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            CombatantHuman human = instance.GetComponent<CombatantHuman>();
            Transform visual = instance.transform.Find("Model") ?? instance.transform;
            if (visual is null) throw new InvalidOperationException("Preview prefab has no Model child.");
            Animator animator = visual.GetComponent<Animator>() ?? instance.GetComponentInChildren<Animator>();

            // Mount the weapon directly through the right-hand bone.
            Transform? rightHand = FindBone(animator, "RightHand");
            if (rightHand is null) throw new InvalidOperationException("Model has no RightHand humanoid bone.");
            if (rightHand is not null)
            {
                GameObject weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponResourcePath)!;
                if (weaponPrefab is null) weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponSourcePath)!;
                GameObject weapon = UnityEngine.Object.Instantiate(weaponPrefab, rightHand, false);
                weapon.name = "HeldWeapon";
                weapon.transform.localPosition = human.weaponHandPosition;
                weapon.transform.localRotation = Quaternion.Euler(human.weaponHandEuler);
                weapon.transform.localScale = human.weaponHandScale;
            }

            // Make sure materials render in the preview camera.
            Bounds scaled = ComputeRendererBounds(visual.gameObject);
            float height = Mathf.Max(1.4f, scaled.size.y);
            float distance = height * 1.95f;
            float yaw = 32f * Mathf.Deg2Rad;
            var focus = new Vector3(0f, 0.95f, 0f);
            cameraObject.transform.position = focus + new Vector3(Mathf.Sin(yaw) * distance, 0.25f, Mathf.Cos(yaw) * distance);
            cameraObject.transform.LookAt(focus);

            Dictionary<string, AnimationClip> clips = LoadClips();
            (string Label, string Clip, float Time)[] poses =
            {
                ("Idle", ClipIdle, 0.4f),
                ("Walk", ClipWalk, 0.25f),
                ("Jog", ClipJog, 0.2f),
                ("Sprint", ClipSprint, 0.15f),
                ("Jump", ClipJumpLoop, 0.25f),
                ("Aim", ClipPistolIdle, 0.3f),
                ("Shoot", ClipPistolShoot, 0.08f),
                ("Reload", ClipPistolReload, 0.5f),
                ("Jab", ClipPunchJab, 0.22f),
                ("Cross", ClipPunchCross, 0.25f),
                ("Finisher", ClipPunchFinisher, 0.30f),
            };

            int columns = 4;
            int rows = (poses.Length + columns - 1) / columns;
            var sheet = new Texture2D(cellW * columns, cellH * rows, TextureFormat.RGBA32, false);
            Color[] background = Enumerable.Repeat(new Color(0.06f, 0.07f, 0.09f, 1f), sheet.width * sheet.height).ToArray();
            sheet.SetPixels(background);

            var renderTexture = new RenderTexture(cellW, cellH, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = renderTexture;

            AnimationMode.StartAnimationMode();
            try
            {
                for (int i = 0; i < poses.Length; i++)
                {
                    (string label, string clipName, float time) = poses[i];
                    if (!clips.TryGetValue(clipName, out AnimationClip? clip) || clip is null)
                    {
                        Debug.LogWarning($"[ChaosDoom.Character] preview skip missing clip {clipName}");
                        continue;
                    }

                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(visual.gameObject, clip, Mathf.Min(time, Mathf.Max(0f, clip.length - 0.01f)));
                    AnimationMode.EndSampling();

                    RenderCamera(camera, renderTexture);
                    RenderTexture.active = renderTexture;
                    var cell = new Texture2D(cellW, cellH, TextureFormat.RGBA32, false);
                    cell.ReadPixels(new Rect(0, 0, cellW, cellH), 0, 0);
                    cell.Apply(false);
                    int column = i % columns;
                    int row = rows - 1 - i / columns; // top-left first
                    sheet.SetPixels(column * cellW, row * cellH, cellW, cellH, cell.GetPixels());
                    string cellPath = Path.Combine(outputDir, $"pose_{i + 1}_{label}.png");
                    File.WriteAllBytes(cellPath, cell.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(cell);
                }
            }
            finally
            {
                AnimationMode.StopAnimationMode();
            }

            camera.targetTexture = null;
            RenderTexture.active = null;

            sheet.Apply(false);
            string sheetPath = Path.Combine(outputDir, "human_preview_sheet.png");
            File.WriteAllBytes(sheetPath, sheet.EncodeToPNG());
            Debug.Log($"[ChaosDoom.Character] preview sheet written: {sheetPath} ({sheet.width}x{sheet.height})");

            UnityEngine.Object.DestroyImmediate(renderTexture);
            UnityEngine.Object.DestroyImmediate(sheet);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static void RenderCamera(Camera camera, RenderTexture target)
        {
            var request = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = target };
            if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera, request))
            {
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
                return;
            }

            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
        }

        private static Transform? FindBone(Animator animator, string humanBoneName)
        {
            Avatar? avatar = animator.avatar;
            if (avatar is null) return null;

            string? boneName = null;
            foreach (HumanBone bone in avatar.humanDescription.human)
            {
                if (string.Equals(bone.humanName, humanBoneName, StringComparison.OrdinalIgnoreCase))
                {
                    boneName = bone.boneName;
                    break;
                }
            }

            if (string.IsNullOrEmpty(boneName)) return null;
            Transform root = animator.transform;
            string leaf = boneName!;
            int slash = leaf.LastIndexOf('/');
            if (slash >= 0) leaf = leaf.Substring(slash + 1);
            return FindDeep(root, leaf);
        }

        private static Transform? FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform? found = FindDeep(parent.GetChild(i), name);
                if (found is not null) return found;
            }
            return null;
        }
    }
}
