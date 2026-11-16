using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Original captured VS/PS with controlled wall/normal inputs; no scene AO claim.</summary>
    public static class EndfieldNativeVisibilityCandidateV2Checks
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const string ShaderName = "Hidden/HoShader/Endfield/NativeVisibilitySHCandidatePrecise4";
#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Constant { public string stage; public int slot; public FileId data; }
        [Serializable] sealed class Input
        {
            public string schema, label, boundary, output; public int width, height, initialStencil, instanceCount;
            public bool frontCounterClockwise; public FileId depthVertex, depthPixel, sphereVertex, spherePixel, sphereVertices, sphereIndices, fullDepth, fullNormals, logShLut;
            public Constant[] constants;
        }
        [Serializable] sealed class Row { public string label; public bool invertCulling, requireRawExact; public FileId input, originalReport, expectedSh, expectedHalfDepth; }
        [Serializable] sealed class Manifest
        {
            public string schema, boundary, normalUploadRoute; public bool originalGameFrame, capturedRuntimeStatesKnown, dynamicCpuUploadProven;
            public FileId originalOracleAudit, mechanicalPortReport, productionShader, productionHelper; public FileId[] productionIncludes, oracleBuild;
            public FileId predecessor, previousUnityFailure, previousFormatProbe, checker;
            public FileId originalUnityFixture, candidateShaderSource, candidatePixelSource, candidateHelper, candidateChecker, stateCalibrationAudit, preciseNativeAudit;
            public Row[] rows;
        }
        [Serializable] sealed class OriginalReport
        {
            public string schema, input, inputSha256, error; public bool executionPassed, validationPassed, allOriginalProgramsUnchanged, allCapturedCbWindowsUnchanged, originalGameFrameReplay, capturedRuntimeStateDescriptionsKnown;
        }
