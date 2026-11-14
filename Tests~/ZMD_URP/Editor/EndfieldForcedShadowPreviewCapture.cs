using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace HoShader.ZMD.Tests
{
    /// <summary>Isolated saved-pose diagnostic. Never saves assets/scenes, samples animation, or changes pipeline/light bias.</summary>
    public static class EndfieldForcedShadowPreviewCapture
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string InputPath = "ProjectSettings/EndfieldCapturedSceneShadowInputs.json";
        const int Size = 1000;
        const float Debug9EqualityTolerance = 1e-6f;
        [Serializable] sealed class FileStamp
        {
            public string path, sha256, snapshotPath, snapshotSha256, afterSha256;
            public long bytes; public bool unchanged;
        }
        [Serializable] sealed class CameraState
        {
            public Vector3 position, localScale; public Quaternion rotation;
            public float aspect, fov, near, far; public bool orthographic, allowHDR, allowMSAA;
            public Rect rect; public float[] view, projection;
        }
        [Serializable] sealed class RendererState
        {
            public string path, castingMode; public bool enabled, activeInHierarchy, receiveShadows, visor, helper;
            public string[] materialPaths; public bool[] shadowPassEnabled;
        }
        [Serializable] sealed class EndpointState
        {
            public float nativeRgValid, hairTValid, secondaryValid;
            public Vector4 externalFlags, punctualResources;
            public string nativeRgTexture, hairTTexture, secondaryTexture;
        }
        [Serializable] sealed class Publication { public string renderer; public Vector4 state, forcedScene; }
        [Serializable] sealed class CaseSpec { public string name, cameraGroup; public bool forced, visorCast; public int debug; }
        [Serializable] sealed class Capture
        {
            public CaseSpec spec; public int width, height, editorUpdates, submitRequests;
            public string poseBefore, poseAfter, cameraBefore, cameraAfter, renderTargetFormat;
            public CameraState camera; public Rect fixedFaceViewportRoi;
            public string roiBoundary = "Projected eight-corner face renderer bounds, fixed once per camera group; includes other surfaces/background and is not a skin-only/object-ID mask.";
            public RendererState[] renderers; public Publication[] publication;
            public EndpointState endpointsBefore, endpointsAfter;
            public bool poseUnchanged, cameraUnchanged, visibilityUnchanged, receiveUnchanged, castsAsSpecified, endpointsUnchanged;
            public float[] minimumRgba, maximumRgba, faceMinimumRgba, faceMaximumRgba;
            public int finiteComponents, nonfiniteComponents, magentaPixels, faceRoiPixels;
            public string mainShadowmap, mainShadowmapFormat; public int mainShadowmapWidth, mainShadowmapHeight;
            public FileStamp raw, exr, gammaPng;
        }
        [Serializable] sealed class Comparison
        {
            public string a, b; public float maxRgba, meanRgb, faceMeanRgb, faceMaxRgb;
            public int pixels, facePixels; public bool hasEqualityExpectation, equalityPassed; public float equalityTolerance;
        }
        [Serializable] sealed class ProfileRecord
        {
            public string originalAsset, originalJson, configuredCloneJson;
            public bool savedDefaultForced; public float configuredVisibility, configuredStrength;
        }
        [Serializable] sealed class PropertyBlockRestore
        {
            public string renderer; public int materialIndex, knownPropertiesChecked;
            public bool expectedEmpty, actualEmpty, emptyStateRestored, knownPropertiesRestored, restored;
            public List<string> mismatches = new List<string>();
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-forced-scene-shadow-saved-pose-diagnostic-v1";
            public string startedUtc, completedUtc, output, unity, device, api, colorSpace, error;
            public string boundary = "Four portrait conditions change only an evidence-validated runtime profile switch and cloth03 shadow casting. Renderer visibility/receive and cloth05 helper states are retained. No animation sampling, scene/asset saving, light/bias/pipeline edits, or native RG synthesis. Adapter diagnostic, not original-frame parity.";
            public string rawBoundary = "RGBA32F little-endian, Unity ReadPixels bottom-left rows. Linear destination after existing pipeline/postprocessing; debug RGB may be postprocessed. EXR uses EncodeToEXR on that same Texture2D. PNG uses bottom-left SetPixels of explicitly gamma-encoded values, then EncodeToPNG. No manual row flip is applied; encoded-file decoder row conventions are not raw-array row order. No normalization.";
            public string debug9Boundary = "Production debug9 returns URP mainLight.shadowAttenuation before the forced-scene material gate. A/B equality checks independence from the override. ROI statistics do not classify pure skin or prove a raw attenuation magnitude after postprocessing.";
            public string propertyBlockRestoreBoundary = "Whole saved MaterialPropertyBlocks are restored at renderer level (materialIndex -1) and every original material index; originally empty blocks are cleared with null. Read-back verifies emptiness plus presence, expected type and exact values of the listed Endfield float/vector/texture properties. Unity exposes no complete MPB property enumeration here, so unknown/foreign properties are retained by whole-block restoration but their value equivalence is not independently proved.";
            public string[] propertyBlockVectorProperties = KnownBlockVectors, propertyBlockFloatProperties = KnownBlockFloats, propertyBlockTextureProperties = KnownBlockTextures;
            public CameraState savedCamera, portraitCamera; public string savedPose, restoredPose;
            public bool sceneInitiallyClean, sceneDirtyAfterRestore, captured, filesUnchanged, poseRestored, cameraRestored, renderersRestored, propertyBlocksRestored, profilesRestored, endpointsRestored, completed;
            public int expectedCaptures, totalSubmitRequests;
            public EndpointState initialEndpoints, finalEndpoints;
            public List<FileStamp> inputs = new List<FileStamp>();
            public List<ProfileRecord> profiles = new List<ProfileRecord>();
            public List<Capture> captures = new List<Capture>();
            public List<Comparison> comparisons = new List<Comparison>();
            public List<PropertyBlockRestore> propertyBlockRestores = new List<PropertyBlockRestore>();
            public List<string> errors = new List<string>();
        }
        sealed class PoseEntry { public Transform transform; public Vector3 position, scale; public Quaternion rotation; }
        sealed class RendererBackup
        {
            public Renderer renderer; public string path; public Material[] materials; public MaterialPropertyBlock block; public MaterialPropertyBlock[] indexBlocks;
            public ShadowCastingMode cast; public bool enabled, active, receive;
        }
        sealed class PublisherBackup { public EndfieldIlluminationPublisher publisher; public EndfieldIlluminationProfile original, clone; public string originalJson; }
        sealed class GlobalBackup { public string name; public float scalar; public Vector4 vector; public Texture texture; }
        static Report report;
        static Camera camera, cameraBackup;
        static readonly List<RendererBackup> rendererBackups = new List<RendererBackup>();
        static readonly List<PublisherBackup> publishers = new List<PublisherBackup>();
        static readonly List<PoseEntry> pose = new List<PoseEntry>();
        static readonly List<Material> materialClones = new List<Material>();
        static readonly List<CaseSpec> cases = new List<CaseSpec>();
        static readonly Dictionary<string, Color[]> pixelsByCase = new Dictionary<string, Color[]>();
        static readonly Dictionary<string, Rect> groupRoi = new Dictionary<string, Rect>();
        static readonly Dictionary<string, string> groupCamera = new Dictionary<string, string>();
        static readonly Dictionary<string, FileStamp> frozen = new Dictionary<string, FileStamp>(StringComparer.OrdinalIgnoreCase);
        static readonly List<GlobalBackup> globals = new List<GlobalBackup>();
        static readonly string[] KnownBlockVectors = new[] {
            "_EndfieldIlluminationState", "_EndfieldForcedSceneShadow", "_EndfieldIlluminationPaletteOrigin",
            "_EndfieldSceneDirectionalDirection", "_EndfieldSceneDirectionalColor", "_EndfieldSceneDirectionalCustomData1", "_EndfieldSceneDirectionalCustomData2",
            "_EndfieldSceneEnvironment0", "_EndfieldSceneExposure", "_EndfieldSceneAutoIVMain", "_EndfieldSceneAutoIVSkin",
            "_SkinNativeReferenceFrameX", "_SkinNativeReferenceFrameY", "_SkinNativeReferenceFrameZ", "_SkinNativeReferenceFrameOrigin",
            "_HairNativeReferenceFrameX", "_HairNativeReferenceFrameY", "_HairNativeReferenceFrameZ", "_HeadForward", "_HeadRight", "_HeadUp"
        }.Concat(Enumerable.Range(0, 17).Select(i => "_EndfieldCharacterParams" + i)).ToArray();
        static readonly string[] KnownBlockFloats = { "_EndfieldCharacterCubemapValid", "_EndfieldSceneDirectionalShadowStrength", "_SkinNativeReferenceFrameEnabled", "_HairNativeReferenceFrameEnabled" };
        static readonly string[] KnownBlockTextures = { "_EndfieldCharacterCubemap" };
        static Animator[] animators; static bool[] animatorEnabled;
        static bool previousAsync, asyncCaptured, changedSceneState;
        static int caseIndex, ticks;
        static EndpointState caseEndpoints;
        static string expectedCamera;

        public static void Run()
        {
            if (report != null) throw new InvalidOperationException("Forced shadow diagnostic is already running.");
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run in Editor edit mode; animation must not advance.");
                string[] args = Environment.GetCommandLineArgs(); int arg = Array.IndexOf(args, "-endfieldForcedShadowOutput");
                if (arg < 0 || arg + 1 >= args.Length || args[arg + 1].StartsWith("-", StringComparison.Ordinal))
                    throw new ArgumentException("Supply -endfieldForcedShadowOutput with a completely new output directory.");
                string output = Path.GetFullPath(args[arg + 1]);
                if (Directory.Exists(output) || File.Exists(output)) throw new IOException("Evidence output must not already exist: " + output);
                if (Under(output, Application.dataPath) || Under(output, Path.GetFullPath("Packages")))
                    throw new IOException("Evidence output must be outside Unity-scanned Assets/Packages.");
                report = new Report { output = output, startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                    device = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString(), colorSpace = QualitySettings.activeColorSpace.ToString() };
                Directory.CreateDirectory(output); ResetCollections(); Application.logMessageReceived += LogMessage;
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                    if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("An open scene has unsaved changes; refusing to replace it.");
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene(); report.sceneInitiallyClean = !scene.isDirty;
                camera = Camera.main;
                if (camera == null || camera.gameObject.scene != scene) throw new InvalidOperationException("Saved preview scene has no main camera.");
                if (camera.targetTexture != null) throw new InvalidOperationException("Expected the saved main camera without an assigned target texture.");
                Freeze(ScenePath); Freeze(InputPath);
                var dto = JsonUtility.FromJson<EndfieldCapturedSceneShadow.Inputs>(File.ReadAllText(InputPath));
                if (dto?.windows?.Length != 4 || dto.windows.Select(w => w.capture + "/" + w.drawEvent + "/" + w.stage + "/" + w.slot).Distinct().Count() != 4)
                    throw new InvalidDataException("Exactly four independent actual Resolve windows are required.");
                Freeze(dto.sourceReport); foreach (var w in dto.windows) Freeze(w.pool);
                SaveGlobals(); report.initialEndpoints = Endpoints();
                var activePublishers = Object.FindObjectsByType<EndfieldIlluminationPublisher>(FindObjectsSortMode.None)
                    .Where(p => p.gameObject.scene == scene && p.isActiveAndEnabled).ToArray();
                if (activePublishers.Length == 0) throw new InvalidOperationException("No active illumination publisher in the saved scene.");
                var renderers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true))
                    .OrderBy(r => PathOf(r.transform), StringComparer.Ordinal).ToArray();
                if (renderers.Count(IsVisor) != 1 || renderers.Count(IsFace) != 1) throw new InvalidOperationException("Expected exactly one real cloth03 visor and one face renderer.");
                foreach (var r in renderers)
                {
                    var block = new MaterialPropertyBlock(); r.GetPropertyBlock(block);
                    var materials = r.sharedMaterials;
                    var indexBlocks = new MaterialPropertyBlock[materials.Length];
                    for (int index = 0; index < indexBlocks.Length; index++)
                    {
                        indexBlocks[index] = new MaterialPropertyBlock(); r.GetPropertyBlock(indexBlocks[index], index);
                    }
                    rendererBackups.Add(new RendererBackup { renderer = r, path = PathOf(r.transform), materials = materials, block = block, indexBlocks = indexBlocks,
                        cast = r.shadowCastingMode, enabled = r.enabled, active = r.gameObject.activeInHierarchy, receive = r.receiveShadows });
                }
                if (rendererBackups.Single(b => IsVisor(b.renderer)).cast == ShadowCastingMode.Off)
                    throw new InvalidOperationException("Saved visor must already cast; cannot silently enable an absent baseline caster.");
                foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t != camera.transform).OrderBy(PathOf, StringComparer.Ordinal))
                    pose.Add(new PoseEntry { transform = t, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
                animators = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Animator>(true)).ToArray();
                animatorEnabled = animators.Select(a => a.enabled).ToArray();
                report.savedPose = PoseHash(); report.savedCamera = CameraRecord();
                cameraBackup = new GameObject("Temporary exact saved-camera backup").AddComponent<Camera>();
                cameraBackup.gameObject.hideFlags = HideFlags.HideAndDontSave; cameraBackup.enabled = false;
                cameraBackup.CopyFrom(camera); cameraBackup.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                cameraBackup.transform.localScale = camera.transform.localScale;
                previousAsync = ShaderUtil.allowAsyncCompilation; asyncCaptured = true; ShaderUtil.allowAsyncCompilation = false;
                FreezeInputs(renderers, activePublishers);
                changedSceneState = true; foreach (var animator in animators) animator.enabled = false;
                foreach (var p in activePublishers)
                {
                    if (p.profile == null || p.profile.nativeForcedSceneShadow) throw new InvalidOperationException("Saved profiles must default to nativeForcedSceneShadow=false.");
                    var clone = Object.Instantiate(p.profile); clone.name = p.profile.name + " [temporary forced-scene diagnostic]"; clone.hideFlags = HideFlags.HideAndDontSave;
                    var backup = new PublisherBackup { publisher = p, original = p.profile, clone = clone, originalJson = JsonUtility.ToJson(p.profile, true) }; publishers.Add(backup);
                    var item = new ProfileRecord { originalAsset = AssetDatabase.GetAssetPath(p.profile), originalJson = JsonUtility.ToJson(p.profile, true), savedDefaultForced = p.profile.nativeForcedSceneShadow };
                    bool configured = EndfieldCapturedSceneShadow.Configure(clone, report.output);
                    bool publishable = clone.CanPublish(out string reason);
                    if (!configured || !clone.nativeForcedSceneShadow || clone.forcedSceneShadowVisibility != 1f || clone.directionalShadowStrength != 1f || !publishable)
                        throw new InvalidDataException("Expected verified fully forced visibility1/strength1 profile. " + reason);
                    item.configuredCloneJson = JsonUtility.ToJson(clone, true); item.configuredVisibility = clone.forcedSceneShadowVisibility; item.configuredStrength = clone.directionalShadowStrength;
                    report.profiles.Add(item); p.profile = clone;
                }
                var clones = new Dictionary<Material, Material>();
                foreach (var b in rendererBackups)
                {
                    b.renderer.sharedMaterials = b.materials.Select(m =>
                    {
                        if (m == null || !m.HasProperty("_DebugMode")) return m;
                        if (!clones.TryGetValue(m, out var clone))
                        {
                            clone = new Material(m) { name = m.name + " [temporary diagnostic]", hideFlags = HideFlags.HideAndDontSave };
                            clones.Add(m, clone); materialClones.Add(clone);
                            for (int pass = 0; pass < clone.passCount; pass++) ShaderUtil.CompilePass(clone, pass, true);
                        }
                        return clone;
                    }).ToArray();
                }
                if (materialClones.Count == 0) throw new InvalidOperationException("No diagnostic-capable native character materials.");
                AddCases(); report.expectedCaptures = cases.Count; caseIndex = 0; Configure(cases[0]);
                EditorApplication.update += Tick; EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception e) { Finish(e); }
        }
        static void AddCases()
        {
            cases.Add(new CaseSpec { name = "01-portrait-A-off-cast", cameraGroup = "portrait", visorCast = true });
            cases.Add(new CaseSpec { name = "02-portrait-B-on-cast", cameraGroup = "portrait", forced = true, visorCast = true });
            cases.Add(new CaseSpec { name = "03-portrait-C-on-no-visor-cast", cameraGroup = "portrait", forced = true });
            cases.Add(new CaseSpec { name = "04-portrait-D-off-no-visor-cast", cameraGroup = "portrait" });
            foreach (int debug in new[] { 9, 17 }) foreach (bool forced in new[] { false, true })
                cases.Add(new CaseSpec { name = (cases.Count + 1).ToString("D2") + "-portrait-debug" + debug + (forced ? "-B-on-cast" : "-A-off-cast"), cameraGroup = "portrait", forced = forced, visorCast = true, debug = debug });
            foreach (bool forced in new[] { false, true })
                cases.Add(new CaseSpec { name = (cases.Count + 1).ToString("D2") + "-saved-source-camera" + (forced ? "-B-on-cast" : "-A-off-cast"), cameraGroup = "saved-source", forced = forced, visorCast = true });
        }
        static void Configure(CaseSpec spec)
        {
            CheckPose(); RestoreCamera();
            if (spec.cameraGroup == "portrait")
            {
                camera.ResetAspect(); EndfieldMenuStage.ConfigureSourceCamera(camera, EndfieldMenuStage.CameraPreset.ActiveClosePortrait); camera.aspect = 1;
            }
            foreach (var b in rendererBackups) b.renderer.shadowCastingMode = IsVisor(b.renderer) && !spec.visorCast ? ShadowCastingMode.Off : b.cast;
            foreach (var p in publishers) { p.clone.nativeForcedSceneShadow = spec.forced; p.publisher.Apply(camera); }
            foreach (var m in materialClones) m.SetFloat("_DebugMode", spec.debug);
            expectedCamera = CameraHash();
            if (!groupCamera.TryGetValue(spec.cameraGroup, out var previous))
            {
                groupCamera.Add(spec.cameraGroup, expectedCamera);
                groupRoi.Add(spec.cameraGroup, ProjectedBounds(rendererBackups.Single(b => IsFace(b.renderer)).renderer.bounds));
                if (spec.cameraGroup == "portrait") report.portraitCamera = CameraRecord();
            }
            else if (previous != expectedCamera) throw new InvalidDataException("Camera differs within a fixed group.");
            caseEndpoints = Endpoints(); ticks = 0;
        }
        static void Tick()
        {
            try
            {
                // Two completed update intervals precede the sole camera request on the third Editor update.
                if (++ticks < 3) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                CaptureCase(cases[caseIndex]);
                if (++caseIndex == cases.Count) { BuildComparisons(); report.captured = true; Finish(null); return; }
                Configure(cases[caseIndex]); EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception e) { Finish(e); }
        }
        static void CaptureCase(CaseSpec spec)
        {
            CheckPose(); if (CameraHash() != expectedCamera) throw new InvalidDataException("Camera changed during synchronization waits.");
            foreach (var frame in Object.FindObjectsByType<EndfieldSkinReferenceFrame>(FindObjectsSortMode.None)) frame.Apply();
            foreach (var frame in Object.FindObjectsByType<EndfieldHairReferenceFrame>(FindObjectsSortMode.None)) frame.Apply();
            foreach (var p in publishers) p.publisher.Apply(camera);
            var item = new Capture { spec = spec, width = spec.cameraGroup == "portrait" ? Size : Mathf.Max(1, Mathf.RoundToInt(Size * camera.aspect)), height = Size,
                editorUpdates = ticks, poseBefore = PoseHash(), cameraBefore = CameraHash(), camera = CameraRecord(), fixedFaceViewportRoi = groupRoi[spec.cameraGroup],
                renderers = rendererBackups.Select(b => RendererRecord(b.renderer)).ToArray(), publication = PublicationRecords(), endpointsBefore = Endpoints() };
            item.visibilityUnchanged = rendererBackups.All(b => b.renderer.enabled == b.enabled && b.renderer.gameObject.activeInHierarchy == b.active);
            item.receiveUnchanged = rendererBackups.All(b => b.renderer.receiveShadows == b.receive);
            item.castsAsSpecified = rendererBackups.All(b => b.renderer.shadowCastingMode == (IsVisor(b.renderer) && !spec.visorCast ? ShadowCastingMode.Off : b.cast));
            if (!item.visibilityUnchanged || !item.receiveUnchanged || !item.castsAsSpecified) throw new InvalidDataException("Renderer isolation state changed.");
            foreach (var pub in item.publication)
                if (pub.state.x != 1 || pub.forcedScene.x != (spec.forced ? 1 : 0) || (spec.forced && pub.forcedScene.y != 1))
                    throw new InvalidDataException("Profile was not published to target renderer: " + pub.renderer);
            var rt = new RenderTexture(item.width, item.height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = 1, name = spec.name };
            var read = new Texture2D(item.width, item.height, TextureFormat.RGBAFloat, false, true);
            Texture2D png = null; var previous = RenderTexture.active;
            try
            {
                if (!rt.Create()) throw new InvalidOperationException("RGBA32F render target could not be created.");
                item.renderTargetFormat = rt.graphicsFormat.ToString();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                item.submitRequests = 1; report.totalSubmitRequests++;
                var shadow = Shader.GetGlobalTexture("_MainLightShadowmapTexture");
                item.mainShadowmap = TextureIdentity(shadow); item.mainShadowmapWidth = shadow == null ? 0 : shadow.width; item.mainShadowmapHeight = shadow == null ? 0 : shadow.height;
                item.mainShadowmapFormat = shadow is RenderTexture sr ? sr.depthStencilFormat.ToString() : "not a RenderTexture / unavailable";
                RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, item.width, item.height), 0, 0); read.Apply();
                var colors = read.GetPixels(); pixelsByCase.Add(spec.name, colors);
                item.minimumRgba = Enumerable.Repeat(float.PositiveInfinity, 4).ToArray(); item.maximumRgba = Enumerable.Repeat(float.NegativeInfinity, 4).ToArray();
                item.faceMinimumRgba = Enumerable.Repeat(float.PositiveInfinity, 4).ToArray(); item.faceMaximumRgba = Enumerable.Repeat(float.NegativeInfinity, 4).ToArray();
                for (int i = 0; i < colors.Length; i++)
                {
                    Color c = colors[i]; bool face = InRoi(i, item.width, item.height, item.fixedFaceViewportRoi); if (face) item.faceRoiPixels++;
                    if (c.r > .99f && c.b > .99f && c.g < .01f) item.magentaPixels++;
                    for (int j = 0; j < 4; j++)
                    {
                        float v = c[j]; if (float.IsNaN(v) || float.IsInfinity(v)) { item.nonfiniteComponents++; continue; }
                        item.finiteComponents++; item.minimumRgba[j] = Mathf.Min(item.minimumRgba[j], v); item.maximumRgba[j] = Mathf.Max(item.maximumRgba[j], v);
                        if (face) { item.faceMinimumRgba[j] = Mathf.Min(item.faceMinimumRgba[j], v); item.faceMaximumRgba[j] = Mathf.Max(item.faceMaximumRgba[j], v); }
                    }
                }
                string stem = Path.Combine(report.output, spec.name);
                using (var writer = new BinaryWriter(File.Create(stem + ".rgba32f"))) foreach (var c in colors) { writer.Write(c.r); writer.Write(c.g); writer.Write(c.b); writer.Write(c.a); }
                item.raw = Stamp(stem + ".rgba32f"); File.WriteAllBytes(stem + ".exr", read.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat)); item.exr = Stamp(stem + ".exr");
                png = new Texture2D(item.width, item.height, TextureFormat.RGB24, false);
                png.SetPixels(colors.Select(c => new Color(Mathf.LinearToGammaSpace(c.r), Mathf.LinearToGammaSpace(c.g), Mathf.LinearToGammaSpace(c.b), 1)).ToArray()); png.Apply();
                File.WriteAllBytes(stem + ".png", png.EncodeToPNG()); item.gammaPng = Stamp(stem + ".png");
                item.poseAfter = PoseHash(); item.cameraAfter = CameraHash(); item.endpointsAfter = Endpoints();
                item.visibilityUnchanged &= rendererBackups.All(b => b.renderer.enabled == b.enabled && b.renderer.gameObject.activeInHierarchy == b.active);
                item.receiveUnchanged &= rendererBackups.All(b => b.renderer.receiveShadows == b.receive);
                item.castsAsSpecified &= rendererBackups.All(b => b.renderer.shadowCastingMode == (IsVisor(b.renderer) && !spec.visorCast ? ShadowCastingMode.Off : b.cast));
                item.poseUnchanged = item.poseBefore == report.savedPose && item.poseAfter == report.savedPose;
                item.cameraUnchanged = item.cameraBefore == expectedCamera && item.cameraAfter == expectedCamera;
                item.endpointsUnchanged = Same(item.endpointsBefore, item.endpointsAfter) && Same(caseEndpoints, item.endpointsBefore);
                report.captures.Add(item); WriteReport();
                if (!item.poseUnchanged || !item.cameraUnchanged || !item.endpointsUnchanged || !item.visibilityUnchanged || !item.receiveUnchanged || !item.castsAsSpecified)
                    throw new InvalidDataException("Pose, camera, renderer state or external RG endpoint changed across request.");
                if (item.nonfiniteComponents != 0 || item.magentaPixels != 0 || item.faceRoiPixels == 0) throw new InvalidDataException("Nonfinite/error-magenta/empty-face-ROI capture.");
                Debug.Log("ENDFIELD_FORCED_SHADOW CAPTURE " + spec.name);
            }
            finally
            {
                RenderTexture.active = previous; Object.DestroyImmediate(read); if (png != null) Object.DestroyImmediate(png); rt.Release(); Object.DestroyImmediate(rt);
            }
        }
        static void BuildComparisons()
        {
            Compare(0, 1); Compare(1, 2); Compare(0, 3); Compare(3, 2); Compare(4, 5, true); Compare(6, 7); Compare(8, 9);
            if (!report.comparisons.Single(c => c.hasEqualityExpectation).equalityPassed) throw new InvalidDataException("Debug9 A/B changed when only the material forced-scene switch changed.");
        }
        static void Compare(int ai, int bi, bool equal = false)
        {
            var a = report.captures[ai]; var b = report.captures[bi];
            if (a.width != b.width || a.height != b.height || a.cameraBefore != b.cameraBefore || a.poseBefore != b.poseBefore) throw new InvalidDataException("Comparison lacks identical camera/pose.");
            var ac = pixelsByCase[a.spec.name]; var bc = pixelsByCase[b.spec.name];
            var item = new Comparison { a = a.spec.name, b = b.spec.name, pixels = ac.Length, hasEqualityExpectation = equal, equalityTolerance = equal ? Debug9EqualityTolerance : 0 };
            double sum = 0, faceSum = 0;
            for (int i = 0; i < ac.Length; i++)
            {
                bool face = InRoi(i, a.width, a.height, a.fixedFaceViewportRoi); if (face) item.facePixels++;
                for (int c = 0; c < 4; c++)
                {
                    float e = Mathf.Abs(ac[i][c] - bc[i][c]); item.maxRgba = Mathf.Max(item.maxRgba, e);
                    if (c < 3) { sum += e; if (face) { faceSum += e; item.faceMaxRgb = Mathf.Max(item.faceMaxRgb, e); } }
                }
            }
            item.meanRgb = (float)(sum / (ac.Length * 3)); item.faceMeanRgb = item.facePixels == 0 ? 0 : (float)(faceSum / (item.facePixels * 3));
            item.equalityPassed = !equal || item.maxRgba <= Debug9EqualityTolerance; report.comparisons.Add(item);
        }
        static void FreezeInputs(Renderer[] renderers, EndfieldIlluminationPublisher[] pubs)
        {
            foreach (var r in renderers) foreach (var m in r.sharedMaterials.Where(m => m != null)) Freeze(AssetDatabase.GetAssetPath(m));
            foreach (var p in pubs) Freeze(AssetDatabase.GetAssetPath(p.profile));
            foreach (var path in AssetDatabase.GetDependencies(ScenePath, true))
                if (new[] { ".unity", ".asset", ".mat", ".cs", ".shader", ".hlsl", ".compute", ".shadergraph", ".shadersubgraph" }.Contains(Path.GetExtension(path).ToLowerInvariant())) Freeze(path);
            foreach (var p in new[] { "Packages/manifest.json", "Packages/packages-lock.json", "ProjectSettings/GraphicsSettings.asset", "ProjectSettings/QualitySettings.asset", "ProjectSettings/ProjectSettings.asset" }) Freeze(p);
            foreach (string p in Directory.GetFiles("ProjectSettings", "Endfield*.json")) Freeze(p);
            string own = Directory.GetFiles("Assets", "EndfieldForcedShadowPreviewCapture.cs", SearchOption.AllDirectories).Single();
            foreach (var p in Directory.GetFiles(Path.GetDirectoryName(own), "*.cs")) Freeze(p);
            var packages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var shader in renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.shader).Distinct())
            {
                string path = AssetDatabase.GetAssetPath(shader); if (string.IsNullOrEmpty(path)) continue;
                Freeze(path); var package = PackageInfo.FindForAssetPath(path);
                if (package != null) packages.Add(package.resolvedPath); else packages.Add(Path.GetDirectoryName(Path.GetFullPath(path)));
            }
            var urp = PackageInfo.FindForAssembly(typeof(UniversalRenderPipelineAsset).Assembly); if (urp != null) packages.Add(urp.resolvedPath);
            var core = PackageInfo.GetAllRegisteredPackages().FirstOrDefault(p => p.name == "com.unity.render-pipelines.core"); if (core != null) packages.Add(core.resolvedPath);
            // Source superset retains active material packages plus actual URP/Core HLSL and runtime publication/pipeline code.
            foreach (var root in packages) foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                if (extension == ".hlsl" || extension == ".shader" || extension == ".compute" || extension == ".cginc" || extension == ".cs" && file.Replace('\\', '/').Contains("/Runtime/")) Freeze(file);
            }
        }
        static string Resolve(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FileNotFoundException("A required input has no asset/file path.");
            path = path.Replace('\\', '/');
            if (File.Exists(path)) return Path.GetFullPath(path);
            if (path.StartsWith("Packages/", StringComparison.Ordinal))
            {
                var p = PackageInfo.FindForAssetPath(path); if (p == null) throw new FileNotFoundException("Cannot resolve package input: " + path);
                return Path.GetFullPath(Path.Combine(p.resolvedPath, path.Substring(p.assetPath.Length).TrimStart('/')));
            }
            return Path.GetFullPath(path);
        }
        static void Freeze(string path)
        {
            string full = Resolve(path); if (frozen.ContainsKey(full)) return;
            if (!File.Exists(full)) throw new FileNotFoundException("Required evidence input missing.", full);
            var item = Stamp(full); string slot = frozen.Count.ToString("D4", CultureInfo.InvariantCulture) + "-" + Path.GetFileName(full);
            string destination = Path.Combine(report.output, "frozen-inputs", slot); Directory.CreateDirectory(Path.GetDirectoryName(destination)); File.Copy(full, destination, false);
            item.snapshotPath = destination; item.snapshotSha256 = HashFile(destination);
            if (item.snapshotSha256 != item.sha256) throw new InvalidDataException("Input changed during snapshot: " + full);
            frozen.Add(full, item); report.inputs.Add(item);
            string meta = full + ".meta"; if (!full.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) && File.Exists(meta)) Freeze(meta);
        }
        static FileStamp Stamp(string path) { path = Path.GetFullPath(path); return new FileStamp { path = path, sha256 = HashFile(path), bytes = new FileInfo(path).Length }; }
        static string HashFile(string path) { using (var hash = SHA256.Create()) using (var file = File.OpenRead(path)) return Hex(hash.ComputeHash(file)); }
        static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "");
        static string HashText(string value) { using (var hash = SHA256.Create()) return Hex(hash.ComputeHash(Encoding.UTF8.GetBytes(value))); }
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        static bool IsVisor(Renderer r) => r.name.Contains("cloth_03_lod0");
        static bool IsFace(Renderer r) => r.name.Contains("face_01_lod0");
        static bool Under(string path, string root) => (path.TrimEnd('\\', '/') + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        static float[] Matrix(Matrix4x4 m) => Enumerable.Range(0, 16).Select(i => m[i]).ToArray();
        static CameraState CameraRecord() => new CameraState { position = camera.transform.position, rotation = camera.transform.rotation, localScale = camera.transform.localScale,
            aspect = camera.aspect, fov = camera.fieldOfView, near = camera.nearClipPlane, far = camera.farClipPlane, orthographic = camera.orthographic,
            allowHDR = camera.allowHDR, allowMSAA = camera.allowMSAA, rect = camera.rect, view = Matrix(camera.worldToCameraMatrix), projection = Matrix(camera.projectionMatrix) };
        static void RestoreCamera()
        {
            camera.CopyFrom(cameraBackup); camera.transform.SetPositionAndRotation(cameraBackup.transform.position, cameraBackup.transform.rotation);
            camera.transform.localScale = cameraBackup.transform.localScale;
        }
        static string CameraHash() => HashText(JsonUtility.ToJson(CameraRecord()));
        static string PoseHash()
        {
            using (var memory = new MemoryStream())
            {
                using (var writer = new BinaryWriter(memory, Encoding.UTF8, true)) foreach (var p in pose)
                {
                    if (p.transform == null) throw new InvalidDataException("A saved pose Transform was destroyed.");
                    writer.Write(PathOf(p.transform)); var t = p.transform;
                    foreach (float f in new[] { t.localPosition.x, t.localPosition.y, t.localPosition.z, t.localRotation.x, t.localRotation.y, t.localRotation.z, t.localRotation.w, t.localScale.x, t.localScale.y, t.localScale.z }) writer.Write(f);
                }
                using (var hash = SHA256.Create()) return Hex(hash.ComputeHash(memory.ToArray()));
            }
        }
        static void CheckPose() { if (PoseHash() != report.savedPose) throw new InvalidDataException("Saved scene pose changed; no animation sample/reset is allowed."); }
        static RendererState RendererRecord(Renderer r) => new RendererState { path = PathOf(r.transform), castingMode = r.shadowCastingMode.ToString(), enabled = r.enabled,
            activeInHierarchy = r.gameObject.activeInHierarchy, receiveShadows = r.receiveShadows, visor = IsVisor(r), helper = r.name.Contains("cloth_05_lod0"),
            materialPaths = rendererBackups.Single(b => b.renderer == r).materials.Select(m => m == null ? "<null>" : AssetDatabase.GetAssetPath(m)).ToArray(),
            shadowPassEnabled = r.sharedMaterials.Select(m => m != null && m.GetShaderPassEnabled("ShadowCaster")).ToArray() };
        static Publication[] PublicationRecords()
        {
            return publishers.SelectMany(p => p.publisher.targetRenderers ?? Array.Empty<Renderer>()).Where(r => r != null).Distinct().Select(r =>
            { var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b); return new Publication { renderer = PathOf(r.transform), state = b.GetVector("_EndfieldIlluminationState"), forcedScene = b.GetVector("_EndfieldForcedSceneShadow") }; }).ToArray();
        }
        static void RestoreAndVerifyPropertyBlocks()
        {
            // Restore complete snapshots, including foreign properties. Null removes the original empty overrides.
            foreach (var b in rendererBackups) if (b.renderer != null)
            {
                b.renderer.SetPropertyBlock(b.block.isEmpty ? null : b.block);
                for (int index = 0; index < b.indexBlocks.Length; index++)
                    b.renderer.SetPropertyBlock(b.indexBlocks[index].isEmpty ? null : b.indexBlocks[index], index);
            }
            foreach (var b in rendererBackups)
            {
                report.propertyBlockRestores.Add(VerifyPropertyBlock(b, -1, b.block));
                for (int index = 0; index < b.indexBlocks.Length; index++)
                    report.propertyBlockRestores.Add(VerifyPropertyBlock(b, index, b.indexBlocks[index]));
            }
            report.propertyBlocksRestored = report.propertyBlockRestores.Count == rendererBackups.Sum(b => 1 + b.indexBlocks.Length)
                && report.propertyBlockRestores.All(b => b.restored);
        }
        static PropertyBlockRestore VerifyPropertyBlock(RendererBackup backup, int index, MaterialPropertyBlock expected)
        {
            var item = new PropertyBlockRestore { renderer = backup.path, materialIndex = index, expectedEmpty = expected.isEmpty };
            if (backup.renderer == null) { item.mismatches.Add("Renderer was destroyed; property block could not be read back."); return item; }
            var actual = new MaterialPropertyBlock();
            if (index < 0) backup.renderer.GetPropertyBlock(actual); else backup.renderer.GetPropertyBlock(actual, index);
            item.actualEmpty = actual.isEmpty; item.emptyStateRestored = item.actualEmpty == item.expectedEmpty;
            if (!item.emptyStateRestored) item.mismatches.Add("Empty state differs.");
            int initialMismatches = item.mismatches.Count;
            foreach (string name in KnownBlockVectors)
            {
                item.knownPropertiesChecked++;
                if (VerifyPropertyPresence(expected, actual, name, expected.HasVector(name), actual.HasVector(name), "vector", item)
                    && !expected.GetVector(name).Equals(actual.GetVector(name))) item.mismatches.Add(name + ": vector value differs.");
            }
            foreach (string name in KnownBlockFloats)
            {
                item.knownPropertiesChecked++;
                if (VerifyPropertyPresence(expected, actual, name, expected.HasFloat(name), actual.HasFloat(name), "float", item)
                    && !expected.GetFloat(name).Equals(actual.GetFloat(name))) item.mismatches.Add(name + ": float value differs.");
            }
            foreach (string name in KnownBlockTextures)
            {
                item.knownPropertiesChecked++;
                if (VerifyPropertyPresence(expected, actual, name, expected.HasTexture(name), actual.HasTexture(name), "texture", item)
                    && expected.GetTexture(name) != actual.GetTexture(name)) item.mismatches.Add(name + ": texture reference differs.");
            }
            item.knownPropertiesRestored = item.mismatches.Count == initialMismatches;
            item.restored = item.emptyStateRestored && item.knownPropertiesRestored;
            return item;
        }
        static bool VerifyPropertyPresence(MaterialPropertyBlock expected, MaterialPropertyBlock actual, string name,
            bool expectedType, bool actualType, string type, PropertyBlockRestore item)
        {
            bool expectedPresent = expected.HasProperty(name), actualPresent = actual.HasProperty(name);
            if (expectedPresent != actualPresent) item.mismatches.Add(name + ": presence differs.");
            if (expectedType != actualType) item.mismatches.Add(name + ": " + type + " type presence differs.");
            if (expectedPresent && !expectedType) item.mismatches.Add(name + ": baseline has an unsupported type for the known " + type + " property; value equality is unverified.");
            return expectedType && actualType;
        }
        static Rect ProjectedBounds(Bounds b)
        {
            Vector2 min = Vector2.one * float.PositiveInfinity, max = Vector2.one * float.NegativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var p = camera.WorldToViewportPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                if (p.z <= 0) throw new InvalidDataException("Face bounds crosses/behind capture camera.");
                min = Vector2.Min(min, p); max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(Mathf.Clamp01(min.x), Mathf.Clamp01(min.y), Mathf.Clamp01(max.x), Mathf.Clamp01(max.y));
        }
        static bool InRoi(int i, int width, int height, Rect r) => r.Contains(new Vector2((i % width + .5f) / width, (i / width + .5f) / height));
        static string TextureIdentity(Texture t) => t == null ? "<null>" : t.GetInstanceID() + ":" + t.name + ":" + t.width + "x" + t.height;
        static EndpointState Endpoints() => new EndpointState { nativeRgValid = Shader.GetGlobalFloat(EndfieldExternalInputs.NativeShadowMaskValid), hairTValid = Shader.GetGlobalFloat(EndfieldExternalInputs.HairTShadowInputsValid),
            secondaryValid = Shader.GetGlobalFloat(EndfieldExternalInputs.SecondaryCharacterShadowValid), externalFlags = Shader.GetGlobalVector(EndfieldExternalInputs.Flags), punctualResources = Shader.GetGlobalVector(EndfieldExternalInputs.PunctualResources),
            nativeRgTexture = TextureIdentity(Shader.GetGlobalTexture(EndfieldExternalInputs.NativeShadowMask)), hairTTexture = TextureIdentity(Shader.GetGlobalTexture(EndfieldExternalInputs.HairTShadowInputs)), secondaryTexture = TextureIdentity(Shader.GetGlobalTexture(EndfieldExternalInputs.SecondaryCharacterShadow)) };
        static bool Same(EndpointState a, EndpointState b) => JsonUtility.ToJson(a) == JsonUtility.ToJson(b);
        static void SaveGlobals()
        {
            foreach (string name in new[] { "_EndfieldIlluminationScreenMaskValid", "_EndfieldHairTShadowInputsValid", "_EndfieldSecondaryCharacterShadowValid" }) globals.Add(new GlobalBackup { name = name, scalar = Shader.GetGlobalFloat(name) });
            foreach (string name in new[] { "_EndfieldExternalFlags", "_EndfieldPunctualResources" }) globals.Add(new GlobalBackup { name = name, vector = Shader.GetGlobalVector(name) });
            foreach (string name in new[] { "_EndfieldIlluminationScreenShadowMask", "_EndfieldHairTShadowInputs", "_EndfieldSecondaryCharacterShadow" }) globals.Add(new GlobalBackup { name = name, texture = Shader.GetGlobalTexture(name) });
        }
        static void RestoreGlobals()
        {
            for (int i = 0; i < globals.Count; i++) { var g = globals[i]; if (i < 3) Shader.SetGlobalFloat(g.name, g.scalar); else if (i < 5) Shader.SetGlobalVector(g.name, g.vector); else Shader.SetGlobalTexture(g.name, g.texture); }
        }
        static void LogMessage(string message, string stack, LogType type)
        {
            if (report != null && (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)) report.errors.Add(type + ": " + message + "\n" + stack);
        }
        static void WriteReport() => File.WriteAllText(Path.Combine(report.output, "forced-scene-shadow-preview.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
        static void ResetCollections()
        {
            rendererBackups.Clear(); publishers.Clear(); pose.Clear(); materialClones.Clear(); cases.Clear(); pixelsByCase.Clear(); groupRoi.Clear(); groupCamera.Clear(); frozen.Clear(); globals.Clear();
            animators = null; animatorEnabled = null; camera = null; cameraBackup = null; asyncCaptured = false; changedSceneState = false;
        }
        static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            try
            {
                if (changedSceneState)
                {
                    foreach (var p in publishers) if (p.publisher != null) p.publisher.profile = p.original;
                    foreach (var b in rendererBackups) if (b.renderer != null) { b.renderer.sharedMaterials = b.materials; b.renderer.shadowCastingMode = b.cast; b.renderer.enabled = b.enabled; b.renderer.receiveShadows = b.receive; }
                    if (camera != null && cameraBackup != null) RestoreCamera();
                    if (animators != null) for (int i = 0; i < animators.Length; i++) if (animators[i] != null) animators[i].enabled = animatorEnabled[i];
                    report.restoredPose = PoseHash(); report.poseRestored = report.restoredPose == report.savedPose;
                    // Repair unexpected drift after a failure without promoting it to a passing pose observation.
                    if (!report.poseRestored) foreach (var p in pose) if (p.transform != null) { p.transform.localPosition = p.position; p.transform.localRotation = p.rotation; p.transform.localScale = p.scale; }
                    RestoreAndVerifyPropertyBlocks();
                    report.cameraRestored = CameraHash() == HashText(JsonUtility.ToJson(report.savedCamera));
                    report.renderersRestored = rendererBackups.All(b => b.renderer != null && b.renderer.shadowCastingMode == b.cast && b.renderer.enabled == b.enabled
                        && b.renderer.gameObject.activeInHierarchy == b.active && b.renderer.receiveShadows == b.receive && b.renderer.sharedMaterials.SequenceEqual(b.materials));
                    report.profilesRestored = publishers.All(p => p.publisher != null && p.publisher.profile == p.original && JsonUtility.ToJson(p.original, true) == p.originalJson);
                }
                RestoreGlobals();
                if (report != null) { report.finalEndpoints = Endpoints(); report.endpointsRestored = report.initialEndpoints == null || Same(report.initialEndpoints, report.finalEndpoints); }
                foreach (var m in materialClones) if (m != null) Object.DestroyImmediate(m);
                foreach (var p in publishers) if (p.clone != null) Object.DestroyImmediate(p.clone);
                if (cameraBackup != null) Object.DestroyImmediate(cameraBackup.gameObject);
                if (asyncCaptured) ShaderUtil.allowAsyncCompilation = previousAsync;
                if (report != null)
                {
                    foreach (var input in report.inputs) { input.afterSha256 = File.Exists(input.path) ? HashFile(input.path) : "<missing>"; input.unchanged = input.afterSha256 == input.sha256; }
                    report.filesUnchanged = report.inputs.All(i => i.unchanged); report.sceneDirtyAfterRestore = UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty;
                    report.completedUtc = DateTime.UtcNow.ToString("O"); report.error = error?.ToString() ?? "";
                    report.completed = error == null && report.errors.Count == 0 && report.captured && report.captures.Count == report.expectedCaptures && report.totalSubmitRequests == report.expectedCaptures
                        && report.filesUnchanged && report.poseRestored && report.cameraRestored && report.renderersRestored && report.propertyBlocksRestored && report.profilesRestored && report.endpointsRestored;
                    if (!report.completed && error == null) report.error = "Cleanup/input/error-log/pose/camera/renderer/property-block invariant failed; inspect report.";
                    WriteReport();
                }
            }
            catch (Exception cleanup) { error = error ?? cleanup; if (report != null) { report.error = error.ToString(); report.completed = false; WriteReport(); } Debug.LogException(cleanup); }
            Application.logMessageReceived -= LogMessage;
            bool complete = report != null && report.completed; string output = report?.output;
            if (error != null) Debug.LogException(error); else Debug.Log("ENDFIELD_FORCED_SHADOW " + (complete ? "COMPLETE " : "FAILED ") + output);
            report = null; pixelsByCase.Clear();
            if (Application.isBatchMode) EditorApplication.Exit(complete ? 0 : 1);
        }
    }
}
