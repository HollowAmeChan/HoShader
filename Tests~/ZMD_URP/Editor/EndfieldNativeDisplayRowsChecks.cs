using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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
    /// <summary>Physical and semantic row markers for the unmodified existing display chain; no GUI.</summary>
    public static class EndfieldNativeDisplayRowsChecks
    {
        const int Width = 2560, Height = 1600;
        const string DisplaySha = "0ECC44DABF81A1B9B25D553D46BCEB81BF99EB9272AB43006E61C885E6C5AE7D";
        const string BloomSha = "769B374B830A6A9A69AFDF52F5CF2EF715DE040EED861469B055647E8BC7E25E";
        const string PostSha = "71FFC57B8D0BF6AF8C5454F1D7F2C925E4C64D70E2BDA87E28E3E943E51E2F10";
        const string PostCoreSha = "4D78E6A00EAC5CB400E199533632DFFAFA739F5FAA7624B0B7C394B0C1403A7F";
        [Serializable] public sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] public sealed class Image { public string label, format; public int width, height; public FileId data; }
        [Serializable] public sealed class Comparison { public string label; public int tested, failures; public float maximumError; public bool passed; }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-native-display-rows-v1", output, error, api, device, unity, sourceScene, restoredScene;
            public string boundary = "Independent controlled world-Up ordinary camera marker and physical pixel-code camera marker through existing unmodified DisplaySession and BloomDisplaySession. Native352 uses original zero flips/split identity. A temporary fragment-only UV control preserves the exact production Vertex352. No GUI/screen capture, original game pixel or LUT winner claim; no saved scene, profile or source edits.";
            public string predeclaredSceneRawToTopLeft = "ReverseWholeRows", predeclaredNativeInputToTopLeft = "IdentityRows", predeclaredEncodedToTopLeft = "IdentityRows", predeclaredPresentationToTopLeft = "IdentityRows";
            public string rawStorage = "D3D11 physical viewport y0-first; semantic camera Up is separately marked, never inferred from appearance.";
            public bool passed, sourceSceneRestored, protectedSourceSetUnchanged, sourceFilesUnchanged, noRendererFeatures, sourceStateRestored, halfCalibrationPassed, uvVertexUnchanged, projectionSignNegative;
            public int halfCalibrationTexels, sourceFilesChecked, presentationMaximumByteError, presentationIdentityFailures, presentationReverseNegativeFailures;
            public float[] observedPostVertexFlip, observedSplit0, observedSplit1, observedSplit2, gpuProjection;
            public FileId checker, importedChecker, displaySession, bloomSession, postShader, postCore, spec, uvControlSource;
            public List<Image> images = new List<Image>(); public List<Comparison> comparisons = new List<Comparison>(); public string[] compilerMessages, changedSourceFiles;
        }
        public static void Run()
        {
            var report = new Report(); bool owned = false, oldAsync = ShaderUtil.allowAsyncCompilation;
            string oldScene = SceneManager.GetActiveScene().path; string oldSceneSha = !string.IsNullOrEmpty(oldScene) && File.Exists(oldScene) ? Hash(oldScene) : null;
            string[] protectedRoots = { "Assets/EndfieldPreview", "Assets/EndfieldDisplay", "Assets/EndfieldStudies", "ProjectSettings" };
            Dictionary<string, string> before = null; Shader marker = null, uvShader = null; Material markerMaterial = null, uvMaterial = null; Mesh clip = null, world = null; RenderTexture uvTarget = null;
            try
            {
                var args = Environment.GetCommandLineArgs(); report.output = Arg(args, "-endfieldDisplayRowsOutput"); string spec = Arg(args, "-endfieldDisplayRowsSpec");
                Need(Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode, "Isolated hidden Edit Mode batch required; no window is opened.");
                string project = Path.GetDirectoryName(Application.dataPath), testRoot = Path.GetDirectoryName(project), repo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
                Need(!Directory.Exists(report.output) && !File.Exists(report.output) && !new[] { Application.dataPath, Path.Combine(project, "ProjectSettings"), Path.Combine(project, "Packages") }.Any(path => Within(report.output, path)), "Fresh output outside project assets/settings/packages required.");
                Directory.CreateDirectory(report.output); owned = true; report.sourceScene = oldScene; report.api = SystemInfo.graphicsDeviceType.ToString(); report.device = SystemInfo.graphicsDeviceName; report.unity = Application.unityVersion;
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear && SystemInfo.supportsAsyncGPUReadback, "D3D11 Linear readback required.");
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; Need(pipeline != null && pipeline.renderScale == 1 && NoFeatures(pipeline), "Unchanged scale1 URP without renderer features required."); report.noRendererFeatures = true;
                report.displaySession = Pinned(Path.Combine(testRoot, "Editor/EndfieldNativeDisplaySession.cs"), DisplaySha); report.bloomSession = Pinned(Path.Combine(testRoot, "Editor/EndfieldNativeBloomDisplaySession.cs"), BloomSha);
                report.postShader = Pinned(Path.Combine(repo, "ZMD_URP/Runtime/Shaders/EndfieldNativePost.shader"), PostSha); report.postCore = Pinned(Path.Combine(repo, "ZMD_URP/Runtime/Shaders/EndfieldNativePostCore.hlsl"), PostCoreSha); report.spec = Pinned(spec, EndfieldNativeBloomDisplaySession.SpecSha256);
                report.checker = Identity(Path.Combine(testRoot, "Research/NativeFloorCameraTransport_20261115/DisplayRowsProbeV1/EndfieldNativeDisplayRowsChecks.cs")); report.importedChecker = Pinned(Path.Combine(Application.dataPath, "Editor/EndfieldNativeDisplayRowsChecks.cs"), report.checker.sha256);
                before = SourcePaths(protectedRoots).ToDictionary(path => path, Hash, StringComparer.OrdinalIgnoreCase); report.sourceFilesChecked = before.Count;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var profile = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset); Need(profile != null && profile.Validate(out _), "Existing valid original LUT profile required; no asset creation."); EndfieldNativeDisplayImport.VerifySaved(profile);
                ShaderUtil.allowAsyncCompilation = false; marker = ShaderUtil.CreateShaderAsset(MarkerSource, false); marker.hideFlags = HideFlags.HideAndDontSave; markerMaterial = new Material(marker) { hideFlags = HideFlags.HideAndDontSave }; ShaderUtil.CompilePass(markerMaterial, 0, true);
                clip = Quad(1, 1); world = Quad(1.6f, 1);
                var cameraGO = new GameObject("Independent world-Up and physical-row camera", typeof(Camera), typeof(UniversalAdditionalCameraData)); var camera = cameraGO.GetComponent<Camera>(); camera.enabled = false; camera.transform.SetPositionAndRotation(new Vector3(0, 0, -2), Quaternion.identity); camera.aspect = 1.6f; camera.orthographic = true; camera.orthographicSize = 1; camera.nearClipPlane = .1f; camera.farClipPlane = 100; camera.cullingMask = 1; camera.useOcclusionCulling = false; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(-1, -2, -3, -4); camera.allowHDR = true; camera.allowMSAA = false;
                var data = cameraGO.GetComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.renderShadows = false; data.antialiasing = AntialiasingMode.None; data.dithering = false; data.requiresColorTexture = false; data.requiresDepthTexture = false;
                report.gpuProjection = Matrix(GL.GetGPUProjectionMatrix(camera.projectionMatrix, true)); report.projectionSignNegative = report.gpuProjection[5] < 0; Need(report.projectionSignNegative, "Predeclared ordinary offscreen camera GPU projection Y must be negative.");
                var go = new GameObject("Independent world-Up plane; UV.y1 marks semantic camera Up", typeof(MeshFilter), typeof(MeshRenderer)); var filter = go.GetComponent<MeshFilter>(); filter.sharedMesh = world; var renderer = go.GetComponent<MeshRenderer>(); renderer.sharedMaterial = markerMaterial; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; renderer.bounds = new Bounds(Vector3.zero, Vector3.one * 10000);
                markerMaterial.SetFloat("_Mode", 1); filter.sharedMesh = world;
                using (var semantic = new EndfieldNativeDisplaySession())
                {
                    semantic.Render(camera, profile, 0, 32, 20); Need(semantic.SourceStateRestored, "Semantic source state restoration failed.");
                    var raw = Save(semantic.LinearInput, "world-up-camera-raw", report); var normalized = Save(semantic.NativeInput, "world-up-native-input", report);
                    report.comparisons.Add(CheckSemantic(raw, false)); report.comparisons.Add(CheckSemantic(normalized, true));
                }
                markerMaterial.SetFloat("_Mode", 0); filter.sharedMesh = clip;
                using (var bloom = new EndfieldNativeBloomDisplaySession(profile, spec))
                {
                    bloom.Render(camera, 0); report.sourceStateRestored = bloom.SourceStateRestored; report.halfCalibrationPassed = bloom.InputTransportCalibrationPassed; report.halfCalibrationTexels = bloom.InputTransportCalibrationTexels;
                    var inner = Private<EndfieldNativeDisplaySession>(bloom, "cameraSession"); var native = Private<Material>(bloom, "nativeMaterial");
                    var cameraRaw = Save(inner.LinearInput, "physical-camera-raw", report); var normalized = Save(inner.NativeInput, "physical-normalized-float", report); var half = Save(bloom.NativeInput, "physical-native-half", report);
                    report.comparisons.Add(CheckPattern(cameraRaw, false)); report.comparisons.Add(CheckPattern(normalized, true)); report.comparisons.Add(CheckPattern(half, true));
                    var encoded = Save(bloom.EncodedOutput, "physical-native352-encoded", report); var presentation = Save(bloom.PresentationOutput, "physical-native352-presentation", report); CheckPresentation(encoded, presentation, report);
                    report.observedPostVertexFlip = Vector(native.GetVector("_NativePostVertexFlip")); report.observedSplit0 = Vector(native.GetVector("_NativePostSplit0")); report.observedSplit1 = Vector(native.GetVector("_NativePostSplit1")); report.observedSplit2 = Vector(native.GetVector("_NativePostSplit2"));
                    Need(report.observedPostVertexFlip[0] == 0 && report.observedPostVertexFlip[1] == 0 && report.observedSplit0.SequenceEqual(new[] { 1f, 0f, -.5f, -1f }) && report.observedSplit1.SequenceEqual(new[] { 1f, 1f, 0f, 0f }) && report.observedSplit2.SequenceEqual(report.observedSplit1), "Original zero flip/split identity contract changed.");
                    string production = File.ReadAllText(report.postShader.path), control = production.Replace("Hidden/HoShader/Endfield/NativePost", "Hidden/EndfieldTests/NativeDisplayRowsUVControl").Replace("#include \"EndfieldNativePostCore.hlsl\"", "#include \"Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativePostCore.hlsl\"");
                    string vertex = Function(production, "Varyings352 Vertex352("); int fragment = control.IndexOf("float4 Fragment352(", StringComparison.Ordinal), body = control.IndexOf('{', fragment), end = FunctionEnd(control, body);
                    control = control.Substring(0, body) + "{\nfloat2 inputUV;\nif(!EndfieldNativePostInputUV(input.uv,_NativePostSplit0,_NativePostSplit1,_NativePostSplit2,inputUV))return float4(-9,-9,-9,-9);\nreturn float4(input.uv,inputUV);\n}" + control.Substring(end + 1);
                    report.uvVertexUnchanged = vertex == Function(control, "Varyings352 Vertex352("); Need(report.uvVertexUnchanged, "Temporary UV control must preserve exact original Vertex352 text.");
                    string controlPath = Path.Combine(report.output, "native352-uv-control.shader"); File.WriteAllText(controlPath, control); report.uvControlSource = Identity(controlPath);
                    uvShader = ShaderUtil.CreateShaderAsset(control, false); uvShader.hideFlags = HideFlags.HideAndDontSave; uvMaterial = new Material(uvShader) { hideFlags = HideFlags.HideAndDontSave }; uvMaterial.CopyPropertiesFromMaterial(native); Need(uvMaterial.shader == uvShader, "Copied properties must retain independent UV control shader."); ShaderUtil.CompilePass(uvMaterial, 1, true);
                    uvTarget = new RenderTexture(new RenderTextureDescriptor(Width, Height) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, msaaSamples = 1, depthBufferBits = 0, sRGB = false, useMipMap = false }) { hideFlags = HideFlags.HideAndDontSave }; Need(uvTarget.Create(), "UV marker target unavailable.");
                    using (var command = new CommandBuffer()) { command.SetRenderTarget(uvTarget); command.SetViewport(new Rect(0, 0, Width, Height)); command.DrawProcedural(Matrix4x4.identity, uvMaterial, 1, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(command); }
                    report.comparisons.Add(CheckUv(Save(uvTarget, "native352-uv-physical-marker", report)));
                }
                report.compilerMessages = new[] { marker, uvShader }.SelectMany(shader => ShaderUtil.GetShaderMessages(shader).Select(message => shader.name + ":" + message.severity + ":" + message.message)).ToArray(); Need(report.compilerMessages.Length == 0, "Marker/control shader compilation messages present.");
                foreach (var file in new[] { report.checker, report.importedChecker, report.displaySession, report.bloomSession, report.postShader, report.postCore, report.spec }) Pinned(file.path, file.sha256);
                VerifyPreservation(before, protectedRoots, report); report.noRendererFeatures &= NoFeatures(pipeline);
                Need(report.comparisons.Count == 6 && report.comparisons.All(comparison => comparison.passed) && report.uvVertexUnchanged && report.halfCalibrationPassed && report.halfCalibrationTexels == 221 && report.sourceStateRestored && report.noRendererFeatures && report.presentationIdentityFailures == 0 && report.presentationReverseNegativeFailures > 1000 && report.sourceFilesUnchanged && report.protectedSourceSetUnchanged, "Predeclared display row contract/preservation failed."); report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                if (uvTarget != null) { uvTarget.Release(); Object.DestroyImmediate(uvTarget); } if (uvMaterial != null) Object.DestroyImmediate(uvMaterial); if (uvShader != null) Object.DestroyImmediate(uvShader); if (markerMaterial != null) Object.DestroyImmediate(markerMaterial); if (marker != null) Object.DestroyImmediate(marker); if (clip != null) Object.DestroyImmediate(clip); if (world != null) Object.DestroyImmediate(world);
                try { if (!string.IsNullOrEmpty(oldScene) && File.Exists(oldScene)) EditorSceneManager.OpenScene(oldScene, OpenSceneMode.Single); else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); report.restoredScene = SceneManager.GetActiveScene().path; report.sourceSceneRestored = report.restoredScene == (oldScene ?? "") && (oldSceneSha == null || Hash(oldScene) == oldSceneSha); report.passed &= report.sourceSceneRestored; if (before != null) { VerifyPreservation(before, protectedRoots, report); report.passed &= report.sourceFilesUnchanged && report.protectedSourceSetUnchanged; } }
                catch (Exception error) { report.passed = false; report.error = (report.error ?? "") + "\nRestoration failed: " + error; }
                if (owned) File.WriteAllText(Path.Combine(report.output, "native-display-rows.json"), JsonUtility.ToJson(report, true)); if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }
        static Comparison CheckSemantic(Image image, bool reversed)
        {
            byte[] raw = File.ReadAllBytes(image.data.path); var comparison = new Comparison { label = image.label, tested = image.width * image.height * 4 };
            for (int y = 0; y < image.height; y++) for (int x = 0; x < image.width; x++) { float[] expected = { (x + .5f) / image.width, ((reversed ? image.height - 1 - y : y) + .5f) / image.height, -1, 1 }; for (int c = 0; c < 4; c++) Check(BitConverter.ToSingle(raw, ((y * image.width + x) * 4 + c) * 4), expected[c], 2e-6f, comparison); }
            comparison.passed = comparison.failures == 0; return comparison;
        }
        static Comparison CheckPattern(Image image, bool reversed)
        {
            byte[] raw = File.ReadAllBytes(image.data.path); bool half = image.format == "RGBA16Float"; int stride = half ? 2 : 4; var comparison = new Comparison { label = image.label, tested = Width * Height * 4 };
            for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) { int sourceY = reversed ? Height - 1 - y : y; float[] expected = { (x / 257 % 8) * .125f, (sourceY / 113 % 8) * .125f, ((x / 43 + sourceY / 79) % 8) * .125f, 1 }; for (int c = 0; c < 4; c++) { int offset = ((y * Width + x) * 4 + c) * stride; float actual = half ? Mathf.HalfToFloat(BitConverter.ToUInt16(raw, offset)) : BitConverter.ToSingle(raw, offset); Check(actual, expected[c], 0, comparison); } }
            comparison.passed = comparison.failures == 0; return comparison;
        }
        static Comparison CheckUv(Image image)
        {
            byte[] raw = File.ReadAllBytes(image.data.path); var comparison = new Comparison { label = image.label, tested = Width * Height * 4 };
            for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) for (int c = 0; c < 4; c++) Check(BitConverter.ToSingle(raw, ((y * Width + x) * 4 + c) * 4), c % 2 == 0 ? (x + .5f) / Width : (y + .5f) / Height, 2e-6f, comparison);
            comparison.passed = comparison.failures == 0; return comparison;
        }
        static void CheckPresentation(Image encoded, Image presentation, Report report)
        {
            byte[] source = File.ReadAllBytes(encoded.data.path), actual = File.ReadAllBytes(presentation.data.path);
            for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) for (int c = 0; c < 4; c++) { int index = (y * Width + x) * 4 + c; float value = c == 3 ? 1 : Mathf.Clamp01(BitConverter.ToSingle(source, index * 4)); int expected = (int)Math.Round(value * 255.0, MidpointRounding.ToEven), delta = Math.Abs(actual[index] - expected); report.presentationMaximumByteError = Math.Max(report.presentationMaximumByteError, delta); if (delta > 1) report.presentationIdentityFailures++; int opposite = ((Height - 1 - y) * Width + x) * 4 + c; float wrong = c == 3 ? 1 : Mathf.Clamp01(BitConverter.ToSingle(source, opposite * 4)); if (Math.Abs(actual[index] - (int)Math.Round(wrong * 255.0, MidpointRounding.ToEven)) > 1) report.presentationReverseNegativeFailures++; }
        }
        static void Check(float actual, float expected, float tolerance, Comparison comparison) { float delta = Math.Abs(actual - expected); comparison.maximumError = Math.Max(comparison.maximumError, delta); if (!float.IsFinite(actual) || delta > tolerance) comparison.failures++; }
        static Image Save(RenderTexture target, string label, Report report)
        {
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion(); Need(!request.hasError, "Raw readback failed: " + label); byte[] bytes = request.GetData<byte>().ToArray(); string format; int stride;
            if (target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat) { format = "RGBA32Float"; stride = 16; for (int i = 0; i < bytes.Length; i += 4) Need(float.IsFinite(BitConverter.ToSingle(bytes, i)), "Nonfinite float marker."); }
            else if (target.graphicsFormat == GraphicsFormat.R16G16B16A16_SFloat) { format = "RGBA16Float"; stride = 8; for (int i = 0; i < bytes.Length; i += 2) Need(float.IsFinite(Mathf.HalfToFloat(BitConverter.ToUInt16(bytes, i))), "Nonfinite half marker."); }
            else { Need(target.graphicsFormat == GraphicsFormat.R8G8B8A8_SRGB, "Unexpected marker format."); format = "RGBA8SRGB"; stride = 4; }
            Need(bytes.Length == target.width * target.height * stride, "Full marker extent required."); string path = Path.Combine(report.output, label + ".raw"); File.WriteAllBytes(path, bytes); var image = new Image { label = label, format = format, width = target.width, height = target.height, data = Identity(path) }; report.images.Add(image); return image;
        }
        static Mesh Quad(float x, float y) { var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave }; mesh.vertices = new[] { new Vector3(-x, -y, 0), new Vector3(x, -y, 0), new Vector3(-x, y, 0), new Vector3(x, y, 0) }; mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) }; mesh.triangles = new[] { 0, 3, 1, 3, 0, 2 }; mesh.RecalculateBounds(); return mesh; }
        static T Private<T>(object instance, string field) where T : class { var value = instance.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(instance) as T; Need(value != null, "Read-only existing session field unavailable: " + field); return value; }
        static string Function(string source, string signature) { int start = source.IndexOf(signature, StringComparison.Ordinal), body = source.IndexOf('{', start); Need(start >= 0 && body >= 0, "Exact original function unavailable."); return source.Substring(start, FunctionEnd(source, body) - start + 1); }
        static int FunctionEnd(string source, int body) { int depth = 0; for (int i = body; i < source.Length; i++) { if (source[i] == '{') depth++; else if (source[i] == '}' && --depth == 0) return i; } throw new InvalidDataException("Unbalanced source function."); }
        static float[] Vector(Vector4 value) => new[] { value.x, value.y, value.z, value.w };
        static float[] Matrix(Matrix4x4 matrix) { var values = new float[16]; for (int i = 0; i < 16; i++) values[i] = matrix[i]; return values; }
        static string[] SourcePaths(string[] roots) => roots.SelectMany(root => Directory.GetFiles(root, "*", SearchOption.AllDirectories).Concat(File.Exists(root + ".meta") ? new[] { root + ".meta" } : Array.Empty<string>())).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        static void VerifyPreservation(Dictionary<string, string> before, string[] roots, Report report) { var now = SourcePaths(roots).ToHashSet(StringComparer.OrdinalIgnoreCase); report.changedSourceFiles = before.Keys.Union(now, StringComparer.OrdinalIgnoreCase).Where(path => !before.TryGetValue(path, out string hash) || !File.Exists(path) || Hash(path) != hash).OrderBy(path => path).ToArray(); report.sourceFilesUnchanged = report.changedSourceFiles.Length == 0; report.protectedSourceSetUnchanged = now.SetEquals(before.Keys); }
        static bool NoFeatures(UniversalRenderPipelineAsset pipeline) { var list = new SerializedObject(pipeline).FindProperty("m_RendererDataList"); Need(list != null, "Renderer data unavailable."); for (int i = 0; i < list.arraySize; i++) { var renderer = list.GetArrayElementAtIndex(i).objectReferenceValue; if (renderer != null) { var features = new SerializedObject(renderer).FindProperty("m_RendererFeatures"); if (features != null && features.arraySize != 0) return false; } } return true; }
        static bool Within(string path, string root) { string full = Path.GetFullPath(path).TrimEnd('\\', '/'), parent = Path.GetFullPath(root).TrimEnd('\\', '/'); return string.Equals(full, parent, StringComparison.OrdinalIgnoreCase) || full.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase); }
        static FileId Pinned(string path, string expected) { var result = Identity(path); Need(result.sha256 == expected, "Frozen display row source changed: " + path); return result; }
        static FileId Identity(string path) => new FileId { path = Path.GetFullPath(path), sha256 = Hash(path), bytes = new FileInfo(path).Length };
        static string Hash(string path) { using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
        static string Arg(string[] args, string key) { int index = Array.IndexOf(args, key); Need(index >= 0 && index + 1 < args.Length, "Supply " + key); return Path.GetFullPath(args[index + 1]); }
        static void Need(bool value, string reason) { if (!value) throw new InvalidDataException(reason); }
        const string MarkerSource = @"Shader ""Hidden/EndfieldTests/NativeDisplayRowsMarker""
{
    Properties { _Mode(""Independent semantic world-Up marker"",Float)=0 }
    SubShader
    {
        Tags { ""RenderPipeline""=""UniversalPipeline"" }
        Pass
        {
            Tags { ""LightMode""=""SRPDefaultUnlit"" }
            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include ""Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl""
            float _Mode;
            struct Attributes { float3 position:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.position = _Mode>.5 ? TransformObjectToHClip(input.position) : float4(input.position.xy,.5,1);
                output.uv = input.uv;
                return output;
            }
            float4 Fragment(Varyings input):SV_Target
            {
                if(_Mode>.5) return float4(input.uv,_ProjectionParams.x,1);
                uint2 pixel=uint2(input.position.xy);
                return float4((pixel.x/257u)%8u,(pixel.y/113u)%8u,((pixel.x/43u)+(pixel.y/79u))%8u,8u)*.125;
            }
            ENDHLSL
        }
    }
}";
    }
}
