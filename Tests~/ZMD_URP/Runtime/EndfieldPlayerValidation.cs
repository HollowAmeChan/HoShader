using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using HoShader.ZMDURP.Universal;

namespace HoShader.ZMD.Tests
{
    /// <summary>Opt-in standalone check. Normal preview launches have no validation object or overhead.</summary>
    public sealed class EndfieldPlayerValidation : MonoBehaviour
    {
        [Serializable] sealed class Result
        {
            public string schema = "zmd-endfield-player-validation-v1";
            public bool passed;
            public string unity;
            public string utc;
            public string graphicsDevice;
            public string graphicsApi;
            public string scene;
            public string clip;
            public string phase;
            public string failure;
            public string regressionScope = "Endministrator chr_0003_endminf baseline shader/Feature/MC1 fixture; explicitly selected from scene registration. Two-actor coverage belongs to the separate Viewer Actor Player probe.";
            public string selectedCharacterId, baselineSelectionMethod;
            public bool baselineSelected;
            public int savedCharacterIndex = -1, baselineCharacterIndex = -1, baselineInitializationFrames;
            public int runtimeFrames;
            public int renderedCameraFrames;
            public int skinnedRenderers;
            public int visibleSkinnedRenderers;
            public int sampledVertices;
            public int sampledBones;
            public int unsupportedMaterials;
            public int nonFiniteVertices;
            public float requestedSampleSeconds = 4.2f;
            public float actualAnimatorSampleSeconds;
            public float maximumBoneTravel;
            public float characterRootTravel;
            public float characterRootRotationDegrees;
            public float maximumMeshVertexTravel;
            public float meanMeshVertexTravel;
            public float imageLuminanceRange;
            public float imageDifferentFromCornerRatio;
            public float imageMagentaRatio;
            public string screenshot;
            public List<string> animationFrames = new List<string>();
            public int floorShadowDraws;
            public bool currentCameraRimDepth;
            public string floorShadowStatus;
            public string floorShadowDisabledScreenshot;
            public bool mc1Requested, mc1AvailableGroupsInitialized;
            public bool mc1AllFiveGroupsInitialized, mc1CoordinateAdapterValidated, mc1UnusedInvalidSlotSdkCompatibility;
            public string mc1CoordinateAdapterId;
            public List<EndfieldMc1Preview.ComponentState> mc1Groups;
            public string[] mc1Enabled, mc1Skipped;
            public int requestedTargetFrameRate = 60, observedAnimationFrames;
            public float minAnimationDeltaTime = float.MaxValue, maxAnimationDeltaTime, meanAnimationDeltaTime;
            public List<string> runtimeErrors = new List<string>();
            public bool nativeCapabilitiesExpected, currentCameraContactAo, currentCameraNativeDoF, currentCameraOverlay, currentCameraCharacterShadow;
            public int contactCapsules, contactReceiverDraws, nativeDoFDispatches, overlayDraws, overlayPreDepthDraws, overlayIrisDraws;
            public int roleCasterDraws, punctualCasterDraws, shadowedPunctualLights;
            public string contactAoStatus, nativeDoFStatus, overlayStatus, characterShadowStatus;
            public List<CapabilityImage> capabilityImages = new List<CapabilityImage>();
        }
        [Serializable] sealed class CapabilityImage { public string capability, disabledScreenshot; public int changedPixels; }

        Result result;
        Camera previewCamera;
        RenderTexture target;
        string reportPath;
        int firstFrame;
        bool completed;
        double deadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void InitializeWhenRequested()
        {
            if (!Environment.GetCommandLineArgs().Contains("--endfield-check")) return;
            var go = new GameObject("Endfield standalone validation");
            DontDestroyOnLoad(go);
            go.AddComponent<EndfieldPlayerValidation>();
        }

