#nullable enable
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Places the optimized versions of the exported Riftyard object models
    /// (Riftyard New + Riftyard Old) around the advanced arena.  The blockout
    /// FBX keeps its collision authoring: replaced sector dressing is retired
    /// before <see cref="MatchBootstrap.BuildWorldGrid"/> runs, the new model
    /// footprints become <c>RF_SolidColumn_</c> heightfield proxies, and the
    /// four outer catwalk spans keep their blockout colliders while the visible
    /// deck is rebuilt from the catwalk models.
    ///
    /// <para>Note on coordinates: the imported <c>Riftyard_Blockout</c> prefab
    /// sits 180 degrees around Y from the authoring numbers in
    /// <c>ArtSource/maps/riftyard_layout.json</c>.  In the Unity scene the
    /// "North Tram Station" sign is at -Z, the "South Freight Dock" sign at +Z,
    /// the "West Scrapyard" sign at +X and the "East Maintenance Yard" sign at
    /// -X.  Placements below use those Unity scene coordinates so every model
    /// lands behind the matching sign.</para>
    /// </summary>
    public static class RiftyardProps
    {
        public const string ModelResourceRoot = "Maps/Riftyard/Models/";
        public const int UniqueModelCount = 22;

        /// <summary>All user-exported models integrated into the arena.</summary>
        public static readonly string[] ModelNames =
        {
            "TramStation", "ContainerStack", "LoadingCrane", "MagneticCrane", "CatwalkBridge",
            "FreightDock", "GuardTower", "Checkpoint", "ControlTower", "Scrapyard", "Warehouse",
            "Workshop", "PowerStation", "Compactor", "RiftCrystal", "ArmoredContainer",
            "StraightCatwalk", "ElevatedCatwalk", "MaintPlatform", "GiantMagnetCrane",
            "IndustrialRamp", "MetalPlatform",
        };

        // Blockout dressing that is replaced by the new arena set pieces.  The
        // original collision objects live under these names, so retiring the
        // objects before BuildWorldGrid keeps collision aligned with the models
        // that are actually rendered.
        private static readonly string[] RetiredPrefixes =
        {
            // West scrapyard (Unity +X side)
            "RF_Container_WestStack", "RF_ContainerRib_WestStack",
            "RF_Container_WestSide", "RF_ContainerRib_WestSide",
            "RF_SolidColumn_ScrapPile_W", "RF_Scrap_W",
            "RF_SolidColumn_ScrapCrane", "RF_ScrapCrane",
            // East maintenance yard (Unity -X side)
            "RF_Container_EastStack", "RF_ContainerRib_EastStack",
            "RF_Container_EastSide", "RF_ContainerRib_EastSide",
            "RF_SolidColumn_Tank_E", "RF_Tank",
            "RF_PipeRack", "RF_PipeRiser", "RF_PipeHanger",
            "RF_SolidColumn_MaintCrane", "RF_MaintCrane",
            "RF_SolidColumn_MaintCrate", "RF_CrateLid_MaintCrate", "RF_CrateBand_MaintCrate",
            // North tram station (Unity -Z side)
            "RF_SolidBox_StationRoof", "RF_Station", "RF_SolidColumn_StationPost",
            "RF_Tram", "RF_SolidColumn_TramCar",
            "RF_Container_NorthStation", "RF_ContainerRib_NorthStation",
            "RF_SolidColumn_NorthCrate", "RF_CrateLid_NorthCrate", "RF_CrateBand_NorthCrate",
            "RF_SolidColumn_NorthBarrier", "RF_BarrierFoot_NorthBarrier",
            // South freight dock (Unity +Z side)
            "RF_SolidColumn_GantryLeg", "RF_GantryLegFoot",
            "RF_SolidBox_GantryTop", "RF_GantryTopCross", "RF_GantryTrolley", "RF_GantryCable",
            "RF_SolidBox_DockHoist", "RF_DockHoistRib",
            "RF_Container_Dock", "RF_ContainerRib_Dock",
            "RF_SolidColumn_DockCrate", "RF_CrateLid_DockCrate", "RF_CrateBand_DockCrate",
            // Diagonal corner stacks and their small crates (the four corner
            // landmarks replace both)
            "RF_Container_Diag", "RF_ContainerRib_Diag",
            "RF_SolidColumn_DiagCrate_", "RF_CrateLid_DiagCrate_", "RF_CrateBand_DiagCrate_",
            // Central crane top dressing replaced by the MagneticCrane model
            "RF_CraneMastCollar", "RF_CraneSpire", "RF_CraneBeacon", "RF_CraneSpireRing",
            // Outer catwalk decals hidden under the catwalk model replacements
            "RF_CatwalkGlow", "RF_CatwalkHazard",
        };

        // Renderers whose collision stays in the world grid but whose visible
        // blockout mesh is replaced by a detailed model.
        private static readonly string[] HiddenVisualPrefixes =
        {
            "RF_SolidBox_CraneMastUpper",
            "RF_SolidBox_CatwalkOuter_",
            "RF_SolidBox_CatwalkRail_",
        };

        private readonly struct Placement
        {
            public readonly string Model;
            public readonly Vector3 Position;
            public readonly float Yaw;
            public readonly Vector3 Scale;
            public readonly bool Collide;

            public Placement(string model, float x, float y, float z, float yaw, float uniformScale, bool collide = true)
                : this(model, x, y, z, yaw, new Vector3(uniformScale, uniformScale, uniformScale), collide)
            {
            }

            public Placement(string model, float x, float y, float z, float yaw, Vector3 scale, bool collide = true)
            {
                Model = model;
                Position = new Vector3(x, y, z);
                Yaw = yaw;
                Scale = scale;
                Collide = collide;
            }
        }

        public const float CatwalkDeckY = 8.2f;

        // Unity scene coordinates: -Z = North Tram Station, +Z = South Freight
        // Dock, +X = West Scrapyard, -X = East Maintenance Yard.
        private static readonly Placement[] CorePlacements =
        {
            // North Tram Station (Unity -Z).  The station model is 0.42 x 0.33 x 1
            // (wide along Z), so it is turned 90 degrees to fill the 24 m sector
            // deck while staying behind the sign at z=-28.6.
            new Placement("TramStation", 0.0f, 0.0f, -32.0f, 270f, 15.0f),
            new Placement("GuardTower", -10.8f, 0.0f, -31.9f, 0f, 6.2f),
            new Placement("ControlTower", 10.6f, 0.0f, -31.9f, 0f, 6.4f),

            // South Freight Dock (Unity +Z).  The dock platform sits over the
            // berth with two stacked containers and a loading ramp flanking it.
            new Placement("FreightDock", 0.0f, 0.0f, 32.8f, 180f, 8.6f),
            new Placement("ContainerStack", -8.8f, 0.0f, 32.5f, 0f, 6.0f),
            new Placement("ArmoredContainer", 9.2f, 0.0f, 32.6f, 90f, 5.8f),
            new Placement("IndustrialRamp", -15.0f, 0.0f, 29.6f, 90f, 6.0f),

            // West Industrial Scrapyard (Unity +X).  The sector models fill the
            // outer band of the deck from x=31.35 m out to the rail so the TDM
            // spawn pads at x=+-27 keep their full third-person camera boom
            // clear behind the player.
            // The cranes sit side-on (long axis along Z) so their tall jibs fit
            // inside the deck band.  All six fronts start at |x| = 31.35 m so
            // the TDM spawn pads at x=+-27 keep their full 4.2 m third-person
            // camera boom clear behind the player.
            new Placement("Scrapyard", 34.35f, 0.0f, 0.0f, 270f, 6.2f),
            new Placement("Warehouse", 34.34f, 0.0f, -9.8f, 270f, 6.3f),
            new Placement("GiantMagnetCrane", 32.8f, 0.0f, 9.9f, 90f, 7.4f),

            // East Maintenance Yard (Unity -X).
            new Placement("Workshop", -34.21f, 0.0f, 0.0f, 90f, 6.6f),
            new Placement("PowerStation", -33.95f, 0.0f, -9.8f, 90f, 6.6f),
            new Placement("LoadingCrane", -33.41f, 0.0f, 9.9f, 90f, 7.2f),

            // Four corner landmarks on the chamfered outer corners, outside
            // the circular ring lane.  Kept axis-aligned so the box collision
            // proxy matches the rendered footprint without AABB inflation.
            new Placement("Checkpoint", -21.45f, 0.0f, -22.95f, 0f, 4.6f),
            new Placement("MaintPlatform", 21.45f, 0.0f, -22.95f, 0f, 5.0f),
            new Placement("MetalPlatform", -21.45f, 0.0f, 22.95f, 0f, 4.8f),
            new Placement("CatwalkBridge", 21.0f, 0.0f, 23.0f, 0f, 7.5f),

            // Compactor pit: the rift crystal rises out of the north half of
            // the pit, the compactor facility sits in the south half.  Both
            // footprints stay clear of the two ramps (|z| <= 2.6) and of the
            // pit-floor test probes at (-3.25, 3.25) and (0.25, -8.25).
            new Placement("RiftCrystal", 0.0f, -4.7f, -5.35f, 0f, 6.4f),
            new Placement("Compactor", 0.0f, -4.7f, 5.5f, 0f, 5.8f),

            // Magnetic rotor capping the central crane mast (old upper mast is
            // 18.2..24.8 m; the rotor matches that height).  No ground column:
            // it sits on the mast as an overhead set piece.
            new Placement("MagneticCrane", 0.0f, 18.2f, 0.0f, 0f, 6.6f, collide: false),
        };

        // Rebuild the four 30 m outer catwalk spans as three 10 m detailed
        // modules each.  The blockout deck/rail renderers are hidden (their
        // collision boxes and the 8.2 m deck height are unchanged).
        public const float ElevatedDeckTopPerUnit = 0.1921f;
        public const float ElevatedWidthPerUnit = 0.3582f;
        public const float StraightDeckTopPerUnit = 0.1008f;
        public const float StraightWidthPerUnit = 0.3213f;

        public static void Build(GameObject yard, bool includeCollisionProxies = true)
        {
            if (yard is null) return;

            Transform? existing = yard.transform.Find("RF_UserModels");
            if (existing is not null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(existing.gameObject);
                else UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            ReplaceBlockoutDressing(yard);

            var root = new GameObject("RF_UserModels");
            root.transform.SetParent(yard.transform, false);

            int index = 0;
            foreach (Placement placement in CorePlacements)
            {
                SpawnModel(root.transform, placement, ref index, includeCollisionProxies);
            }

            // N/S outer spans use the elevated catwalk; E/W spans the straight one.
            foreach (float side in new[] { -1f, 1f })
            {
                string axis = side < 0f ? "N" : "S";
                for (int module = -1; module <= 1; module++)
                {
                    SpawnElevatedModule(root.transform, module * 10f, side * 26f, 0f, $"{axis}_{module + 2}", ref index, includeCollisionProxies);
                }

                axis = side < 0f ? "W" : "E";
                for (int module = -1; module <= 1; module++)
                {
                    SpawnStraightModule(root.transform, side * 26f, module * 10f, 90f, $"{axis}_{module + 2}", ref index, includeCollisionProxies);
                }
            }
        }

        private static void SpawnElevatedModule(Transform parent, float x, float z, float yaw, string label, ref int index, bool collide)
        {
            // The models are normalised to a 1 m longest side.  Scale so each
            // module is ~10 m long, 3.3 m wide and the deck surface (measured at
            // 0.1921 units up the model) lands on the blockout catwalk at 8.2 m.
            const float lengthScale = 10.05f;
            float widthScale = 3.3f / ElevatedWidthPerUnit;
            float y = CatwalkDeckY - ElevatedDeckTopPerUnit * lengthScale;
            var placement = new Placement("ElevatedCatwalk", x, y, z, yaw,
                new Vector3(lengthScale, lengthScale, widthScale), collide: false);
            SpawnModel(parent, placement, ref index, collide, label);
        }

        private static void SpawnStraightModule(Transform parent, float x, float z, float yaw, string label, ref int index, bool collide)
        {
            const float lengthScale = 10.05f;
            float widthScale = 3.3f / StraightWidthPerUnit;
            float y = CatwalkDeckY - StraightDeckTopPerUnit * lengthScale;
            var placement = new Placement("StraightCatwalk", x, y, z, yaw,
                new Vector3(lengthScale, lengthScale, widthScale), collide: false);
            SpawnModel(parent, placement, ref index, collide, label);
        }

        private static void ReplaceBlockoutDressing(GameObject yard)
        {
            Renderer[] renderers = yard.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer is null) continue;
                string objectName = renderer.gameObject.name;

                if (MatchesAny(objectName, HiddenVisualPrefixes))
                {
                    // Collision stays in BuildWorldGrid; the model supplies the
                    // visible geometry for this span/upper mast.
                    renderer.enabled = false;
                    continue;
                }

                if (MatchesAny(objectName, RetiredPrefixes))
                {
                    GameObject go = renderer.gameObject;
                    // Rename first so the same-frame BuildWorldGrid/RecolorMap
                    // ignore the doomed object, then deactivate and destroy it.
                    go.name = "RF_Replaced_" + objectName;
                    go.SetActive(false);
                    if (Application.isPlaying) UnityEngine.Object.Destroy(go);
                    else UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        private static bool MatchesAny(string name, string[] prefixes)
        {
            for (int i = 0; i < prefixes.Length; i++)
            {
                if (name.StartsWith(prefixes[i], StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static void SpawnModel(Transform parent, Placement placement, ref int index, bool includeCollisionProxies, string? label = null)
        {
            string suffix = label ?? placement.Model;
            GameObject? prefab = Resources.Load<GameObject>(ModelResourceRoot + placement.Model);
            if (prefab is null)
            {
                Debug.LogWarning("[Chaos Doom] Missing Riftyard model prop: " + placement.Model);
                index++;
                return;
            }

            // The wrapper owns the arena placement transform.  The FBX prefab
            // root keeps its own imported axis-conversion rotation and unit
            // scale (Rx 270, scale 100) so the mesh lands upright and in metres.
            var wrapper = new GameObject("RF_Model_" + placement.Model + "_" + suffix);
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.localPosition = placement.Position;
            wrapper.transform.localRotation = Quaternion.Euler(0f, placement.Yaw, 0f);
            wrapper.transform.localScale = placement.Scale;

            GameObject instance = UnityEngine.Object.Instantiate(prefab, wrapper.transform);
            instance.name = "Mesh";
            instance.transform.localPosition = prefab.transform.localPosition;
            instance.transform.localRotation = prefab.transform.localRotation;
            instance.transform.localScale = prefab.transform.localScale;
            instance.SetActive(true);

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].enabled = true;
                renderers[i].shadowCastingMode = ShadowCastingMode.On;
                renderers[i].receiveShadows = true;
                renderers[i].lightProbeUsage = LightProbeUsage.Off;
                renderers[i].reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }

            if (includeCollisionProxies && placement.Collide && renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                AddCollisionProxy(parent, placement.Model, bounds);
            }

            index++;
        }

        private static void AddCollisionProxy(Transform parent, string model, Bounds bounds)
        {
            // A hidden cube registered as RF_SolidColumn_* becomes a solid
            // heightfield footprint in MatchBootstrap.BuildWorldGrid.  The
            // rendered model is the only visible surface for that footprint.
            GameObject proxy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            proxy.name = "RF_SolidColumn_Model_" + model;
            Collider collider = proxy.GetComponent<Collider>();
            if (collider is not null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(collider);
                else UnityEngine.Object.DestroyImmediate(collider);
            }
            proxy.transform.SetParent(parent, false);
            proxy.transform.localPosition = bounds.center;

            Vector3 size = bounds.size;
            if (size.x < 0.01f) size.x = 0.01f;
            if (size.z < 0.01f) size.z = 0.01f;
            if (size.y < 0.01f) size.y = 0.01f;
            proxy.transform.localScale = size;

            Renderer proxyRenderer = proxy.GetComponent<Renderer>();
            if (proxyRenderer is not null)
            {
                proxyRenderer.enabled = false;
                proxyRenderer.shadowCastingMode = ShadowCastingMode.Off;
                proxyRenderer.receiveShadows = false;
            }
        }
    }
}
