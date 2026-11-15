using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Original draw86 complete PS consumer, with explicit controlled varyings/resources/states.</summary>
    public static class EndfieldNativeMenuWallChecks
    {
        const string ManifestSha = "E4794AA4D9B6800F775F4A60A903A49115B5B4F6E28BF966DC0E30FC5817E3D7";
        const string OriginalPs = "F8849E812223C15F5099686A703E37929432A9C621DCB89538FEC81FE3E7271E";
        const string RunnerExe = "3F790BCC6B6212549F27B4A99CFAB81513F486D8437AA3986224962411CDFB11";
        const string RunnerDll = "CE034775D876E9B8642BB572354444CCCFA7468634D7BE450D9F0E883131F12C";
        const string HelperSha = "0F660F7E3ABE865A5CE79C5971A32CC4F4CB51C1DA982E7496459C2EBDD9F3B0";
        const string Package = "Packages/com.hoshader.zmd-urp";
        const float AbsoluteTolerance = 2e-5f, RelativeTolerance = 2e-5f;
        static readonly int[] ConstantBytes = { 448, 1760, 65360, 464 };
        static readonly string[] Cases = { "captured-material-clamp", "captured-material-repeat", "hdr-grading", "disable-vertex-color", "dissolve-edge", "near-camera-fade", "inkwash-disturbance", "transparent-multiply", "lod-dither-opacity", "partial-mask" };

#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Row
        {
            public string name; public int passIndex, width, height; public FileId[] constants, expected;
            public FileId controls, originalInput, originalReport, main, noise;
        }
        [Serializable] sealed class Manifest
        {
            public string schema, boundary, controlledVertexSource; public float absoluteTolerance, relativeTolerance;
            public bool originalGameFrame, originalVertexShaderValidated, originalLiveSamplerKnown, sourceTextureValidated;
            public FileId sourceDto, sourceFrame, originalPixelShader, originalSymbolHlsl, productionCore, productionShader, runner, runnerAssembly, preparation;
            public Row[] rows;
        }
        [Serializable] sealed class InputConstant { public int slot; public string stage, rawPath; }
        [Serializable] sealed class InputTexture { public int slot, width, height, depth, rowPitch; public string path, format; }
        [Serializable] sealed class InputSampler { public int slot; public string state; }
        [Serializable] sealed class OriginalInput
        {
            public string pixelShader, pixelSha256, vertexShader, vertexSha256, pixelHlsl, vertexHlsl, targetFormat, output;
            public int width, height, renderTargets; public InputConstant[] constants; public InputTexture[] textures; public InputSampler[] samplers;
        }
        [Serializable] sealed class OriginalShader { public string path, sha256; public int length; public bool original; }
        [Serializable] sealed class OriginalConstant { public int Slot, bytes; public string Stage, sha256; }
        [Serializable] sealed class OriginalResource { public int Slot, Width, Height, Depth, RowPitch, bytes; public string type, Path, format, sha256; }
        [Serializable] sealed class OriginalSampler { public int Slot; public string State; }
        [Serializable] sealed class OriginalSamplerDescription { public int Slot; public string State, filter, addressU, addressV, addressW; }
        [Serializable] sealed class OriginalTarget { public int index, width, height, nonfiniteComponents; public string path, sha256, format; }
        [Serializable] sealed class OriginalReport
        {
            public string schema, input, inputSha256, error;
            public bool passed, originalPixelShaderUnchanged, varyingSignatureValidated, explicitSamplerLayout;
            public int drawCount; public OriginalShader pixelShader, vertexShader;
            public OriginalConstant[] constants; public OriginalResource[] resources; public OriginalSampler[] samplers;
            public OriginalSamplerDescription[] samplerDescriptions; public OriginalTarget[] renderTargets;
        }
#pragma warning restore CS0649
        [Serializable] sealed class Observation
        {
            public string name, raw, actualSha256, expectedSha256; public int passIndex, target;
            public bool passed; public int comparedComponents, failedComponents, nonfiniteComponents, firstFailedComponent = -1;
            public float maximumAbsoluteError;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-menu-wall-checks-v1", error, output, manifest, manifestSha256, device, api, colorSpace, helperSha256;
            public string boundary = "Complete original draw86 pixel consumer only. Explicit synthetic nonconstant textures, controlled full-screen varyings, source CB prefixes plus declared patches, controlled LinearClamp/Repeat and BlendOff/depth-off raster state. No original VS/mesh/source BC7/live sampler/render-state/stage/game-frame image parity.";
            public bool passed, evidenceVerified, physicalRowsTopDown, transportCalibrationPassed;
            public int formalDraws, transportDraws; public long comparedComponents, failedComponents, nonfiniteComponents;
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance, maximumAbsoluteError;
            public List<string> compilerMessages = new List<string>(); public List<Observation> rows = new List<Observation>();
        }

        public static void Run()
        {
            var report = new Report { device = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString(), colorSpace = QualitySettings.activeColorSpace.ToString() };
            bool outputOwned = false, oldAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                var args = Environment.GetCommandLineArgs(); report.manifest = Arg(args, "-endfieldNativeMenuWallManifest"); report.output = Arg(args, "-endfieldNativeMenuWallOutput");
                Need(!Directory.Exists(report.output) && !File.Exists(report.output), "A fresh wall check output directory is required."); Directory.CreateDirectory(report.output); outputOwned = true;
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsAsyncGPUReadback, "A real D3D11 device and raw AsyncGPUReadback are required.");
                Need(QualitySettings.activeColorSpace == ColorSpace.Linear, "Use the isolated Linear Unity project.");
                report.manifestSha256 = Hash(report.manifest); Need(report.manifestSha256 == ManifestSha, "Frozen native wall fixture identity changed.");
                var manifest = Read<Manifest>(report.manifest); Validate(manifest); report.evidenceVerified = true;
                string helperPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(manifest.productionShader.path), "..", "EndfieldNativeMenuWallConsumer.cs"));
                report.helperSha256 = Hash(helperPath); Need(report.helperSha256 == HelperSha, "Validated native wall helper changed.");
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(Package + "/Runtime/Shaders/EndfieldNativeMenuWallConsumer.shader");
                Need(shader != null && shader.name == "Hidden/HoShader/Endfield/NativeMenuWallConsumer" && shader.isSupported, "Native wall shader is unavailable/unsupported.");
                ShaderUtil.allowAsyncCompilation = false;
                var compile = new Material(shader);
                try { ShaderUtil.CompilePass(compile, 0, true); ShaderUtil.CompilePass(compile, 1, true); }
                finally { Object.DestroyImmediate(compile); }
                foreach (var message in ShaderUtil.GetShaderMessages(shader)) { report.compilerMessages.Add(message.severity + ":" + message.file + ":" + message.line + ":" + message.message); Need(!string.Equals(message.severity.ToString(), "Error", StringComparison.OrdinalIgnoreCase), "Native wall shader compilation failed."); }
                CalibrateRows(report); report.transportCalibrationPassed = report.physicalRowsTopDown = true;
                foreach (var row in manifest.rows) Execute(shader, row, report);
                Need(report.formalDraws == 10 && report.rows.Count == 20 && report.comparedComponents == 61440 && report.failedComponents == 0 && report.nonfiniteComponents == 0, "Complete native wall numerical comparison failed.");
                report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                if (outputOwned) File.WriteAllText(Path.Combine(report.output, "native-menu-wall-checks.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static void Validate(Manifest manifest)
        {
            Need(manifest != null && manifest.schema == "endfield-native-menu-wall-consumer-fixtures-v1" && !manifest.originalGameFrame && !manifest.originalVertexShaderValidated
                && !manifest.originalLiveSamplerKnown && !manifest.sourceTextureValidated && manifest.absoluteTolerance == AbsoluteTolerance && manifest.relativeTolerance == RelativeTolerance
                && manifest.rows?.Length == 10 && manifest.rows.Select(x => x.name).SequenceEqual(Cases), "Unexpected native wall fixture scope/inventory/tolerance.");
            foreach (var file in new[] { manifest.sourceDto, manifest.sourceFrame, manifest.originalPixelShader, manifest.originalSymbolHlsl, manifest.productionCore, manifest.productionShader, manifest.runner, manifest.runnerAssembly, manifest.preparation }) Verify(file);
            Need(manifest.originalPixelShader.sha256 == OriginalPs && manifest.runner.sha256 == RunnerExe && manifest.runnerAssembly.sha256 == RunnerDll
                && manifest.sourceDto.sha256 == "2FFD11880827A4436585397BA8B1DD31A6715D095CDB839241A23BD13E10D4C6", "Original wall source/oracle identities changed.");
            foreach (var row in manifest.rows)
            {
                Need(row.width == 32 && row.height == 24 && row.passIndex >= 0 && row.passIndex <= 1 && row.constants?.Length == 4 && row.expected?.Length == 2, "Native wall row extent/pass/CB/MRT count changed.");
                foreach (var file in row.constants.Concat(row.expected).Concat(new[] { row.controls, row.originalInput, row.originalReport, row.main, row.noise })) Verify(file);
                Need(row.controls.bytes == 96 && row.main.bytes == 256 && row.noise.bytes == 64 && row.constants.Select((c, i) => c.bytes == ConstantBytes[i]).All(x => x)
                    && row.expected.All(e => e.bytes == 32 * 24 * 16), "Native wall row payload extent changed.");
                var input = Read<OriginalInput>(row.originalInput.path); var original = Read<OriginalReport>(row.originalReport.path);
                Need(input.width == row.width && input.height == row.height && input.renderTargets == 2 && input.targetFormat == "R32G32B32A32_Float"
                    && input.pixelShader == manifest.originalPixelShader.path && input.pixelSha256 == OriginalPs && string.IsNullOrEmpty(input.pixelHlsl)
                    && string.IsNullOrEmpty(input.vertexShader) && string.IsNullOrEmpty(input.vertexSha256) && input.vertexHlsl == manifest.controlledVertexSource
                    && input.constants?.Length == 5 && input.textures?.Length == 2 && input.samplers?.Length == 2, "Original wall replay input differs from its declared fixture.");
                Need(original.schema == "endfield-native-dxbc-replay-v1" && original.passed && original.originalPixelShaderUnchanged && original.varyingSignatureValidated && original.explicitSamplerLayout
                    && string.IsNullOrEmpty(original.error) && original.drawCount == 1 && original.input == row.originalInput.path && original.inputSha256 == row.originalInput.sha256
                    && original.pixelShader != null && original.pixelShader.original && original.pixelShader.sha256 == OriginalPs && original.pixelShader.path == manifest.originalPixelShader.path
                    && original.vertexShader != null && !original.vertexShader.original && original.constants?.Length == 5 && original.resources?.Length == 2 && original.samplers?.Length == 2
                    && original.samplerDescriptions?.Length == 2 && original.renderTargets?.Length == 2, "Original wall execution report is not a complete original-PS controlled draw.");
                for (int i = 0; i < 4; i++) CheckConstant(input, original, i, "PS", row.constants[i]); CheckConstant(input, original, 0, "VS", row.controls);
                for (int i = 0; i < 2; i++)
                {
                    string sampler = i == 0 || row.passIndex == 1 ? "LinearRepeat" : "LinearClamp", address = sampler == "LinearRepeat" ? "Wrap" : "Clamp";
                    Need(input.samplers[i].slot == i && input.samplers[i].state == sampler && original.samplers[i].Slot == i && original.samplers[i].State == sampler
                        && original.samplerDescriptions[i].Slot == i && original.samplerDescriptions[i].State == sampler && original.samplerDescriptions[i].filter == "MinMagMipLinear"
                        && original.samplerDescriptions[i].addressU == address && original.samplerDescriptions[i].addressV == address && original.samplerDescriptions[i].addressW == address, "Controlled wall sampler layout/state changed.");
                    var resource = i == 0 ? row.main : row.noise; var texture = input.textures[i]; var uploaded = original.resources.Single(r => r.type == "Texture" && r.Slot == i);
                    int extent = i == 0 ? 4 : 2;
                    Need(texture.slot == i && texture.width == extent && texture.height == extent && texture.depth == 1 && texture.rowPitch == extent * 16 && texture.format == "R32G32B32A32_Float" && texture.path == resource.path
                        && uploaded.Width == extent && uploaded.Height == extent && uploaded.Depth == 1 && uploaded.RowPitch == extent * 16 && uploaded.bytes == resource.bytes && uploaded.format == texture.format && uploaded.Path == resource.path && uploaded.sha256 == resource.sha256, "Original wall uploaded texture differs from fixture.");
                    var target = original.renderTargets[i]; Need(target.index == i && target.width == 32 && target.height == 24 && target.nonfiniteComponents == 0 && target.format == "R32G32B32A32_Float"
                        && target.path == row.expected[i].path && target.sha256 == row.expected[i].sha256, "Original wall expected MRT identity changed.");
                }
            }
            // Prove the declared address mode and additional branch controls affect actual original PS outputs.
            Need(manifest.rows[0].expected[0].sha256 != manifest.rows[1].expected[0].sha256
                && manifest.rows.Skip(2).All(r => r.expected[0].sha256 != manifest.rows[0].expected[0].sha256), "Declared original wall case controls were not observable.");
        }

        static void CheckConstant(OriginalInput input, OriginalReport original, int slot, string stage, FileId file)
        {
            var declared = input.constants.Single(c => c.slot == slot && c.stage == stage); var uploaded = original.constants.Single(c => c.Slot == slot && c.Stage == stage);
            Need(declared.rawPath == file.path && uploaded.bytes == file.bytes && uploaded.sha256 == file.sha256, "Original wall CB upload does not match its frozen bytes.");
        }

        static void Execute(Shader shader, Row row, Report report)
        {
            var main = Texture(row.main, 4); var noise = Texture(row.noise, 2); var targets = new[] { Target(32, 24), Target(32, 24) };
            try
            {
                byte[][] raw = row.constants.Select(c => File.ReadAllBytes(c.path)).ToArray();
                using (var consumer = new EndfieldNativeMenuWallConsumer(shader, raw[0], raw[1], raw[2], raw[3], File.ReadAllBytes(row.controls.path), main, noise))
                {
                    using (var commands = new CommandBuffer { name = "Original wall PS controlled comparison" })
                    {
                        commands.SetRenderTarget(targets.Select(t => new RenderTargetIdentifier(t)).ToArray(), new RenderTargetIdentifier(BuiltinRenderTextureType.None));
                        commands.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN)); commands.SetViewport(new Rect(0, 0, 32, 24));
                        consumer.RecordControlled(commands, (EndfieldNativeMenuWallConsumer.ControlledMainSampler)row.passIndex); Graphics.ExecuteCommandBuffer(commands);
                    }
                    report.formalDraws++;
                    for (int i = 0; i < 2; i++) Compare(row, i, Readback(targets[i]), report);
                }
            }
            finally { Object.DestroyImmediate(main); Object.DestroyImmediate(noise); foreach (var target in targets) { target.Release(); Object.DestroyImmediate(target); } }
        }

        static void Compare(Row row, int target, byte[] actual, Report report)
        {
            byte[] expected = File.ReadAllBytes(row.expected[target].path); Need(actual.Length == expected.Length, "Wall raw MRT size changed.");
            var observation = new Observation { name = row.name, passIndex = row.passIndex, target = target, comparedComponents = actual.Length / 4, actualSha256 = Hash(actual), expectedSha256 = row.expected[target].sha256,
                raw = Path.Combine(report.output, row.name + "-rt" + target + ".raw") };
            File.WriteAllBytes(observation.raw, actual);
            for (int i = 0; i < observation.comparedComponents; i++)
            {
                float a = BitConverter.ToSingle(actual, i * 4), b = BitConverter.ToSingle(expected, i * 4);
                if (!float.IsFinite(a) || !float.IsFinite(b)) { observation.nonfiniteComponents++; if (observation.firstFailedComponent < 0) observation.firstFailedComponent = i; continue; }
                float error = Math.Abs(a - b); observation.maximumAbsoluteError = Math.Max(observation.maximumAbsoluteError, error);
                if (error > AbsoluteTolerance + RelativeTolerance * Math.Abs(b)) { observation.failedComponents++; if (observation.firstFailedComponent < 0) observation.firstFailedComponent = i; }
            }
            observation.passed = observation.failedComponents == 0 && observation.nonfiniteComponents == 0; report.rows.Add(observation);
            report.comparedComponents += observation.comparedComponents; report.failedComponents += observation.failedComponents; report.nonfiniteComponents += observation.nonfiniteComponents;
            report.maximumAbsoluteError = Math.Max(report.maximumAbsoluteError, observation.maximumAbsoluteError);
        }

        static void CalibrateRows(Report report)
        {
            const string source = "Shader \"Hidden/EndfieldTests/WallMrtRows\"{Properties{_WallMarker(\"Marker\",2D)=\"black\"{}}SubShader{Pass{Cull Off ZWrite Off ZTest Always Blend Off HLSLPROGRAM\n#pragma target 5.0\n#pragma vertex V\n#pragma fragment F\nTexture2D<float4> _WallMarker; SamplerState wall_linear_clamp_sampler;\nfloat4 V(uint id:SV_VertexID):SV_POSITION{float2 u=float2((id<<1u)&2u,id&2u);return float4(u*float2(2,-2)+float2(-1,1),0.5,1);}\nstruct O{float4 a:SV_Target0;float4 b:SV_Target1;};O F(float4 p:SV_Position){float4 l=_WallMarker.Load(int3(int2(p.xy),0));float4 s=_WallMarker.SampleLevel(wall_linear_clamp_sampler,p.xy/float2(17,13),0);O o;o.a=float4(p.xy,l.xy);o.b=float4(s.xy,l.z,s.w);return o;}\nENDHLSL}}}";
            var shader = ShaderUtil.CreateShaderAsset(source, false); var material = new Material(shader); var targets = new[] { Target(17, 13), Target(17, 13) };
            var marker = new Texture2D(17, 13, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 };
            try
            {
                var values = new float[17 * 13 * 4]; for (int y = 0; y < 13; y++) for (int x = 0; x < 17; x++) { int i = (y * 17 + x) * 4; values[i] = x + 1; values[i + 1] = y + 1; values[i + 2] = 3; values[i + 3] = 1; }
                var bytes = new byte[values.Length * 4]; Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length); marker.LoadRawTextureData(bytes); marker.Apply(false, false); material.SetTexture("_WallMarker", marker);
                ShaderUtil.CompilePass(material, 0, true);
                using (var command = new CommandBuffer()) { command.SetRenderTarget(targets.Select(t => new RenderTargetIdentifier(t)).ToArray(), new RenderTargetIdentifier(BuiltinRenderTextureType.None)); command.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN)); command.SetViewport(new Rect(0, 0, 17, 13)); command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(command); }
                report.transportDraws++;
                for (int target = 0; target < 2; target++)
                {
                    byte[] actual = Readback(targets[target]); File.WriteAllBytes(Path.Combine(report.output, "calibration-rt" + target + ".raw"), actual);
                    for (int y = 0; y < 13; y++) for (int x = 0; x < 17; x++)
                    {
                        int p = (y * 17 + x) * 16;
                        Need(BitConverter.ToSingle(actual, p) == x + (target == 0 ? .5f : 1f) && BitConverter.ToSingle(actual, p + 4) == y + (target == 0 ? .5f : 1f)
                            && BitConverter.ToSingle(actual, p + 8) == (target == 0 ? x + 1 : 3) && BitConverter.ToSingle(actual, p + 12) == (target == 0 ? y + 1 : 1),
                            "Raw D3D11 MRT/float-upload/Load/inline-LinearClamp calibration failed; refuse any fitted flip or target remap.");
                    }
                }
            }
            finally { foreach (var target in targets) { target.Release(); Object.DestroyImmediate(target); } Object.DestroyImmediate(marker); Object.DestroyImmediate(material); Object.DestroyImmediate(shader); }
        }

        static Texture2D Texture(FileId file, int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 };
            try { texture.LoadRawTextureData(File.ReadAllBytes(file.path)); texture.Apply(false, false); return texture; } catch { Object.DestroyImmediate(texture); throw; }
        }
        static RenderTexture Target(int width, int height)
        {
            var result = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, depthBufferBits = 0, msaaSamples = 1, sRGB = false, useMipMap = false, autoGenerateMips = false }) { hideFlags = HideFlags.HideAndDontSave };
            if (!result.Create() || result.graphicsFormat != GraphicsFormat.R32G32B32A32_SFloat || result.sRGB) { Object.DestroyImmediate(result); throw new NotSupportedException("Exact linear float MRT unavailable."); } return result;
        }
        static byte[] Readback(RenderTexture target)
        {
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion(); Need(!request.hasError, "Raw wall MRT GPU readback failed."); var data = request.GetData<byte>(); var raw = new byte[data.Length]; for (int i = 0; i < raw.Length; i++) raw[i] = data[i]; Need(raw.Length == target.width * target.height * 16, "Unexpected float MRT physical extent."); return raw;
        }
        static T Read<T>(string path) where T : class => JsonUtility.FromJson<T>(File.ReadAllText(path)) ?? throw new InvalidDataException("Invalid JSON " + path);
        static void Verify(FileId file) => Need(file != null && File.Exists(file.path) && new FileInfo(file.path).Length == file.bytes && Hash(file.path) == file.sha256, "Frozen wall evidence mismatch: " + file?.path);
        static string Arg(string[] args, string key) { int i = Array.IndexOf(args, key); Need(i >= 0 && i + 1 < args.Length, "Supply " + key); return Path.GetFullPath(args[i + 1]); }
        static string Hash(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        static void Need(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); }
    }
}
