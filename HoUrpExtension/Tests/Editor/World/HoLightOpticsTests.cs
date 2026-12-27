using System.Collections.Generic;
using System.Linq;
using HoUrpExtension.VolumeLight;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests.World
{
    public sealed class HoLightOpticsTests
    {
        readonly List<Object> owned = new();

        T Own<T>(T value) where T : Object
        {
            owned.Add(value);
            return value;
        }

        Camera View()
        {
            var camera = Own(new GameObject("Lens test")).AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 1 << 28;
            camera.fieldOfView = 45;
            camera.aspect = 16f / 9;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            return camera;
        }

        HoVolumeLightSource Spot()
        {
            var lamp = Own(new GameObject("Lens spot")).AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.spotAngle = 12;
            lamp.range = 12;
            var volume = lamp.gameObject.AddComponent<HoVolumeLightSource>();
            volume.quality = HoVolumeLightQuality.SD;
            volume.beamAngle = 8;
            return volume;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = owned.Count - 1; i >= 0; --i)
                if (owned[i]) Object.DestroyImmediate(owned[i]);
            owned.Clear();
            HoLightOptics.Collect();
        }

        [Test]
        public void ApertureIsPerCameraAndLeavesAuthoredValuesUntouched()
        {
            var a = View();
            var b = View();
            var spot = Spot();
            using var first = new HoLightOptics(a);
            using var second = new HoLightOptics(b);
            first.Begin();
            Assert.IsTrue(first.SetAperture(spot, .115f, 5, 1.3f));
            Assert.IsFalse(first.SetAperture(spot, .18f));
            Assert.AreEqual(1, first.BeamCount);
            Assert.AreEqual(0, spot.apertureRadius);
            Assert.AreEqual(8, spot.beamAngle);
            Assert.AreEqual(.25f, spot.sourceRadius);
            var sample = HoLightOptics.Resolve(HoLightOptics.For(a), spot);
            Assert.AreEqual(.115f, sample.Aperture);
            Assert.AreEqual(5, sample.Angle);
            Assert.AreEqual(1.3f, sample.Softness);
            Assert.AreEqual(0, HoLightOptics.Resolve(HoLightOptics.For(b), spot).Aperture);
            second.Begin();
            Assert.IsTrue(second.SetAperture(spot, .08f));
            Assert.AreEqual(.08f, HoLightOptics.Resolve(HoLightOptics.For(b), spot).Aperture);
            first.Begin();
            Assert.AreEqual(0, first.BeamCount);
            Assert.AreEqual(0, HoLightOptics.Resolve(HoLightOptics.For(a), spot).Aperture);
            spot.apertureRadius = .12f;
            Assert.IsFalse(first.SetAperture(spot, .1f));
            Assert.AreEqual(.12f, HoLightOptics.Resolve(second, spot).Aperture);
            first.Dispose();
            Assert.IsNull(HoLightOptics.For(a));
            Assert.AreSame(second, HoLightOptics.For(b));
        }

        [Test]
        public void InvalidViewsAndUnsupportedBeamsStayOff()
        {
            var camera = View();
            camera.orthographic = true;
            Assert.Throws<System.ArgumentException>(() => new HoLightOptics(camera));
            camera.orthographic = false;
            using var optics = new HoLightOptics(camera);
            Assert.Throws<System.InvalidOperationException>(() => new HoLightOptics(camera));
            optics.Begin();
            var spot = Spot();
            Assert.IsFalse(optics.SetAperture(spot, float.NaN));
            Assert.IsFalse(optics.SetAperture(spot, .12f, -15));
            spot.quality = HoVolumeLightQuality.HD;
            Assert.IsFalse(optics.SetAperture(spot, .12f));
            spot.quality = HoVolumeLightQuality.SD;
            spot.Source.cookie = Texture2D.whiteTexture;
            Assert.IsFalse(optics.SetAperture(spot, .12f));
            spot.Source.cookie = null;
            spot.Source.type = LightType.Point;
            Assert.IsFalse(optics.SetAperture(spot, .12f));
            spot.Source.type = LightType.Spot;
            Vector3 pos = new(0, 0, 5);
            Assert.IsFalse(optics.AddGlare(pos, Vector3.forward, .1f, Color.red, 1));
            Assert.IsFalse(optics.AddGlare(pos, Vector3.back, .1f, Color.red, float.NaN));
            Assert.IsFalse(optics.AddGlare(-pos, Vector3.back, .1f, Color.red, 5));
            Assert.IsTrue(optics.AddNearField(spot, pos, Vector3.up, .1f, Color.red, 2, 1, .7f));
            Assert.IsFalse(optics.SetAperture(spot, .12f));
            Assert.AreEqual(0, optics.GlareCount);
            optics.Clear();
            Assert.AreEqual(0, optics.BeamCount);
            Object.DestroyImmediate(camera.gameObject);
            HoLightOptics.Collect();
            Assert.Throws<System.ObjectDisposedException>(() => optics.Begin());
        }

        [Test]
        public void MoreThanOneBatchRendersOnlyOnItsCameraAndOccludesAtThePupil()
        {
            var previousGraphics = GraphicsSettings.defaultRenderPipeline;
            var previousQuality = QualitySettings.renderPipeline;
            var previousActive = RenderTexture.active;
            bool previousAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var renderer = Own(ScriptableObject.CreateInstance<UniversalRendererData>());
                var pipeline = Own(UniversalRenderPipelineAsset.Create(renderer));
                pipeline.msaaSampleCount = 1;
                pipeline.supportsCameraDepthTexture = true;
                GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline = pipeline;
                var a = View();
                var b = View();
                var dest = Own(new RenderTexture(640, 360, 24, RenderTextureFormat.ARGBHalf));
                var capture = Own(new Texture2D(640, 360, TextureFormat.RGBAFloat, false, true));
                Color[] Draw(Camera camera)
                {
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.StandardRequest { destination = dest });
                    RenderTexture.active = dest;
                    capture.ReadPixels(new Rect(0, 0, dest.width, dest.height), 0, 0);
                    RenderTexture.active = previousActive;
                    return capture.GetPixels();
                }
                Draw(a);
                using var view = new HoLightOptics(a);
                Assert.IsTrue(view.SupportsGlow);
                view.Begin(86);
                var center = new Vector3(0, 0, 4);
                // Every early batch is red on the left. Only the final, partial batch has green.
                for (int i = 0; i < 132; i++)
                    Assert.IsTrue(view.AddGlare(center + Vector3.left * 1.5f, Vector3.back, .08f, Color.red, .02f));
                Assert.IsTrue(view.AddGlare(center, Vector3.back, .08f, Color.green, 4));
                Assert.AreEqual(133, view.GlareCount);
                var first = Draw(a);
                Assert.Greater(first[180 * 640 + 320].g, .1f);
                Assert.Greater(first[180 * 640 + 157].r, .1f);
                Assert.Less(Draw(b).Max(c => c.maxColorComponent), .001f);
                Assert.Greater(Draw(a)[180 * 640 + 320].g, .1f);
                view.Begin(86, true, 0, 1);
                Assert.IsTrue(view.AddGlare(center, Vector3.back, .08f, Color.green, 8));
                Assert.Greater(Draw(a).Max(c => c.g), .005f);
                var slab = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
                slab.layer = 28;
                slab.transform.position = Vector3.forward * 2;
                slab.transform.localScale = new Vector3(.4f, .4f, .04f);
                var material = Own(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
                material.SetColor("_BaseColor", Color.black);
                slab.GetComponent<Renderer>().sharedMaterial = material;
                view.Begin(86, true, 1, 1);
                view.AddGlare(center, Vector3.back, .08f, Color.green, 8);
                Assert.Less(Draw(a).Max(c => c.g), .001f);
                slab.SetActive(false);
                Assert.Greater(Draw(a).Max(c => c.g), .1f);
                view.Clear();
                Assert.Less(Draw(a).Max(c => c.g), .001f);
                view.Dispose();
                Assert.Less(Draw(a).Max(c => c.g), .001f);
            }
            finally
            {
                RenderTexture.active = previousActive;
                GraphicsSettings.defaultRenderPipeline = previousGraphics;
                QualitySettings.renderPipeline = previousQuality;
                ShaderUtil.allowAsyncCompilation = previousAsync;
            }
        }
    }
}
