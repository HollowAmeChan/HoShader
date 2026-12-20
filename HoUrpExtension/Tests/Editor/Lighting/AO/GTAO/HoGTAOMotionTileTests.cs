using HoUrpExtension.GTAO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests
{
    public sealed class HoGTAOMotionTileTests
    {
        private ComputeShader shader;

        [SetUp]
        public void SetUp()
        {
            shader = Resources.Load<ComputeShader>("HoUrpExtension/HoGTAOMotionTiles");
            Assert.IsNotNull(shader);
        }

        private static Vector4[] ReadEntries(RenderTexture output)
        {
            var read = AsyncGPUReadback.Request(output);
            read.WaitForCompletion();
            Assert.IsFalse(read.hasError);
            return read.GetData<Vector4>().ToArray();
        }

        private static float[] ReadTiles(RenderTexture output) =>
            System.Array.ConvertAll(ReadEntries(output), v => v.x);

        [Test]
        public void ClassifyUsesBothSourcesAndClearsPartialEdgeTiles()
        {
            const int width = 257, height = 129;
            int kernel = shader.FindKernel("Classify");
            var vectors = new Texture2D(width, height, TextureFormat.RGFloat, false, true);
            var mask = new Texture2D(width, height, TextureFormat.RGFloat, false, true);
            var delta = new Texture2D(width, height, TextureFormat.RGFloat, false, true);
            var output = new RenderTexture(3, 2, 0, RenderTextureFormat.ARGBFloat) { enableRandomWrite = true };
            try
            {
                Assert.IsTrue(output.Create());
                var v = new Vector2[width * height];
                var m = new Vector2[v.Length];
                var d = new Vector2[v.Length];
                v[7] = new Vector2(-.4f, 0);
                m[188] = new Vector2(0, -.25f);
                v[^1] = new Vector2(0, .1f);
                m[width * 128] = new Vector2(1e-6f, 0);
                d[188] = new Vector2(0, .00018f);
                d[width * 128] = new Vector2(0, -.00019f);
                void Check(float[] expected)
                {
                    vectors.SetPixelData(v, 0);
                    mask.SetPixelData(m, 0);
                    delta.SetPixelData(d, 0);
                    vectors.Apply(false);
                    mask.Apply(false);
                    delta.Apply(false);
                    shader.SetTexture(kernel, "_MotionVectorTexture", vectors);
                    shader.SetTexture(kernel, "_HoGTAOMotionMask", mask);
                    shader.SetTexture(kernel, "_HoGTAOMotionDelta", delta);
                    shader.SetTexture(kernel, "_HoGTAOMotionTiles", output);
                    shader.Dispatch(kernel, 3, 2, 1);
                    CollectionAssert.AreEqual(expected, ReadTiles(output));
                }

                // Even a single pixel in the bottom-right tile can affect
                // the three adjacent tiles through bilinear interpolation.
                Check(new float[] { 2, 1, 1, 2, 1, 1 });
                System.Array.Clear(v, 0, v.Length);
                System.Array.Clear(m, 0, m.Length);
                Check(new float[6]);
                v[127] = new Vector2(.01f, 0);
                Check(new float[] { 1, 1, 0, 0, 0, 0 });
                var range = ReadEntries(output);
                Assert.AreEqual(.01f, range[0].w, 1e-6f);
                Assert.AreEqual(.01f, range[1].w, 1e-6f);
                Assert.AreEqual(0, range[2].w);
                System.Array.Fill(v, new Vector2(-.04f, .01f));
                Check(new float[] { 1, 1, 1, 1, 1, 1 });
                Assert.AreEqual(new Vector4(1, -.04f, .01f, 0), ReadEntries(output)[0]);
                m[128] = new Vector2(.2f, 0);
                Check(new float[] { 1, 1, 1, 1, 1, 1 });
                Assert.Greater(ReadEntries(output)[0].w, 1f, "A zero object delta must block coherent-screen reuse.");
                System.Array.Clear(v, 0, v.Length);
                d[128] = new Vector2(0, .001f);
                Check(new float[] { 2, 2, 0, 0, 0, 0 });
            }
            finally
            {
                output.Release();
                Object.DestroyImmediate(output);
                Object.DestroyImmediate(vectors);
                Object.DestroyImmediate(mask);
                Object.DestroyImmediate(delta);
            }
        }

        [Test]
        public void ReuseRequiresAnEntireUnchangedPeriodInEachTile()
        {
            const int width = 136, count = width * width;
            int kernel = shader.FindKernel("ClassifyHistory");
            var motion = new Texture2D(width, width, TextureFormat.RGFloat, false, true);
            var normals = new Texture2D(width, width, TextureFormat.RGBAHalf, false, true);
            var depth = new Texture2D(width, width, TextureFormat.RFloat, false, true);
            var output = new RenderTexture(2, 2, 0, RenderTextureFormat.ARGBFloat) { enableRandomWrite = true };
            using var geometry = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count + 4, 12);
            try
            {
                Assert.IsTrue(output.Create());
                var v = new Vector2[count];
                var z = new float[count];
                z[127] = .5f;
                var n = new Color[count];
                n[128].b = .5f;
                void Upload()
                {
                    motion.SetPixelData(v, 0);
                    motion.Apply(false);
                    depth.SetPixelData(z, 0);
                    depth.Apply(false);
                    normals.SetPixels(n);
                    normals.Apply(false);
                }
                Upload();
                shader.SetTexture(kernel, "_MotionVectorTexture", motion);
                shader.SetTexture(kernel, "_HoGTAOMotionMask", motion);
                shader.SetTexture(kernel, "_HoGTAOMotionDelta", motion);
                shader.SetTexture(kernel, "_HoGTAODepthMip0", depth);
                shader.SetTexture(kernel, "_HoGeometryBufferNormalDepthTexture", normals);
                shader.SetTexture(kernel, "_HoGTAOMotionTiles", output);
                shader.SetBuffer(kernel, "_HoGTAOPreviousGeometry", geometry);
                void Classify(bool reset = false)
                {
                    shader.SetInt("_HoGTAOResetTiles", reset ? 1 : 0);
                    shader.Dispatch(kernel, 2, 2, 1);
                }

                Classify(true);
                for (int i = 1; i < HoGTAOPhaseHistory.Period; ++i) Classify();
                CollectionAssert.AreEqual(new float[4], ReadTiles(output));
                Classify();
                CollectionAssert.AreEqual(new float[] { -1, -1, -1, -1 }, ReadTiles(output));
                z[127] = .50000006f; // One FP32 step
                n[128].b = .50048828125f; // One FP16 step
                v[^1].x = .1f;
                Upload();
                Classify();
                CollectionAssert.AreEqual(new float[] { 0, 0, -1, 1 }, ReadTiles(output));
                v[^1].x = 0;
                Upload();
                Classify(true);
                CollectionAssert.AreEqual(new float[4], ReadTiles(output));
            }
            finally
            {
                output.Release();
                Object.DestroyImmediate(output);
                Object.DestroyImmediate(motion);
                Object.DestroyImmediate(normals);
                Object.DestroyImmediate(depth);
            }
        }

        [Test]
        public void APhaseWritePreservesTheOtherElevenSlices()
        {
            int kernel = shader.FindKernel("StorePhase");
            const int size = 32;
            var input = new Texture2D(size, size, TextureFormat.R8, false, true);
            var phases = new RenderTexture(size, size, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
            {
                dimension = TextureDimension.Tex2DArray, volumeDepth = HoGTAOPhaseHistory.Period,
                enableRandomWrite = true
            };
            try
            {
                Assert.IsTrue(phases.Create());
                var bytes = new byte[size * size];
                shader.SetTexture(kernel, "_HoGTAOPhases", phases);
                for (int i = 0; i <= phases.volumeDepth; ++i)
                {
                    System.Array.Fill(bytes, (byte)(i + 1));
                    input.SetPixelData(bytes, 0);
                    input.Apply(false);
                    shader.SetInt("_HoGTAOPhase", i % phases.volumeDepth);
                    shader.SetTexture(kernel, "_HoGTAOCurrentTex", input);
                    shader.Dispatch(kernel, size / 8, size / 8, 1);
                }
                var read = AsyncGPUReadback.Request(phases, 0, TextureFormat.R8);
                read.WaitForCompletion();
                Assert.IsFalse(read.hasError);
                for (int i = 0; i < phases.volumeDepth; ++i)
                {
                    System.Array.Fill(bytes, (byte)(i == 0 ? phases.volumeDepth + 1 : i + 1));
                    CollectionAssert.AreEqual(bytes, read.GetData<byte>(i).ToArray());
                }
            }
            finally
            {
                phases.Release();
                Object.DestroyImmediate(phases);
                Object.DestroyImmediate(input);
            }
        }

        [Test]
        public void PhaseHistoryRestartsOnGapsCameraOrTraceChangesAndReleasesIdleResources()
        {
            var go = new GameObject("GTAO test view");
            using var history = new HoGTAOHistory();
            try
            {
                var camera = go.AddComponent<Camera>();
                var view = Matrix4x4.identity;
                var settings = new HoGTAOSettings();
                var cache = history.PhaseHistory;
                int frame = 0;
                bool Tick(int width = 16) => cache.Prepare(++frame, width, 16, 1, camera, view,
                    camera.projectionMatrix, Vector4.one, settings);
                void Settle()
                {
                    for (int i = 0; i < 3; ++i) Assert.IsFalse(Tick());
                    Assert.IsTrue(Tick());
                    Assert.IsTrue(cache.ResetTiles);
                    Assert.IsTrue(Tick());
                    Assert.IsFalse(cache.ResetTiles);
                }
                Settle();
                frame++;
                Settle();
                view.m03 = 1e-8f;
                Settle();
                camera.fieldOfView += 1f;
                Settle();
                settings.thickness += .1f;
                Settle();
                cache.Phases.rt.Release();
                Assert.IsTrue(Tick());
                Assert.IsTrue(cache.ResetTiles);
                for (int i = 0; i < HoGTAOPhaseHistory.Period; ++i)
                {
                    view.m03 += .01f;
                    Assert.IsFalse(Tick());
                }
                Assert.IsNull(cache.Geometry);
                Assert.IsNull(cache.Phases);
                frame++;
                Settle();
                Assert.IsFalse(Tick(15));
                Assert.IsNull(cache.Phases);
                Settle();
                cache.ReleaseIfIdle(frame + HoGTAOPhaseHistory.Period);
                Assert.IsNull(cache.Phases);
                frame += HoGTAOPhaseHistory.Period;
                Settle();
                settings.debugMode = HoGTAODebugMode.Motion;
                Assert.IsFalse(Tick());
                Assert.IsNull(cache.Geometry);
                settings.debugMode = HoGTAODebugMode.Off;
                Settle();
                history.Invalidate();
                Assert.IsNull(cache.Geometry);
                Assert.IsNull(cache.Phases);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}