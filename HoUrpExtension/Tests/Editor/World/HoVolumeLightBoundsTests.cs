using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests.World
{
    public sealed class HoVolumeLightBoundsTests
    {
        [Test]
        public void EachTileCoversAllSoftShadowTapsIncludingEdgesOfAdjacentGroups()
        {
            const int width = 79, height = 67;
            const int columns = (width + 7) / 8, rows = (height + 7) / 8;
            var shader = Resources.Load<ComputeShader>("HoVolumeLightShadowBounds");
            Assert.IsNotNull(shader);
            int kernel = shader.FindKernel("BuildShadowBounds");
            var depth = new Texture2D(width, height, TextureFormat.RFloat, false, true);
            var bounds = new RenderTexture(columns, rows, 0, RenderTextureFormat.RGFloat) { enableRandomWrite = true };
            try
            {
                var values = new float[width * height];
                for (int i = 0; i < values.Length; i++)
                    values[i] = (i + 1f) / (values.Length + 1f);
                values[60 * width + 59] = 0;
                values[67 * width - 1] = 1;
                depth.SetPixelData(values, 0);
                depth.Apply(false);
                Assert.IsTrue(bounds.Create());
                shader.SetTexture(kernel, "_HoShadowDepth", depth);
                shader.SetTexture(kernel, "_HoShadowBounds", bounds);
                shader.Dispatch(kernel, (columns + 7) / 8, (rows + 7) / 8, 1);
                var request = AsyncGPUReadback.Request(bounds);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError);
                var limits = request.GetData<Vector2>();
                for (int row = 0; row < rows; ++row)
                for (int col = 0; col < columns; ++col)
                {
                    float min = 1, max = 0;
                    for (int y = 8 * row - 4; y < 8 * row + 12; ++y)
                    for (int x = 8 * col - 4; x < 8 * col + 12; ++x)
                    {
                        float value = values[Mathf.Clamp(y, 0, height - 1) * width + Mathf.Clamp(x, 0, width - 1)];
                        min = Mathf.Min(min, value);
                        max = Mathf.Max(max, value);
                    }
                    var actual = limits[row * columns + col];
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
