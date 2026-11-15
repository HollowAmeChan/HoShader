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
    /// <summary>Fresh preview-camera integration evidence, independent of game-frame acceptance.</summary>
    public static class EndfieldNativeBloomDisplayChecks
    {
        const string Scene = "Assets/EndfieldPreview/EndministratorCapture061736.unity";
        [Serializable] sealed class FileId { public string path, sha256; }
        [Serializable] sealed class TextureId
        {
            public string path, sha256, format; public int width, height, bytes, rowPitch, nonfiniteComponents;
        }
        [Serializable] sealed class Frame
        {
            public int candidate; public string label; public bool sourceStateRestored;
            public TextureId source, encoded, presentation; public List<TextureId> bloomStages = new List<TextureId>();
        }
        [Serializable] sealed class SourceReport
        {
            public string schema = "endfield-native-bloom-chain-source-v1";
            public string boundary = "Current captured-pose preview camera, explicit integer-load FP32-to-FP16 GPU transport. No original game pixels, DoF/TAA/history, active LUT winner, original sampler descriptor or final game-frame acceptance.";
            public bool passed, originalGameFrame = false, sourceFilesUnchanged, cameraRestored, halfReadbackRowsTopDown, halfRowCalibrationPassed;
            public int nonfiniteComponents; public TextureId source;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-bloom-display-checks-v1", output, spec, specSha256, error, unity, api, device;
            public string boundary = "Fresh camera HDR -> actual FP16 input -> 17 native R11 stages -> original352/LUT candidates. This verifies lifecycle/transport; the saved pixels still require independent original-DXBC comparison. No game/GUI pixels or DoF acceptance.";
            public bool passed, sourceFilesUnchanged, implementationFilesUnchanged, setupStateRestored, sameHdrAcrossCandidates, allStagesEqualAcrossCandidates, inputTransportCalibrationPassed;
            public int inputTransportCalibrationTexels, sourceFilesVerified;
            public List<Frame> frames = new List<Frame>();
            public List<FileId> implementationFiles = new List<FileId>();
        }
        public static void Run()
        {
            var report = new Report { unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName };
            EndfieldNativeBloomDisplaySession session = null;
            PreviewSetup setup = null;
            bool ownedOutput = false;
            try
            {
                var args = Environment.GetCommandLineArgs(); report.output = Arg(args, "-endfieldNativeBloomDisplayOutput"); report.spec = Arg(args, "-endfieldNativeBloomDisplaySpec");
                Need(Application.isBatchMode, "Run this isolated checker in a hidden batch process.");
                Need(!Directory.Exists(report.output) && !File.Exists(report.output), "Preserve every prior display integration result.");
                Directory.CreateDirectory(report.output); ownedOutput = true;
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear, "Require D3D11 and Linear.");
                report.specSha256 = EndfieldNativeDisplayImport.Hash(report.spec);
                string repository = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
                string[] implementations = {
                    "Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplayChecks.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplaySession.cs",
                    "Tests~/ZMD_URP/Editor/EndfieldNativeDisplaySession.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeDisplayImport.cs",
                    "ZMD_URP/Runtime/EndfieldNativeBloomGraph.cs", "ZMD_URP/Runtime/Shaders/EndfieldNativeBloom.compute",
                    "ZMD_URP/Runtime/Shaders/EndfieldNativePost.shader", "ZMD_URP/Runtime/Shaders/EndfieldNativePostCore.hlsl" };
                foreach (string relative in implementations) {
                    string path = Path.Combine(repository, relative);
                    report.implementationFiles.Add(new FileId { path = path, sha256 = EndfieldNativeDisplayImport.Hash(path) });
                    if (relative.StartsWith("Tests~/ZMD_URP/Editor/", StringComparison.Ordinal))
                        Need(EndfieldNativeDisplayImport.Hash(Path.Combine(Application.dataPath, "Editor", Path.GetFileName(path))) == report.implementationFiles.Last().sha256,
                            "Compiled isolated editor source differs from the recorded implementation.");
                }
                EditorSceneManager.OpenScene(Scene);
                var originalFiles = Directory.GetFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories).ToDictionary(p => p, EndfieldNativeDisplayImport.Hash);
                var camera = Camera.main; var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
                Need(camera != null && controls?.animator != null && controls.sourceOverview != null && controls.sourceOverview.useCapturedPose
                    && controls.sourceOverview.targetCamera == camera, "Use the saved independent captured-camera scene and its bound source camera.");
                setup = new PreviewSetup(camera, controls.animator);
                controls.animator.enabled = false; controls.sourceOverview.Apply(1.6f);
                var publisher = Object.FindFirstObjectByType<HoShader.ZMDURP.EndfieldPunctualPublisher>();
                Need(publisher != null && publisher.disableRimShadowOcclusionForPreview, "The explicitly unshadowed captured-Rim study is required.");
                var profile = EndfieldNativeDisplayImport.Prepare(report.output);
                session = new EndfieldNativeBloomDisplaySession(profile, report.spec);
                report.inputTransportCalibrationPassed = session.InputTransportCalibrationPassed;
                report.inputTransportCalibrationTexels = session.InputTransportCalibrationTexels;
                for (int candidate = 0; candidate < 2; candidate++)
                {
                    session.Render(camera, candidate);
                    Need(session.SourceStateRestored && publisher.LastPublishedCount == 12 && publisher.LastPreviewUnshadowedRimCount == 2, "Camera restoration/native light contract failed.");
                    var frame = new Frame { candidate = candidate, label = session.CandidateLabel, sourceStateRestored = session.SourceStateRestored };
                    report.frames.Add(frame);
                    frame.source = Save(report.output, "candidate" + candidate + "-source.rgba16f", session.NativeInput);
                    frame.encoded = Save(report.output, "candidate" + candidate + "-encoded.rgba32f", session.EncodedOutput);
                    frame.presentation = Save(report.output, "candidate" + candidate + "-presentation.rgba8-srgb", session.PresentationOutput);
                    for (int i = 0; i < session.BloomStages.Count; i++) frame.bloomStages.Add(Save(report.output, "candidate" + candidate + "-stage" + i.ToString("D2") + ".r11g11b10", session.BloomStages[i]));
                }
                report.sameHdrAcrossCandidates = report.frames[0].source.sha256 == report.frames[1].source.sha256;
                report.allStagesEqualAcrossCandidates = report.frames[0].bloomStages.Select(x => x.sha256).SequenceEqual(report.frames[1].bloomStages.Select(x => x.sha256));
                setup.Dispose(); report.setupStateRestored = setup.Restored;
                report.sourceFilesVerified = originalFiles.Count;
                report.sourceFilesUnchanged = originalFiles.All(p => File.Exists(p.Key) && EndfieldNativeDisplayImport.Hash(p.Key) == p.Value);
                report.implementationFilesUnchanged = report.implementationFiles.All(p => File.Exists(p.path) && EndfieldNativeDisplayImport.Hash(p.path) == p.sha256);
                report.passed = report.implementationFilesUnchanged && report.setupStateRestored && report.inputTransportCalibrationPassed && report.inputTransportCalibrationTexels == 221 && report.sourceFilesUnchanged
                    && report.sameHdrAcrossCandidates && report.allStagesEqualAcrossCandidates && report.frames.Count == 2
                    && report.frames.All(x => x.sourceStateRestored && x.bloomStages.Count == 17 && x.source.nonfiniteComponents == 0 && x.encoded.nonfiniteComponents == 0
                        && x.bloomStages.All(y => y.nonfiniteComponents == 0)) && report.frames[0].encoded.sha256 != report.frames[1].encoded.sha256;
                var sourceReport = new SourceReport { passed = report.passed, sourceFilesUnchanged = report.sourceFilesUnchanged,
                    cameraRestored = report.frames.All(x => x.sourceStateRestored), halfReadbackRowsTopDown = report.inputTransportCalibrationPassed,
                    halfRowCalibrationPassed = report.inputTransportCalibrationPassed, nonfiniteComponents = report.frames[0].source.nonfiniteComponents, source = report.frames[0].source };
                File.WriteAllText(Path.Combine(report.output, "source-info.json"), JsonUtility.ToJson(sourceReport, true));
            }
            catch (Exception error) { report.error = error.ToString(); report.passed = false; Debug.LogException(error); }
            finally
            {
                session?.Dispose();
                setup?.Dispose();
                if (ownedOutput) File.WriteAllText(Path.Combine(report.output, "native-bloom-display-checks.json"), JsonUtility.ToJson(report, true));
                Debug.Log("ENDFIELD_NATIVE_BLOOM_DISPLAY " + (report.passed ? "PASS " : "FAIL ") + report.output);
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }
        sealed class PreviewSetup : IDisposable
        {
            readonly Camera camera;
            readonly Animator animator;
            readonly string cameraJson, transformJson;
            readonly bool animatorEnabled;
            readonly float aspect;
            readonly Matrix4x4 projection, view;
            bool disposed;
            public bool Restored { get; private set; }
            public PreviewSetup(Camera camera, Animator animator)
            {
                this.camera = camera; this.animator = animator; animatorEnabled = animator.enabled;
                cameraJson = EditorJsonUtility.ToJson(camera); transformJson = EditorJsonUtility.ToJson(camera.transform);
                aspect = camera.aspect; projection = camera.projectionMatrix; view = camera.worldToCameraMatrix;
            }
            public void Dispose()
            {
                if (disposed) return;
                EditorJsonUtility.FromJsonOverwrite(transformJson, camera.transform);
                EditorJsonUtility.FromJsonOverwrite(cameraJson, camera);
                camera.aspect = aspect;
                if (!camera.projectionMatrix.Equals(projection)) camera.projectionMatrix = projection;
                if (!camera.worldToCameraMatrix.Equals(view)) camera.worldToCameraMatrix = view;
                animator.enabled = animatorEnabled;
                Restored = cameraJson == EditorJsonUtility.ToJson(camera) && transformJson == EditorJsonUtility.ToJson(camera.transform)
                    && camera.aspect.Equals(aspect) && camera.projectionMatrix.Equals(projection) && camera.worldToCameraMatrix.Equals(view)
                    && animator.enabled == animatorEnabled;
                disposed = true;
            }
        }
        static TextureId Save(string folder, string file, RenderTexture target)
        {
            Need(target != null && target.IsCreated() && target.antiAliasing == 1 && !target.useMipMap, "The real display target is missing.");
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion();
            Need(request.done && !request.hasError && request.width == target.width && request.height == target.height && request.layerCount == 1, "Native display readback failed.");
            var raw = request.GetData<byte>().ToArray(); int nonfinite = 0; string format; int pixelBytes;
            if (target.graphicsFormat == GraphicsFormat.R16G16B16A16_SFloat) {
                format = "R16G16B16A16_Float"; pixelBytes = 8;
                for (int i = 0; i < raw.Length; i += 2) if ((BitConverter.ToUInt16(raw, i) & 0x7c00) == 0x7c00) nonfinite++;
            }
            else if (target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat) {
                format = "R32G32B32A32_Float"; pixelBytes = 16;
                for (int i = 0; i < raw.Length; i += 4) if (!float.IsFinite(BitConverter.ToSingle(raw, i))) nonfinite++;
            }
            else if (target.graphicsFormat == GraphicsFormat.B10G11R11_UFloatPack32) {
                format = "R11G11B10_Float"; pixelBytes = 4;
                for (int i = 0; i < raw.Length; i += 4) { uint w = BitConverter.ToUInt32(raw, i); if ((w & 0x7c0u) == 0x7c0u) nonfinite++; if (((w >> 11) & 0x7c0u) == 0x7c0u) nonfinite++; if (((w >> 22) & 0x3e0u) == 0x3e0u) nonfinite++; }
            }
            else { Need(target.graphicsFormat == GraphicsFormat.R8G8B8A8_SRGB, "Unexpected native display storage."); format = "R8G8B8A8_UNorm_SRgb"; pixelBytes = 4; }
            Need(raw.Length == target.width * target.height * pixelBytes && nonfinite == 0, "Display target contains nonfinite or incomplete pixels.");
            string path = Path.Combine(folder, file); File.WriteAllBytes(path, raw);
            return new TextureId { path = path, sha256 = EndfieldNativeDisplayImport.Hash(path), width = target.width, height = target.height, bytes = raw.Length,
                rowPitch = target.width * pixelBytes, format = format, nonfiniteComponents = nonfinite };
        }
        static string Arg(string[] args, string name) { int i = Array.IndexOf(args, name); Need(i >= 0 && i + 1 < args.Length, "Supply " + name); return Path.GetFullPath(args[i + 1]); }
        static void Need(bool value, string reason) { if (!value) throw new InvalidDataException(reason); }
    }
}
