using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.Universal;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests
{
    /// <summary>Opt-in standalone fixture. Keep this source under Tests~ and copy
    /// only to the local test project's Assets, never the package Runtime assembly.
    /// All observed motion and camera renders come from the real PlayerLoop.</summary>
    public sealed class EndfieldViewerActorPlayerProbe : MonoBehaviour
    {
        [Serializable] sealed class MotionProof
        {
            public string id, error;
            public bool played, stateMatched = true, finite = true, cameraIsolated = true, progressed, poseChanged, skinChanged, passed;
            public int frames, samples, bones, skins, vertices;
            public List<int> geometryFrames = new List<int>();
            public float seconds, startNormalizedTime, endNormalizedTime, maximumBoneTravel, maximumBoneAngle, maximumVertexTravel, largestBounds;
        }
        [Serializable] sealed class FeatureProof
        {
            public int frame, camera, targetInstanceId, receiverDraws, irisDraws, aoCapsules, aoReceiverDraws, dofDispatches;
            public int overlayDraws, overlayPreDepthDraws, overlayIrisDraws, roleCasters, punctualCasters, hairTReceivers, floorCasters, visibilitySlices;
            public bool receiverCurrent, aoCurrent, dofCurrent, overlayCurrent, shadowCurrent, floorCurrent, visibilityCurrent, roleMaskValid, punctualVisibilityValid, passed;
            public string receiverStatus, aoStatus, dofStatus, overlayStatus, shadowStatus, floorStatus, visibilityStatus;
            public bool optionalEffectEnabled;
            public int optionalEffectFrame;
            public string optionalEffectStatus;
        }
        [Serializable] public sealed class ImageProof
        {
            public string screenshot;
            public int width, height, naturalRenderFrame, visibleSkins, activeMaterials, unsupportedMaterials;
            public float luminanceRange, differentFromCornerRatio, magentaRatio;
            public bool passed;
            public List<string> invalidMaterials = new List<string>();
        }
        [Serializable] sealed class ActorProof
        {
            public string characterId, controller, avatar;
            public bool available, avatarValid, cameraIsolated;
            public int cameraInstanceId, publishedMotions, naturalCameraFrames, explicitRenderRequests;
            public FeatureProof features;
            public ImageProof image;
            public List<MotionProof> motions = new List<MotionProof>();
        }
        [Serializable] sealed class ReturnProof
        {
            public string characterId, expectedMotion, actualMotion;
            public float expectedTime, actualTime, timeError, expectedSpeed, actualSpeed, cameraPositionError, cameraAngleError;
            public bool expectedPaused, actualPaused, expectedLoop, actualLoop, cameraRetained, featureRetained, passed;
        }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-viewer-multi-actor-windows-player-v1", utc, unity, api, device, platform, scene, failure;
            public string execution = "Standalone Windows Player with natural PlayerLoop playback and explicit Universal single-camera render requests at each actor checkpoint. Generic ZMD clips use the viewer's direct Transform sampler, while non-Generic clips use Animator playback. No validation-only SampleAnimation, manual Animator.Update or Camera.Render.";
            public string boundary = "Executable playback, UI callback/state retention, active shader support, nonblank nonmagenta pixels and current-frame feature execution for full-contract actors. Material-preview actors are checked for their basic camera/material render contract and do not claim native Feature parity. The hidden Player's ordinary camera loop is not used as the render proof because it produced no callbacks in validation launches. Does not prove source full-frame, FX sequence or cloth parity.";
            public bool passed, editor, graphicsApiOverride, characterPickerSwitched, pausedReturnStable, playingReturnAdvanced;
            public int characterCount, observedFrames, initialSelection;
            public List<ActorProof> actors = new List<ActorProof>();
            public List<ReturnProof> returns = new List<ReturnProof>();
            public List<string> errors = new List<string>(), warnings = new List<string>(), renderResourceWarnings = new List<string>();
        }

        Report report;
        EndfieldViewerController viewer;
        string output;
        double deadline;
        readonly Dictionary<int, int> cameraFrames = new Dictionary<int, int>();
        readonly List<RenderTexture> targets = new List<RenderTexture>();
        Camera observedCamera;
        bool featureRequested;
        FeatureProof featureResult;
        static readonly Dictionary<string, int> ExpectedMotionCounts = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "chr_0003_endminf", 24 }, { "chr_0011_seraph", 24 },
            { "chr_0015_lifeng", 7 }, { "chr_0016_laevat", 23 }, { "chr_0017_yvonne", 26 }, { "chr_0004_pelica", 19 },
            { "chr_0025_ardelia", 18 }, { "chr_0013_aglina", 20 }, { "chr_0009_azrila", 19 },
            { "chr_0028_wulfa", 20 }, { "chr_0019_karin", 20 }, { "chr_0032_lizhiyan", 20 }
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            if (Environment.GetCommandLineArgs().Contains("--zmd-viewer-actors-check"))
                new GameObject("ZMD multi-actor Player verification").AddComponent<EndfieldViewerActorPlayerProbe>();
        }

        IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "--zmd-viewer-actors-output");
            output = index >= 0 && index + 1 < args.Length ? args[index + 1] : Path.Combine(Application.persistentDataPath, "ViewerActors");
            Directory.CreateDirectory(output);
            report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName,
                platform = Application.platform.ToString(), editor = Application.isEditor,
                scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
                graphicsApiOverride = args.Any(arg => arg.StartsWith("-force-", StringComparison.OrdinalIgnoreCase) || arg == "-nographics") };
            Application.logMessageReceived += OnLog;
            RenderPipelineManager.endCameraRendering += OnCameraRendered;
            Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            deadline = Time.realtimeSinceStartupAsDouble + 480;
            IEnumerator check = Check();
            while (true)
            {
                object instruction;
                try
                {
                    Need(Time.realtimeSinceStartupAsDouble < deadline, "Standalone actor validation exceeded 480 seconds.");
                    if (!check.MoveNext()) break;
                    instruction = check.Current;
                }
                catch (Exception error) { report.failure = error.ToString(); break; }
                yield return instruction;
            }
            (check as IDisposable)?.Dispose();
            RenderPipelineManager.endCameraRendering -= OnCameraRendered;
            Application.logMessageReceived -= OnLog;
            report.observedFrames = Time.frameCount;
            report.passed = string.IsNullOrEmpty(report.failure) && report.errors.Count == 0 && report.renderResourceWarnings.Count == 0;
            File.WriteAllText(Path.Combine(output, "multi-actor-player.json"), JsonUtility.ToJson(report, true));
            if (viewer?.characters != null)
                foreach (EndfieldViewerCharacter actor in viewer.characters)
                    if (actor?.controls?.previewCamera != null && targets.Contains(actor.controls.previewCamera.targetTexture)) actor.controls.previewCamera.targetTexture = null;
            foreach (RenderTexture target in targets) { target.Release(); Destroy(target); }
            Debug.Log("ZMD_VIEWER_MULTI_ACTOR_PLAYER " + (report.passed ? "PASS" : "FAIL") + " report=" + Path.Combine(output, "multi-actor-player.json"));
            Application.Quit(report.passed ? 0 : 1);
        }

        IEnumerator Check()
        {
            for (int i = 0; i < 10; i++) yield return null;
            Need(!report.editor && Application.platform == RuntimePlatform.WindowsPlayer, "This fixture must execute in a standalone Windows Player.");
            Need(report.api == "Direct3D11" && !report.graphicsApiOverride, "Ordinary startup must choose the saved D3D11 API without a forced graphics flag.");
            viewer = FindFirstObjectByType<EndfieldViewerController>();
            Need(viewer != null && viewer.enabled && viewer.characters != null, "Saved viewer missing.");
            report.characterCount = viewer.characters.Length; report.initialSelection = viewer.selectedCharacter;
            Need(report.characterCount == ExpectedMotionCounts.Count && viewer.characters.Select(actor => actor?.definition?.characterId).OrderBy(id => id)
                .SequenceEqual(ExpectedMotionCounts.Keys.OrderBy(id => id)), "Saved actor IDs differ from the audited roster.");
            Need(viewer.characters.All(actor => actor != null && actor.IsAvailable), "A saved actor/camera/feature contract is incomplete.");
            Need(viewer.characters.Select(actor => actor.controls.previewCamera).Distinct().Count() == ExpectedMotionCounts.Count, "Registered actors share a character-specific camera.");
            DropdownField picker = viewer.document?.rootVisualElement?.Q<DropdownField>("character-picker");
            Need(picker != null && picker.panel != null && picker.choices.Count == ExpectedMotionCounts.Count, "The attached multi-character UI selector is missing.");
            int viaUi = (viewer.selectedCharacter + 1) % viewer.characters.Length;
            picker.value = viewer.characters[viaUi].definition.displayName;
            yield return null;
            report.characterPickerSwitched = viewer.selectedCharacter == viaUi;
            Need(report.characterPickerSwitched, "Actual character-selector value-change callback did not switch actors.");
            viewer.SetInterfaceVisible(false);

            for (int actorIndex = 0; actorIndex < viewer.characters.Length; actorIndex++)
            {
                Need(viewer.SelectCharacter(actorIndex), "Actor switch failed.");
                EndfieldViewerCharacter actor = viewer.Character;
                Camera camera = actor.controls.previewCamera;
                // Bind SRP callback accounting to the camera selected for this
                // iteration. Reading viewer.Controls inside the callback can
                // race the controller's actor switch and reject the real camera.
                observedCamera = camera;
                var target = new RenderTexture(1280, 768, 24, RenderTextureFormat.ARGB32) { name = "ZMD natural actor verification " + actorIndex };
                target.Create(); targets.Add(target); camera.targetTexture = target;
                cameraFrames[camera.GetInstanceID()] = 0;
                int targetAssignedFrame = Time.frameCount;
                viewer.ResetCamera();
                for (int i = 0; i < 8; i++) yield return null;
                var proof = new ActorProof { characterId = actor.definition.characterId, available = actor.IsAvailable,
                    avatarValid = actor.animator.avatar != null && actor.animator.avatar.isValid,
                    avatar = actor.animator.avatar != null ? actor.animator.avatar.name : "",
                    controller = actor.animator.runtimeAnimatorController != null ? actor.animator.runtimeAnimatorController.name : "",
                    cameraInstanceId = camera.GetInstanceID(), cameraIsolated = CameraIsolation(actorIndex),
                    publishedMotions = actor.definition.motions.Count(motion => motion != null && motion.IsPlayable) };
                report.actors.Add(proof);
                Need(ExpectedMotionCounts.TryGetValue(proof.characterId, out int expectedMotions)
                    && proof.publishedMotions == expectedMotions && proof.avatarValid && !string.IsNullOrEmpty(proof.controller), "Expected a valid independently published motion set for " + proof.characterId + ".");
                using (var sample = new GeometrySampler(actor.animator.transform))
                    for (int motionIndex = 0; motionIndex < actor.definition.motions.Length; motionIndex++)
                    {
                        EndfieldMotionEntry motion = actor.definition.motions[motionIndex];
                        if (motion == null || !motion.IsPlayable) continue;
                        var motionProof = new MotionProof { id = motion.id, played = viewer.PlayMotion(motionIndex) };
                        proof.motions.Add(motionProof);
                        Need(motionProof.played, "Published motion cannot execute: " + motion.id);
                        viewer.SetSpeed(1f);
                        yield return null;
                        sample.Begin(motionProof);
                        var inactiveCamera = new CameraPose(viewer.characters[(actorIndex + 1) % viewer.characters.Length].controls.previewCamera);
                        bool directPlayback = actor.controls.UsesDirectTransformPlayback;
                        float start = Time.unscaledTime; int frame = Time.frameCount;
                        motionProof.startNormalizedTime = directPlayback
                            ? actor.controls.DirectNormalizedTime
                            : actor.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        float window = Mathf.Min(.45f, motion.clip.length * .3f);
                        while (Time.unscaledTime - start < window || Time.frameCount - frame < 6)
                        {
                            yield return null;
                            motionProof.stateMatched &= directPlayback
                                || actor.animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer." + motion.clip.name);
                            motionProof.cameraIsolated &= CameraIsolation(actorIndex) && inactiveCamera.Matches(.00001f, .0001f);
                            if (directPlayback)
                            {
                                float directTime = actor.controls.DirectNormalizedTime;
                                motionProof.progressed |= Mathf.Abs(directTime - motionProof.startNormalizedTime) > .0001f;
                            }
                            if ((Time.frameCount - frame) % 3 == 0) sample.Observe(motionProof);
                        }
                        sample.Observe(motionProof);
                        motionProof.frames = Time.frameCount - frame; motionProof.seconds = Time.unscaledTime - start;
                        motionProof.endNormalizedTime = directPlayback
                            ? actor.controls.DirectNormalizedTime
                            : actor.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        if (!directPlayback)
                            motionProof.progressed = motionProof.endNormalizedTime - motionProof.startNormalizedTime > .0001f;
                        motionProof.poseChanged = motionProof.maximumBoneTravel > .000001f || motionProof.maximumBoneAngle > .001f;
                        motionProof.skinChanged = motionProof.maximumVertexTravel > .000001f;
                        motionProof.passed = motionProof.played && motionProof.stateMatched && motionProof.progressed && motionProof.finite
                            && motionProof.poseChanged && motionProof.skinChanged && motionProof.cameraIsolated && motionProof.samples >= 3;
                        if (!motionProof.passed) motionProof.error = "Natural state/pose/skin or isolated camera invariant failed.";
                    }
                viewer.PlayMotion(0); viewer.Seek(.37f); viewer.SetPaused(true);
                for (int i = 0; i < 4; i++) yield return null;
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                proof.explicitRenderRequests = 1;
                featureResult = ObserveFeatures(camera);
                proof.features = featureResult;
                proof.naturalCameraFrames = cameraFrames.TryGetValue(proof.cameraInstanceId, out int frames) ? frames : 0;
                bool featureRequired = !actor.materialPreviewOnly;
                Need(proof.features.camera == proof.cameraInstanceId && proof.features.targetInstanceId == target.GetInstanceID()
                    && (!featureRequired || proof.features.frame >= targetAssignedFrame),
                    "The explicit Player render request did not update the current camera feature frame.");
                proof.image = InspectImage(actor, target, output, proof.characterId + ".png");
                proof.image.naturalRenderFrame = proof.features.frame;
                Need(proof.explicitRenderRequests == 1 && proof.image.passed && (!featureRequired || proof.features.passed),
                    "Current-camera Player render request, active shaders, image or required Feature execution failed: " + proof.characterId);
            }

            Need(viewer.SelectCharacter(0) && viewer.PlayMotion(0), "State-retention first actor setup failed.");
            viewer.SetSpeed(.75f); viewer.loop = !viewer.Motion.loop; viewer.Seek(.237f); viewer.SetPaused(true);
            viewer.Controls.SetView(2); viewer.SetFeature("AO", false);
            for (int i = 0; i < 3; i++) yield return null;
            var first = new Retained(viewer);
            Need(viewer.SelectCharacter(1), "State-retention second actor setup failed.");
            int longest = Array.FindIndex(viewer.Character.definition.motions, motion => motion != null && motion.IsPlayable
                && motion.clip.length == viewer.Character.definition.motions.Where(m => m != null && m.IsPlayable).Max(m => m.clip.length));
            Need(viewer.PlayMotion(longest), "Second actor retained motion missing.");
            viewer.SetSpeed(1.25f); viewer.loop = !viewer.Motion.loop; viewer.Seek(.319f); viewer.SetPaused(false);
            viewer.Controls.SetView(1); viewer.SetFeature("AO", true);
            for (int i = 0; i < 3; i++) yield return null;
            var second = new Retained(viewer);
            Need(viewer.SelectCharacter(0), "Return to paused actor failed.");
            report.returns.Add(first.Compare(viewer));
            float paused = viewer.NormalizedTime;
            for (int i = 0; i < 8; i++) yield return null;
            report.pausedReturnStable = viewer.Controls.paused && Mathf.Abs(viewer.NormalizedTime - paused) < .0002f;
            Need(viewer.SelectCharacter(1), "Return to playing actor failed.");
            report.returns.Add(second.Compare(viewer));
            float playing = viewer.NormalizedTime;
            for (int i = 0; i < 8; i++) yield return null;
            report.playingReturnAdvanced = !viewer.Controls.paused && viewer.NormalizedTime > playing + .0001f;
            Need(report.actors.All(actor => actor.cameraIsolated && actor.motions.Count == actor.publishedMotions && actor.motions.All(m => m.passed)), "A published motion failed natural standalone evaluation.");
            Need(report.returns.All(item => item.passed) && report.pausedReturnStable && report.playingReturnAdvanced, "Standalone per-actor state retention failed.");
            Need(report.renderResourceWarnings.Count == 0, "Render-resource warnings occurred during natural Player rendering; inspect renderResourceWarnings.");
        }

        void OnCameraRendered(ScriptableRenderContext context, Camera camera)
        {
            if (observedCamera != camera) return;
            int id = camera.GetInstanceID(); cameraFrames[id] = cameraFrames.TryGetValue(id, out int count) ? count + 1 : 1;
            if (!featureRequested) return;
            featureRequested = false; featureResult = ObserveFeatures(camera);
        }

        static FeatureProof ObserveFeatures(Camera camera)
        {
            int id = camera.GetInstanceID(), frame = Time.frameCount;
            var receiver = Resources.FindObjectsOfTypeAll<EndfieldCharacterReceiverRendererFeature>().FirstOrDefault(f => f.LastExecutedCameraInstanceId == id && f.LastExecutedFrame == frame);
            var visibility = Resources.FindObjectsOfTypeAll<EndfieldPunctualVisibilityRendererFeature>().FirstOrDefault(f => f.LastExecutedCameraInstanceId == id && f.LastExecutedFrame == frame);
            var ao = camera.GetComponent<EndfieldGroundContactOcclusion>(); var dof = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>(); var shadow = camera.GetComponent<EndfieldCharacterShadow>();
            var floor = camera.GetComponent<EndfieldStageShadow>();
            var proof = new FeatureProof { frame = frame, camera = id, targetInstanceId = camera.targetTexture != null ? camera.targetTexture.GetInstanceID() : 0,
                receiverCurrent = receiver != null, receiverDraws = receiver != null ? receiver.LastExecutedDrawCount : 0,
                irisDraws = receiver != null ? receiver.LastExecutedIrisDrawCount : 0, receiverStatus = receiver != null ? receiver.LastStatus : "No current-frame receiver feature.",
                visibilityCurrent = visibility != null && visibility.LastExecutedDepthValid,
                visibilitySlices = visibility != null ? visibility.LastExecutedSliceCount : 0, visibilityStatus = visibility != null ? visibility.LastPublicationStatus : "No current-frame visibility feature.",
                aoCurrent = ao != null && ao.visualEnabled && ao.LastCameraInstanceId == id && ao.LastFrame == frame,
                aoCapsules = ao != null ? ao.LastCapsuleCount : 0, aoReceiverDraws = ao != null ? ao.LastReceiverDraws : 0, aoStatus = ao != null ? ao.LastStatus : "Missing AO.",
                dofCurrent = dof != null && dof.visualEnabled && dof.LastCameraInstanceId == id && dof.LastFrame == frame,
                dofDispatches = dof != null ? dof.LastDispatches : 0, dofStatus = dof != null ? dof.LastStatus : "Missing DoF.",
                overlayCurrent = overlay != null && overlay.visualEnabled && overlay.LastExecutedCameraInstanceId == id && overlay.LastExecutedFrame == frame,
                overlayDraws = overlay != null ? overlay.LastExecutedDrawCount : 0, overlayPreDepthDraws = overlay != null ? overlay.LastPreDepthDrawCount : 0,
                overlayIrisDraws = overlay != null ? overlay.LastIrisStencilDrawCount : 0, overlayStatus = overlay != null ? overlay.LastStatus : "Missing Overlay.",
                shadowCurrent = shadow != null && shadow.enableRoleShadows && shadow.enablePunctualShadows && shadow.LastExecutedCameraInstanceId == id && shadow.LastExecutedFrame == frame,
                roleCasters = shadow != null ? shadow.LastRoleCasterDrawCount : 0, punctualCasters = shadow != null ? shadow.LastPunctualCasterDrawCount : 0,
                hairTReceivers = shadow != null ? shadow.LastHairTReceiverDrawCount : 0,
                roleMaskValid = shadow != null && shadow.LastRoleMaskValid, punctualVisibilityValid = shadow != null && shadow.LastPunctualVisibilityValid,
                shadowStatus = shadow != null ? shadow.LastStatus : "Missing character shadows.",
                floorCurrent = floor != null && floor.enabled && floor.LastExecutedCameraInstanceId == id && floor.LastExecutedFrame == frame,
                floorCasters = floor != null ? floor.LastExecutedDrawCount : 0, floorStatus = floor != null ? floor.LastStatus : "Missing floor shadow." };
            // FX is deliberately reported separately: active color-stage execution
            // does not establish complete source particle/attachment/timing parity.
            Component effect = camera.GetComponents<Component>().FirstOrDefault(component => component != null && component.GetType().FullName == "HoShader.ZMDURP.Universal.EndfieldEffectStage");
            if (effect != null)
            {
                Type type = effect.GetType();
                proof.optionalEffectEnabled = (bool)type.GetField("visualEnabled").GetValue(effect);
                proof.optionalEffectFrame = (int)type.GetProperty("LastExecutedFrame").GetValue(effect);
                proof.optionalEffectStatus = (string)type.GetProperty("LastStatus").GetValue(effect);
            }
            // The old no-cast visibility publisher is diagnostic only: the live
            // CharacterShadow producer owns real punctual/Rim validity now.
            // Optional subpass counts differ by source material; record them
            // rather than requiring Endministrator's numbers from every actor.
            proof.passed = proof.receiverCurrent && proof.receiverDraws > 0 && proof.irisDraws > 0
                && proof.aoCurrent && proof.aoCapsules > 0 && proof.aoReceiverDraws > 0
                && proof.dofCurrent && proof.dofDispatches == 11
                && proof.overlayCurrent && proof.overlayDraws > 0
                && proof.shadowCurrent && proof.roleCasters > 0 && proof.punctualCasters > 0
                && proof.roleMaskValid && proof.punctualVisibilityValid && proof.floorCurrent && proof.floorCasters > 0;
            return proof;
        }

        public static ImageProof InspectImage(EndfieldViewerCharacter actor, RenderTexture target, string output, string filename)
        {
            var proof = new ImageProof { screenshot = filename, width = target.width, height = target.height };
            Camera camera = actor.controls.previewCamera;
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);
            proof.visibleSkins = actor.root.GetComponentsInChildren<SkinnedMeshRenderer>().Count(skin => skin.enabled && skin.sharedMesh != null && GeometryUtility.TestPlanesAABB(planes, skin.bounds));
            foreach (Renderer renderer in actor.root.GetComponentsInChildren<Renderer>().Where(item => item.enabled && item.gameObject.activeInHierarchy))
                foreach (Material material in renderer.sharedMaterials)
                {
                    proof.activeMaterials++;
                    if (material == null || material.shader == null || !material.shader.isSupported || material.passCount == 0 || material.shader.name.Contains("InternalErrorShader"))
                    { proof.unsupportedMaterials++; proof.invalidMaterials.Add(renderer.name + ": " + (material != null ? material.name : "null")); }
                }
            var previous = RenderTexture.active;
            Texture2D image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
                Color32[] pixels = image.GetPixels32(); Color32 corner = pixels[0];
                float low = 1, high = 0; int different = 0, magenta = 0;
                foreach (Color32 pixel in pixels)
                {
                    float luma = (.2126f * pixel.r + .7152f * pixel.g + .0722f * pixel.b) / 255f;
                    low = Mathf.Min(low, luma); high = Mathf.Max(high, luma);
                    if (Mathf.Abs(pixel.r - corner.r) + Mathf.Abs(pixel.g - corner.g) + Mathf.Abs(pixel.b - corner.b) > 20) different++;
                    if (pixel.r > 220 && pixel.b > 220 && pixel.g < 40) magenta++;
                }
                proof.luminanceRange = high - low; proof.differentFromCornerRatio = different / (float)pixels.Length; proof.magentaRatio = magenta / (float)pixels.Length;
                File.WriteAllBytes(Path.Combine(output, filename), image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; Destroy(image); }
            proof.passed = proof.visibleSkins > 0 && proof.activeMaterials > 0 && proof.unsupportedMaterials == 0
                && proof.luminanceRange > .02f && proof.differentFromCornerRatio > .01f && proof.magentaRatio < .01f;
            return proof;
        }

        bool CameraIsolation(int selected) => viewer.characters.Select((actor, index) => new { actor, index })
            .All(item => item.actor.root.activeSelf == (item.index == selected) && item.actor.controls.enabled == (item.index == selected)
                && item.actor.controls.previewCamera.enabled == (item.index == selected)
                && (item.actor.materialPreviewOnly ? item.actor.IsAvailable : item.actor.HasCameraContract));

        sealed class CameraPose
        {
            public readonly Camera camera;
            readonly Vector3 position; readonly Quaternion rotation; readonly float fov, near, far;
            public CameraPose(Camera camera) { this.camera = camera; position = camera.transform.position; rotation = camera.transform.rotation;
                fov = camera.fieldOfView; near = camera.nearClipPlane; far = camera.farClipPlane; }
            public float PositionError => Vector3.Distance(position, camera.transform.position);
            public float AngleError => Quaternion.Angle(rotation, camera.transform.rotation);
            public bool Matches(float linear, float angular) => PositionError <= linear && AngleError <= angular
                && Mathf.Abs(fov - camera.fieldOfView) <= angular && Mathf.Abs(near - camera.nearClipPlane) <= linear && Mathf.Abs(far - camera.farClipPlane) <= linear;
        }
        sealed class Retained
        {
            readonly string motion, character; readonly float time, speed; readonly bool paused, loop, ao, hasAo; readonly CameraPose camera;
            public Retained(EndfieldViewerController current) { motion = current.Motion.id; character = current.Character.definition.characterId;
                time = current.NormalizedTime; speed = current.Controls.playbackSpeed; paused = current.Controls.paused; loop = current.loop;
                camera = new CameraPose(current.Controls.previewCamera);
                var aoComponent = camera.camera.GetComponent<EndfieldGroundContactOcclusion>();
                hasAo = aoComponent != null; ao = aoComponent != null && aoComponent.visualEnabled; }
            public ReturnProof Compare(EndfieldViewerController current)
            {
                var proof = new ReturnProof { characterId = character, expectedMotion = motion, actualMotion = current.Motion.id,
                    expectedTime = time, actualTime = current.NormalizedTime, expectedSpeed = speed, actualSpeed = current.Controls.playbackSpeed,
                    expectedPaused = paused, actualPaused = current.Controls.paused, expectedLoop = loop, actualLoop = current.loop,
                    cameraPositionError = camera.PositionError, cameraAngleError = camera.AngleError,
                    cameraRetained = camera.camera == current.Controls.previewCamera && camera.Matches(.00001f, .001f),
                    featureRetained = hasAo
                        ? current.Controls.previewCamera.GetComponent<EndfieldGroundContactOcclusion>() != null
                            && ao == current.Controls.previewCamera.GetComponent<EndfieldGroundContactOcclusion>().visualEnabled
                        : current.Controls.previewCamera.GetComponent<EndfieldGroundContactOcclusion>() == null };
                proof.timeError = Mathf.Abs(time - proof.actualTime);
                proof.passed = character == current.Character.definition.characterId && motion == proof.actualMotion && proof.timeError <= .0002f
                    && Mathf.Abs(speed - proof.actualSpeed) < .00001f && paused == proof.actualPaused && loop == proof.actualLoop && proof.cameraRetained && proof.featureRetained;
                return proof;
            }
        }
        sealed class GeometrySampler : IDisposable
        {
            readonly Transform[] bones; readonly SkinnedMeshRenderer[] skins; readonly Mesh baked = new Mesh();
            Vector3[] positions; Quaternion[] rotations; Vector3[][] vertices;
            public GeometrySampler(Transform root) { bones = root.GetComponentsInChildren<Transform>(true); skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(skin => skin.sharedMesh != null).ToArray();
                Need(bones.Length > 1 && skins.Length > 0, "No animated skinned actor geometry."); }
            public void Begin(MotionProof proof) { positions = bones.Select(bone => bone.position).ToArray(); rotations = bones.Select(bone => bone.rotation).ToArray();
                vertices = new Vector3[skins.Length][]; proof.bones = bones.Length; proof.skins = skins.Length; proof.vertices = skins.Sum(skin => skin.sharedMesh.vertexCount); Observe(proof); }
            public void Observe(MotionProof proof)
            {
                if (proof.geometryFrames.Count > 0 && proof.geometryFrames[proof.geometryFrames.Count - 1] == Time.frameCount) return;
                proof.geometryFrames.Add(Time.frameCount);
                proof.samples++;
                for (int i = 0; i < bones.Length; i++)
                {
                    proof.finite &= Finite(bones[i].position) && Finite(bones[i].localScale) && Finite(bones[i].rotation);
                    proof.maximumBoneTravel = Mathf.Max(proof.maximumBoneTravel, Vector3.Distance(positions[i], bones[i].position));
                    proof.maximumBoneAngle = Mathf.Max(proof.maximumBoneAngle, Quaternion.Angle(rotations[i], bones[i].rotation));
                }
                var bounds = new Bounds(); bool first = true;
                for (int s = 0; s < skins.Length; s++)
                {
                    baked.Clear(); skins[s].BakeMesh(baked); Vector3[] points = baked.vertices;
                    if (vertices[s] == null) vertices[s] = new Vector3[points.Length];
                    Need(points.Length == vertices[s].Length && points.Length > 0, "Evaluated skinned vertex count changed.");
                    for (int v = 0; v < points.Length; v++)
                    {
                        Vector3 point = skins[s].transform.TransformPoint(points[v]); proof.finite &= Finite(point);
                        if (proof.samples == 1) vertices[s][v] = point;
                        else proof.maximumVertexTravel = Mathf.Max(proof.maximumVertexTravel, Vector3.Distance(vertices[s][v], point));
                        if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
                    }
                }
                proof.largestBounds = Mathf.Max(proof.largestBounds, bounds.size.magnitude);
                proof.finite &= bounds.size.y > .2f && bounds.size.y < 5f && bounds.size.magnitude < 20f;
            }
            public void Dispose() { Object.Destroy(baked); }
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        static bool Finite(Quaternion value) => Finite(value.x) && Finite(value.y) && Finite(value.z) && Finite(value.w);
        static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        void OnLog(string message, string trace, LogType type)
        {
            if (report == null) return;
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && report.errors.Count < 100) report.errors.Add(message + "\n" + trace);
            if (type != LogType.Warning) return;
            if (report.warnings.Count < 100) report.warnings.Add(message + "\n" + trace);
            if ((message.IndexOf("temporary render texture", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("SetGlobalTexture", StringComparison.OrdinalIgnoreCase) >= 0)
                && report.renderResourceWarnings.Count < 100) report.renderResourceWarnings.Add(message + "\n" + trace);
        }
    }
}
