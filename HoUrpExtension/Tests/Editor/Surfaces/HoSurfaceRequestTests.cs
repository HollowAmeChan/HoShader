using System;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.ObjectBuffer;
using NUnit.Framework;
using UnityEditor;
using HoUrpExtension.Surfaces;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Requests = HoUrpExtension.AttributeComposite.HoAttributeCompositeConsumerRegistry;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests.Surfaces
{
    public sealed class HoSurfaceRequestTests
    {
        private Camera first;
        private Camera second;

        [SetUp]
        public void SetUp()
        {
            first = NewCamera("Ho Surface A");
            second = NewCamera("Ho Surface B");
        }

        private static Camera NewCamera(string name)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            Camera camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.cullingMask = 0;
            camera.GetUniversalAdditionalCameraData().volumeLayerMask = 0;
            return camera;
        }

        [TearDown]
        public void TearDown()
        {
            if (second != null) Object.DestroyImmediate(second.gameObject);
            if (first != null) Object.DestroyImmediate(first.gameObject);
        }

        [Test]
        public void ReleasingRegionTablesRebuildsAllFourOnDemandWithoutEditingTheScene()
        {
            GraphicsBuffer[] Tables() => new[]
            {
                HoObjectBufferRegistry.PartBuffer, HoObjectBufferRegistry.GroupBuffer,
                HoObjectBufferRegistry.SelectionBuffer, HoObjectBufferRegistry.MembershipBuffer
            };

            try
            {
                HoObjectBufferRegistry.MarkDirty();
                HoObjectBufferRegistry.EnsureBuilt();
                var original = Tables();
                foreach (var buffer in original) Assert.IsTrue(buffer?.IsValid());
                HoObjectBufferRegistry.Release();
                foreach (var buffer in original) Assert.IsFalse(buffer.IsValid());
                foreach (var buffer in Tables()) Assert.IsNull(buffer);

                HoObjectBufferRegistry.EnsureBuilt();
                foreach (var buffer in Tables()) Assert.IsTrue(buffer?.IsValid());
            }
            finally
            {
                HoObjectBufferRegistry.MarkDirty();
                HoObjectBufferRegistry.EnsureBuilt();
            }
        }

        [Test]
        public void MaterialAndSelectionTablesUseTheSameEightChannels()
        {
            var table = HoSemanticSchema.Declarations;
            Assert.AreEqual(8, table.Count);
            Assert.AreEqual(table.Count, HoAttributeCompositeShaderConstants.SelectionTexturesPerResolve * 2);
            string[] keys = { "CharacterFull", "Face", "FrontHair", "Eye", "EyeRevealArea", "Accessory", "Body", "Reserved" };
            for (int lane = 0; lane < table.Count; lane++)
            {
                var entry = table[lane];
                Assert.AreEqual(lane, entry.laneIndex);
                Assert.AreEqual(lane, entry.objectTagBit);
                Assert.IsTrue(HoSemanticSchema.TryGetBySemanticId(lane + 1, out var idEntry));
                Assert.IsTrue(HoSemanticSchema.TryGetByName(keys[lane], out var keyEntry));
                Assert.AreSame(entry, idEntry);
                Assert.AreSame(entry, keyEntry);
            }
            Assert.IsFalse(HoSemanticSchema.TryGetBySemanticId(0, out _));
            Assert.IsFalse(HoSemanticSchema.TryGetByName(null, out _));
        }

        [Test]
        public void RegionNamesAreSeparateFromObjectScopeAndMaterialKind()
        {
            Assert.That(new HoMaterialRegionRequest("hair", HoMaterialRegionKind.Tag).IsValid, Is.True);
            Assert.That(new HoMaterialRegionRequest("tip", HoMaterialRegionKind.Weight, 255).IsValid, Is.True);
            Assert.That(new HoMaterialRegionRequest(" ", HoMaterialRegionKind.Weight).IsValid, Is.False);
            Assert.That(new HoMaterialRegionRequest("tip", default).IsValid, Is.False);
            Assert.That(new HoMaterialRegionRequest("tip", HoMaterialRegionKind.Weight, -1).IsValid, Is.False);
            Assert.That(new HoMaterialRegionRequest("tip", HoMaterialRegionKind.Weight, 256).IsValid, Is.False);
        }

        [Test]
        public void MaterialMasksKeepZeroMissingOcclusionAndActorBoundariesDistinctOnGpu()
        {
            var shader = AssetDatabase.LoadAssetAtPath<ComputeShader>(
                "Packages/com.hoshader.urp-extension/Tests/Editor/Surfaces/HoMaterialRegionContract.compute");
            Assert.That(shader, Is.Not.Null);
            var expected = new[]
            {
                new Vector2(.125f, .375f), // Weight .25 at half coverage.
                new Vector2(.125f, .375f), // A second actor cannot extend the inverted domain.
                Vector2.zero,             // Not written.
                new Vector2(0, .5f),      // Explicit zero.
                Vector2.zero,             // Occluded.
                Vector2.zero,             // Different owner.
                new Vector2(.25f, 0),     // All actors, tag present.
                new Vector2(0, .75f),     // Tag absent on a visible writer.
                Vector2.zero,             // Another actor's tag.
                Vector2.zero,             // Background.
                new Vector2(.5f, 0),      // Positive overflow clamped, matching depth.
                new Vector2(.125f, .375f),
                Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero
            };
            // Writer depth, depth tolerance, weight and pixel coverage.
            var samples = new[]
            {
                new Vector4(3, .01f, .25f, .5f),
                new Vector4(3, .01f, float.NaN, .5f),
                new Vector4(3, .01f, float.PositiveInfinity, .5f),
                new Vector4(3, .01f, .25f, float.PositiveInfinity),
                new Vector4(3, .01f, .25f, float.NaN),
                new Vector4(float.PositiveInfinity, .01f, .25f, .5f),
                new Vector4(6, float.PositiveInfinity, .25f, .5f)
            };
            using var input = new ComputeBuffer(samples.Length, sizeof(float) * 4);
            input.SetData(samples);
            using var output = new ComputeBuffer(expected.Length, sizeof(float) * 2);
            int kernel = shader.FindKernel("Resolve");
            shader.SetBuffer(kernel, "_Samples", input);
            shader.SetBuffer(kernel, "_Masks", output);
            shader.Dispatch(kernel, 1, 1, 1);
            var actual = new Vector2[expected.Length];
            output.GetData(actual);
            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void RepeatedCameraRendersHaveDistinctSnapshotsWithinTheSameFrame()
        {
            HoAttributeCompositeDemandSnapshot outer;
            using (Requests.BeginStandaloneCamera(first))
            {
                Requests.DeclareForCamera(first, first, "Atlas", null, resources: HoACDemandResources.CharacterShadowAtlas);
                Requests.DeclareForCamera(first, second, "Receiver", null, resources: HoACDemandResources.CharacterScreenShadow);
                outer = Requests.Freeze(first);
                Assert.That(outer.NeedsMaterialSurface, Is.True);
                Assert.Throws<InvalidOperationException>(() => Requests.DeclareForCamera(first, first, "Late", null));

                using (Requests.BeginStandaloneCamera(first))
                {
                    var repeated = Requests.Freeze(first);
                    Assert.That(repeated.CameraId, Is.EqualTo(outer.CameraId));
                    Assert.That(repeated.Frame, Is.EqualTo(outer.Frame));
                    Assert.That(repeated.RenderSequence, Is.GreaterThan(outer.RenderSequence));
                    Assert.That(repeated.Resources, Is.EqualTo(HoACDemandResources.None));
                }
                Assert.That(Requests.Freeze(first), Is.SameAs(outer));
            }
            using (Requests.BeginStandaloneCamera(first))
                Assert.That(Requests.Freeze(first).Resources, Is.EqualTo(HoACDemandResources.None));
        }

        [Test]
        public void ReplacementAndRemovalAreScopedToCameraAndOwner()
        {
            using (Requests.BeginStandaloneCamera(first))
            using (Requests.BeginStandaloneCamera(second))
            {
                Requests.DeclareForCamera(first, first, "Same label", null, resources: HoACDemandResources.MaterialSurface);
                Requests.DeclareForCamera(first, first, "Same label", null, resources: HoACDemandResources.Geometry);
                Requests.DeclareForCamera(first, second, "Same label", null, resources: HoACDemandResources.Identity);
                Requests.DeclareForCamera(second, first, "Same label", null, resources: HoACDemandResources.Outline);
                Requests.Remove(first, second);
                Assert.That(Requests.Freeze(first).Resources, Is.EqualTo(HoACDemandResources.Geometry | HoACDemandResources.Identity));
                Assert.That(Requests.Freeze(second).Resources, Is.EqualTo(HoACDemandResources.None));
            }
        }

        [Test]
        public void StandaloneCameraRestoresOuterSnapshotAfterActualPipelineCallbacks()
        {
            var target = RenderTexture.GetTemporary(64, 64, 24);
            try
            {
                using (Requests.BeginStandaloneCamera(first))
                {
                    Requests.DeclareForCamera(first, first, "Outer", null, resources: HoACDemandResources.Outline);
                    var outer = Requests.Freeze(first);
                    using (Requests.BeginStandaloneCamera(first))
                    {
                        RenderPipeline.SubmitRenderRequest(first,
                            new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    }
                    Assert.That(Requests.Freeze(first), Is.SameAs(outer));
                }
            }
            finally
            {
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
