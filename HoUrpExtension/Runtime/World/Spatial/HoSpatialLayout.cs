using System;
using UnityEngine;

namespace HoUrpExtension.Spatial
{
    // A page covers 8 interpolation intervals per axis. Its eight children cover
    // 4 intervals each. Both include the final sample shared with their neighbour.
    [Serializable]
    internal struct HoSpatialLayout
    {
        internal const int Width = 180; // common multiple of 5 and 9
        internal const uint WholePage = 0xffff;
        internal const int MaxIndex = 65535;
        public bool sparse;
        public int smallCount, largeCount;
        internal readonly int Split => (smallCount + 1295) / 1296 * 5;
        internal readonly int Depth => Math.Max(1, Split + (largeCount + 399) / 400 * 9);

        internal static Vector3Int PageSize(Vector3Int n) => new(
            Math.Max(1, (n.x + 6) / 8), Math.Max(1, (n.y + 6) / 8), Math.Max(1, (n.z + 6) / 8));

        internal readonly int TableBytes(Vector3Int size)
        {
            if (!sparse) return 0;
            var pages = PageSize(size);
            return pages.x * pages.y * pages.z * sizeof(uint);
        }

        internal readonly Vector3Int TextureSize(Vector3Int grid) => sparse ? new Vector3Int(Width, Width, Depth) : grid;

        internal readonly long Bytes(Vector3Int size)
        {
            if (size.x < 1 || size.y < 1 || size.z < 1 || size.x > 2048 || size.y > 2048 || size.z > 2048 ||
                smallCount < 0 || largeCount < 0 || smallCount > MaxIndex || largeCount > MaxIndex)
                return 0;
            if (!sparse) return (long)size.x * size.y * size.z;
            return TableBytes(size) + (long)Width * Width * Depth;
        }

        internal static int Address(int index, int width, int split, int x, int y, int z)
        {
            int columns = Width / width;
            int px = (index % columns) * width + x;
            int py = (index / columns % columns) * width + y;
            int pz = (index / (columns * columns)) * width + split + z;
            return (pz * Width + py) * Width + px;
        }

        #if UNITY_EDITOR
        // Read an authored sample for inspector slices and CPU validation, including the last border.
        internal readonly byte Sample(byte[] data, Vector3Int size, int x, int y, int z)
        {
            if (!sparse) return data[(z * size.y + y) * size.x + x];
            var pages = PageSize(size);
            int i = Math.Min(x / 8, pages.x - 1), j = Math.Min(y / 8, pages.y - 1), k = Math.Min(z / 8, pages.z - 1);
            uint key = BitConverter.ToUInt32(data, ((k * pages.y + j) * pages.x + i) * 4);
            int index = (int)(key >> 16);
            int start = TableBytes(size);
            x -= i * 8;
            y -= j * 8;
            z -= k * 8;
            if ((key & WholePage) == WholePage)
                return data[start + Address(index, 9, Split, x, y, z)];
            int a = x >= 4 && i * 8 + 5 < size.x ? 1 : 0;
            int b = y >= 4 && j * 8 + 5 < size.y ? 1 : 0;
            int c = z >= 4 && k * 8 + 5 < size.z ? 1 : 0;
            uint mask = 1u << (a + 2 * b + 4 * c);
            if ((key & mask) == 0) return (byte)((key & (mask << 8)) == 0 ? 0 : 255);
            for (uint bits = key & (mask - 1); bits != 0; bits &= bits - 1) index++;
            return data[start + Address(index, 5, 0, x - a * 4, y - b * 4, z - c * 4)];
        }
        #endif
    }
}
