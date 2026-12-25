#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChaosDoom.Runtime;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Builds the rigged prototype Kestrel hero ("Kestrel_Rigged") for the shared
    /// humanoid animation stack.
    ///
    /// Source art:
    ///   - Art/Characters/Kestrel/Kestrel_Rigged.fbx (Blender rig, 24 deform bones,
    ///     bone-heat weights, 1.8 m tall; see ArtSource/scripts/kestrel_rig.py)
    ///   - Art/Characters/Kestrel/Textures (baked from the prototype GLB's PBR
    ///     maps; see ArtSource/scripts/kestrel_textures.py)
    ///   - Resources/Characters/HumanAnimator.controller (same humanoid
    ///     controller and UAL clips as Human_Base)
    ///
    /// Run headless:
    ///   Unity -batchmode -nographics -quit -projectPath game ^
    ///         -executeMethod ChaosDoom.Editor.KestrelPipeline.BuildKestrel
    /// Preview sheet (needs a graphics device, so no -nographics):
    ///   Unity -batchmode -quit -projectPath game ^
    ///         -executeMethod ChaosDoom.Editor.KestrelPipeline.RenderPreviewSheet
    /// </summary>
    public static class KestrelPipeline
    {
        public const string ArtFolder = "Assets/_Project/Art/Characters/Kestrel";
        public const string ModelPath = ArtFolder + "/Kestrel_Rigged.fbx";
        public const string TextureDir = ArtFolder + "/Textures";
        public const string MaterialDir = ArtFolder + "/Materials";
        public const string MaterialPath = MaterialDir + "/Kestrel_Armor.mat";
        public const string PrefabPath = CharacterPipeline.ResourcesCharacters + "/Kestrel_Rigged.prefab";
        public const float TargetHeight = 1.8f;

        // Grip solved against the shared HumanAnimator controller's Pistol_Idle
        // aim pose. Tuned with the preview sheet so the VK-7's pistol grip sits
        // in Kestrel's right palm and the muzzle runs along the aim axis.
        public static readonly Vector3 WeaponHandPosition = WeaponGripProfiles.KestrelHandPosition;
        public static readonly Vector3 WeaponHandEuler = WeaponGripProfiles.KestrelHandEuler;
        public static readonly Vector3 WeaponHandScale = Vector3.one;

        [MenuItem("Chaos Doom/Characters/Rebuild Kestrel (import, material, prefab)")]
        public static void BuildKestrel()
        {
            bool batch = Application.isBatchMode;
            int exitCode = 0;
            try
            {
                BuildKestrelInternal();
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

        private static void BuildKestrelInternal()
        {
            if (AssetDatabase.LoadMainAssetAtPath(ModelPath) is null)
            {
                throw new InvalidOperationException($"Missing rigged Kestrel FBX at {ModelPath}");
            }

            ConfigureTextures();
            Material armor = BuildMaterial();
            Avatar avatar = ConfigureModelImporter(armor);
            LogAvatar(avatar);
            if (!avatar.isValid || !avatar.isHuman)
            {
                throw new InvalidOperationException(
                    $"Kestrel avatar is not a valid humanoid (valid={avatar.isValid}, human={avatar.isHuman}).");
            }

            BuildPrefab(avatar, armor);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ChaosDoom.Kestrel] BuildKestrel complete");
        }

        // ------------------------------------------------------------------
        // Textures + material
        // ------------------------------------------------------------------

        private static void ConfigureTextures()
        {
            ConfigureTexture("T_Kestrel_BaseColor.jpg", TextureImporterType.Default, true, TextureImporterAlphaSource.None);
            ConfigureTexture("T_Kestrel_Normal.png", TextureImporterType.NormalMap, false, TextureImporterAlphaSource.None);
            ConfigureTexture("T_Kestrel_MetallicSmoothness.png", TextureImporterType.Default, false, TextureImporterAlphaSource.FromInput);
        }

        private static void ConfigureTexture(string fileName, TextureImporterType type, bool srgb, TextureImporterAlphaSource alpha)
        {
            string path = TextureDir + "/" + fileName;
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            {
                throw new InvalidOperationException("Missing Kestrel texture: " + path);
            }

            bool changed = false;
            changed |= Assign(importer.textureType, type, v => importer.textureType = v);
            changed |= Assign(importer.sRGBTexture, srgb, v => importer.sRGBTexture = v);
            changed |= Assign(importer.alphaSource, alpha, v => importer.alphaSource = v);
            changed |= Assign(importer.alphaIsTransparency, false, v => importer.alphaIsTransparency = v);
            changed |= Assign(importer.mipmapEnabled, true, v => importer.mipmapEnabled = v);
            changed |= Assign(importer.isReadable, false, v => importer.isReadable = v);
            changed |= Assign(importer.wrapMode, TextureWrapMode.Repeat, v => importer.wrapMode = v);
            changed |= Assign(importer.filterMode, FilterMode.Trilinear, v => importer.filterMode = v);
            changed |= Assign(importer.anisoLevel, 4, v => importer.anisoLevel = v);
            changed |= Assign(importer.maxTextureSize, 2048, v => importer.maxTextureSize = v);
            changed |= Assign(importer.textureCompression, TextureImporterCompression.Compressed, v => importer.textureCompression = v);
            changed |= Assign(importer.npotScale, TextureImporterNPOTScale.None, v => importer.npotScale = v);

            if (changed) importer.SaveAndReimport();
            Debug.Log($"[ChaosDoom.Kestrel] texture {fileName} type={type} srgb={srgb} alpha={alpha} updated={changed}");
        }

        private static bool Assign<T>(T current, T wanted, Action<T> setter)
        {
            if (current is not null && current.Equals(wanted)) return false;
            setter(wanted);
            return true;
        }

        private static Material BuildMaterial()
        {
            Directory.CreateDirectory(MaterialDir);
            Shader shader = Shader.Find("Standard")
                            ?? Shader.Find("Legacy Shaders/Diffuse")
                            ?? throw new InvalidOperationException("No lit shader available for Kestrel material.");

            Material? material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material is null)
            {
                material = new Material(shader) { name = "Kestrel_Armor" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureDir + "/T_Kestrel_BaseColor.jpg")
                                ?? throw new InvalidOperationException("Missing T_Kestrel_BaseColor.jpg");
            Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureDir + "/T_Kestrel_Normal.png")
                                  ?? throw new InvalidOperationException("Missing T_Kestrel_Normal.png");
            Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureDir + "/T_Kestrel_MetallicSmoothness.png")
                             ?? throw new InvalidOperationException("Missing T_Kestrel_MetallicSmoothness.png");

            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", baseMap);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normalMap);
                material.SetFloat("_BumpScale", 1.15f);
            }
            material.EnableKeyword("_NORMALMAP");

            if (material.HasProperty("_MetallicGlossMap")) material.SetTexture("_MetallicGlossMap", mask);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 1f);
            if (material.HasProperty("_GlossMapScale")) material.SetFloat("_GlossMapScale", 1f);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 1f);
            if (material.HasProperty("_SmoothnessTextureChannel")) material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.EnableKeyword("_METALLICGLOSSMAP");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");

            EditorUtility.SetDirty(material);
            Debug.Log($"[ChaosDoom.Kestrel] material {MaterialPath} shader='{shader.name}' maps base+normal+metallicSmoothness");
            return material;
        }

        // ------------------------------------------------------------------
        // Importer + avatar
        // ------------------------------------------------------------------

        private static Avatar ConfigureModelImporter(Material armor)
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter
                           ?? throw new InvalidOperationException($"No ModelImporter at {ModelPath}");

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
            importer.isReadable = false;

            var identifier = new AssetImporter.SourceAssetIdentifier(typeof(Material), "Kestrel_Armor");
            try
            {
                importer.AddRemap(identifier, armor);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[ChaosDoom.Kestrel] AddRemap failed, prefab will assign material directly: " + exception.Message);
            }

            importer.SaveAndReimport();

            Avatar? avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
            if (avatar is null) throw new InvalidOperationException("No Avatar was created for " + ModelPath);
            return avatar;
        }

        private static void LogAvatar(Avatar avatar)
        {
            HumanDescription description = avatar.humanDescription;
            var mapped = description.human
                .Where(h => !string.IsNullOrEmpty(h.boneName))
                .Select(h => $"{h.humanName}<-{h.boneName}");
            Debug.Log($"[ChaosDoom.Kestrel] avatar valid={avatar.isValid} human={avatar.isHuman} bones={description.human.Length} skeleton={description.skeleton.Length}");
            Debug.Log("[ChaosDoom.Kestrel] mapping " + string.Join(", ", mapped));
            Debug.Log("[ChaosDoom.Kestrel] skeleton " + string.Join(", ", description.skeleton.Select(s => s.name)));
        }

        // ------------------------------------------------------------------
        // Prefab
        // ------------------------------------------------------------------

        private static void BuildPrefab(Avatar avatar, Material armor)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath)
                               ?? throw new InvalidOperationException($"Model missing at {ModelPath}");

            var root = new GameObject("Kestrel_Rigged");
            GameObject visual = UnityEngine.Object.Instantiate(model, root.transform);
            visual.name = "Model";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;

            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = armor;
            }

            Bounds bounds = ComputeRendererBounds(visual);
            float scale = bounds.size.y > 0.01f ? TargetHeight / bounds.size.y : 1f;
            visual.transform.localScale = Vector3.one * scale;
            Debug.Log($"[ChaosDoom.Kestrel] model raw height={bounds.size.y:0.000} width={bounds.size.x:0.000} depth={bounds.size.z:0.000} scale={scale:0.0000} scaledHeight={bounds.size.y * scale:0.000} renderers={visual.GetComponentsInChildren<Renderer>(true).Length}");

            Animator animator = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterPipeline.ControllerPath)
                                            ?? throw new InvalidOperationException("Missing HumanAnimator.controller");
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            GameObject templateObject = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipeline.PrefabPath)
                                        ?? throw new InvalidOperationException("Missing Human_Base prefab");
            CombatantHuman template = templateObject.GetComponent<CombatantHuman>()
                                      ?? throw new InvalidOperationException("Human_Base prefab has no CombatantHuman");

            var human = root.AddComponent<CombatantHuman>();
            human.animator = animator;
            human.defaultWeaponResource = CharacterPipeline.DefaultWeaponResource;
            human.weaponHandPosition = WeaponHandPosition;
            human.weaponHandEuler = WeaponHandEuler;
            human.weaponHandScale = WeaponHandScale;
            human.gripRig = HeroGripRig.Kestrel;
            human.referenceSpeed = template.referenceSpeed;
            human.speedDampSeconds = template.speedDampSeconds;
            human.reloadClipSeconds = template.reloadClipSeconds;
            human.shootClipSeconds = template.shootClipSeconds;
            human.meleeJabClipSeconds = template.meleeJabClipSeconds;
            human.meleeCrossClipSeconds = template.meleeCrossClipSeconds;
            human.meleeFinisherClipSeconds = template.meleeFinisherClipSeconds;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log($"[ChaosDoom.Kestrel] prefab saved: {PrefabPath}");
        }

        internal static Bounds ComputeRendererBounds(GameObject go)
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

        // ------------------------------------------------------------------
        // Preview sheet (editor-only verification render)
        // ------------------------------------------------------------------

        private const string ClipIdle = "Idle_Loop";
        private const string ClipWalk = "Walk_Loop";
        private const string ClipJog = "Jog_Fwd_Loop";
        private const string ClipSprint = "Sprint_Loop";
        private const string ClipJumpLoop = "Jump_Loop";
        private const string ClipPistolIdle = "Pistol_Idle_Loop";
        private const string ClipPistolShoot = "Pistol_Shoot";
        private const string ClipPistolReload = "Pistol_Reload";
        private const string ClipPunchJab = "Punch_Jab";
        private const string ClipPunchCross = "Punch_Cross";
        private const string ClipPunchFinisher = "Sword_Attack";

        [MenuItem("Chaos Doom/Characters/Render Kestrel Preview Sheet")]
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
            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "artifacts", "kestrel-preview"));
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
            var fill = new GameObject("Preview Fill");
            Light fillLight = fill.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.intensity = 0.35f;
            fillLight.color = new Color(0.62f, 0.72f, 0.95f);
            fill.transform.rotation = Quaternion.Euler(28f, 140f, 0f);
            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.40f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            Shader lit = Shader.Find("Standard") ?? throw new InvalidOperationException("Standard shader missing");
            ground.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = new Color(0.13f, 0.14f, 0.18f) };

            GameObject? prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab is null) throw new InvalidOperationException($"Prefab missing at {PrefabPath}");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            CombatantHuman human = instance.GetComponent<CombatantHuman>();
            Transform visual = instance.transform.Find("Model") ?? throw new InvalidOperationException("Kestrel prefab has no Model child.");
            Animator animator = visual.GetComponent<Animator>() ?? instance.GetComponentInChildren<Animator>();

            Transform? rightHand = human.RightHand ?? FindBone(animator, "RightHand");
            if (rightHand is null) throw new InvalidOperationException("Kestrel model has no RightHand humanoid bone.");

            GameObject weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipeline.WeaponResourcePath)!;
            if (weaponPrefab is null) weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipeline.WeaponSourcePath)!;
            GameObject weapon = UnityEngine.Object.Instantiate(weaponPrefab, rightHand, false);
            weapon.name = "HeldWeapon";
            weapon.transform.localPosition = human.weaponHandPosition;
            weapon.transform.localRotation = Quaternion.Euler(human.weaponHandEuler);
            weapon.transform.localScale = human.weaponHandScale;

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
                        Debug.LogWarning($"[ChaosDoom.Kestrel] preview skip missing clip {clipName}");
                        continue;
                    }

                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(visual.gameObject, clip, Mathf.Min(time, Mathf.Max(0f, clip.length - 0.01f)));
                    AnimationMode.EndSampling();

                    if (label == "Aim")
                    {
                        Quaternion alignedWorld = instance.transform.rotation * Quaternion.LookRotation(Vector3.up, Vector3.left);
                        Quaternion alignedLocal = Quaternion.Inverse(rightHand.rotation) * alignedWorld;
                        Vector3 aimDir = -weapon.transform.right;
                        Debug.Log($"[ChaosDoom.Kestrel] grip autoEuler={alignedLocal.eulerAngles.ToString("F2")} handPos={rightHand.position.ToString("F3")} handRot={rightHand.rotation.eulerAngles.ToString("F2")} dotFwd={Vector3.Dot(aimDir, instance.transform.forward):0.00} dotUp={Vector3.Dot(weapon.transform.forward, instance.transform.up):0.00}");
                    }

                    RenderCamera(camera, renderTexture);
                    RenderTexture.active = renderTexture;
                    var cell = new Texture2D(cellW, cellH, TextureFormat.RGBA32, false);
                    cell.ReadPixels(new Rect(0, 0, cellW, cellH), 0, 0);
                    cell.Apply(false);
                    int column = i % columns;
                    int row = rows - 1 - i / columns;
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
            string sheetPath = Path.Combine(outputDir, "kestrel_preview_sheet.png");
            File.WriteAllBytes(sheetPath, sheet.EncodeToPNG());
            Debug.Log($"[ChaosDoom.Kestrel] preview sheet written: {sheetPath} ({sheet.width}x{sheet.height})");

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

        private static Dictionary<string, AnimationClip> LoadClips()
        {
            var result = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath(CharacterPipeline.AnimPath).OfType<AnimationClip>())
            {
                if (clip.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                result[name] = clip;
            }
            return result;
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
            string leaf = boneName!;
            int slash = leaf.LastIndexOf('/');
            if (slash >= 0) leaf = leaf.Substring(slash + 1);
            return FindDeep(animator.transform, leaf);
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
