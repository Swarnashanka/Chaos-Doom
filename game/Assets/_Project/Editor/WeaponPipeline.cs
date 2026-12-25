#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChaosDoom.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Builds all twelve prototype primary weapons — VK-7 Chatter, Lobber,
    /// Pocket Storm, Double Trouble, Longlook, Naildriver, Whisper, Pulsebow,
    /// Ricochet, Needler, Arc Coil and Boomtube — into Standard-shaded Resource
    /// prefabs on the shared held-weapon stack.
    ///
    /// Source art:
    ///   - Art/Weapons/<Name>/<Name>.fbx (~50k tris, real-world length, muzzle
    ///     -X, palm at the origin; see ArtSource/scripts/weapon_export.py)
    ///   - Art/Weapons/<Name>/Textures (baked PBR maps: 1024 px for VK-7
    ///     Chatter and Lobber, 512 px for the other ten primaries; see
    ///     ArtSource/scripts/weapon_textures.py)
    ///
    /// Run headless:
    ///   Unity -batchmode -nographics -quit -projectPath game ^
    ///         -executeMethod ChaosDoom.Editor.WeaponPipeline.BuildWeapons
    /// Preview sheet (needs a graphics device, so no -nographics):
    ///   Unity -batchmode -quit -projectPath game ^
    ///         -executeMethod ChaosDoom.Editor.WeaponPipeline.RenderPreviewSheet
    /// </summary>
    public static class WeaponPipeline
    {
        public const string ArtRoot = "Assets/_Project/Art/Weapons";
        public const string ResourcesWeapons = "Assets/_Project/Resources/Weapons";

        private sealed class WeaponSpec
        {
            public string Folder = string.Empty;
            public string Name = string.Empty;
            public string Prefix = string.Empty;
            public string MaterialName = string.Empty;
            public string CatalogId = string.Empty;
            public int TextureSize = 512;

            public string ArtDir => ArtRoot + "/" + Folder;
            public string ModelPath => ArtDir + "/" + Name + ".fbx";
            public string TextureDir => ArtDir + "/Textures";
            public string MaterialDir => ArtDir + "/Materials";
            public string MaterialPath => MaterialDir + "/" + MaterialName + ".mat";
            public string PrefabPath => ResourcesWeapons + "/" + Name + ".prefab";
        }

        private static readonly WeaponSpec[] Specs =
        {
            new()
            {
                Folder = "VK7_Chatter",
                Name = "VK7_Chatter",
                Prefix = "T_VK7",
                MaterialName = "VK7_Armor",
                CatalogId = "weapon.vk7_chatter",
                TextureSize = 1024,
            },
            new()
            {
                Folder = "Lobber",
                Name = "Lobber",
                Prefix = "T_Lobber",
                MaterialName = "Lobber_Armor",
                CatalogId = "weapon.lobber",
                TextureSize = 1024,
            },
            new()
            {
                Folder = "Pocket_Storm",
                Name = "Pocket_Storm",
                Prefix = "T_PocketStorm",
                MaterialName = "PocketStorm_Armor",
                CatalogId = "weapon.pocket_storm",
            },
            new()
            {
                Folder = "Double_Trouble",
                Name = "Double_Trouble",
                Prefix = "T_DoubleTrouble",
                MaterialName = "DoubleTrouble_Armor",
                CatalogId = "weapon.double_trouble",
            },
            new()
            {
                Folder = "Longlook",
                Name = "Longlook",
                Prefix = "T_Longlook",
                MaterialName = "Longlook_Armor",
                CatalogId = "weapon.longlook",
            },
            new()
            {
                Folder = "Naildriver",
                Name = "Naildriver",
                Prefix = "T_Naildriver",
                MaterialName = "Naildriver_Armor",
                CatalogId = "weapon.naildriver",
            },
            new()
            {
                Folder = "Whisper",
                Name = "Whisper",
                Prefix = "T_Whisper",
                MaterialName = "Whisper_Armor",
                CatalogId = "weapon.whisper",
            },
            new()
            {
                Folder = "Pulsebow",
                Name = "Pulsebow",
                Prefix = "T_Pulsebow",
                MaterialName = "Pulsebow_Armor",
                CatalogId = "weapon.pulsebow",
            },
            new()
            {
                Folder = "Ricochet",
                Name = "Ricochet",
                Prefix = "T_Ricochet",
                MaterialName = "Ricochet_Armor",
                CatalogId = "weapon.ricochet",
            },
            new()
            {
                Folder = "Needler",
                Name = "Needler",
                Prefix = "T_Needler",
                MaterialName = "Needler_Armor",
                CatalogId = "weapon.needler",
            },
            new()
            {
                Folder = "Arc_Coil",
                Name = "Arc_Coil",
                Prefix = "T_ArcCoil",
                MaterialName = "ArcCoil_Armor",
                CatalogId = "weapon.arc_coil",
            },
            new()
            {
                Folder = "Boomtube",
                Name = "Boomtube",
                Prefix = "T_Boomtube",
                MaterialName = "Boomtube_Armor",
                CatalogId = "weapon.boomtube",
            },
        };

        // Legacy placeholder FBX that used to live under Resources/Weapons. The
        // new prefab takes over its Resources path, so the old FBX is removed.
        private const string LegacyVk7ResourcePath = ResourcesWeapons + "/VK7_Chatter.fbx";

        [MenuItem("Chaos Doom/Weapons/Rebuild All 12 Weapon Prefabs")]
        public static void BuildWeapons()
        {
            bool batch = Application.isBatchMode;
            int exitCode = 0;
            try
            {
                BuildAllInternal();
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

        private static void BuildAllInternal()
        {
            Directory.CreateDirectory(ResourcesWeapons);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LegacyVk7ResourcePath) is not null)
            {
                AssetDatabase.DeleteAsset(LegacyVk7ResourcePath);
                Debug.Log("[ChaosDoom.Weapon] removed legacy placeholder " + LegacyVk7ResourcePath);
            }

            foreach (WeaponSpec spec in Specs)
            {
                BuildOne(spec);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ChaosDoom.Weapon] BuildWeapons complete");
        }

        private static void BuildOne(WeaponSpec spec)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(spec.ModelPath) is null)
            {
                throw new InvalidOperationException($"Missing weapon model at {spec.ModelPath}");
            }

            ConfigureTextures(spec);
            Material material = BuildMaterial(spec);
            ConfigureModelImporter(spec, material);
            BuildPrefab(spec, material);
            Debug.Log($"[ChaosDoom.Weapon] built {spec.Name} ({spec.CatalogId}) -> {spec.PrefabPath}");
        }

        // ------------------------------------------------------------------
        // Textures + material
        // ------------------------------------------------------------------

        private static void ConfigureTextures(WeaponSpec spec)
        {
            ConfigureTexture(spec, spec.Prefix + "_BaseColor.jpg", TextureImporterType.Default, true, TextureImporterAlphaSource.None);
            ConfigureTexture(spec, spec.Prefix + "_Normal.png", TextureImporterType.NormalMap, false, TextureImporterAlphaSource.None);
            ConfigureTexture(spec, spec.Prefix + "_MetallicSmoothness.png", TextureImporterType.Default, false, TextureImporterAlphaSource.FromInput);
        }

        private static void ConfigureTexture(WeaponSpec spec, string fileName, TextureImporterType type, bool srgb, TextureImporterAlphaSource alpha)
        {
            string path = spec.TextureDir + "/" + fileName;
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            {
                throw new InvalidOperationException("Missing weapon texture: " + path);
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
            changed |= Assign(importer.maxTextureSize, spec.TextureSize, v => importer.maxTextureSize = v);
            changed |= Assign(importer.textureCompression, TextureImporterCompression.Compressed, v => importer.textureCompression = v);
            changed |= Assign(importer.npotScale, TextureImporterNPOTScale.None, v => importer.npotScale = v);

            if (changed) importer.SaveAndReimport();
            Debug.Log($"[ChaosDoom.Weapon] texture {spec.Name}/{fileName} type={type} srgb={srgb} alpha={alpha} updated={changed}");
        }

        private static bool Assign<T>(T current, T wanted, Action<T> setter)
        {
            if (current is not null && current.Equals(wanted)) return false;
            setter(wanted);
            return true;
        }

        private static Material BuildMaterial(WeaponSpec spec)
        {
            Directory.CreateDirectory(spec.MaterialDir);
            Shader shader = Shader.Find("Standard")
                            ?? Shader.Find("Legacy Shaders/Diffuse")
                            ?? throw new InvalidOperationException("No lit shader available for weapon materials.");

            Material? material = AssetDatabase.LoadAssetAtPath<Material>(spec.MaterialPath);
            if (material is null)
            {
                material = new Material(shader) { name = spec.MaterialName };
                AssetDatabase.CreateAsset(material, spec.MaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.TextureDir + "/" + spec.Prefix + "_BaseColor.jpg")
                                ?? throw new InvalidOperationException("Missing base colour map for " + spec.Name);
            Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.TextureDir + "/" + spec.Prefix + "_Normal.png")
                                  ?? throw new InvalidOperationException("Missing normal map for " + spec.Name);
            Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.TextureDir + "/" + spec.Prefix + "_MetallicSmoothness.png")
                             ?? throw new InvalidOperationException("Missing metallic/smoothness map for " + spec.Name);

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
            Debug.Log($"[ChaosDoom.Weapon] material {spec.MaterialPath} shader='{shader.name}'");
            return material;
        }

        // ------------------------------------------------------------------
        // Importer + prefab
        // ------------------------------------------------------------------

        private static void ConfigureModelImporter(WeaponSpec spec, Material material)
        {
            var importer = AssetImporter.GetAtPath(spec.ModelPath) as ModelImporter
                           ?? throw new InvalidOperationException($"No ModelImporter at {spec.ModelPath}");

            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.isReadable = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

            var identifier = new AssetImporter.SourceAssetIdentifier(typeof(Material), spec.MaterialName);
            try
            {
                importer.AddRemap(identifier, material);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ChaosDoom.Weapon] {spec.Name} AddRemap failed, prefab assigns material directly: " + exception.Message);
            }

            importer.SaveAndReimport();
        }

        private static void BuildPrefab(WeaponSpec spec, Material material)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(spec.ModelPath)
                               ?? throw new InvalidOperationException($"Weapon model missing at {spec.ModelPath}");

            var root = new GameObject(spec.Name);
            GameObject visual = UnityEngine.Object.Instantiate(model, root.transform);
            visual.name = "Model";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = material;
            }
            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds();
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            Debug.Log($"[ChaosDoom.Weapon] {spec.Name} bounds size={bounds.size.ToString("F3")} renderers={renderers.Length}");

            PrefabUtility.SaveAsPrefabAsset(root, spec.PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log($"[ChaosDoom.Weapon] prefab saved: {spec.PrefabPath}");
        }

        // ------------------------------------------------------------------
        // Preview sheet (editor-only verification render)
        // ------------------------------------------------------------------

        private const string ClipPistolIdle = "Pistol_Idle_Loop";

        [MenuItem("Chaos Doom/Weapons/Render Weapon Preview Sheet")]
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
            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "artifacts", "weapon-preview"));
            Directory.CreateDirectory(outputDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Preview Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 32f;
            camera.nearClipPlane = 0.02f;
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
            fillLight.intensity = 0.45f;
            fillLight.color = new Color(0.62f, 0.72f, 0.95f);
            fill.transform.rotation = Quaternion.Euler(28f, 140f, 0f);
            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.40f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            Shader lit = Shader.Find("Standard") ?? throw new InvalidOperationException("Standard shader missing");
            ground.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = new Color(0.13f, 0.14f, 0.18f) };

            Dictionary<string, AnimationClip> clips = LoadClips();
            AnimationClip aimClip = clips.TryGetValue(ClipPistolIdle, out AnimationClip? aim) && aim is not null
                ? aim
                : throw new InvalidOperationException("Missing Pistol_Idle_Loop clip");
            GameObject rookPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Characters/Rook_Rigged.prefab")
                                    ?? throw new InvalidOperationException("Missing Rook_Rigged prefab");
            GameObject humanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Characters/Human_Base.prefab")
                                     ?? throw new InvalidOperationException("Missing Human_Base prefab");

            (string Label, WeaponSpec Spec, bool Standalone, bool Rook)[] cells =
            {
                ("VK7_Standalone", Specs[0], true, false),
                ("Lobber_Standalone", Specs[1], true, false),
                ("PocketStorm_Standalone", Specs[2], true, false),
                ("DoubleTrouble_Standalone", Specs[3], true, false),
                ("Longlook_Standalone", Specs[4], true, false),
                ("Naildriver_Standalone", Specs[5], true, false),
                ("Whisper_Standalone", Specs[6], true, false),
                ("Pulsebow_Standalone", Specs[7], true, false),
                ("Ricochet_Standalone", Specs[8], true, false),
                ("Needler_Standalone", Specs[9], true, false),
                ("ArcCoil_Standalone", Specs[10], true, false),
                ("Boomtube_Standalone", Specs[11], true, false),
                ("Rook_VK7", Specs[0], false, true),
                ("Human_VK7", Specs[0], false, false),
                ("Rook_Lobber", Specs[1], false, true),
                ("Human_Lobber", Specs[1], false, false),
                ("Rook_PocketStorm", Specs[2], false, true),
                ("Human_DoubleTrouble", Specs[3], false, false),
                ("Human_Longlook", Specs[4], false, false),
                ("Rook_Naildriver", Specs[5], false, true),
                ("Rook_Whisper", Specs[6], false, true),
                ("Rook_Pulsebow", Specs[7], false, true),
                ("Human_Ricochet", Specs[8], false, false),
                ("Human_Needler", Specs[9], false, false),
                ("Rook_ArcCoil", Specs[10], false, true),
                ("Human_Boomtube", Specs[11], false, false),
            };

            int columns = 3;
            int rows = (cells.Length + columns - 1) / columns;
            var sheet = new Texture2D(cellW * columns, cellH * rows, TextureFormat.RGBA32, false);
            sheet.SetPixels(Enumerable.Repeat(new Color(0.06f, 0.07f, 0.09f, 1f), sheet.width * sheet.height).ToArray());

            var renderTexture = new RenderTexture(cellW, cellH, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = renderTexture;
            AnimationMode.StartAnimationMode();
            try
            {
                for (int i = 0; i < cells.Length; i++)
                {
                    (string label, WeaponSpec spec, bool standalone, bool rook) = cells[i];
                    GameObject? mountedCharacter = null;
                    GameObject? heldWeapon = null;
                    Transform? rightHand = null;

                    if (!standalone)
                    {
                        GameObject characterPrefab = rook ? rookPrefab : humanPrefab;
                        mountedCharacter = (GameObject)PrefabUtility.InstantiatePrefab(characterPrefab);
                        mountedCharacter.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        CombatantHuman human = mountedCharacter.GetComponent<CombatantHuman>();
                        Transform visual = mountedCharacter.transform.Find("Model") ?? mountedCharacter.transform;
                        Animator animator = visual.GetComponent<Animator>() ?? mountedCharacter.GetComponentInChildren<Animator>();

                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(visual.gameObject, aimClip, Mathf.Min(0.3f, Mathf.Max(0f, aimClip.length - 0.01f)));
                        AnimationMode.EndSampling();

                        rightHand = human.RightHand ?? FindBone(animator, "RightHand")
                                    ?? throw new InvalidOperationException(label + ": no RightHand bone");
                        WeaponGripProfile profile = WeaponGripProfiles.Resolve(
                            spec.CatalogId, rook ? HeroGripRig.Rook : HeroGripRig.Human);
                        GameObject weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath)
                                                  ?? throw new InvalidOperationException("Missing weapon prefab " + spec.PrefabPath);
                        heldWeapon = UnityEngine.Object.Instantiate(weaponPrefab, rightHand, false);
                        heldWeapon.name = "HeldWeapon";
                        heldWeapon.transform.localPosition = profile.HandPosition;
                        heldWeapon.transform.localRotation = Quaternion.Euler(profile.HandEuler);
                        heldWeapon.transform.localScale = profile.Scale;

                        Vector3 aimDir = -heldWeapon.transform.right;
                        float aimDot = Vector3.Dot(aimDir, mountedCharacter.transform.forward);
                        float upDot = Vector3.Dot(heldWeapon.transform.forward, mountedCharacter.transform.up);
                        if (aimDot < 0.9f || upDot < 0.9f)
                        {
                            Debug.LogWarning($"[ChaosDoom.Weapon] grip {label} aimDot={aimDot:0.00} upDot={upDot:0.00} - check WeaponGripProfiles");
                        }
                    }
                    else
                    {
                        GameObject weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath)
                                                  ?? throw new InvalidOperationException("Missing weapon prefab " + spec.PrefabPath);
                        heldWeapon = (GameObject)PrefabUtility.InstantiatePrefab(weaponPrefab);
                        heldWeapon.transform.SetPositionAndRotation(new Vector3(0f, 0.15f, 0f), Quaternion.Euler(0f, 20f, 0f));

                        Bounds b = ComputeRendererBounds(heldWeapon);
                        float distance = Mathf.Max(1.25f, Mathf.Max(b.size.x, b.size.y * 1.3f) * 2.4f);
                        cameraObject.transform.position = new Vector3(0.32f, 0.42f, distance);
                        cameraObject.transform.LookAt(new Vector3(0f, 0.08f, 0f));
                    }

                    if (!standalone)
                    {
                        var focus = new Vector3(0f, 0.95f, 0f);
                        float yaw = 32f * Mathf.Deg2Rad;
                        float distance = 1.8f * 1.95f;
                        cameraObject.transform.position = focus + new Vector3(Mathf.Sin(yaw) * distance, 0.25f, Mathf.Cos(yaw) * distance);
                        cameraObject.transform.LookAt(focus);
                    }

                    RenderCamera(camera, renderTexture);
                    RenderTexture.active = renderTexture;
                    var cell = new Texture2D(cellW, cellH, TextureFormat.RGBA32, false);
                    cell.ReadPixels(new Rect(0, 0, cellW, cellH), 0, 0);
                    cell.Apply(false);
                    int column = i % columns;
                    int row = rows - 1 - i / columns;
                    sheet.SetPixels(column * cellW, row * cellH, cellW, cellH, cell.GetPixels());
                    File.WriteAllBytes(Path.Combine(outputDir, $"cell_{i + 1}_{label}.png"), cell.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(cell);

                    if (standalone && heldWeapon is not null)
                    {
                        UnityEngine.Object.DestroyImmediate(heldWeapon);
                    }
                    if (mountedCharacter is not null)
                    {
                        // The mounted weapon is parented under the character and
                        // goes away with it.
                        UnityEngine.Object.DestroyImmediate(mountedCharacter);
                    }
                }
            }
            finally
            {
                AnimationMode.StopAnimationMode();
            }

            camera.targetTexture = null;
            RenderTexture.active = null;
            sheet.Apply(false);
            string sheetPath = Path.Combine(outputDir, "weapon_preview_sheet.png");
            File.WriteAllBytes(sheetPath, sheet.EncodeToPNG());
            Debug.Log($"[ChaosDoom.Weapon] preview sheet written: {sheetPath} ({sheet.width}x{sheet.height})");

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

        private static Bounds ComputeRendererBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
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
