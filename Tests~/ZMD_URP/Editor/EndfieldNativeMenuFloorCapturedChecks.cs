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
    /// <summary>Original Floor source mesh/BC7/raw-CB entry. No saved asset edits.</summary>
    public static class EndfieldNativeMenuFloorCapturedChecks
    {
        const string InputSha = "239BE41322E91CA22696B25A4332A805888F387DE0C0BD4A9E98B3A3EFEE3C5A";
        const string Package = "Packages/com.hoshader.zmd-urp";
        static readonly Color Clear = new Color(-16, -8, -4, -2);
#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Mip { public int level, width, height, offset, bytes; public string sha256; }
        [Serializable] sealed class TextureInput { public int slot, width, height, mipCount; public string name, format; public bool sRGB; public FileId payload; public Mip[] mips; }
        [Serializable] sealed class Row { public int @event, meshVertexCount, meshIndexCount; public string meshAsset; public bool originalVolumetricBranchEnabled; public FileId sourceMesh, originalVS, originalPS; public FileId[] vertexConstants, pixelConstants; }
        [Serializable] sealed class Input
        {
            public string schema, boundary; public int width, height;
            public bool originalGameFrame, originalLiveSamplersKnown, originalLiveTexturePixelsKnown, originalNativeRasterOracleAvailable, originalVolumetricTextureDescriptorKnown, originalVolumetricTexturePixelsKnown;
            public FileId sourceDto, sourceFrame, vertexAudit, pixelAudit, preparation; public TextureInput[] textures; public Row[] rows; public FileId[] production;
        }
        [Serializable] sealed class MeshData { public int m_VertexCount; public float[] positions, uv0; public int[] indices; }
#pragma warning restore CS0649
        [Serializable] sealed class Raw { public int target, components, nonfiniteComponents, changedPixels; public string raw, sha256; public float minimum, maximum; }
        [Serializable] sealed class Observation { public int @event, sampler; public List<Raw> targets = new List<Raw>(); }
        [Serializable] sealed class TextureObservation { public string name, sourceSha256, uploadedSha256, graphicsFormat; public int mipCount, bytes; public bool linear, unmodifiedBC7; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-menu-floor-captured-gpu-v1", input, inputSha256, output, boundary, error, api, device, meshAsset, meshBefore, meshAfter;
            public bool passed, sourceMeshVerified, sourceBC7BlocksAndMipsVerified, rawCapturedCBsUnpatched, unchangedPreviewAssets;
            public bool originalNativeRasterPixelParity = false, originalLiveSamplerValidated = false, originalFrameParity = false, originalVolumetricInputAvailable = false;
            public int width = 2560, height = 1600, draws; public long components, nonfiniteComponents;
            public List<string> compilerMessages = new List<string>(); public List<TextureObservation> textures = new List<TextureObservation>(); public List<Observation> observations = new List<Observation>();
        }

        public static void Run()
        {
            var report = new Report(); bool owned = false, oldAsync = ShaderUtil.allowAsyncCompilation; Texture2D[] textures = null; RenderTexture depth = null;
            try
            {
                var args = Environment.GetCommandLineArgs(); report.input = Arg(args, "-endfieldCapturedFloorInput"); report.output = Arg(args, "-endfieldCapturedFloorOutput");
                Need(!Directory.Exists(report.output) && !File.Exists(report.output), "Fresh captured-floor result directory required."); Directory.CreateDirectory(report.output); owned = true;
                report.inputSha256 = Hash(report.input); Need(report.inputSha256 == InputSha, "Pinned captured-floor input changed."); var input = Read<Input>(report.input); report.boundary = input.boundary;
                Need(input.schema == "endfield-captured-floor-unity-input-v1" && input.width == 2560 && input.height == 1600 && input.rows?.Length == 2 && input.rows.Select(r => r.@event).SequenceEqual(new[] { 54, 87 }) && input.textures?.Length == 2 && input.production?.Length == 7 && !input.originalGameFrame && !input.originalLiveSamplersKnown && !input.originalLiveTexturePixelsKnown && !input.originalNativeRasterOracleAvailable && !input.originalVolumetricTextureDescriptorKnown && !input.originalVolumetricTexturePixelsKnown, "Captured-floor input contract changed.");
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsAsyncGPUReadback && SystemInfo.supportedRenderTargetCount >= 5 && QualitySettings.activeColorSpace == ColorSpace.Linear, "Real D3D11, raw readback, five MRT and Linear color space required.");
                report.device = SystemInfo.graphicsDeviceName; report.api = SystemInfo.graphicsDeviceType.ToString();
                foreach (var f in new[] { input.sourceDto, input.sourceFrame, input.vertexAudit, input.pixelAudit, input.preparation }.Concat(input.production)) Verify(f);
                Need(input.sourceDto.sha256 == "2FFD11880827A4436585397BA8B1DD31A6715D095CDB839241A23BD13E10D4C6" && input.pixelAudit.sha256 == "BE6F62AB4C348A178385860CA8A1DE06A62196F217D269A882A69069F0CE4075", "Original source/mathematical audit identity changed.");
                foreach (var f in input.production) { string path = f.path.Replace('\\', '/'); int start = path.IndexOf("/ZMD_URP/", StringComparison.Ordinal); Need(start >= 0 && Hash(Package + path.Substring(start + "/ZMD_URP".Length)) == f.sha256, "Loaded captured-floor package source differs from fixture."); }
                report.meshAsset = input.rows[0].meshAsset; report.meshBefore = Hash(report.meshAsset);
                var before = Directory.EnumerateFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories).ToDictionary(f => f, Hash);
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(report.meshAsset); Need(mesh != null && mesh.vertexCount == 4 && mesh.subMeshCount == 1 && mesh.GetIndexCount(0) == 6 && mesh.GetTopology(0) == MeshTopology.Triangles && mesh.indexFormat == IndexFormat.UInt16, "Original Floor source mesh asset unavailable.");
                foreach (var row in input.rows)
                {
                    Verify(row.sourceMesh); Verify(row.originalVS); Verify(row.originalPS); var source = Read<MeshData>(row.sourceMesh.path);
                    Need(row.meshAsset == report.meshAsset && row.meshVertexCount == 4 && row.meshIndexCount == 6 && source.m_VertexCount == 4 && !row.originalVolumetricBranchEnabled && row.originalVS.sha256 == "DB743AFBE58FE13BFBD28BA7C6A67FC0516B81629DA671FCF5D15CB83C3F09A1" && row.originalPS.sha256 == (row.@event == 54 ? "20B7CAF186A6CFA565F2B6BFDD7505E25CA8960D0C4EA7370AD0BF1C2CAD9154" : "088CECC8554D97202E56F504277A643A790F0089C315ADA560C6DFB3C118D4C0"), "Original mesh/program identity changed.");
                    var vertices = mesh.vertices; var uv = mesh.uv; Need(mesh.GetIndices(0).SequenceEqual(source.indices) && uv.Length == 4, "Original Floor index/UV inventory differs.");
                    for (int i = 0; i < 4; i++) for (int c = 0; c < 3; c++) Need(Bits(vertices[i][c]) == Bits(source.positions[i * 3 + c]), "Original Floor vertex float32 changed.");
                    for (int i = 0; i < 4; i++) for (int c = 0; c < 2; c++) Need(Bits(uv[i][c]) == Bits(source.uv0[i * 2 + c]), "Original Floor UV float32 changed.");
                }
                report.sourceMeshVerified = true; textures = input.textures.Select(t => Load(t, report)).ToArray(); report.sourceBC7BlocksAndMipsVerified = true;
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(Package + "/Runtime/Shaders/EndfieldNativeMenuFloorCaptured.shader"); Need(shader != null && shader.isSupported, "Captured Floor shader unavailable.");
                ShaderUtil.allowAsyncCompilation = false; var compilation = new Material(shader);
                try { for (int i = 0; i < 4; i++) ShaderUtil.CompilePass(compilation, i, true); }
                finally { Object.DestroyImmediate(compilation); }
                foreach (var m in ShaderUtil.GetShaderMessages(shader)) report.compilerMessages.Add(m.severity + ":" + m.message); Need(report.compilerMessages.Count == 0, "Captured Floor compiler messages present.");
                depth = new RenderTexture(new RenderTextureDescriptor(2560, 1600) { graphicsFormat = GraphicsFormat.None, depthStencilFormat = GraphicsFormat.D32_SFloat, msaaSamples = 1, useMipMap = false, autoGenerateMips = false }); Need(depth.Create() && depth.depthStencilFormat == GraphicsFormat.D32_SFloat, "Exact D32 attachment unavailable.");
                foreach (var row in input.rows)
                {
                    byte[][] vs = Constants(row.vertexConstants, new[] { 1312, 320, 65456 }), ps = Constants(row.pixelConstants, row.@event == 54 ? new[] { 448, 448, 112 } : new[] { 720, 1408, 112 });
                    Need(BitConverter.ToSingle(vs[1], 0) == 2560 && BitConverter.ToSingle(vs[1], 4) == 1600 && (row.@event != 87 || BitConverter.ToSingle(ps[1], 83 * 16 + 8) == 0), "Captured viewport or inactive volumetric state changed.");
                    var targets = Enumerable.Range(0, row.@event == 54 ? 5 : 2).Select(_ => ColorTarget()).ToArray();
                    try
                    {
                        using (var consumer = new EndfieldNativeMenuFloorCaptured(shader, (EndfieldNativeMenuFloorConsumer.NativePass)row.@event, vs, ps, textures[0], textures[1]))
                        {
                            for (int mode = 0; mode < 2; mode++)
                            {
                                using (var command = new CommandBuffer()) { command.SetRenderTarget(targets.Select(t => new RenderTargetIdentifier(t)).ToArray(), new RenderTargetIdentifier(depth)); command.ClearRenderTarget(true, true, Clear, 1); command.SetViewport(new Rect(0, 0, 2560, 1600)); consumer.RecordCapturedMesh(command, mesh, (EndfieldNativeMenuFloorConsumer.ControlledSampler)mode); Graphics.ExecuteCommandBuffer(command); }
                                var observation = new Observation { @event = row.@event, sampler = mode }; report.draws++;
                                for (int t = 0; t < targets.Length; t++) observation.targets.Add(Save(targets[t], row.@event, mode, t, report));
                                Need(observation.targets.All(t => t.changedPixels > 0 && t.nonfiniteComponents == 0) && observation.targets.Select(t => t.changedPixels).Distinct().Count() == 1, "Original Floor has no common finite geometry coverage in all MRTs."); report.observations.Add(observation);
                            }
                        }
                    }
                    finally { foreach (var t in targets) { t.Release(); Object.DestroyImmediate(t); } }
                }
                report.rawCapturedCBsUnpatched = true; report.meshAfter = Hash(report.meshAsset); report.unchangedPreviewAssets = before.All(f => File.Exists(f.Key) && Hash(f.Key) == f.Value);
                Need(report.meshBefore == report.meshAfter && report.unchangedPreviewAssets && report.draws == 4 && report.components == 229376000 && report.nonfiniteComponents == 0, "Captured Floor source assets/raw outputs changed unexpectedly."); report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync; if (textures != null) foreach (var t in textures) Object.DestroyImmediate(t); if (depth != null) { depth.Release(); Object.DestroyImmediate(depth); }
                if (owned) File.WriteAllText(Path.Combine(report.output, "captured-menu-floor-gpu.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false)); if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }
        static Texture2D Load(TextureInput input, Report report)
        {
            Verify(input.payload); Need(input.width == 2048 && input.height == 2048 && input.format == "BC7" && !input.sRGB && input.mipCount == (input.slot == 0 ? 1 : 12) && input.mips?.Length == input.mipCount, "Complete linear BC7 source input required.");
            byte[] raw = File.ReadAllBytes(input.payload.path); int offset = 0;
            foreach (var mip in input.mips) { int side = Math.Max(1, 2048 >> mip.level), extent = Math.Max(1, (side + 3) / 4) * Math.Max(1, (side + 3) / 4) * 16; Need(mip.width == side && mip.height == side && mip.offset == offset && mip.bytes == extent && Hash(raw.Skip(offset).Take(extent).ToArray()) == mip.sha256, "Native BC7 mip layout/hash mismatch."); offset += extent; }
            Need(offset == raw.Length, "Native BC7 mip chain incomplete."); var texture = new Texture2D(2048, 2048, TextureFormat.BC7, input.mipCount, true) { name = input.name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, anisoLevel = 1 }; texture.LoadRawTextureData(raw); texture.Apply(false, false);
            byte[] uploaded = texture.GetRawTextureData<byte>().ToArray(); Need(texture.mipmapCount == input.mipCount && texture.format == TextureFormat.BC7 && !GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat) && uploaded.SequenceEqual(raw), "Unity changed original linear BC7 blocks/mips.");
            report.textures.Add(new TextureObservation { name = input.name, sourceSha256 = input.payload.sha256, uploadedSha256 = Hash(uploaded), bytes = raw.Length, mipCount = texture.mipmapCount, graphicsFormat = texture.graphicsFormat.ToString(), linear = true, unmodifiedBC7 = true }); return texture;
        }
        static Raw Save(RenderTexture texture, int @event, int mode, int target, Report report)
        {
            var request = AsyncGPUReadback.Request(texture, 0); request.WaitForCompletion(); Need(!request.hasError, "Raw Floor readback failed."); byte[] bytes = request.GetData<byte>().ToArray(); Need(bytes.Length == 65536000, "Raw Floor extent changed.");
            var result = new Raw { target = target, components = bytes.Length / 4, raw = Path.Combine(report.output, @event + "-" + mode + "-rt" + target + ".raw"), sha256 = Hash(bytes), minimum = float.PositiveInfinity, maximum = float.NegativeInfinity }; File.WriteAllBytes(result.raw, bytes);
            for (int pixel = 0; pixel < 2560 * 1600; pixel++) { bool changed = false; for (int c = 0; c < 4; c++) { float value = BitConverter.ToSingle(bytes, pixel * 16 + c * 4); if (!float.IsFinite(value)) result.nonfiniteComponents++; else { result.minimum = Math.Min(result.minimum, value); result.maximum = Math.Max(result.maximum, value); } changed |= value != Clear[c]; } if (changed) result.changedPixels++; }
            report.components += result.components; report.nonfiniteComponents += result.nonfiniteComponents; return result;
        }
        static byte[][] Constants(FileId[] inputs, int[] sizes) { Need(inputs?.Length == sizes.Length, "Complete raw CB array required."); return inputs.Select((f, i) => { Verify(f); Need(f.bytes == sizes[i], "Exact declared CB extent required."); return File.ReadAllBytes(f.path); }).ToArray(); }
        static RenderTexture ColorTarget() { var t = new RenderTexture(new RenderTextureDescriptor(2560, 1600) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, depthBufferBits = 0, msaaSamples = 1, sRGB = false, useMipMap = false, autoGenerateMips = false }); Need(t.Create() && t.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat && !t.sRGB, "Exact linear Float MRT required."); return t; }
        static int Bits(float value) => BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
        static T Read<T>(string path) where T : class => JsonUtility.FromJson<T>(File.ReadAllText(path)) ?? throw new InvalidDataException("Invalid JSON " + path);
        static void Verify(FileId f) => Need(f != null && File.Exists(f.path) && new FileInfo(f.path).Length == f.bytes && Hash(f.path) == f.sha256, "Captured floor evidence changed: " + f?.path);
        static string Hash(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] raw) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(raw)).Replace("-", ""); }
        static string Arg(string[] args, string key) { int i = Array.IndexOf(args, key); Need(i >= 0 && i + 1 < args.Length, "Supply " + key); return Path.GetFullPath(args[i + 1]); }
        static void Need(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); }
    }
}
