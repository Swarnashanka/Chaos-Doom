#nullable enable
using System;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// Coarse solid-surface grid used by the authoritative movement simulation.
    /// Each cell stores the height of the top of solid geometry (0 is the arena
    /// floor). A cell whose top is above a combatant's feet blocks horizontal
    /// movement, so containers and pillars are solid while still being
    /// climbable with the jetpack. <see cref="Clamp"/> keeps combatants inside
    /// the playable rectangle.
    ///
    /// The grid is deliberately engine-independent: the Unity bootstrap bakes
    /// it from the Riftyard renderers, while tests build tiny grids by hand.
    /// </summary>
    public sealed class WorldGrid
    {
        public float OriginX { get; }
        public float OriginZ { get; }
        public float CellSize { get; }
        public int Columns { get; }
        public int Rows { get; }
        public float DefaultHeight { get; }

        private readonly float[] _heights;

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
            if (height <= DefaultHeight) return;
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
        /// True when the circle overlaps any cell whose surface is higher than
        /// <paramref name="maxStepHeight"/> (the height a combatant can step onto).
        /// </summary>
        public bool IsBlocked(float x, float z, float radius, float maxStepHeight)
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

        /// <summary>Keeps a combatant circle inside the playable rectangle.</summary>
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
