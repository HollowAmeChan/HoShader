using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Tests;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static partial class EndfieldSeraphIntegration
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        [Serializable] sealed class SceneReport
        {
            public string schema = "endfield-seraph-scene-integration-v2", utc, error, scene = ScenePath;
            public bool passed, saved, reopened, seraphAvailable, baselineAvailable, serializedLightContract, serializedMaterialContract, baselineRegression, restoredSavedPreview;
            public int actors, motions, sourceFrameRenderers, hairFrameRenderers, lights;
            public SourceMaterialAudit sourceMaterials;
            public PreviewRestoreAudit previewRestore;
            public string illuminationStatus, punctualStatus;
            public string[] baselineCameraComponents, shaderMessages;
            public List<string> renders = new List<string>();
            public List<RenderAudit> renderAudits = new List<RenderAudit>();
            public string boundary = "Original Seraph native resources and captured camera/light/feature inputs. Punctual lights use an explicitly frozen capture2 sequence; live original followers, weapon meshes/FX, post grading/Bloom and MC1 are not restored by this scene integration.";
        }
        [Serializable] sealed class SourceMaterialAudit
        {
            public string evidence;
            public int renderers, slots, irisRenderers, browRenderers, hairMaterials, overlayRenderers, overlayMaterials;
            public List<SourceSlotAudit> bindings = new List<SourceSlotAudit>();
        }
        [Serializable] sealed class SourceSlotAudit
        {
            public string renderer, material, sourceShader, asset;
            public int slot, authoredRenderQueue, actualRawRenderQueue, effectiveRenderQueue;
            public bool enableInstancing, doubleSidedGI;
            public float eyeNative, overlayNative, drawUnderBrow;
        }
        [Serializable] sealed class PreviewRestoreAudit
        {
            public string characterId, policy;
            public bool sceneLoaded, rootActive, controlsEnabled, cameraEnabled, sourceCameraBound, capturedPoseAvailable, sourceOverviewEnabled, startupProjectionApplied;
            public float aspectBefore, aspectAfter, fovBefore, fovAfter, expectedAspect, positionDelta, rotationDelta;
        }
        [Serializable] sealed class FeatureAudit
        {
            public string feature, status;
            public bool passed, enabled;
            public int camera, frame, count, secondaryCount;
        }
        [Serializable] sealed class ImageAudit
        {
            public int width, height, requestFrame, completedFrame, nonBlackPixels;
            public float aspect, verticalFov, minimumChannel, maximumChannel, meanLuminance;
        }
        [Serializable] sealed class RenderAudit
        {
            public string label, path, characterId, rendererData, illuminationStatus, punctualStatus;
            public bool passed, capturedSequence, sourcePrioritySortVerified, alignedDoF, subjectFocusAdapter;
            public int expectedLights, publishedLights, shadowDependentLights, capturedInfiniteSpotGaps;
            public ImageAudit image;
            public List<FeatureAudit> features = new List<FeatureAudit>();
            public List<string> failures = new List<string>();
        }

        public static void ConfigureScene()
        {
            string requestedOutput = Environment.GetEnvironmentVariable("ENDFIELD_SERAPH_SCENE_RESULTS");
            string output = Path.GetFullPath(string.IsNullOrWhiteSpace(requestedOutput) ? Output + "/Scene" : requestedOutput);
            // Render evidence is append-only by run directory. Never replace a
            // failed comparison or its report while repairing a later pass.
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            {
                Debug.LogError("Refusing nonempty Seraph scene result directory: " + output);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            Directory.CreateDirectory(output);
            var report = new SceneReport { utc = DateTime.UtcNow.ToString("o") };
            try
            {
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) throw new InvalidOperationException("D3D11 is required for the current native feature contract.");
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                if (viewer == null) throw new InvalidDataException("The original viewer is absent.");
                var baseline = viewer.characters.Single(c => c.definition != null && c.definition.characterId == "chr_0003_endminf");
                report.baselineAvailable = baseline.IsAvailable;
                if (!report.baselineAvailable) throw new InvalidDataException("The saved original actor contract must remain available.");
                var baselineCamera = baseline.controls.previewCamera;
                report.baselineCameraComponents = baselineCamera.GetComponents<MonoBehaviour>().Where(c => c != null).Select(c => c.GetType().FullName).ToArray();
                var existing = viewer.characters.SingleOrDefault(c => c.definition != null && c.definition.characterId == "chr_0011_seraph");
                GameObject actor;
                Camera camera;
                EndfieldPreviewControls controls;
                if (existing != null)
                { actor = existing.root; camera = existing.controls.previewCamera; controls = existing.controls; actor.SetActive(true); }
                else
                {
                    actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/Seraph.prefab"));
                    actor.name = "Seraph original character";
                    camera = new GameObject("Seraph preview camera").AddComponent<Camera>();
                    camera.CopyFrom(baselineCamera); camera.tag = "Untagged";
                    var additional = camera.GetUniversalAdditionalCameraData();
                    EditorUtility.CopySerialized(baselineCamera.GetUniversalAdditionalCameraData(), additional);
                    controls = new GameObject("Seraph preview controls").AddComponent<EndfieldPreviewControls>();
                }
                var animator = actor.GetComponent<Animator>();
                var definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>("Assets/EndfieldPreview/Viewer/Seraph.asset");
                if (animator == null || definition == null || definition.motions.Length < 20) throw new InvalidDataException("Publish the verified native motions before scene registration.");
                report.sourceMaterials = RestoreSourceMaterialContract(actor, true);
                var capture = EndfieldSeraphRenderInputs.Load(2);
                var basis = Matrix4x4.Scale(new Vector3(-1, 1, -1));
                string basisEvidence = "Seraph source native TRS compared at 412 paths against the imported actor, C=diag(-1,1,-1), C*S(t)*C^-1; strict pose results TestResults/SeraphIntegration and Motions/native-motions.json. Original mesh basis A=(-x,z,y) is separate.";
                var sourceToPreview = EndfieldSeraphRenderInputs.SourceToPreview(capture, actor.transform.localToWorldMatrix * basis);
                var frames = EndfieldSeraphRenderInputs.ConfigureSourceFrames(capture, actor, basis, basisEvidence);
                report.sourceFrameRenderers = frames.BoundRenderers; report.hairFrameRenderers = frames.BoundHairRenderers;
                var baselineIllumination = baseline.root.GetComponent<EndfieldIlluminationPublisher>();
                if (baselineIllumination == null || baselineIllumination.profile == null) throw new InvalidDataException("Verified common environment resource is absent.");
                var profile = EndfieldSeraphRenderInputs.CreateIllumination(capture, sourceToPreview,
                    baselineIllumination.profile.characterCubemap,
                    baselineIllumination.profile.cubemapEvidence + "; common CharInfo environment resource reused; no Endministrator CPs are copied.");
                string profilePath = Source + "/CapturedIllumination.asset";
                var retained = AssetDatabase.LoadAssetAtPath<EndfieldIlluminationProfile>(profilePath);
                if (retained != null) { EditorUtility.CopySerialized(profile, retained); Object.DestroyImmediate(profile); EditorUtility.SetDirty(retained); profile = retained; }
                else AssetDatabase.CreateAsset(profile, profilePath);
                var illumination = EndfieldSeraphRenderInputs.ConfigureIllumination(capture, actor, camera, profile,
                    frames.PaletteOrigin, frames.PaletteOriginLocalOffset, frames.PaletteOriginEvidence);
                foreach (var material in actor.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
                { if (material.HasProperty("_NativeIllumination")) material.SetFloat("_NativeIllumination", 1); EditorUtility.SetDirty(material); }
                var punctual = EndfieldSeraphRenderInputs.ConfigurePunctual(capture, actor, camera, sourceToPreview,
                    "Capture2 static UI preview only: all seven actually binned native records in their captured sequence; original hierarchy follower/sort identities are not inferred from indices.");
                report.lights = punctual.lights.Length;
                EndfieldSeraphRenderInputs.ApplyCapturedCamera(capture, camera, sourceToPreview);
                var baselineAO = baselineCamera.GetComponent<EndfieldGroundContactOcclusion>();
                if (baselineAO == null) throw new InvalidDataException("The preserved stage AO owner is absent.");
                var floor = baselineAO.floor;
                EndfieldSeraphRenderInputs.ConfigureAO(capture, camera, animator.transform, floor, basis, basisEvidence,
                    baselineAO.originalLogShLut, baselineAO.originalAbLut, "Common original VisibilitySH LUT assets from the preserved stage; Seraph capsule and Receiver64 records are actor-local capture inputs.");
                var dof = EndfieldSeraphRenderInputs.ConfigureDoF(capture, camera, true);
                dof.subject = animator.transform; // Ownership only; preserve captured focus distances.
                EndfieldSeraphRenderInputs.ConfigureReceiver(camera, animator.transform);
                EndfieldSeraphRenderInputs.ConfigureOverlay(capture, camera, animator.transform, sourceToPreview, null, .0001f);
                var shadow = EndfieldSeraphRenderInputs.ConfigureRoleShadow(capture, camera, animator.transform, sourceToPreview, punctual, true);
                EndfieldSeraphRenderInputs.ConfigureCapturedPunctualShadow(capture, shadow, 4, 0,
                    "Capture2 frozen native light index4 is the one shadow944 Rim Spot; stable preview slice0 is explicitly assigned only within this captured snapshot. Not an original persistent light identity.");
                var floorShadow = EndfieldSeraphRenderInputs.ConfigureStageShadow(capture, camera, animator.transform, floor, sourceToPreview,
                    "Current-geometry floor shadow adapter uses its documented defaults; original map/filter parity remains separate.");
                var overview = camera.GetComponent<EndfieldSourceOverviewCamera>() ?? camera.gameObject.AddComponent<EndfieldSourceOverviewCamera>();
                var capturedCamera = capture.Data.camera;
                overview.targetCamera = camera; overview.sourceToPreview = sourceToPreview;
                overview.capturedSourcePosition = V3(capturedCamera.sourceWorldPosition);
                overview.capturedSourceForward = V3(capturedCamera.sourceForward); overview.capturedSourceUp = V3(capturedCamera.sourceUp);
                overview.sourcePosition = overview.capturedSourcePosition; overview.sourceLookAt = overview.sourcePosition + overview.capturedSourceForward * 3.13f;
                overview.verticalFov = capturedCamera.verticalFovDegrees; overview.referenceAspect = capturedCamera.aspect;
                overview.maxVerticalFov = 0; overview.nearClip = capturedCamera.nearClip; overview.farClip = capturedCamera.farClip;
                overview.sourceEvidence = capture.Evidence; overview.capturedPoseEvidence = capture.Evidence;
                overview.capturedPoseAvailable = true; overview.useCapturedPose = true;
                controls.animator = animator; controls.clips = definition.motions.Select(m => m.clip).ToArray();
                controls.previewCamera = camera; controls.sourceOverview = overview; controls.useSourceOverview = true;
                controls.cameraTarget = actor.transform; controls.fullHeight = definition.height; controls.externalInterface = true; controls.showControls = false;
                controls.selectedClip = 0;
                var registered = new EndfieldViewerCharacter { definition = definition, root = actor, animator = animator, controls = controls,
                    renderContractEvidence = capture.Evidence + "; " + basisEvidence + "; " + report.boundary };
                var characters = viewer.characters.ToList();
                int index = characters.FindIndex(c => c.definition != null && c.definition.characterId == definition.characterId);
                if (index < 0) { index = characters.Count; characters.Add(registered); } else characters[index] = registered;
                viewer.characters = characters.ToArray(); viewer.selectedCharacter = index;
                report.seraphAvailable = registered.IsAvailable;
                if (!report.seraphAvailable) throw new InvalidDataException("Seraph has an incomplete independent camera contract.");
                ActivateForAudit(viewer, index);
                var motion = definition.motions[0]; motion.clip.SampleAnimation(actor, .5f);
                RenderAndAudit(registered, true, "Seraph interactive aspect, motion0 at0.5", output + "/seraph-overview-0.5.png", 1600, 900, report);
                report.illuminationStatus = illumination.LastPublicationStatus; report.punctualStatus = punctual.LastPublicationStatus;
                motion.clip.SampleAnimation(actor, 1.5f);
                RenderAndAudit(registered, true, "Seraph interactive aspect, motion0 at1.5", output + "/seraph-overview-1.5.png", 1600, 900, report);
                RenderAndAudit(registered, true, "Seraph capture2 aspect1.6, motion0 at1.5", output + "/seraph-capture2-aspect-1.5.png", 1600, 1000, report);
                // Capture comparison uses1.6 only for its render. Persist the
                // same16:9 interactive preview and the selected Seraph actor.
                overview.Apply(16f / 9f);
                var shader = Shader.Find("HoShader/Endfield/URP/Character");
                report.shaderMessages = ShaderUtil.GetShaderMessages(shader).Select(m => m.severity + ": " + m.message).ToArray();
                if (ShaderUtil.ShaderHasError(shader)) throw new InvalidDataException("Character shader compile errors: " + string.Join("; ", report.shaderMessages));
                report.actors = viewer.characters.Length; report.motions = definition.motions.Count(m => m.IsPlayable);
                EditorUtility.SetDirty(viewer); EditorSceneManager.MarkSceneDirty(scene); AssetDatabase.SaveAssets();
                report.saved = EditorSceneManager.SaveScene(scene);
                if (!report.saved) throw new InvalidDataException("The integrated original scene did not save.");
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); report.reopened = scene.isLoaded;
                viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                if (viewer == null || viewer.characters.Any(c => !c.IsAvailable) || viewer.characters.Select(c => c.controls.previewCamera).Distinct().Count() != viewer.characters.Length)
                    throw new InvalidDataException("Saved/reopened independent character camera contracts failed.");
                int reopenedIndex = Array.FindIndex(viewer.characters, c => c.definition.characterId == "chr_0011_seraph");
                var reopened = viewer.characters[reopenedIndex];
                RestoreSourceMaterialContract(reopened.root, false);
                report.serializedMaterialContract = true;
                if (viewer.selectedCharacter != reopenedIndex) throw new InvalidDataException("The saved preview did not retain its selected Seraph actor.");
                ActivateForAudit(viewer, reopenedIndex);
                RenderAndAudit(reopened, true, "Seraph saved/reopened contract", output + "/seraph-reopened.png", 1600, 900, report);
                report.serializedLightContract = true;
                int baselineIndex = Array.FindIndex(viewer.characters, c => c.definition.characterId == "chr_0003_endminf");
                ActivateForAudit(viewer, baselineIndex);
                // Render the preserved baseline scene pose without sampling its
                // clips or writing any of its camera/profile/material settings.
                RenderAndAudit(viewer.characters[baselineIndex], false, "Endministrator preserved-pose regression", output + "/endministrator-regression.png", 1600, 900, report);
                report.baselineRegression = true;
                // Audit camera/visibility changes are intentionally discarded.
                // Reopen the saved scene so the user still starts on Seraph.
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                report.previewRestore = AuditRestoredPreview(scene.isLoaded, viewer);
                var restored = report.previewRestore;
                report.restoredSavedPreview = restored.sceneLoaded && restored.characterId == "chr_0011_seraph" && restored.rootActive
                    && restored.controlsEnabled && restored.cameraEnabled && restored.sourceCameraBound && restored.capturedPoseAvailable
                    && restored.sourceOverviewEnabled && restored.startupProjectionApplied
                    && Mathf.Abs(restored.aspectAfter - restored.expectedAspect) < .0001f && Mathf.Abs(restored.fovBefore - 35) < .001f
                    && Mathf.Abs(restored.fovAfter - 35) < .001f && restored.positionDelta < .0001f && restored.rotationDelta < .01f;
                if (!report.restoredSavedPreview) throw new InvalidDataException("Saved Seraph selection/camera graph or startup16:9 projection validation failed: " + JsonUtility.ToJson(restored));
                report.passed = report.saved && report.reopened && report.serializedLightContract && report.serializedMaterialContract && report.baselineRegression
                    && report.restoredSavedPreview && report.renderAudits.Count == 5 && report.renderAudits.All(a => a.passed);
            }
            catch (Exception e) { report.error = e.ToString(); Debug.LogException(e); }
            finally { File.WriteAllText(output + "/scene-integration.json", JsonUtility.ToJson(report, true)); if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1); }
        }
        static PreviewRestoreAudit AuditRestoredPreview(bool sceneLoaded, EndfieldViewerController viewer)
        {
            var result = new PreviewRestoreAudit { sceneLoaded = sceneLoaded, expectedAspect = 16f / 9f,
                policy = "Camera.aspect is transient and not a serialized scene field. Check the saved actor/camera/source graph first, then apply that saved SourceOverview at the16:9 audit viewport, matching Controls.Start/ApplyCameraPose initialization. No contract rebuild, actor activation, source-data replacement or fixed user GameView aspect override." };
            var actor = viewer?.Character; var controls = actor?.controls; var camera = controls?.previewCamera; var overview = controls?.sourceOverview;
            result.characterId = actor?.definition?.characterId; result.rootActive = actor?.root != null && actor.root.activeSelf;
            result.controlsEnabled = controls != null && controls.enabled; result.cameraEnabled = camera != null && camera.enabled;
            result.sourceCameraBound = overview != null && overview.targetCamera == camera;
            result.sourceOverviewEnabled = controls != null && controls.useSourceOverview;
            result.capturedPoseAvailable = overview != null && overview.useCapturedPose && overview.capturedPoseAvailable && !string.IsNullOrEmpty(overview.capturedPoseEvidence);
            if (camera == null) return result;
            result.aspectBefore = camera.aspect; result.fovBefore = camera.fieldOfView;
            if (!result.sceneLoaded || result.characterId != "chr_0011_seraph" || !result.rootActive || !result.controlsEnabled || !result.cameraEnabled
                || !result.sourceCameraBound || !result.sourceOverviewEnabled || !result.capturedPoseAvailable) return result;
            var position = camera.transform.position; var rotation = camera.transform.rotation;
            overview.Apply(result.expectedAspect);
            result.startupProjectionApplied = true; result.aspectAfter = camera.aspect; result.fovAfter = camera.fieldOfView;
            result.positionDelta = Vector3.Distance(position, camera.transform.position); result.rotationDelta = Quaternion.Angle(rotation, camera.transform.rotation);
            return result;
        }
        static SourceMaterialAudit RestoreSourceMaterialContract(GameObject actor, bool apply)
        {
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            var hierarchy = JsonUtility.FromJson<Hierarchy>(File.ReadAllText(Source + "/source-hierarchy.json"));
            var source = JsonUtility.FromJson<EndfieldOriginalMaterials.MaterialDocument>(File.ReadAllText(Source + "/unity_material_inputs.json"));
            var settings = JsonUtility.FromJson<EndfieldOriginalMaterials.ResourceDocument>(File.ReadAllText(Source + "/unity_resource_settings.json"));
            if (hierarchy?.schema != "endfield-actor-source-hierarchy-v1" || hierarchy.characterId != "chr_0011_seraph"
                || hierarchy.renderers?.Length != 13 || source?.schema != "endfield-unity-material-inputs-v1"
                || source.materials == null || settings?.materials == null)
                throw new InvalidDataException("Require Seraph's complete source renderer/material/resource sidecars.");
            var renderers = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (renderers.Length != hierarchy.renderers.Length) throw new InvalidDataException("Unexpected Seraph renderer inventory.");
            var result = new SourceMaterialAudit { evidence = Source + "/source-hierarchy.json; unity_material_inputs.json; unity_resource_settings.json; exact original slots, including two shared-final-submesh draws. Iris/Brow roles are checked against source renderer paths and original Eye variant keywords. HairBrow restores receiver/predepth mask only; complete original stencil scheduling remains an adapter. Original HGRP_CharacterNPR_OverlayShadow serialized_shader.json SHA256=D6DDDB3B1B5BD70D3266364945D6EA128CE9F010F9D402103018686797AAF6B2 authors SubShader and both pass QUEUE=Transparent-100, effective2900. The two source eye Overlay materials author rawQueue=-1 (preserved), so source effective2900 differs from target Character default2000; hairshadow has explicit2910 in both. The current three overlays keep the same relative order. This feature traverses the subject directly, without RenderQueueRange filtering, then sorts by resolved target queue; general full-frame queue scheduling remains an adapter boundary. Detailed proof: D:/ZMD_unpack/work/seraph_20261116/overlay-source-queue-20261116.json." };
            var configured = new HashSet<Material>();
            foreach (var binding in hierarchy.renderers)
            {
                var target = actor.transform.Find(binding.path);
                var renderer = target != null ? target.GetComponent<SkinnedMeshRenderer>() : null;
                if (renderer == null || renderer.sharedMesh == null || binding.materials == null || binding.materials.Length < renderer.sharedMesh.subMeshCount)
                    throw new InvalidDataException("Missing original renderer/material slots: " + binding.path);
                var materials = new Material[binding.materials.Length]; bool overlayRenderer = false;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    string name = binding.materials[slot], path = Source + "/Materials/" + name + ".mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    var dto = source.materials.Single(m => m.name == name);
                    if (material == null || material.shader == null || material.shader.name != "HoShader/Endfield/URP/Character")
                        throw new InvalidDataException("Missing formal source material: " + path);
                    materials[slot] = material;
                    if (dto.shader == "HGRP/CharacterNPR_Eye")
                    {
                        bool iris = binding.path == "Mesh_all/lod0/S_actor_seraph_iris_01_lod0";
                        bool brow = binding.path == "Mesh_all/lod0/S_actor_seraph_eyebrow_01_lod0";
                        bool irisVariant = SourceKeyword(dto, "_EYE_HIGHLIGHT") || SourceKeyword(dto, "_MATCAP_ON");
                        if ((!iris && !brow) || iris != irisVariant) throw new InvalidDataException("Source Eye renderer role and feature variant disagree: " + binding.path);
                        MaterialFloat(material, "_MaterialType", 4, apply);
                        MaterialFloat(material, "_EyeNative", iris ? 1 : 0, apply);
                        MaterialFloat(material, "_EyeParallax", iris ? SourceFloat(dto, "_ParallaxScale") : 0, apply);
                        MaterialFloat(material, "_EyeMatcapStrength", SourceKeyword(dto, "_MATCAP_ON") ? SourceFloat(dto, "_UseMatcap") : 0, apply);
                        MaterialFloat(material, "_EyeHighlightStrength", SourceKeyword(dto, "_EYE_HIGHLIGHT") ? SourceFloat(dto, "_EyeHighLight") : 0, apply);
                        MaterialFloat(material, "_EyeScatteringStrength", iris ? 1 : 0, apply);
                        if (iris) result.irisRenderers++; else result.browRenderers++;
                    }
                    if (dto.shader == "HGRP/CharacterNPR_Hair" && configured.Add(material))
                    {
                        MaterialFloat(material, "_MaterialType", 3, apply);
                        // Reapply the audited native hair fields here as well
                        // as in the importer probe. Scene restore is the path
                        // used by the saved viewer and must not resurrect the
                        // stale legacy hair constants from an older .mat.
                        foreach (string property in new[] { "_AnisotropyIntensity", "_AnisotropyRange2", "_AnisotropyValue", "_AnisotropyValue2", "_AnisotropyEdgeFade", "_LineAmount", "_LineRange", "_LineSaturation", "_LineValue", "_LineIntensity", "_Metallic", "_ReceiveShadows", "_BumpScale", "_StrokeScale", "_ZTest" })
                            if (dto.floats.Any(f => f.name == property)) MaterialFloat(material, property, SourceFloat(dto, property), apply);
                        if (dto.floats.Any(f => f.name == "_AlphaClipThreshold")) MaterialFloat(material, "_Cutoff", SourceFloat(dto, "_AlphaClipThreshold"), apply);
                        var aniso = dto.colors.FirstOrDefault(c => c.name == "_AnisotropyColor2");
                        if (aniso != null)
                        {
                            var targetColor = aniso.value.linear;
                            if (apply) material.SetColor("_AnisotropyColor2", targetColor);
                            if (material.GetColor("_AnisotropyColor2") != targetColor) throw new InvalidDataException("Hair anisotropy color round-trip mismatch: " + name);
                        }
                        MaterialFloat(material, "_StrokeOn", SourceKeyword(dto, "_STROKE_ON") ? SourceFloat(dto, "_StrokeOn") : 0, apply);
                        MaterialFloat(material, "_SpecularLine", SourceKeyword(dto, "_SPECULAR_LINE") ? SourceFloat(dto, "_SpecularLine") : 0, apply);
                        MaterialFloat(material, "_UseLineMap", SourceFloat(dto, "_UseLineMap"), apply);
                        MaterialTexture(material, "_HairLineMap", dto.textures.Single(t => t.name == "_LineMap"), apply);
                        MaterialTexture(material, "_HairStrokeMap", dto.textures.Single(t => t.name == "_StrokeMap"), apply);
                        MaterialFloat(material, "_HairDrawUnderBrow", SourceKeyword(dto, "_DRAW_UNDER_BROW") ? 1 : 0, apply);
                        MaterialFloat(material, "_HairBrowMaskThreshold", SourceFloat(dto, "_HairBrowMaskThreshold"), apply);
                        MaterialTexture(material, "_HairBrowMask", dto.textures.Single(t => t.name == "_HairBrowMask"), apply);
                        result.hairMaterials++;
                    }
                    if (dto.shader == "HGRP/CharacterNPR_OverlayShadow")
                    {
                        overlayRenderer = true;
                        if (configured.Add(material))
                        {
                            if (SourceFloat(dto, "_EnableDither") != 0) throw new NotSupportedException("Native Overlay dither variant is not implemented.");
                            var state = settings.materials.Single(m => m.name == name);
                            MaterialFloat(material, "_MaterialType", 5, apply); MaterialFloat(material, "_OverlayNative", 1, apply);
                            foreach (string property in new[] { "_UseGrayAsAlpha", "_EnablePreDepthPass", "_EnableSceneDepthClip", "_SceneDepthClipThreshold", "_EnableVFXColorAdjustment", "_ShadowAngleRange" })
                                MaterialFloat(material, property, SourceFloat(dto, property), apply);
                            MaterialFloat(material, "_OverlayDisableDrawUnderHair", SourceKeyword(dto, "DISABLE_DRAW_UNDER_HAIR") ? 1 : 0, apply);
                            MaterialFloat(material, "_OverlayStencilRef", SourceFloat(dto, "_ShadowOverIris"), apply);
                            foreach (string property in new[] { "_BaseColor", "_ColorAdjustmentColorBlend" })
                            {
                                Color color = dto.colors.Single(c => c.name == property).value;
                                if (apply) material.SetColor(property, color);
                                if (material.GetColor(property) != color) throw new InvalidDataException("Overlay color round-trip mismatch: " + name + property);
                            }
                            MaterialTexture(material, "_BaseMap", dto.textures.Single(t => t.name == "_BaseMap"), apply);
                            MaterialFloat(material, "_Surface", 1, apply); MaterialFloat(material, "_RenderStateMode", 1, apply);
                            MaterialFloat(material, "_SrcBlend", 0, apply); MaterialFloat(material, "_DstBlend", (float)BlendMode.SrcColor, apply);
                            MaterialFloat(material, "_AlphaSrcBlend", 1, apply); MaterialFloat(material, "_AlphaDstBlend", 1, apply);
                            MaterialFloat(material, "_ZWrite", 0, apply); MaterialFloat(material, "_ZTest", (float)CompareFunction.LessEqual, apply);
                            MaterialFloat(material, "_Cull", (float)CullMode.Back, apply);
                            if (apply) { material.renderQueue = state.renderQueue; material.enableInstancing = state.enableInstancing; material.doubleSidedGI = state.doubleSidedGI; }
                            // The source sidecar stores m_CustomRenderQueue.
                            // -1 means shader default, while renderQueue returns
                            // the resolved target default. Compare raw to raw.
                            if (material.rawRenderQueue != state.renderQueue || material.enableInstancing != state.enableInstancing || material.doubleSidedGI != state.doubleSidedGI)
                                throw new InvalidDataException("Overlay resource-state round-trip mismatch: " + name
                                    + "; rawRenderQueue actual=" + material.rawRenderQueue + " expected=" + state.renderQueue
                                    + "; resolvedTargetQueue=" + material.renderQueue
                                    + "; enableInstancing actual=" + material.enableInstancing + " expected=" + state.enableInstancing
                                    + "; doubleSidedGI actual=" + material.doubleSidedGI + " expected=" + state.doubleSidedGI);
                            if (material.FindPass("EndfieldOverlay") < 0 || material.FindPass("EndfieldOverlayPreDepth") < 0)
                                throw new InvalidDataException("Native Overlay passes are absent.");
                            for (int p = 0; p < material.passCount; p++)
                            {
                                string pass = material.GetPassName(p);
                                bool enabled = pass == "EndfieldOverlay" || pass == "EndfieldOverlayPreDepth" && SourceFloat(dto, "_EnablePreDepthPass") > .5f;
                                if (apply) material.SetShaderPassEnabled(pass, enabled);
                                if (material.GetShaderPassEnabled(pass) != enabled) throw new InvalidDataException("Overlay pass round-trip mismatch: " + name + "/" + pass);
                            }
                            result.overlayMaterials++;
                        }
                    }
                    if (apply) EditorUtility.SetDirty(material);
                    result.bindings.Add(new SourceSlotAudit { renderer = binding.path, material = name, sourceShader = dto.shader, slot = slot, asset = path,
                        authoredRenderQueue = settings.materials.Single(m => m.name == name).renderQueue,
                        actualRawRenderQueue = material.rawRenderQueue, effectiveRenderQueue = material.renderQueue,
                        enableInstancing = material.enableInstancing, doubleSidedGI = material.doubleSidedGI,
                        eyeNative = material.GetFloat("_EyeNative"), overlayNative = material.GetFloat("_OverlayNative"), drawUnderBrow = material.GetFloat("_HairDrawUnderBrow") });
                }
                if (overlayRenderer && materials.Any(m => m.GetFloat("_MaterialType") != 5)) throw new InvalidDataException("Mixed Overlay renderer needs an explicit source composition contract.");
                if (apply)
                {
                    renderer.sharedMaterials = materials;
                    if (overlayRenderer) { renderer.enabled = true; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; }
                    EditorUtility.SetDirty(renderer); PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                if (!renderer.sharedMaterials.SequenceEqual(materials) || overlayRenderer && (!renderer.enabled || renderer.shadowCastingMode != ShadowCastingMode.Off || renderer.receiveShadows))
                    throw new InvalidDataException("Renderer/material slot round-trip mismatch: " + binding.path);
                result.renderers++; result.slots += materials.Length; if (overlayRenderer) result.overlayRenderers++;
            }
            if (result.renderers != 13 || result.slots != 15 || result.irisRenderers != 1 || result.browRenderers != 1
                || result.hairMaterials != 2 || result.overlayRenderers != 2 || result.overlayMaterials != 3)
                throw new InvalidDataException("Incomplete Seraph source material/receiver/Overlay inventory.");
            return result;
        }
        static bool SourceKeyword(EndfieldOriginalMaterials.MaterialInput source, string keyword) => source.keywords != null && source.keywords.Contains(keyword);
        static float SourceFloat(EndfieldOriginalMaterials.MaterialInput source, string property) => source.floats.Single(f => f.name == property).value;
        static void MaterialFloat(Material material, string property, float value, bool apply)
        {
            if (!material.HasProperty(property)) throw new InvalidDataException("Formal material property is absent: " + property);
            if (apply) material.SetFloat(property, value);
            if (material.GetFloat(property) != value) throw new InvalidDataException("Material scalar round-trip mismatch: " + material.name + property
                + "; actual=" + material.GetFloat(property).ToString("R") + " expected=" + value.ToString("R"));
        }
        static void MaterialTexture(Material material, string property, EndfieldOriginalMaterials.TextureInput source, bool apply)
        {
            if (!material.HasProperty(property)) throw new InvalidDataException("Formal material texture is absent: " + property);
            var texture = LoadSourceTexture(source.textureName);
            if (!string.IsNullOrEmpty(source.textureName) && texture == null) throw new InvalidDataException("Original source texture asset is absent: " + source.textureName);
            // Null is the source's authored white default, never an invented map.
            if (apply) { material.SetTexture(property, texture); material.SetTextureScale(property, source.scale); material.SetTextureOffset(property, source.offset); }
            if (material.GetTexture(property) != texture || material.GetTextureScale(property) != source.scale || material.GetTextureOffset(property) != source.offset)
                throw new InvalidDataException("Material texture/ST round-trip mismatch: " + material.name + property);
        }
        static Texture2D LoadSourceTexture(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            // Native payloads are preferred. External actor-local PNGs remain
            // valid inspection/source inputs when no GPU payload was exported.
            var native = AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "/NativeTextures/" + name + ".asset");
            return native != null ? native : AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "/Textures/" + name + ".png");
        }
        static Vector3 V3(float[] value) => new Vector3(value[0], value[1], value[2]);
        static void ApplyFrames(GameObject actor)
        {
            foreach (var skin in actor.GetComponentsInChildren<EndfieldSkinReferenceFrame>(true)) skin.Apply();
            foreach (var hair in actor.GetComponentsInChildren<EndfieldHairReferenceFrame>(true)) hair.Apply();
        }
        static void ActivateForAudit(EndfieldViewerController viewer, int index)
        {
            if (index < 0 || index >= viewer.characters.Length) throw new InvalidDataException("Audited character is not registered.");
            viewer.selectedCharacter = index;
            for (int i = 0; i < viewer.characters.Length; i++)
            {
                var item = viewer.characters[i]; bool selected = i == index;
                item.root.SetActive(selected); item.controls.enabled = selected; item.controls.previewCamera.enabled = selected;
            }
        }
        static UniversalRendererData RendererDataFor(Camera camera)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) throw new InvalidDataException("The current pipeline is not URP.");
            using (var cameraData = new SerializedObject(camera.GetUniversalAdditionalCameraData()))
            using (var asset = new SerializedObject(pipeline))
            {
                var selected = cameraData.FindProperty("m_RendererIndex");
                var fallback = asset.FindProperty("m_DefaultRendererIndex");
                var renderers = asset.FindProperty("m_RendererDataList");
                if (selected == null || fallback == null || renderers == null || !renderers.isArray)
                    throw new InvalidDataException("The agreed URP renderer-selection fields are unavailable.");
                int index = selected.intValue < 0 ? fallback.intValue : selected.intValue;
                if (index < 0 || index >= renderers.arraySize || !(renderers.GetArrayElementAtIndex(index).objectReferenceValue is UniversalRendererData data))
                    throw new InvalidDataException("The current camera has no valid UniversalRendererData.");
                return data;
            }
        }
        static T ActiveFeature<T>(UniversalRendererData data) where T : ScriptableRendererFeature
        {
            var matches = data.rendererFeatures.OfType<T>().Where(f => f != null && f.isActive).ToArray();
            if (matches.Length != 1) throw new InvalidDataException("Require one active " + typeof(T).Name + " on " + data.name);
            return matches[0];
        }
        static void RecordFeature(RenderAudit audit, string name, bool enabled, int camera, int frame,
            int count, int secondaryCount, string status, bool valid, Camera expected)
        {
            bool fresh = camera == expected.GetInstanceID() && frame >= audit.image.requestFrame && frame <= audit.image.completedFrame;
            var result = new FeatureAudit { feature = name, enabled = enabled, camera = camera, frame = frame,
                count = count, secondaryCount = secondaryCount, status = status, passed = enabled && fresh && valid };
            audit.features.Add(result);
            if (!result.passed) audit.failures.Add(name + " did not execute a valid current-camera contract: " + status);
        }
        static void RenderAndAudit(EndfieldViewerCharacter character, bool seraph, string label, string path,
            int width, int height, SceneReport report)
        {
            var audit = new RenderAudit { label = label, path = path, characterId = character.definition.characterId };
            report.renderAudits.Add(audit);
            Camera camera = character.controls.previewCamera;
            var renderer = RendererDataFor(camera); audit.rendererData = AssetDatabase.GetAssetPath(renderer);
            var receiverFeature = ActiveFeature<EndfieldCharacterReceiverRendererFeature>(renderer);
            ActiveFeature<EndfieldGroundContactOcclusionRendererFeature>(renderer);
            ActiveFeature<EndfieldCameraNativeDepthOfFieldRendererFeature>(renderer);
            ActiveFeature<EndfieldCharacterOverlayRendererFeature>(renderer);
            ActiveFeature<EndfieldCharacterShadowRendererFeature>(renderer);
            ActiveFeature<EndfieldStageShadowRendererFeature>(renderer);
            character.controls.sourceOverview.Apply((float)width / height);
            ApplyFrames(character.root);
            var illumination = character.root.GetComponent<EndfieldIlluminationPublisher>();
            var punctual = character.root.GetComponent<EndfieldPunctualPublisher>();
            if (illumination == null || illumination.profile == null || !illumination.profile.CanPublish(out string illuminationError))
                throw new InvalidDataException("The audited actor illumination profile cannot publish.");
            if (punctual == null || punctual.lights == null) throw new InvalidDataException("Audited actor punctual inputs are absent.");
            illumination.Apply(camera); punctual.Apply(camera);
            audit.illuminationStatus = illumination.LastPublicationStatus; audit.punctualStatus = punctual.LastPublicationStatus;
            audit.expectedLights = punctual.lights.Count(e => e != null && e.enabled); audit.publishedLights = punctual.LastPublishedCount;
            audit.shadowDependentLights = punctual.LastShadowDependentCount;
            audit.capturedSequence = punctual.orderMode == EndfieldPunctualPublisher.OrderMode.CapturedSequenceAdapter;
            audit.sourcePrioritySortVerified = punctual.verifiedPriorityDistanceSort;
            audit.capturedInfiniteSpotGaps = punctual.lights.Count(e => e != null && e.enabled && e.kind == EndfieldPunctualPublisher.Kind.Spot
                && e.permitCapturedInfiniteSpotGap && float.IsPositiveInfinity(e.inverseCosineGap));
            if (!audit.illuminationStatus.StartsWith("Published", StringComparison.Ordinal)
                || audit.expectedLights < 1 || audit.publishedLights != audit.expectedLights)
                audit.failures.Add("Actor lighting publication failed: " + audit.illuminationStatus + "; " + audit.punctualStatus);
            if (!punctual.TryGetShadowLights(camera, out var shadowLights, out string shadowError))
                throw new InvalidDataException("Current-camera shadow lamps cannot resolve: " + shadowError);
            if (seraph && (audit.expectedLights != 7 || audit.publishedLights != 7 || audit.shadowDependentLights != 1
                || !audit.capturedSequence || audit.sourcePrioritySortVerified || audit.capturedInfiniteSpotGaps != 2
                || punctual.disableRimShadowOcclusionForPreview || shadowLights.Length != 1 || shadowLights[0].slice != 0
                || !shadowLights[0].sourceId.EndsWith(":nativeBufferIndex=4", StringComparison.Ordinal)
                || punctual.lights.Any(e => e.follow != EndfieldPunctualPublisher.FollowMode.Static)))
                audit.failures.Add("Seraph's serialized seven-light captured sequence, two +Infinity hard cones or native4/shadow944/slice0 mapping changed.");
            var ao = camera.GetComponent<EndfieldGroundContactOcclusion>();
            var dof = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>();
            var shadow = camera.GetComponent<EndfieldCharacterShadow>();
            var receiver = camera.GetComponent<EndfieldCharacterReceiver>();
            var floor = camera.GetComponent<EndfieldStageShadow>();
            if (ao == null || dof == null || overlay == null || shadow == null || receiver == null || floor == null)
                throw new InvalidDataException("A required audited camera component is missing.");
            audit.alignedDoF = dof.allowAlignedResolutionAdapter; audit.subjectFocusAdapter = dof.adaptFarRangeToSubject;
            if (seraph && (!dof.allowAlignedResolutionAdapter || dof.adaptFarRangeToSubject || dof.subject != character.animator.transform
                || Mathf.Abs(camera.fieldOfView - 35) > .001f || character.root.GetComponentsInChildren<EndfieldSkinReferenceFrame>(true).Length != 13))
                audit.failures.Add("Saved Seraph focus,35-degree camera or thirteen source skin-frame bindings changed.");
            audit.image = RenderScene(camera, path, width, height); report.renders.Add(path);
            RecordFeature(audit, "Classified receiver", receiver.isActiveAndEnabled && receiver.generateReceivers,
                receiverFeature.LastExecutedCameraInstanceId, receiverFeature.LastExecutedFrame,
                receiverFeature.LastExecutedDrawCount, receiverFeature.LastExecutedIrisDrawCount, receiverFeature.LastStatus,
                receiverFeature.LastExecutedDrawCount > 0 && receiverFeature.LastExecutedIrisDrawCount > 0
                    && receiverFeature.LastStatus.StartsWith("Current skinned actor receiver", StringComparison.Ordinal), camera);
            RecordFeature(audit, "Ground contact AO", ao.isActiveAndEnabled && ao.visualEnabled, ao.LastCameraInstanceId, ao.LastFrame,
                ao.LastCapsuleCount, ao.LastReceiverDraws, ao.LastStatus, ao.LastCapsuleCount == 10 && ao.LastReceiverDraws > 0
                    && ao.LastStatus.StartsWith("Ten current skeletal capsules", StringComparison.Ordinal), camera);
            RecordFeature(audit, "Native DoF", dof.isActiveAndEnabled && dof.visualEnabled, dof.LastCameraInstanceId, dof.LastFrame,
                dof.LastDispatches, dof.LastWidth, dof.LastStatus, dof.LastDispatches == 11 && dof.LastWidth >= width && dof.LastHeight >= height
                    && dof.LastStatus.StartsWith("Original107", StringComparison.Ordinal), camera);
            RecordFeature(audit, "Eye/hair Overlay", overlay.isActiveAndEnabled && overlay.visualEnabled,
                overlay.LastExecutedCameraInstanceId, overlay.LastExecutedFrame, overlay.LastExecutedDrawCount, overlay.LastPreDepthDrawCount,
                overlay.LastStatus, overlay.LastExecutedDrawCount > 0 && overlay.LastStatus.StartsWith("Original multiply/", StringComparison.Ordinal), camera);
            RecordFeature(audit, "Role shadow", shadow.isActiveAndEnabled && shadow.enableRoleShadows,
                shadow.LastExecutedCameraInstanceId, shadow.LastExecutedFrame, shadow.LastRoleCasterDrawCount, shadow.LastHairTReceiverDrawCount,
                shadow.LastStatus, shadow.LastRoleMaskValid && shadow.LastRoleCasterDrawCount > 0, camera);
            RecordFeature(audit, "Punctual/Rim shadow", shadow.isActiveAndEnabled && shadow.enablePunctualShadows,
                shadow.LastExecutedCameraInstanceId, shadow.LastExecutedFrame, shadow.LastResolvedLights, shadow.LastPunctualCasterDrawCount,
                shadow.LastStatus, shadow.LastPunctualVisibilityValid && shadow.LastResolvedLights == shadowLights.Length
                    && shadow.LastResolvedLights > 0 && shadow.LastPunctualCasterDrawCount > 0, camera);
            RecordFeature(audit, "Floor cast shadow", floor.isActiveAndEnabled, floor.LastExecutedCameraInstanceId, floor.LastExecutedFrame,
                floor.LastExecutedDrawCount, floor.LastMapResolution, floor.LastStatus, floor.LastExecutedDrawCount > 0
                    && floor.LastStatus.StartsWith("Current-camera dedicated floor atlas", StringComparison.Ordinal), camera);
            audit.passed = audit.failures.Count == 0;
            if (!audit.passed) throw new InvalidDataException(label + ": " + string.Join("; ", audit.failures));
        }
        static ImageAudit RenderScene(Camera camera, string path, int width, int height)
        {
            var result = new ImageAudit { width = width, height = height, requestFrame = Time.frameCount,
                aspect = camera.aspect, verticalFov = camera.fieldOfView };
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            if (!texture.Create()) { Object.DestroyImmediate(texture); throw new InvalidDataException("The audit HDR target did not allocate."); }
            var read = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
            var previous = RenderTexture.active; Texture2D png = null;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                result.completedFrame = Time.frameCount;
                RenderTexture.active = texture; read.ReadPixels(new Rect(0, 0, width, height), 0, 0); read.Apply(); var colors = read.GetPixels();
                if (colors.Any(c => !float.IsFinite(c.r) || !float.IsFinite(c.g) || !float.IsFinite(c.b) || !float.IsFinite(c.a)))
                    throw new InvalidDataException("Non-finite scene render.");
                result.nonBlackPixels = colors.Count(c => Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 1e-8f);
                result.minimumChannel = colors.Min(c => Mathf.Min(c.r, Mathf.Min(c.g, c.b)));
                result.maximumChannel = colors.Max(c => Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
                result.meanLuminance = (float)colors.Average(c => .2126 * c.r + .7152 * c.g + .0722 * c.b);
                if (result.nonBlackPixels == 0) throw new InvalidDataException("The audited render is entirely black.");
                png = new Texture2D(width, height, TextureFormat.RGB24, false); png.SetPixels(colors.Select(c => c.gamma).ToArray()); png.Apply();
                File.WriteAllBytes(path, png.EncodeToPNG());
                return result;
            }
            finally { RenderTexture.active = previous; if (png != null) Object.DestroyImmediate(png); Object.DestroyImmediate(read); texture.Release(); Object.DestroyImmediate(texture); }
        }
    }
}
