#nullable enable
using System;
using System.Collections.Generic;
using ChaosDoom.Core.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Places the optimized versions of the exported Riftyard object models
    /// (Riftyard New + Riftyard Old) around the advanced arena.  The blockout
    /// FBX keeps its collision authoring: replaced sector dressing is retired
    /// before <see cref="MatchBootstrap.BuildWorldGrid"/> runs, the four outer
    /// catwalk spans keep their blockout colliders while the visible deck is
    /// rebuilt from the catwalk models, and <see cref="ApplyModelCollision"/>
    /// rasterizes each placed model's actual triangles into the world grid so
    /// walkable plinths, courtyards, doorways and ramps stay playable instead of
    /// turning the whole model bounding box into an invisible wall.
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
            new Placement("TramStation", 0.0f, 0.0f, -31.8f, 270f, 15.0f),
            new Placement("GuardTower", -10.8f, 0.0f, -31.9f, 0f, 6.2f),
            new Placement("ControlTower", 10.6f, 0.0f, -31.9f, 0f, 6.4f),

            // South Freight Dock (Unity +Z).  The dock platform sits over the
            // berth with two stacked containers and a loading ramp flanking it.
            // Its radial depth is compressed so the visible dock ends inside
            // the deck edge instead of hanging over out-of-bounds water.
            new Placement("FreightDock", 0.0f, 0.0f, 31.7f, 180f,
                new Vector3(8.6f, 8.6f, 6.769f)),
            new Placement("ContainerStack", -8.8f, 0.0f, 32.5f, 0f, 6.0f),
            new Placement("ArmoredContainer", 9.2f, 0.0f, 32.6f, 90f, 5.8f),
            new Placement("IndustrialRamp", -15.0f, 0.0f, 29.6f, 90f, 6.0f),

            // West Industrial Scrapyard (Unity +X).  The sector models fill the
            // outer band of the deck from x=31.3 m to x=34.9 m so the TDM
            // spawn pads at x=+-27 keep their full 4.2 m third-person camera
            // boom clear behind the player while no rendered platform protrudes
            // past the deck edge.  The radial (local Z) axis is squeezed to fit
            // that 3.6 m band; height and tangential footprint stay full size.
            new Placement("Scrapyard", 33.1f, 0.0f, 0.0f, 270f,
                new Vector3(6.2f, 6.2f, 3.72f)),
            new Placement("Warehouse", 33.1f, 0.0f, -9.8f, 270f,
                new Vector3(6.3f, 6.3f, 3.818f)),
            new Placement("GiantMagnetCrane", 32.8f, 0.0f, 9.9f, 90f, 7.4f),

            // East Maintenance Yard (Unity -X), same 3.6 m radial band.
            new Placement("Workshop", -33.1f, 0.0f, 0.0f, 90f,
                new Vector3(6.6f, 6.6f, 4.154f)),
            new Placement("PowerStation", -33.1f, 0.0f, -9.8f, 90f,
                new Vector3(6.6f, 6.6f, 4.605f)),
            new Placement("LoadingCrane", -33.1f, 0.0f, 9.9f, 90f,
                new Vector3(7.2f, 7.2f, 6.291f)),

            // Four corner landmarks on the chamfered outer corners, outside
            // the circular ring lane.  Kept axis-aligned so the box collision
            // proxy matches the rendered footprint without AABB inflation.
            new Placement("Checkpoint", -21.45f, 0.0f, -22.95f, 0f, 4.6f),
            new Placement("MaintPlatform", 21.45f, 0.0f, -22.95f, 0f, 5.0f),
            new Placement("MetalPlatform", -21.45f, 0.0f, 22.95f, 0f, 4.8f),
            new Placement("CatwalkBridge", 21.0f, 0.0f, 23.0f, 0f, 7.5f),

            // Compactor pit: the rift crystal rises out of the north half of
            // the pit, the compactor facility sits in the south half.  Both
            // footprints are sized so their cell-snapped collision keeps a
            // body-radius clearance from the two ramps (|z| <= 2.6), the pit
            // floor probes at (-3.25, 3.25) and (0.25, -8.25), and each other.
            new Placement("RiftCrystal", 0.0f, -4.7f, -5.25f, 0f, 5.72f),
            new Placement("Compactor", 0.0f, -4.7f, 5.5f, 0f, 4.8f),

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

            index++;
        }

        // ------------------------------------------------------------------
        // Mesh-accurate collision for the placed models
        // ------------------------------------------------------------------

        private struct VerticalSpan
        {
            public float MinY;
            public float MaxY;
        }

        private const float CollisionEpsilon = 1e-3f;
        private const float SpanMergeGap = 0.12f;
        // Geometry whose underside is below this height above the model base
        // becomes a solid heightfield column; higher geometry (roofs, crane
        // jibs, gantries) is stored as overhead solid boxes so players can walk
        // and fight underneath it and land on top with the jetpack.
        private const float LowClearanceLimit = 2.05f;
        private const float OverheadSurfaceThickness = 0.12f;

        private static readonly Vector3[] TriangleBuffer = new Vector3[3];
        private static readonly Vector3[] ClipBufferA = new Vector3[8];
        private static readonly Vector3[] ClipBufferB = new Vector3[8];

        /// <summary>
        /// Rasterizes the rendered triangles of every colliding core set piece
        /// into the match world grid.  Each grid cell gets the top of its
        /// ground-connected geometry as its heightfield value (so low base
        /// slabs and ramps are walkable while building walls stay solid), and
        /// higher geometry becomes merged overhead solid boxes.
        /// </summary>
        public static void ApplyModelCollision(WorldGrid grid, GameObject? yard)
        {
            if (grid is null || yard is null) return;
            Transform? root = yard.transform.Find("RF_UserModels");
            if (root is null) return;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform wrapper = root.GetChild(i);
                if (!TryGetCoreCollisionPlacement(wrapper.name, out float baseY)) continue;
                RasterizeModelCollision(grid, wrapper, baseY);
            }
        }

        private static bool TryGetCoreCollisionPlacement(string wrapperName, out float baseY)
        {
            for (int i = 0; i < CorePlacements.Length; i++)
            {
                Placement placement = CorePlacements[i];
                if (!placement.Collide) continue;
                if (wrapperName.StartsWith("RF_Model_" + placement.Model + "_", StringComparison.Ordinal))
                {
                    baseY = placement.Position.y;
                    return true;
                }
            }

            baseY = 0f;
            return false;
        }

        private static void RasterizeModelCollision(WorldGrid grid, Transform wrapper, float baseY)
        {
            var spans = new Dictionary<int, List<VerticalSpan>>();
            MeshFilter[] filters = wrapper.GetComponentsInChildren<MeshFilter>(true);
            for (int f = 0; f < filters.Length; f++)
            {
                MeshFilter filter = filters[f];
                if (filter is null || filter.sharedMesh is null) continue;
                Mesh mesh = filter.sharedMesh;
                Vector3[] vertices = mesh.vertices;
                if (vertices.Length == 0) continue;
                int[] triangles = mesh.triangles;
                if (triangles.Length < 3) continue;

                Matrix4x4 matrix = filter.transform.localToWorldMatrix;
                var world = new Vector3[vertices.Length];
                for (int v = 0; v < vertices.Length; v++) world[v] = matrix.MultiplyPoint3x4(vertices[v]);

                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    RasterizeTriangle(grid, spans,
                        world[triangles[t]], world[triangles[t + 1]], world[triangles[t + 2]]);
                }
            }

            if (spans.Count == 0) return;

            float lowLimit = baseY + LowClearanceLimit;
            var overhead = new Dictionary<int, Vector2>();
            foreach (KeyValuePair<int, List<VerticalSpan>> pair in spans)
            {
                int key = pair.Key;
                int column = key % grid.Columns;
                int row = key / grid.Columns;
                float cx = grid.OriginX + (column + 0.5f) * grid.CellSize;
                float cz = grid.OriginZ + (row + 0.5f) * grid.CellSize;

                List<VerticalSpan> list = pair.Value;
                list.Sort(CompareSpans);

                bool hasLow = false;
                float lowTop = float.NegativeInfinity;
                float overMin = float.PositiveInfinity;
                float overMax = float.NegativeInfinity;

                VerticalSpan current = list[0];
                for (int s = 0; s < list.Count; s++)
                {
                    VerticalSpan next = list[s];
                    if (s > 0 && next.MinY <= current.MaxY + SpanMergeGap)
                    {
                        if (next.MaxY > current.MaxY) current.MaxY = next.MaxY;
                    }
                    else
                    {
                        AccumulateSpan(current, lowLimit, ref hasLow, ref lowTop, ref overMin, ref overMax);
                        current = next;
                    }
                }
                AccumulateSpan(current, lowLimit, ref hasLow, ref lowTop, ref overMin, ref overMax);

                if (hasLow && lowTop > grid.HeightAt(cx, cz) + 0.005f)
                {
                    grid.SetHeightAt(cx, cz, lowTop);
                }

                if (overMax >= overMin)
                {
                    if (overMax - overMin < OverheadSurfaceThickness)
                    {
                        overMin = overMax - OverheadSurfaceThickness;
                    }
                    overhead[key] = new Vector2(overMin, overMax);
                }
            }

            if (overhead.Count > 0) AddMergedOverheadBoxes(grid, overhead);
        }

        private static int CompareSpans(VerticalSpan a, VerticalSpan b) => a.MinY.CompareTo(b.MinY);

        private static void AccumulateSpan(
            VerticalSpan span,
            float lowLimit,
            ref bool hasLow,
            ref float lowTop,
            ref float overMin,
            ref float overMax)
        {
            if (span.MinY <= lowLimit)
            {
                hasLow = true;
                if (span.MaxY > lowTop) lowTop = span.MaxY;
            }
            else
            {
                if (span.MinY < overMin) overMin = span.MinY;
                if (span.MaxY > overMax) overMax = span.MaxY;
            }
        }

        private static void RasterizeTriangle(WorldGrid grid, Dictionary<int, List<VerticalSpan>> spans, Vector3 a, Vector3 b, Vector3 c)
        {
            float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x));
            float maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
            float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z));
            float maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));

            float gridMaxX = grid.OriginX + grid.Columns * grid.CellSize;
            float gridMaxZ = grid.OriginZ + grid.Rows * grid.CellSize;
            if (maxX < grid.OriginX - CollisionEpsilon || minX > gridMaxX + CollisionEpsilon ||
                maxZ < grid.OriginZ - CollisionEpsilon || minZ > gridMaxZ + CollisionEpsilon)
            {
                return;
            }

            float cs = grid.CellSize;
            int firstColumn = Mathf.Max(0, Mathf.FloorToInt((minX - CollisionEpsilon - grid.OriginX) / cs));
            int lastColumn = Mathf.Min(grid.Columns - 1, Mathf.FloorToInt((maxX + CollisionEpsilon - grid.OriginX) / cs));
            int firstRow = Mathf.Max(0, Mathf.FloorToInt((minZ - CollisionEpsilon - grid.OriginZ) / cs));
            int lastRow = Mathf.Min(grid.Rows - 1, Mathf.FloorToInt((maxZ + CollisionEpsilon - grid.OriginZ) / cs));

            // Move the source triangle into the scratch buffer once.
            Vector3[] source = TriangleBuffer;
            source[0] = a;
            source[1] = b;
            source[2] = c;

            for (int row = firstRow; row <= lastRow; row++)
            {
                float z0 = grid.OriginZ + row * cs;
                float z1 = z0 + cs;
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    float x0 = grid.OriginX + column * cs;
                    float x1 = x0 + cs;

                    // Clip the triangle to the vertical cell prism.  Doing it
                    // in 3D keeps the Y extent (slope height) exact per cell.
                    int count = ClipPlane(source, 3, ClipBufferA, 0, x0, true);
                    if (count < 3) continue;
                    count = ClipPlane(ClipBufferA, count, ClipBufferB, 0, x1, false);
                    if (count < 3) continue;
                    count = ClipPlane(ClipBufferB, count, ClipBufferA, 2, z0, true);
                    if (count < 3) continue;
                    count = ClipPlane(ClipBufferA, count, ClipBufferB, 2, z1, false);
                    if (count < 3) continue;

                    float minY = float.PositiveInfinity;
                    float maxY = float.NegativeInfinity;
                    for (int p = 0; p < count; p++)
                    {
                        float y = ClipBufferB[p].y;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }

                    if (float.IsNaN(minY) || float.IsNaN(maxY)) continue;

                    int key = row * grid.Columns + column;
                    if (!spans.TryGetValue(key, out List<VerticalSpan> list))
                    {
                        list = new List<VerticalSpan>(4);
                        spans[key] = list;
                    }
                    list.Add(new VerticalSpan { MinY = minY, MaxY = maxY });
                }
            }
        }

        private static int ClipPlane(Vector3[] source, int count, Vector3[] destination, int axis, float bound, bool keepGreater)
        {
            int written = 0;
            for (int i = 0; i < count; i++)
            {
                Vector3 p0 = source[i];
                Vector3 p1 = source[(i + 1) % count];
                float v0 = axis == 0 ? p0.x : p0.z;
                float v1 = axis == 0 ? p1.x : p1.z;
                bool in0 = keepGreater ? v0 >= bound - 1e-5f : v0 <= bound + 1e-5f;
                bool in1 = keepGreater ? v1 >= bound - 1e-5f : v1 <= bound + 1e-5f;

                if (in0)
                {
                    if (written < destination.Length) destination[written++] = p0;
                }

                if (in0 != in1)
                {
                    float denominator = v1 - v0;
                    if (Mathf.Abs(denominator) > 1e-8f)
                    {
                        float t = (bound - v0) / denominator;
                        Vector3 point = Vector3.Lerp(p0, p1, t);
                        if (axis == 0) point.x = bound; else point.z = bound;
                        if (written < destination.Length) destination[written++] = point;
                    }
                }
            }
            return written;
        }

        private static void AddMergedOverheadBoxes(WorldGrid grid, Dictionary<int, Vector2> overhead)
        {
            var used = new HashSet<int>();
            var keys = new List<int>(overhead.Keys);
            keys.Sort(RowMajor);

            for (int k = 0; k < keys.Count; k++)
            {
                int seed = keys[k];
                if (used.Contains(seed)) continue;

                int column = seed % grid.Columns;
                int row = seed / grid.Columns;

                // Greedy maximal rectangle: extend along +X, then along +Z.
                int width = 1;
                while (true)
                {
                    int next = row * grid.Columns + column + width;
                    if (column + width >= grid.Columns || used.Contains(next) || !overhead.ContainsKey(next)) break;
                    width++;
                }

                int height = 1;
                while (row + height < grid.Rows)
                {
                    bool rowComplete = true;
                    int baseKey = (row + height) * grid.Columns + column;
                    for (int c = 0; c < width; c++)
                    {
                        int candidate = baseKey + c;
                        if (used.Contains(candidate) || !overhead.ContainsKey(candidate))
                        {
                            rowComplete = false;
                            break;
                        }
                    }
                    if (!rowComplete) break;
                    height++;
                }

                float minY = float.PositiveInfinity;
                float maxY = float.NegativeInfinity;
                for (int r = 0; r < height; r++)
                {
                    int baseKey = (row + r) * grid.Columns + column;
                    for (int c = 0; c < width; c++)
                    {
                        int cell = baseKey + c;
                        used.Add(cell);
                        Vector2 span = overhead[cell];
                        if (span.x < minY) minY = span.x;
                        if (span.y > maxY) maxY = span.y;
                    }
                }

                float cs = grid.CellSize;
                float minX = grid.OriginX + column * cs;
                float maxX = minX + width * cs;
                float minZ = grid.OriginZ + row * cs;
                float maxZ = minZ + height * cs;
                grid.AddSolidBox(minX, minZ, maxX, maxZ, minY, maxY);
            }
        }

        private static int RowMajor(int a, int b)
        {
            // Both keys are row * Columns + column, but Columns is not
            // available here; ordering only needs to be deterministic.
            return a.CompareTo(b);
        }
    }
}
