using System;
using System.Collections.Generic;
using System.Threading;
using HoUrpExtension.Atmosphere;
using HoUrpExtension.Editor.Spatial;
using HoUrpExtension.Spatial;
using HoUrpExtension.VolumeLight;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests.World
{
    public sealed class HoSpatialTests
    {
        private readonly List<Object> objects = new();
        private Light lamp;

        private T Own<T>(T value) where T : Object
        {
            objects.Add(value);
            return value;
        }

        [SetUp]
        public void SetUp()
        {
            lamp = Own(new GameObject("Test lamp")).AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.spotAngle = 68;
            lamp.range = 5;
            lamp.shadows = LightShadows.Soft;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
                if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void BakingAndSamplingRequireSeparateOptIns()
        {
            var volume = Own(ScriptableObject.CreateInstance<HoAtmosphereVolume>());
            var source = lamp.gameObject.AddComponent<HoVolumeLightSource>();
            Assert.IsFalse(volume.bakedVisibility.value);
            Assert.IsFalse(volume.bakedVisibility.overrideState);
            Assert.AreEqual(HoVolumeLightOcclusion.Realtime, source.occlusion);
            Assert.IsNull(HoVisibilityPlan.Exclusion(source));
            source.beamAngle = 1;
            Assert.IsNotNull(HoVisibilityPlan.Exclusion(source));
            source.beamAngle = 0;
            lamp.spotAngle = 2;
            Assert.IsNotNull(HoVisibilityPlan.Exclusion(source));
            lamp.spotAngle = 65;
            lamp.cookie = Texture2D.whiteTexture;
            Assert.IsNotNull(HoVisibilityPlan.Exclusion(source));
            lamp.cookie = null;
            lamp.gameObject.AddComponent<Animator>();
            Assert.IsNotNull(HoVisibilityPlan.Exclusion(source));
        }

        [TestCase(LightType.Point, 60)]
        [TestCase(LightType.Spot, 4)]
        [TestCase(LightType.Spot, 65)]
        [TestCase(LightType.Spot, 160)]
        public void CropContainsTheLitRegionUnderRotatedScaledParents(LightType type, float angle)
        {
            lamp.type = type;
            lamp.spotAngle = angle;
            var matrix = Matrix4x4.TRS(new Vector3(80, -3, 7), Quaternion.Euler(23, 41, -12), new Vector3(-2, 1, .5f)) *
                Matrix4x4.Rotate(Quaternion.Euler(24, 18, 11));
            var size = new Vector3(7, 9, 8);
            var inverse = matrix.inverse;
            lamp.transform.SetPositionAndRotation(matrix.MultiplyPoint3x4(new Vector3(-.8f, 0, 1)), Quaternion.Euler(12, -83, 6));
            Assert.IsTrue(HoSpatialGrid.TryCreate(matrix, size, .125f, lamp, out var grid));
            int tested = 0;
            for (int azimuth = 0; azimuth < 360; azimuth += 13)
            for (int polar = 0; polar <= 8; polar++)
            for (int radial = 0; radial <= 10; radial++)
            {
                float degrees = (type == LightType.Point ? 180 : angle * .5f) * polar / 8;
                var direction = lamp.transform.rotation * Quaternion.Euler(0, 0, azimuth) *
                    Quaternion.Euler(degrees, 0, 0) * Vector3.forward;
                var p = inverse.MultiplyPoint3x4(lamp.transform.position + direction * (lamp.range * radial / 10));
                if (!new Bounds(Vector3.zero, size).Contains(p)) continue;
                var uvw = Vector3.Scale(p - grid.origin, grid.InverseSize);
                Assert.IsTrue(uvw.x >= 0 && uvw.y >= 0 && uvw.z >= 0 && uvw.x <= 1 && uvw.y <= 1 && uvw.z <= 1);
                tested++;
            }
            Assert.Greater(tested, 250);
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(.125f, grid.step[i] * ((Vector3)matrix.GetColumn(i)).magnitude, 1e-5f);
        }

        [Test]
        public void RejectsInvalidAndDisjointGridsBeforeAllocation()
        {
            bool Try(Matrix4x4 trs, float spacing) => HoSpatialGrid.TryCreate(trs, Vector3.one * 10, spacing, lamp, out _);
            Assert.IsFalse(Try(Matrix4x4.zero, 1));
            Assert.IsFalse(Try(Matrix4x4.identity, float.NaN));
            Assert.IsFalse(Try(Matrix4x4.identity, 1e-5f));
            lamp.transform.position = Vector3.forward * 20;
            Assert.IsFalse(Try(Matrix4x4.identity, 1));
            lamp.type = LightType.Directional;
            Assert.IsFalse(Try(Matrix4x4.identity, 1));
        }

        private HoSpatialBake MakeBake(out byte[] bytes)
        {
            var asset = Own(ScriptableObject.CreateInstance<HoSpatialBake>());
            asset.regionSize = Vector3.one * 12;
            asset.localToWorld = Matrix4x4.identity;
            asset.spacing = .25f;
            asset.version = HoSpatialBake.CurrentVersion;
            Assert.IsTrue(HoSpatialGrid.TryCreate(asset.localToWorld, asset.regionSize, asset.spacing, lamp, out var grid));
            bytes = new byte[grid.Bytes];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(i % 256);
            asset.fields = new[] { new HoSpatialBake.Field(lamp, 512, grid, "test", bytes) };
            return asset;
        }

        [Test]
        public void LosslessRoundTripRejectsWrongLengthChecksumAndOverBudget()
        {
            var asset = MakeBake(out var raw);
            var field = asset.fields[0];
            Assert.IsTrue(asset.WithinBudget());
            var decoded = field.Unpack();
            CollectionAssert.AreEqual(raw, decoded);
            Assert.IsTrue(field.Verify(decoded));
            decoded[0] ^= 1;
            Assert.IsFalse(field.Verify(decoded));
            field.packed = Array.Empty<byte>();
            Assert.IsFalse(field.IsComplete(field.grid));
            Assert.IsNull(field.Unpack());
            field.grid.count = new Vector3Int(512, 512, 256);
            Assert.IsFalse(asset.WithinBudget());
            Assert.IsFalse(asset.Matches(Matrix4x4.identity, asset.regionSize, asset.spacing, false));
        }

        [Test]
        public void ChangesToPhotometryStayLiveButShapeAndBiasInvalidate()
        {
            var asset = MakeBake(out _);
            var field = asset.fields[0];
            lamp.color = Color.blue;
            lamp.intensity = 0;
            lamp.shadowStrength = .35f;
            lamp.innerSpotAngle = 23;
            Assert.IsTrue(field.Matches(lamp, 512));
            Assert.IsFalse(field.Matches(lamp, 256));
            lamp.transform.position = Vector3.up;
            Assert.IsFalse(field.Matches(lamp, 512));
            lamp.transform.position = Vector3.zero;
            lamp.spotAngle += 5;
            Assert.IsFalse(field.Matches(lamp, 512));
            lamp.spotAngle = field.angle;
            lamp.shadowBias += .01f;
            Assert.IsFalse(field.Matches(lamp, 512));
            Assert.IsFalse(asset.Matches(Matrix4x4.Translate(Vector3.right), asset.regionSize, asset.spacing, false));
            Assert.IsFalse(asset.Matches(Matrix4x4.identity, asset.regionSize, .5f, false));
            Assert.IsFalse(asset.Matches(Matrix4x4.identity, asset.regionSize, asset.spacing, true));
            asset.version++;
            Assert.IsFalse(asset.Matches(Matrix4x4.identity, asset.regionSize, asset.spacing, false));
        }

        [Test]
        public void BuildValidationFindsOnlySelectedFixedCastersWithoutNeedingAnyLight()
        {
            var region = Own(new GameObject("Region")).AddComponent<HoAtmosphereRegion>();
            var root = Own(new GameObject("Scenery")).transform;
            var mesh = Own(GameObject.CreatePrimitive(PrimitiveType.Cube)).GetComponent<MeshRenderer>();
            mesh.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            mesh.transform.SetParent(root, false);
            var other = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var moving = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            moving.transform.SetParent(root, false);
            moving.AddComponent<Animator>();
            var disabled = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            disabled.transform.SetParent(root, false);
            disabled.SetActive(false);
            var actor = Own(new GameObject("Actor"));
            actor.AddComponent<SkinnedMeshRenderer>();
            actor.transform.SetParent(root, false);
            region.staticRoots = new[] { root, mesh.transform };
            var list = new List<MeshRenderer>();
            var skipped = new List<string>();
            Assert.IsNull(HoVisibilityPlan.CollectCasters(region, list, skipped));
            CollectionAssert.AreEqual(new[] { mesh }, list);
            Assert.AreEqual(3, skipped.Count);
            Assert.IsFalse(list.Contains(other.GetComponent<MeshRenderer>()));
            region.staticRoots = new Transform[] { null };
            Assert.IsNotNull(HoVisibilityPlan.CollectCasters(region, new List<MeshRenderer>()));
            region.spatial = null;
            Assert.IsFalse(HoVisibilityValidation.Current(region));
        }

        [Test]
        public void VisibilityIsBorrowedOnlyByMatchingCamerasAndReleasedWithTheRegion()
        {
            if (!SystemInfo.supports3DTextures) Assert.Ignore("Requires 3D textures.");
            var blocker = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var region = Own(new GameObject("Visibility region")).AddComponent<HoAtmosphereRegion>();
            region.staticRoots = new[] { blocker.transform };
            region.spatial = new HoSpatialBinding
            {
                asset = MakeBake(out _), roots = region.staticRoots, lights = new[] { lamp },
                casters = new[] { new HoSpatialBinding.Caster(blocker.GetComponent<MeshRenderer>()) }
            };
            IHoSpatialSource source = region;
            var cache = source.VisibilityCache;
            var resources = new HoSpatialResources();
            var graph = new RenderGraph("Baked visibility import");
            var command = new CommandBuffer();
            bool recording = false;
            try
            {
                object parameters = new RenderGraphParameters { commandBuffer = command };
                typeof(RenderGraphParameters).GetField("invalidContextForTesting",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(parameters, true);
                graph.BeginRecording((RenderGraphParameters)parameters);
                recording = true;

                resources.Publish(source);
                Assert.IsFalse(resources.TryImport(graph, lamp, 256, out _));
                Assert.IsFalse(cache.Loading);
                Assert.IsFalse(resources.TryImport(graph, lamp, 512, out _));
                Assert.IsTrue(cache.Loading);
                RTHandle handle = null;
                Assert.IsTrue(SpinWait.SpinUntil(() => (handle = cache.Acquire(region.spatial.asset, 0)) != null, 3000));
                // Keep one camera on realtime even if decompression completes while recording it.
                Assert.IsFalse(resources.TryImport(graph, lamp, 512, out _));
                resources.Reset();
                Assert.IsFalse(resources.TryImport(graph, lamp, 512, out _));
                resources.Publish(source);
                Assert.IsTrue(resources.TryImport(graph, lamp, 512, out var view));
                Assert.IsTrue(view.texture.IsValid());
                Assert.IsTrue(resources.TryImport(graph, lamp, 512, out var again));
                Assert.AreEqual(view.texture, again.texture);

                var texture = handle.externalTexture;
                Object.DestroyImmediate(region.gameObject);
                Assert.IsTrue(texture == null);
                Assert.IsFalse(resources.TryImport(graph, lamp, 512, out _));
            }
            finally
            {
                if (recording) graph.ResetGraphAndLogException(new OperationCanceledException("Recording-only visibility validation"));
                graph.Cleanup();
                command.Release();
            }
        }

        [Test]
        public void GeometryAndPropertyOverridesCannotReuseStaleVisibility()
        {
            var blocker = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var mesh = blocker.GetComponent<MeshRenderer>();
            var roots = new[] { blocker.transform };
            var binding = new HoSpatialBinding
            {
                asset = MakeBake(out _), roots = roots, lights = new[] { lamp },
                casters = new[] { new HoSpatialBinding.Caster(mesh) }
            };
            Assert.IsTrue(binding.Matches(roots));
            Assert.IsFalse(binding.Matches(new[] { lamp.transform }));
            blocker.transform.position = Vector3.up;
            Assert.IsFalse(binding.Matches(roots));
            blocker.transform.position = Vector3.zero;
            mesh.enabled = false;
            Assert.IsFalse(binding.Matches(roots));
            mesh.enabled = true;
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Cutoff", .2f);
            mesh.SetPropertyBlock(block);
            binding.InspectOverrides();
            Assert.IsFalse(binding.Matches(roots));
            mesh.SetPropertyBlock(null);
            binding.InspectOverrides();
            Assert.IsTrue(binding.Matches(roots));
            mesh.shadowCastingMode = ShadowCastingMode.Off;
            Assert.IsFalse(binding.Matches(roots));
            mesh.shadowCastingMode = ShadowCastingMode.On;
            binding.Invalidate();
            Assert.IsFalse(binding.Matches(roots));
        }

        [TestCase(1, 1, 1)]
        [TestCase(5, 9, 13)]
        [TestCase(17, 2, 20)]
        [TestCase(31, 43, 27)]
        public void SparsePagesKeepEverySampleIncludingSharedEdges(int w, int h, int d)
        {
            var n = new Vector3Int(w, h, d);
            var source = new byte[w * h * d];
            for (int z = 0; z < d; z++)
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                source[(z * h + y) * w + x] = x < 9 ? (byte)255 : x < 18 ? (byte)0 : (byte)(x * y + z);
            byte[] Read(int z, int count) => source.AsSpan(z * w * h, count * w * h).ToArray();
            var bytes = HoVisibilityPacker.Pack(n, HoSpatialBake.Budget, Read, out var layout);
            Assert.AreEqual(layout.Bytes(n), bytes.Length);
            Assert.IsTrue(layout.sparse);
            if (w > 30)
            {
                Assert.Greater(layout.largeCount, 0);
                Assert.Greater(layout.smallCount, 0);
            }
            var restored = new byte[source.Length];
            for (int z = 0; z < d; z++)
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                restored[(z * h + y) * w + x] = layout.Sample(bytes, n, x, y, z);
            CollectionAssert.AreEqual(source, restored);
        }

        [Test]
        public void SparseBudgetIsCheckedBeforeReadbackAndAgainAsDetailIsAllocated()
        {
            int reads = 0;
            byte[] Read(int _, int depth)
            {
                reads++;
                var data = new byte[9 * 9 * depth];
                Array.Fill(data, (byte)127);
                return data;
            }
            var size = new Vector3Int(9, 9, 9);
            Assert.Throws<InvalidOperationException>(() => HoVisibilityPacker.Pack(size, 100, Read, out _));
            Assert.AreEqual(0, reads);
            Assert.Throws<InvalidOperationException>(() => HoVisibilityPacker.Pack(size, 40000, Read, out _));
            Assert.AreEqual(1, reads);
        }

        [Test]
        public void SparseAtlasAndPageTableAreReleasedTogether()
        {
            if (!SystemInfo.supports3DTextures || !SystemInfo.supportsComputeShaders) Assert.Ignore("Requires a 3D texture and buffer.");
            var asset = MakeBake(out var source);
            var grid = asset.fields[0].grid;
            var n = grid.count;
            int plane = n.x * n.y;
            var bytes = HoVisibilityPacker.Pack(n, HoSpatialBake.Budget,
                (z, count) => source.AsSpan(z * plane, count * plane).ToArray(), out var layout);
            asset.fields[0] = new HoSpatialBake.Field(lamp, 512, grid, "sparse", bytes, layout);
            using var cache = new HoSpatialCache();
            RTHandle handle = null;
            Assert.IsTrue(SpinWait.SpinUntil(() => (handle = cache.Acquire(asset, 0)) != null, 3000));
            var texture = handle.externalTexture;
            var table = cache.Pages(0);
            Assert.IsTrue(table.IsValid());
            Assert.AreEqual(layout.TableBytes(n), table.count * table.stride);
            Assert.AreEqual(layout.Depth, ((Texture3D)texture).depth);
            cache.Dispose();
            Assert.IsTrue(texture == null);
            Assert.IsFalse(table.IsValid());
            Assert.IsNull(cache.Pages(0));
        }

        [Test]
        public void LateCompletionCannotReplaceTheNextBakeOrRetainItsCpuCopy()
        {
            if (!SystemInfo.supports3DTextures) Assert.Ignore("Requires 3D textures.");
            using var cache = new HoSpatialCache();
            var old = MakeBake(out _);
            var asset = MakeBake(out _);
            Assert.IsNull(cache.Acquire(old, 0));
            Assert.IsNull(cache.Acquire(asset, 0));
            RTHandle handle = null;
            Assert.IsTrue(SpinWait.SpinUntil(() => (handle = cache.Acquire(asset, 0)) != null, 3000));
            var tex = (Texture3D)handle.externalTexture;
            Assert.IsFalse(tex.isReadable);
            Assert.AreEqual(TextureWrapMode.Clamp, tex.wrapModeW);
            Assert.AreSame(handle, cache.Acquire(asset, 0));
            cache.Dispose();
            Assert.IsTrue(tex == null);
        }
    }
}