#pragma warning restore CS0649
        [Serializable] sealed class Observation
        {
            public string label, raw, actualSha256, expectedSha256;
            public bool passed, rawExactlyEqual, invertCulling, nativeFrontCounterClockwise;
            public int comparedComponents, mismatchedRawBytes, mismatchedRawComponents, failedComponents, nonfiniteComponents, nonzeroPixels;
            public float maximumAbsoluteError;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-visibility-candidate-checks-v1", manifest, manifestSha256, output, device, api, error;
            public string boundary = "Original VisibilitySH raster mechanical migration on explicit controlled analytic wall/floor depth and packed normals. Raw captured constant windows, original LUT and sphere. No original texture pixels, animated capsule CPU proof, live scene AO or original-frame parity.";
            public string candidateStage = "IsolatedV2BeforeProductionPromotion", instancingRoute = "DrawMeshInstancedProcedural10", stateMapping = "nativeFrontCCW=!UnityInvertCulling; nativeGreater=ShaderLabLess";
            public bool passed, evidenceVerified, transportPassed, packedNormalMarkerPassed, normalSampleSupported, originalGameFrame = false;
            public string actualNormalFormat, normalUploadRoute = "OriginalUIntWordsToTypedA2BRenderTexture";
            public int formalDepthDraws, formalCapsuleDraws, inputTransportDispatches, depthReadbackDispatches;
            public long comparedComponents, failedComponents, nonfiniteComponents;
            public List<string> compilerMessages = new List<string>();
            public List<Observation> transports = new List<Observation>(), depth = new List<Observation>(), sh = new List<Observation>();
        }

        public static void Run()
        {
            var result = new Report { device = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString() };
            bool owned = false, oldAsync = ShaderUtil.allowAsyncCompilation;
            string temporaryAssets = null; Mesh sphere = null;
            try
            {
                var args = Environment.GetCommandLineArgs(); result.manifest = Arg(args, "-endfieldVisibilityManifest"); result.output = Arg(args, "-endfieldVisibilityOutput");
                result.manifestSha256 = Hash(result.manifest);
                Need(result.manifestSha256 == Value(args, "-endfieldVisibilityManifestSha").ToUpperInvariant(), "Pinned VisibilitySH manifest SHA differs.");
                Need(!Directory.Exists(result.output) && !File.Exists(result.output), "Fresh VisibilitySH result path required."); Directory.CreateDirectory(result.output); owned = true;
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsAsyncGPUReadback && SystemInfo.supportsComputeShaders && SystemInfo.supportsInstancing, "Real D3D11 instancing, compute transport and GPU readback required.");
                Need(QualitySettings.activeColorSpace == ColorSpace.Linear && SystemInfo.usesReversedZBuffer, "Use the calibrated isolated Linear reversed-Z D3D11 project.");
                var manifest = Read<Manifest>(result.manifest); Validate(manifest); result.evidenceVerified = true;
                ShaderUtil.allowAsyncCompilation = false;
                temporaryAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldVisibilityCandidate"); Directory.CreateDirectory(temporaryAssets);
                string candidateShaderPath = temporaryAssets + "/Candidate.shader";
                File.Copy(manifest.candidatePixelSource.path, temporaryAssets + "/EndfieldVisibilitySpherePS.precise4.hlsl");
                File.Copy(manifest.candidateShaderSource.path, candidateShaderPath);
                File.Copy(manifest.candidatePixelSource.path, Path.Combine(result.output, "CandidatePixel.hlsl"));
                File.Copy(manifest.candidateShaderSource.path, Path.Combine(result.output, "Candidate.shader"));
                File.Copy(manifest.candidateHelper.path, Path.Combine(result.output, "CandidateHelper.cs"));
                AssetDatabase.ImportAsset(candidateShaderPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(candidateShaderPath); Need(shader != null && shader.name == ShaderName && shader.isSupported, "Isolated candidate shader unavailable.");
                var compile = new Material(shader) { enableInstancing = true };
                try { ShaderUtil.CompilePass(compile, 0, true); ShaderUtil.CompilePass(compile, 1, true); }
                finally { Object.DestroyImmediate(compile); }
                foreach (var m in ShaderUtil.GetShaderMessages(shader)) { result.compilerMessages.Add(m.severity + ":" + m.file + ":" + m.line + ":" + m.message); Need(m.severity.ToString() != "Error", "VisibilitySH shader compilation failed."); }
                // Transport and candidate sources share one isolated temporary asset directory.
                string transportPath = temporaryAssets + "/Transport.compute"; File.WriteAllText(transportPath, TransportSource);
                AssetDatabase.ImportAsset(transportPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var transport = AssetDatabase.LoadAssetAtPath<ComputeShader>(transportPath); Need(transport != null, "VisibilitySH transport shader import failed.");
                foreach (var m in ShaderUtil.GetComputeShaderMessages(transport)) Need(m.severity.ToString() != "Error", "VisibilitySH transport compilation failed: " + m.message);
                CalibratePackedMarkers(transport, result);
                var first = Read<Input>(manifest.rows[0].input.path); sphere = Sphere(first.sphereVertices, first.sphereIndices);
                foreach (var row in manifest.rows) Execute(shader, transport, sphere, row, result);
                result.transportPassed = result.packedNormalMarkerPassed && result.transports.Count == manifest.rows.Length * 3 + 1 && result.transports.All(t => t.passed);
                result.passed = result.evidenceVerified && result.transportPassed && result.depth.All(t => t.passed) && result.sh.All(t => t.passed)
                    && result.formalDepthDraws == manifest.rows.Length && result.formalCapsuleDraws == manifest.rows.Length && result.sh.Count == manifest.rows.Length;
                Need(result.passed, "Native VisibilitySH controlled numerical comparison failed; inspect raw outputs and first-difference CSVs.");
            }
            catch (Exception error) { result.error = error.ToString(); result.passed = false; Debug.LogException(error); }
            finally
            {
                if (sphere != null) Object.DestroyImmediate(sphere); ShaderUtil.allowAsyncCompilation = oldAsync;
                try { if (temporaryAssets != null && Directory.Exists(temporaryAssets)) Need(AssetDatabase.DeleteAsset(temporaryAssets), "Temporary transport cleanup failed."); }
                catch (Exception error) { result.passed = false; result.error = (result.error ?? "") + "\nCleanup: " + error; }
                if (owned) File.WriteAllText(Path.Combine(result.output, "native-visibility-candidate-checks.json"), JsonUtility.ToJson(result, true), new UTF8Encoding(false));
                Debug.Log("ENDFIELD_NATIVE_VISIBILITY_CANDIDATE " + (result.passed ? "PASS " : "FAIL ") + result.output);
                if (Application.isBatchMode) EditorApplication.Exit(result.passed ? 0 : 1);
            }
        }

        static void Validate(Manifest m)
        {
            Need(m != null && m.schema == "endfield-visibility-unity-fixture-v1" && m.normalUploadRoute == "OriginalUIntWordsToTypedA2BRenderTexture" && !m.originalGameFrame && !m.capturedRuntimeStatesKnown && !m.dynamicCpuUploadProven && m.rows?.Length == 3 && m.productionIncludes?.Length == 4, "Controlled VisibilitySH fixture scope differs.");
            foreach (var f in new[] { m.originalOracleAudit, m.mechanicalPortReport, m.productionShader, m.productionHelper, m.predecessor, m.previousUnityFailure, m.previousFormatProbe, m.checker }.Concat(m.productionIncludes).Concat(m.oracleBuild)) Verify(f);
            foreach (var f in new[] { m.originalUnityFixture, m.candidateShaderSource, m.candidatePixelSource, m.candidateHelper, m.candidateChecker, m.stateCalibrationAudit, m.preciseNativeAudit }) Verify(f);
            Need(m.originalUnityFixture.sha256 == "E9C3B0C4352F49E324F6EC5CDEB75EB6036D7A3E5A6DF2C093485277826AF7E1", "Original frozen fixture identity changed.");
            foreach (var row in m.rows)
            {
                foreach (var f in new[] { row.input, row.originalReport, row.expectedSh, row.expectedHalfDepth }) Verify(f);
                var input = Read<Input>(row.input.path); var original = Read<OriginalReport>(row.originalReport.path);
                Need(input.schema == "endfield-visibility-raster-input-v1" && input.width == 2560 && input.height == 1600 && input.instanceCount == 10 && row.requireRawExact && row.invertCulling == input.frontCounterClockwise, "Fixed VisibilitySH dimensions/draw/state differ.");
                Need(original.schema == "endfield-visibility-original-raster-oracle-v1" && original.executionPassed && original.validationPassed && original.allOriginalProgramsUnchanged && original.allCapturedCbWindowsUnchanged && !original.originalGameFrameReplay && !original.capturedRuntimeStateDescriptionsKnown && string.IsNullOrEmpty(original.error) && original.input == row.input.path && original.inputSha256 == row.input.sha256, "Expectations are not unchanged original DXBC execution.");
                foreach (var f in new[] { input.depthVertex, input.depthPixel, input.sphereVertex, input.spherePixel, input.sphereVertices, input.sphereIndices, input.fullDepth, input.fullNormals, input.logShLut }) Verify(f);
                Need(input.constants?.Length == 7 && row.expectedSh.bytes == 8192000 && row.expectedHalfDepth.bytes == 4096000, "Original CB/output inventory changed.");
                foreach (var c in input.constants) Verify(c.data);
                Need(input.sphereVertices.sha256 == "F0FBB2A05D0061BC2F6014988BD7C3E70BE3B2F31EC4E2E0B9D177E32B52B6C5" && input.sphereIndices.sha256 == "5E87D407CBD178E045195ED6284F1A7ED352E995C6270AEE27ABD3E0363ECCFA" && input.logShLut.sha256 == "3E5D7D50ED14AB927676CB638EEBCEDFB8E02766B8E0D01164105D519D925BF3", "Original geometry/LUT identity changed.");
            }
        }

        static void Execute(Shader shader, ComputeShader transport, Mesh sphere, Row row, Report report)
        {
            var spec = Read<Input>(row.input.path); bool unityInvertCulling = !spec.frontCounterClockwise; Texture2D depth = null, lut = null; RenderTexture normals = null, halfDepth = null, sh = null; ComputeBuffer normalUploadWords = null;
            try
            {
                depth = Texture(spec.fullDepth, 2560, 1600, GraphicsFormat.R32_SFloat, FilterMode.Point);
                normals = PackedTexture(transport, File.ReadAllBytes(spec.fullNormals.path), 2560, 1600, out normalUploadWords);
                report.actualNormalFormat = normals.graphicsFormat.ToString(); report.normalSampleSupported = SystemInfo.IsFormatSupported(normals.graphicsFormat, GraphicsFormatUsage.Sample);
                lut = Texture(spec.logShLut, 256, 1, GraphicsFormat.R8G8B8A8_UNorm, FilterMode.Bilinear);
                foreach (var item in new[] { new { texture = (Texture)depth, file = spec.fullDepth, mode = 0 }, new { texture = (Texture)normals, file = spec.fullNormals, mode = 1 }, new { texture = (Texture)lut, file = spec.logShLut, mode = 2 } })
                {
                    byte[] raw = Transport(transport, item.texture, item.mode, false); report.inputTransportDispatches++;
                    var observation = CompareBits(row.label + "-input" + item.mode, raw, item.file, report.output); report.transports.Add(observation); Need(observation.passed, "GPU texture transport/orientation differs; no remap permitted.");
                }
                halfDepth = new RenderTexture(new RenderTextureDescriptor(1280, 800) { graphicsFormat = GraphicsFormat.None, depthStencilFormat = GraphicsFormat.D32_SFloat_S8_UInt, msaaSamples = 1, sRGB = false, useMipMap = false, autoGenerateMips = false }) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                Need(halfDepth.Create() && halfDepth.depthStencilFormat == GraphicsFormat.D32_SFloat_S8_UInt, "Exact native D32S8 attachment unavailable.");
                sh = Target(1280, 800, GraphicsFormat.R16G16B16A16_SFloat, false);
                var cb = new[] { "VS0", "VS1", "VS2", "VS3" }.Select(key => File.ReadAllBytes(spec.constants.Single(c => c.stage + c.slot == key).data.path)).ToArray();
                Need(spec.constants.Single(c => c.stage == "PS" && c.slot == 0).data.sha256 == spec.constants.Single(c => c.stage == "VS" && c.slot == 0).data.sha256
                    && spec.constants.Single(c => c.stage == "PS" && c.slot == 1).data.sha256 == spec.constants.Single(c => c.stage == "VS" && c.slot == 2).data.sha256
                    && spec.constants.Single(c => c.stage == "PS" && c.slot == 2).data.sha256 == spec.constants.Single(c => c.stage == "VS" && c.slot == 3).data.sha256, "Shared original CB bytes differ across VS/PS.");
                using (var raster = new EndfieldNativeVisibilityCandidateV2Raster(shader, cb, depth, normals, lut))
                {
                    using (var commands = new CommandBuffer { name = "Original VisibilitySH half-depth minimum" })
                    {
                        commands.SetInvertCulling(unityInvertCulling); commands.SetRenderTarget(halfDepth);
                        commands.ClearRenderTarget(RTClearFlags.All, Color.clear, 0f, (uint)spec.initialStencil); commands.SetViewport(new Rect(0, 0, 1280, 800));
                        raster.RecordDepthMinimum(commands); commands.SetInvertCulling(false); Graphics.ExecuteCommandBuffer(commands); report.formalDepthDraws++;
                    }
                    var depthObservation = CompareBits(row.label + "-half-depth", Transport(transport, halfDepth, 0, true), row.expectedHalfDepth, report.output); report.depthReadbackDispatches++; report.depth.Add(depthObservation);
                    using (var commands = new CommandBuffer { name = "Original VisibilitySH ten-capsule raster" })
                    {
                        commands.SetInvertCulling(unityInvertCulling); commands.SetRenderTarget(new RenderTargetIdentifier(sh), new RenderTargetIdentifier(halfDepth));
                        commands.ClearRenderTarget(false, true, Color.clear); commands.SetViewport(new Rect(0, 0, 1280, 800));
                        raster.RecordCapsules(commands, sphere); commands.SetInvertCulling(false); Graphics.ExecuteCommandBuffer(commands); report.formalCapsuleDraws++;
                    }
                    var observed = CompareHalf(row, Readback(sh), report.output); report.sh.Add(observed);
                    report.comparedComponents += observed.comparedComponents; report.failedComponents += observed.failedComponents; report.nonfiniteComponents += observed.nonfiniteComponents;
                }
            }
            finally { normalUploadWords?.Dispose(); if (depth != null) Object.DestroyImmediate(depth); Release(normals); if (lut != null) Object.DestroyImmediate(lut); Release(halfDepth); Release(sh); }
        }

        static void CalibratePackedMarkers(ComputeShader transport, Report report)
        {
            // Predeclared original DXGI word layout: R bits0..9, G10..19,
            // B20..29, A30..31. Single-channel markers reject an R/B swizzle.
            uint[] markers = { 0u, 0x000003FFu, 0x000FFC00u, 0x3FF00000u, 0xC0000000u, 0x155AAA33u, 0xAAAAAAAAu, 0xFFFFFFFFu };
            byte[] raw = new byte[markers.Length * 4]; Buffer.BlockCopy(markers, 0, raw, 0, raw.Length);
            string expectedPath = Path.Combine(report.output, "original-dxgi-packed-markers.bin"); File.WriteAllBytes(expectedPath, raw);
            ComputeBuffer words = null; RenderTexture texture = null;
            try
            {
                texture = PackedTexture(transport, raw, 8, 1, out words);
                var observed = CompareBits("original-packed-format-markers", Transport(transport, texture, 1, false), new FileId { path = expectedPath, bytes = raw.Length, sha256 = Hash(raw) }, report.output);
                report.inputTransportDispatches++; report.transports.Add(observed); report.packedNormalMarkerPassed = observed.passed;
                Need(observed.passed, "Actual A2B RenderTexture channel/store/load mapping differs from original DXGI words.");
            }
            finally { words?.Dispose(); Release(texture); }
        }

        static RenderTexture PackedTexture(ComputeShader compute, byte[] raw, int width, int height, out ComputeBuffer words)
        {
            Need(raw.Length == width * height * 4 && SystemInfo.IsFormatSupported(GraphicsFormat.A2B10G10R10_UNormPack32, GraphicsFormatUsage.LoadStore), "Typed original 10:10:10:2 UAV route unavailable.");
            words = null; RenderTexture target = null;
            try
            {
                target = Target(width, height, GraphicsFormat.A2B10G10R10_UNormPack32, true); target.filterMode = FilterMode.Bilinear; target.wrapMode = TextureWrapMode.Clamp; target.anisoLevel = 0;
                uint[] original = new uint[raw.Length / 4]; Buffer.BlockCopy(raw, 0, original, 0, raw.Length); words = new ComputeBuffer(original.Length, 4, ComputeBufferType.Structured); words.SetData(original);
                int kernel = compute.FindKernel("KUploadPacked");
                using (var command = new CommandBuffer())
                {
                    command.SetComputeIntParam(compute, "_Width", width); command.SetComputeIntParam(compute, "_Height", height);
                    command.SetComputeBufferParam(compute, kernel, "_RawWords", words); command.SetComputeTextureParam(compute, kernel, "_PackedTarget", target);
                    command.DispatchCompute(compute, kernel, (width + 7) / 8, (height + 7) / 8, 1); Graphics.ExecuteCommandBuffer(command);
                }
                // The caller retains words until a dependent GPU readback completes.
                return target;
            }
            catch { words?.Dispose(); words = null; Release(target); throw; }
        }

        static byte[] Transport(ComputeShader compute, Texture input, int mode, bool depthAttachment)
        {
            var target = Target(input.width, input.height, GraphicsFormat.R32_UInt, true);
            try
            {
                int kernel = compute.FindKernel("KTransport");
                using (var command = new CommandBuffer())
                {
                    command.SetComputeIntParam(compute, "_Mode", mode); command.SetComputeIntParam(compute, "_Width", input.width); command.SetComputeIntParam(compute, "_Height", input.height);
                    if (depthAttachment) command.SetComputeTextureParam(compute, kernel, "_Input", input, 0, RenderTextureSubElement.Depth); else command.SetComputeTextureParam(compute, kernel, "_Input", input);
                    command.SetComputeTextureParam(compute, kernel, "_Output", target); command.DispatchCompute(compute, kernel, (input.width + 7) / 8, (input.height + 7) / 8, 1); Graphics.ExecuteCommandBuffer(command);
                }
                return Readback(target);
            }
            finally { Release(target); }
        }
        static Texture2D Texture(FileId file, int width, int height, GraphicsFormat format, FilterMode filter)
        {
            Need(SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample), "Exact Texture2D sampling format is unavailable: " + format);
            var t = new Texture2D(width, height, format, TextureCreationFlags.None); Need(t != null, "Native Texture2D allocation returned null: " + format);
            t.hideFlags = HideFlags.HideAndDontSave; t.filterMode = filter; t.wrapMode = TextureWrapMode.Clamp; t.anisoLevel = 0;
            t.LoadRawTextureData(File.ReadAllBytes(file.path)); t.Apply(false, false); Need(t.graphicsFormat == format && t.mipmapCount == 1, "Input upload format/mips differ."); return t;
        }
        static Mesh Sphere(FileId vertices, FileId indices)
        {
            byte[] vb = File.ReadAllBytes(vertices.path), ib = File.ReadAllBytes(indices.path); Need(vb.Length == 1264 && ib.Length == 672, "Original sphere extent differs.");
            var mesh = new Mesh { name = "Original VisibilitySH pSphere1", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertexBufferParams(79, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.TexCoord7, VertexAttributeFormat.Float32, 1));
            mesh.SetVertexBufferData(vb, 0, 0, vb.Length, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            mesh.SetIndexBufferParams(336, IndexFormat.UInt16); mesh.SetIndexBufferData(ib, 0, 0, ib.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            mesh.subMeshCount = 1; mesh.SetSubMesh(0, new SubMeshDescriptor(0, 336, MeshTopology.Triangles) { firstVertex = 0, vertexCount = 79, bounds = new Bounds(Vector3.zero, Vector3.one) }, MeshUpdateFlags.DontRecalculateBounds); mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
            Need(mesh.GetVertexBufferStride(0) == 16 && mesh.GetVertexAttributeOffset(VertexAttribute.Position) == 0, "Unity sphere input layout differs."); return mesh;
        }
        static RenderTexture Target(int width, int height, GraphicsFormat format, bool randomWrite)
        {
            var t = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = format, depthBufferBits = 0, msaaSamples = 1, sRGB = false, enableRandomWrite = randomWrite, useMipMap = false, autoGenerateMips = false }) { hideFlags = HideFlags.HideAndDontSave };
            Need(t.Create() && t.graphicsFormat == format && !t.sRGB, "Exact target format unavailable."); return t;
        }
        static byte[] Readback(RenderTexture target)
        {
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion(); Need(!request.hasError, "Raw VisibilitySH GPU readback failed.");
            return request.GetData<byte>().ToArray();
        }
        static Observation CompareBits(string label, byte[] actual, FileId expected, string output)
        {
            byte[] source = File.ReadAllBytes(expected.path); Need(actual.Length == source.Length && actual.Length % 4 == 0, "Transport/depth storage extent differs.");
            var row = new Observation { label = label, comparedComponents = actual.Length / 4, actualSha256 = Hash(actual), expectedSha256 = expected.sha256, raw = Path.Combine(output, label + ".raw") };
            File.WriteAllBytes(row.raw, actual);
            for (int i = 0; i < actual.Length; i++) if (actual[i] != source[i]) row.mismatchedRawBytes++;
            for (int i = 0; i < row.comparedComponents; i++) if (BitConverter.ToUInt32(actual, i * 4) != BitConverter.ToUInt32(source, i * 4)) row.mismatchedRawComponents++;
            row.failedComponents = row.mismatchedRawComponents; row.rawExactlyEqual = row.passed = row.mismatchedRawBytes == 0; return row;
        }
        static Observation CompareHalf(Row spec, byte[] actual, string output)
        {
            byte[] expected = File.ReadAllBytes(spec.expectedSh.path); Need(actual.Length == expected.Length && actual.Length == 8192000, "SH raw FP16 extent differs.");
            var row = new Observation { label = spec.label, invertCulling = !spec.invertCulling, nativeFrontCounterClockwise = spec.invertCulling, comparedComponents = actual.Length / 2, actualSha256 = Hash(actual), expectedSha256 = spec.expectedSh.sha256, raw = Path.Combine(output, spec.label + ".rgba16f") };
            File.WriteAllBytes(row.raw, actual); var csv = new StringBuilder("component,x,y,channel,expectedBits,actualBits,expected,actual,error\n"); int saved = 0;
            for (int i = 0; i < actual.Length; i++) if (actual[i] != expected[i]) row.mismatchedRawBytes++;
            for (int i = 0; i < row.comparedComponents; i++)
            {
                ushort a = BitConverter.ToUInt16(actual, i * 2), b = BitConverter.ToUInt16(expected, i * 2); float af = Mathf.HalfToFloat(a), bf = Mathf.HalfToFloat(b);
                if (!float.IsFinite(af) || !float.IsFinite(bf)) { row.nonfiniteComponents++; continue; }
                float error = Math.Abs(af - bf); row.maximumAbsoluteError = Math.Max(row.maximumAbsoluteError, error);
                if (i % 4 == 0 && (af != 0 || Mathf.HalfToFloat(BitConverter.ToUInt16(actual, (i + 1) * 2)) != 0 || Mathf.HalfToFloat(BitConverter.ToUInt16(actual, (i + 2) * 2)) != 0 || Mathf.HalfToFloat(BitConverter.ToUInt16(actual, (i + 3) * 2)) != 0)) row.nonzeroPixels++;
                if (a != b)
                {
                    row.mismatchedRawComponents++; row.failedComponents++;
                    if (saved++ < 1024) csv.AppendLine(i + "," + (i / 4 % 1280) + "," + (i / 4 / 1280) + "," + (i % 4) + "," + b.ToString("X4") + "," + a.ToString("X4") + "," + bf.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," + af.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," + error.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            File.WriteAllText(Path.Combine(output, spec.label + "-first-differences.csv"), csv.ToString()); row.rawExactlyEqual = row.mismatchedRawBytes == 0; row.passed = row.rawExactlyEqual && row.nonfiniteComponents == 0; return row;
        }
        static void Release(RenderTexture t) { if (t == null) return; t.Release(); Object.DestroyImmediate(t); }
        static T Read<T>(string path) where T : class => JsonUtility.FromJson<T>(File.ReadAllText(path)) ?? throw new InvalidDataException("Invalid JSON: " + path);
        static void Verify(FileId f) => Need(f != null && File.Exists(f.path) && new FileInfo(f.path).Length == f.bytes && Hash(f.path) == f.sha256, "Frozen VisibilitySH evidence changed: " + f?.path);
        static string Hash(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] raw) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(raw)).Replace("-", ""); }
        static string Arg(string[] args, string key) => Path.GetFullPath(Value(args, key));
        static string Value(string[] args, string key) { int i = Array.IndexOf(args, key); Need(i >= 0 && i + 1 < args.Length, "Supply " + key); return args[i + 1]; }
        static void Need(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); }
        const string TransportSource = @"#pragma kernel KTransport
