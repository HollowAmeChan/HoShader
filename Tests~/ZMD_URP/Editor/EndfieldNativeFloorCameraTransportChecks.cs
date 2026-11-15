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
    /// <summary>Transient floor-only SRP camera transport, never edits package or saved scenes.</summary>
    public static class EndfieldNativeFloorCameraTransportChecks
    {
        const string CapturedSha = "239BE41322E91CA22696B25A4332A805888F387DE0C0BD4A9E98B3A3EFEE3C5A";
        const int Width = 2560, Height = 1600;
        static readonly Color Clear = new Color(-16, -8, -4, -2);
#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Mip { public int level, width, height, offset, bytes; public string sha256; }
        [Serializable] sealed class TextureInput { public int slot, width, height, mipCount; public string name, format; public bool sRGB; public FileId payload; public Mip[] mips; }
        [Serializable] sealed class FloorRow { public int @event; public string meshAsset; public bool originalVolumetricBranchEnabled; public FileId sourceMesh; public FileId[] vertexConstants, pixelConstants; }
        [Serializable] sealed class Captured { public string schema; public int width, height; public TextureInput[] textures; public FloorRow[] rows; public FileId[] production; }
        [Serializable] sealed class Input
        {
            public string schema, predeterminedPhysicalRowRelation, rowRelationReason, derivativeRelation, boundary;
            public int width, height, expectedCameraProjectionSign; public FileId capturedInput, directUnityResult, nativeRasterAudit, studyShader, checker, preparation; public FileId[] projectionEvidence;
        }
#pragma warning restore CS0649
        [Serializable] sealed class Image
        {
            public string label, route, raw, sha256; public int @event, sampler, target, diagnostic, components, nonfinite, changedPixels; public bool restoreNativeY;
            public float minimum, maximum, observedProjectionSign;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-floor-camera-transport-v1", input, inputSha256, output, error, device, api, unity, sourceScene, studyShaderSha256, boundary;
            public string predeterminedPhysicalRowRelation, rowRelationReason, derivativeRelation;
            public bool passed, originalAssetsUnchanged, originalMeshBoundsUnchanged, cameraClearControlBitwisePassed, cameraProjectionSignObserved, noRendererFeatureAdded = true;
            public bool pixelParityAccepted = false, gameFrameParity = false, freeCameraValidated = false;
            public int width = Width, height = Height, expectedCameraProjectionSign, directDraws, cameraRequests, sourceFilesChecked; public long components;
            public float renderScale; public string[] compilerMessages, rendererFeatures, changedSourceFiles;
            public List<Image> images = new List<Image>();
        }
        sealed class Bound : IDisposable
        {
            public readonly Material Material; readonly ComputeBuffer[] constants = new ComputeBuffer[6];
            public Bound(Shader shader, FloorRow row, int sampler, Texture2D sdf, Texture2D floor)
            {
                bool hg = row.@event == 54; string p = hg ? "EFF54" : "EFF87";
                string[] names = { "EFFV_RawCB0", "EFFV_RawCB1", "EFFV_RawCB2", p + "_RawCB0", p + "_RawCB1", p + "_RawCB2" };
                int[] sizes = hg ? new[] { 1312, 320, 65456, 448, 448, 112 } : new[] { 1312, 320, 65456, 720, 1408, 112 };
                var files = row.vertexConstants.Concat(row.pixelConstants).ToArray(); Need(files.Length == 6, "Original raw CBs required.");
                Material = new Material(shader) { name = "Floor-only captured transport " + row.@event + "/" + sampler, hideFlags = HideFlags.HideAndDontSave, renderQueue = 1001 };
                if (hg) Material.EnableKeyword("EFFT_HGBUFFER"); if (sampler == 1) Material.EnableKeyword("EFFT_REPEAT");
                try
                {
                    for (int i = 0; i < files.Length; i++) { Verify(files[i]); byte[] raw = File.ReadAllBytes(files[i].path); Need(raw.Length == sizes[i], "Original raw CB extent mismatch."); var words = new uint[raw.Length / 4]; Buffer.BlockCopy(raw, 0, words, 0, raw.Length); constants[i] = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); constants[i].SetData(words); Material.SetConstantBuffer(Shader.PropertyToID(names[i]), constants[i], 0, raw.Length); }
                    if (!hg) Need(BitConverter.ToSingle(File.ReadAllBytes(row.pixelConstants[1].path), 83 * 16 + 8) == 0, "Missing captured 3D scattering is active.");
                    Material.SetTexture("_EndfieldFloorSDF", sdf); Material.SetTexture("_EndfieldFloorBase", floor);
                }
                catch { Dispose(); throw; }
            }
            public void Dispose() { foreach (var c in constants) c?.Dispose(); if (Material != null) Object.DestroyImmediate(Material); }
        }

        public static void Run()
        {
            var report = new Report(); bool owned = false, oldAsync = ShaderUtil.allowAsyncCompilation; Scene study = default; string oldScene = SceneManager.GetActiveScene().path;
            Shader shader = null, clearShader = null; Material clearMaterial = null; Mesh clearMesh = null; Texture2D[] textures = null; RenderTexture target = null;
            var materials = new List<Bound>(); Dictionary<string, string> sourceFiles = null;
            try
            {
                var args = Environment.GetCommandLineArgs(); report.input = Arg(args, "-endfieldFloorCameraTransportInput"); report.output = Arg(args, "-endfieldFloorCameraTransportOutput");
                Need(!Directory.Exists(report.output) && !File.Exists(report.output), "Fresh transport result directory required."); Directory.CreateDirectory(report.output); owned = true; report.inputSha256 = Hash(report.input);
                var input = Read<Input>(report.input); report.predeterminedPhysicalRowRelation = input.predeterminedPhysicalRowRelation; report.rowRelationReason = input.rowRelationReason; report.derivativeRelation = input.derivativeRelation; report.boundary = input.boundary; report.expectedCameraProjectionSign = input.expectedCameraProjectionSign;
                Need(input.schema == "endfield-native-floor-camera-transport-input-v1" && input.width == Width && input.height == Height && input.expectedCameraProjectionSign == -1 && input.predeterminedPhysicalRowRelation == "ReverseCompleteCameraRows", "Predeclared transport contract changed.");
                foreach (var f in new[] { input.capturedInput, input.directUnityResult, input.nativeRasterAudit, input.studyShader, input.checker, input.preparation }.Concat(input.projectionEvidence)) Verify(f);
                Need(input.capturedInput.sha256 == CapturedSha, "Captured source contract changed."); var captured = Read<Captured>(input.capturedInput.path); Need(captured.schema == "endfield-captured-floor-unity-input-v1" && captured.width == Width && captured.height == Height && captured.rows?.Length == 2 && captured.textures?.Length == 2, "Complete original Floor input required."); foreach (var f in captured.production) Verify(f);
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsAsyncGPUReadback && QualitySettings.activeColorSpace == ColorSpace.Linear, "D3D11 raw readback / Linear required.");
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; Need(pipeline != null && pipeline.renderScale == 1, "Active URP and renderScale1 required; do not alter saved pipeline assets."); report.renderScale = pipeline.renderScale; report.rendererFeatures = Features(pipeline);
                report.sourceScene = oldScene; report.unity = Application.unityVersion; report.api = SystemInfo.graphicsDeviceType.ToString(); report.device = SystemInfo.graphicsDeviceName;
                sourceFiles = Directory.GetFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories).ToDictionary(Path.GetFullPath, Hash, StringComparer.OrdinalIgnoreCase); report.sourceFilesChecked = sourceFiles.Count;
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(captured.rows[0].meshAsset); Need(mesh != null && mesh.vertexCount == 4 && mesh.subMeshCount == 1 && mesh.GetIndexCount(0) == 6, "Original four-vertex source mesh required."); Bounds oldBounds = mesh.bounds;
                report.studyShaderSha256 = Hash(input.studyShader.path); shader = ShaderUtil.CreateShaderAsset(File.ReadAllText(input.studyShader.path), false); Need(shader != null && shader.name == "Hidden/EndfieldTests/NativeFloorCameraTransport", "Transient study shader unavailable."); shader.hideFlags = HideFlags.HideAndDontSave;
                textures = captured.textures.Select(Load).ToArray(); ShaderUtil.allowAsyncCompilation = false;
                foreach (var row in captured.rows) for (int mode = 0; mode < 2; mode++) { var bound = new Bound(shader, row, mode, textures[0], textures[1]); materials.Add(bound); ShaderUtil.CompilePass(bound.Material, 0, true); }
                report.compilerMessages = ShaderUtil.GetShaderMessages(shader).Select(m => m.severity + ":" + m.message).ToArray(); Need(report.compilerMessages.Length == 0, "Study shader compiler messages present.");
                study = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var cameraGO = new GameObject("Explicit floor-only transport camera", typeof(Camera), typeof(UniversalAdditionalCameraData)); var camera = cameraGO.GetComponent<Camera>(); camera.enabled = false; camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear; camera.cullingMask = 1; camera.useOcclusionCulling = false; camera.aspect = 1.6f; camera.allowHDR = true; camera.allowMSAA = false; camera.nearClipPlane = .1f; camera.farClipPlane = 1000;
                var cameraData = cameraGO.GetComponent<UniversalAdditionalCameraData>(); cameraData.renderPostProcessing = false; cameraData.antialiasing = AntialiasingMode.None; cameraData.dithering = false; cameraData.stopNaN = false; cameraData.renderShadows = false; cameraData.requiresColorTexture = false; cameraData.requiresDepthTexture = false;
                clearShader = ShaderUtil.CreateShaderAsset("Shader \"Hidden/EndfieldTests/FloorExactClear\"{SubShader{Tags{\"RenderPipeline\"=\"UniversalPipeline\" \"Queue\"=\"Background\"}Pass{Tags{\"LightMode\"=\"SRPDefaultUnlit\"}Cull Off ZWrite Off ZTest Always Blend Off HLSLPROGRAM\n#pragma target 5.0\n#pragma vertex V\n#pragma fragment F\nfloat4 _TransportClear;float4 V(float3 p:POSITION):SV_Position{return float4(p.xy,0.5,1);}float4 F():SV_Target{return _TransportClear;}\nENDHLSL}}}", false); clearMaterial = new Material(clearShader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 1000 }; clearMaterial.SetVector("_TransportClear", Clear);
                clearMesh = new Mesh { name = "Explicit transport constant-clear quad; not stage geometry", hideFlags = HideFlags.HideAndDontSave }; clearMesh.vertices = new[] { new Vector3(-1,-1,0), new Vector3(1,-1,0), new Vector3(-1,1,0), new Vector3(1,1,0) }; clearMesh.triangles = new[] { 0,3,1,3,0,2 }; clearMesh.RecalculateBounds();
                var clearGO = new GameObject("Explicit constant-clear control only", typeof(MeshFilter), typeof(MeshRenderer)); clearGO.GetComponent<MeshFilter>().sharedMesh = clearMesh; var clearRenderer = clearGO.GetComponent<MeshRenderer>(); clearRenderer.sharedMaterial = clearMaterial; Configure(clearRenderer, camera);
                var floorGO = new GameObject("Original Floor-only transport geometry", typeof(MeshFilter), typeof(MeshRenderer)); floorGO.GetComponent<MeshFilter>().sharedMesh = mesh; var floorRenderer = floorGO.GetComponent<MeshRenderer>(); Configure(floorRenderer, camera); floorRenderer.enabled = false;
                target = new RenderTexture(new RenderTextureDescriptor(Width, Height) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, depthBufferBits = 24, msaaSamples = 1, sRGB = false, useMipMap = false, autoGenerateMips = false }) { hideFlags = HideFlags.HideAndDontSave }; Need(target.Create() && target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat, "Exact Float target required.");
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target }); report.cameraRequests++; var clearImage = Save(target, report, "explicit-clear-control", "camera", 0, 0, 0, 0, true); Need(clearImage.changedPixels == 0 && clearImage.nonfinite == 0, "Camera constant-clear transport changed; refuse background masks/fits."); report.cameraClearControlBitwisePassed = true;
                foreach (var row in captured.rows)
                {
                    int modes = row.@event == 54 ? 1 : 2;
                    for (int mode = 0; mode < modes; mode++) for (int mrt = 0; mrt < (row.@event == 54 ? 5 : 2); mrt++)
                    {
                        var bound = materials.Single(b => b.Material.name.EndsWith(row.@event + "/" + mode, StringComparison.Ordinal)); Both(bound.Material, floorRenderer, mesh, camera, target, report, row.@event, mode, mrt, 0);
                    }
                }
                var forward = materials.Single(b => b.Material.name.EndsWith("87/0", StringComparison.Ordinal)).Material;
                for (int diagnostic = 1; diagnostic <= 6; diagnostic++) Both(forward, floorRenderer, mesh, camera, target, report, 87, 0, 0, diagnostic);
                forward.SetFloat("_EFTransportCamera", 1); forward.SetFloat("_EFTransportRestoreNativeY", 0); forward.SetFloat("_EFTransportDiagnostic", 1); floorRenderer.sharedMaterial = forward; floorRenderer.enabled = true; Configure(floorRenderer, camera); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target }); report.cameraRequests++; Save(target, report, "87-clamp-diagnostic1-camera-unrestored-y", "camera-negative-unrestored-y", 87, 0, 0, 1, false);
                report.cameraProjectionSignObserved = report.images.Where(i => i.route == "camera" && i.diagnostic == 1).All(i => i.observedProjectionSign == -1); Need(report.cameraProjectionSignObserved, "Observed camera projection sign differs from predeclared mapping; do not choose another flip.");
                report.originalMeshBoundsUnchanged = mesh.bounds == oldBounds; report.changedSourceFiles = ChangedSources(sourceFiles); report.originalAssetsUnchanged = report.changedSourceFiles.Length == 0;
                Need(report.originalMeshBoundsUnchanged && report.originalAssetsUnchanged && report.images.Count == 32 && report.directDraws == 15 && report.cameraRequests == 17 && report.images.All(i => i.nonfinite == 0), "Transport execution or preservation controls failed."); report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync; foreach (var b in materials) b.Dispose();
                if (target != null) { target.Release(); Object.DestroyImmediate(target); } if (textures != null) foreach (var t in textures) Object.DestroyImmediate(t); if (clearMaterial != null) Object.DestroyImmediate(clearMaterial); if (clearMesh != null) Object.DestroyImmediate(clearMesh); if (clearShader != null) Object.DestroyImmediate(clearShader); if (shader != null) Object.DestroyImmediate(shader);
                if (study.IsValid() && study.isLoaded && !string.IsNullOrEmpty(oldScene) && File.Exists(oldScene)) EditorSceneManager.OpenScene(oldScene, OpenSceneMode.Single);
                if (sourceFiles != null) { report.changedSourceFiles = ChangedSources(sourceFiles); report.originalAssetsUnchanged = report.changedSourceFiles.Length == 0; if (!report.originalAssetsUnchanged) report.passed = false; }
                if (owned) File.WriteAllText(Path.Combine(report.output, "native-floor-camera-transport.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false)); if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static void Both(Material material, MeshRenderer renderer, Mesh mesh, Camera camera, RenderTexture target, Report report, int @event, int sampler, int mrt, int diagnostic)
        {
            material.SetFloat("_EFTransportTarget", mrt); material.SetFloat("_EFTransportDiagnostic", diagnostic); material.SetFloat("_EFTransportRestoreNativeY", 1); material.SetFloat("_EFTransportCamera", 0); renderer.sharedMaterial = material; renderer.enabled = false;
            string stem = @event + "-" + (sampler == 0 ? "clamp" : "repeat") + (diagnostic == 0 ? "-mrt" + mrt : "-diagnostic" + diagnostic);
            using (var command = new CommandBuffer()) { command.SetRenderTarget(target); command.ClearRenderTarget(true, true, Clear, 1); command.SetViewport(new Rect(0, 0, Width, Height)); command.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0); Graphics.ExecuteCommandBuffer(command); } report.directDraws++; Save(target, report, stem + "-direct", "direct", @event, sampler, mrt, diagnostic, true);
            material.SetFloat("_EFTransportCamera", 1); renderer.enabled = true; Configure(renderer, camera); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target }); report.cameraRequests++; Save(target, report, stem + "-camera", "camera", @event, sampler, mrt, diagnostic, true);
        }
        static void Configure(MeshRenderer renderer, Camera camera) { renderer.bounds = new Bounds(camera.transform.position, Vector3.one * 10000); renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off; renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; }
        static Image Save(RenderTexture target, Report report, string label, string route, int @event, int sampler, int mrt, int diagnostic, bool restoreY)
        {
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion(); Need(!request.hasError, "Camera transport raw readback failed."); byte[] raw = request.GetData<byte>().ToArray(); Need(raw.Length == Width * Height * 16, "Camera transport physical extent changed.");
            var result = new Image { label = label, route = route, @event = @event, sampler = sampler, target = mrt, diagnostic = diagnostic, restoreNativeY = restoreY, raw = Path.Combine(report.output, label + ".raw"), sha256 = Hash(raw), components = raw.Length / 4, minimum = float.PositiveInfinity, maximum = float.NegativeInfinity }; File.WriteAllBytes(result.raw, raw);
            bool projectionSeen = false;
            for (int pixel = 0; pixel < Width * Height; pixel++) { bool changed = false; for (int c = 0; c < 4; c++) { float value = BitConverter.ToSingle(raw, pixel * 16 + c * 4); if (!float.IsFinite(value)) result.nonfinite++; else { result.minimum = Math.Min(result.minimum, value); result.maximum = Math.Max(result.maximum, value); } changed |= Bits(value) != Bits(Clear[c]); } if (changed) { result.changedPixels++; if (diagnostic == 1) { float sign = BitConverter.ToSingle(raw, pixel * 16 + 12); if (!projectionSeen) { result.observedProjectionSign = sign; projectionSeen = true; } else Need(sign == result.observedProjectionSign, "Projection sign marker varies across original geometry."); } } }
            report.components += result.components; report.images.Add(result); return result;
        }
        static Texture2D Load(TextureInput input) { Verify(input.payload); Need(input.width == 2048 && input.height == 2048 && input.format == "BC7" && !input.sRGB && input.mipCount == (input.slot == 0 ? 1 : 12), "Original linear BC7 input required."); byte[] raw = File.ReadAllBytes(input.payload.path); var texture = new Texture2D(2048, 2048, TextureFormat.BC7, input.mipCount, true) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, anisoLevel = 1 }; texture.LoadRawTextureData(raw); texture.Apply(false, false); Need(!GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat) && texture.GetRawTextureData<byte>().ToArray().SequenceEqual(raw), "Source BC7 transport changed."); return texture; }
        static string[] Features(UniversalRenderPipelineAsset pipeline) { var result = new List<string>(); var serialized = new SerializedObject(pipeline); var list = serialized.FindProperty("m_RendererDataList"); if (list == null) return new[] { "RendererDataList not exposed" }; for (int i = 0; i < list.arraySize; i++) { var data = list.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererData; if (data == null) continue; foreach (var f in data.rendererFeatures) if (f != null) result.Add(data.name + "/" + f.name + ":active=" + f.isActive); } return result.ToArray(); }
        static string[] ChangedSources(Dictionary<string, string> before) { var after = Directory.GetFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories).Select(Path.GetFullPath).ToArray(); return before.Keys.Union(after, StringComparer.OrdinalIgnoreCase).Where(path => !before.TryGetValue(path, out var oldHash) || !File.Exists(path) || Hash(path) != oldHash).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray(); }
        static T Read<T>(string path) where T : class => JsonUtility.FromJson<T>(File.ReadAllText(path)) ?? throw new InvalidDataException("Invalid JSON " + path);
        static void Verify(FileId f) => Need(f != null && File.Exists(f.path) && new FileInfo(f.path).Length == f.bytes && Hash(f.path) == f.sha256, "Pinned transport source changed: " + f?.path);
        static int Bits(float value) => BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
        static string Hash(string path) => Hash(File.ReadAllBytes(path)); static string Hash(byte[] raw) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(raw)).Replace("-", ""); }
        static string Arg(string[] args, string key) { int i = Array.IndexOf(args, key); Need(i >= 0 && i + 1 < args.Length, "Supply " + key); return Path.GetFullPath(args[i + 1]); }
        static void Need(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); }
    }
}
