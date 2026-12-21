using System.Collections.Generic;
using System.Linq;
using HoUrpExtension.Atmosphere;
using HoUrpExtension.VolumeLight;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests.World
{
    public sealed class HoVolumeLightShadowTests
    {
        const int Layer = 28;
        const int Mask = 1 << Layer;
        readonly List<Object> owned = new();

        T Own<T>(T item) where T : Object
        {
            owned.Add(item);
            return item;
        }

        GameObject Node(string name)
        {
            var item = Own(new GameObject(name));
            item.layer = Layer;
            return item;
        }

        [Test]
        public void LocalShadowUsesTheCurrentCameraCullAfterPassRecreation()
        {
            WithLight((camera, feature, source, target, _, Draw) =>
            {
                var previous = RenderTexture.active;
                Draw();
                RenderTexture.active = target;
                GL.Clear(false, true, Color.clear);
                RenderTexture.active = previous;

                // Rebuild after the feature's own begin-camera callback, before graph recording.
                bool recreated = false;
                void Recreate(ScriptableRenderContext _, Camera active)
                {
                    if (active != camera || recreated) return;
                    feature.Create();
                    recreated = true;
                }
                RenderPipelineManager.beginCameraRendering += Recreate;
                try { Draw(); }
                finally { RenderPipelineManager.beginCameraRendering -= Recreate; }
                Assert.IsTrue(recreated);
                var pixels = Read(target);
                Assert.That(pixels.Min(p => p.a), Is.GreaterThan(.99f), source.Status);
                Assert.That(pixels.Max(p => p.r) - pixels.Min(p => p.r), Is.GreaterThan(.0001f), source.Status);
            });
        }

        [TestCase(LightType.Spot)]
        [TestCase(LightType.Point)]
        public void ZeroShadowWeightMatchesUnshadowedVolumeAndCanResumeCapture(LightType type)
        {
            WithLight((_, _, source, _, destination, draw) =>
            {
                HoVolumeLightLocalPass.DebugShadowTarget = null;
                Light light = source.GetComponent<Light>();
                light.type = type;
                light.shadows = LightShadows.Soft;
                source.stepCount = 65;
                source.jitter = false;
                source.shadowStrength = 0;
                draw(); // Initialize the camera and the medium before comparing frames.
                draw();
                StringAssert.Contains("强度为零", source.Status);
                var unshadowed = Read(destination);
                Assert.That(unshadowed.Any(c => c.r > 0), Is.True);

                source.quality = HoVolumeLightQuality.SD;
                source.shadowStrength = 1;
                draw();
                var sd = Read(destination);
                Assert.IsTrue(unshadowed.SequenceEqual(sd), source.Status);

                source.quality = HoVolumeLightQuality.HD;
                light.shadowStrength = 0;
                draw();
                StringAssert.Contains("强度为零", source.Status);
                Assert.IsTrue(unshadowed.SequenceEqual(Read(destination)), source.Status);

                light.shadowStrength = 1;
                draw();
                StringAssert.Contains("独立光源遮挡", source.Status);
                Assert.That(light.shadows, Is.EqualTo(LightShadows.Soft));
                Assert.IsFalse(unshadowed.SequenceEqual(Read(destination)), "The blocker should cast into the medium again.");
            });
        }

        Color[] Read(RenderTexture target)
        {
            var image = Own(new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true));
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                return image.GetPixels();
            }
            finally { RenderTexture.active = previous; }
        }

        void WithLight(System.Action<Camera, HoVolumeLightRendererFeature, HoVolumeLightSource, RenderTexture, RenderTexture, System.Action> check)
        {
            var previousGraphics = GraphicsSettings.defaultRenderPipeline;
            var previousQuality = QualitySettings.renderPipeline;
            var previousTarget = HoVolumeLightLocalPass.DebugShadowTarget;
            var previousActive = RenderTexture.active;
            var previousAsync = ShaderUtil.allowAsyncCompilation;
            RTHandle output = null;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var renderer = Own(ScriptableObject.CreateInstance<UniversalRendererData>());
                var feature = Own(ScriptableObject.CreateInstance<HoVolumeLightRendererFeature>());
                renderer.rendererFeatures.Add(Own(ScriptableObject.CreateInstance<HoAtmosphereRendererFeature>()));
                renderer.rendererFeatures.Add(feature);
                var pipeline = Own(UniversalRenderPipelineAsset.Create(renderer));
                pipeline.msaaSampleCount = 1;
                pipeline.supportsCameraDepthTexture = true;
                pipeline.shadowDistance = 20;
                GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline = pipeline;

                var camera = Node("Local shadow camera").AddComponent<Camera>();
                camera.enabled = false;
                camera.transform.position = new Vector3(0, 0, -4);
                camera.cullingMask = Mask;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.farClipPlane = 20;
                camera.GetUniversalAdditionalCameraData().volumeLayerMask = Mask;
                var destination = Own(new RenderTexture(128, 128, 24, RenderTextureFormat.ARGBHalf));
                destination.Create();
                var target = Own(new RenderTexture(128, 128, 0, RenderTextureFormat.ARGBFloat));
                target.Create();
                output = RTHandles.Alloc(target);
                HoVolumeLightLocalPass.DebugShadowTarget = output;

                var volume = Node("Local shadow volume").AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 1e6f;
                var profile = Own(ScriptableObject.CreateInstance<VolumeProfile>());
                volume.sharedProfile = profile;
                var atmosphere = profile.Add<HoAtmosphereVolume>();
                atmosphere.enable.Override(true);
                atmosphere.environmentInput.Override(false);
                var volumeLight = profile.Add<HoVolumeLightVolume>();
                volumeLight.enable.Override(true);
                // A directional light in the loaded editor scene must not jitter between captures.
                volumeLight.antialiasing.Override(HoVolumeLightAntialiasing.Off);
                Node("Fog").AddComponent<HoAtmosphereRegion>().wind = Vector3.zero;
                var blocker = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
                blocker.layer = Layer;
                blocker.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                blocker.GetComponent<Renderer>().sharedMaterial = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
                var light = Node("Local shadow source").AddComponent<Light>();
                light.type = LightType.Spot;
                light.range = 8;
                light.spotAngle = 58;
                light.shadows = LightShadows.Hard;
                light.cullingMask = Mask;
                light.transform.position = new Vector3(0, 1, -2);
                light.transform.LookAt(blocker.transform);
                var source = light.gameObject.AddComponent<HoVolumeLightSource>();
                source.quality = HoVolumeLightQuality.HD;
                source.shadowResolution = 128;

                void Draw() => RenderPipeline.SubmitRenderRequest(camera,
                    new UniversalRenderPipeline.StandardRequest { destination = destination });
                check(camera, feature, source, target, destination, Draw);
            }
            finally
            {
                RenderTexture.active = previousActive;
                HoVolumeLightLocalPass.DebugShadowTarget = previousTarget;
                output?.Release();
                GraphicsSettings.defaultRenderPipeline = previousGraphics;
                QualitySettings.renderPipeline = previousQuality;
                ShaderUtil.allowAsyncCompilation = previousAsync;
                for (int i = owned.Count - 1; i >= 0; --i)
                    if (owned[i] is GameObject && owned[i]) Object.DestroyImmediate(owned[i]);
                for (int i = owned.Count - 1; i >= 0; --i)
                    if (owned[i]) Object.DestroyImmediate(owned[i]);
                owned.Clear();
            }
        }
    }
}
