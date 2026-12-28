using System;
using System.Collections.Generic;
using System.Linq;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.CharacterSpecialization;
using HoUrpExtension.CharacterShadow;
using HoUrpExtension.GeometryBuffer;
using HoUrpExtension.GeometryData;
using HoUrpExtension.GTAO;
using HoUrpExtension.ObjectBuffer;
using HoUrpExtension.PostProcessing;
using HoUrpExtension.RT;
using HoUrpExtension.RTDI;
using HoUrpExtension.RTGI;
using HoUrpExtension.RTShadow;
using HoUrpExtension.Shadows;
using HoUrpExtension.SurfaceBuffer;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests.RayTracing
{
    public sealed class HoRTRetirementTests
    {
        sealed class Probe : IDisposable
        {
            internal int count;
            public void Dispose() => count++;
        }

        [Test]
        public void ReloadDoesNotReleaseCapturedInputsWithoutAFence()
        {
            using var domain = new HoRTRendererFeature.Domain(null) { capturedInput = true, fenceExpected = true };
            var probe = new Probe();
            try
            {
                HoRTRendererFeature.ReleaseAfterUse(domain, probe);
                HoRTRendererFeature.CollectBeforeReload();
                Assert.AreEqual(0, probe.count);
            }
            finally
            {
                domain.capturedInput = false;
                HoRTRendererFeature.CollectRetired();
            }
            Assert.AreEqual(1, probe.count);
        }

        [Test]
        public void ReloadCollectsCompletedWorkOnceWithoutAnotherEditorUpdate()
        {
            if (!SystemInfo.supportsGraphicsFence)
                Assert.Ignore("Requires graphics fences.");

            using var domain = new HoRTRendererFeature.Domain(null) { capturedInput = true, fenceExpected = true };
            var probe = new Probe();
            try
            {
                HoRTRendererFeature.ReleaseAfterUse(domain, probe);
                domain.fence = Graphics.CreateGraphicsFence(GraphicsFenceType.AsyncQueueSynchronisation, SynchronisationStageFlags.AllGPUOperations);
                domain.fenceRecorded = true;
                HoRTRendererFeature.CollectBeforeReload();
                Assert.AreEqual(1, probe.count);
                HoRTRendererFeature.CollectRetired();
                Assert.AreEqual(1, probe.count);
            }
            finally
            {
                domain.capturedInput = false;
                HoRTRendererFeature.CollectRetired();
            }
        }
    }

    // Preview scenes are invisible to FindObjectsByType. Use a dedicated layer
    // and retain ownership of every temporary object in the test runner scene.
    public sealed class HoRayTracingTests
    {
        const int Layer = 29;
        const int Layers = 1 << Layer;
        readonly List<Object> owned = new();
        Light previousSun;
        bool restore;
        RenderPipelineAsset graphics, quality;
        bool asynchronous;
        Camera camera;
        UniversalRendererData renderer;
        VolumeProfile profile;
        HoRTRendererFeature world;
        HoRTDIRendererFeature direct;
        HoRTGIRendererFeature indirect;
        HoRTShadowRendererFeature shadow;
        HoShadowsRendererFeature shadows;
        PublishedProductsProbe witness;
        RenderTexture output;
        Transform bone;
        Material cutout;
        HoObjectBufferGroup group;

        T Own<T>(T obj) where T : Object { owned.Add(obj); return obj; }
        GameObject Node(string name) => Own(new GameObject(name) { layer = Layer });

        [SetUp]
        public void SetUp()
        {
            Assert.AreEqual(GraphicsDeviceType.Direct3D12, SystemInfo.graphicsDeviceType);
            Assert.IsTrue(SystemInfo.supportsRayTracing && SystemInfo.supportsInlineRayTracing, "Requires Windows DXR.");
            asynchronous = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            graphics = GraphicsSettings.defaultRenderPipeline;
            quality = QualitySettings.renderPipeline;
            previousSun = RenderSettings.sun;
            restore = true;
            renderer = Own(ScriptableObject.CreateInstance<UniversalRendererData>());
            renderer.renderingMode = RenderingMode.ForwardPlus;
            var v = Node("Ray tracing test profile").AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 10000;
            profile = Own(ScriptableObject.CreateInstance<VolumeProfile>());
            v.sharedProfile = profile;
            camera = Node("Test camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.scene = SceneManager.GetActiveScene();
            camera.cullingMask = Layers;
            camera.transform.position = new Vector3(0, .25f, -5);
            camera.transform.LookAt(Vector3.zero);
            camera.allowMSAA = false;
            camera.allowHDR = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.18f, .22f, .38f);
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.volumeLayerMask = Layers;
            output = Own(new RenderTexture(144, 96, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
            output.Create();
            var sun = Node("Main light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42, 25, 0);
            sun.shadows = LightShadows.Soft;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            RenderSettings.sun = sun;
            CreateReceivers();
        }

        [TearDown]
        public void TearDown()
        {
            if (!restore) return;
            GraphicsSettings.defaultRenderPipeline = graphics;
            QualitySettings.renderPipeline = quality;
            ShaderUtil.allowAsyncCompilation = asynchronous;
            RenderSettings.sun = previousSun;
            restore = false;
            if (output != null) output.Release();
            for (int i = owned.Count - 1; i >= 0; i--)
                if (owned[i] is GameObject && owned[i] != null) Object.DestroyImmediate(owned[i]);
            for (int i = owned.Count - 1; i >= 0; i--)
                if (owned[i] != null) Object.DestroyImmediate(owned[i]);
            owned.Clear();
        }

        void CreateReceivers()
        {
            var shader = Shader.Find("Ho/Cloth/URP/Cloth");
            Assert.IsNotNull(shader);
            var cloth = Own(new Material(shader) { enableInstancing = true });
            cloth.SetColor("_BaseColor", new Color(.58f, .74f, .9f));
            var floor = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            floor.layer = Layer;
            floor.transform.position = new Vector3(0, -.9f, 0);
            floor.transform.localScale = new Vector3(10, .2f, 8);
            var floorRenderer = floor.GetComponent<MeshRenderer>();
            floorRenderer.sharedMaterial = cloth;

            cutout = Own(new Material(cloth));
            cutout.SetFloat("_SurfaceMode", 1);
            cutout.SetFloat("_Cutoff", .5f);
            var texture = Own(new Texture2D(2, 2, TextureFormat.RGBA32, false));
            texture.SetPixels(new[] { Color.white, Color.clear, Color.white, Color.clear });
            texture.Apply();
            cutout.SetTexture("_BaseMap", texture);
            var sync = Type.GetType("HoShader.ClothURP.Editor.ClothMaterialUtility, HoShader.ClothURP.Editor", true);
            sync.GetMethod("SyncMaterial").Invoke(null, new object[] { cutout });
            Assert.IsTrue(HoRTCutoutSupport.Supports(cutout));
            var body = Node("Skinned cutout");
            var skin = body.AddComponent<SkinnedMeshRenderer>();
            var mesh = Own(Object.Instantiate(floor.GetComponent<MeshFilter>().sharedMesh));
            bone = Node("Animated bone").transform;
            bone.SetParent(body.transform, false);
            mesh.bindposes = new[] { bone.worldToLocalMatrix * body.transform.localToWorldMatrix };
            mesh.boneWeights = Enumerable.Repeat(new BoneWeight { boneIndex0 = 0, weight0 = 1 }, mesh.vertexCount).ToArray();
            skin.bones = new[] { bone };
            skin.rootBone = bone;
            skin.sharedMesh = mesh;
            skin.sharedMaterial = cutout;
            skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 3);
            skin.updateWhenOffscreen = true;

            group = Node("Visible receivers").AddComponent<HoObjectBufferGroup>();
            group.useExplicitSurfaceScope = true;
            group.surfaceScope = new Object[] { floorRenderer, skin };
            group.selections.Add(new HoObjectBufferSelectionEntry { name = "all", localId = "all", renderers = group.surfaceScope });
            group.selections.Add(new HoObjectBufferSelectionEntry { name = "cutout", sharedName = "cutout", localId = "cutout", renderers = new Object[] { skin } });
            group.Apply();
            var receiver = group.gameObject.AddComponent<HoRTShadowReceiver>();
            receiver.objectGroup = group;
            receiver.receiverSelectionIds.Add("all");
        }

        T Add<T>() where T : ScriptableRendererFeature
        {
            var feature = Own(ScriptableObject.CreateInstance<T>());
            renderer.rendererFeatures.Add(feature);
            return feature;
        }

        void Prepare(bool reverse = false, bool indirectFirst = false)
        {
            Add<HoGeometryDataRendererFeature>();
            world = Add<HoRTRendererFeature>();
            Add<HoGeometryBufferRendererFeature>();
            Add<HoObjectBufferRendererFeature>();
            Add<HoGTAORendererFeature>();
            if (indirectFirst) indirect = Add<HoRTGIRendererFeature>();
            direct = Add<HoRTDIRendererFeature>();
            if (!indirectFirst) indirect = Add<HoRTGIRendererFeature>();
            if (reverse) shadows = Add<HoShadowsRendererFeature>();
            shadow = Add<HoRTShadowRendererFeature>();
            if (!reverse) shadows = Add<HoShadowsRendererFeature>();
            Add<HoPostRendererFeature>();
            witness = Add<PublishedProductsProbe>();
            direct.Settings.geometryLayers = indirect.Settings.geometryLayers = Layers;
            shadow.Settings.geometryLayers = shadows.RayTracedShadowSettings.geometryLayers = Layers;
            var pipeline = Own(UniversalRenderPipelineAsset.Create(renderer));
            pipeline.msaaSampleCount = 1;
            pipeline.supportsCameraDepthTexture = true;
            using (var props = new SerializedObject(pipeline))
            {
                props.FindProperty("m_MainLightShadowsSupported").boolValue = true;
                props.ApplyModifiedPropertiesWithoutUndo();
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            profile.Add<HoGeometryDataVolume>().enable.Override(true);
            var buffers = profile.Add<HoSurfaceBufferVolume>();
            buffers.enable.Override(true);
            buffers.alwaysProduce.Override(true);
            buffers.materialSurface.Override(true);
            profile.Add<HoObjectBufferVolume>().enable.Override(true);
        }

        Color[] Draw()
        {
            witness.ran = false;
            VolumeManager.instance.Update(camera.transform, Layers);
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.StandardRequest { destination = output });
            Assert.IsTrue(witness.ran);
            var saved = RenderTexture.active;
            var result = new Texture2D(output.width, output.height, TextureFormat.RGBAFloat, false, true);
            try
            {
                RenderTexture.active = output;
                result.ReadPixels(new Rect(0, 0, result.width, result.height), 0, 0);
                result.Apply();
                var values = result.GetPixels();
                Assert.IsTrue(values.All(p => float.IsFinite(p.r) && float.IsFinite(p.g) && float.IsFinite(p.b)));
                return values;
            }
            finally { RenderTexture.active = saved; Object.DestroyImmediate(result); }
        }

        [Test]
        public void ManagedShadowBudgetKeepsExistingLampsWhenAProjectedSpotBecomesEligible()
        {
            Prepare();
            using (var props = new SerializedObject(QualitySettings.renderPipeline))
            {
                props.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
                props.ApplyModifiedPropertiesWithoutUndo();
            }
            profile.Add<HoRTVolume>().enable.Override(true);
            var scope = profile.Add<HoRTShadowVolume>();
            scope.enable.Override(true);
            scope.lightSelection.Override(HoRTShadowLightSelection.AllSupported);
            var combined = profile.Add<HoShadowsVolume>();
            combined.enable.Override(true);
            combined.regularShadows.Override(true);
            combined.rayTracedShadows.Override(true);
            combined.managedRayTracedShadows.Override(true);
            var lights = new List<Light> { RenderSettings.sun };
            for (int i = 0; i < 4; ++i)
            {
                var spot = Node("Spot " + i).AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 12;
                spot.spotAngle = 70;
                spot.intensity = 2;
                spot.shadows = LightShadows.Hard;
                spot.lightmapBakeType = LightmapBakeType.Realtime;
                spot.transform.position = new Vector3((i - 1.5f) * .7f, 2, -2);
                spot.transform.LookAt(Vector3.zero);
                lights.Add(spot);
            }
            foreach (var light in lights)
            {
                HoRTLightIdentity.Get(light);
                light.gameObject.AddComponent<HoRTShadowLight>();
            }
            var projected = lights[1];
            projected.cookie = Texture2D.whiteTexture;
            projected.enabled = false;
            Draw();
            var baseline = witness.scheduled.ToArray();
            CollectionAssert.AreEquivalent(lights.Where(l => l != projected), baseline);
            projected.enabled = true;
            Draw();
            CollectionAssert.AreEqual(baseline, witness.scheduled);
            CollectionAssert.AreEqual(new[] { projected }, witness.overBudget);
            Assert.AreEqual(0, shadow.ScheduledLightCount, "No duplicate standalone producer");

            scope.lightSelection.Override(HoRTShadowLightSelection.Declared);
            lights[4].GetComponent<HoRTShadowLight>().enabled = false;
            Draw();
            CollectionAssert.AreEquivalent(lights.Take(4), witness.scheduled);
            Assert.IsEmpty(witness.overBudget);
        }

        [Test]
        public void ShadowScopeOverridesAreLocalAndRespectEmptyMasks()
        {
            var defaults = new HoRTShadowSettings { lightSelection = HoRTShadowLightSelection.AllSupported, geometryLayers = 5 };
            var volume = ScriptableObject.CreateInstance<HoRTShadowVolume>();
            try
            {
                volume.enable.Override(true);
                var baseline = HoRTShadowVolume.Resolve(defaults, volume, out int count);
                Assert.AreEqual(1, count);
                Assert.AreEqual(HoRTShadowLightSelection.AllSupported, baseline.lightSelection);
                Assert.AreEqual(5, baseline.geometryLayers.value);
                volume.lightSelection.Override(HoRTShadowLightSelection.Declared);
                volume.geometryLayers.Override(0);
                var scoped = HoRTShadowVolume.Resolve(defaults, volume, out count);
                Assert.AreEqual(3, count);
                Assert.AreEqual(HoRTShadowLightSelection.Declared, scoped.lightSelection);
                Assert.AreEqual(0, scoped.geometryLayers.value);
                Assert.AreEqual(5, defaults.geometryLayers.value);
                Assert.AreEqual(HoRTShadowLightSelection.AllSupported, defaults.lightSelection);
                volume.active = false;
                var next = HoRTShadowVolume.Resolve(defaults, volume, out count);
                Assert.AreEqual(0, count);
                Assert.AreEqual(5, next.geometryLayers.value);
                Assert.AreEqual(HoRTShadowLightSelection.AllSupported, next.lightSelection);
            }
            finally { Object.DestroyImmediate(volume); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ShadowProducersHandOverOneMainLightInEitherOrder(bool reverse)
        {
            Prepare(reverse);
            profile.Add<HoRTVolume>().enable.Override(true);
            var own = profile.Add<HoRTShadowVolume>();
            var combined = profile.Add<HoShadowsVolume>();
            combined.enable.Override(true);
            combined.regularShadows.Override(true);
            combined.rayTracedShadows.Override(true);

            void Expect(bool standalone, bool managed)
            {
                own.enable.Override(standalone);
                combined.managedRayTracedShadows.Override(managed);
                Draw();
                var label = $"Standalone={standalone} Managed={managed} / {world.Status} / {shadow.Status} / {witness.failure}";
                Assert.AreEqual(standalone || managed ? 1 : 0, witness.available, label);
                Assert.AreEqual(standalone && !managed ? 1 : 0, shadow.ScheduledLightCount, label);
                if (!managed) Assert.AreEqual(0, witness.rejected, label);
            }

            Expect(false, false);
            Expect(true, false);
            Expect(true, true);
            Expect(false, true);
            Expect(false, false);
            Expect(true, false);
        }

        [Test]
        public void SceneOnlyRegularPreviewKeepsTheGameViewCharacterPreview()
        {
            Prepare();
            var receiver = group.gameObject.AddComponent<HoCharacterShadow>();
            receiver.objectGroup = group;
            receiver.receiverSelectionIds.Add("all");
            receiver.center = Vector3.zero;
            receiver.size = Vector3.one * 4;
            var volume = profile.Add<HoShadowsVolume>();
            volume.enable.Override(true);
            volume.regularShadows.Override(true);
            volume.characterShadows.Override(true);
            volume.characterResolution.Override(HoCharacterShadowResolution.R512);

            var normal = Draw();
            Assert.GreaterOrEqual(receiver.atlasSlice, 0);
            volume.characterDebugMode.Override(HoCharacterShadowDebugMode.Atlas);
            volume.characterDebugInGameView.Override(true);
            var atlas = Draw();
            Assert.Greater(atlas.Where((v, i) => Vector4.Distance(v, normal[i]) > .01f).Count(), 100);

            volume.debugMode.Override(HoShadowsDebugMode.MainVisibility);
            volume.debugInSceneView.Override(true);
            volume.debugInGameView.Override(false);
            Assert.That(Draw(), Is.EqualTo(atlas), "A Scene-only selection replaced the Game atlas.");

            volume.debugInGameView.Override(true);
            var main = Draw();
            Assert.Greater(main.Where((v, i) => Vector4.Distance(v, atlas[i]) > .01f).Count(), 100);
            volume.characterDebugInGameView.Override(false);
            Assert.That(Draw(), Is.EqualTo(main), "A hidden character view displaced the main preview.");
        }

        [TestCase(HoACQueryKind.Semantic, "Face")]
        [TestCase(HoACQueryKind.SelectionWithMaterial, "Face")]
        [TestCase(HoACQueryKind.Semantic, "EyeRevealArea")]
        public void RegionMaskUsesTheCorrectMaterialChannelAndItsWeight(HoACQueryKind kind, string channel)
        {
            Prepare();
            var bindings = group.gameObject.AddComponent<HoCharacterSpecializationRegions>();
            bindings.objectGroup = group;
            if (channel == "Face") bindings.face = "cutout";
            else bindings.eyeReveal = "cutout";

            var post = profile.Add<HoPostVolume>();
            var baseline = Draw();
            var layer = HoPostLayer.Create(HoPostEffect.LevelAdjustment);
            layer.parameters0 = new Vector4(0, 1, 1, 0);
            layer.parameters1 = new Vector4(.35f, 0, 0, 0);
            layer.useMask = true;
            layer.maskSource = kind;
            layer.maskSemanticName = kind == HoACQueryKind.Semantic ? channel : "cutout";
            layer.maskMaterialSemanticName = channel;
            post.layers.Override(new List<HoPostLayer> { layer });
            post.Enable.Override(true);

            float Difference(float weight)
            {
                cutout.SetFloat("_HoSemanticWeight", weight);
                return Draw().Select((pixel, i) => Vector4.Distance(pixel, baseline[i])).Sum();
            }

            float opaque = Difference(1f);
            Assert.Greater(opaque, 5f, $"Missing {channel} in {kind}");
            Assert.That(Difference(.5f) / opaque, Is.InRange(.46f, .54f));
            Assert.Less(Difference(0f), .01f, "Zero-weight pixels were treated as unwritten.");
            bindings.enabled = false;
            Assert.Less(Difference(1f), .01f, "Removed binding leaked to the next render.");
        }

        [TestCase(HoObjectBufferSampleCount.One)]
        [TestCase(HoObjectBufferSampleCount.Two)]
        [TestCase(HoObjectBufferSampleCount.Four)]
        public void NamedRegionUsesTheMaterialCutoutAtEverySampleCount(HoObjectBufferSampleCount samples)
        {
            Prepare();
            var feature = renderer.rendererFeatures.OfType<HoObjectBufferRendererFeature>().Single();
            feature.Settings.sampleCount = samples;
            feature.Settings.useFallbackMaterial = false;
            var post = profile.Add<HoPostVolume>();
            var baseline = Draw();
            uint selection = HoObjectBufferRegistry.GetSelectionId("cutout");
            uint surface = HoGeometryRendererBinding.GetManagedValue(bone.GetComponentInParent<SkinnedMeshRenderer>()) & 0xffffu;
            Assert.AreNotEqual(0u, selection);
            Assert.IsTrue(HoObjectBufferRegistry.IsSelectionMember(surface, selection));

            var layer = new HoPostLayer
            {
                effect = HoPostEffect.LevelAdjustment,
                parameters0 = new Vector4(0, 1, 1, 0),
                parameters1 = new Vector4(.35f, 0, 0, 0),
                maskSource = HoACQueryKind.SelectionGroup,
                maskSemanticName = "cutout",
                useMask = true
            };
            post.layers.Override(new List<HoPostLayer> { layer });
            post.Enable.Override(true);
            Color[] masked = Draw();
            int pixels = masked.Where((value, i) => Vector4.Distance(value, baseline[i]) > .005f).Count();
            Assert.Greater(pixels, 40, $"No selected cutout with {samples} samples.");
            Assert.Less(pixels, baseline.Length / 10, "The selection leaked into other objects or the sky.");

            // Zero alpha must remove the selected pixels, even when no fallback material is active.
            var transparent = Own(new Texture2D(1, 1, TextureFormat.RGBA32, false));
            transparent.SetPixel(0, 0, Color.clear);
            transparent.Apply();
            cutout.SetTexture("_BaseMap", transparent);
            var clear = Draw();
            post.Enable.Override(false);
            var clearReference = Draw();
            Assert.IsFalse(clear.Where((value, i) => Vector4.Distance(value, clearReference[i]) > .005f).Any());
            Assert.IsFalse(Shader.IsKeywordEnabled("_HO_OBJECT_BUFFER_MSAA"));
        }

        [Test]
        public void LightingSharesOneCameraSnapshotWithIndependentLayerMasksAndSamplingOrder()
        {
            var otherLayer = 1 << (Layer - 1);
            var local = Node("Local").AddComponent<Light>();
            local.type = LightType.Point;
            local.gameObject.layer = Layer - 1;
            local.lightmapBakeType = LightmapBakeType.Realtime;
            var excluded = Node("Unsupported mask").AddComponent<Light>();
            excluded.type = LightType.Spot;
            excluded.cullingMask = 1;
            var snapshot = new HoRTLightSnapshot();
            var split = snapshot.Select(Layers | otherLayer, HoRTLightOrder.LocalThenDirectional);
            Assert.AreEqual(2, split.count);
            Assert.AreEqual(1, split.localCount);
            Assert.AreEqual(1, split.excluded);
            CollectionAssert.AreEqual(new[] { local, RenderSettings.sun }, split.keys);
            var first = snapshot.Select(Layers | otherLayer, HoRTLightOrder.InstanceId);
            Assert.AreEqual(2, first.count);
            Assert.AreEqual(local.GetInstanceID() > RenderSettings.sun.GetInstanceID(), first.values[0].IsDirectional);
            var old = split.values[0];

            // A second producer sees the same numeric light values until the next camera invocation.
            local.transform.position += Vector3.right;
            var indirectOnly = snapshot.Select(otherLayer, HoRTLightOrder.InstanceId);
            Assert.AreEqual(1, indirectOnly.count);
            Assert.AreEqual(0, indirectOnly.excluded);
            Assert.AreEqual(old.positionRange, indirectOnly.values[0].positionRange);
            snapshot.Reset();
            var next = snapshot.Select(otherLayer, HoRTLightOrder.InstanceId);
            Assert.AreNotEqual(old.positionRange, next.values[0].positionRange);
            Assert.AreNotEqual(indirectOnly.signature, next.signature);
            var empty = snapshot.Select(0, HoRTLightOrder.LocalThenDirectional);
            Assert.AreEqual(0, empty.count);
            Assert.AreEqual(1, empty.values.Length);
            Assert.IsEmpty(empty.keys);
        }

        [Test]
        public void ClosingOneCameraAndSwitchingOffTheOtherRetiresOnlyTheirOwnHistories()
        {
            Prepare();
            var ao = profile.Add<HoGTAOVolume>();
            var di = profile.Add<HoRTDIVolume>();
            var gi = profile.Add<HoRTGIVolume>();
            var rt = profile.Add<HoRTVolume>();
            ao.enable.Override(true);
            di.enable.Override(true);
            gi.enable.Override(true);
            rt.enable.Override(true);
            Draw();

            const System.Reflection.BindingFlags fields =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var gtao = renderer.rendererFeatures.OfType<HoGTAORendererFeature>().Single();
            var histories = (System.Collections.IDictionary)gtao.GetType().GetField("cameraHistories", fields).GetValue(gtao);
            var first = camera;
            var firstView = direct.SceneViewForCamera(first);
            var firstDirect = direct.ContextForCamera(first);
            var firstIndirect = indirect.ContextForCamera(first);
            Assert.IsTrue(firstView.IsValid);
            Assert.AreEqual(1, histories.Count);
            Assert.IsNotNull(firstDirect.reservoirs);
            Assert.IsNotNull(firstIndirect.reservoirs);

            camera = Own(Object.Instantiate(first.gameObject)).GetComponent<Camera>();
            Draw();
            var secondDirect = direct.ContextForCamera(camera);
            var secondIndirect = indirect.ContextForCamera(camera);
            Assert.AreNotSame(firstDirect, secondDirect);
            Assert.AreNotSame(firstIndirect, secondIndirect);
            Assert.AreEqual(2, histories.Count);

            Object.DestroyImmediate(first.gameObject);
            Draw();
            HoRTRendererFeature.CollectRetired();
            Assert.AreEqual(1, histories.Count, "The destroyed camera still owns GTAO history");
            Assert.IsFalse(firstView.IsValid, "A deleted camera must leave the shared RT registry");
            Assert.IsNull(firstDirect.reservoirs);
            Assert.IsNull(firstIndirect.reservoirs);
            Assert.AreSame(secondDirect, direct.ContextForCamera(camera));
            Assert.AreSame(secondIndirect, indirect.ContextForCamera(camera));
            Assert.IsTrue(witness.direct && witness.indirect);

            di.enable.Override(false);
            ao.enable.Override(false);
            Draw();
            HoRTRendererFeature.CollectRetired();
            Assert.IsTrue(!witness.direct && witness.indirect);
            Assert.AreEqual(0, histories.Count);
            Assert.IsNull(direct.ContextForCamera(camera));
            Assert.IsNull(secondDirect.reservoirs);
            Assert.AreSame(secondIndirect, indirect.ContextForCamera(camera));

            rt.enable.Override(false);
            Draw();
            HoRTRendererFeature.CollectRetired();
            Assert.IsFalse(witness.direct || witness.indirect);
            Assert.IsNull(indirect.ContextForCamera(camera));
            Assert.IsNull(secondIndirect.reservoirs);
        }

        Light AddFillLight()
        {
            var fill = Node("Fill light").AddComponent<Light>();
            fill.type = LightType.Point;
            fill.transform.position = new Vector3(1, 1, -2);
            fill.lightmapBakeType = LightmapBakeType.Realtime;
            return fill;
        }

        [Test]
        public void SingleLightKeepsCutoutVisibilityAndDropsOnlyDenoiserResources()
        {
            Prepare();
            direct.Settings.lightLayers = Layers;
            profile.Add<HoRTVolume>().enable.Override(true);
            profile.Add<HoRTGIVolume>().enable.Override(false);
            var di = profile.Add<HoRTDIVolume>();
            di.enable.Override(true);
            di.useEnvironment.Override(false);
            di.denoise.Override(true);
            di.finalSampling.Override(HoRTDIFinalSampling.TripleAnalytic);
            Draw();
            var context = direct.ContextForCamera(camera);

            void CheckSingle()
            {
                Assert.IsTrue(witness.direct && !witness.indirect);
                Assert.IsNotNull(context.finalVisibility, "The skinned cutout still needs a material ray.");
                Assert.IsNull(context.nrd);
                Assert.IsNull(context.nrdScale);
                Assert.IsNull(context.nrdOutputDiffuse);
                Assert.IsNull(context.nrdOutputSpecular);
                Assert.IsNull(context.auxiliaryCDF);
                Assert.AreSame(context.diffuse, context.PublishedDiffuse);
                Assert.AreSame(context.specular, context.PublishedSpecular);
                Assert.IsFalse(context.lastTemporal || context.nrdHistoryValid);
                Assert.IsTrue(context.historyValid);
            }

            CheckSingle();
            var fill = AddFillLight();
            Draw();
            Assert.IsNotNull(context.nrd, direct.Status);
            Assert.IsNotNull(context.auxiliaryCDF);
            Assert.AreNotSame(context.diffuse, context.PublishedDiffuse);
            Assert.IsTrue(context.lastNrdReset && context.nrdHistoryValid);

            fill.enabled = false;
            Draw();
            CheckSingle();
            fill.enabled = true;
            Draw();
            Assert.IsNotNull(context.nrd);
            Assert.IsTrue(context.lastNrdReset, "The resumed denoiser cannot read retired history.");
        }

        [Test]
        public void MixedOpaqueMaterialsKeepTheAuthoredSecondaryTexture()
        {
            Prepare();
            profile.Add<HoRTVolume>().enable.Override(true);
            profile.Add<HoRTDIVolume>().enable.Override(false);
            var gi = profile.Add<HoRTGIVolume>();
            gi.enable.Override(true);
            gi.denoise.Override(false);

            // Light returning from the ceiling must keep its albedo even when
            // opaque geometry with a different raster layout joins the same AS.
            var ceiling = Own(new Material(Shader.Find("Ho/Cloth/URP/Cloth")));
            var color = new Color32(64, 128, 192, 255);
            var texture = Own(new Texture2D(2, 2, TextureFormat.RGBA32, false, true));
            texture.SetPixels32(Enumerable.Repeat(color, 4).ToArray());
            texture.Apply();
            ceiling.SetTexture("_BaseMap", texture);
            ceiling.SetColor("_BaseColor", Color.white);
            ceiling.SetFloat("_Metallic", 0);
            var foreign = Own(new Material(Shader.Find("Hidden/HoRP/Tests/MaterialAOOffProbe")));
            Assert.IsFalse(HoRTGISecondaryMaterials.IsSupported(foreign));
            for (int i = 0; i < 24; i++)
            {
                var tile = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
                tile.layer = Layer;
                tile.transform.position = new Vector3(i % 6 * 3 - 7.5f, 3.1f, i / 6 * 4 - 6);
                tile.transform.localScale = new Vector3(2.98f, .2f, 3.98f);
                tile.GetComponent<MeshRenderer>().sharedMaterial = ceiling;
                var blocker = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
                blocker.layer = Layer;
                blocker.transform.position = new Vector3(i - 12, 5, 0);
                blocker.GetComponent<MeshRenderer>().sharedMaterial = foreign;
            }

            Draw();
            var context = indirect.ContextForCamera(camera);
            var rays = AsyncGPUReadback.Request(context.secondary);
            var guides = AsyncGPUReadback.Request(context.history);
            rays.WaitForCompletion();
            guides.WaitForCompletion();
            Assert.IsFalse(rays.hasError || guides.hasError);
            var hit = rays.GetData<uint>();
            var primary = guides.GetData<uint>();
            int valid = 0, wrong = 0;
            for (int i = 0; i < context.secondary.count; i++)
            {
                // HoRTGISecondaryData: material flag 1, position.y, RGBA8 diffuse.
                int at = i * context.secondary.stride / sizeof(uint);
                if (primary[i * context.history.stride / sizeof(uint)] == 0 || hit[at + 11] != 1)
                    continue;
                float y = BitConverter.Int32BitsToSingle((int)hit[at + 1]);
                if (!(y >= 2.999f && y <= 3.201f))
                    continue;
                ++valid;
                uint rgba = hit[at + 4];
                if (Math.Abs((int)(rgba & 255) - color.r) > 1 || Math.Abs((int)((rgba >> 8) & 255) - color.g) > 1 ||
                    Math.Abs((int)((rgba >> 16) & 255) - color.b) > 1)
                    ++wrong;
            }
            Assert.Greater(valid, 100, "Expected secondary bounces to reach the ceiling tiles.");
            Assert.AreEqual(0, wrong, $"Incorrect diffuse color on {wrong} of {valid} ceiling hits.");
        }

        [Test]
        public void IndirectHistorySurvivesChangingReuseStagesAndRestartsOnResize()
        {
            Prepare();
            profile.Add<HoRTVolume>().enable.Override(true);
            profile.Add<HoRTDIVolume>().enable.Override(false);
            var gi = profile.Add<HoRTGIVolume>();
            gi.enable.Override(true);
            gi.denoise.Override(false);
            Draw();
            var context = indirect.ContextForCamera(camera);
            var reservoirs = context.reservoirs;
            Assert.AreEqual(2 * context.arrayPitch, reservoirs.count);
            Assert.AreEqual(1, context.frame);
            Assert.IsFalse(context.lastTemporal);
            for (int i = 0; i < 4; i++)
            {
                indirect.Settings.temporal = (i & 1) == 0;
                indirect.Settings.spatial = (i & 2) == 0;
                Draw();
                Assert.IsTrue(witness.indirect && !witness.direct);
                Assert.AreSame(reservoirs, context.reservoirs);
                Assert.AreEqual(i + 2, context.frame);
                if (!indirect.Settings.temporal)
                    Assert.IsFalse(context.lastTemporal);
            }
            indirect.Settings.temporal = indirect.Settings.spatial = true;
            HoUrpExtension.CameraOutput.HoCameraHistory.Cut(camera);
            Draw();
            Assert.IsFalse(context.lastTemporal);
            Assert.AreSame(reservoirs, context.reservoirs);
            output.Release();
            output = Own(new RenderTexture(151, 103, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
            output.Create();
            Draw();
            Assert.AreNotSame(reservoirs, context.reservoirs);
            Assert.AreEqual(2 * 10 * 7 * 256, context.reservoirs.count);
            Assert.AreEqual(1, context.frame);
            Assert.IsFalse(context.lastTemporal);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MultipleGameCameraRequestsWithinOneFrameUseOneDenoiserClock(bool indirectFirst)
        {
            Prepare(indirectFirst: indirectFirst);
            AddFillLight(); // Exercise RELAX with a stochastic light selection.
            profile.Add<HoRTVolume>().enable.Override(true);
            var di = profile.Add<HoRTDIVolume>();
            var gi = profile.Add<HoRTGIVolume>();
            di.enable.Override(true);
            di.denoise.Override(true);
            gi.enable.Override(true);
            gi.denoise.Override(true);

            var frame = Time.frameCount;
            var expected = Time.unscaledTimeAsDouble;
            for (int i = 0; i < 3; ++i)
            {
                Draw();
                Assert.AreEqual(frame, Time.frameCount);
                Assert.IsTrue(witness.direct && witness.indirect);
                var directDenoiser = direct.ContextForCamera(camera).nrd;
                var indirectDenoiser = indirect.ContextForCamera(camera).nrd.core;
                Assert.AreEqual(expected, directDenoiser.CurrentSampleTime, "Direct lighting follows the Game frame.");
                Assert.AreEqual(expected, indirectDenoiser.CurrentSampleTime, "Indirect lighting drifted between render requests.");
                Assert.AreEqual(30u, indirectDenoiser.AppliedSettings.diffFrames, "No new Game frame has elapsed.");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OnlyWhenUsedFollowsEachLayerAndReleasesOldViews(bool indirectFirst)
        {
            Prepare(indirectFirst: indirectFirst);
            profile.Add<HoRTVolume>().enable.Override(true);
            profile.Add<HoRTDIVolume>().enable.Override(true);
            profile.Add<HoRTGIVolume>().enable.Override(true);
            var post = profile.Add<HoPostVolume>();
            post.Enable.Override(true);
            direct.Settings.onlyWhenUsed = true;
            indirect.Settings.onlyWhenUsed = true;
            post.layers.Override(new List<HoPostLayer>
            {
                new() { effect = HoPostEffect.RTGI, intensity = 0 },
                new() { effect = HoPostEffect.RTDI, enabled = false }
            });
            Draw();
            Assert.IsFalse(witness.direct || witness.indirect);
            Assert.IsNull(direct.ContextForCamera(camera));
            Assert.IsNull(indirect.ContextForCamera(camera));

            post.layers.Override(new List<HoPostLayer> { new() { effect = HoPostEffect.RTGI } });
            Draw();
            Assert.IsTrue(!witness.direct && witness.indirect);
            var gi = indirect.ContextForCamera(camera);
            Assert.IsNotNull(gi.reservoirs);
            post.layers.Override(new List<HoPostLayer> { new() { effect = HoPostEffect.RTDI } });
            Draw();
            HoRTRendererFeature.CollectRetired();
            Assert.IsTrue(witness.direct && !witness.indirect);
            Assert.IsNull(gi.reservoirs);

            post.Enable.Override(false);
            Draw();
            Assert.IsFalse(witness.direct || witness.indirect);
            indirect.Settings.onlyWhenUsed = false;
            Draw();
            Assert.IsTrue(!witness.direct && witness.indirect, "External consumers can keep their product.");
        }

        [Test]
        public void DebugNeedsProductButCannotEnableDisabledVolume()
        {
            Prepare();
            profile.Add<HoRTVolume>().enable.Override(true);
            profile.Add<HoPostVolume>().Enable.Override(false);
            direct.Settings.onlyWhenUsed = indirect.Settings.onlyWhenUsed = true;
            var di = profile.Add<HoRTDIVolume>();
            var gi = profile.Add<HoRTGIVolume>();
            di.enable.Override(true);
            gi.enable.Override(true);
            di.debugMode.Override(HoRTDIDebugMode.Diffuse);
            gi.debugMode.Override(HoRTGIDebugMode.Diffuse);
            di.debugInGameView.Override(false);
            gi.debugInGameView.Override(true);
            Draw();
            Assert.IsTrue(!witness.direct && witness.indirect);
            gi.enable.Override(false);
            di.debugInGameView.Override(true);
            Draw();
            Assert.IsTrue(witness.direct && !witness.indirect);
            di.enable.Override(false);
            Draw();
            Assert.IsFalse(witness.direct || witness.indirect);
        }

        [Test]
        public void RequestedLayerChecksSceneViewAndMaskPreview()
        {
            var post = profile.Add<HoPostVolume>();
            post.Enable.Override(true);
            var layer = HoPostLayer.Create(HoPostEffect.RTGI);
            post.layers.Override(new List<HoPostLayer> { layer });
            post.ShowInSceneView.Override(false);
            Assert.IsFalse(HoLightingMix.Requested(post, CameraType.SceneView, HoPostEffect.RTGI));
            Assert.IsFalse(HoLightingMix.Requested(post, CameraType.Reflection, HoPostEffect.RTGI));
            Assert.IsTrue(HoLightingMix.Requested(post, CameraType.Game, HoPostEffect.RTGI));
            Assert.IsFalse(HoLightingMix.Requested(post, CameraType.Game, HoPostEffect.RTDI));
            post.ShowInSceneView.Override(true);
            Assert.IsTrue(HoLightingMix.Requested(post, CameraType.SceneView, HoPostEffect.RTGI));
            layer.debugMask = true;
            Assert.AreEqual(HoLightingMix.TryCreate(layer, out _),
                HoLightingMix.Requested(post, CameraType.Game, HoPostEffect.RTGI));
        }

        [Test]
        public void ProductsFollowTheirOwnSwitchesAndSkinnedCutoutsUpdateAllViews()
        {
            Prepare();
            AddFillLight(); // Exercise RELAX with a stochastic light selection.
            var host = profile.Add<HoRTVolume>();
            var di = profile.Add<HoRTDIVolume>();
            var gi = profile.Add<HoRTGIVolume>();
            var stack = profile.Add<HoPostVolume>();
            stack.layers.Override(new List<HoPostLayer>
            {
                new() { effect = HoPostEffect.RTDI },
                new() { effect = HoPostEffect.RTGI }
            });
            stack.Enable.Override(true);
            // The host project's default volume profile can already have RTGI enabled.
            // Check the defaults, then explicitly override any inherited state in this view.
            Assert.IsFalse(host.enable.value || di.enable.value || gi.enable.value);
            host.enable.Override(false);
            di.enable.Override(false);
            gi.enable.Override(false);
            var idle = Draw();
            Assert.IsFalse(witness.direct || witness.indirect);
            host.enable.Override(true);
            di.enable.Override(true);
            var diOnly = Draw();
            Assert.IsTrue(witness.direct && !witness.indirect, direct.Status);
            Assert.IsTrue(diOnly.Where((c, i) => Vector4.Distance(c, idle[i]) > .005f).Any(), "DI must reach the camera.");
            di.enable.Override(false);
            gi.enable.Override(true);
            Draw();
            Assert.IsTrue(!witness.direct && witness.indirect, indirect.Status);
            di.enable.Override(true);
            di.denoise.Override(true);
            gi.denoise.Override(true);
            Draw();
            Assert.IsTrue(witness.direct && witness.indirect);
            var first = direct.SceneViewForCamera(camera);
            var second = indirect.SceneViewForCamera(camera);
            Assert.AreEqual(1, first.Scene.CutoutCount, string.Join("; ", first.Scene.Rejections));
            Assert.AreEqual(1, second.Scene.CutoutCount, string.Join("; ", second.Scene.Rejections));
            uint revisionA = first.Scene.Revision;
            uint revisionB = second.Scene.Revision;
            bone.localPosition = Vector3.right * .25f;
            Draw();
            Assert.IsFalse(first.IsValid || second.IsValid, "Views from the previous camera epoch must expire.");
            Assert.Greater(direct.SceneViewForCamera(camera).Scene.Revision, revisionA);
            Assert.Greater(indirect.SceneViewForCamera(camera).Scene.Revision, revisionB);
            Assert.AreEqual("RELAX", direct.ContextForCamera(camera).nrdStatus);
            Assert.AreEqual("RELAX diffuse", indirect.ContextForCamera(camera).nrdStatus);
            // Compare the same pose. The cutout moved between the two captures.
            bone.localPosition = Vector3.zero;
            host.enable.Override(false);
            var restored = Draw();
            Assert.IsFalse(witness.direct || witness.indirect);
            Assert.IsFalse(restored.Where((c, i) => Vector4.Distance(c, idle[i]) > .005f).Any(),
                "Disabling the RT scene must remove all light contributions in the original pose.");
        }
    }

    internal sealed class PublishedProductsProbe : ScriptableRendererFeature
    {
        internal bool ran, direct, indirect;
        internal int available, rejected;
        internal readonly List<Light> scheduled = new();
        internal readonly List<Light> overBudget = new();
        internal string failure;
        private Probe pass;

        public override void Create() => pass = new Probe(this) { renderPassEvent = RenderPassEvent.AfterRendering };
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) => renderer.EnqueuePass(pass);

        sealed class Probe : ScriptableRenderPass
        {
            readonly PublishedProductsProbe owner;
            internal Probe(PublishedProductsProbe owner) => this.owner = owner;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                owner.ran = true;
                var products = frame.Contains<HoLightingProducts>() ? frame.Get<HoLightingProducts>() : null;
                owner.direct = products != null && products.directEnabled && products.directDiffuse.IsValid() && products.directSpecular.IsValid();
                owner.indirect = products != null && products.indirectEnabled && products.indirectDiffuse.IsValid();
                owner.available = owner.rejected = 0;
                owner.scheduled.Clear();
                owner.overBudget.Clear();
                owner.failure = string.Empty;
                if (!frame.Contains<HoRTShadowRenderGraphResources>()) return;
                foreach (var product in frame.Get<HoRTShadowRenderGraphResources>().Products)
                {
                    if (product.Status == HoRTShadowProductStatus.Available && product.Raw.IsValid() && product.Visibility.IsValid())
                    {
                        owner.available++;
                        owner.scheduled.Add(product.Light);
                    }
                    else
                    {
                        if (product.Status == HoRTShadowProductStatus.BudgetExceeded) owner.overBudget.Add(product.Light);
                        owner.rejected++;
                        owner.failure = product.Reason;
                    }
                }
            }
        }
    }
}
