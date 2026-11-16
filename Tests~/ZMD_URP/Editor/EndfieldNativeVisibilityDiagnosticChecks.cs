using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Temporary diagnostic variants only. Never accepts or modifies production.</summary>
    public static class EndfieldNativeVisibilityDiagnosticChecks
    {
        const string Prefix = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/VisibilitySH/";
        static readonly string[] Names = { "EndfieldVisibilityTransformVariables", "EndfieldVisibilityShaderVariablesGlobal", "EndfieldVisibilitySHConstData", "EndfieldVisibilityCapsuleData" };
        static readonly int[] Extents = { 1536, 3328, 256, 6400 };
#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Constant { public string stage; public int slot; public FileId data; }
        [Serializable] sealed class Input { public FileId sphereVertices, sphereIndices, fullDepth, fullNormals, logShLut; public Constant[] constants; }
        [Serializable] sealed class FixtureRow { public string label; public FileId input, expectedSh; }
        [Serializable] sealed class Manifest { public FileId checker, productionShader, productionHelper; public FileId[] productionIncludes; public FixtureRow[] rows; }
#pragma warning restore CS0649
        [Serializable] sealed class DepthProbe { public string compare; public float clipDepth; public bool actualPass, nativeD3DExpectedPass, matchesNative; }
        [Serializable] sealed class Surface { public string label, raw, sha256; public int nonzeroPixels, nonfiniteComponents, mismatchedOriginalComponents; public float maximumAbsoluteOriginalError; public bool originalRawExact; }
        [Serializable] sealed class MeshObservation { public string label, error, vertexRaw, indexRaw; public int meshVertexCount, submeshVertexCount, firstVertex, indexCount, vertexStride, indexStride; public bool vertexRawExact, indexRawExact, cpuPositionsExact, cpuIndicesExact; public string submeshBounds; }
        [Serializable] sealed class IdObservation { public string label, raw, drawApi; public bool explicitInstancingKeyword; public int[] observedIds; }
        sealed class StateCase { public string label, cull, depth; public bool originalPixel; public int pass; public bool useDepth => depth != "Always"; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-visibility-raster-diagnostic-v1", manifest, manifestSha256, output, device, api, error;
            public string boundary = "Temporary diagnostic variants, controlled fixture and explicit state probes only. Production, original expectations and equality gates remain frozen. No VisibilitySH acceptance or live-scene claim.";
            public bool completed, productionIdentityVerified, usesReversedZBuffer, greaterMatchesNative, lessMatchesNative, rawCbEchoExact, allTenInstanceIdsObserved;
            public string rawCbEcho, diagnosticShader, diagnosticShaderSha256, transportSource, transportSourceSha256;
            public int[] observedInstanceIds;
            public List<DepthProbe> depthCompare = new List<DepthProbe>();
            public List<Surface> surfaces = new List<Surface>();
            public List<string> compilerMessages = new List<string>();
            public List<MeshObservation> meshes = new List<MeshObservation>();
            public List<IdObservation> instanceProbes = new List<IdObservation>();
        }

        public static void Run()
        {
            var result = new Report { device = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString(), usesReversedZBuffer = SystemInfo.usesReversedZBuffer };
            string temporary = null; bool owned = false, oldAsync = ShaderUtil.allowAsyncCompilation;
            Mesh sphere = null; Material material = null; ComputeBuffer[] constants = null;
            Texture2D depth = null, lut = null; RenderTexture normals = null, halfDepth = null; ComputeBuffer normalWords = null;
            try
            {
                var args = Environment.GetCommandLineArgs(); result.manifest = Arg(args, "-endfieldVisibilityManifest"); result.output = Arg(args, "-endfieldVisibilityDiagnosticOutput");
                result.manifestSha256 = Hash(File.ReadAllBytes(result.manifest)); Need(result.manifestSha256 == Value(args, "-endfieldVisibilityManifestSha").ToUpperInvariant(), "Diagnostic pinned fixture changed.");
                Need(!Directory.Exists(result.output), "Use fresh diagnostic output."); Directory.CreateDirectory(result.output); owned = true;
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsComputeShaders && SystemInfo.supportsInstancing && SystemInfo.supportsAsyncGPUReadback, "Real D3D11 compute/instancing/readback required.");
                var fixture = Read<Manifest>(result.manifest); foreach (var file in new[] { fixture.checker, fixture.productionShader, fixture.productionHelper }.Concat(fixture.productionIncludes)) Verify(file);
                var row = fixture.rows[0]; Need(row.label == "wall-z300-stencil0-frontcw", "Diagnostic fixed source row changed."); Verify(row.input); Verify(row.expectedSh);
                var input = Read<Input>(row.input.path); foreach (var file in new[] { input.sphereVertices, input.sphereIndices, input.fullDepth, input.fullNormals, input.logShLut }.Concat(input.constants.Select(c => c.data))) Verify(file);
                byte[][] cb = new[] { "VS0", "VS1", "VS2", "VS3" }.Select(k => File.ReadAllBytes(input.constants.Single(c => c.stage + c.slot == k).data.path)).ToArray();
                for (int i = 0; i < 4; i++) Need(cb[i].Length == Extents[i], "Raw CB extent changed."); result.productionIdentityVerified = true;
                sphere = Sphere(input.sphereVertices.path, input.sphereIndices.path);
                ShaderUtil.allowAsyncCompilation = false;
                temporary = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldVisibilityDiagnostic"); Directory.CreateDirectory(temporary);
                string shaderText = Source(), shaderPath = temporary + "/Diagnostic.shader"; File.WriteAllText(shaderPath, shaderText); File.WriteAllText(Path.Combine(result.output, "Diagnostic.shader"), shaderText);
                result.diagnosticShader = Path.Combine(result.output, "Diagnostic.shader"); result.diagnosticShaderSha256 = Hash(File.ReadAllBytes(result.diagnosticShader));
                AssetDatabase.ImportAsset(shaderPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath); Need(shader != null && shader.isSupported, "Diagnostic shader unavailable."); material = new Material(shader) { enableInstancing = true, hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < material.passCount; i++) ShaderUtil.CompilePass(material, i, true);
                foreach (var message in ShaderUtil.GetShaderMessages(shader)) { result.compilerMessages.Add(message.severity + ":" + message.line + ":" + message.message); Need(message.severity.ToString() != "Error", "Diagnostic compile error: " + message.message); }
                string computePath = temporary + "/Upload.compute"; File.WriteAllText(computePath, UploadSource); File.WriteAllText(Path.Combine(result.output, "Upload.compute"), UploadSource); result.transportSource = Path.Combine(result.output, "Upload.compute"); result.transportSourceSha256 = Hash(File.ReadAllBytes(result.transportSource)); AssetDatabase.ImportAsset(computePath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var upload = AssetDatabase.LoadAssetAtPath<ComputeShader>(computePath); Need(upload != null, "Diagnostic packed upload import failed.");
                foreach (var message in ShaderUtil.GetComputeShaderMessages(upload)) Need(message.severity.ToString() != "Error", "Diagnostic compute error: " + message.message);
                constants = new ComputeBuffer[4];
                for (int i = 0; i < 4; i++) { var words = new uint[cb[i].Length / 4]; Buffer.BlockCopy(cb[i], 0, words, 0, cb[i].Length); constants[i] = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); constants[i].SetData(words); material.SetConstantBuffer(Shader.PropertyToID(Names[i]), constants[i], 0, cb[i].Length); }
                foreach (float z in new[] { .25f, .75f }) foreach (var test in new[] { new { label = "Greater", pass = 0 }, new { label = "Less", pass = 1 } })
                {
                    var color = Target(4, 4, GraphicsFormat.R32_SFloat); var probeDepth = Depth(4, 4);
                    try
                    {
                        material.SetFloat("_DepthProbeZ", z);
                        using (var command = new CommandBuffer()) { command.SetRenderTarget(new RenderTargetIdentifier(color), new RenderTargetIdentifier(probeDepth)); command.ClearRenderTarget(RTClearFlags.All, Color.clear, .5f, 0); command.SetViewport(new Rect(0, 0, 4, 4)); command.DrawProcedural(Matrix4x4.identity, material, test.pass, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(command); }
                        byte[] raw = Readback(color); bool pass = BitConverter.ToSingle(raw, 0) == 1f; Need(raw.Length == 64 && Enumerable.Range(0, 16).All(i => BitConverter.ToSingle(raw, i * 4) == (pass ? 1f : 0f)), "Depth probe is nonuniform."); bool native = test.pass == 0 ? z > .5f : z < .5f;
                        result.depthCompare.Add(new DepthProbe { compare = test.label, clipDepth = z, actualPass = pass, nativeD3DExpectedPass = native, matchesNative = pass == native }); File.WriteAllBytes(Path.Combine(result.output, "depth-" + test.label + "-" + (z == .25f ? "025" : "075") + ".r32f"), raw);
                    }
                    finally { Release(color); Release(probeDepth); }
                }
                result.greaterMatchesNative = result.depthCompare.Where(p => p.compare == "Greater").All(p => p.matchesNative); result.lessMatchesNative = result.depthCompare.Where(p => p.compare == "Less").All(p => p.matchesNative);
                var echo = Target(720, 1, GraphicsFormat.R32G32B32A32_UInt);
                try
                {
                    using (var command = new CommandBuffer()) { command.SetRenderTarget(echo); command.ClearRenderTarget(false, true, Color.clear); command.SetViewport(new Rect(0, 0, 720, 1)); command.DrawProcedural(Matrix4x4.identity, material, 10, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(command); }
                    byte[] raw = ReadbackUInt4(upload, echo), expected = cb.SelectMany(x => x).ToArray(); result.rawCbEcho = Path.Combine(result.output, "bound-original-cb-echo.uint4"); File.WriteAllBytes(result.rawCbEcho, raw); result.rawCbEchoExact = raw.SequenceEqual(expected);
                }
                finally { Release(echo); }
                result.meshes.Add(ObserveMesh("original-byte-array-upload", sphere, input.sphereVertices.path, input.sphereIndices.path, result.output));
                result.instanceProbes.Add(ProbeIds("original-mesh-instanced", upload, material, sphere, false, result.output));
                result.instanceProbes.Add(ProbeIds("original-mesh-single", upload, material, sphere, true, result.output));
                var descriptor = sphere.GetSubMesh(0); descriptor.vertexCount = 79; descriptor.firstVertex = 0; descriptor.bounds = new Bounds(Vector3.zero, Vector3.one); sphere.SetSubMesh(0, descriptor, MeshUpdateFlags.DontRecalculateBounds);
                result.meshes.Add(ObserveMesh("explicit-submesh-vertex-extent", sphere, input.sphereVertices.path, input.sphereIndices.path, result.output));
                result.instanceProbes.Add(ProbeIds("explicit-submesh-instanced", upload, material, sphere, false, result.output));
                result.instanceProbes.Add(ProbeIds("explicit-submesh-instanced-keyword", upload, material, sphere, false, result.output, false, true));
                result.instanceProbes.Add(ProbeIds("explicit-submesh-procedural", upload, material, sphere, false, result.output, true, false));
                result.instanceProbes.Add(ProbeIds("explicit-submesh-procedural-keyword", upload, material, sphere, false, result.output, true, true));
                result.observedInstanceIds = result.instanceProbes.Last().observedIds; result.allTenInstanceIdsObserved = result.observedInstanceIds.SequenceEqual(Enumerable.Range(1, 10));
                depth = Texture(input.fullDepth.path, 2560, 1600, GraphicsFormat.R32_SFloat, FilterMode.Point); lut = Texture(input.logShLut.path, 256, 1, GraphicsFormat.R8G8B8A8_UNorm, FilterMode.Bilinear);
                normals = Target(2560, 1600, GraphicsFormat.A2B10G10R10_UNormPack32, true); normals.filterMode = FilterMode.Bilinear; normals.wrapMode = TextureWrapMode.Clamp;
                byte[] normalRaw = File.ReadAllBytes(input.fullNormals.path); var normalData = new uint[normalRaw.Length / 4]; Buffer.BlockCopy(normalRaw, 0, normalData, 0, normalRaw.Length); normalWords = new ComputeBuffer(normalData.Length, 4, ComputeBufferType.Structured); normalWords.SetData(normalData);
                int kernel = upload.FindKernel("KUploadPacked"); using (var command = new CommandBuffer()) { command.SetComputeBufferParam(upload, kernel, "_RawWords", normalWords); command.SetComputeTextureParam(upload, kernel, "_PackedTarget", normals); command.DispatchCompute(upload, kernel, 320, 200, 1); Graphics.ExecuteCommandBuffer(command); }
                material.SetTexture("_InputDepthTexture", depth); material.SetTexture("_CameraDepthTexture", depth); material.SetTexture("_LogSHLutTex", lut); material.SetTexture("_GBufferTexture1", normals);
                halfDepth = Depth(1280, 800); var production = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeVisibilitySH.shader");
                using (var native = new EndfieldNativeVisibilitySHRaster(production, cb, depth, normals, lut)) using (var command = new CommandBuffer()) { command.SetRenderTarget(halfDepth); command.ClearRenderTarget(RTClearFlags.All, Color.clear, 0f, 0); command.SetViewport(new Rect(0, 0, 1280, 800)); native.RecordDepthMinimum(command); Graphics.ExecuteCommandBuffer(command); }
                byte[] originalSh = File.ReadAllBytes(row.expectedSh.path);
                foreach (bool invert in new[] { false, true }) foreach (var item in States())
                {
                    var target = Target(1280, 800, GraphicsFormat.R16G16B16A16_SFloat);
                    try { material.DisableKeyword("INSTANCING_ON"); ShaderUtil.CompilePass(material, item.pass, true); Draw(target, item.useDepth ? halfDepth : null, material, item.pass, sphere, true, invert); result.surfaces.Add(Observe(item.label + "-procedural-invert" + (invert ? "1" : "0"), Readback(target), originalSh, result.output)); }
                    finally { material.DisableKeyword("INSTANCING_ON"); Release(target); }
                }
                result.completed = true;
            }
            catch (Exception error) { result.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                normalWords?.Dispose(); if (constants != null) foreach (var buffer in constants) buffer?.Dispose(); if (sphere != null) Object.DestroyImmediate(sphere); if (material != null) Object.DestroyImmediate(material); if (depth != null) Object.DestroyImmediate(depth); if (lut != null) Object.DestroyImmediate(lut); Release(normals); Release(halfDepth); ShaderUtil.allowAsyncCompilation = oldAsync;
                try { if (temporary != null && Directory.Exists(temporary)) Need(AssetDatabase.DeleteAsset(temporary), "Temporary diagnostics cleanup failed."); } catch (Exception error) { result.completed = false; result.error = (result.error ?? "") + "\nCleanup:" + error; }
                if (owned) File.WriteAllText(Path.Combine(result.output, "visibility-raster-diagnostic.json"), JsonUtility.ToJson(result, true)); Debug.Log("ENDFIELD_VISIBILITY_DIAGNOSTIC " + (result.completed ? "COMPLETED " : "ERROR ") + result.output); if (Application.isBatchMode) EditorApplication.Exit(result.completed ? 0 : 1);
            }
        }

        static void Draw(RenderTexture target, RenderTexture depth, Material material, int pass, Mesh sphere, bool procedural = false, bool invert = false)
        {
            var matrices = Enumerable.Repeat(Matrix4x4.identity, 10).ToArray();
            using (var command = new CommandBuffer()) { command.SetInvertCulling(invert); if (depth == null) command.SetRenderTarget(target); else command.SetRenderTarget(new RenderTargetIdentifier(target), new RenderTargetIdentifier(depth)); command.ClearRenderTarget(false, true, Color.clear); command.SetViewport(new Rect(0, 0, target.width, target.height)); if (procedural) command.DrawMeshInstancedProcedural(sphere, 0, material, pass, 10); else command.DrawMeshInstanced(sphere, 0, material, pass, matrices, 10); command.SetInvertCulling(false); Graphics.ExecuteCommandBuffer(command); }
        }
        static IdObservation ProbeIds(string label, ComputeShader transport, Material material, Mesh mesh, bool single, string output, bool procedural = false, bool keyword = false)
        {
            var target = Target(1000, 100, GraphicsFormat.R32G32B32A32_UInt);
            try
            {
                if (keyword) material.EnableKeyword("INSTANCING_ON"); else material.DisableKeyword("INSTANCING_ON"); ShaderUtil.CompilePass(material, 11, true);
                if (!single) Draw(target, null, material, 11, mesh, procedural);
                else using (var command = new CommandBuffer()) { command.SetInvertCulling(false); command.SetRenderTarget(target); command.ClearRenderTarget(false, true, Color.clear); command.SetViewport(new Rect(0, 0, 1000, 100)); command.DrawMesh(mesh, Matrix4x4.identity, material, 0, 11); Graphics.ExecuteCommandBuffer(command); }
                byte[] raw = ReadbackUInt4(transport, target); string path = Path.Combine(output, label + "-ids.uint4"); File.WriteAllBytes(path, raw); var values = new HashSet<int>(); for (int i = 0; i < raw.Length; i += 16) if (BitConverter.ToUInt32(raw, i) != 0) values.Add((int)BitConverter.ToUInt32(raw, i)); return new IdObservation { label = label, raw = path, observedIds = values.OrderBy(v => v).ToArray(), drawApi = single ? "DrawMesh" : procedural ? "DrawMeshInstancedProcedural" : "DrawMeshInstanced", explicitInstancingKeyword = keyword };
            }
            finally { material.DisableKeyword("INSTANCING_ON"); Release(target); }
        }
        static MeshObservation ObserveMesh(string label, Mesh mesh, string vertices, string indices, string output)
        {
            var descriptor = mesh.GetSubMesh(0); var result = new MeshObservation { label = label, meshVertexCount = mesh.vertexCount, submeshVertexCount = descriptor.vertexCount, firstVertex = descriptor.firstVertex, indexCount = descriptor.indexCount, submeshBounds = descriptor.bounds.ToString("R"), vertexStride = mesh.GetVertexBufferStride(0) };
            byte[] expectedV = File.ReadAllBytes(vertices), expectedI = File.ReadAllBytes(indices); var positions = mesh.vertices; var cpuIndices = mesh.GetIndices(0); result.cpuPositionsExact = positions.Length == 79; result.cpuIndicesExact = cpuIndices.Length == 336;
            for (int i = 0; i < positions.Length && i < 79; i++) for (int c = 0; c < 3; c++) result.cpuPositionsExact &= BitConverter.SingleToInt32Bits(positions[i][c]) == BitConverter.ToInt32(expectedV, i * 16 + c * 4);
            for (int i = 0; i < cpuIndices.Length && i < 336; i++) result.cpuIndicesExact &= cpuIndices[i] == BitConverter.ToUInt16(expectedI, i * 2);
            try
            {
                using (var vertex = mesh.GetVertexBuffer(0)) using (var index = mesh.GetIndexBuffer())
                {
                    result.indexStride = index.stride; var vr = AsyncGPUReadback.Request(vertex); var ir = AsyncGPUReadback.Request(index); vr.WaitForCompletion(); ir.WaitForCompletion(); Need(!vr.hasError && !ir.hasError, "Diagnostic mesh buffer readback failed."); byte[] vb = vr.GetData<byte>().ToArray(), ib = ir.GetData<byte>().ToArray(); result.vertexRaw = Path.Combine(output, label + "-vb.raw"); result.indexRaw = Path.Combine(output, label + "-ib.raw"); File.WriteAllBytes(result.vertexRaw, vb); File.WriteAllBytes(result.indexRaw, ib); result.vertexRawExact = vb.SequenceEqual(expectedV); result.indexRawExact = ib.SequenceEqual(expectedI);
                }
            }
            catch (Exception error) { result.error = error.ToString(); }
            return result;
        }
        static Surface Observe(string label, byte[] raw, byte[] original, string output)
        {
            Need(raw.Length == 8192000 && raw.Length == original.Length, "Diagnostic raw extent changed."); var result = new Surface { label = label, raw = Path.Combine(output, label + ".rgba16f"), sha256 = Hash(raw), originalRawExact = raw.SequenceEqual(original) }; File.WriteAllBytes(result.raw, raw);
            for (int i = 0; i < raw.Length; i += 8)
            {
                bool nonzero = false;
                for (int c = 0; c < 4; c++) { ushort a = BitConverter.ToUInt16(raw, i + c * 2), b = BitConverter.ToUInt16(original, i + c * 2); float af = Mathf.HalfToFloat(a), bf = Mathf.HalfToFloat(b); nonzero |= af != 0; if (!float.IsFinite(af) || !float.IsFinite(bf)) result.nonfiniteComponents++; else result.maximumAbsoluteOriginalError = Math.Max(result.maximumAbsoluteOriginalError, Math.Abs(af - bf)); if (a != b) result.mismatchedOriginalComponents++; }
                if (nonzero) result.nonzeroPixels++;
            }
            return result;
        }
        static string Source()
        {
            string standard = "#pragma target 4.5\n#pragma only_renderers d3d11\n";
            string fullVs = "float _DepthProbeZ; float4 Fullscreen(uint v:SV_VertexID):SV_Position { return float4(float2((v<<1)&2,v&2)*2-1,_DepthProbeZ,1); }\n";
            string constant = "float4 Constant():SV_Target0{return float4(1,1,1,1);}\n";
            string sphere = standard + "#pragma multi_compile_instancing\n#pragma vertex EndfieldVisibilitySphereVS\n#include \"" + Prefix + "EndfieldVisibilitySphereVS.hlsl\"\n";
            string original = "#pragma fragment EndfieldVisibilitySpherePS\n#include \"" + Prefix + "EndfieldVisibilitySpherePS.hlsl\"\n";
            string source = "Shader \"Hidden/HoShader/Endfield/VisibilityDiagnostic\" { Properties { _DepthProbeZ(\"Depth\",Float)=0.5 } SubShader { Tags { \"RenderPipeline\"=\"UniversalPipeline\" }\n";
            foreach (string test in new[] { "Greater", "Less" }) source += Pass("Cull Off ZTest " + test + " ZWrite Off Blend Off", standard + "#pragma vertex Fullscreen\n#pragma fragment Constant\n" + fullVs + constant);
            source += Pass("Cull Off ZTest Always ZWrite Off Blend One One", sphere + "#pragma fragment Constant\n" + constant);
            source += Pass("Cull Off ZTest Always ZWrite Off Blend One One", sphere + original);
            foreach (string state in new[] { "Cull Front ZTest Greater", "Cull Front ZTest Less", "Cull Front ZTest Always", "Cull Back ZTest Always" }) source += Pass(state + " ZWrite Off Blend One One", sphere + "#pragma fragment Constant\n" + constant);
            foreach (string state in new[] { "Less", "Always" }) source += Pass("Cull Front ZTest " + state + " ZWrite Off Blend One One", sphere + original);
            string echo = "cbuffer EndfieldVisibilityTransformVariables { uint4 E0[96]; }; cbuffer EndfieldVisibilityShaderVariablesGlobal { uint4 E1[208]; }; cbuffer EndfieldVisibilitySHConstData { uint4 E2[16]; }; cbuffer EndfieldVisibilityCapsuleData { uint4 E3[400]; }; uint4 Echo(float4 p:SV_Position):SV_Target0 { uint i=(uint)p.x;if(i<96)return E0[i];i-=96;if(i<208)return E1[i];i-=208;if(i<16)return E2[i];return E3[i-16];}\n";
            source += Pass("Cull Off ZTest Always ZWrite Off Blend Off", standard + "#pragma vertex Fullscreen\n#pragma fragment Echo\n" + fullVs + echo);
            string ids = "struct I{float3 p:POSITION;uint i:SV_InstanceID;}; struct O{float4 p:SV_Position;nointerpolation uint i:TEXCOORD0;}; O IdVS(I v){O o;o.p=float4(v.p.x*.08+(-.9+v.i*.2),v.p.y*.5,.5,1);o.i=v.i;return o;} uint4 IdPS(O v):SV_Target0{return uint4(v.i+1,0,0,1);}\n";
            source += Pass("Cull Off ZTest Always ZWrite Off Blend Off", standard + "#pragma multi_compile_instancing\n#pragma vertex IdVS\n#pragma fragment IdPS\n" + ids);
            foreach (var item in States()) source += Pass("Cull " + item.cull + " ZTest " + item.depth + " ZWrite Off Blend One One", sphere + (item.originalPixel ? original : "#pragma fragment Constant\n" + constant));
            return source + "} Fallback Off }\n";
        }
        static StateCase[] States()
        {
            var result = new List<StateCase>(); int pass = 12;
            foreach (string cull in new[] { "Off", "Front", "Back" }) foreach (string depth in new[] { "Greater", "Less", "Always" }) foreach (bool pixel in new[] { false, true }) result.Add(new StateCase { label = "matrix-cull" + cull.ToLowerInvariant() + "-" + depth.ToLowerInvariant() + "-" + (pixel ? "originalps" : "constant"), cull = cull, depth = depth, originalPixel = pixel, pass = pass++ });
            return result.ToArray();
        }
        static string Pass(string state, string program) => "Pass { " + state + "\nHLSLPROGRAM\n" + program + "ENDHLSL\n}\n";
        static Mesh Sphere(string vertices, string indices) { byte[] vb = File.ReadAllBytes(vertices), ib = File.ReadAllBytes(indices); Need(vb.Length == 1264 && ib.Length == 672, "Original sphere changed."); var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave }; mesh.SetVertexBufferParams(79, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.TexCoord7, VertexAttributeFormat.Float32, 1)); mesh.SetVertexBufferData(vb, 0, 0, vb.Length, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices); mesh.SetIndexBufferParams(336, IndexFormat.UInt16); mesh.SetIndexBufferData(ib, 0, 0, ib.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices); mesh.subMeshCount = 1; mesh.SetSubMesh(0, new SubMeshDescriptor(0, 336, MeshTopology.Triangles), MeshUpdateFlags.DontRecalculateBounds); mesh.bounds = new Bounds(Vector3.zero, Vector3.one); return mesh; }
        static Texture2D Texture(string path, int width, int height, GraphicsFormat format, FilterMode filter) { var t = new Texture2D(width, height, format, TextureCreationFlags.None) { hideFlags = HideFlags.HideAndDontSave, filterMode = filter, wrapMode = TextureWrapMode.Clamp }; t.LoadRawTextureData(File.ReadAllBytes(path)); t.Apply(false, false); Need(t.graphicsFormat == format, "Diagnostic texture format changed."); return t; }
        static RenderTexture Target(int width, int height, GraphicsFormat format, bool randomWrite = false) { var t = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = format, enableRandomWrite = randomWrite, depthBufferBits = 0, msaaSamples = 1, sRGB = false, useMipMap = false, autoGenerateMips = false }) { hideFlags = HideFlags.HideAndDontSave }; Need(t.Create() && t.graphicsFormat == format, "Diagnostic exact target unavailable."); return t; }
        static RenderTexture Depth(int width, int height) { var t = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = GraphicsFormat.None, depthStencilFormat = GraphicsFormat.D32_SFloat_S8_UInt, msaaSamples = 1, useMipMap = false, autoGenerateMips = false }) { hideFlags = HideFlags.HideAndDontSave }; Need(t.Create() && t.depthStencilFormat == GraphicsFormat.D32_SFloat_S8_UInt, "Diagnostic exact depth unavailable."); return t; }
        static byte[] Readback(RenderTexture target) { var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion(); Need(!request.hasError, "Diagnostic raw readback failed."); return request.GetData<byte>().ToArray(); }
        static byte[] ReadbackUInt4(ComputeShader compute, RenderTexture target)
        {
            var words = Target(target.width * 4, target.height, GraphicsFormat.R32_UInt, true);
            try { int kernel = compute.FindKernel("KFlattenUInt"); using (var command = new CommandBuffer()) { command.SetComputeIntParam(compute, "_UIntWidth", target.width); command.SetComputeIntParam(compute, "_UIntHeight", target.height); command.SetComputeTextureParam(compute, kernel, "_UIntInput", target); command.SetComputeTextureParam(compute, kernel, "_UIntOutput", words); command.DispatchCompute(compute, kernel, (target.width + 7) / 8, (target.height + 7) / 8, 1); Graphics.ExecuteCommandBuffer(command); } return Readback(words); }
            finally { Release(words); }
        }
        static void Release(RenderTexture texture) { if (texture == null) return; texture.Release(); Object.DestroyImmediate(texture); }
        static T Read<T>(string path) where T : class => JsonUtility.FromJson<T>(File.ReadAllText(path)) ?? throw new InvalidDataException(path);
        static void Verify(FileId file) => Need(file != null && File.Exists(file.path) && new FileInfo(file.path).Length == file.bytes && Hash(File.ReadAllBytes(file.path)) == file.sha256, "Frozen diagnostic reference changed: " + file?.path);
        static string Hash(byte[] raw) { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(raw)).Replace("-", ""); }
        static string Arg(string[] args, string key) => Path.GetFullPath(Value(args, key));
        static string Value(string[] args, string key) { int i = Array.IndexOf(args, key); Need(i >= 0 && i + 1 < args.Length, "Supply " + key); return args[i + 1]; }
        static void Need(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); }
        const string UploadSource = @"#pragma kernel KUploadPacked
#pragma kernel KFlattenUInt
StructuredBuffer<uint> _RawWords;
RWTexture2D<float4> _PackedTarget;
[numthreads(8,8,1)] void KUploadPacked(uint3 id:SV_DispatchThreadID) { if(id.x>=2560||id.y>=1600)return; uint w=_RawWords[id.y*2560+id.x]; _PackedTarget[id.xy]=(float4)uint4(w&1023u,(w>>10)&1023u,(w>>20)&1023u,w>>30)/float4(1023,1023,1023,3); }
Texture2D<uint4> _UIntInput;
RWTexture2D<uint> _UIntOutput;
uint _UIntWidth, _UIntHeight;
[numthreads(8,8,1)] void KFlattenUInt(uint3 id:SV_DispatchThreadID) { if(id.x>=_UIntWidth||id.y>=_UIntHeight)return; uint4 v=_UIntInput.Load(int3(id.xy,0)); _UIntOutput[uint2(id.x*4,id.y)]=v.x; _UIntOutput[uint2(id.x*4+1,id.y)]=v.y; _UIntOutput[uint2(id.x*4+2,id.y)]=v.z; _UIntOutput[uint2(id.x*4+3,id.y)]=v.w; }
";
    }
}
