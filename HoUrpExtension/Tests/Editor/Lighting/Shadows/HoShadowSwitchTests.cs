using System;
using System.Collections.Generic;
using HoUrpExtension.CharacterShadow;
using HoUrpExtension.CharacterSpecialization;
using HoUrpExtension.GeometryBuffer;
using HoUrpExtension.ObjectBuffer;
using HoUrpExtension.RTShadow;
using HoUrpExtension.Shadows;
using HoUrpExtension.SurfaceBuffer;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests.Shadows
{
    // The atlas and the opaque receiver are separate products. Reading only the atlas
    // would not catch a broken character-only path on actual Ho materials.
    public sealed class HoShadowSwitchTests
    {
        const int Layer = 28;
        const int Mask = 1 << Layer;
        readonly List<Object> owned = new();
        T Own<T>(T item) where T : Object { owned.Add(item); return item; }

        GameObject Node(string name, PrimitiveType? shape = null)
        {
            var item = Own(shape.HasValue ? GameObject.CreatePrimitive(shape.Value) : new GameObject());
            item.name = name;
            item.layer = Layer;
            return item;
        }

        [Test]
        public void InvalidCasterCannotEraseAnEarlierShadowExtent()
        {
            var go = new GameObject("Local shadow volume");
            try
            {
                var subject = go.AddComponent<HoCharacterShadow>();
                var sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
                var corners = new Vector3[8];
                subject.GetWorldCorners(corners);
                var valid = new Bounds(new Vector3(0, 1, -20), Vector3.one);
                var badCenter = new Bounds(new Vector3(0, float.NaN, 0), Vector3.one);
                var badSize = new Bounds(Vector3.zero, new Vector3(1, 1, float.PositiveInfinity));
                var near = new Bounds(new Vector3(0, 1, -2), Vector3.one);
                HoCharacterShadowSlice Fit(params Bounds[] casters) => HoCharacterShadowProjection.Build(
                    subject, sun, corners, new List<Bounds>(casters), 1024, 1, 1, 1);

                var control = Fit(valid, near);
                Assert.NotNull(control);
                Assert.Greater(control.farPlane, 20);
                foreach (var slice in new[] { Fit(valid, badCenter, near), Fit(near, valid, badCenter),
                    Fit(badSize, valid, near), Fit(valid, near, badSize) })
                {
                    Assert.NotNull(slice);
                    Assert.AreEqual(control.farPlane, slice.farPlane);
                    Assert.AreEqual(control.worldToShadow, slice.worldToShadow);
                }
                Assert.AreEqual(Fit().worldToShadow, Fit(badCenter, badSize).worldToShadow);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void InvalidReceiverDoesNotPublishAShadowProjectionAndCanRecover()
        {
            var go = new GameObject("Local shadow receiver");
            try
            {
                var subject = go.AddComponent<HoCharacterShadow>();
                var sun = go.AddComponent<Light>();
                var corners = new Vector3[8];
                subject.GetWorldCorners(corners);
                var casters = new List<Bounds>();
                var cache = new HoCharacterShadowSlice();
                HoCharacterShadowSlice Fit() => HoCharacterShadowProjection.Rebuild(
                    subject, sun, corners, casters, 1024, 1, 1, 1, cache);

                Assert.AreSame(cache, Fit());
                corners[1].x = float.NaN;
                Assert.IsNull(Fit());
                subject.GetWorldCorners(corners);
                corners[0].z = float.PositiveInfinity;
                Assert.IsNull(Fit());
                subject.GetWorldCorners(corners);
                Assert.AreSame(cache, Fit());
                Assert.IsTrue(float.IsFinite(cache.farPlane));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void CharacterOnlyShadesClothIndependentlyAndReleasesEachCameraResult() => CheckReceiver(false);

        [Test]
        public void HoCharacterLightingDeliversTheSameFillUnderACastShadow() => CheckReceiver(true);

        private void CheckReceiver(bool checkFill)
        {
            var oldGraphics = GraphicsSettings.defaultRenderPipeline;
            var oldQuality = QualitySettings.renderPipeline;
            var oldSun = RenderSettings.sun;
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            var active = RenderTexture.active;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var renderer = Own(ScriptableObject.CreateInstance<UniversalRendererData>());
                renderer.rendererFeatures.Add(Own(ScriptableObject.CreateInstance<HoGeometryBufferRendererFeature>()));
                renderer.rendererFeatures.Add(Own(ScriptableObject.CreateInstance<HoObjectBufferRendererFeature>()));
                renderer.rendererFeatures.Add(Own(ScriptableObject.CreateInstance<HoShadowsRendererFeature>()));
                if (checkFill) renderer.rendererFeatures.Add(Own(ScriptableObject.CreateInstance<HoCharacterSpecializationRendererFeature>()));
                var witness = Own(ScriptableObject.CreateInstance<ShadowSwitchWitness>());
                renderer.rendererFeatures.Add(witness);
                var pipeline = Own(UniversalRenderPipelineAsset.Create(renderer));
                pipeline.msaaSampleCount = 1;
                pipeline.shadowDistance = 30;
                pipeline.shadowCascadeCount = 1;
                using (var so = new SerializedObject(pipeline))
                {
                    so.FindProperty("m_MainLightShadowsSupported").boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline = pipeline;

                var volume = Node("Shadow switches").AddComponent<Volume>();
                var profile = Own(ScriptableObject.CreateInstance<VolumeProfile>());
                volume.isGlobal = true;
                volume.priority = 1e6f;
                volume.sharedProfile = profile;
                var surfaces = profile.Add<HoSurfaceBufferVolume>();
                surfaces.enable.Override(true);
                surfaces.materialSurface.Override(true);
                surfaces.alwaysProduce.Override(false);
                profile.Add<HoObjectBufferVolume>().enable.Override(true);
                var settings = profile.Add<HoShadowsVolume>();
                settings.characterResolution.Override(HoCharacterShadowResolution.R512);

                var sun = Node("Main sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Hard;
                sun.cullingMask = Mask;
                RenderSettings.sun = sun;
                var camera = Node("Character receiver").AddComponent<Camera>();
                camera.enabled = false;
                camera.cullingMask = Mask;
                camera.orthographic = true;
                camera.orthographicSize = 1.5f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.allowMSAA = false;
                camera.transform.position = new Vector3(4, 2, -6);
                camera.transform.LookAt(Vector3.zero);
                camera.GetUniversalAdditionalCameraData().volumeLayerMask = Mask;

                var receiver = Node("Receiver", PrimitiveType.Quad);
                receiver.transform.localScale = Vector3.one * 2;
                var mesh = receiver.GetComponent<MeshRenderer>();
                mesh.shadowCastingMode = ShadowCastingMode.Off;
                var cloth = Own(new Material(Shader.Find("Ho/Cloth/URP/Cloth")));
                cloth.SetFloat("_UseShadow", 1);
                cloth.SetFloat("_ReceiveShadows", 1);
                cloth.SetFloat("_MainLightShadowStrength", 1);
                cloth.SetColor("_ShadowColor", Color.black);
                cloth.SetColor("_BaseColor", Color.white);
                var sync = Type.GetType("HoShader.ClothURP.Editor.ClothMaterialUtility, HoShader.ClothURP.Editor", true);
                sync.GetMethod("SyncMaterial").Invoke(null, new object[] { cloth });
                mesh.sharedMaterial = cloth;

                var group = receiver.AddComponent<HoObjectBufferGroup>();
                group.useExplicitSurfaceScope = true;
                group.surfaceScope = new Object[] { mesh };
                group.selections.Add(new HoObjectBufferSelectionEntry { name = "cloth", localId = "cloth", renderers = group.surfaceScope });
                group.Apply();
                var actor = receiver.AddComponent<HoCharacterShadow>();
                actor.objectGroup = group;
                actor.receiverSelectionIds.Add("cloth");
                actor.center = Vector3.zero;
                actor.size = new Vector3(1.25f, 1.25f, .5f);

                var blocker = Node("Off-camera caster", PrimitiveType.Cube);
                blocker.transform.position = new Vector3(0, 0, -5);
                blocker.transform.localScale = new Vector3(1, 1, .3f);
                var caster = blocker.GetComponent<MeshRenderer>();
                caster.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                caster.sharedMaterial = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
                var destination = Own(new RenderTexture(128, 128, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
                destination.Create();
                var sample = Own(new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true));

                float Draw(bool master, bool main, bool role, bool screen = true)
                {
                    settings.enable.Override(master);
                    settings.regularShadows.Override(main);
                    settings.characterShadows.Override(role);
                    witness.ran = false;
                    VolumeManager.instance.Update(camera.transform, Mask);
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.StandardRequest { destination = destination });
                    string label = $"master={master} main={main} character={role} surfaces={screen}";
                    Assert.IsTrue(witness.ran, label);
                    Assert.AreEqual(master && role, witness.atlas, label + " atlas");
                    Assert.AreEqual(master && role && screen, witness.character, label + " character product");
                    Assert.AreEqual(master && main, witness.main, label + " main product");
                    if (!master || !main) Assert.IsFalse(witness.other, label + " unrelated shadow products");
                    RenderTexture.active = destination;
                    sample.ReadPixels(new Rect(64, 64, 1, 1), 0, 0);
                    sample.Apply();
                    RenderTexture.active = active;
                    return sample.GetPixel(0, 0).grayscale;
                }

                if (checkFill)
                {
                    var controls = profile.Add<HoCharacterSpecializationVolume>(true);
                    controls.enable.Override(true);
                    controls.Effects.value.eyeRevealEnabled = controls.Effects.value.hairDropShadowEnabled = false;
                    var lighting = receiver.AddComponent<HoCharacterLighting>();
                    lighting.Key.enabled = false;
                    var fill = lighting.AddFill("fill");
                    fill.normalInfluence = 0;
                    fill.intensity = .5f;
                    // The cloth band's Cast control is independent of the material master.
                    cloth.SetFloat("_ShadowReceive", 1);
                    cloth.SetFloat("_Shadow2ndReceive", 1);
                    cloth.SetColor("_Shadow2ndColor", Color.clear);
                    cloth.SetFloat("_UseEnvironmentLighting", 0);
                    cloth.SetFloat("_UseSpecular", 0);
                    cloth.SetFloat("_UseRim", 0);
                    cloth.SetFloat("_UseBacklight", 0);
                    blocker.transform.position = new Vector3(1.5f, 0, -5);
                    float openLocal = Draw(true, false, true);
                    float openRegular = Draw(true, true, false);
                    controls.actorLighting.Override(true);
                    float litLocal = Draw(true, false, true);
                    float litRegular = Draw(true, true, false);
                    controls.actorLighting.Override(false);
                    blocker.transform.position = new Vector3(0, 0, -5);
                    float local = Draw(true, false, true);
                    float regular = Draw(true, true, false);
                    Assert.Less(local, openLocal - .5f, "The witness must actually receive the local shadow.");
                    Assert.Less(regular, openRegular - .5f, "The witness must actually receive the regular shadow.");
                    controls.actorLighting.Override(true);
                    float fillLocal = Draw(true, false, true);
                    float fillRegular = Draw(true, true, false);
                    TestContext.WriteLine($"Local open {openLocal:F4} -> {litLocal:F4}, blocked {local:F4} -> {fillLocal:F4}");
                    TestContext.WriteLine($"Regular open {openRegular:F4} -> {litRegular:F4}, blocked {regular:F4} -> {fillRegular:F4}");
                    Assert.AreEqual(.5f, litLocal - openLocal, .015f);
                    Assert.AreEqual(.5f, litRegular - openRegular, .015f);
                    Assert.AreEqual(.5f, fillLocal - local, .015f);
                    Assert.AreEqual(.5f, fillRegular - regular, .015f);
                    controls.actorLighting.Override(false);
                    Assert.AreEqual(local, Draw(true, false, true), .005f);
                    return;
                }

                float baseline = Draw(false, true, true);
                Assert.AreEqual(baseline, Draw(true, false, false), .005f);
                float onlyCharacter = Draw(true, false, true);
                Assert.Less(onlyCharacter, baseline - .03f, "The real material must receive the local result without main resolve.");
                Draw(true, true, false);
                Draw(true, true, true);
                Assert.AreEqual(onlyCharacter, Draw(true, false, true), .005f);
                surfaces.materialSurface.Override(false);
                Assert.AreEqual(baseline, Draw(true, false, true, false), .005f);
                surfaces.materialSurface.Override(true);
                Assert.AreEqual(onlyCharacter, Draw(true, false, true), .005f);
                Assert.AreEqual(baseline, Draw(false, false, true), .005f);
            }
            finally
            {
                RenderTexture.active = active;
                GraphicsSettings.defaultRenderPipeline = oldGraphics;
                QualitySettings.renderPipeline = oldQuality;
                RenderSettings.sun = oldSun;
                ShaderUtil.allowAsyncCompilation = oldAsync;
                for (int i = owned.Count - 1; i >= 0; --i)
                    if (owned[i] is GameObject && owned[i]) Object.DestroyImmediate(owned[i]);
                for (int i = owned.Count - 1; i >= 0; --i)
                    if (owned[i]) Object.DestroyImmediate(owned[i]);
                owned.Clear();
            }
        }
    }

    internal sealed class ShadowSwitchWitness : ScriptableRendererFeature
    {
        internal bool ran, atlas, main, character, other;
        Probe pass;
        public override void Create() => pass = new Probe(this) { renderPassEvent = RenderPassEvent.AfterRendering };
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) => renderer.EnqueuePass(pass);

        sealed class Probe : ScriptableRenderPass
        {
            readonly ShadowSwitchWitness owner;
            internal Probe(ShadowSwitchWitness owner) => this.owner = owner;
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                owner.ran = true;
                owner.atlas = frame.Contains<HoCharacterShadowResources>() && frame.Get<HoCharacterShadowResources>().atlas.IsValid();
                var opaque = frame.Contains<HoOpaqueShadowFrameData>() ? frame.Get<HoOpaqueShadowFrameData>() : null;
                bool valid = opaque != null && opaque.Matches(frame.Get<UniversalCameraData>().camera.GetInstanceID());
                owner.main = valid && opaque.MainVisibility.IsValid();
                owner.character = valid && opaque.CharacterVisibility.IsValid();
                owner.other = frame.Contains<HoAdditionalShadowFrameData>() || frame.Contains<HoTransparentShadowSurfaceData>()
                    || frame.Contains<HoRTShadowRenderGraphResources>() || frame.Contains<HoWeightedOitShadowData>();
            }
        }
    }
}
