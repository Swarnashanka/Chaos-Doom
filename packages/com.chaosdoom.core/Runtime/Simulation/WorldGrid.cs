#nullable enable
using System;
using System.Collections.Generic;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// Coarse collision world used by the authoritative movement simulation.
    /// Each cell stores the height of the top of the terrain (0 is the arena
    /// deck; the advanced Riftyard compactor pit and its ramps are carved below
    /// it). A cell whose top is above a combatant's reachable step blocks
    /// horizontal movement, so containers and pillars are solid while still
    /// being climbable with the jetpack. Floating or overhanging geometry
    /// (catwalk wheel spokes, spans and rails, crane plinth/mast and booms,
    /// hanging containers, sector canopies and gantries) is stored as
    /// axis-aligned solid boxes with a vertical extent, so combatants can walk
    /// beneath it, collide with it at its real height, land on top of it, and
    /// bump their heads on its underside.
    ///
    /// The playable area is normally the grid rectangle, optionally clipped to
    /// a polygon (the Riftyard octagon) so corners outside the deck are out of
    /// bounds while still inside the rectangle.
    ///
    /// The grid is deliberately engine-independent: the Unity bootstrap bakes
    /// it from the Riftyard renderers, while tests build tiny grids by hand.
    /// </summary>
    public sealed class WorldGrid
    {
        /// <summary>Height of the combatant collision body used against solid boxes.</summary>
        public const float CombatantHeight = 1.8f;

        private readonly struct SolidBox
        {
            public readonly float MinX;
            public readonly float MinZ;
            public readonly float MaxX;
            public readonly float MaxZ;
            public readonly float MinY;
            public readonly float MaxY;

            public SolidBox(float minX, float minZ, float maxX, float maxZ, float minY, float maxY)
            {
                MinX = minX;
                MinZ = minZ;
                MaxX = maxX;
                MaxZ = maxZ;
                MinY = minY;
                MaxY = maxY;
            }
        }

        /// <summary>Convex vertical prism: a convex XZ footprint extruded between two heights.</summary>
        private sealed class SolidPrism
        {
            public readonly float[] Xz;
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinZ;
            public readonly float MaxZ;
            public readonly float MinY;
            public readonly float MaxY;

            public SolidPrism(float[] xz, float minX, float maxX, float minZ, float maxZ, float minY, float maxY)
            {
                Xz = xz;
                MinX = minX;
                MaxX = maxX;
                MinZ = minZ;
                MaxZ = maxZ;
                MinY = minY;
                MaxY = maxY;
            }
        }

        public float OriginX { get; }
        public float OriginZ { get; }
        public float CellSize { get; }
        public int Columns { get; }
        public int Rows { get; }
        public float DefaultHeight { get; }

        private readonly float[] _heights;
        private readonly List<SolidBox> _boxes = new();
        private readonly List<SolidPrism> _prisms = new();
        private float[]? _playablePolygon;

        public int BoxCount => _boxes.Count;
        public int PrismCount => _prisms.Count;

        /// <summary>True when a custom playable polygon (x,z pairs) clips the rectangle.</summary>
        public bool HasPlayablePolygon => _playablePolygon is not null;

        public WorldGrid(
            float originX,
            float originZ,
            float cellSize,
            int columns,
            int rows,
            float defaultHeight = 0f)
        {
            if (cellSize <= 0f) throw new ArgumentOutOfRangeException(nameof(cellSize));
            if (columns <= 0) throw new ArgumentOutOfRangeException(nameof(columns));
            if (rows <= 0) throw new ArgumentOutOfRangeException(nameof(rows));

            OriginX = originX;
            OriginZ = originZ;
            CellSize = cellSize;
            Columns = columns;
            Rows = rows;
            DefaultHeight = defaultHeight;
            _heights = new float[columns * rows];

            if (defaultHeight != 0f)
            {
                for (int i = 0; i < _heights.Length; i++) _heights[i] = defaultHeight;
            }
        }

        public float MaxX => OriginX + Columns * CellSize;
        public float MaxZ => OriginZ + Rows * CellSize;

        /// <summary>Top of solid geometry at a point. Outside the grid is floor height.</summary>
        public float HeightAt(float x, float z)
        {
            if (!TryCell(x, z, out int column, out int row)) return DefaultHeight;
            return _heights[row * Columns + column];
        }

        /// <summary>Raises every cell touched by the rectangle to at least <paramref name="height"/>.</summary>
        public void RaiseRect(float minX, float minZ, float maxX, float maxZ, float height)
        {
            if (maxX < minX) (minX, maxX) = (maxX, minX);
            if (maxZ < minZ) (minZ, maxZ) = (maxZ, minZ);

            int firstColumn = Math.Max(0, ColumnIndex(minX));
            int lastColumn = Math.Min(Columns - 1, ColumnIndex(maxX));
            int firstRow = Math.Max(0, RowIndex(minZ));
            int lastRow = Math.Min(Rows - 1, RowIndex(maxZ));

            for (int row = firstRow; row <= lastRow; row++)
            {
                int offset = row * Columns;
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    if (_heights[offset + column] < height) _heights[offset + column] = height;
                }
            }
        }

        /// <summary>
        /// Assigns <paramref name="height"/> to every cell whose center lies
        /// inside the rectangle, raising or lowering it. Used to carve the
        /// Riftyard pit floor and paint ramps without touching the surrounding
        /// ground.
        /// </summary>
        public void SetHeightRect(float minX, float minZ, float maxX, float maxZ, float height)
        {
            if (maxX < minX) (minX, maxX) = (maxX, minX);
            if (maxZ < minZ) (minZ, maxZ) = (maxZ, minZ);

            const float epsilon = 1e-4f;
            int firstColumn = Math.Max(0, (int)MathF.Ceiling((minX - OriginX) / CellSize - 0.5f - epsilon));
            int lastColumn = Math.Min(Columns - 1, (int)MathF.Floor((maxX - OriginX) / CellSize - 0.5f + epsilon));
            int firstRow = Math.Max(0, (int)MathF.Ceiling((minZ - OriginZ) / CellSize - 0.5f - epsilon));
            int lastRow = Math.Min(Rows - 1, (int)MathF.Floor((maxZ - OriginZ) / CellSize - 0.5f + epsilon));

            for (int row = firstRow; row <= lastRow; row++)
            {
                int offset = row * Columns;
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    _heights[offset + column] = height;
                }
            }
        }

        /// <summary>
        /// Sets the height of the single cell containing the point, raising or
        /// lowering it. Used to carve the Riftyard pit and paint walkable ramps.
        /// </summary>
        public void SetHeightAt(float x, float z, float height)
        {
            if (!TryCell(x, z, out int column, out int row)) return;
            _heights[row * Columns + column] = height;
        }

        /// <summary>
        /// Registers an axis-aligned solid with a vertical extent. Combatants
        /// collide with it only while their body overlaps [minY, maxY], can walk
        /// underneath it, can stand on its top, and bump their head on its
        /// underside when thrusting up from below.
        /// </summary>
        public void AddSolidBox(float minX, float minZ, float maxX, float maxZ, float minY, float maxY)
        {
            if (maxX < minX) (minX, maxX) = (maxX, minX);
            if (maxZ < minZ) (minZ, maxZ) = (maxZ, minZ);
            if (maxY < minY) (minY, maxY) = (maxY, minY);
            if (maxX - minX <= 0f || maxZ - minZ <= 0f || maxY - minY <= 0f) return;

            _boxes.Add(new SolidBox(minX, minZ, maxX, maxZ, minY, maxY));
        }

        /// <summary>
        /// Registers a vertical convex prism with a vertical extent. Used for
        /// rendered solids whose plan footprint is not axis aligned (octagonal
        /// crane hub, turntable, plinth and diagonal perimeter rails) so the
        /// collision matches the visible shape instead of an oversized AABB.
        /// </summary>
        public void AddSolidPrism(float minY, float maxY, float[] xzVertices)
        {
            if (xzVertices is null) throw new ArgumentNullException(nameof(xzVertices));
            if (xzVertices.Length < 6 || xzVertices.Length % 2 != 0)
            {
                throw new ArgumentException("A prism footprint needs at least three x,z vertex pairs.", nameof(xzVertices));
            }
            if (maxY < minY) (minY, maxY) = (maxY, minY);
            if (maxY - minY <= 0f) return;

            // Drop a duplicated closing vertex if one was supplied.
            int count = xzVertices.Length;
            if (MathF.Abs(xzVertices[0] - xzVertices[count - 2]) < 1e-5f &&
                MathF.Abs(xzVertices[1] - xzVertices[count - 1]) < 1e-5f)
            {
                count -= 2;
            }
            if (count < 6)
            {
                throw new ArgumentException("A prism footprint needs at least three distinct x,z vertex pairs.", nameof(xzVertices));
            }

            var xz = new float[count];
            Array.Copy(xzVertices, xz, count);
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;
            for (int i = 0; i < count; i += 2)
            {
                float x = xz[i];
                float z = xz[i + 1];
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (z < minZ) minZ = z;
                if (z > maxZ) maxZ = z;
            }
            if (maxX - minX <= 0f || maxZ - minZ <= 0f) return;
            _prisms.Add(new SolidPrism(xz, minX, maxX, minZ, maxZ, minY, maxY));
        }

        /// <summary>
        /// Clips the playable area to a convex or concave polygon given as
        /// interleaved x,z vertices (at least three points, counter-clockwise or
        /// clockwise). Used by arenas whose deck is not rectangular, such as the
        /// octagonal Riftyard rig: the corners of the bounding rectangle outside
        /// the polygon count as out of bounds.
        /// </summary>
        public void SetPlayablePolygon(params float[] xzVertices)
        {
            if (xzVertices is null) throw new ArgumentNullException(nameof(xzVertices));
            if (xzVertices.Length < 6 || xzVertices.Length % 2 != 0)
            {
                throw new ArgumentException("A playable polygon needs at least three x,z vertex pairs.", nameof(xzVertices));
            }

            _playablePolygon = (float[])xzVertices.Clone();
        }

        /// <summary>Removes any custom playable polygon, restoring the rectangle check.</summary>
        public void ClearPlayablePolygon() => _playablePolygon = null;

        /// <summary>
        /// True when the point lies outside the playable arena: outside the
        /// bounding rectangle, or outside the optional playable polygon.
        /// </summary>
        public bool IsOutOfBounds(float x, float z)
        {
            if (x < OriginX || x > MaxX || z < OriginZ || z > MaxZ) return true;
            if (_playablePolygon is null) return false;
            return !PointInPolygon(x, z, _playablePolygon);
        }

        private static bool PointInPolygon(float x, float z, float[] polygon)
        {
            bool inside = false;
            int count = polygon.Length / 2;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                float xi = polygon[i * 2];
                float zi = polygon[i * 2 + 1];
                float xj = polygon[j * 2];
                float zj = polygon[j * 2 + 1];
                if ((zi > z) != (zj > z) &&
                    x < (xj - xi) * (z - zi) / (zj - zi) + xi)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        /// <summary>
        /// True when the circle overlaps any heightfield cell whose surface is
        /// higher than <paramref name="maxStepHeight"/> (the height a combatant
        /// can step onto). Kept for callers that only care about the terrain and
        /// raised cells.
        /// </summary>
        public bool IsBlocked(float x, float z, float radius, float maxStepHeight)
            => IsHeightfieldBlocked(x, z, radius, maxStepHeight);

        /// <summary>
        /// Full 3D blocking query against the terrain and the solid boxes.
        /// <paramref name="feetY"/> is the combatant's feet height and
        /// <paramref name="maxTopHeight"/> is the highest surface they can step
        /// onto this tick. Boxes whose top is within reach are treated as steps,
        /// boxes below the feet or above the head are ignored, and everything
        /// else blocks the body circle.
        /// </summary>
        public bool IsBlocked(
            float x,
            float z,
            float radius,
            float feetY,
            float maxTopHeight,
            float bodyHeight = CombatantHeight)
        {
            // Reject stepping into a cell whose surface is above the reachable
            // step height. For the other cells overlapped by the body circle,
            // allow the same step relative to the target cell's surface so a
            // coarse heightfield ramp (whose next cell is up to two ramp steps
            // higher) does not wedge a body radius against the slope.
            float stepHeight = MathF.Max(0f, maxTopHeight - feetY);
            float heightLimit = maxTopHeight;
            if (TryCell(x, z, out int targetColumn, out int targetRow))
            {
                float targetBase = _heights[targetRow * Columns + targetColumn];
                if (targetBase > maxTopHeight) return true;
                float reachableLimit = targetBase + stepHeight;
                if (reachableLimit > heightLimit) heightLimit = reachableLimit;
            }
            if (IsHeightfieldBlocked(x, z, radius, heightLimit)) return true;

            float r = MathF.Max(0f, radius);
            if (r <= 0f) return false;

            float radiusSquared = r * r;
            float headY = feetY + MathF.Max(0f, bodyHeight);
            for (int i = 0; i < _boxes.Count; i++)
            {
                SolidBox box = _boxes[i];
                if (box.MaxY <= maxTopHeight) continue;   // step-able
                if (box.MaxY <= feetY + 0.02f) continue;  // at or below the feet
                if (box.MinY >= headY) continue;          // above the head

                float nearestX = Math.Clamp(x, box.MinX, box.MaxX);
                float nearestZ = Math.Clamp(z, box.MinZ, box.MaxZ);
                float dx = x - nearestX;
                float dz = z - nearestZ;
                if (dx * dx + dz * dz < radiusSquared) return true;
            }

            for (int i = 0; i < _prisms.Count; i++)
            {
                SolidPrism prism = _prisms[i];
                if (prism.MaxY <= maxTopHeight) continue;   // step-able
                if (prism.MaxY <= feetY + 0.02f) continue;  // at or below the feet
                if (prism.MinY >= headY) continue;          // above the head
                if (CircleOverlapsPrism(x, z, r, radiusSquared, prism)) return true;
            }

            return false;
        }

        /// <summary>
        /// Height of the highest surface under the point that the combatant can
        /// stand on: the terrain cell, or the top of a solid box whose footprint
        /// covers the point and whose top is within step reach of the feet.
        /// </summary>
        public float SupportHeightAt(float x, float z, float feetY, float stepHeight)
        {
            float support = HeightAt(x, z);
            float limit = feetY + MathF.Max(0f, stepHeight);

            for (int i = 0; i < _boxes.Count; i++)
            {
                SolidBox box = _boxes[i];
                if (x < box.MinX || x > box.MaxX || z < box.MinZ || z > box.MaxZ) continue;
                if (box.MaxY <= limit && box.MaxY > support) support = box.MaxY;
            }

            for (int i = 0; i < _prisms.Count; i++)
            {
                SolidPrism prism = _prisms[i];
                if (x < prism.MinX || x > prism.MaxX || z < prism.MinZ || z > prism.MaxZ) continue;
                if (prism.MaxY > limit || prism.MaxY <= support) continue;
                if (PointInPrism(x, z, prism)) support = prism.MaxY;
            }

            return support;
        }

        /// <summary>
        /// Lowest underside of a solid box above the feet at this point, or
        /// positive infinity when the column is open overhead. Used to stop
        /// jetpack thrust at a crane beam or deck underside.
        /// </summary>
        public float CeilingHeightAt(float x, float z, float radius, float feetY)
        {
            float ceiling = float.PositiveInfinity;
            float r = MathF.Max(0f, radius);
            if (r <= 0f) return ceiling;

            float radiusSquared = r * r;
            float minBottom = feetY + 0.01f;
            for (int i = 0; i < _boxes.Count; i++)
            {
                SolidBox box = _boxes[i];
                if (box.MinY <= minBottom || box.MinY >= ceiling) continue;

                float nearestX = Math.Clamp(x, box.MinX, box.MaxX);
                float nearestZ = Math.Clamp(z, box.MinZ, box.MaxZ);
                float dx = x - nearestX;
                float dz = z - nearestZ;
                if (dx * dx + dz * dz < radiusSquared) ceiling = box.MinY;
            }

            for (int i = 0; i < _prisms.Count; i++)
            {
                SolidPrism prism = _prisms[i];
                if (prism.MinY <= minBottom || prism.MinY >= ceiling) continue;
                if (CircleOverlapsPrism(x, z, r, radiusSquared, prism)) ceiling = prism.MinY;
            }

            return ceiling;
        }

        /// <summary>
        /// True when the point is inside terrain or a solid box. Used by the
        /// third-person camera to pull in before clipping through geometry.
        /// </summary>
        public bool IsSolidAt(float x, float y, float z)
        {
            if (y <= HeightAt(x, z)) return true;

            for (int i = 0; i < _boxes.Count; i++)
            {
                SolidBox box = _boxes[i];
                if (x < box.MinX || x > box.MaxX || z < box.MinZ || z > box.MaxZ) continue;
                if (y >= box.MinY && y <= box.MaxY) return true;
            }

            for (int i = 0; i < _prisms.Count; i++)
            {
                SolidPrism prism = _prisms[i];
                if (y < prism.MinY || y > prism.MaxY) continue;
                if (x < prism.MinX || x > prism.MaxX || z < prism.MinZ || z > prism.MaxZ) continue;
                if (PointInPrism(x, z, prism)) return true;
            }

            return false;
        }

        private static bool PointInPrism(float x, float z, SolidPrism prism)
        {
            if (PointInPolygon(x, z, prism.Xz)) return true;
            return DistanceSquaredToPolygon(x, z, prism.Xz) <= 1e-8f;
        }

        private static bool CircleOverlapsPrism(
            float x,
            float z,
            float radius,
            float radiusSquared,
            SolidPrism prism)
        {
            if (x + radius < prism.MinX || x - radius > prism.MaxX ||
                z + radius < prism.MinZ || z - radius > prism.MaxZ) return false;
            if (PointInPolygon(x, z, prism.Xz)) return true;
            return DistanceSquaredToPolygon(x, z, prism.Xz) < radiusSquared;
        }

        private static float DistanceSquaredToPolygon(float x, float z, float[] xz)
        {
            float best = float.PositiveInfinity;
            int count = xz.Length / 2;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                float ax = xz[j * 2];
                float az = xz[j * 2 + 1];
                float bx = xz[i * 2];
                float bz = xz[i * 2 + 1];
                float vx = bx - ax;
                float vz = bz - az;
                float lengthSquared = vx * vx + vz * vz;
                float t = lengthSquared > 1e-12f
                    ? Math.Clamp(((x - ax) * vx + (z - az) * vz) / lengthSquared, 0f, 1f)
                    : 0f;
                float dx = x - (ax + vx * t);
                float dz = z - (az + vz * t);
                float distanceSquared = dx * dx + dz * dz;
                if (distanceSquared < best) best = distanceSquared;
            }
            return best;
        }

        private bool IsHeightfieldBlocked(float x, float z, float radius, float maxStepHeight)
        {
            float r = MathF.Max(0f, radius);
            int firstColumn = Math.Max(0, ColumnIndex(x - r));
            int lastColumn = Math.Min(Columns - 1, ColumnIndex(x + r));
            int firstRow = Math.Max(0, RowIndex(z - r));
            int lastRow = Math.Min(Rows - 1, RowIndex(z + r));

            float radiusSquared = r * r;
            for (int row = firstRow; row <= lastRow; row++)
            {
                float cellMinZ = OriginZ + row * CellSize;
                float nearestZ = Math.Clamp(z, cellMinZ, cellMinZ + CellSize);
                float dz = z - nearestZ;
                int offset = row * Columns;

                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    if (_heights[offset + column] <= maxStepHeight) continue;

                    float cellMinX = OriginX + column * CellSize;
                    float nearestX = Math.Clamp(x, cellMinX, cellMinX + CellSize);
                    float dx = x - nearestX;

                    if (dx * dx + dz * dz < radiusSquared) return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Keeps a circle inside the playable rectangle. Movement no longer
        /// calls this: leaving the arena is allowed and drains health in the
        /// simulation. Kept as a utility for tools and callers that need a
        /// hard boundary.
        /// </summary>
        public void Clamp(ref float x, ref float z, float radius)
        {
            float r = MathF.Max(0f, radius);
            x = Math.Clamp(x, OriginX + r, MaxX - r);
            z = Math.Clamp(z, OriginZ + r, MaxZ - r);
        }

        private bool TryCell(float x, float z, out int column, out int row)
        {
            float fx = (x - OriginX) / CellSize;
            float fz = (z - OriginZ) / CellSize;
            if (fx < 0f || fz < 0f || fx >= Columns || fz >= Rows)
            {
                column = 0;
                row = 0;
                return false;
            }

            column = (int)fx;
            row = (int)fz;
            return true;
        }

        private int ColumnIndex(float x) => (int)MathF.Floor((x - OriginX) / CellSize);
        private int RowIndex(float z) => (int)MathF.Floor((z - OriginZ) / CellSize);
    }
}
