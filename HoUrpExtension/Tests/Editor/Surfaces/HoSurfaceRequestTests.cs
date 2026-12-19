using System;
using HoUrpExtension.AttributeComposite;
using NUnit.Framework;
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
