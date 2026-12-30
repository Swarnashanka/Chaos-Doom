using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Wires the generated Riftyard PBR textures
    /// (<c>Art/Maps/Riftyard/Textures</c>, produced by
    /// <c>ArtSource/maps/riftyard_textures.py</c>) into <c>Standard</c> materials
    /// under <c>Resources/Maps/Riftyard</c>.  <c>MatchBootstrap.RecolorMap</c>
    /// loads those materials at runtime and falls back to the flat blockout
    /// colours whenever an asset is missing, so the game still boots on a
    /// stripped build.
    ///
    /// Re-run after regenerating textures:
    ///   menu  Chaos Doom/Riftyard Art/Configure Textures and Materials
    ///   batch Unity.exe -batchmode -nographics -quit -projectPath game
    ///         -executeMethod ChaosDoom.Editor.RiftyardArtSetup.Configure
    /// </summary>
    public static class RiftyardArtSetup
    {
        private const string TextureDirectory = "Assets/_Project/Art/Maps/Riftyard/Textures";
        private const string MaterialDirectory = "Assets/_Project/Resources/Maps/Riftyard";
        private const string ModelDirectory = "Assets/_Project/Resources/Maps/Riftyard/Models";

        private readonly struct TextureSpec
        {
            public readonly string Name;
            public readonly int MaxSize;
            public readonly bool NormalMap;
            public readonly bool Mask;

            public TextureSpec(string name, int maxSize, bool normalMap = false, bool mask = false)
            {
                Name = name;
                MaxSize = maxSize;
                NormalMap = normalMap;
                Mask = mask;
            }
        }

        private static readonly TextureSpec[] TextureSpecs =
        {
            new TextureSpec("T_Deck_Albedo", 1024),
            new TextureSpec("T_Deck_Normal", 1024, normalMap: true),
            new TextureSpec("T_Deck_Mask", 1024, mask: true),
            new TextureSpec("T_DeckDark_Albedo", 1024),
            new TextureSpec("T_DeckDark_Normal", 1024, normalMap: true),
            new TextureSpec("T_DeckDark_Mask", 1024, mask: true),
            new TextureSpec("T_Steel_Albedo", 1024),
            new TextureSpec("T_Steel_Normal", 1024, normalMap: true),
            new TextureSpec("T_Steel_Mask", 1024, mask: true),
            new TextureSpec("T_Rust_Albedo", 512),
            new TextureSpec("T_Rust_Normal", 512, normalMap: true),
            new TextureSpec("T_Rust_Mask", 512, mask: true),
            new TextureSpec("T_Crane_Albedo", 512),
            new TextureSpec("T_Crane_Normal", 512, normalMap: true),
            new TextureSpec("T_Crane_Mask", 512, mask: true),
            new TextureSpec("T_Hazard_Albedo", 512),
            new TextureSpec("T_Hazard_Normal", 512, normalMap: true),
            new TextureSpec("T_Hazard_Mask", 512, mask: true),
            new TextureSpec("T_ContainerOrange_Albedo", 1024),
            new TextureSpec("T_ContainerRed_Albedo", 1024),
            new TextureSpec("T_ContainerTeal_Albedo", 1024),
            new TextureSpec("T_ContainerYellow_Albedo", 1024),
            new TextureSpec("T_Container_Normal", 1024, normalMap: true),
            new TextureSpec("T_Container_Mask", 1024, mask: true),
            new TextureSpec("T_Rift_Albedo", 512),
            new TextureSpec("T_Rift_Emission", 512),
            new TextureSpec("T_Water_Albedo", 512),
            new TextureSpec("T_Water_Normal", 512, normalMap: true),
        };

        /// <summary>
        /// Optimized FBX props exported from the user's Riftyard New/Old GLBs
        /// (Resources/Maps/Riftyard/Models/&lt;Name&gt;.fbx). Each gets a baked
        /// M_Model_&lt;Name&gt; Standard material using its extracted PBR textures.
        /// </summary>
        private static readonly string[] ModelNames =
        {
            "TramStation", "ContainerStack", "LoadingCrane", "MagneticCrane", "CatwalkBridge",
            "FreightDock", "GuardTower", "Checkpoint", "ControlTower", "Scrapyard", "Warehouse",
            "Workshop", "PowerStation", "Compactor", "RiftCrystal", "ArmoredContainer",
            "StraightCatwalk", "ElevatedCatwalk", "MaintPlatform", "GiantMagnetCrane",
            "IndustrialRamp", "MetalPlatform",
        };

        [MenuItem("Chaos Doom/Riftyard Art/Configure Textures and Materials")]
        public static void Configure()
        {
            ConfigureTextures();
            ConfigureModelImport();
            BuildMaterials();
            ConfigureStripping();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Chaos Doom] Riftyard art configured (textures, materials, skybox, fog variants).");
        }

        /// <summary>
        /// The prop collision baker rasterizes the imported model meshes into
        /// the world grid at runtime, so their vertex data must be readable in
        /// player builds (the meshes are tiny: 88k tris total).
        /// </summary>
        private static void ConfigureModelImport()
        {
            int updated = 0;
            foreach (string model in ModelNames)
            {
                string path = ModelDirectory + "/" + model + ".fbx";
                if (AssetImporter.GetAtPath(path) is not ModelImporter importer)
                {
                    Debug.LogWarning("[Chaos Doom] Missing Riftyard model: " + path);
                    continue;
                }
                if (Assign(importer.isReadable, true, v => importer.isReadable = v))
                {
                    importer.SaveAndReimport();
                    updated++;
                }
            }
            // The blockout FBX also stays readable so runtime grid construction
            // can extract exact convex hulls for octagonal solids and yawed
            // diagonal rails instead of falling back to oversized AABBs.
            const string blockoutPath = "Assets/_Project/Resources/Riftyard_Blockout.fbx";
            if (AssetImporter.GetAtPath(blockoutPath) is ModelImporter blockoutImporter)
            {
                if (Assign(blockoutImporter.isReadable, true, v => blockoutImporter.isReadable = v))
                {
                    blockoutImporter.SaveAndReimport();
                    updated++;
                }
            }
            Debug.Log($"[Chaos Doom] Riftyard model importers updated: {updated}");
        }

        // ------------------------------------------------------------------
        // Textures
        // ------------------------------------------------------------------

        private static void ConfigureTextures()
        {
            int updated = 0;
            int total = TextureSpecs.Length + ModelNames.Length * 3;
            foreach (TextureSpec spec in EnumerateTextureSpecs())
            {
                string path = ResolveTexturePath(spec.Name, out bool found);
                if (!found || AssetImporter.GetAtPath(path) is not TextureImporter importer)
                {
                    Debug.LogWarning("[Chaos Doom] Missing Riftyard texture: " + spec.Name);
                    continue;
                }

                bool changed = false;
                TextureImporterType type = spec.NormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
                changed |= Assign(importer.textureType, type, v => importer.textureType = v);

                bool srgb = !spec.NormalMap && !spec.Mask;
                changed |= Assign(importer.sRGBTexture, srgb, v => importer.sRGBTexture = v);

                TextureImporterAlphaSource alpha = spec.Mask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                changed |= Assign(importer.alphaSource, alpha, v => importer.alphaSource = v);
                changed |= Assign(importer.alphaIsTransparency, false, v => importer.alphaIsTransparency = v);

                changed |= Assign(importer.mipmapEnabled, true, v => importer.mipmapEnabled = v);
                changed |= Assign(importer.isReadable, false, v => importer.isReadable = v);
                changed |= Assign(importer.wrapMode, TextureWrapMode.Repeat, v => importer.wrapMode = v);
                changed |= Assign(importer.filterMode, FilterMode.Trilinear, v => importer.filterMode = v);
                changed |= Assign(importer.anisoLevel, spec.Mask ? 2 : 4, v => importer.anisoLevel = v);
                changed |= Assign(importer.maxTextureSize, spec.MaxSize, v => importer.maxTextureSize = v);
                changed |= Assign(importer.textureCompression, TextureImporterCompression.Compressed, v => importer.textureCompression = v);
                changed |= Assign(importer.npotScale, TextureImporterNPOTScale.None, v => importer.npotScale = v);

                if (changed)
                {
                    importer.SaveAndReimport();
                    updated++;
                }
            }
            Debug.Log($"[Chaos Doom] Riftyard textures checked: {total}, importers updated: {updated}");
        }

        private static System.Collections.Generic.IEnumerable<TextureSpec> EnumerateTextureSpecs()
        {
            foreach (TextureSpec spec in TextureSpecs) yield return spec;
            foreach (string model in ModelNames)
            {
                yield return new TextureSpec("T_Model_" + model + "_Albedo", 1024);
                yield return new TextureSpec("T_Model_" + model + "_Normal", 512, normalMap: true);
                yield return new TextureSpec("T_Model_" + model + "_Mask", 512, mask: true);
            }
        }

        private static string ResolveTexturePath(string name, out bool found)
        {
            string jpg = TextureDirectory + "/" + name + ".jpg";
            if (File.Exists(jpg))
            {
                found = true;
                return jpg;
            }
            string png = TextureDirectory + "/" + name + ".png";
            if (File.Exists(png))
            {
                found = true;
                return png;
            }
            found = false;
            return png;
        }

        private static bool Assign<T>(T current, T wanted, Action<T> setter)
        {
            if (current is not null && current.Equals(wanted)) return false;
            setter(wanted);
            return true;
        }

        // ------------------------------------------------------------------
        // Materials
        // ------------------------------------------------------------------

        private static void BuildMaterials()
        {
            Directory.CreateDirectory(MaterialDirectory);
            Color white = Color.white;

            CreateMaterial("M_Deck", m => ConfigureLit(
                m, white, "T_Deck_Albedo", "T_Deck_Normal", 1.15f, "T_Deck_Mask", 1.0f, 0.9f,
                Color.black, null, 0.05f, 0.25f));
            CreateMaterial("M_DeckDark", m => ConfigureLit(
                m, white, "T_DeckDark_Albedo", "T_DeckDark_Normal", 1.15f, "T_DeckDark_Mask", 1.0f, 1.0f,
                Color.black, null, 0.05f, 0.30f));
            CreateMaterial("M_Steel", m => ConfigureLit(
                m, white, "T_Steel_Albedo", "T_Steel_Normal", 1.1f, "T_Steel_Mask", 0.95f, 0.85f,
                Color.black, null, 0.3f, 0.45f));
            CreateMaterial("M_Rust", m => ConfigureLit(
                m, white, "T_Rust_Albedo", "T_Rust_Normal", 1.15f, "T_Rust_Mask", 0.9f, 0.9f,
                Color.black, null, 0.15f, 0.25f));
            CreateMaterial("M_ContainerOrange", m => ConfigureLit(
                m, white, "T_ContainerOrange_Albedo", "T_Container_Normal", 1.15f, "T_Container_Mask",
                1.0f, 0.9f, Color.black, null, 0.3f, 0.38f));
            CreateMaterial("M_ContainerRed", m => ConfigureLit(
                m, white, "T_ContainerRed_Albedo", "T_Container_Normal", 1.15f, "T_Container_Mask",
                1.0f, 0.9f, Color.black, null, 0.3f, 0.38f));
            CreateMaterial("M_ContainerTeal", m => ConfigureLit(
                m, white, "T_ContainerTeal_Albedo", "T_Container_Normal", 1.15f, "T_Container_Mask",
                1.0f, 0.9f, Color.black, null, 0.3f, 0.38f));
            CreateMaterial("M_ContainerYellow", m => ConfigureLit(
                m, white, "T_ContainerYellow_Albedo", "T_Container_Normal", 1.15f, "T_Container_Mask",
                1.0f, 0.9f, Color.black, null, 0.3f, 0.38f));
            CreateMaterial("M_CraneYellow", m => ConfigureLit(
                m, white, "T_Crane_Albedo", "T_Crane_Normal", 1.0f, "T_Crane_Mask", 0.9f, 0.85f,
                Color.black, null, 0.22f, 0.44f));
            CreateMaterial("M_Hazard", m => ConfigureLit(
                m, white, "T_Hazard_Albedo", "T_Hazard_Normal", 1.0f, "T_Hazard_Mask", 1.0f, 0.9f,
                new Color(0.95f, 0.42f, 0.10f) * 0.20f, "T_Hazard_Albedo", 0.16f, 0.44f));
            CreateMaterial("M_RiftCyan", m => ConfigureLit(
                m, white, "T_Rift_Albedo", null, 1f, null, 1f, 0f,
                new Color(0.40f, 0.86f, 1.0f) * 2.0f, "T_Rift_Emission", 0.15f, 0.55f));
            CreateMaterial("M_PitRed", m => ConfigureLit(
                m, new Color(1.0f, 0.44f, 0.26f), "T_Rift_Albedo", null, 1f, null, 1f, 0f,
                new Color(1.0f, 0.24f, 0.06f) * 2.8f, "T_Rift_Emission", 0.15f, 0.5f));
            CreateMaterial("M_VoidWater", m => ConfigureLit(
                m, white, "T_Water_Albedo", "T_Water_Normal", 0.95f, null, 1f, 0f,
                Color.black, null, 0.02f, 0.92f));
            CreateMaterial("M_Label", m => ConfigureLit(
                m, new Color(0.90f, 0.94f, 0.97f), null, null, 1f, null, 1f, 0f,
                Color.black, null, 0.05f, 0.40f));

            foreach (string model in ModelNames)
            {
                string shortName = model;
                CreateMaterial("M_Model_" + shortName, m => ConfigureLit(
                    m, white,
                    "T_Model_" + shortName + "_Albedo",
                    "T_Model_" + shortName + "_Normal", 1.0f,
                    "T_Model_" + shortName + "_Mask", 1.0f, 0.75f,
                    Color.black, null, 0.25f, 0.45f));
            }

            CreateSkyMaterial();
        }

        private static void ConfigureLit(
            Material m,
            Color color,
            string albedo,
            string normal,
            float normalScale,
            string mask,
            float smoothnessScale,
            float occlusionStrength,
            Color emission,
            string emissionMap,
            float metallic,
            float smoothness)
        {
            m.SetColor("_Color", color);

            Texture2D albedoTex = LoadTexture(albedo);
            if (albedoTex is not null) m.SetTexture("_MainTex", albedoTex);

            Texture2D normalTex = LoadTexture(normal);
            if (normalTex is not null)
            {
                m.SetTexture("_BumpMap", normalTex);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
            }

            Texture2D maskTex = LoadTexture(mask);
            if (maskTex is not null)
            {
                // Mask channels: R metallic, G ambient occlusion, A smoothness.
                m.SetTexture("_MetallicGlossMap", maskTex);
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_Glossiness", 1f);
                m.SetFloat("_GlossMapScale", smoothnessScale);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetTexture("_OcclusionMap", maskTex);
                m.SetFloat("_OcclusionStrength", occlusionStrength);
            }
            else
            {
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Glossiness", smoothness);
            }

            Texture2D emissionTex = LoadTexture(emissionMap);
            if (emissionTex is not null || emission.maxColorComponent > 0f)
            {
                if (emissionTex is not null) m.SetTexture("_EmissionMap", emissionTex);
                m.SetColor("_EmissionColor", emission);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
        }

        private static void CreateSkyMaterial()
        {
            Shader sky = Shader.Find("ChaosDoom/Riftyard Sky");
            if (sky is null)
            {
                sky = AssetDatabase.LoadAssetAtPath<Shader>(
                    "Assets/_Project/Art/Maps/Riftyard/Shaders/RiftyardSky.shader");
            }
            if (sky is null)
            {
                Debug.LogWarning("[Chaos Doom] ChaosDoom/Riftyard Sky shader not available; skipping skybox material.");
                return;
            }

            CreateMaterial("M_Sky", m =>
            {
                m.shader = sky;
                m.SetColor("_Zenith", new Color(0.022f, 0.035f, 0.070f, 1f));
                m.SetColor("_Mid", new Color(0.065f, 0.095f, 0.155f, 1f));
                m.SetColor("_Horizon", new Color(0.145f, 0.185f, 0.245f, 1f));
                m.SetColor("_Glow", new Color(0.22f, 0.62f, 0.78f, 1f));
                m.SetFloat("_GlowStrength", 0.52f);
                m.SetColor("_Ground", new Color(0.024f, 0.036f, 0.055f, 1f));
                m.SetColor("_SunColor", new Color(0.95f, 0.82f, 0.68f, 1f));
                m.SetFloat("_SunSize", 0.0010f);
                m.SetVector("_SunDir", ChaosDoom.Runtime.RiftyardArt.SunToward);
                m.SetColor("_CloudColor", new Color(0.105f, 0.135f, 0.185f, 1f));
                m.SetFloat("_CloudStrength", 0.68f);
                m.SetColor("_VortexColor", new Color(0.24f, 0.84f, 1.0f, 1f));
                m.SetVector("_VortexDir", ChaosDoom.Runtime.RiftyardArt.RiftVortexToward);
                m.SetFloat("_VortexSize", 0.36f);
                m.SetFloat("_VortexStrength", 1.45f);
            });
        }

        private static Texture2D LoadTexture(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string path = ResolveTexturePath(name, out bool found);
            Texture2D tex = found ? AssetDatabase.LoadAssetAtPath<Texture2D>(path) : null;
            if (tex is null) Debug.LogWarning("[Chaos Doom] Missing Riftyard texture: " + name);
            return tex;
        }

        private static Material CreateMaterial(string name, Action<Material> configure)
        {
            Shader standard = Shader.Find("Standard");
            if (standard is null)
            {
                Debug.LogWarning("[Chaos Doom] Standard shader not available; skipping " + name);
                return null;
            }

            var fresh = new Material(standard);
            configure(fresh);
            fresh.name = name;

            string path = MaterialDirectory + "/" + name + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing is null)
            {
                AssetDatabase.CreateAsset(fresh, path);
            }
            else
            {
                EditorUtility.CopySerialized(fresh, existing);
                existing.name = name;
                UnityEngine.Object.DestroyImmediate(fresh);
                EditorUtility.SetDirty(existing);
            }
            return existing;
        }

        // ------------------------------------------------------------------
        // Shader variant stripping
        // ------------------------------------------------------------------

        /// <summary>
        /// The arena turns fog on at runtime (no scene ships with fog baked in),
        /// so keep the built-in shaders' exponential-squared fog variants in
        /// player builds; otherwise Automatic stripping could drop them.
        /// </summary>
        public static void ConfigureStripping()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets is null || assets.Length == 0 || assets[0] is null) return;

            var settings = new SerializedObject(assets[0]);
            bool changed = false;
            changed |= SetInt(settings, "m_FogStripping", 1);        // FogStripping.Custom
            changed |= SetBool(settings, "m_FogKeepLinear", false);
            changed |= SetBool(settings, "m_FogKeepExp", false);
            changed |= SetBool(settings, "m_FogKeepExp2", true);
            if (changed)
            {
                settings.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        private static bool SetInt(SerializedObject obj, string property, int value)
        {
            SerializedProperty p = obj.FindProperty(property);
            if (p is null || p.intValue == value) return false;
            p.intValue = value;
            return true;
        }

        private static bool SetBool(SerializedObject obj, string property, bool value)
        {
            SerializedProperty p = obj.FindProperty(property);
            if (p is null || p.boolValue == value) return false;
            p.boolValue = value;
            return true;
        }
    }
}