#pragma kernel KUploadPacked
Texture2D<float4> _Input;
RWTexture2D<uint> _Output;
StructuredBuffer<uint> _RawWords;
RWTexture2D<float4> _PackedTarget;
uint _Mode, _Width, _Height;
[numthreads(8,8,1)]
void KUploadPacked(uint3 id : SV_DispatchThreadID)
{
    if(id.x >= _Width || id.y >= _Height) return;
    uint word = _RawWords[id.y * _Width + id.x];
    uint4 channels = uint4(word & 1023u, (word >> 10) & 1023u, (word >> 20) & 1023u, word >> 30);
    _PackedTarget[id.xy] = (float4)channels / float4(1023,1023,1023,3);
}
[numthreads(8,8,1)]
void KTransport(uint3 id : SV_DispatchThreadID)
{
    if(id.x >= _Width || id.y >= _Height) return;
    float4 v = _Input.Load(int3(id.xy,0));
    uint value;
    if(_Mode == 0) value = asuint(v.x);
    else if(_Mode == 1)
    {
        uint4 q = (uint4)round(v * float4(1023,1023,1023,3));
        value = q.x | (q.y << 10) | (q.z << 20) | (q.w << 30);
    }
    else
    {
        uint4 q = (uint4)round(v * 255.0);
        value = q.x | (q.y << 8) | (q.z << 16) | (q.w << 24);
    }
    _Output[id.xy] = value;
}";
    }
}
