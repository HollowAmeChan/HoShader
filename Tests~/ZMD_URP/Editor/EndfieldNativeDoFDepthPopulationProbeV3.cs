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
    /// <summary>Diagnostic matrix only; never accepts native DoF or scene parity.</summary>
    public static class EndfieldNativeDoFDepthPopulationProbeV3
    {
#pragma warning disable 0649
        [Serializable] sealed class FileId { public string path, sha256; public int bytes; }
        [Serializable] sealed class Manifest { public string schema; public FileId preparedChecker, productionChecker, shader, compute, depthMarkers, expectedMarkersRgba, priorFailedReport; }
#pragma warning restore 0649
        [Serializable] sealed class RawResult
        {
            public string name = "", actualRaw = "", actualSha256 = "", referenceRaw = "", xorRaw = "";
            public int bytes, mismatchedBytes, mismatchedFloatComponents;
            public bool rawExact; public float firstX, minX, maxX;
        }
        [Serializable] sealed class Case
        {
            public string name = "", targetBinding = "", sourceBinding = "", depthFormat = "", colorFormat = "";
            public int depthInstance, colorInstance; public bool constantDepth;
            public RawResult clearScalar, clearVector, drawScalar, drawVector, colorEcho;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-depth-population-probe-v3", startedUtc = "", completedUtc = "", unity = "", api = "", device = "", manifest = "", manifestSha256 = "", error = "";
            public string boundary = "Diagnostic target/source-binding matrix only. Clear results expose observed Unity clear behavior; source and constant draws compare exact bits. No fallback is silently selected, no native DoF formal dispatch is executed, and no material/scene parity is accepted.";
            public bool completed, sourceUploadExact; public int depthDraws, echoDraws, depthReadDispatches;
            public RawResult sourceUpload; public List<Case> cases = new List<Case>(); public List<string> compilerMessages = new List<string>();
        }
        const GraphicsFormat Depth = GraphicsFormat.D32_SFloat_S8_UInt, Full = GraphicsFormat.R32G32B32A32_SFloat;
        const int Width = 13, Height = 9;
        static string output; static Report report; static ComputeShader compute; static Shader shader;

        public static void Run()
        {
            output = null;
            report = new Report { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName };
            string temporary = null; bool ownsOutput = false; bool oldAsync = ShaderUtil.allowAsyncCompilation; Texture2D source = null;
            try
            {
                var args = Environment.GetCommandLineArgs(); string manifestPath = Path.GetFullPath(Arg(args, "-endfieldDepthPopulationManifest")); output = Path.GetFullPath(Arg(args, "-endfieldDepthPopulationOutput"));
                Need(!Directory.Exists(output) && !File.Exists(output), "Preserve earlier output."); Directory.CreateDirectory(output); ownsOutput = true;
                byte[] manifestBytes = File.ReadAllBytes(manifestPath); report.manifest = manifestPath; report.manifestSha256 = Hash(manifestBytes); Save("manifest.json", manifestBytes);
                var m = JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(manifestBytes));
                Need(m != null && m.schema == "endfield-depth-population-probe-controls-v3", "Unknown matrix."); Need(Read(m.preparedChecker).SequenceEqual(Read(m.productionChecker)), "Installed checker changed."); Read(m.priorFailedReport);
                Need(BitConverter.IsLittleEndian && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear && SystemInfo.supportsAsyncGPUReadback, "Require actual Linear little-endian D3D11.");
                byte[] depthRaw = Read(m.depthMarkers), expectedRgba = Read(m.expectedMarkersRgba); Need(depthRaw.Length == Width * Height * 4 && expectedRgba.Length == Width * Height * 16, "Marker extent changed.");
                ShaderUtil.allowAsyncCompilation = false; temporary = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldDepthPopulationProbeV3"); Directory.CreateDirectory(temporary);
                string sp = temporary + "/DepthPopulationProbe.shader", cp = temporary + "/DepthPopulationProbe.compute"; File.WriteAllBytes(sp, Read(m.shader)); File.WriteAllBytes(cp, Read(m.compute));
                AssetDatabase.ImportAsset(sp, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate); AssetDatabase.ImportAsset(cp, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                shader = AssetDatabase.LoadAssetAtPath<Shader>(sp); compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(cp); Need(shader != null && shader.isSupported && compute != null, "Probe shaders unavailable."); CheckMessages();
                source = new Texture2D(Width, Height, GraphicsFormat.R32_SFloat, TextureCreationFlags.None) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                source.LoadRawTextureData(depthRaw); source.Apply(false, false); report.sourceUpload = Compare("source-upload", depthRaw, Readback(source), false); report.sourceUploadExact = report.sourceUpload.rawExact; Need(report.sourceUploadExact, "Source upload must be exact before probing.");
                foreach (string target in new[] { "Single", "NoneAndDepth", "ColorAndDepth" })
                {
                    foreach (string binding in new[] { "Global", "Material", "PropertyBlock" }) ProbeDepth(source, expectedRgba, target, binding, false);
                    ProbeDepth(source, ConstantRgba(.375f), target, "None", true);
                }
                foreach (string binding in new[] { "Global", "Material", "PropertyBlock" }) ProbeEcho(source, depthRaw, binding);
                CheckMessages(); report.completed = report.cases.Count == 15 && report.depthDraws == 12 && report.echoDraws == 3 && report.depthReadDispatches == 48 && report.compilerMessages.Count == 0;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                if (source != null) Object.DestroyImmediate(source); if (temporary != null) AssetDatabase.DeleteAsset(temporary); ShaderUtil.allowAsyncCompilation = oldAsync; compute = null; shader = null;
                report.completedUtc = DateTime.UtcNow.ToString("O"); string json = JsonUtility.ToJson(report, true); if (ownsOutput && !string.IsNullOrEmpty(output)) File.WriteAllText(Path.Combine(output, "depth-population-probe.json"), json); Debug.Log(json); if (Application.isBatchMode) EditorApplication.Exit(report.completed ? 0 : 1);
            }
        }
        static void ProbeDepth(Texture source, byte[] expected, string targetPolicy, string sourcePolicy, bool constant)
        {
            string name = targetPolicy + "-" + sourcePolicy + (constant ? "-constant" : "-source"); var row = new Case { name = name, targetBinding = targetPolicy, sourceBinding = sourcePolicy, constantDepth = constant }; report.cases.Add(row);
            RenderTexture depth = null, color = null; Material material = null;
            try
            {
                depth = Target(GraphicsFormat.None, Depth); if (targetPolicy == "ColorAndDepth") color = Target(GraphicsFormat.R32_SFloat, GraphicsFormat.None);
                row.depthInstance = depth.GetInstanceID(); row.depthFormat = depth.depthStencilFormat.ToString(); row.colorInstance = color != null ? color.GetInstanceID() : 0; row.colorFormat = color != null ? color.graphicsFormat.ToString() : "None";
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave }; MaterialPropertyBlock properties = Source(material, source, sourcePolicy);
                using (var commands = new CommandBuffer())
                {
                    SetTargets(commands, targetPolicy, depth, color); commands.ClearRenderTarget(RTClearFlags.All, Color.clear, .25f, 0); Graphics.ExecuteCommandBuffer(commands);
                }
                row.clearScalar = Compare(name + "-clear-scalar", ConstantRgba(.25f), ReadDepth(depth, true), true); row.clearVector = Compare(name + "-clear-vector", ConstantRgba(.25f), ReadDepth(depth, false), true);
                using (var commands = new CommandBuffer())
                {
                    SetTargets(commands, targetPolicy, depth, color); commands.SetViewport(new Rect(0, 0, Width, Height)); if (sourcePolicy == "Global") commands.SetGlobalTexture("_SourceDepth", source);
                    commands.DrawProcedural(Matrix4x4.identity, material, constant ? 1 : 0, MeshTopology.Triangles, 3, 1, properties); Graphics.ExecuteCommandBuffer(commands); report.depthDraws++;
                }
                row.drawScalar = Compare(name + "-draw-scalar", expected, ReadDepth(depth, true), true); row.drawVector = Compare(name + "-draw-vector", expected, ReadDepth(depth, false), true);
            }
            finally { if (material != null) Object.DestroyImmediate(material); Release(depth); Release(color); }
        }
        static void ProbeEcho(Texture source, byte[] expected, string sourcePolicy)
        {
            string name = "Echo-" + sourcePolicy; var row = new Case { name = name, targetBinding = "ColorOnly", sourceBinding = sourcePolicy }; report.cases.Add(row); RenderTexture color = null; Material material = null;
            try
            {
                color = Target(GraphicsFormat.R32_SFloat, GraphicsFormat.None); row.colorInstance = color.GetInstanceID(); row.colorFormat = color.graphicsFormat.ToString(); material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave }; var properties = Source(material, source, sourcePolicy);
                using (var commands = new CommandBuffer()) { commands.SetRenderTarget(color); commands.ClearRenderTarget(false, true, new Color(float.NaN, 0, 0, 0)); commands.SetViewport(new Rect(0, 0, Width, Height)); if (sourcePolicy == "Global") commands.SetGlobalTexture("_SourceDepth", source); commands.DrawProcedural(Matrix4x4.identity, material, 2, MeshTopology.Triangles, 3, 1, properties); Graphics.ExecuteCommandBuffer(commands); report.echoDraws++; }
                row.colorEcho = Compare(name, expected, Readback(color), false);
            }
            finally { if (material != null) Object.DestroyImmediate(material); Release(color); }
        }
        static MaterialPropertyBlock Source(Material material, Texture texture, string binding)
        {
            if (binding == "Material") material.SetTexture("_SourceDepth", texture);
            if (binding != "PropertyBlock") return null;
            var properties = new MaterialPropertyBlock(); properties.SetTexture("_SourceDepth", texture); return properties;
        }
        static void SetTargets(CommandBuffer commands, string policy, RenderTexture depth, RenderTexture color)
        {
            if (policy == "Single") commands.SetRenderTarget(depth);
            else if (policy == "ColorAndDepth") commands.SetRenderTarget(new RenderTargetIdentifier(color), new RenderTargetIdentifier(depth));
            else commands.SetRenderTarget(new RenderTargetIdentifier(BuiltinRenderTextureType.None), new RenderTargetIdentifier(depth));
        }
        static byte[] ReadDepth(RenderTexture depth, bool scalar)
        {
            var target = Target(Full, GraphicsFormat.None, true);
            try
            {
                int kernel = compute.FindKernel(scalar ? "ReadScalar" : "ReadVector");
                using (var commands = new CommandBuffer()) { commands.SetComputeIntParams(compute, "_Size", Width, Height); commands.SetComputeTextureParam(compute, kernel, Shader.PropertyToID(scalar ? "_DepthScalar" : "_DepthVector"), depth, 0, RenderTextureSubElement.Depth); commands.SetComputeTextureParam(compute, kernel, "_Result", target); commands.DispatchCompute(compute, kernel, 2, 2, 1); Graphics.ExecuteCommandBuffer(commands); report.depthReadDispatches++; }
                return Readback(target);
            }
            finally { Release(target); }
        }
        static RenderTexture Target(GraphicsFormat color, GraphicsFormat depth, bool randomWrite = false)
        {
            var descriptor = new RenderTextureDescriptor(Width, Height) { graphicsFormat = color, depthStencilFormat = depth, msaaSamples = 1, volumeDepth = 1, dimension = TextureDimension.Tex2D, enableRandomWrite = randomWrite, useMipMap = false, autoGenerateMips = false, mipCount = 1, sRGB = false };
            var target = new RenderTexture(descriptor) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            try { Need(target.Create() && target.IsCreated() && target.graphicsFormat == color && target.depthStencilFormat == depth && target.antiAliasing == 1, "Exact probe target creation failed."); return target; }
            catch { Release(target); throw; }
        }
        static byte[] ConstantRgba(float value) { var raw = new byte[Width * Height * 16]; for (int i = 0; i < Width * Height; i++) { Buffer.BlockCopy(BitConverter.GetBytes(value), 0, raw, i * 16, 4); Buffer.BlockCopy(BitConverter.GetBytes(1.0f), 0, raw, i * 16 + 12, 4); } return raw; }
        static RawResult Compare(string name, byte[] expected, byte[] actual, bool rgba)
        {
            Need(expected.Length == actual.Length, "Diagnostic raw extent mismatch."); var xor = new byte[actual.Length]; int differences = 0, components = 0;
            for (int i = 0; i < xor.Length; i++) { xor[i] = (byte)(expected[i] ^ actual[i]); if (xor[i] != 0) differences++; }
            for (int i = 0; i < actual.Length; i += 4) if (xor[i] != 0 || xor[i + 1] != 0 || xor[i + 2] != 0 || xor[i + 3] != 0) components++;
            float min = float.PositiveInfinity, max = float.NegativeInfinity; for (int i = 0; i < actual.Length; i += rgba ? 16 : 4) { float f = BitConverter.ToSingle(actual, i); min = Mathf.Min(min, f); max = Mathf.Max(max, f); }
            return new RawResult { name = name, bytes = actual.Length, mismatchedBytes = differences, mismatchedFloatComponents = components, rawExact = differences == 0, firstX = BitConverter.ToSingle(actual, 0), minX = min, maxX = max, actualRaw = Save(name + "-actual.raw", actual), referenceRaw = Save(name + "-reference.raw", expected), xorRaw = Save(name + "-xor.raw", xor), actualSha256 = Hash(actual) };
        }
        static byte[] Readback(Texture texture) { var request = AsyncGPUReadback.Request(texture, 0); request.WaitForCompletion(); Need(request.done && !request.hasError && request.width == Width && request.height == Height, "Probe readback failed."); byte[] raw = request.GetData<byte>(0).ToArray(); Need(raw.Length == Width * Height * (int)GraphicsFormatUtility.GetBlockSize(texture.graphicsFormat), "Probe raw extent changed."); return raw; }
        static void CheckMessages() { foreach (var m in ShaderUtil.GetShaderMessages(shader)) report.compilerMessages.Add(m.severity + ":" + m.message); foreach (var m in ShaderUtil.GetComputeShaderMessages(compute)) report.compilerMessages.Add(m.severity + ":" + m.message); Need(report.compilerMessages.Count == 0, "Probe shader compiler message."); }
        static byte[] Read(FileId file) { Need(file != null && Path.IsPathRooted(file.path ?? ""), "Absolute pinned file required."); byte[] raw = File.ReadAllBytes(file.path); Need(raw.Length == file.bytes && Hash(raw) == file.sha256, "Pinned file changed: " + file.path); return raw; }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        static string Save(string name, byte[] raw) { Need(Path.GetFileName(name) == name, "Diagnostic filename required."); string path = Path.Combine(output, name); Need(!File.Exists(path), "Preserve diagnostic output."); File.WriteAllBytes(path, raw); return path; }
        static string Arg(string[] args, string flag) { int index = Array.IndexOf(args, flag); Need(index >= 0 && index + 1 < args.Length, "Missing " + flag); return args[index + 1]; }
        static void Release(RenderTexture texture) { if (texture == null) return; texture.Release(); Object.DestroyImmediate(texture); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