        IEnumerator Start()
        {
            // Validation-only pacing: observe the natural MC1 PlayerLoop at the
            // intended preview rate instead of thousands of uncapped frames.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            string[] args = Environment.GetCommandLineArgs();
            string defaultFolder = Path.GetDirectoryName(Application.dataPath);
            reportPath = Path.Combine(defaultFolder ?? Application.persistentDataPath, "player-validation.json");
            for (int i = 0; i < args.Length; ++i)
            {
                if (args[i].StartsWith("--endfield-report=", StringComparison.Ordinal))
                    reportPath = args[i].Substring("--endfield-report=".Length);
                else if (args[i] == "--endfield-report" && i + 1 < args.Length) reportPath = args[++i];
            }
            reportPath = Path.GetFullPath(reportPath);
            result = new Result
            {
                unity = Application.unityVersion,
                utc = DateTime.UtcNow.ToString("o"),
                graphicsDevice = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
                phase = "initializing"
            };
            Application.logMessageReceived += OnLog;
            RenderPipelineManager.endCameraRendering += OnSrpCameraRendered;
            Camera.onPostRender += OnBuiltinCameraRendered;
            firstFrame = Time.frameCount;
            deadline = Time.realtimeSinceStartupAsDouble + 90.0;
            // Drive the iterator manually so failures occurring after a yield still write JSON and an exit code.
            IEnumerator checks = RunChecks();
            while (!completed)
            {
                bool next;
                object instruction = null;
                try
                {
                    next = checks.MoveNext();
                    if (next) instruction = checks.Current;
                }
                catch (Exception exception)
                {
                    Finish(false, exception.ToString());
                    next = false;
                }
                if (!next) break;
                yield return instruction;
            }
        }

        IEnumerator RunChecks()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("A real graphics device is required; launch without -nographics.");
            // Controls.Start must create/play the real Animator graph before any sampling.
            yield return null;
            yield return null;
            Time.timeScale = 1f;
            // This historical fixture has Endministrator-specific AO/Overlay/MC1
            // standards. The saved preview may now select another actor. Resolve
            // serialized registration before looking at any active component.
            // Reflection keeps this local test from adding a production shader
            // package dependency on the optional Viewer package's controller ABI.
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var viewers = Resources.FindObjectsOfTypeAll<MonoBehaviour>().Where(component => component != null
                && component.gameObject.scene == scene && component.GetType().FullName == "HoShader.ZMD.Viewer.EndfieldViewerController").ToArray();
            if (viewers.Length != 1) throw new InvalidOperationException("The baseline regression needs exactly one scene-registered Viewer, including inactive references.");
            MonoBehaviour viewer = viewers[0];
            var actors = RegisteredField(viewer, "characters") as Array;
            if (actors == null) throw new InvalidOperationException("Saved Viewer character registration is absent.");
            int baselineIndex = -1;
            for (int index = 0; index < actors.Length; index++)
                if (RegisteredField(RegisteredField(actors.GetValue(index), "definition"), "characterId") as string == "chr_0003_endminf")
                {
                    if (baselineIndex >= 0) throw new InvalidOperationException("Endministrator baseline registration is ambiguous.");
                    baselineIndex = index;
                }
            if (baselineIndex < 0) throw new InvalidOperationException("The registered Endministrator baseline fixture is missing.");
            result.savedCharacterIndex = (int)RegisteredField(viewer, "selectedCharacter");
            result.baselineCharacterIndex = baselineIndex;
            var select = viewer.GetType().GetMethod("SelectCharacter", new[] { typeof(int) });
            if (select == null || !(select.Invoke(viewer, new object[] { baselineIndex }) is bool selected) || !selected)
                throw new InvalidOperationException("Cannot explicitly select the registered Endministrator baseline.");
            int selectedAtFrame = Time.frameCount;
            while (Time.frameCount - selectedAtFrame < 6) { RequireTime(); yield return null; }
            result.baselineInitializationFrames = Time.frameCount - selectedAtFrame;
            object baselineActor = actors.GetValue(baselineIndex);
            var controls = RegisteredField(baselineActor, "controls") as EndfieldPreviewControls;
            var animator = RegisteredField(baselineActor, "animator") as Animator;
            var root = RegisteredField(baselineActor, "root") as GameObject;
            previewCamera = controls != null ? controls.previewCamera : null;
            result.selectedCharacterId = RegisteredField(RegisteredField(baselineActor, "definition"), "characterId") as string;
            result.baselineSelectionMethod = "Exact serialized characterId; Viewer.SelectCharacter; six natural initialization frames";
            result.baselineSelected = result.selectedCharacterId == "chr_0003_endminf"
                && (int)RegisteredField(viewer, "selectedCharacter") == baselineIndex
                && root != null && root.activeInHierarchy && controls != null && controls.animator == animator;
            if (!result.baselineSelected) throw new InvalidOperationException("Baseline selection did not retain its explicit actor/control binding.");
            if (animator == null || animator.runtimeAnimatorController == null)
                throw new InvalidOperationException("The preview has no Animator with a runtime controller.");
            if (previewCamera == null || !previewCamera.isActiveAndEnabled)
                throw new InvalidOperationException("The preview has no active camera.");
            var clips = controls != null && controls.clips != null && controls.clips.Length > 0
                ? controls.clips : animator.runtimeAnimatorController.animationClips;
            var clip = clips.FirstOrDefault(c => c != null && c.name.Contains("ui_overview_loop")) ?? clips.FirstOrDefault(c => c != null);
            if (clip == null || clip.length < .75f) throw new InvalidOperationException("A complete original motion is required.");
            if (controls != null)
            {
                controls.showControls = false;
                controls.enabled = false;
            }
            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            animator.speed = 0f;
            result.clip = clip.name;
            result.phase = "waiting for Animator graph and rendered frames";
            target = new RenderTexture(960, 640, 24, RenderTextureFormat.ARGB32) { name = "Endfield validation capture" };
            if (!target.Create()) throw new InvalidOperationException("Could not allocate validation render target.");
            previewCamera.targetTexture = target;
            previewCamera.aspect = 960f / 640f;
            animator.Play(clip.name, 0, 0f);
            animator.Update(0f);
            // Explicitly render validation frames. Some standalone player launches
            // do not deliver endCameraRendering callbacks while a hidden window is
            // being created, even though the camera and target are valid.
            for (int frame = 0; frame < 3; ++frame)
            {
                RequireTime();
                RenderPreview();
                result.renderedCameraFrames++;
                yield return null;
            }
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != Animator.StringToHash(clip.name))
                throw new InvalidOperationException("The requested real clip is not the active Animator state.");

