using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Draws the three installed production passes; the helper shader only observes their DSV.</summary>
    public static class EndfieldOutlineEntryStateChecks
    {
        const int W = 32, H = 32, InitialStencil = 52;
        const string Production = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldCharacter.shader";
        const string Observer = "Assets/Editor/EndfieldOutlineEntryStateChecks.shader";
        const string Output = "TestResults/ArdeliaFurSource/OutlineEntry/State";
        static readonly Color Sentinel = new Color(.125f, .25f, .5f, .75f);
        sealed class Case
        {
            internal string label, pass;
            internal float initial;
            internal int stencil;
            internal bool writes, backFacing, valid = true;
        }
        sealed class Observation
        {
            public string label, pass, colourRaw, stencilRaw, depthRaw, colourSHA256, stencilSHA256, depthSHA256;
            public bool passed, backFacing, stateValid, noClipMaterialInputs;
            public int expectedStencil, changedDepthPixels, changedStencilPixels, checkedInteriorPixels;
            public float initialDepth, unityClearDepth, expectedProducedDepth = .5f, centerStencil, centerDepth;
        }
        sealed class Report
        {
            public string schema = "endfield-outline-entry-production-state-v1", error, output, unity, api, device, productionSHA256, observerSHA256;
            public string scope = "Actual Character production Wall/Floor/Actor passes drawn directly into D32S8 with controlled synthetic clip geometry. Eight hardware stencil Equal-bit tests add exact powers of two into R32F, observing the entire stencil byte; separate raw depth and RGBAFloat colour-sentinel readbacks. Strict source logical Less/LEqual under current D3D11 reversed Z, with exact .25/.5/.75 controls and zero depth tolerance. Wall instance gate1 neutralizes its independently tested radial geometry offset. No TAA, scene changes, original same-frame/whole-PS or source-viewport claim.";
            public bool passed, productionPassesDrawnDirectly, stencilDecodedByEightBitTests;
            public List<Observation> cases = new List<Observation>();
        }
        public static void Run()
        {
            var report = new Report { unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName };
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            Material production = null, depthReader = null;
            var bits = new Material[8]; Mesh front = null, back = null;
            Texture2D clearBase = null, zeroMask = null;
            RenderTexture colour = null, depth = null, stencilValue = null, depthValue = null;
            string[] vectorNames = { "_EndfieldOutlineEntryState", "_EndfieldOutlineEntrySourceCamera", "_EndfieldOutlineCameraState", "_EndfieldOutlineCameraProjection", "_EndfieldOutlineCameraScreen", "_EndfieldOutlineCameraRasterJitterUV" };
            string[] matrixNames = { "_EndfieldOutlineEntryObjectToSource", "_EndfieldOutlineEntryRelativeVP", "_EndfieldOutlineCameraNoJitterVP" };
            var vectors = vectorNames.ToDictionary(x => x, Shader.GetGlobalVector);
            var matrices = matrixNames.ToDictionary(x => x, Shader.GetGlobalMatrix);
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.usesReversedZBuffer, "Require current D3D11 reversed Z; do not invert expected depth comparisons.");
                report.output = Path.GetFullPath(Output + "/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                Directory.CreateDirectory(report.output); ShaderUtil.allowAsyncCompilation = false;
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(Production);
                var observer = AssetDatabase.LoadAssetAtPath<Shader>(Observer);
                Need(shader != null && shader.name == "HoShader/Endfield/URP/Character" && observer != null && observer.name == "Hidden/HoShader/Endfield/OutlineEntryStateProbe", "Load the production Character and stage the observation-only shader first.");
                string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
                Need(File.ReadAllBytes(Observer).SequenceEqual(File.ReadAllBytes(Path.Combine(repo, "ZMD_viewer/Tests~/Editor/EndfieldOutlineEntryStateChecks.shader"))), "Staged observer differs from this helper.");
                report.productionSHA256 = Hash(File.ReadAllBytes(Path.Combine(repo, "ZMD_URP/Runtime/Shaders/EndfieldCharacter.shader"))); report.observerSHA256 = Hash(File.ReadAllBytes(Observer));
                production = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                depthReader = new Material(observer) { hideFlags = HideFlags.HideAndDontSave };
                int readBit = depthReader.FindPass("ReadStencilBit"), readDepth = depthReader.FindPass("ReadDepth");
                Need(readBit >= 0 && readDepth >= 0, "Observer pass missing.");
                for (int bit = 0; bit < bits.Length; bit++)
                {
                    int value = 1 << bit;
                    bits[bit] = new Material(observer) { hideFlags = HideFlags.HideAndDontSave };
                    bits[bit].SetFloat("_ProbeStencilRef", value); bits[bit].SetFloat("_ProbeStencilReadMask", value); bits[bit].SetFloat("_ProbeValue", value);
                }
                clearBase = Texture(new Color(1, 1, 1, 0)); zeroMask = Texture(new Color(0, 1, 0, 0));
                production.SetTexture("_BaseMap", clearBase); production.SetColor("_BaseColor", new Color(1, 1, 1, 0));
                production.SetFloat("_AlphaClip", 1); production.SetFloat("_Cutoff", .5f); production.EnableKeyword("_ALPHATEST_ON");
                production.SetTexture("_OutlineMask", zeroMask); production.SetFloat("_OutlineMaskEnable", 1);
                production.SetFloat("_OutlineWidth", .5f); production.SetFloat("_OutlineOffsetZ", 0); production.SetFloat("_OutlineAverageNormal", 0);
                production.SetTextureScale("_BaseMap", Vector2.one); production.SetTextureOffset("_BaseMap", Vector2.zero);
                front = Quad(false); back = Quad(true);
                colour = Target(GraphicsFormat.R32G32B32A32_SFloat); stencilValue = Target(GraphicsFormat.R32_SFloat); depthValue = Target(GraphicsFormat.R32_SFloat);
                depth = new RenderTexture(new RenderTextureDescriptor(W, H) { graphicsFormat = GraphicsFormat.None, depthStencilFormat = GraphicsFormat.D32_SFloat_S8_UInt, msaaSamples = 1, useMipMap = false }) { hideFlags = HideFlags.HideAndDontSave };
                Need(depth.Create() && depth.depthStencilFormat == GraphicsFormat.D32_SFloat_S8_UInt, "Exact D32S8 unavailable; no depth/stencil fallback.");
                var cases = new[] {
                    Test("wall-nearer-keep52", "Wall", .25f, true, 52, true), Test("wall-behind-keep52", "Wall", .75f, false, 52, true), Test("wall-front-culled", "Wall", .25f, false, 52, false),
                    Test("floor-nearer-clear32-to20", "Floor", .25f, true, 20, false), Test("floor-behind-keep52", "Floor", .75f, false, 52, false),
                    Test("floor-equal-LEqual-writes20", "Floor", .5f, true, 20, false), Test("floor-back-culled", "Floor", .25f, false, 52, true),
                    Test("actor-nearer-maskR0-transparent-alphaClip1-no-clip", "Actor", .25f, true, 36, true), Test("actor-behind-keep52", "Actor", .75f, false, 52, true),
                    Test("actor-equal-strictLess-keep52", "Actor", .5f, false, 52, true), Test("actor-front-culled", "Actor", .25f, false, 52, false),
                    Test("actor-state0-rejected", "Actor", .25f, false, 52, true, false) };
                foreach (string pass in cases.Select(x => x.pass).Distinct()) { int index = production.FindPass(pass); Need(index >= 0, "Production pass missing: " + pass); ShaderUtil.CompilePass(production, index, true); }
                ShaderUtil.CompilePass(bits[0], readBit, true); ShaderUtil.CompilePass(depthReader, readDepth, true); CheckShader(shader); CheckShader(observer);
                foreach (var item in cases)
                {
                    using (var commands = new CommandBuffer { name = "Production source-entry state: " + item.label })
                    {
                        commands.SetRenderTarget(new RenderTargetIdentifier(colour), new RenderTargetIdentifier(depth)); commands.SetViewport(new Rect(0, 0, W, H));
                        // This API accepts Unity logical depth and reverses it
                        // on D3D11. Checks below use actual stored raw depth.
                        commands.ClearRenderTarget(true, true, Sentinel, 1 - item.initial, InitialStencil);
                        commands.SetGlobalVector("_EndfieldOutlineEntryState", new Vector4(item.valid ? 1 : 0, 0, 1, 0));
                        commands.SetGlobalVector("_EndfieldOutlineEntrySourceCamera", Vector4.zero);
                        commands.SetGlobalMatrix("_EndfieldOutlineEntryObjectToSource", Matrix4x4.identity); commands.SetGlobalMatrix("_EndfieldOutlineEntryRelativeVP", Matrix4x4.identity);
                        commands.SetGlobalVector("_EndfieldOutlineCameraState", new Vector4(1, 0, 1, 0));
                        commands.SetGlobalVector("_EndfieldOutlineCameraProjection", new Vector4(1, -.5f, 0, 100));
                        commands.SetGlobalVector("_EndfieldOutlineCameraScreen", new Vector4(W, H, 1f / W, 1f / H)); commands.SetGlobalVector("_EndfieldOutlineCameraRasterJitterUV", Vector4.zero);
                        commands.SetGlobalMatrix("_EndfieldOutlineCameraNoJitterVP", Matrix4x4.identity);
                        commands.DrawMesh(item.backFacing ? back : front, Matrix4x4.identity, production, 0, production.FindPass(item.pass));
                        commands.SetRenderTarget(new RenderTargetIdentifier(stencilValue), new RenderTargetIdentifier(depth)); commands.ClearRenderTarget(false, true, Color.clear);
                        for (int bit = 0; bit < bits.Length; bit++) commands.DrawProcedural(Matrix4x4.identity, bits[bit], readBit, MeshTopology.Triangles, 3, 1);
                        commands.SetRenderTarget(depthValue); commands.SetGlobalTexture("_ObservedDepth", new RenderTargetIdentifier(depth), RenderTextureSubElement.Depth);
                        commands.DrawProcedural(Matrix4x4.identity, depthReader, readDepth, MeshTopology.Triangles, 3, 1);
                        Graphics.ExecuteCommandBuffer(commands);
                    }
                    byte[] rgba = Readback(colour), stencil = Readback(stencilValue), rawDepth = Readback(depthValue);
                    Need(rgba.Length == W * H * 16 && stencil.Length == W * H * 4 && rawDepth.Length == W * H * 4, "Observation target format/stride changed.");
                    var row = new Observation { label = item.label, pass = item.pass, backFacing = item.backFacing, stateValid = item.valid,
                        initialDepth = item.initial, unityClearDepth = 1 - item.initial, expectedStencil = item.stencil, noClipMaterialInputs = true };
                    report.cases.Add(row);
                    row.centerStencil = BitConverter.ToSingle(stencil, (W / 2 + H / 2 * W) * 4); row.centerDepth = BitConverter.ToSingle(rawDepth, (W / 2 + H / 2 * W) * 4);
                    row.colourRaw = Save(item.label + "-rgba32f.raw", rgba); row.colourSHA256 = Hash(rgba);
                    row.stencilRaw = Save(item.label + "-stencil-byte-as-r32f.raw", stencil); row.stencilSHA256 = Hash(stencil);
                    row.depthRaw = Save(item.label + "-depth-r32f.raw", rawDepth); row.depthSHA256 = Hash(rawDepth);
                    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                    {
                        int p = x + y * W; float value = BitConverter.ToSingle(stencil, p * 4);
                        Need(float.IsFinite(value) && value == Mathf.Round(value) && value >= 0 && value <= 255, "Noninteger eight-bit stencil observation: " + item.label);
                        int actual = (int)value; float z = BitConverter.ToSingle(rawDepth, p * 4);
                        Need(float.IsFinite(z) && (SameBits(z, item.initial) || SameBits(z, .5f)), "Unexpected stored depth: " + item.label);
                        Need(actual == InitialStencil || actual == item.stencil, "Unexpected full stencil byte: " + item.label);
                        bool interior = x >= 10 && x < 22 && y >= 10 && y < 22, border = x < 2 || x >= W - 2 || y < 2 || y >= H - 2;
                        if (!item.writes || border) Need(actual == InitialStencil && SameBits(z, item.initial), "Rejected/culled/outside sample changed the DSV: " + item.label);
                        else if (interior) { Need(actual == item.stencil && SameBits(z, .5f), "Strict reversed-Z pass/state mismatch: " + item.label + " depth=" + z.ToString("R") + " stencil=" + actual); row.checkedInteriorPixels++; }
                        if (!SameBits(z, item.initial)) row.changedDepthPixels++; if (actual != InitialStencil) row.changedStencilPixels++;
                        for (int c = 0; c < 4; c++) Need(SameBits(BitConverter.ToSingle(rgba, p * 16 + c * 4), Sentinel[c]), "Production ColorMask0 changed RGBAFloat: " + item.label);
                    }
                    row.passed = true;
                }
                CheckShader(shader); CheckShader(observer); report.productionPassesDrawnDirectly = report.stencilDecodedByEightBitTests = report.passed = true;
                Debug.Log("ZMD_OUTLINE_ENTRY_STATE_PASS cases=" + report.cases.Count + " D32S8 stencil52/20/36 exact-depth");
                string Save(string name, byte[] bytes) { string path = Path.Combine(report.output, name); File.WriteAllBytes(path, bytes); return path; }
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                foreach (var value in bits) if (value != null) Object.DestroyImmediate(value);
                foreach (var value in new Object[] { production, depthReader, front, back, clearBase, zeroMask }) if (value != null) Object.DestroyImmediate(value);
                foreach (var value in new[] { colour, depth, stencilValue, depthValue }) if (value != null) { value.Release(); Object.DestroyImmediate(value); }
                foreach (var pair in vectors) Shader.SetGlobalVector(pair.Key, pair.Value); foreach (var pair in matrices) Shader.SetGlobalMatrix(pair.Key, pair.Value);
                ShaderUtil.allowAsyncCompilation = oldAsync; Directory.CreateDirectory(Output);
                string json = JsonConvert.SerializeObject(report, Formatting.Indented, new JsonSerializerSettings { ContractResolver = new FieldsOnlyResolver() });
                File.WriteAllText(Output + "/state-gpu.json", json); if (report.output != null) File.WriteAllText(Path.Combine(report.output, "state-gpu.json"), json);
            }
        }
        static Case Test(string label, string suffix, float initial, bool writes, int stencil, bool back, bool valid = true)
            => new Case { label = label, pass = "EndfieldNativeOutlineEntry" + suffix, initial = initial, writes = writes, stencil = stencil, backFacing = back, valid = valid };
        static Mesh Quad(bool back)
        {
            var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[] { new Vector3(-.75f, -.75f, .5f), new Vector3(-.75f, .75f, .5f), new Vector3(.75f, .75f, .5f), new Vector3(.75f, -.75f, .5f) };
            mesh.normals = Enumerable.Repeat(Vector3.right, 4).ToArray(); mesh.tangents = Enumerable.Repeat(new Vector4(0, 1, 0, 1), 4).ToArray();
            mesh.uv = Enumerable.Repeat(new Vector2(.5f, .5f), 4).ToArray(); mesh.SetUVs(2, Enumerable.Repeat(Vector2.zero, 4).ToList());
            // These direct-to-RT clip coordinates use Unity's flipped winding:
            // counterclockwise NDC survives the production Cull Back pass.
            mesh.triangles = back ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 }; mesh.RecalculateBounds(); return mesh;
        }
        static Texture2D Texture(Color value) { var texture = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; texture.SetPixel(0, 0, value); texture.Apply(); return texture; }
        static RenderTexture Target(GraphicsFormat format) { var target = new RenderTexture(new RenderTextureDescriptor(W, H) { graphicsFormat = format, depthStencilFormat = GraphicsFormat.None, msaaSamples = 1, useMipMap = false }) { hideFlags = HideFlags.HideAndDontSave }; Need(target.Create() && target.graphicsFormat == format, "Exact observation target unavailable: " + format); return target; }
        static byte[] Readback(RenderTexture target) { byte[] bytes = null; bool error = false; AsyncGPUReadback.Request(target, 0, request => { error = request.hasError; if (!error) bytes = request.GetData<byte>().ToArray(); }); AsyncGPUReadback.WaitAllRequests(); Need(!error && bytes != null, "Raw state readback failed."); return bytes; }
        static bool SameBits(float a, float b) => BitConverter.ToUInt32(BitConverter.GetBytes(a), 0) == BitConverter.ToUInt32(BitConverter.GetBytes(b), 0);
        static void CheckShader(Shader value) { var errors = ShaderUtil.GetShaderMessages(value).Where(x => x.severity.ToString() == "Error").ToArray(); Need(errors.Length == 0, string.Join("\n", errors.Select(x => x.message))); }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", "").ToLowerInvariant(); }
        sealed class FieldsOnlyResolver : DefaultContractResolver { protected override List<MemberInfo> GetSerializableMembers(Type type) => type.GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>().ToList(); }
        static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
