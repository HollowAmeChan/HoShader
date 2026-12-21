using System;
using System.IO;
using HoUrpExtension.Spatial;
using UnityEngine;

namespace HoUrpExtension.Editor.Spatial
{
    // Offline, one subdivision only. The runtime looks up a page and at most one atlas sample.
    internal sealed class HoVisibilityPacker
    {
        private readonly Vector3Int size, pages;
        private readonly long budget;
        private readonly uint[] table;
        private readonly MemoryStream small = new(), large = new();
        private HoSpatialLayout layout = new() { sparse = true };

        private HoVisibilityPacker(Vector3Int size, long budget)
        {
            this.size = size;
            this.budget = budget;
            pages = HoSpatialLayout.PageSize(size);
            CheckBudget();
            table = new uint[pages.x * pages.y * pages.z];
        }

        private void CheckBudget()
        {
            long bytes = layout.Bytes(size);
            if (bytes == 0 || bytes > budget)
                throw new InvalidOperationException("分块后仍超过 32 MiB，请增大格距、缩小区域或减少背景灯。已保留原来的烘焙。");
        }

        internal static byte[] Pack(Vector3Int size, long budget, Func<int, int, byte[]> capture, out HoSpatialLayout layout)
        {
            var packer = new HoVisibilityPacker(size, budget);
            // Bound temporary storage. Adjacent slabs sample the same plane at exactly the same lattice positions.
            int rows = Math.Max(1, (8 * 1024 * 1024 / (size.x * size.y) - 1) / 8);
            for (int k = 0; k < packer.pages.z; k += rows)
            {
                int start = k * 8, count = Math.Min(size.z - start, rows * 8 + 1);
                byte[] slab = capture(start, count);
                if (slab.Length != size.x * size.y * count) throw new InvalidDataException("遮挡切片长度不正确。");
                for (int z = k; z < Math.Min(packer.pages.z, k + rows); z++)
                for (int y = 0; y < packer.pages.y; y++)
                for (int x = 0; x < packer.pages.x; x++)
                    packer.AddPage(slab, start, x, y, z);
            }
            layout = packer.layout;
            var payload = new byte[layout.Bytes(size)];
            int offset = layout.TableBytes(size);
            Buffer.BlockCopy(packer.table, 0, payload, 0, offset);
            WriteAtlas(payload, offset, packer.small, layout.smallCount, 5, 0);
            WriteAtlas(payload, offset, packer.large, layout.largeCount, 9, layout.Split);
            return payload;
        }

        private void AddPage(byte[] slab, int start, int i, int j, int k)
        {
            int x = i * 8, y = j * 8, z = k * 8;
            int page = (k * pages.y + j) * pages.x + i;
            uint mixed = 0, lit = 0;
            int n = 0;
            for (int child = 0; child < 8; child++)
            {
                int a = x + (child & 1) * 4, b = y + (child & 2) * 2, c = z + (child & 4);
                if (a >= size.x || b >= size.y || c >= size.z) continue;
                int value = Constant(slab, start, a, b, c);
                if (value == 255) lit |= 1u << child;
                else if (value < 0)
                {
                    mixed |= 1u << child;
                    n++;
                }
            }
            // Six 5³ bricks cost more than a single 9³ parent. Preserve all shared border texels.
            if (n >= 6 || layout.smallCount + n > HoSpatialLayout.MaxIndex)
            {
                table[page] = ((uint)layout.largeCount++ << 16) | HoSpatialLayout.WholePage;
                CheckBudget();
                Store(large, slab, start, x, y, z, 9);
                return;
            }
            table[page] = mixed | (lit << 8);
            if (n == 0) return;
            table[page] |= (uint)layout.smallCount << 16;
            layout.smallCount += n;
            CheckBudget();
            for (int child = 0; child < 8; child++)
                if ((mixed & (1u << child)) != 0)
                    Store(small, slab, start, x + (child & 1) * 4, y + (child & 2) * 2, z + (child & 4), 5);
        }

        // A block is constant only if every sample contributing to interpolation agrees.
        private int Constant(byte[] data, int start, int x, int y, int z)
        {
            int value = data[((z - start) * size.y + y) * size.x + x];
            if (value != 0 && value != 255) return -1;
            int width = Math.Min(5, size.x - x);
            for (int k = z; k < Math.Min(size.z, z + 5); k++)
            for (int j = y; j < Math.Min(size.y, y + 5); j++)
            {
                int first = ((k - start) * size.y + j) * size.x + x;
                for (int t = first; t < first + width; t++)
                    if (data[t] != value) return -1;
            }
            return value;
        }

        private void Store(Stream output, byte[] data, int start, int x, int y, int z, int width)
        {
            int n = Math.Min(width, size.x - x);
            for (int k = z; k < z + width; k++)
            for (int j = y; j < y + width; j++)
            {
                int offset = ((Math.Min(size.z - 1, k) - start) * size.y + Math.Min(size.y - 1, j)) * size.x + x;
                output.Write(data, offset, n);
                for (int i = n; i < width; i++) output.WriteByte(data[offset + n - 1]);
            }
        }

        private static void WriteAtlas(byte[] payload, int offset, MemoryStream source, int count, int width, int split)
        {
            var bytes = source.GetBuffer();
            int index = 0;
            for (int i = 0; i < count; i++)
            for (int z = 0; z < width; z++)
            for (int y = 0; y < width; y++)
            {
                int address = HoSpatialLayout.Address(i, width, split, 0, y, z);
                Buffer.BlockCopy(bytes, index, payload, offset + address, width);
                index += width;
            }
        }
    }
}
