using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using HoShader.ZMDURP.Universal.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Upgrades the existing formal scene in place; never rebuilds its materials.</summary>
    public static class EndfieldFormalPreviewUpgrade
    {
        const string Root = "Assets/EndfieldPreview";
        const string Scene = Root + "/EndministratorPreview.unity";
        [Serializable] sealed class FileIdentity { public string path; }
        [Serializable] sealed class CameraInputs { public FileIdentity camera; }
        [Serializable] sealed class CameraPose { public float[] sourcePosition, sourceForward, sourceUp; public string capture; }
        [Serializable] sealed class Frame
        {
            public string name, png;
            public int width, height, finitePixels, materialCount;
            public bool rimProducer, ao, depthOfField, floorShadow;
            public float meanDisplayLuminance;
        }
        [Serializable] sealed class Result
        {
            public string schema = "endfield-formal-preview-v1", utc, output, scene = Scene, error;
            public bool passed, reopened, originalMaterialsPreserved, materialFileBytesUnchanged;
            public string[] depthPrepassAdaptedMaterials;
            public int floorShadowDraws;
            public string floorShadowStatus;
            public bool punctualDepthProduced, punctualDepthRequested;
            public string punctualStatus;
            public int punctualSlices, displayPasses;
            public float sharpEnd, blurEnd;
            public string[] features, clips;
            public List<Frame> frames = new List<Frame>();
            public string boundary = "One formal Character material chain. Original material surface parameters preserved; opaque URP DepthOnly is explicitly enabled. Current skeletal capsule SH floor AO and original107–117 DoF replace the old SSAO/Gaussian adapters. Their planar-floor/fullscreen-domain, temporal-reset, resolution and subject-focus adapters remain explicit. Current CharacterShadow role/Rim cast inputs take priority over legacy white visibility. Original CharInfo_Env LUT is selected for this preview, active game environment identity remains unproven. Original-game frame equivalence is not established.";
        }
        static Result result;
        static Camera camera;
        static EndfieldPreviewControls controls;
        static EndfieldPunctualPublisher publisher;
        static UniversalRendererData rendererData;
        static VolumeProfile volumeProfile;
        static Dictionary<string, string> materialHashes;
        static Dictionary<string, string> materialSurfaceSignatures;
        static int phase, ticks;

        public static void Run()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                int index = Array.IndexOf(args, "-endfieldFormalOutput");
                string output = index >= 0 ? Path.GetFullPath(args[index + 1])
                    : Path.GetFullPath("TestResults/FormalPreview-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                if (Directory.Exists(output)) throw new IOException("Preserve earlier output: " + output);
                Directory.CreateDirectory(output);
                result = new Result { output = output, utc = DateTime.UtcNow.ToString("o") };
                string backup = Path.Combine(output, "SourceBackup");
                Directory.CreateDirectory(backup);
                foreach (string file in new[] { Scene, Root + "/PreviewRenderer.asset", Root + "/StudioVolume.asset" })
                    File.Copy(file, Path.Combine(backup, Path.GetFileName(file)));
                materialHashes = Directory.GetFiles(Root + "/Materials", "*.mat").ToDictionary(p => p, Hash);
                materialSurfaceSignatures = materialHashes.Keys.ToDictionary(p => p, SurfaceSignature);
                ShaderUtil.allowAsyncCompilation = false;
                EditorSceneManager.OpenScene(Scene);
                Bind();
                Configure();
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(camera.gameObject.scene, Scene);
                EditorSceneManager.OpenScene(Scene);
                Bind();
                Require(rendererData.rendererFeatures.Count(f => f != null && f.isActive) >= 3, "Saved features missing");
                Require(volumeProfile.components.All(c => c != null), "Volume subasset lost on reopen");
                Require(publisher != null && !publisher.disableRimShadowOcclusionForPreview, "Preview bypass must remain disabled");
                result.reopened = true;
                result.features = rendererData.rendererFeatures.Where(f => f != null).Select(f => f.GetType().FullName).ToArray();
                result.clips = controls.clips.Where(c => c != null).Select(c => c.name).ToArray();
                Require(result.clips.Any(c => c.Contains("ui_overview_loop")), "Real overview animation missing");
                controls.showControls = false;
                controls.animator.enabled = false;
                phase = ticks = 0;
                EditorApplication.update += Tick;
            }
            catch (Exception e) { Finish(e); }
        }

        static void Bind()
        {
            camera = Camera.main;
            controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
            publisher = Object.FindFirstObjectByType<EndfieldPunctualPublisher>();
            rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Root + "/PreviewRenderer.asset");
            volumeProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root + "/StudioVolume.asset");
            Require(camera != null && controls != null && controls.animator != null && rendererData != null && volumeProfile != null,
                "Existing formal scene is incomplete");
        }

        static void Configure()
        {
            rendererData.name = "Endfield character renderer";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Root + "/PreviewURP.asset");
            pipeline.name = "Endfield character URP";
            pipeline.supportsCameraDepthTexture = true;
            pipeline.msaaSampleCount = 1;
            // Retain directional ShadowCaster variants in Player. Actual ordinary
            // light/renderer casting stays disabled; only the floor adapter draws.
            var pipelineSerialized = new SerializedObject(pipeline);
            pipelineSerialized.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            pipelineSerialized.ApplyModifiedPropertiesWithoutUndo();
            // LDR URP grading clamps HDR even when Tonemapping=None. Preserve
            // recovered material highlights until the original display consumer.
            pipeline.colorGradingMode = ColorGradingMode.HighDynamicRange;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            EditorUtility.SetDirty(pipeline);
            foreach (var renderer in controls.animator.GetComponentsInChildren<Renderer>(true))
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) light.shadows = LightShadows.None;
            publisher.disableRimShadowOcclusionForPreview = false;

            // An upgraded scene already has the real cast producer. Never
            // resurrect the legacy all-white visibility policy during upgrade.
            foreach (var rim in rendererData.rendererFeatures.OfType<EndfieldPunctualVisibilityRendererFeature>())
            {
                rim.settings.occlusion = EndfieldPunctualVisibilityRendererFeature.OcclusionMode.Disabled;
                rim.settings.publishCameraDepth = true;
                rim.Create(); EditorUtility.SetDirty(rim);
            }
            result.depthPrepassAdaptedMaterials = EndfieldStageEffectsSetup.EnsureOpaqueCharacterDepth(controls.animator.transform);
            if (volumeProfile.TryGet<Tonemapping>(out var tonemapping)) tonemapping.mode.Override(TonemappingMode.None);
            var sourceDisplay = EndfieldNativeDisplayImport.Prepare(result.output);
            var display = EnsureFeature<EndfieldDisplayRendererFeature>("Endfield original LUT display");
            display.settings.shader = Shader.Find("Hidden/HoShader/Endfield/Display");
            Require(display.settings.shader != null, "Formal display shader missing");
            display.settings.logLut = sourceDisplay.candidates[0].lut;
            display.settings.exposure = sourceDisplay.exposure;
            display.settings.lutParameters = sourceDisplay.lutParams;
            display.settings.vignette1 = sourceDisplay.vignette1;
            display.settings.vignette2 = sourceDisplay.vignette2;
            display.settings.vignetteColor = sourceDisplay.vignetteColor;
            display.settings.inputEvidence = sourceDisplay.inputEvidence + "; explicit preview selection: CharInfo_Env";
            display.Create();
            EditorUtility.SetDirty(display);
            var overview = controls.sourceOverview;
            Require(overview != null, "Formal source camera missing");
            var cameraInputs = JsonUtility.FromJson<CameraInputs>(File.ReadAllText("ProjectSettings/EndfieldCapturedPreviewInputs.json"));
            var pose = JsonUtility.FromJson<CameraPose>(File.ReadAllText(cameraInputs.camera.path));
            overview.capturedPoseAvailable = true;
            overview.capturedSourcePosition = Vec(pose.sourcePosition);
            overview.capturedSourceForward = Vec(pose.sourceForward);
            overview.capturedSourceUp = Vec(pose.sourceUp);
            overview.capturedPoseEvidence = pose.capture + "; formal scene camera import";
            overview.useCapturedPose = true;
            overview.Apply(1.6f);
            controls.useSourceOverview = true;
            controls.animator.enabled = true;
            controls.animator.applyRootMotion = false;
            controls.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EndfieldGridFarStageIntegration.Configure(overview.sourceToPreview, Root, result.output);
            EndfieldOriginalStageIntegration.Configure(overview.sourceToPreview, Root, result.output);
            var shadow = camera.GetComponent<EndfieldStageShadow>();
            if (shadow == null) shadow = camera.gameObject.AddComponent<EndfieldStageShadow>();
            shadow.subject = controls.animator.transform;
            shadow.floor = GameObject.Find("Endfield_UI_Ground")?.GetComponent<MeshRenderer>();
            shadow.sourceSun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
                .Single(l => l.type == LightType.Directional && l.name.StartsWith("Endfield source sun"));
            shadow.sourceEvidence = "Existing recovered source-sun transform; live formal Character ShadowCaster to original MenuFloor only.";
            shadow.enabled = true;
            Require(shadow.floor != null, "Original stage floor missing");
            EnsureFeature<EndfieldStageShadowRendererFeature>("Endfield live character floor shadow").Create();
            EnsureFeature<EndfieldTransparentDepthRendererFeature>("Endfield transparent cloth post depth").Create();
            EndfieldCameraCapabilitiesSetup.Configure(camera, controls.animator.transform, rendererData, volumeProfile);
            EndfieldOverlaySetup.Configure(camera, controls.animator.transform, rendererData);
            EndfieldCharacterShadowSetup.Configure(camera, controls.animator.transform, rendererData);
            if (controls.animator.GetComponentsInChildren<Behaviour>(true)
                .Count(b => b != null && b.GetType().FullName == "MagicaCloth.MagicaBoneCloth") == 5)
            {
                var mc1 = controls.animator.GetComponent<EndfieldMc1Preview>();
                if (mc1 == null) mc1 = controls.animator.gameObject.AddComponent<EndfieldMc1Preview>();
                mc1.subject = controls.animator.transform;
                mc1.explicitEnable = mc1.coordinateAdapterId == EndfieldMc1Preview.RequiredCoordinateAdapter
                    && mc1.coordinateAdapterEvidence != null;
            }
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.dithering = false;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            UpdateFeatureMap();
            foreach (var feature in rendererData.rendererFeatures) if (feature != null) { feature.Create(); EditorUtility.SetDirty(feature); }
            rendererData.SetDirty();
            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(volumeProfile);
            EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
        }

        static T EnsureFeature<T>(string name) where T : ScriptableRendererFeature
        {
            var feature = rendererData.rendererFeatures.OfType<T>().FirstOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<T>();
                feature.name = name;
                AssetDatabase.AddObjectToAsset(feature, rendererData);
                rendererData.rendererFeatures.Add(feature);
            }
            feature.SetActive(true);
            return feature;
        }

        static void UpdateFeatureMap()
        {
            var so = new SerializedObject(rendererData);
            var map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize = rendererData.rendererFeatures.Count;
            for (int i = 0; i < map.arraySize; i++)
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(rendererData.rendererFeatures[i], out string _, out long id);
                map.GetArrayElementAtIndex(i).longValue = id;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Tick()
        {
            try
            {
                if (++ticks < 4) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                if (phase == 0) Capture("01-captured-camera", 1280, 800);
                if (phase == 1)
                {
                    SetFullBodyCamera();
                    Capture("02-full-body", 1280, 900);
                }
                if (phase == 2)
                {
                    var clip = controls.clips.First(c => c != null && c.name.Contains("ui_overview_loop"));
                    clip.SampleAnimation(controls.animator.gameObject, clip.length * .45f);
                    EditorApplication.QueuePlayerLoopUpdate();
                }
                if (phase == 3) Capture("03-animation-pose", 1280, 900);
                if (phase == 4)
                {
                    var nativeCast = camera.GetComponent<EndfieldCharacterShadow>();
                    if (nativeCast != null)
                    {
                        bool previous = nativeCast.enablePunctualShadows;
                        try { nativeCast.enablePunctualShadows = false; Capture("04-no-punctual-cast-input", 1280, 900); }
                        finally { nativeCast.enablePunctualShadows = previous; }
                    }
                    else
                    {
                        var legacy = rendererData.rendererFeatures.OfType<EndfieldPunctualVisibilityRendererFeature>().FirstOrDefault();
                        bool previous = legacy != null && legacy.settings.publishCameraDepth;
                        try { if (legacy != null) legacy.settings.publishCameraDepth = false; Capture("04-no-hair-depth", 1280, 900); }
                        finally { if (legacy != null) legacy.settings.publishCameraDepth = previous; }
                    }
                }
                if (phase == 5)
                {
                    var nativeAo = camera.GetComponent<EndfieldGroundContactOcclusion>();
                    if (nativeAo != null)
                    {
                        bool previous = nativeAo.visualEnabled;
                        try { nativeAo.visualEnabled = false; Capture("05-no-ao", 1280, 900); }
                        finally { nativeAo.visualEnabled = previous; }
                    }
                    else
                    {
                        var legacy = rendererData.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault();
                        bool previous = legacy != null && legacy.isActive;
                        try { if (legacy != null) legacy.SetActive(false); Capture("05-no-ao", 1280, 900); }
                        finally { if (legacy != null) legacy.SetActive(previous); }
                    }
                }
                if (phase == 6)
                {
                    var nativeDoF = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
                    if (nativeDoF != null)
                    {
                        bool previous = nativeDoF.visualEnabled;
                        try { nativeDoF.visualEnabled = false; Capture("06-no-dof", 1280, 900); }
                        finally { nativeDoF.visualEnabled = previous; }
                    }
                    else
                    {
                        volumeProfile.TryGet<DepthOfField>(out var legacy);
                        bool previous = legacy != null && legacy.active;
                        try { if (legacy != null) legacy.active = false; Capture("06-no-dof", 1280, 900); }
                        finally { if (legacy != null) legacy.active = previous; }
                    }
                }
                if (phase == 7)
                {
                    var hair = controls.animator.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                        .Where(m => m != null && m.HasProperty("_MaterialType") && m.GetFloat("_MaterialType") > 2.5f
                            && m.GetFloat("_MaterialType") < 3.5f && m.GetFloat("_Surface") < .5f).Distinct().ToArray();
                    var data = camera.GetUniversalAdditionalCameraData();
                    bool oldPost = data.renderPostProcessing;
                    var nativeDoF = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
                    bool oldNativeDoF = nativeDoF != null && nativeDoF.visualEnabled;
                    var modes = hair.Select(m => m.GetFloat("_DebugMode")).ToArray();
                    try
                    {
                        data.renderPostProcessing = false;
                        if (nativeDoF != null) nativeDoF.visualEnabled = false;
                        foreach (var m in hair) m.SetFloat("_DebugMode", 20);
                        Capture("07-hair-depth-coordinate-errors", 1280, 900);
                        foreach (var m in hair) m.SetFloat("_DebugMode", 21);
                        Capture("08-hair-depth-rim-gates", 1280, 900);
                        foreach (var m in hair) m.SetFloat("_DebugMode", 22);
                        Capture("09-hair-depth-values", 1280, 900);
                    }
                    finally
                    {
                        for (int i = 0; i < hair.Length; i++) hair[i].SetFloat("_DebugMode", modes[i]);
                        data.renderPostProcessing = oldPost;
                        if (nativeDoF != null) nativeDoF.visualEnabled = oldNativeDoF;
                    }
                }
                if (phase == 8)
                {
                    var shadow = camera.GetComponent<EndfieldStageShadow>();
                    shadow.enabled = false;
                    Capture("10-no-floor-shadow", 1280, 900);
                    shadow.enabled = true;
                    Capture("11-complete-animation-pose", 1280, 900);
                    result.floorShadowDraws = shadow.LastExecutedDrawCount;
                    result.floorShadowStatus = shadow.LastStatus;
                    Require(shadow.LastExecutedCameraInstanceId == camera.GetInstanceID() && result.floorShadowDraws > 0,
                        "Floor shadow did not draw the current live character: " + shadow.LastStatus);
                    var transparentDepth = rendererData.rendererFeatures.OfType<EndfieldTransparentDepthRendererFeature>().Single();
                    Require(transparentDepth.LastExecutedCameraInstanceId == camera.GetInstanceID() && transparentDepth.LastExecutedDrawCount > 0,
                        "Transparent cloth post-depth did not execute: " + transparentDepth.LastStatus);
                }
                if (phase == 9)
                {
                    // Save the usable full-body view; the captured camera remains one key away.
                    controls.animator.enabled = true;
                    controls.showControls = true;
                    EditorSceneManager.SaveScene(camera.gameObject.scene, Scene);
                    AssetDatabase.SaveAssets();
                    result.displayPasses = rendererData.rendererFeatures.OfType<EndfieldDisplayRendererFeature>().Single().RecordedFrames;
                    Require(result.displayPasses > 0,
                        "Formal display pass did not record");
                    var nativeCast = camera.GetComponent<EndfieldCharacterShadow>();
                    if (nativeCast != null)
                    {
                        // The native producer currently exposes visibility validity,
                        // not an independent executed-depth diagnostic. Keep the
                        // requested contract distinct from measured production.
                        result.punctualDepthRequested = camera.GetUniversalAdditionalCameraData().requiresDepthTexture;
                        result.punctualDepthProduced = false;
                        result.punctualSlices = nativeCast.LastPunctualVisibilityValid ? EndfieldPunctualPublisher.MaximumLights : 0;
                        result.punctualStatus = nativeCast.LastStatus + "; current camera depth requested; independent executed-depth counter is not exposed by this native producer.";
                        Require(nativeCast.LastExecutedCameraInstanceId == camera.GetInstanceID() && nativeCast.LastPunctualVisibilityValid
                            && nativeCast.LastResolvedLights > 0, "Actual current-camera punctual cast producer failed: " + nativeCast.LastStatus);
                    }
                    else
                    {
                        var rim = rendererData.rendererFeatures.OfType<EndfieldPunctualVisibilityRendererFeature>().FirstOrDefault();
                        Require(rim != null, "No current-camera cast producer is installed.");
                        result.punctualDepthProduced = rim.LastExecutedDepthValid;
                        result.punctualSlices = rim.LastExecutedSliceCount; result.punctualStatus = rim.LastPublicationStatus;
                        Require(rim.LastExecutedCameraInstanceId == camera.GetInstanceID() && result.punctualDepthProduced && result.punctualSlices == 32,
                            "Actual current-camera punctual/depth producer failed");
                    }
                    var nativeDoF = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
                    if (nativeDoF != null) { result.sharpEnd = nativeDoF.LastFarStart; result.blurEnd = nativeDoF.LastFarEnd; }
                    else
                    {
                        var legacy = camera.GetComponent<EndfieldStageDepthOfField>();
                        if (legacy != null) { result.sharpEnd = legacy.LastSharpEnd; result.blurEnd = legacy.LastBlurEnd; }
                    }
                    Finish(null);
                    return;
                }
                phase++; ticks = 0;
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception e) { Finish(e); }
        }

        static void SetFullBodyCamera()
        {
            controls.useSourceOverview = false;
            controls.SetView(0);
            Vector3 focus = (controls.cameraTarget != null ? controls.cameraTarget.position : controls.animator.transform.position)
                + Vector3.up * controls.fullHeight * .51f;
            Vector3 outward = camera.transform.position - focus;
            float yaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
            float distance = controls.fullHeight * .58f / Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
            camera.transform.position = focus + Quaternion.Euler(-5f, yaw, 0) * Vector3.forward * distance;
            camera.transform.LookAt(focus);
            camera.aspect = 1280f / 900;
        }

        static void Capture(string name, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var oldActive = RenderTexture.active;
            float oldAspect = camera.aspect;
            Texture2D read = null, png = null;
            try
            {
                rt.Create(); camera.aspect = (float)width / height;
                var nativeDoF = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
                var legacyFocus = camera.GetComponent<EndfieldStageDepthOfField>();
                if (nativeDoF == null && legacyFocus != null && legacyFocus.isActiveAndEnabled) legacyFocus.Apply();
                publisher.Apply(camera);
                // StandardRequest follows the actual camera pipeline, including
                // VolumeManager updates. SingleCameraRequest bypasses those and
                // can silently omit enabled DoF in an offline capture.
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = rt });
                RenderTexture.active = rt;
                read = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
                read.ReadPixels(new Rect(0, 0, width, height), 0, 0); read.Apply();
                var pixels = read.GetPixels();
                if (name.Contains("hair-depth")) File.WriteAllBytes(Path.Combine(result.output, name + ".rgba32f"), read.GetRawTextureData<byte>().ToArray());
                int finite = 0, magenta = 0; double sum = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color c = pixels[i];
                    if (float.IsFinite(c.r) && float.IsFinite(c.g) && float.IsFinite(c.b)) finite++;
                    if (c.r > .9f && c.b > .9f && c.g < .05f) magenta++;
                    pixels[i] = c.gamma;
                    sum += pixels[i].r * .2126 + pixels[i].g * .7152 + pixels[i].b * .0722;
                }
                Require(finite == pixels.Length, "Nonfinite output: " + name);
                Require(magenta < pixels.Length / 100, "Shader-error magenta in output: " + name);
                png = new Texture2D(width, height, TextureFormat.RGB24, false);
                png.SetPixels(pixels); png.Apply();
                string path = Path.Combine(result.output, name + ".png");
                File.WriteAllBytes(path, png.EncodeToPNG());
                volumeProfile.TryGet<DepthOfField>(out var dof);
                var nativeAo = camera.GetComponent<EndfieldGroundContactOcclusion>();
                var nativeCast = camera.GetComponent<EndfieldCharacterShadow>();
                var legacyRim = rendererData.rendererFeatures.OfType<EndfieldPunctualVisibilityRendererFeature>().FirstOrDefault();
                result.frames.Add(new Frame { name = name, png = path, width = width, height = height,
                    finitePixels = finite, materialCount = materialHashes.Count,
                    rimProducer = nativeCast != null ? nativeCast.isActiveAndEnabled && nativeCast.enablePunctualShadows
                        && nativeCast.LastPunctualVisibilityValid && nativeCast.LastExecutedCameraInstanceId == camera.GetInstanceID()
                        : legacyRim != null && legacyRim.LastExecutedSliceCount == 32,
                    ao = nativeAo != null ? nativeAo.isActiveAndEnabled && nativeAo.visualEnabled
                        : rendererData.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().Any(f => f.isActive),
                    depthOfField = nativeDoF != null ? nativeDoF.isActiveAndEnabled && nativeDoF.visualEnabled : dof != null && dof.active,
                    floorShadow = camera.GetComponent<EndfieldStageShadow>().enabled,
                    meanDisplayLuminance = (float)(sum / pixels.Length) });
            }
            finally
            {
                camera.aspect = oldAspect; RenderTexture.active = oldActive;
                if (read != null) Object.DestroyImmediate(read);
                if (png != null) Object.DestroyImmediate(png);
                rt.Release(); Object.DestroyImmediate(rt);
            }
        }

        static Vector3 Vec(float[] v) => new Vector3(v[0], v[1], v[2]);
        static string Hash(string file) => EndfieldNativeDisplayImport.Hash(file);
        static string SurfaceSignature(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var serialized = new SerializedObject(material);
            // Compare all serialized material data except the explicitly adapted
            // pass-enable list. This includes shader, textures/ST, colors, floats,
            // keywords, queue and render-state properties, not just selected RGB.
            var parts = new List<string>();
            var property = serialized.GetIterator();
            while (property.Next(true))
            {
                if (property.propertyPath == "disabledShaderPasses" || property.propertyPath.StartsWith("disabledShaderPasses.")) continue;
                if (property.propertyType == SerializedPropertyType.Generic || property.propertyType == SerializedPropertyType.ArraySize) continue;
                string value;
                switch (property.propertyType)
                {
                    case SerializedPropertyType.ObjectReference:
                        var obj = property.objectReferenceValue;
                        if (obj == null) value = "null";
                        else if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long id)) value = guid + ":" + id;
                        else value = obj.GetType().FullName + ":" + obj.name;
                        break;
                    default: value = property.boxedValue?.ToString() ?? "null"; break;
                }
                parts.Add(property.propertyPath + "=" + value);
            }
            return string.Join("\n", parts);
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            if (result != null)
            {
                result.error = error?.ToString() ?? "";
                result.materialFileBytesUnchanged = materialHashes != null && materialHashes.All(p => File.Exists(p.Key) && Hash(p.Key) == p.Value);
                result.originalMaterialsPreserved = materialSurfaceSignatures != null && materialSurfaceSignatures.All(p => SurfaceSignature(p.Key) == p.Value);
                result.passed = error == null && result.reopened && result.originalMaterialsPreserved && result.frames.Count == 11;
                File.WriteAllText(Path.Combine(result.output, "formal-preview.json"), JsonUtility.ToJson(result, true));
            }
            if (error != null) Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(result != null && result.passed ? 0 : 1);
        }
    }
}
