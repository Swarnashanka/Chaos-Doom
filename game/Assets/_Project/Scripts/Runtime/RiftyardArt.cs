#nullable enable
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Runtime art hookup for the Riftyard arena.  The textures, materials and
    /// skybox are baked into <c>Resources/Maps/Riftyard</c> by
    /// <c>Editor/RiftyardArtSetup.cs</c>; every lookup here is optional and
    /// returns null when the assets are absent, letting the arena fall back to
    /// the flat blockout colours.
    /// </summary>
    public static class RiftyardArt
    {
        public const string ResourceRoot = "Maps/Riftyard/";

        /// <summary>Direction the sun light comes from (the skybox draws its disc there).</summary>
        public static readonly Quaternion SunRotation = Quaternion.Euler(42f, -38f, 0f);

        /// <summary>Direction toward the cyan rift vortex in the storm sky (north, slightly east and high).</summary>
        public static readonly Vector4 RiftVortexToward = new Vector4(0.30f, 0.46f, 0.84f, 0f);

        /// <summary>Unit vector pointing toward the sun from the arena.</summary>
        public static Vector4 SunToward
        {
            get
            {
                Vector3 v = -(SunRotation * Vector3.forward);
                return new Vector4(v.x, v.y, v.z, 0f);
            }
        }

        private static readonly Dictionary<string, Material?> MaterialCache = new Dictionary<string, Material?>();

        /// <summary>True when the built-in Standard shader drives the active pipeline.</summary>
        public static bool TexturedMaterialsSupported =>
            GraphicsSettings.currentRenderPipeline is null && Shader.Find("Standard") is not null;

        /// <summary>Loads <c>Resources/Maps/Riftyard/M_&lt;key&gt;</c> (key without the RF_ prefix).</summary>
        public static Material? LoadMaterial(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (MaterialCache.TryGetValue(key, out Material? cached)) return cached;
            Material? loaded = Resources.Load<Material>(ResourceRoot + "M_" + key);
            MaterialCache[key] = loaded;
            return loaded;
        }

        /// <summary>
        /// Skybox, three-band ambient and distance fog shared by the menu
        /// backdrop and live matches.  Safe to call repeatedly.
        /// </summary>
        public static void ApplyAtmosphere()
        {
            Material? sky = Resources.Load<Material>(ResourceRoot + "M_Sky");
            if (sky is not null)
            {
                if (sky.HasProperty("_SunDir")) sky.SetVector("_SunDir", SunToward);
                if (sky.HasProperty("_VortexDir")) sky.SetVector("_VortexDir", RiftVortexToward);
                RenderSettings.skybox = sky;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                RenderSettings.defaultReflectionResolution = 64;
                RenderSettings.reflectionIntensity = 1f;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.24f, 0.33f);
            RenderSettings.ambientEquatorColor = new Color(0.115f, 0.15f, 0.20f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.06f, 0.08f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.095f, 0.13f, 0.18f);
            RenderSettings.fogDensity = 0.0092f;
        }

        /// <summary>
        /// Creates the arena lighting rig under <paramref name="parent"/>: a
        /// cool, low storm sun that casts shadows, a blue-grey sky fill, a red
        /// compactor glow deep in the pit and a cyan rift light over the central
        /// catwalk wheel.
        /// </summary>
        public static void CreateLighting(Transform parent)
        {
            ApplyAtmosphere();

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = SunRotation;
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.84f, 0.70f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.35f;

            var fillGo = new GameObject("Sun Fill");
            fillGo.transform.SetParent(parent, false);
            fillGo.transform.rotation = Quaternion.Euler(20f, 145f, 0f);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.36f, 0.58f, 0.86f);
            fill.intensity = 0.4f;
            fill.shadows = LightShadows.None;

            AddGlowLight(parent, "Pit Compactor Light", new Vector3(0f, -2.6f, 0f),
                new Color(1f, 0.30f, 0.10f), 3.4f, 26f);
            AddGlowLight(parent, "Catwalk Rift Light", new Vector3(0f, 11.6f, 0f),
                new Color(0.28f, 0.84f, 0.96f), 1.8f, 26f);
        }

        private static void AddGlowLight(Transform parent, string name, Vector3 localPosition,
            Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }
    }
}
