using System.Collections.Generic;
using System.Linq;
using HoUrpExtension.Atmosphere;
using HoUrpExtension.Editor.Spatial;
using HoUrpExtension.Spatial;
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

        [TestCase(0f)]
        [TestCase(4.7f)]
        [TestCase(1.87f)]
        public void SdSpotApertureStartsAtTheExitPlaneAndRespectsCameraClipping(float beamAngle)
        {
            WithLight((camera, feature, source, _, destination, draw) =>
            {
                HoVolumeLightLocalPass.DebugShadowTarget = null;
                camera.orthographic = true;
                camera.orthographicSize = 2;
                Light light = source.GetComponent<Light>();
                light.transform.SetPositionAndRotation(Vector3.left, Quaternion.LookRotation(Vector3.right));
                light.range = 6;
                // Keep the far end of the real Light visible even at the second near plane.
                light.spotAngle = 26;
                light.innerSpotAngle = 18;
                source.quality = HoVolumeLightQuality.SD;
                source.beamAngle = beamAngle;
                source.jitter = false;
                Assert.AreEqual(0, source.apertureRadius);
                draw();
                draw();
                var original = Read(destination);

                // 4 m wide at 128 px. The exit is at column 32, facing right.
                // At 14 cm downstream the probe is 17 cm off-axis, outside the old cone.
                const int probe = 69 * 128 + 36;
                source.apertureRadius = .3f;
                draw();
                var opened = Read(destination);
                Assert.Greater(opened[probe].r, original[probe].r + .001f, source.Status);
                Assert.IsTrue(opened.Where((c, i) => i % 128 < 32).SequenceEqual(original.Where((c, i) => i % 128 < 32)),
                    "Behind the exit plane");
                Assert.AreEqual(original[76 * 128 + 36], opened[76 * 128 + 36], "Outside the aperture");

                light.transform.localScale = new Vector3(2, .5f, 3);
                draw();
                Assert.IsTrue(opened.SequenceEqual(Read(destination)), "World radius must not be scaled twice");
                light.transform.localScale = Vector3.one;
                using var editor = new SerializedObject(feature);
                editor.FindProperty("settings.localLightScissor").boolValue = false;
                editor.ApplyModifiedPropertiesWithoutUndo();
                draw();
                Assert.IsTrue(opened.SequenceEqual(Read(destination)), "Aperture clipped by the scissor");
                // Compare at the same near plane: it also changes the visible background fog.
                float previousNear = camera.nearClipPlane;
                camera.nearClipPlane = 4.5f;
                draw();
                StringAssert.StartsWith("SD", source.Status);
                var clipped = Read(destination);
                source.apertureRadius = 0;
                draw();
                Assert.AreEqual(Read(destination)[probe], clipped[probe], "In front of the camera near plane");
                camera.nearClipPlane = previousNear;
                draw();
                Assert.IsTrue(original.SequenceEqual(Read(destination)), "Restoring zero must restore the original draw");
            });
        }

        [TestCase(LightType.Point, HoVolumeLightQuality.SD, false, false)]
        [TestCase(LightType.Spot, HoVolumeLightQuality.HD, false, false)]
        [TestCase(LightType.Spot, HoVolumeLightQuality.SD, true, false)]
        [TestCase(LightType.Spot, HoVolumeLightQuality.SD, true, true)]
        public void ApertureIsIgnoredOutsideCookieFreeSdSpots(LightType type, HoVolumeLightQuality quality, bool cookie, bool ignoreCookie)
        {
            WithLight((_, _, source, _, destination, draw) =>
            {
                HoVolumeLightLocalPass.DebugShadowTarget = null;
                Light light = source.GetComponent<Light>();
                light.type = type;
                light.shadows = LightShadows.None;
                if (cookie) light.cookie = Texture2D.whiteTexture;
                source.quality = quality;
                source.ignoreCookie = ignoreCookie;
                source.jitter = false;
                draw();
                draw();
                var original = Read(destination);
                Assert.IsTrue(original.Any(c => c.r > 0), source.Status);
                source.apertureRadius = .5f;
                draw();
                Assert.IsTrue(original.SequenceEqual(Read(destination)), source.Status);
            });
        }

        [TestCase(LightType.Point)]
        [TestCase(LightType.Spot)]
        public void ThinStaticWallBlocksTheFieldBehindItAndLeavesAdjacentAirLit(LightType type)
        {
            WithLight((_, _, source, _, _, draw) =>
            {
                HoVolumeLightLocalPass.DebugShadowTarget = null;
                var blocker = owned.OfType<GameObject>().Single(go => go.TryGetComponent<MeshRenderer>(out _));
                blocker.transform.localScale = new Vector3(1.5f, 2, .025f);
                var light = source.Source;
                light.type = type;
                light.spotAngle = 75;
                light.shadows = LightShadows.Soft;
                light.transform.SetPositionAndRotation(new Vector3(0, 0, -2), Quaternion.identity);
                draw();
                Assert.IsTrue(HoSpatialGrid.TryCreate(Matrix4x4.identity, Vector3.one * 6, .125f, light, out var grid));
                using var capture = new HoStaticLightCapture(new[] { blocker.GetComponent<MeshRenderer>() });
                var bytes = capture.Capture(source, grid, Matrix4x4.identity);
                byte At(float x, float z)
                {
                    var v = Vector3Int.FloorToInt((new Vector3(x, 0, z) - grid.origin) / .125f);
                    var n = grid.count;
                    return bytes[(v.z * n.y + v.y) * n.x + v.x];
                }
                Assert.AreEqual(255, At(0, -.25f));
                Assert.AreEqual(0, At(0, .25f));
                Assert.AreEqual(0, At(0, 1.5f));
                Assert.AreEqual(255, At(1.9f, 1.5f));
            });
        }

        private GameObject SkinnedBlocker(GameObject template)
        {
            var actor = Node("Moving skinned shadow caster");
            var skin = actor.AddComponent<SkinnedMeshRenderer>();
            var mesh = Own(Object.Instantiate(template.GetComponent<MeshFilter>().sharedMesh));
            mesh.bindposes = new[] { Matrix4x4.identity };
            mesh.boneWeights = Enumerable.Repeat(new BoneWeight { weight0 = 1 }, mesh.vertexCount).ToArray();
            skin.bones = new[] { actor.transform };
            skin.rootBone = actor.transform;
            skin.sharedMesh = mesh;
            skin.sharedMaterial = template.GetComponent<MeshRenderer>().sharedMaterial;
            skin.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            skin.updateWhenOffscreen = true;
            template.SetActive(false);
            return actor;
        }

        [TestCase(LightType.Point)]
        [TestCase(LightType.Spot)]
        public void FixedBackgroundAndRealtimeBeamCanCoexistAndFallBackIndependently(LightType type)
        {
            WithLight((camera, _, live, _, destination, draw) =>
            {
                HoVolumeLightLocalPass.DebugShadowTarget = null;
                // A directional light from the open editor scene would also shadow the entire
                // destination. This camera must measure only the two local lights.
                var settings = new SerializedObject(QualitySettings.renderPipeline);
                settings.FindProperty("m_MainLightRenderingMode").intValue = (int)LightRenderingMode.Disabled;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var blocker = owned.OfType<GameObject>().Single(go => go.TryGetComponent<MeshRenderer>(out _));
                var region = owned.OfType<GameObject>().Select(go => go.GetComponent<HoAtmosphereRegion>()).Single(r => r);
                Assert.IsTrue(owned.OfType<VolumeProfile>().Single().TryGet<HoAtmosphereVolume>(out var air));
                live.jitter = false;
                var lamp = Node("Background source").AddComponent<Light>();
                lamp.type = type;
                lamp.spotAngle = 60;
                lamp.range = 8;
                lamp.cullingMask = Mask;
                lamp.shadows = LightShadows.Soft;
                lamp.transform.SetPositionAndRotation(live.transform.position + Vector3.right * .2f, live.transform.rotation);
                var background = lamp.gameObject.AddComponent<HoVolumeLightSource>();
                background.shadowResolution = 128;
                background.occlusion = HoVolumeLightOcclusion.BakedBackground;
                background.jitter = false;
                var fixedMesh = Own(Object.Instantiate(blocker)).GetComponent<MeshRenderer>();
                fixedMesh.transform.position = new Vector3(.75f, 0, 0);
                fixedMesh.transform.localScale = Vector3.one * .5f;
                blocker = SkinnedBlocker(blocker);
                region.staticRoots = new[] { fixedMesh.transform };
                draw();

                var asset = Own(ScriptableObject.CreateInstance<HoSpatialBake>());
                asset.version = HoSpatialBake.CurrentVersion;
                asset.regionSize = region.size;
                asset.localToWorld = region.transform.localToWorldMatrix;
                asset.renderingLayers = UniversalRenderPipeline.asset.useRenderingLayers;
                asset.spacing = region.visibilitySpacing = .125f;
                Assert.IsTrue(HoSpatialGrid.TryCreate(asset.localToWorld, asset.regionSize, asset.spacing, lamp, out var grid));
                using (var capture = new HoStaticLightCapture(new[] { fixedMesh }))
                {
                    var samples = capture.Capture(background, grid, asset.localToWorld);
                    Assert.IsTrue(samples.Any(v => v < 100) && samples.Any(v => v > 200));
                    asset.fields = new[] { new HoSpatialBake.Field(lamp, 128, grid, "test", samples) };
                }
                region.spatial = new HoSpatialBinding
                {
                    asset = asset, lights = new[] { lamp }, roots = new[] { fixedMesh.transform },
                    casters = new[] { new HoSpatialBinding.Caster(fixedMesh) }
                };
                draw();
                StringAssert.Contains("当前实时", background.Status);
                air.bakedVisibility.Override(true);
                for (int i = 0; i < 30 && background.Status != "HD：烘焙背景"; i++) draw();
                Assert.AreEqual("HD：烘焙背景", background.Status);
                StringAssert.Contains("独立光源遮挡", live.Status);
                var both = Read(destination);
                blocker.transform.position = Vector3.right * 6;
                draw();
                Assert.IsFalse(both.SequenceEqual(Read(destination)), "The moving blocker should affect the realtime beam immediately.");

                live.enabled = false;
                draw();
                var bakedOnly = Read(destination);
                Assert.IsTrue(bakedOnly.Any(c => c.r > 0));
                blocker.transform.position = Vector3.zero;
                draw();
                Assert.AreEqual("HD：烘焙背景", background.Status);
                var moved = Read(destination);
                Assert.IsTrue(bakedOnly.SequenceEqual(moved), $"Only fixed geometry should shadow the background. Changed pixels = {bakedOnly.Zip(moved, (a, b) => !a.Equals(b)).Count(x => x)}");
                lamp.intensity *= 2;
                lamp.color = Color.red;
                draw();
                Assert.AreEqual("HD：烘焙背景", background.Status);
                Assert.IsFalse(bakedOnly.SequenceEqual(Read(destination)));
                lamp.enabled = false;
                draw();
                Assert.IsFalse(Read(destination).Any(c => c.r > 0), "The last lit frame must not persist.");
                lamp.enabled = true;
                camera.transform.position += Vector3.right * .125f;
                draw();
                Assert.AreEqual("HD：烘焙背景", background.Status);
                Assert.IsTrue(Read(destination).Any(c => c.r > 0));
                lamp.transform.position += Vector3.right;
                draw();
                StringAssert.Contains("当前实时", background.Status);
                lamp.transform.position = asset.fields[0].position;
                draw();
                Assert.AreEqual("HD：烘焙背景", background.Status);
                fixedMesh.transform.position += Vector3.up;
                draw();
                StringAssert.Contains("当前实时", background.Status);
                fixedMesh.transform.position = new Vector3(.75f, 0, 0);
                draw();
                Assert.AreEqual("HD：烘焙背景", background.Status);
                air.bakedVisibility.Override(false);
                draw();
                StringAssert.Contains("当前实时", background.Status);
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
