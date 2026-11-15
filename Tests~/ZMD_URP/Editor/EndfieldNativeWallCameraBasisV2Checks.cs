using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
    /// <summary>Already-native wall camera basis; only an isolated wrapper reflection is removed.</summary>
    public static class EndfieldNativeWallCameraBasisV2Checks
    {
        const int Width = 2560, Height = 1600;
        const string ControlSource = @"Shader ""Hidden/EndfieldTests/WallBasisIndependentControl""
{
    SubShader
    {
        Tags { ""RenderPipeline""=""UniversalPipeline"" ""Queue""=""Background"" }
        Pass
        {
            Tags { ""LightMode""=""SRPDefaultUnlit"" }
            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex V
            #pragma fragment F
            #include ""Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl""
            float4 _BasisClear;
            float _BasisObserve;
            float4 V(float3 p:POSITION):SV_Position
            {
                return float4(p.xy,.5,1);
            }
            float4 F(float4 p:SV_Position):SV_Target
            {
                return _BasisObserve>.5?float4(p.xy,_ProjectionParams.x,1):_BasisClear;
            }
            ENDHLSL
        }
    }
}";
        static readonly Color Clear = new Color(-.125f, -.25f, -.5f, -.75f);
        static readonly int[] ClearBits = { Bits(-.125f), Bits(-.25f), Bits(-.5f), Bits(-.75f) };
#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Captured
        {
            public string schema, meshAsset; public int width, height;
            public FileId sourceDto, sourceFrame, vertexAudit, sourceMesh, texture, controlledNoise, preparation;
            public FileId[] production, vertexConstants, pixelConstants;
        }
        [Serializable] sealed class Input
        {
            public string schema, predeterminedPhysicalRowRelation, boundary;
            public FileId capturedInput, spatialContract, originalCamera, originalSceneShader, basisShader, priorUnityDirect, priorUnityReport, priorUnityReview, oldSceneReview, meshAsset, checker, preparation, previousFailureArchive, controlSourceFormattingProof;
        }
#pragma warning restore CS0649
        [Serializable] sealed class Image { public string label; public FileId data; public int components, nonfinite, coveredPixels; }
        [Serializable] sealed class Comparison { public string label; public int components, failingComponents, bitDifferentComponents; public float maximumAbsoluteError; public bool passed; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-wall-camera-basis-v2", output, error, sourceScene, restoredScene, boundary, api, device, unity;
            public FileId input, studyShader, capturedInput, spatialContract, priorUnityDirect, previousFailureArchive, controlSourceFormattingProof;
            public string predeterminedPhysicalRowRelation = "IdentityRows", referenceKind = "Prior controlled Unity direct wall RT0; no unchanged-DXBC original native raster oracle.";
            public bool passed, cameraClearControlBitwisePassed, cameraPhysicalSignControlPassed, shaderOnlyRemovesWrapperReflection, cameraDirectBitwisePassed, directPriorUnityParityPassed, cameraPriorUnityParityPassed, oldReflectionRejected, rawCapturedCBsUnpatched, originalBC7AndNoiseVerified, originalMeshBoundsUnchanged, sourceFilesUnchanged, sourceAssetSetUnchanged, sourceSceneRestored, pinnedEvidenceUnchanged, noRendererFeatures;
            public bool originalRasterOracleAvailable = false, originalLiveStateValidated = false, originalFrameParity = false, postConnected = false;
            public int width = Width, height = Height, expectedCameraProjectionSign = -1, cpuPixelCenterFailures, cameraRequests, directDraws, sourceFilesChecked;
            public long rawComponents; public string[] compilerMessages, changedSourceFiles;
            public List<Image> images = new List<Image>(); public List<Comparison> comparisons = new List<Comparison>();
        }

        public static void Run()
        {
            var report = new Report(); bool owned = false, oldAsync = ShaderUtil.allowAsyncCompilation;
            string oldScene = SceneManager.GetActiveScene().path, oldSceneSha = !string.IsNullOrEmpty(oldScene) && File.Exists(oldScene) ? Hash(oldScene) : null;
            Input input = null; Captured captured = null; string[] protectedRoots = null; Dictionary<string, string> originalFiles = null;
            Mesh mesh = null, quad = null; Bounds oldBounds = default; Shader shader = null, oldShader = null, controlShader = null; Material controlMaterial = null; RenderTexture target = null;
            try
            {
                string[] args = Environment.GetCommandLineArgs(); string inputPath = Arg(args, "-endfieldWallCameraBasisInput"); report.output = Arg(args, "-endfieldWallCameraBasisOutput");
                string project = Path.GetDirectoryName(Application.dataPath); Need(!new[] { Application.dataPath, Path.Combine(project, "Packages"), Path.Combine(project, "ProjectSettings") }.Any(root => Within(report.output, root)), "Raw results stay outside Assets/Packages/ProjectSettings.");
                Need(!File.Exists(report.output) && !Directory.Exists(report.output), "Fresh result directory required."); Directory.CreateDirectory(report.output); owned = true;
                report.input = Identity(inputPath); input = Read<Input>(inputPath); VerifyEvidence(input); report.previousFailureArchive = input.previousFailureArchive; report.controlSourceFormattingProof = input.controlSourceFormattingProof;
                Need(input.schema == "endfield-native-wall-camera-basis-input-v2" && input.predeterminedPhysicalRowRelation == "IdentityRows", "Frozen wall IdentityRows contract required."); report.boundary = input.boundary;
                report.capturedInput = input.capturedInput; report.spatialContract = input.spatialContract; report.priorUnityDirect = input.priorUnityDirect; report.studyShader = input.basisShader;
                captured = Read<Captured>(input.capturedInput.path); VerifyCaptured(captured);
                Need(captured.schema == "endfield-captured-wall-unity-input-v1" && captured.width == Width && captured.height == Height, "Original wall captured contract required.");
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsAsyncGPUReadback && QualitySettings.activeColorSpace == ColorSpace.Linear, "D3D11 Linear raw readback required.");
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; Need(pipeline != null && pipeline.renderScale == 1 && NoFeatures(pipeline), "Unchanged URP scale1 without renderer features required.");
                report.sourceScene = oldScene; report.api = SystemInfo.graphicsDeviceType.ToString(); report.device = SystemInfo.graphicsDeviceName; report.unity = Application.unityVersion;
                protectedRoots = new[] { "Assets/EndfieldPreview", "Assets/EndfieldDisplay", "Assets/EndfieldStudies", "ProjectSettings" }; originalFiles = SourcePaths(protectedRoots).ToDictionary(path => path, Hash, StringComparer.OrdinalIgnoreCase); report.sourceFilesChecked = originalFiles.Count;
                Need(Hash(captured.meshAsset) == input.meshAsset.sha256, "Original saved wall mesh identity changed."); mesh = AssetDatabase.LoadAssetAtPath<Mesh>(captured.meshAsset); Need(mesh != null && mesh.vertexCount == 1028 && mesh.GetIndexCount(0) == 5400 && mesh.indexFormat == IndexFormat.UInt16, "Original wall mesh required."); oldBounds = mesh.bounds;
                string oldText = File.ReadAllText(input.originalSceneShader.path), basisText = File.ReadAllText(input.basisShader.path); const string line = "                result.position.y *= _ProjectionParams.x;";
                report.shaderOnlyRemovesWrapperReflection = oldText.Split(new[] { line }, StringSplitOptions.None).Length == 2 && basisText.Replace("\r\n", "\n") == oldText.Replace("\r\n", "\n").Replace(line + "\n", ""); Need(report.shaderOnlyRemovesWrapperReflection, "Only the unique test wrapper reflection may be deleted.");
                ShaderUtil.allowAsyncCompilation = false; shader = ShaderUtil.CreateShaderAsset(basisText, false); oldShader = ShaderUtil.CreateShaderAsset(oldText, false); shader.hideFlags = oldShader.hideFlags = HideFlags.HideAndDontSave;
                Need(shader.name == "Hidden/EndfieldTests/NativeWallSceneStudy" && oldShader.name == shader.name, "Binder shader guard name must be retained with explicit object references.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); mesh = AssetDatabase.LoadAssetAtPath<Mesh>(captured.meshAsset); Need(mesh != null && mesh.bounds == oldBounds, "Original wall mesh must reload unchanged.");
                var cameraGO = new GameObject("Independent already-native wall camera", typeof(Camera), typeof(UniversalAdditionalCameraData)); var camera = cameraGO.GetComponent<Camera>(); camera.enabled = false; camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); camera.aspect = 1.6f; camera.nearClipPlane = .1f; camera.farClipPlane = 1000; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear; camera.cullingMask = 1; camera.useOcclusionCulling = false; camera.allowHDR = true; camera.allowMSAA = false;
                var cameraData = cameraGO.GetComponent<UniversalAdditionalCameraData>(); cameraData.renderPostProcessing = false; cameraData.antialiasing = AntialiasingMode.None; cameraData.dithering = false; cameraData.stopNaN = false; cameraData.renderShadows = false; cameraData.requiresColorTexture = false; cameraData.requiresDepthTexture = false;
                var go = new GameObject("Original wall binder; transient basis only", typeof(MeshFilter), typeof(MeshRenderer), typeof(EndfieldNativeWallSceneStudy)); var study = go.GetComponent<EndfieldNativeWallSceneStudy>(); study.capturedInput = input.capturedInput.path; study.originalMesh = mesh; study.fixedCamera = camera; study.studyShader = shader; study.Rebuild(); Need(study.Ready, "Original wall binder failed.");
                var renderer = study.WallRenderer; renderer.enabled = false; report.rawCapturedCBsUnpatched = true;
                var originalTexture = renderer.sharedMaterial.GetTexture("_MainTex") as Texture2D; var noise = renderer.sharedMaterial.GetTexture("_InkWashDistortNoiseTex") as Texture2D;
                report.originalBC7AndNoiseVerified = originalTexture != null && originalTexture.width == 2048 && originalTexture.height == 2048 && originalTexture.mipmapCount == 12 && originalTexture.format == TextureFormat.BC7 && GraphicsFormatUtility.IsSRGBFormat(originalTexture.graphicsFormat) && Hash(originalTexture.GetRawTextureData<byte>().ToArray()) == captured.texture.sha256 && noise != null && Hash(noise.GetRawTextureData<byte>().ToArray()) == captured.controlledNoise.sha256; Need(report.originalBC7AndNoiseVerified, "Original BC7 mips/sRGB and explicit inactive noise must remain unchanged.");
                ShaderUtil.CompilePass(renderer.sharedMaterial, 0, true);
                controlShader = ShaderUtil.CreateShaderAsset(ControlSource, false); controlShader.hideFlags = HideFlags.HideAndDontSave; controlMaterial = new Material(controlShader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 1000 }; controlMaterial.SetVector("_BasisClear", Clear); ShaderUtil.CompilePass(controlMaterial, 0, true);
                quad = new Mesh { hideFlags = HideFlags.HideAndDontSave }; quad.vertices = new[] { new Vector3(-1,-1,0), new Vector3(1,-1,0), new Vector3(-1,1,0), new Vector3(1,1,0) }; quad.triangles = new[] { 0,3,1,3,0,2 }; quad.RecalculateBounds(); var controlGO = new GameObject("Independent clear and physical-center controls", typeof(MeshFilter), typeof(MeshRenderer)); controlGO.GetComponent<MeshFilter>().sharedMesh = quad; var controlRenderer = controlGO.GetComponent<MeshRenderer>(); controlRenderer.sharedMaterial = controlMaterial; controlRenderer.bounds = new Bounds(Vector3.zero, Vector3.one * 10000); controlRenderer.shadowCastingMode = ShadowCastingMode.Off; controlRenderer.receiveShadows = false;
                target = new RenderTexture(new RenderTextureDescriptor(Width, Height) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, depthBufferBits = 24, msaaSamples = 1, sRGB = false, useMipMap = false, autoGenerateMips = false }) { hideFlags = HideFlags.HideAndDontSave }; Need(target.Create() && target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat, "Exact float camera target required.");
                Request(camera, target, report); var clear = Save(target, "independent-camera-clear", report); report.cameraClearControlBitwisePassed = clear.coveredPixels == 0;
                controlMaterial.SetFloat("_BasisObserve", 1); Request(camera, target, report); var sign = Save(target, "independent-camera-physical-sign", report); CheckPhysicalSign(sign, report); controlRenderer.enabled = false;
                using (var command = new CommandBuffer()) { command.SetRenderTarget(target); command.ClearRenderTarget(true, true, Clear, 1); command.SetViewport(new Rect(0, 0, Width, Height)); command.DrawMesh(mesh, Matrix4x4.identity, renderer.sharedMaterial, 0, 0); Graphics.ExecuteCommandBuffer(command); } report.directDraws++; var direct = Save(target, "wall-native-basis-direct", report);
                renderer.enabled = true; study.KeepVisibleForFixedCamera(); Request(camera, target, report); var projected = Save(target, "wall-native-basis-camera", report);
                var identity = Compare(projected.data.path, direct.data.path, "camera-direct-IdentityRows", true, false); var priorDirect = Compare(direct.data.path, input.priorUnityDirect.path, "direct-prior-controlled-Unity-direct", false, false); var priorCamera = Compare(projected.data.path, input.priorUnityDirect.path, "camera-prior-controlled-Unity-direct", false, false); report.comparisons.Add(identity); report.comparisons.Add(priorDirect); report.comparisons.Add(priorCamera); report.cameraDirectBitwisePassed = identity.passed; report.directPriorUnityParityPassed = priorDirect.passed; report.cameraPriorUnityParityPassed = priorCamera.passed;
                study.studyShader = oldShader; study.Rebuild(); ShaderUtil.CompilePass(study.WallRenderer.sharedMaterial, 0, true); study.KeepVisibleForFixedCamera(); Request(camera, target, report); var negative = Save(target, "wall-old-reflection-negative", report); var negativeIdentity = Compare(negative.data.path, direct.data.path, "old-reflection-rejected-IdentityRows", false, false); var retainedGap = Compare(negative.data.path, direct.data.path, "old-reflection-after-declared-row-reverse-diagnostic-only", false, true); report.comparisons.Add(negativeIdentity); report.comparisons.Add(retainedGap); report.oldReflectionRejected = !negativeIdentity.passed;
                report.compilerMessages = new[] { shader, oldShader, controlShader }.SelectMany(s => ShaderUtil.GetShaderMessages(s).Select(message => s.name + ":" + message.severity + ":" + message.message)).ToArray(); Need(report.compilerMessages.Length == 0, "Basis/control shader compilation messages present.");
                report.originalMeshBoundsUnchanged = mesh.bounds == oldBounds; VerifyPreservation(originalFiles, protectedRoots, report); report.noRendererFeatures = NoFeatures(pipeline); VerifyEvidence(input); VerifyCaptured(captured); report.pinnedEvidenceUnchanged = true;
                Need(report.cameraClearControlBitwisePassed && report.cameraPhysicalSignControlPassed && report.shaderOnlyRemovesWrapperReflection && report.cameraDirectBitwisePassed && report.directPriorUnityParityPassed && report.cameraPriorUnityParityPassed && report.oldReflectionRejected && report.originalBC7AndNoiseVerified && report.originalMeshBoundsUnchanged && report.sourceFilesUnchanged && report.sourceAssetSetUnchanged && report.noRendererFeatures && report.pinnedEvidenceUnchanged && report.images.Count == 5 && report.directDraws == 1 && report.cameraRequests == 4 && new[] { direct, projected, negative }.All(image => image.coveredPixels == Width * Height && image.nonfinite == 0), "Wall IdentityRows parity/control/preservation failed."); report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                try { if (!string.IsNullOrEmpty(oldScene) && File.Exists(oldScene)) EditorSceneManager.OpenScene(oldScene, OpenSceneMode.Single); else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); report.restoredScene = SceneManager.GetActiveScene().path; report.sourceSceneRestored = string.Equals(report.restoredScene, oldScene ?? "", StringComparison.OrdinalIgnoreCase) && (oldSceneSha == null || Hash(oldScene) == oldSceneSha); report.passed &= report.sourceSceneRestored; }
                catch (Exception error) { report.passed = false; report.error = (report.error ?? "") + "\nScene restoration failed: " + error; }
                if (target != null) { target.Release(); Object.DestroyImmediate(target); } if (controlMaterial != null) Object.DestroyImmediate(controlMaterial); if (quad != null) Object.DestroyImmediate(quad); if (controlShader != null) Object.DestroyImmediate(controlShader); if (oldShader != null) Object.DestroyImmediate(oldShader); if (shader != null) Object.DestroyImmediate(shader);
                try { if (originalFiles != null) { VerifyPreservation(originalFiles, protectedRoots, report); report.passed &= report.sourceFilesUnchanged && report.sourceAssetSetUnchanged; } if (captured != null) { var restored = AssetDatabase.LoadAssetAtPath<Mesh>(captured.meshAsset); report.originalMeshBoundsUnchanged = restored != null && restored.bounds == oldBounds; report.passed &= report.originalMeshBoundsUnchanged; } }
                catch (Exception error) { report.passed = false; report.error = (report.error ?? "") + "\nFinal preservation failed: " + error; }
                if (owned) File.WriteAllText(Path.Combine(report.output, "native-wall-camera-basis.json"), JsonUtility.ToJson(report, true)); if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static void Request(Camera camera, RenderTexture target, Report report) { RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target }); report.cameraRequests++; }
        static Image Save(RenderTexture target, string label, Report report)
        {
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion(); Need(!request.hasError, "Full raw readback failed."); byte[] raw = request.GetData<byte>().ToArray(); Need(target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat && raw.Length == Width * Height * 16, "Full float4 raw extent required."); string path = Path.Combine(report.output, label + ".raw"); File.WriteAllBytes(path, raw); var image = new Image { label = label, data = Identity(path), components = raw.Length / 4 };
            for (int pixel = 0; pixel < Width * Height; pixel++) { bool changed = false; for (int c = 0; c < 4; c++) { int offset = pixel * 16 + c * 4; if (!float.IsFinite(BitConverter.ToSingle(raw, offset))) image.nonfinite++; changed |= BitConverter.ToInt32(raw, offset) != ClearBits[c]; } if (changed) image.coveredPixels++; }
            report.rawComponents += image.components; report.images.Add(image); Need(image.nonfinite == 0, "Nonfinite raw components in " + label); return image;
        }
        static void CheckPhysicalSign(Image image, Report report)
        {
            byte[] raw = File.ReadAllBytes(image.data.path); for (int pixel = 0; pixel < Width * Height; pixel++) { int offset = pixel * 16; if (BitConverter.ToInt32(raw, offset) != Bits(pixel % Width + .5f) || BitConverter.ToInt32(raw, offset + 4) != Bits(pixel / Width + .5f) || BitConverter.ToSingle(raw, offset + 8) != -1 || BitConverter.ToSingle(raw, offset + 12) != 1) report.cpuPixelCenterFailures++; } report.cameraPhysicalSignControlPassed = report.cpuPixelCenterFailures == 0 && image.coveredPixels == Width * Height;
        }
        static Comparison Compare(string actual, string expected, string label, bool bitwise, bool diagnosticRowReverse)
        {
            byte[] a = File.ReadAllBytes(actual), b = File.ReadAllBytes(expected); Need(a.Length == Width * Height * 16 && a.Length == b.Length, "Full float4 reference extent required."); var comparison = new Comparison { label = label, components = a.Length / 4 };
            for (int offset = 0; offset < a.Length; offset += 4) { int reference = diagnosticRowReverse ? ((Height - 1 - offset / (Width * 16)) * Width * 16) + offset % (Width * 16) : offset; if (BitConverter.ToInt32(a, offset) == BitConverter.ToInt32(b, reference)) continue; comparison.bitDifferentComponents++; float av = BitConverter.ToSingle(a, offset), bv = BitConverter.ToSingle(b, reference), delta = Math.Abs(av - bv); comparison.maximumAbsoluteError = Math.Max(comparison.maximumAbsoluteError, delta); if (!float.IsFinite(av) || !float.IsFinite(bv) || bitwise || delta > 2e-5f + 2e-5f * Math.Abs(bv)) comparison.failingComponents++; } comparison.passed = comparison.failingComponents == 0; return comparison;
        }
        static void VerifyEvidence(Input input)
        {
            Need(input.capturedInput?.sha256 == EndfieldNativeWallSceneStudy.InputSha && input.spatialContract?.sha256 == "27030752767A256FF74EC5C92D575198E3DA8FF53C4F8A94BE900DF2C45B7A72" && input.originalCamera?.sha256 == "ED6E96E2BA36CADF222C0D08297134655F86CA245A73C7CE463898A366FA2A04" && input.priorUnityDirect?.sha256 == "3576191AD1F1E2D16287E54B6DABBDC1B55A6A23BA9D4042F3A8C2E5AFCCE79E", "Original wall/source camera/prior-direct contract changed."); foreach (var file in new[] { input.capturedInput, input.spatialContract, input.originalCamera, input.originalSceneShader, input.basisShader, input.priorUnityDirect, input.priorUnityReport, input.priorUnityReview, input.oldSceneReview, input.meshAsset, input.checker, input.preparation, input.previousFailureArchive, input.controlSourceFormattingProof }) Verify(file);
        }
        static void VerifyCaptured(Captured captured) { foreach (var file in new[] { captured.sourceDto, captured.sourceFrame, captured.vertexAudit, captured.sourceMesh, captured.texture, captured.controlledNoise, captured.preparation }.Concat(captured.production).Concat(captured.vertexConstants).Concat(captured.pixelConstants)) Verify(file); }
        static bool NoFeatures(UniversalRenderPipelineAsset pipeline) { var list = new SerializedObject(pipeline).FindProperty("m_RendererDataList"); Need(list != null, "Renderer data list unavailable."); for (int i = 0; i < list.arraySize; i++) { var data = list.GetArrayElementAtIndex(i).objectReferenceValue; if (data == null) continue; var features = new SerializedObject(data).FindProperty("m_RendererFeatures"); if (features != null && features.arraySize > 0) return false; } return true; }
        static string[] SourcePaths(string[] roots) => roots.SelectMany(root => (Directory.Exists(root) ? Directory.GetFiles(root, "*", SearchOption.AllDirectories) : Array.Empty<string>()).Concat(File.Exists(root + ".meta") ? new[] { root + ".meta" } : Array.Empty<string>())).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        static void VerifyPreservation(Dictionary<string, string> original, string[] roots, Report report) { var now = SourcePaths(roots).ToHashSet(StringComparer.OrdinalIgnoreCase); report.changedSourceFiles = original.Keys.Union(now, StringComparer.OrdinalIgnoreCase).Where(path => !original.TryGetValue(path, out var before) || !File.Exists(path) || Hash(path) != before).OrderBy(path => path).ToArray(); report.sourceFilesUnchanged = report.changedSourceFiles.Length == 0; report.sourceAssetSetUnchanged = now.SetEquals(original.Keys); }
        static bool Within(string path, string root) { string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), parent = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); return string.Equals(full, parent, StringComparison.OrdinalIgnoreCase) || full.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase); }
        static void Verify(FileId file) => Need(file != null && File.Exists(file.path) && new FileInfo(file.path).Length == file.bytes && Hash(file.path) == file.sha256, "Pinned wall basis evidence changed: " + file?.path);
        static FileId Identity(string path) => new FileId { path = Path.GetFullPath(path), sha256 = Hash(path), bytes = new FileInfo(path).Length };
        static T Read<T>(string path) => JsonUtility.FromJson<T>(File.ReadAllText(path));
        static string Hash(string path) { using (var sha = SHA256.Create()) using (var source = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(source)).Replace("-", ""); }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        static int Bits(float value) => BitConverter.SingleToInt32Bits(value);
        static string Arg(string[] args, string key) { int index = Array.IndexOf(args, key); Need(index >= 0 && index + 1 < args.Length, "Supply " + key); return Path.GetFullPath(args[index + 1]); }
        static void Need(bool value, string reason) { if (!value) throw new InvalidDataException(reason); }
    }
}
