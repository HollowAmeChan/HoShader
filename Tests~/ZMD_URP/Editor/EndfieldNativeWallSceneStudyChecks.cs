using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Real character plus native mesh wall in a separately copied local research scene.</summary>
    public static class EndfieldNativeWallSceneStudyChecks
    {
        const string SourceScene = "Assets/EndfieldPreview/EndministratorCapture061736.unity";
        const string OriginalMesh = "Assets/EndfieldPreview/NativeStage061736/Meshes/GeoSphere001.asset";
        const int Width = 2560, Height = 1600;
        [Serializable] sealed class Image
        {
            public string label, raw, sha256, png; public int nonfinite, components; public float minimum, maximum;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-wall-scene-study-v1", output, error = "", sourceScene = SourceScene, sourceBefore, sourceAfter, studyScene, studySceneSha256, shaderSource, shaderSourceSha256, input, inputSha256;
            public string unity, device, api, animationController, boundary = "Copied real-character scene plus original source wall mesh/BC7/rawCBs. Explicit SRPDefaultUnlit/background queue1000/culling-only bounds override and URP projection sign transport. Fixed captured camera, controlled Clamp and raster state; HDR camera study only, no game-frame/native-raster/post/DoF parity.";
            public bool passed, originalFilesUnchanged, originalMeshBoundsUnchanged, rendererVisibleAfterOverride, realCharacterPresent, animationControllerPreserved, reloadedBinderReady, noRendererFeatureAdded = true, originalFrameParity = false;
            public int actorRenderers, activeActorRenderers, controllerClips, actorPixels, protectedActorPixels, backgroundPixels, backgroundFailures, compositeDiffersFromWallPixels, oldStageRenderersDisabled, wallQueue, lowestActorQueue, sourceFilesChecked;
            public string[] compilerMessages, changedSourceFiles; public Bounds meshBounds, studyRendererBounds;
            public List<Image> images = new List<Image>();
        }

        public static void Run()
        {
            var report = new Report(); bool owned = false; Dictionary<string, string> sourceFiles = null;
            RenderTexture target = null; Scene scene = default; EndfieldNativeWallSceneStudy study = null;
            try
            {
                var args = Environment.GetCommandLineArgs(); report.input = Arg(args, "-endfieldWallSceneStudyInput"); report.output = Arg(args, "-endfieldWallSceneStudyOutput");
                report.shaderSource = Arg(args, "-endfieldWallSceneStudyShader"); string assetRoot = ArgRaw(args, "-endfieldWallSceneStudyAssetRoot").Replace('\\', '/').TrimEnd('/');
                Need(assetRoot.StartsWith("Assets/EndfieldStudies/", StringComparison.Ordinal) && !assetRoot.Contains("..") && !Directory.Exists(assetRoot) && !AssetDatabase.IsValidFolder(assetRoot), "Use a fresh asset root strictly inside Assets/EndfieldStudies.");
                Need(!Directory.Exists(report.output) && !File.Exists(report.output), "Use a fresh isolated output directory."); Directory.CreateDirectory(report.output); owned = true;
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear, "D3D11 Linear required.");
                report.inputSha256 = Hash(report.input); Need(report.inputSha256 == EndfieldNativeWallSceneStudy.InputSha, "Captured wall input changed.");
                report.shaderSourceSha256 = Hash(report.shaderSource); report.sourceBefore = Hash(SourceScene);
                sourceFiles = Directory.GetFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories).ToDictionary(Path.GetFullPath, Hash, StringComparer.OrdinalIgnoreCase); report.sourceFilesChecked = sourceFiles.Count;
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(OriginalMesh); Need(mesh != null && mesh.vertexCount == 1028 && mesh.GetIndexCount(0) == 5400, "Original saved wall mesh required."); report.meshBounds = mesh.bounds;
                Directory.CreateDirectory(assetRoot); File.Copy(report.shaderSource, assetRoot + "/NativeWallSceneStudy.shader"); AssetDatabase.Refresh();
                report.studyScene = assetRoot + "/NativeWallComposite061736.unity";
                Need(AssetDatabase.CopyAsset(SourceScene, report.studyScene), "Could not make a separate source scene copy.");
                scene = EditorSceneManager.OpenScene(report.studyScene, OpenSceneMode.Single);
                var camera = Camera.main; Need(camera != null && camera.gameObject.scene == scene, "Copied real source camera required.");
                var actor = FindActor(scene); Need(actor != null, "Copied real character Animator required.");
                var actors = actor.GetComponentsInChildren<Renderer>(true); report.actorRenderers = actors.Length; report.activeActorRenderers = actors.Count(x => x.enabled && x.gameObject.activeInHierarchy);
                Need(report.activeActorRenderers > 0 && actors.OfType<SkinnedMeshRenderer>().Any(x => x.sharedMesh != null && x.sharedMesh.vertexCount > 1000), "Actual skinned character geometry required."); report.realCharacterPresent = true;
                Need(actor.runtimeAnimatorController != null && actor.runtimeAnimatorController.animationClips.Length > 0, "Preserve the source animation controller/clips."); report.animationController = actor.runtimeAnimatorController.name; report.controllerClips = actor.runtimeAnimatorController.animationClips.Length; report.animationControllerPreserved = true;
                var stages = scene.GetRootGameObjects().Where(x => x.name.StartsWith("Endfield character menu stage", StringComparison.Ordinal)).ToArray();
                Need(stages.Length == 1, "Identify exactly the old XIYAG stage root in the copied scene."); report.oldStageRenderersDisabled = stages[0].GetComponentsInChildren<Renderer>(true).Length; stages[0].SetActive(false);
                var go = new GameObject("Original native wall — fixed captured state study", typeof(MeshFilter), typeof(MeshRenderer), typeof(EndfieldNativeWallSceneStudy)); SceneManager.MoveGameObjectToScene(go, scene);
                study = go.GetComponent<EndfieldNativeWallSceneStudy>(); study.capturedInput = Path.GetFullPath(report.input); study.originalMesh = mesh; study.fixedCamera = camera;
                study.studyShader = AssetDatabase.LoadAssetAtPath<Shader>(assetRoot + "/NativeWallSceneStudy.shader"); Need(study.studyShader != null, "New isolated study shader unavailable."); study.Rebuild();
                report.wallQueue = study.WallRenderer.sharedMaterial.renderQueue;
                report.lowestActorQueue = actors.Where(x => x.enabled && x.gameObject.activeInHierarchy).SelectMany(x => x.sharedMaterials).Where(x => x != null).Min(x => x.renderQueue);
                Need(report.wallQueue == 1000 && report.lowestActorQueue > report.wallQueue, "Background queue must precede every active actor material.");
                ShaderUtil.CompilePass(study.WallRenderer.sharedMaterial, 0, true); report.compilerMessages = ShaderUtil.GetShaderMessages(study.studyShader).Select(x => x.severity + ": " + x.message).ToArray(); Need(report.compilerMessages.Length == 0, "Study shader compiler messages present.");
                Need(EditorSceneManager.SaveScene(scene, report.studyScene), "Could not save the independent scene study.");
                report.studySceneSha256 = Hash(report.studyScene);
                // Reload proves the serialized binder can recreate its native resources; no transient material is relied on.
                scene = EditorSceneManager.OpenScene(report.studyScene, OpenSceneMode.Single); study = Object.FindFirstObjectByType<EndfieldNativeWallSceneStudy>(); camera = Camera.main; actor = FindActor(scene);
                Need(study != null && study.Ready && camera != null && actor != null, "Reloaded native resource binder failed."); report.reloadedBinderReady = true;
                actors = actor.GetComponentsInChildren<Renderer>(true); bool[] enabled = actors.Select(x => x.enabled).ToArray();
                // Keep the saved controller/controls active in the new asset, hold the same real pose only during controls.
                actor.enabled = false;
                foreach (var behaviour in scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<MonoBehaviour>(true)).Where(x => x != null && (x.GetType().Name == "EndfieldPreviewControls" || x.GetType().Name == "EndfieldSourceOverviewCamera"))) behaviour.enabled = false;
                camera.aspect = 1.6f; camera.allowHDR = true; camera.allowMSAA = false;
                var cameraData = camera.GetComponent<UniversalAdditionalCameraData>(); Need(cameraData != null && cameraData.renderType == CameraRenderType.Base, "Existing URP base camera required."); cameraData.renderPostProcessing = false; cameraData.antialiasing = AntialiasingMode.None; cameraData.dithering = false;
                study.KeepVisibleForFixedCamera(); report.studyRendererBounds = study.WallRenderer.bounds;
                report.rendererVisibleAfterOverride = GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), study.WallRenderer.bounds); Need(report.rendererVisibleAfterOverride, "Renderer-only bounds override must keep the original native mesh visible.");
                Need(actors.All(x => x.shadowCastingMode == ShadowCastingMode.Off) && Object.FindObjectsByType<Light>(FindObjectsSortMode.None).All(x => x.shadows == LightShadows.None), "Cast shadows remain deferred/off.");
                var otherEnabled = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Renderer>(true)).Where(x => x.enabled && x.gameObject.activeInHierarchy && x != study.WallRenderer && !actors.Contains(x)).ToArray(); Need(otherEnabled.Length == 0, "Unexpected non-character/non-native-wall renderer in scene study.");
                target = new RenderTexture(new RenderTextureDescriptor(Width, Height) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, depthBufferBits = 24, msaaSamples = 1, sRGB = false }) { hideFlags = HideFlags.HideAndDontSave }; Need(target.Create(), "Camera study target unavailable.");
                var frames = new Dictionary<string, byte[]>();
                for (int group = 0; group < 4; group++)
                {
                    string label = new[] { "empty-control", "native-wall-only", "real-character-only", "real-character-native-wall" }[group]; bool showActor = group >= 2, showWall = group == 1 || group == 3;
                    for (int i = 0; i < actors.Length; i++) actors[i].enabled = showActor && enabled[i]; study.WallRenderer.enabled = showWall;
                    study.KeepVisibleForFixedCamera(); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    var image = Save(target, label, report.output, out var raw); frames[label] = raw; report.images.Add(image); Need(image.nonfinite == 0, "Nonfinite actual camera pixels in " + label);
                }
                Compare(frames, report);
                Need(report.actorPixels > 1000 && report.protectedActorPixels > 1000 && report.compositeDiffersFromWallPixels > 1000 && report.backgroundPixels > 1000 && report.backgroundFailures == 0, "Actual composition controls failed; native wall may be missing or overdraw the real character.");
                report.originalMeshBoundsUnchanged = mesh.bounds == report.meshBounds; Need(report.originalMeshBoundsUnchanged, "Source Mesh.bounds changed.");
                report.unity = Application.unityVersion; report.api = SystemInfo.graphicsDeviceType.ToString(); report.device = SystemInfo.graphicsDeviceName;
                report.changedSourceFiles = sourceFiles.Where(x => !File.Exists(x.Key) || Hash(x.Key) != x.Value).Select(x => x.Key).ToArray(); report.originalFilesUnchanged = report.changedSourceFiles.Length == 0; report.sourceAfter = Hash(SourceScene);
                Need(report.originalFilesUnchanged && report.sourceBefore == report.sourceAfter && report.studySceneSha256 == Hash(report.studyScene), "Existing source assets or saved study changed during controls.");
                report.passed = true; Debug.Log("ZMD_NATIVE_WALL_SCENE_STUDY PASS real character + original native mesh background; 4 controls; copied scene only; no image-parity claim.");
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (scene.IsValid() && scene.isLoaded && File.Exists(SourceScene)) EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
                if (sourceFiles != null) { report.changedSourceFiles = sourceFiles.Where(x => !File.Exists(x.Key) || Hash(x.Key) != x.Value).Select(x => x.Key).ToArray(); report.originalFilesUnchanged = report.changedSourceFiles.Length == 0; report.sourceAfter = Hash(SourceScene); }
                if (owned) File.WriteAllText(Path.Combine(report.output, "native-wall-scene-study.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static Animator FindActor(Scene scene) => scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Animator>(true)).FirstOrDefault(x => x.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any());
        static void Compare(Dictionary<string, byte[]> frames, Report report)
        {
            var empty = frames["empty-control"]; var wall = frames["native-wall-only"]; var actor = frames["real-character-only"]; var composite = frames["real-character-native-wall"];
            for (int p = 0; p < Width * Height; p++)
            {
                int offset = p * 16; bool actorChanged = false, actorBitsChanged = false, backgroundMatches = true, foregroundMatches = true, compositeDiffers = false;
                for (int c = 0; c < 3; c++)
                {
                    int i = offset + c * 4; float a = BitConverter.ToSingle(actor, i), e = BitConverter.ToSingle(empty, i), w = BitConverter.ToSingle(wall, i), m = BitConverter.ToSingle(composite, i);
                    actorChanged |= Math.Abs(a - e) > 1e-4f; actorBitsChanged |= Bits(a) != Bits(e); backgroundMatches &= Bits(m) == Bits(w); foregroundMatches &= Math.Abs(m - a) <= 2e-5f + 2e-5f * Math.Abs(a); compositeDiffers |= Math.Abs(m - w) > 1e-4f;
                }
                if (actorChanged) { report.actorPixels++; if (foregroundMatches) report.protectedActorPixels++; }
                if (!actorBitsChanged) { report.backgroundPixels++; if (!backgroundMatches) report.backgroundFailures++; }
                if (compositeDiffers) report.compositeDiffersFromWallPixels++;
            }
        }
        static Image Save(RenderTexture target, string label, string output, out byte[] raw)
        {
            var read = AsyncGPUReadback.Request(target, 0); read.WaitForCompletion(); Need(!read.hasError, "Actual camera raw readback failed."); raw = read.GetData<byte>().ToArray(); Need(raw.Length == Width * Height * 16, "Actual camera raw extent mismatch.");
            var image = new Image { label = label, raw = Path.Combine(output, label + ".raw"), sha256 = Hash(raw), components = raw.Length / 4, minimum = float.PositiveInfinity, maximum = float.NegativeInfinity }; File.WriteAllBytes(image.raw, raw);
            var pixels = new Color32[Width * Height];
            for (int p = 0; p < pixels.Length; p++)
            {
                float r = 0, g = 0, b = 0;
                for (int c = 0; c < 4; c++) { float value = BitConverter.ToSingle(raw, p * 16 + c * 4); if (float.IsNaN(value) || float.IsInfinity(value)) image.nonfinite++; else { image.minimum = Math.Min(image.minimum, value); image.maximum = Math.Max(image.maximum, value); } if (c == 0) r = value; else if (c == 1) g = value; else if (c == 2) b = value; }
                pixels[p] = new Color32(Display(r), Display(g), Display(b), 255);
            }
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false, true);
            try { texture.SetPixels32(pixels); texture.Apply(false, false); image.png = Path.Combine(output, label + "-diagnostic.png"); File.WriteAllBytes(image.png, texture.EncodeToPNG()); }
            finally { Object.DestroyImmediate(texture); }
            return image;
        }
        static byte Display(float value) { value = Mathf.Clamp01(value); return (byte)Mathf.RoundToInt((value <= .0031308f ? 12.92f * value : 1.055f * Mathf.Pow(value, 1f / 2.4f) - .055f) * 255f); }
        static int Bits(float value) => BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
        static string Arg(string[] args, string key) => Path.GetFullPath(ArgRaw(args, key));
        static string ArgRaw(string[] args, string key) { int i = Array.IndexOf(args, key); Need(i >= 0 && i + 1 < args.Length, "Supply " + key); return args[i + 1]; }
        static string Hash(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }
}
