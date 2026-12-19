using System;
using System.IO;
using System.Collections.Generic;
using HoUrpExtension.CharacterShadow;
using HoUrpExtension.ObjectBuffer;
using HoUrpExtension.Shadows;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class ShadowBoundaryProbe
{
    public static void Run()
    {
        string folder = HoValidationRenderer.Output();
        int idx = 0, failed = 0;
        void Require(bool ok, string message)
        {
            if (!ok)
                throw new Exception(message);
        }

        void Expect(string label, bool pass, string detail)
        {
            ++idx;
            if (!pass)
                ++failed;
            File.AppendAllText(Path.Combine(folder, "checks.tsv"), $"{(pass ? 1 : 0)}\t{label}\t{detail}\n");
        }

        File.WriteAllText(Path.Combine(folder, "checks.tsv"), "ok\tlabel\tdetail\n");
        var previousGraphics = GraphicsSettings.defaultRenderPipeline;
        var previousQuality = QualitySettings.renderPipeline;
        var previousAsync = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        var created = new List<Object>();
        RenderTexture target = null;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        try
        {
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            created.Add(renderer);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            created.Add(profile);
            var global = new GameObject("Camera A controls");
            global.layer = 28;
            created.Add(global);
            var vol = global.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1e6f;
            vol.sharedProfile = profile;
            var feature = ScriptableObject.CreateInstance<HoShadowsRendererFeature>();
            created.Add(feature);
            feature.CharacterSettings.resolution = HoCharacterShadowResolution.R1024;
            renderer.rendererFeatures.Add(feature);
            var v = profile.Add<HoShadowsVolume>();
            var role = v.characterShadows;
            var master = v.enable;
            var res = v.characterResolution;
            res.Override(HoCharacterShadowResolution.R1024);
            var radiusParam = v.characterSoftnessWorld;
            radiusParam.Override(.005f);
            var debugView = v.characterDebugInGameView;
            var debug = v.characterDebugMode;
            var regular = v.regularShadows;
            Expect("new defaults", !regular.value && !master.value && !role.value, "three controls");
            regular.Override(false);
            var pipeline = UniversalRenderPipelineAsset.Create(renderer);
            created.Add(pipeline);
            pipeline.shadowDistance = 50;
            pipeline.shadowCascadeCount = 1;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            var sunObject = new GameObject("CS Test Sun");
            created.Add(sunObject);
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Hard;
            sun.intensity = 1;
            RenderSettings.sun = sun;
            var cameraObject = new GameObject("CS Test Camera");
            created.Add(cameraObject);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1.6f;
            camera.aspect = 1;
            camera.transform.position = new Vector3(4, 2, -6);
            camera.transform.LookAt(Vector3.zero);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var receiver = GameObject.CreatePrimitive(PrimitiveType.Quad);
            created.Add(receiver);
            receiver.transform.localScale = Vector3.one * 2;
            var receiverRenderer = receiver.GetComponent<MeshRenderer>();
            receiverRenderer.shadowCastingMode = ShadowCastingMode.Off;
            var probeMaterial = new Material(Shader.Find("Hidden/Ho-CharacterShadow/ValidationProbe"));
            created.Add(probeMaterial);
            receiverRenderer.sharedMaterial = probeMaterial;
            var group = receiver.AddComponent<HoObjectBufferGroup>();
            RegionFixture.Add(group, new RegionFixture { name = "Receiver", includeChildren = false, renderers = new Object[] { receiverRenderer } });
            group.Apply();
            var cs = receiver.AddComponent<HoCharacterShadow>();
            cs.objectGroup = group;
            cs.receiverSelectionIds.Add("Receiver");
            cs.center = Vector3.zero;
            cs.size = new Vector3(1.25f, 1.25f, 0.5f);
            var caster = GameObject.CreatePrimitive(PrimitiveType.Cube);
            created.Add(caster);
            caster.transform.position = new Vector3(0, 0, -5);
            caster.transform.localScale = new Vector3(1, 1, 0.3f);
            var casterRenderer = caster.GetComponent<MeshRenderer>();
            var casterMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            created.Add(casterMaterial);
            casterRenderer.sharedMaterial = casterMaterial;
            casterRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            Require(!GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), casterRenderer.bounds), "Test caster is not off-screen");
            camera.GetUniversalAdditionalCameraData().volumeLayerMask = 1 << 28;
            var camera2 = Object.Instantiate(cameraObject).GetComponent<Camera>();
            created.Add(camera2.gameObject);
            camera2.name = "No shadows";
            camera2.GetUniversalAdditionalCameraData().volumeLayerMask = 1 << 27;
            target = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32);
            target.Create();
            void Shot(string label, bool dark, Camera cam = null, bool? active = null, bool compare = true)
            {
                cam = cam ?? camera;
                var stack = VolumeManager.instance.stack;
                if (stack != null)
                    VolumeManager.instance.Update(stack, cam.transform, cam.GetUniversalAdditionalCameraData().volumeLayerMask);
                RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                if (label == null)
                    return;
                var old = RenderTexture.active;
                RenderTexture.active = target;
                var tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                tex.Apply();
                var c = tex.GetPixel(128, 128).r;
                var outer = tex.GetPixel(15, 15).r;
                File.WriteAllBytes(Path.Combine(folder, label + ".png"), tex.EncodeToPNG());
                bool published = Shader.GetGlobalFloat("_HoCSActive") > .5f;
                float atlas = Shader.GetGlobalVector("_HoCSAtlasSize").z;
                float radius = Shader.GetGlobalFloat("_HoCSSoftnessRadius");
                Object.DestroyImmediate(tex);
                RenderTexture.active = old;
                Expect(label, (!compare || (dark ? c < .2f : c > .8f)) && (!active.HasValue || active == published), $"center {c:F4} outer {outer:F4} active={published} size={atlas} world={radius} receiver={cs.status}");
            }

            Shot(null, false);
            Shot("01-off", false, null, false);
            master.Override(true);
            role.Override(true);
            Shot("02-shadow", true, null, true);
            Shot("03-no-volume-camera", false, camera2, false);
            Shot("04-shadow-return", true, null, true);
            casterRenderer.shadowCastingMode = ShadowCastingMode.Off;
            Shot("05-caster-disabled", false);
            casterRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            cs.enabled = false;
            Shot("06-component-disabled", false, null, false);
            cs.enabled = true;
            cs.receiverSelectionIds.Clear();
            cs.receiverSelectionIds.Add("NotAReceiver");
            Shot("07-missing", false);
            cs.receiverSelectionIds.Clear();
            Shot("08-empty", false);
            cs.receiverSelectionIds.Add("Receiver");
            Shot("09-named", true, null, true);
            role.Override(false);
            Shot("10-role-muted", false, null, false);
            role.Override(true);
            res.Override(HoCharacterShadowResolution.R512);
            Shot("11-resolution", true, null, true);
            Expect("512", Mathf.Approximately(Shader.GetGlobalVector("_HoCSAtlasSize").z, 512), "one tile");
            radiusParam.Override(.01f);
            Shot("12-softness", true, null, true);
            Expect("softness", Mathf.Approximately(Shader.GetGlobalFloat("_HoCSSoftnessRadius"), .01f), "0.01m");
            sun.shadows = LightShadows.Soft;
            Shot("13-soft-light", true, null, true);
            sun.shadows = LightShadows.Hard;
            camera.allowDynamicResolution = true;
            Shot("14-dynamic", true, null, true);
            camera.allowDynamicResolution = false;
            master.Override(false);
            Shot("15-master-muted", false, null, false);
            master.Override(true);
            Shot("16-master-restore", true, null, true);
            debugView.Override(true);
            debug.Override(HoCharacterShadowDebugMode.Atlas);
            Shot("17-atlas-preview", false, null, true, false);
            debug.Override(HoCharacterShadowDebugMode.Character);
            Shot("18-tile-preview", false, null, true, false);
            debug.Override(HoCharacterShadowDebugMode.Off);
            Shot("19-preview-off", true, null, true);
            sun.shadows = LightShadows.None;
            Shot("20-no-sun-shadows", false, null, false);
            sun.shadows = LightShadows.Hard;
            Shot("21-sun-restored", true, null, true);
            regular.Override(true);
            Shot("22-both", true, null, true);
            role.Override(false);
            Shot("23-regular-only", false, null, false);
            role.Override(true);
            Shot("24-both-again", true, null, true);
            regular.Override(false);
            Shot("25-role-only-again", true, null, true);
            master.Override(false);
            regular.Override(true);
            Shot("26-master-mutes-both", false, null, false);
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = previousGraphics;
            QualitySettings.renderPipeline = previousQuality;
            ShaderUtil.allowAsyncCompilation = previousAsync;
            if (target)
            {
                target.Release();
                Object.DestroyImmediate(target);
            }

            for (int i = created.Count - 1; i >= 0; --i)
                if (created[i])
                    Object.DestroyImmediate(created[i]);
            var summary = $"[CharacterShadow] checks={idx} failed={failed}";
            Debug.Log(summary);
            File.WriteAllText(Path.Combine(folder, "run.txt"), summary);
        }

        if (failed != 0)
            throw new Exception("shadow checks failed");
    }
}
