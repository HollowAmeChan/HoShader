using System.Collections.Generic;
using HoUrpExtension.CharacterSpecialization;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests.Characters
{
    public sealed class HoCharacterBlurTileTests
    {
        [TestCase(false, 0f)]
        [TestCase(false, 19.35f)]
        [TestCase(true, 4.75f)]
        [TestCase(true, 39.5f)]
        [TestCase(true, 95.75f)]
        [TestCase(false, 202f)]
        [TestCase(false, 188.5618f)]
        [TestCase(false, 260.5f)]
        [TestCase(true, 94.28091f)]
        public void EmptyTilesPreserveBothBlurIterations(bool face, float radius)
        {
            const int width = 449, height = 257;
            var owned = new List<Object>();
            T Own<T>(T item) where T : Object { owned.Add(item); return item; }
            RenderTexture Target()
            {
                var target = Own(new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
                Assert.IsTrue(target.Create());
                return target;
            }
            var async = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                string effect = face ? "FaceHairDiffuse" : "SubjectOutline";
                var material = Own(new Material(Resources.Load<Shader>("HoUrpExtension/HoCharacter" + effect)));
                var compute = Resources.Load<ComputeShader>("HoUrpExtension/HoCharacterBlurTiles");
                int kernel = compute.FindKernel(face ? "FaceHair" : "Outline");
                const int tileCols = 32, tileRows = 20; // 4 x 4 clearance values per 64px source block
                var tiles = Own(new RenderTexture(tileCols, tileRows, 0, RenderTextureFormat.RFloat) { enableRandomWrite = true });
                Assert.IsTrue(tiles.Create());
                var mask = Own(new RenderTexture(8, 5, 0, RenderTextureFormat.RFloat) { enableRandomWrite = true });
                Assert.IsTrue(mask.Create());

                Texture2D Source(bool depth)
                {
                    var texture = Own(new Texture2D(width, height, TextureFormat.RGBAHalf, false, true));
                    var pixels = new Color[width * height];
                    // Exercise the last pixel, separate depth data and a partial tile.
                    for (int y = 23; y < 72; ++y)
                    for (int x = 56; x < 87; ++x)
                        pixels[y * width + x + (depth ? 194 : 0)] = new Color(1f, .5f, 2f, .25f);
                    pixels[^1] = Color.white;
                    texture.SetPixels(pixels);
                    texture.Apply(false);
                    return texture;
                }
                var color = Source(false);
                var depth = Source(true);
                compute.SetTexture(kernel, "_HoBlurInput", color);
                if (face) compute.SetTexture(kernel, "_HoBlurDepth", depth);
                compute.SetTexture(kernel, "_HoBlurOccupied", mask);
                compute.Dispatch(kernel, 8, 5, 1);
                int clearance = compute.FindKernel("Clearance");
                compute.SetTexture(clearance, "_HoBlurMask", mask);
                compute.SetTexture(clearance, "_HoCharacterBlurTiles", tiles);
                int range = HoCharacterSpecializationPass.BlurSearchRange(2 * (radius + 2f));
                compute.SetInt("_HoBlurSearchRange", range);
                compute.Dispatch(clearance, (tileCols + 7) / 8, (tileRows + 7) / 8, 1);
                var grid = AsyncGPUReadback.Request(tiles);
                grid.WaitForCompletion();
                Assert.IsFalse(grid.hasError);
                var distance = grid.GetData<float>();
                Assert.AreEqual(0f, distance[(width - 1) / 16 + tileCols * ((height - 1) / 16)]);
                Assert.AreEqual(0f, distance[56 / 16 + tileCols * (23 / 16)]);
                Assert.Greater(distance[0], 0f, "A partially occupied 64px block should retain empty subtiles.");
                Assert.GreaterOrEqual(distance[28], 64f);
                if (face) Assert.AreEqual(0f, distance[250 / 16 + tileCols * (23 / 16)], "Depth-only input was discarded.");

                void Draw(Texture src, Texture z, RenderTexture dst, RenderTexture dstZ, int step, bool skipEmpty)
                {
                    material.SetTexture("_BlitTexture", src);
                    material.SetVector("_BlitTexture_TexelSize", new Vector4(1f / width, 1f / height, width, height));
                    material.SetVector("_BlitScaleBias", new Vector4(1, 1, 0, 0));
                    material.SetTexture("_HoCharacterBlurTiles", tiles);
                    if (face) material.SetTexture("_HoExtCharacterFaceHairDiffuseDepthTexture", z);
                    float reach = skipEmpty ? (step + 1) * (radius + 2f) : 0;
                    material.SetVector("_HoCharacter" + effect + "BlurParams", new Vector4(radius, step * 1.61803399f, 2, reach));
                    using var cmd = new CommandBuffer();
                    if (face)
                        cmd.SetRenderTarget(new RenderTargetIdentifier[] { dst, dstZ }, BuiltinRenderTextureType.None);
                    else
                        cmd.SetRenderTarget(dst);
                    cmd.DrawProcedural(Matrix4x4.identity, material, 1, MeshTopology.Triangles, 3);
                    Graphics.ExecuteCommandBuffer(cmd);
                }

                uint[] Read(RenderTexture target)
                {
                    var request = AsyncGPUReadback.Request(target);
                    request.WaitForCompletion();
                    Assert.IsFalse(request.hasError);
                    return request.GetData<uint>().ToArray();
                }

                var temp = Target();
                var tempDepth = Target();
                var output = Target();
                var outputDepth = Target();
                uint[] Blur(bool skipEmpty)
                {
                    Draw(color, depth, temp, tempDepth, 0, skipEmpty);
                    Draw(temp, tempDepth, output, outputDepth, 1, skipEmpty);
                    var data = new List<uint>(Read(output));
                    if (face) data.AddRange(Read(outputDepth));
                    return data.ToArray();
                }

                var expected = Blur(false);
                var actual = Blur(true);
                Assert.IsTrue(System.Array.Exists(expected, x => x != 0));
                for (int i = 0; i < expected.Length; ++i)
                    if (actual[i] != expected[i]) Assert.Fail($"Blur mismatch at word {i}");
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                foreach (var item in owned) Object.DestroyImmediate(item);
            }
        }
    }
}