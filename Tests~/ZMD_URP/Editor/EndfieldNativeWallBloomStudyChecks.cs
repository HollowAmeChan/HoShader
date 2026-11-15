using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Independent integration of the saved original-wall study and the validated native post graph.</summary>
    public static class EndfieldNativeWallBloomStudyChecks
    {
        const string OriginalScene = "Assets/EndfieldPreview/EndministratorCapture061736.unity";
        const int Width = 2560, Height = 1600;
#pragma warning disable CS0649
        [Serializable] sealed class StudyEvidence { public string schema, studyScene, studySceneSha256; public bool passed, reloadedBinderReady; }
#pragma warning restore CS0649
        [Serializable] sealed class FileId { public string path, sha256; }
        [Serializable] sealed class FileProof { public string path, before, after; public bool unchanged; }
        [Serializable] sealed class ObjectProof { public string name, type, beforeJson, afterJson; public bool beforeDirty, afterDirty, temporaryDirtyCleared, unchanged; }
        [Serializable] sealed class TextureId { public string path, sha256, format; public int width, height, bytes, rowPitch, nonfiniteComponents; }
        [Serializable] sealed class Frame
        {
            public string control, label; public int candidate; public bool stateRestored;
            public TextureId source, encoded, presentation; public List<TextureId> bloomStages = new List<TextureId>();
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-wall-bloom-study-v2", output, spec, specSha256, evidence, evidenceSha256, scene, sceneSha256, unity, device, api, error;
            public string boundary = "Saved original-wall mesh/BC7/rawCB study plus current character HDR -> FP16 -> native17-stage Bloom -> original352/LUT candidates. Controlled fixed camera/sampler/raster; no floor/AO/DoF/TAA, original game pixels, LUT winner or native raster parity acceptance.";
            public bool passed, reloadedBinderReady, halfTransportPassed, allAssetsUnchanged, assetSetUnchanged, implementationsUnchanged, setupRestored, sameHdrAcrossCandidates, sameBloomAcrossCandidates, differentEncodedCandidates;
            public bool sceneDirtyBefore, sceneDirtyAfter, boundsRestored;
            public int halfTransportTexels, checkedAssets, actorPixels, backgroundPixels, backgroundFailures, protectedActorPixels, compositeDifferentFromWallPixels, wallPixelsFromEmpty, visibleWallBackgroundPixels, punctualLights, unshadowedRimLights;
            public float cameraAspect, cameraFov; public Vector3 cameraPosition, cameraForward;
            public Bounds wallBoundsBefore, wallBoundsAfter;
            public List<FileId> implementations = new List<FileId>(); public List<FileProof> assets = new List<FileProof>(); public List<ObjectProof> objects = new List<ObjectProof>(); public List<Frame> frames = new List<Frame>();
        }
        public static void Run()
        {
            var report = new Report { unity = Application.unityVersion, device = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString() };
            bool ownsOutput = false; Dictionary<string, string> assets = null; EndfieldNativeBloomDisplaySession session = null; Setup setup = null;
            try
            {
                Need(Application.isBatchMode && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear, "Require hidden D3D11 Linear batch.");
                var args = Environment.GetCommandLineArgs(); report.output = Arg(args, "-endfieldWallBloomOutput"); report.spec = Arg(args, "-endfieldWallBloomSpec"); report.evidence = Arg(args, "-endfieldWallBloomSceneEvidence");
                Need(!File.Exists(report.output) && !Directory.Exists(report.output), "Keep previous integration evidence unchanged."); Directory.CreateDirectory(report.output); ownsOutput = true;
                report.evidenceSha256 = Hash(report.evidence); report.specSha256 = Hash(report.spec);
                var evidence = JsonUtility.FromJson<StudyEvidence>(File.ReadAllText(report.evidence));
                Need(evidence != null && evidence.schema == "endfield-native-wall-scene-study-v1" && evidence.passed && evidence.reloadedBinderReady, "Require a successful saved original-wall scene study.");
                report.scene = evidence.studyScene.Replace('\\', '/'); Need(report.scene.StartsWith("Assets/EndfieldStudies/", StringComparison.Ordinal) && !report.scene.Contains(".."), "Only use a separate saved study scene.");
                report.sceneSha256 = Hash(report.scene); Need(report.sceneSha256 == evidence.studySceneSha256, "The saved scene differs from its integration evidence.");
                assets = SourceFiles(report.scene).ToDictionary(Path.GetFullPath, Hash, StringComparer.OrdinalIgnoreCase); report.checkedAssets = assets.Count;
                report.assets = assets.Select(x => new FileProof { path = x.Key, before = x.Value }).ToList();
                RecordImplementations(report);
                EditorSceneManager.OpenScene(report.scene);
                var camera = Camera.main; var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>(); var wall = Object.FindFirstObjectByType<EndfieldNativeWallSceneStudy>();
                Need(camera != null && controls != null && controls.animator != null && controls.previewCamera == camera && controls.sourceOverview != null && controls.sourceOverview.targetCamera == camera
                    && controls.sourceOverview.useCapturedPose && controls.sourceOverview.capturedPoseAvailable && wall != null && wall.Ready && wall.fixedCamera == camera, "Reloaded real actor/captured camera/native wall binder required.");
                report.reloadedBinderReady = true;
                var actors = controls.animator.GetComponentsInChildren<Renderer>(true); Need(actors.OfType<SkinnedMeshRenderer>().Any(x => x.enabled && x.sharedMesh != null && x.sharedMesh.vertexCount > 1000), "Real skinned character required.");
                var publisher = Object.FindFirstObjectByType<HoShader.ZMDURP.EndfieldPunctualPublisher>(); Need(publisher != null && publisher.disableRimShadowOcclusionForPreview, "Use the explicit unshadowed source-Rim study.");
                Need(actors.All(x => x.shadowCastingMode == ShadowCastingMode.Off) && Object.FindObjectsByType<Light>(FindObjectsSortMode.None).All(x => x.shadows == LightShadows.None), "Defer all cast shadows.");
                var other = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(x => x.enabled && x.gameObject.activeInHierarchy && x != wall.WallRenderer && !actors.Contains(x)).ToArray(); Need(other.Length == 0, "Unexpected enabled stage geometry.");
                setup = new Setup(camera, controls, actors, wall.WallRenderer, report);
                controls.animator.enabled = false; controls.enabled = false; controls.sourceOverview.enabled = false; controls.sourceOverview.Apply(1.6f); wall.KeepVisibleForFixedCamera();
                report.cameraAspect = camera.aspect; report.cameraFov = camera.fieldOfView; report.cameraPosition = camera.transform.position; report.cameraForward = camera.transform.forward;
                Need(Mathf.Abs(camera.aspect - 1.6f) <= 1e-5f && Mathf.Abs(camera.fieldOfView - 22.169836f) <= 2e-5f, "Keep the captured aspect/FOV contract.");
                var profile = EndfieldNativeDisplayImport.Prepare(report.output); session = new EndfieldNativeBloomDisplaySession(profile, report.spec);
                report.halfTransportPassed = session.InputTransportCalibrationPassed; report.halfTransportTexels = session.InputTransportCalibrationTexels;
                var sources = new Dictionary<string, byte[]>(); bool[] actorEnabled = actors.Select(x => x.enabled).ToArray();
                for (int group = 0; group < 5; group++)
                {
                    string control = new[] { "empty", "wall-only", "actor-only", "composite", "composite-alternate-lut" }[group]; int candidate = group == 4 ? 1 : 0;
                    for (int i = 0; i < actors.Length; i++) actors[i].enabled = group >= 2 && actorEnabled[i]; wall.WallRenderer.enabled = group == 1 || group >= 3;
                    wall.KeepVisibleForFixedCamera(); session.Render(camera, candidate);
                    var frame = new Frame { control = control, candidate = candidate, label = session.CandidateLabel, stateRestored = session.SourceStateRestored }; report.frames.Add(frame);
                    frame.source = Save(report.output, control + "-source.rgba16f", session.NativeInput); sources.Add(control, File.ReadAllBytes(frame.source.path));
                    frame.encoded = Save(report.output, control + "-encoded.rgba32f", session.EncodedOutput); frame.presentation = Save(report.output, control + "-presentation.rgba8-srgb", session.PresentationOutput);
                    if (group >= 3) for (int i = 0; i < session.BloomStages.Count; i++) frame.bloomStages.Add(Save(report.output, control + "-stage" + i.ToString("D2") + ".r11g11b10", session.BloomStages[i]));
                    Need(session.SourceStateRestored, "Post session did not restore camera/active target.");
                }
                CompareSources(sources, report);
                report.punctualLights = publisher.LastPublishedCount; report.unshadowedRimLights = publisher.LastPreviewUnshadowedRimCount;
                report.sameHdrAcrossCandidates = report.frames[3].source.sha256 == report.frames[4].source.sha256;
                report.sameBloomAcrossCandidates = report.frames[3].bloomStages.Select(x => x.sha256).SequenceEqual(report.frames[4].bloomStages.Select(x => x.sha256));
                report.differentEncodedCandidates = report.frames[3].encoded.sha256 != report.frames[4].encoded.sha256;
                setup.Dispose(); report.setupRestored = setup.Restored;
                RecordAssetRestoration(report);
                report.implementationsUnchanged = report.implementations.All(x => Hash(x.path) == x.sha256);
                report.passed = report.reloadedBinderReady && report.halfTransportPassed && report.halfTransportTexels == 221 && report.setupRestored && report.allAssetsUnchanged && report.assetSetUnchanged && report.implementationsUnchanged
                    && report.punctualLights == 12 && report.unshadowedRimLights == 2 && report.wallPixelsFromEmpty > 1000 && report.visibleWallBackgroundPixels > 1000 && report.actorPixels > 1000 && report.backgroundPixels > 1000 && report.backgroundFailures == 0 && report.protectedActorPixels > 1000 && report.compositeDifferentFromWallPixels > 1000
                    && report.sameHdrAcrossCandidates && report.sameBloomAcrossCandidates && report.differentEncodedCandidates && report.frames.All(x => x.stateRestored) && report.frames.Skip(3).All(x => x.bloomStages.Count == 17);
                Need(report.passed, "Original-wall/native-post integration controls failed.");
            }
            catch (Exception error) { report.passed = false; report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                session?.Dispose(); setup?.Dispose();
                if (setup != null) { report.setupRestored = setup.Restored; report.passed &= setup.Restored; }
                if (assets != null) { RecordAssetRestoration(report); report.passed &= report.allAssetsUnchanged && report.assetSetUnchanged; }
                if (ownsOutput) File.WriteAllText(Path.Combine(report.output, "native-wall-bloom-study.json"), JsonUtility.ToJson(report, true));
                if (File.Exists(OriginalScene)) EditorSceneManager.OpenScene(OriginalScene);
                Debug.Log("ENDFIELD_NATIVE_WALL_BLOOM_STUDY " + (report.passed ? "PASS " : "FAIL ") + report.output);
                EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }
        static IEnumerable<string> SourceFiles(string scene) => Directory.GetFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Path.GetDirectoryName(scene), "*", SearchOption.AllDirectories))
            .Concat(Directory.GetFiles(Path.GetDirectoryName(EndfieldNativeDisplayImport.ProfileAsset), "*", SearchOption.AllDirectories))
            .Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase);
        static void RecordAssetRestoration(Report report)
        {
            foreach (var proof in report.assets) { proof.after = File.Exists(proof.path) ? Hash(proof.path) : "missing"; proof.unchanged = proof.before == proof.after; }
            report.allAssetsUnchanged = report.assets.All(x => x.unchanged);
            report.assetSetUnchanged = report.assets.Select(x => x.path).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).SequenceEqual(SourceFiles(report.scene), StringComparer.OrdinalIgnoreCase);
        }
        static void RecordImplementations(Report report)
        {
            string repository = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
            string[] paths = { "Tests~/ZMD_URP/Editor/EndfieldNativeWallBloomStudyChecks.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplaySession.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeDisplaySession.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeDisplayImport.cs", "Tests~/ZMD_URP/Runtime/EndfieldNativeWallSceneStudy.cs", "Tests~/ZMD_URP/Runtime/EndfieldSourceOverviewCamera.cs", "Tests~/ZMD_URP/Shaders/EndfieldNativeMenuWallSceneStudy.shader", "ZMD_URP/Runtime/EndfieldNativeBloomGraph.cs", "ZMD_URP/Runtime/Shaders/EndfieldNativeBloom.compute", "ZMD_URP/Runtime/Shaders/EndfieldNativePost.shader", "ZMD_URP/Runtime/Shaders/EndfieldNativePostCore.hlsl" };
            foreach (string relative in paths)
            {
                string path = Path.Combine(repository, relative); string sha = Hash(path); report.implementations.Add(new FileId { path = path, sha256 = sha });
                if (relative.StartsWith("Tests~/ZMD_URP/Editor/", StringComparison.Ordinal)) Need(Hash(Path.Combine(Application.dataPath, "Editor", Path.GetFileName(path))) == sha, "Compiled Editor source differs: " + relative);
                if (relative.EndsWith("EndfieldNativeWallSceneStudy.cs", StringComparison.Ordinal)) Need(Hash(Path.Combine(Application.dataPath, "Scripts", Path.GetFileName(path))) == sha, "Compiled wall binder differs.");
                if (relative.EndsWith("EndfieldSourceOverviewCamera.cs", StringComparison.Ordinal)) Need(Hash(Path.Combine(Application.dataPath, Path.GetFileName(path))) == sha, "Compiled camera adapter differs.");
                if (relative.EndsWith("EndfieldNativeMenuWallSceneStudy.shader", StringComparison.Ordinal)) Need(Hash(Path.Combine(Path.GetDirectoryName(report.scene), "NativeWallSceneStudy.shader")) == sha, "Saved wall study shader differs.");
            }
        }
        static void CompareSources(Dictionary<string, byte[]> sources, Report report)
        {
            var empty = sources["empty"]; var wall = sources["wall-only"]; var actor = sources["actor-only"]; var composite = sources["composite"];
            for (int p = 0; p < Width * Height; p++)
            {
                bool actorChanged = false, sameBg = true, sameActor = true, differsWall = false, wallChanged = false;
                for (int c = 0; c < 3; c++) { int i = p * 8 + c * 2; ushort a = BitConverter.ToUInt16(actor, i), e = BitConverter.ToUInt16(empty, i), w = BitConverter.ToUInt16(wall, i), m = BitConverter.ToUInt16(composite, i); actorChanged |= a != e; sameBg &= m == w; sameActor &= m == a; differsWall |= m != w; wallChanged |= w != e; }
                if (wallChanged) report.wallPixelsFromEmpty++;
                if (actorChanged) { report.actorPixels++; if (sameActor) report.protectedActorPixels++; } else { report.backgroundPixels++; if (!sameBg) report.backgroundFailures++; if (wallChanged && sameBg) report.visibleWallBackgroundPixels++; }
                if (differsWall) report.compositeDifferentFromWallPixels++;
            }
        }
        sealed class Setup : IDisposable
        {
            readonly Camera camera; readonly EndfieldPreviewControls controls; readonly Renderer[] actors; readonly Renderer wall;
            readonly string cameraJson, transformJson; readonly float aspect; readonly Matrix4x4 projection, view; readonly bool animatorEnabled, controlsEnabled, overviewEnabled, wallEnabled; readonly bool[] enabled; bool disposed;
            readonly Report report; readonly List<Object> objects;
            public bool Restored { get; private set; }
            public Setup(Camera camera, EndfieldPreviewControls controls, Renderer[] actors, Renderer wall, Report report)
            {
                this.camera = camera; this.controls = controls; this.actors = actors; this.wall = wall; this.report = report;
                cameraJson = EditorJsonUtility.ToJson(camera); transformJson = EditorJsonUtility.ToJson(camera.transform); aspect = camera.aspect; projection = camera.projectionMatrix; view = camera.worldToCameraMatrix;
                animatorEnabled = controls.animator.enabled; controlsEnabled = controls.enabled; overviewEnabled = controls.sourceOverview.enabled; wallEnabled = wall.enabled; enabled = actors.Select(x => x.enabled).ToArray();
                report.wallBoundsBefore = wall.bounds; report.sceneDirtyBefore = camera.gameObject.scene.isDirty;
                objects = new Object[] { camera, camera.transform, controls.animator, controls, controls.sourceOverview, wall }.Concat(actors.Cast<Object>()).Distinct().ToList();
                report.objects = objects.Select(x => new ObjectProof { name = x.name, type = x.GetType().FullName, beforeJson = EditorJsonUtility.ToJson(x), beforeDirty = EditorUtility.IsDirty(x) }).ToList();
            }
            public void Dispose()
            {
                if (disposed) return;
                EditorJsonUtility.FromJsonOverwrite(transformJson, camera.transform); EditorJsonUtility.FromJsonOverwrite(cameraJson, camera);
                camera.aspect = aspect; if (!camera.projectionMatrix.Equals(projection)) camera.projectionMatrix = projection; if (!camera.worldToCameraMatrix.Equals(view)) camera.worldToCameraMatrix = view;
                controls.animator.enabled = animatorEnabled; controls.enabled = controlsEnabled; controls.sourceOverview.enabled = overviewEnabled; wall.enabled = wallEnabled;
                for (int i = 0; i < actors.Length; i++) actors[i].enabled = enabled[i];
                wall.bounds = report.wallBoundsBefore; report.wallBoundsAfter = wall.bounds; report.boundsRestored = report.wallBoundsBefore.Equals(report.wallBoundsAfter);
                for (int i = 0; i < objects.Count; i++)
                {
                    var value = objects[i]; var proof = report.objects[i]; proof.afterJson = EditorJsonUtility.ToJson(value);
                    // Clear only this checker's own temporary marker after exact serialized-data restoration.
                    if (!proof.beforeDirty && EditorUtility.IsDirty(value) && proof.beforeJson == proof.afterJson) { EditorUtility.ClearDirty(value); proof.temporaryDirtyCleared = true; }
                    proof.afterDirty = EditorUtility.IsDirty(value); proof.unchanged = proof.beforeJson == proof.afterJson && proof.beforeDirty == proof.afterDirty;
                }
                report.sceneDirtyAfter = camera.gameObject.scene.isDirty;
                Restored = report.objects.All(x => x.unchanged) && report.sceneDirtyBefore == report.sceneDirtyAfter && report.boundsRestored
                    && camera.aspect.Equals(aspect) && camera.projectionMatrix.Equals(projection) && camera.worldToCameraMatrix.Equals(view);
                disposed = true;
            }
        }
        static TextureId Save(string folder, string name, RenderTexture target)
        {
            Need(target != null && target.IsCreated() && target.antiAliasing == 1 && !target.useMipMap, "Actual single-sample GPU texture required.");
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion(); Need(request.done && !request.hasError && request.width == target.width && request.height == target.height && request.layerCount == 1, "Complete GPU readback required.");
            byte[] raw = request.GetData<byte>().ToArray(); string format; int bytes, nonfinite = 0;
            if (target.graphicsFormat == GraphicsFormat.R16G16B16A16_SFloat) { format = "R16G16B16A16_Float"; bytes = 8; for (int i = 0; i < raw.Length; i += 2) if ((BitConverter.ToUInt16(raw, i) & 0x7c00) == 0x7c00) nonfinite++; }
            else if (target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat) { format = "R32G32B32A32_Float"; bytes = 16; for (int i = 0; i < raw.Length; i += 4) if (!float.IsFinite(BitConverter.ToSingle(raw, i))) nonfinite++; }
            else if (target.graphicsFormat == GraphicsFormat.B10G11R11_UFloatPack32) { format = "R11G11B10_Float"; bytes = 4; for (int i = 0; i < raw.Length; i += 4) { uint w = BitConverter.ToUInt32(raw, i); if ((w & 0x7c0u) == 0x7c0u) nonfinite++; if (((w >> 11) & 0x7c0u) == 0x7c0u) nonfinite++; if (((w >> 22) & 0x3e0u) == 0x3e0u) nonfinite++; } }
            else { Need(target.graphicsFormat == GraphicsFormat.R8G8B8A8_SRGB, "Unexpected storage format."); format = "R8G8B8A8_UNorm_SRgb"; bytes = 4; }
            Need(raw.Length == target.width * target.height * bytes && nonfinite == 0, "Incomplete/nonfinite texture."); string path = Path.Combine(folder, name); File.WriteAllBytes(path, raw);
            return new TextureId { path = path, sha256 = Hash(path), format = format, width = target.width, height = target.height, bytes = raw.Length, rowPitch = target.width * bytes, nonfiniteComponents = nonfinite };
        }
        static string Hash(string path) => EndfieldNativeDisplayImport.Hash(path);
        static string Arg(string[] args, string name) { int i = Array.IndexOf(args, name); Need(i >= 0 && i + 1 < args.Length, "Supply " + name); return Path.GetFullPath(args[i + 1]); }
        static void Need(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
    }
}