            var renderers = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && r.sharedMesh != null).ToArray();
            if (renderers.Length == 0) throw new InvalidOperationException("No active skinned character meshes found.");
            result.skinnedRenderers = renderers.Length;
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(previewCamera);
            result.visibleSkinnedRenderers = renderers.Count(r => GeometryUtility.TestPlanesAABB(planes, r.bounds));
            foreach (var material in renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
                if (material.shader == null || !material.shader.isSupported) result.unsupportedMaterials++;
            var bones = renderers.SelectMany(r => r.bones).Where(b => b != null).Distinct().ToArray();
            result.sampledBones = bones.Length;
            Vector3[] baselineBones = bones.Select(b => b.position).ToArray();
            Vector3 baselineRootPosition = animator.transform.position;
            Quaternion baselineRootRotation = animator.transform.rotation;
            Vector3[][] baseline = Bake(renderers);
            result.sampledVertices = baseline.Sum(v => v.Length);
            float startNormalized = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            animator.speed = 1f;
            result.phase = "sampling 4.2 seconds of real Animator playback";
            float nextImage = 0f;
            double animationDeltaTimeSum = 0;
            while ((animator.GetCurrentAnimatorStateInfo(0).normalizedTime - startNormalized) * clip.length < result.requestedSampleSeconds)
            {
                RequireTime();
                result.observedAnimationFrames++;
                result.minAnimationDeltaTime = Mathf.Min(result.minAnimationDeltaTime, Time.deltaTime);
                result.maxAnimationDeltaTime = Mathf.Max(result.maxAnimationDeltaTime, Time.deltaTime);
                animationDeltaTimeSum += Time.deltaTime;
                for (int i = 0; i < bones.Length; ++i)
                    result.maximumBoneTravel = Mathf.Max(result.maximumBoneTravel, Vector3.Distance(baselineBones[i], bones[i].position));
                float elapsed = (animator.GetCurrentAnimatorStateInfo(0).normalizedTime - startNormalized) * clip.length;
                if (elapsed >= nextImage)
                {
                    RenderPreview();
                    string frame = "animation-" + result.animationFrames.Count.ToString("D2") + ".png";
                    CaptureImage(frame);
                    result.animationFrames.Add(result.screenshot);
                    Vector3[][] sample = Bake(renderers);
                    for (int mesh = 0; mesh < sample.Length; ++mesh)
                        for (int vertex = 0; vertex < sample[mesh].Length; ++vertex)
                            if (Finite(sample[mesh][vertex])) result.maximumMeshVertexTravel = Mathf.Max(result.maximumMeshVertexTravel,
                                Vector3.Distance(sample[mesh][vertex], baseline[mesh][vertex]));
                    nextImage += .35f;
                }
                yield return null;
            }
            animator.speed = 0f;
            result.meanAnimationDeltaTime = (float)(animationDeltaTimeSum / Math.Max(1, result.observedAnimationFrames));
            result.actualAnimatorSampleSeconds = (animator.GetCurrentAnimatorStateInfo(0).normalizedTime - startNormalized) * clip.length;
            // Let skinning and the final camera image catch up with the sampled pose.
            int renderedAtSample = result.renderedCameraFrames;
            while (result.renderedCameraFrames < renderedAtSample + 2)
            {
                RequireTime();
                RenderPreview();
                result.renderedCameraFrames++;
                yield return null;
            }
            for (int i = 0; i < bones.Length; ++i)
                result.maximumBoneTravel = Mathf.Max(result.maximumBoneTravel, Vector3.Distance(baselineBones[i], bones[i].position));
            result.characterRootTravel = Vector3.Distance(baselineRootPosition, animator.transform.position);
            result.characterRootRotationDegrees = Quaternion.Angle(baselineRootRotation, animator.transform.rotation);
            Vector3[][] final = Bake(renderers);
            double totalTravel = 0;
            for (int mesh = 0; mesh < final.Length; ++mesh)
                for (int vertex = 0; vertex < final[mesh].Length; ++vertex)
                {
                    Vector3 p = final[mesh][vertex];
                    if (!Finite(p)) { result.nonFiniteVertices++; continue; }
                    float travel = Vector3.Distance(p, baseline[mesh][vertex]);
                    result.maximumMeshVertexTravel = Mathf.Max(result.maximumMeshVertexTravel, travel);
                    totalTravel += travel;
                }
            result.meanMeshVertexTravel = (float)(totalTravel / Math.Max(1, result.sampledVertices));
            result.phase = "checking the rendered camera image";
            var floorShadow = previewCamera.GetComponent<HoShader.ZMDURP.Universal.EndfieldStageShadow>();
            if (floorShadow != null)
            {
                result.floorShadowDraws = floorShadow.LastExecutedDrawCount;
                result.floorShadowStatus = floorShadow.LastStatus;
                if (floorShadow.enabled)
                {
                    floorShadow.enabled = false;
                    RenderPreview();
                    CaptureImage("player-no-floor-shadow.png");
                    result.floorShadowDisabledScreenshot = result.screenshot;
                    floorShadow.enabled = true;
                    RenderPreview();
                }
            }
            CaptureImage();
            var producer = Resources.FindObjectsOfTypeAll<HoShader.ZMDURP.Universal.EndfieldPunctualVisibilityRendererFeature>()
                .FirstOrDefault(f => f.LastExecutedCameraInstanceId == previewCamera.GetInstanceID());
            result.currentCameraRimDepth = producer != null && producer.LastExecutedDepthValid;
            CheckNativeCapabilities();
            var mc1 = animator.GetComponent<EndfieldMc1Preview>();
            result.mc1Requested = mc1 != null && mc1.explicitEnable;
            if (result.mc1Requested)
            {
                mc1.RefreshStatus();
                result.mc1Enabled = mc1.enabledNames.ToArray();
                result.mc1Skipped = mc1.skipped.Select(g => g.name + ": " + g.reason).ToArray();
                result.mc1CoordinateAdapterId = mc1.coordinateAdapterId;
                result.mc1CoordinateAdapterValidated = mc1.coordinateAdapterId == EndfieldMc1Preview.RequiredCoordinateAdapter
                    && mc1.coordinateAdapterEvidence != null;
                result.mc1UnusedInvalidSlotSdkCompatibility = mc1.unusedInvalidSlotSdkCompatibility;
                result.mc1Groups = mc1.groups;
                result.mc1AvailableGroupsInitialized = mc1.availableGroupsEnabled
                    && mc1.groups.Where(g => g.enabled).All(g => g.initSuccess && !g.initError && g.teamId >= 0 && g.particleCount > 0);
                result.mc1AllFiveGroupsInitialized = result.mc1AvailableGroupsInitialized && mc1.allFiveGroupsEnabled
                    && mc1.groups.Count == 5 && mc1.groups.All(g => g.enabled && g.initSuccess && !g.initError && g.particleCount > 0);
            }
            var failures = new List<string>();
            if (result.maximumBoneTravel < .0001f) failures.Add("Skinned bones are static.");
            if (result.maximumMeshVertexTravel < .0001f) failures.Add("The real skinned mesh is static.");
            if (result.maximumMeshVertexTravel > 10f) failures.Add("The skinned mesh moved beyond plausible character scale.");
            if (result.nonFiniteVertices != 0) failures.Add("Non-finite skinned vertices.");
            if (result.visibleSkinnedRenderers == 0) failures.Add("The character is outside the camera frustum.");
            if (result.unsupportedMaterials != 0) failures.Add("Unsupported or missing character shaders.");
            if (result.imageLuminanceRange < .02f || result.imageDifferentFromCornerRatio < .01f)
                failures.Add("Camera output is blank or nearly uniform.");
            if (result.imageMagentaRatio > .1f) failures.Add("Camera output contains excessive shader-error magenta.");
            if (result.runtimeErrors.Count != 0) failures.Add("Runtime errors were logged.");
            if (floorShadow != null && floorShadow.enabled && result.floorShadowDraws == 0) failures.Add("Floor shadow adapter did not draw in Player.");
            if (result.mc1Requested && !result.mc1AvailableGroupsInitialized) failures.Add("Available original MC1 groups did not initialize in Player.");
            if (result.mc1Requested && !result.mc1AllFiveGroupsInitialized) failures.Add("The five original MC1 groups did not all initialize in Player.");
            if (result.mc1Requested && !result.mc1CoordinateAdapterValidated) failures.Add("Missing exported-FBX MC1 coordinate adaptation evidence.");
            if (result.nativeCapabilitiesExpected)
            {
                if (!result.currentCameraContactAo) failures.Add("Current-camera ten-capsule floor AO did not execute.");
                if (!result.currentCameraNativeDoF) failures.Add("Current-camera eleven-stage native DoF did not execute.");
                if (!result.currentCameraOverlay) failures.Add("Current-camera three-draw Overlay composition did not execute.");
                if (!result.currentCameraCharacterShadow) failures.Add("Current-camera role and punctual shadow generation did not execute.");
                if (result.capabilityImages.Count != 5) failures.Add("Five explicit native capability A/B images are required.");
                foreach (var image in result.capabilityImages)
                    if (image.changedPixels == 0) failures.Add("No visible Player A/B contribution: " + image.capability);
            }
            Finish(failures.Count == 0, string.Join(" ", failures));
        }

        static object RegisteredField(object instance, string name) => instance?.GetType().GetField(name)?.GetValue(instance)
            ?? throw new MissingFieldException(instance?.GetType().FullName ?? "null registration", name);

        void CheckNativeCapabilities()
        {
            var ao = previewCamera.GetComponent<EndfieldGroundContactOcclusion>();
            var dof = previewCamera.GetComponent<EndfieldCameraNativeDepthOfField>();
            var overlay = previewCamera.GetComponent<EndfieldCharacterOverlay>();
            var shadow = previewCamera.GetComponent<EndfieldCharacterShadow>();
            result.nativeCapabilitiesExpected = Environment.GetCommandLineArgs().Contains("--endfield-require-capabilities")
                || ao != null || dof != null || overlay != null || shadow != null;
            if (!result.nativeCapabilitiesExpected) return;
            int cameraId = previewCamera.GetInstanceID();
            result.contactCapsules = ao != null ? ao.LastCapsuleCount : 0;
            result.contactReceiverDraws = ao != null ? ao.LastReceiverDraws : 0;
            result.contactAoStatus = ao != null ? ao.LastStatus : "Missing component";
            result.currentCameraContactAo = ao != null && ao.isActiveAndEnabled && ao.LastCameraInstanceId == cameraId && ao.LastFrame == Time.frameCount
                && result.contactCapsules == 10 && result.contactReceiverDraws > 0;
            result.nativeDoFDispatches = dof != null ? dof.LastDispatches : 0;
            result.nativeDoFStatus = dof != null ? dof.LastStatus : "Missing component";
            result.currentCameraNativeDoF = dof != null && dof.isActiveAndEnabled && dof.LastCameraInstanceId == cameraId
                && dof.LastFrame == Time.frameCount && result.nativeDoFDispatches == 11;
            result.overlayDraws = overlay != null ? overlay.LastExecutedDrawCount : 0;
            result.overlayPreDepthDraws = overlay != null ? overlay.LastPreDepthDrawCount : 0;
            result.overlayIrisDraws = overlay != null ? overlay.LastIrisStencilDrawCount : 0;
            result.overlayStatus = overlay != null ? overlay.LastStatus : "Missing component";
            result.currentCameraOverlay = overlay != null && overlay.isActiveAndEnabled && overlay.LastExecutedCameraInstanceId == cameraId
                && overlay.LastExecutedFrame == Time.frameCount
                && result.overlayDraws == 3 && result.overlayPreDepthDraws == 1 && result.overlayIrisDraws == 1;
            result.roleCasterDraws = shadow != null ? shadow.LastRoleCasterDrawCount : 0;
            result.punctualCasterDraws = shadow != null ? shadow.LastPunctualCasterDrawCount : 0;
            result.shadowedPunctualLights = shadow != null ? shadow.LastResolvedLights : 0;
            result.characterShadowStatus = shadow != null ? shadow.LastStatus : "Missing component";
            result.currentCameraCharacterShadow = shadow != null && shadow.isActiveAndEnabled && shadow.LastExecutedCameraInstanceId == cameraId
                && shadow.LastExecutedFrame == Time.frameCount
                && shadow.LastRoleMaskValid && shadow.LastPunctualVisibilityValid && result.roleCasterDraws > 0 && result.punctualCasterDraws > 0
                && result.shadowedPunctualLights == 2;
            Color32[] enabled = CaptureImage("player-capabilities-enabled.png");
            if (ao != null) CapabilityToggle("contact-ao", () => ao.visualEnabled, v => ao.visualEnabled = v, enabled);
            if (dof != null) CapabilityToggle("native-dof", () => dof.visualEnabled, v => dof.visualEnabled = v, enabled);
            if (overlay != null) CapabilityToggle("overlay", () => overlay.visualEnabled, v => overlay.visualEnabled = v, enabled);
            if (shadow != null)
            {
                CapabilityToggle("role-shadow", () => shadow.enableRoleShadows, v => shadow.enableRoleShadows = v, enabled);
                CapabilityToggle("rim-occlusion", () => shadow.enablePunctualShadows, v => shadow.enablePunctualShadows = v, enabled);
            }
            RenderPreview(); CaptureImage();
        }

        void CapabilityToggle(string name, Func<bool> get, Action<bool> set, Color32[] enabled)
        {
            bool old = get();
            try
            {
                set(false); RenderPreview(); Color32[] disabled = CaptureImage("player-no-" + name + ".png");
                int changed = 0;
                for (int i = 0; i < enabled.Length; i++)
                    if (enabled[i].r != disabled[i].r || enabled[i].g != disabled[i].g || enabled[i].b != disabled[i].b) changed++;
                result.capabilityImages.Add(new CapabilityImage { capability = name, disabledScreenshot = result.screenshot, changedPixels = changed });
            }
            finally { set(old); RenderPreview(); }
        }

        Vector3[][] Bake(SkinnedMeshRenderer[] renderers)
        {
            var resultVertices = new Vector3[renderers.Length][];
            var mesh = new Mesh();
            try
            {
                for (int i = 0; i < renderers.Length; ++i)
                {
                    mesh.Clear();
                    renderers[i].BakeMesh(mesh);
                    resultVertices[i] = mesh.vertices;
                }
            }
            finally { Destroy(mesh); }
            return resultVertices;
        }

        void RenderPreview()
        {
            RenderPipeline.SubmitRenderRequest(previewCamera,
                new RenderPipeline.StandardRequest { destination = target });
        }

        Color32[] CaptureImage(string fileName = "player-validation.png")
        {
            var previous = RenderTexture.active;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply(false);
                Color32[] pixels = image.GetPixels32();
                Color32 corner = pixels[0];
                float minimum = 1f, maximum = 0f;
                int different = 0, magenta = 0;
                foreach (var p in pixels)
                {
                    float luminance = (.2126f * p.r + .7152f * p.g + .0722f * p.b) / 255f;
                    minimum = Mathf.Min(minimum, luminance);
                    maximum = Mathf.Max(maximum, luminance);
                    if (Math.Abs(p.r - corner.r) + Math.Abs(p.g - corner.g) + Math.Abs(p.b - corner.b) > 18) different++;
                    if (p.r > 230 && p.b > 230 && p.g < 25) magenta++;
                }
                result.imageLuminanceRange = maximum - minimum;
                result.imageDifferentFromCornerRatio = (float)different / pixels.Length;
                result.imageMagentaRatio = (float)magenta / pixels.Length;
                string folder = Path.GetDirectoryName(reportPath);
                Directory.CreateDirectory(folder);
                result.screenshot = Path.Combine(folder, fileName);
                File.WriteAllBytes(result.screenshot, image.EncodeToPNG());
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                Destroy(image);
            }
        }

        static bool Finite(Vector3 p)
        {
            return !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) &&
                   !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z);
        }

        void RequireTime()
        {
            if (Time.realtimeSinceStartupAsDouble > deadline)
                throw new TimeoutException("Timed out waiting for real Animator/camera frames during " + result.phase);
        }

        void OnSrpCameraRendered(ScriptableRenderContext context, Camera camera)
        {
            if (camera == previewCamera) result.renderedCameraFrames++;
        }

        void OnBuiltinCameraRendered(Camera camera)
        {
            if (GraphicsSettings.currentRenderPipeline == null && camera == previewCamera) result.renderedCameraFrames++;
        }

        void OnLog(string message, string trace, LogType type)
        {
            if (result != null && result.runtimeErrors.Count < 20 &&
                (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
                result.runtimeErrors.Add(type + ": " + message);
        }

        void Finish(bool passed, string failure)
        {
            if (completed) return;
            completed = true;
            result.passed = passed;
            result.failure = failure;
            result.phase = passed ? "complete" : "failed during " + result.phase;
            result.runtimeFrames = Time.frameCount - firstFrame;
            Application.logMessageReceived -= OnLog;
            RenderPipelineManager.endCameraRendering -= OnSrpCameraRendered;
            Camera.onPostRender -= OnBuiltinCameraRendered;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                File.WriteAllText(reportPath, JsonUtility.ToJson(result, true));
            }
            catch (Exception exception)
            {
                passed = false;
                Debug.LogError("Could not write Endfield validation result: " + exception);
            }
            Debug.Log("ZMD_PLAYER_VALIDATION " + (passed ? "PASS " : "FAIL ") + reportPath + " " + failure);
            Application.Quit(passed ? 0 : 1);
        }
    }
}
