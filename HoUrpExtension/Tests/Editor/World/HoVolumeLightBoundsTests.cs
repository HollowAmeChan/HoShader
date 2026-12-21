using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests.World
{
    public sealed class HoVolumeLightBoundsTests
    {
        [TestCase("BuildShadowBounds", 4, false)]
        [TestCase("BuildLocalShadowBounds", 2, false)]
        [TestCase("BuildShadowBounds", 4, true)]
        [TestCase("BuildLocalShadowBounds", 2, true)]
        public void EachTileCoversAllSoftShadowTapsIncludingEdgesOfAdjacentGroups(string name, int border, bool compact)
        {
            const int width = 79, height = 67, tileSize = 4;
            if (compact && !SystemInfo.IsFormatSupported(GraphicsFormat.R16G16_UNorm, GraphicsFormatUsage.LoadStore))
                Assert.Ignore("Only the float fallback is available on this GPU.");
            int columns = (width + tileSize - 1) / tileSize, rows = (height + tileSize - 1) / tileSize;
            var shader = Resources.Load<ComputeShader>("HoVolumeLightShadowBounds");
            Assert.IsNotNull(shader);
            int kernel = shader.FindKernel(name);
            var depth = new Texture2D(width, height, compact ? TextureFormat.R16 : TextureFormat.RFloat, false, true);
            var format = compact ? GraphicsFormat.R16G16_UNorm : GraphicsFormat.R32G32_SFloat;
            var bounds = new RenderTexture(columns, rows, 0, format) { enableRandomWrite = true };
            try
            {
                var values = new float[width * height];
                var random = new System.Random(6103);
                for (int i = 0; i < values.Length; i++)
                    values[i] = (float)random.NextDouble();
                values[60 * width + 59] = 0;
                values[67 * width - 1] = 1;
                float Depth(int x, int y) => values[Mathf.Clamp(y, 0, height - 1) * width + Mathf.Clamp(x, 0, width - 1)];
                if (compact)
                {
                    var words = new ushort[values.Length];
                    for (int i = 0; i < values.Length; i++)
                    {
                        words[i] = (ushort)Mathf.RoundToInt(values[i] * ushort.MaxValue);
                        values[i] = words[i] / (float)ushort.MaxValue;
                    }
                    depth.SetPixelData(words, 0);
                }
                else
                    depth.SetPixelData(values, 0);
                depth.Apply(false);
                Assert.IsTrue(bounds.Create());
                shader.SetTexture(kernel, "_HoShadowDepth", depth);
                shader.SetTexture(kernel, "_HoShadowBounds", bounds);
                shader.Dispatch(kernel, (columns + 7) / 8, (rows + 7) / 8, 1);
                var request = AsyncGPUReadback.Request(bounds);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError);
                var limits = compact ? default : request.GetData<Vector2>();
                var packed = compact ? request.GetData<ushort>() : default;
                for (int row = 0; row < rows; ++row)
                for (int col = 0; col < columns; ++col)
                {
                    float min = 1, max = 0;
                    for (int y = row * tileSize - border; y < (row + 1) * tileSize + border; ++y)
                    for (int x = col * tileSize - border; x < (col + 1) * tileSize + border; ++x)
                        min = Mathf.Min(min, Depth(x, y));

                    // Fully lit directional samples must keep their original 8x8 tile alignment.
                    int span = border * 2;
                    int originX = col * tileSize / span * span - border;
                    int originY = row * tileSize / span * span - border;
                    for (int y = originY; y < originY + 2 * span; ++y)
                    for (int x = originX; x < originX + 2 * span; ++x)
                        max = Mathf.Max(max, Depth(x, y));
                    int index = row * columns + col;
                    var actual = compact
                        ? new Vector2(packed[index * 2], packed[index * 2 + 1]) / ushort.MaxValue
                        : limits[index];
                    Assert.AreEqual(min, actual.x, $"Min at {col}, {row}");
                    Assert.AreEqual(max, actual.y, $"Max at {col}, {row}");
                }
            }
            finally
            {
                bounds.Release();
                Object.DestroyImmediate(bounds);
                Object.DestroyImmediate(depth);
            }
        }
    }
}
