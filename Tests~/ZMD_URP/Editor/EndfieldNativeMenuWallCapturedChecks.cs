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
    /// <summary>Isolated native source-mesh/BC7 wall GPU entry. No scene/material asset changes.</summary>
    public static class EndfieldNativeMenuWallCapturedChecks
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const string VertexAuditSha = "E6FC1BBB75A13210AC3BE5D8F00E1E43F0B210640903CD9283E2EBF6B4FEB4D1";
        const string DtoSha = "2FFD11880827A4436585397BA8B1DD31A6715D095CDB839241A23BD13E10D4C6";
        const string MainSha = "FFBAF2F9814463A4082DEBC94E61D2E85A5ECBB4F12BF05E5F2B983277384F53";
        const string MeshSha = "FF1CE7995A5C5167F8D651117CCB655E4838868BC5FBA0AF5E75352124DA7525";
        static readonly int[] VertexBytes = { 32, 1312, 1760, 65520, 304 }, PixelBytes = { 448, 1760, 65360, 464 };
        static readonly Color Clear = new Color(-.125f, -.25f, -.5f, -.75f);
#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Mip { public int level, width, height, offset, bytes; public string sha256; }
        [Serializable] sealed class Input
        {
            public string schema, meshAsset, boundary; public int width, height, textureWidth, textureHeight, textureMips;
            public bool textureSRGB, noiseSRGB; public FileId sourceDto, sourceFrame, vertexAudit, sourceMesh, texture, controlledNoise, preparation;
            public FileId[] production, vertexConstants, pixelConstants; public Mip[] mips;
        }
        [Serializable] sealed class MeshJson { public int m_VertexCount; public float[] positions, uv0; public int[] indices; }
#pragma warning restore CS0649
        [Serializable] sealed class Raw
        {
            public int target, nonfinite, changedPixels, components; public string raw, sha256, preview, previewProcessing;
            public float minimum, maximum;
        }
        [Serializable] sealed class Observation { public string sampler; public List<Raw> targets = new List<Raw>(); }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-menu-wall-captured-gpu-v1", output, input, inputSha256, boundary, error = "", api, device, mainRawSha256, meshAsset, meshAssetBefore, meshAssetAfter, depthFormat;
            public bool passed, sourceMeshVerified, sourceBC7BlocksAndMipsVerified, unchangedPreviewAssets, rawCapturedCBsUnpatched;
            public bool originalRasterOracleAvailable = false, originalLiveStateValidated = false, originalFrameParity = false;
            public int width, height, draws, vertexCount, indexCount, mipCount, mainBytes;
            public string[] compilerMessages; public List<Observation> observations = new List<Observation>();
        }

        public static void Run()
        {
            var report = new Report(); bool outputOwned = false;
            Texture2D main = null, noise = null; RenderTexture[] colors = null; RenderTexture depth = null;
            Dictionary<string, string> before = null;
            try
            {
                var args = Environment.GetCommandLineArgs(); report.input = Arg(args, "-endfieldCapturedWallInput"); report.output = Arg(args, "-endfieldCapturedWallOutput");
                Need(!Directory.Exists(report.output) && !File.Exists(report.output), "Use a fresh isolated results directory.");
                Directory.CreateDirectory(report.output); outputOwned = true;
                var input = JsonUtility.FromJson<Input>(File.ReadAllText(report.input));
                Need(input != null && input.schema == "endfield-captured-wall-unity-input-v1", "Wrong captured-wall schema.");
                report.inputSha256 = Hash(report.input); report.boundary = input.boundary;
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear, "Use D3D11 with Linear color space.");
                Need(input.width == 2560 && input.height == 1600, "Use the captured 2560x1600 viewport.");
                foreach (var file in new[] { input.sourceDto, input.sourceFrame, input.vertexAudit, input.sourceMesh, input.texture, input.controlledNoise, input.preparation }.Concat(input.production).Concat(input.vertexConstants).Concat(input.pixelConstants)) Verify(file);
                Need(input.sourceDto.sha256 == DtoSha && input.vertexAudit.sha256 == VertexAuditSha && input.sourceMesh.sha256 == MeshSha && input.texture.sha256 == MainSha, "Frozen original source identity differs.");
                Need(input.production.Length == 6, "Complete production source closure required.");
                foreach (var file in input.production)
                {
                    int root = file.path.Replace('\\', '/').IndexOf("/ZMD_URP/", StringComparison.Ordinal);
                    Need(root >= 0 && Hash(Package + file.path.Replace('\\', '/').Substring(root + "/ZMD_URP".Length)) == file.sha256, "Loaded package source differs from the pinned production file.");
                }
                var vertex = Constants(input.vertexConstants, VertexBytes); var pixel = Constants(input.pixelConstants, PixelBytes);
                Need(BitConverter.ToSingle(vertex[2], 0) == 2560 && BitConverter.ToSingle(vertex[2], 4) == 1600 && BitConverter.ToUInt32(vertex[3], 76) == 0, "Captured screen/rigid branch mismatch.");
                Need(BitConverter.ToSingle(vertex[4], 288) == 0 && BitConverter.ToSingle(vertex[4], 292) == 0 && BitConverter.ToSingle(vertex[4], 296) == 0 && BitConverter.ToSingle(vertex[4], 300) == 0, "Noise input cannot be claimed inactive for this captured material.");
                report.rawCapturedCBsUnpatched = true;
                report.meshAsset = input.meshAsset; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(input.meshAsset);
                Need(mesh != null && mesh.vertexCount == 1028 && mesh.subMeshCount == 1 && mesh.GetTopology(0) == MeshTopology.Triangles && mesh.GetIndexCount(0) == 5400 && mesh.indexFormat == IndexFormat.UInt16, "Original native GeoSphere001 mesh asset unavailable.");
                var original = JsonUtility.FromJson<MeshJson>(File.ReadAllText(input.sourceMesh.path)); var positions = mesh.vertices; var uv = mesh.uv; var indices = mesh.GetIndices(0);
                Need(original.m_VertexCount == 1028 && original.positions.Length == 3084 && original.uv0.Length == 2056 && original.indices.Length == 5400, "Source mesh extent mismatch.");
                for (int i = 0; i < 1028; i++)
                {
                    Need(Bits(positions[i].x) == Bits(original.positions[i * 3]) && Bits(positions[i].y) == Bits(original.positions[i * 3 + 1]) && Bits(positions[i].z) == Bits(original.positions[i * 3 + 2]) && Bits(uv[i].x) == Bits(original.uv0[i * 2]) && Bits(uv[i].y) == Bits(original.uv0[i * 2 + 1]), "Saved mesh position/UV differs from source float32 at " + i);
                }
                Need(indices.SequenceEqual(original.indices), "Saved mesh index order differs from source."); report.sourceMeshVerified = true; report.vertexCount = 1028; report.indexCount = 5400;
                before = Directory.GetFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories).Where(p => p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) || p.Replace('\\', '/') == input.meshAsset).ToDictionary(Path.GetFullPath, Hash, StringComparer.OrdinalIgnoreCase);
                report.meshAssetBefore = Hash(input.meshAsset);
                Need(input.textureWidth == 2048 && input.textureHeight == 2048 && input.textureMips == 12 && input.textureSRGB && input.texture.bytes == 5592432 && input.mips.Length == 12 && SystemInfo.SupportsTextureFormat(TextureFormat.BC7), "Complete original sRGB BC7 payload required.");
                byte[] blocks = File.ReadAllBytes(input.texture.path); int offset = 0;
                for (int level = 0; level < 12; level++)
                {
                    var mip = input.mips[level]; int side = Math.Max(1, 2048 >> level), size = Math.Max(1, (side + 3) / 4) * Math.Max(1, (side + 3) / 4) * 16;
                    Need(mip.level == level && mip.width == side && mip.height == side && mip.offset == offset && mip.bytes == size && Hash(blocks.Skip(offset).Take(size).ToArray()) == mip.sha256, "Authored BC7 mip mismatch at " + level); offset += size;
                }
                Need(offset == blocks.Length, "BC7 mip chain is incomplete.");
                main = new Texture2D(2048, 2048, TextureFormat.BC7, 12, false) { name = "Original local T_D_CharWall", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, anisoLevel = 1 };
                main.LoadRawTextureData(blocks); main.Apply(false, false);
                Need(main.mipmapCount == 12 && main.format == TextureFormat.BC7 && GraphicsFormatUtility.IsSRGBFormat(main.graphicsFormat) && main.GetRawTextureData<byte>().ToArray().SequenceEqual(blocks), "Unity changed original BC7 blocks/mips/sRGB.");
                report.sourceBC7BlocksAndMipsVerified = true; report.mainRawSha256 = Hash(main.GetRawTextureData<byte>().ToArray()); report.mainBytes = blocks.Length; report.mipCount = 12;
                Need(input.controlledNoise.bytes == 64 && input.noiseSRGB, "Explicit 4x4 controlled noise required.");
                noise = new Texture2D(4, 4, TextureFormat.RGBA32, false, false) { name = "Explicit controlled noise; captured InkWash inactive", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
                noise.LoadRawTextureData(File.ReadAllBytes(input.controlledNoise.path)); noise.Apply(false, false);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(Package + "/Runtime/Shaders/EndfieldNativeMenuWallCaptured.shader"); Need(shader != null, "Captured wall shader is unavailable.");
                using (var compile = new EndfieldNativeMenuWallCaptured(shader, vertex, pixel, main, noise))
                {
                    // The actual helper is exercised below; this construction also checks shared CB identities.
                }
                var compilerMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                try { ShaderUtil.CompilePass(compilerMaterial, 0, true); ShaderUtil.CompilePass(compilerMaterial, 1, true); }
                finally { Object.DestroyImmediate(compilerMaterial); }
                report.compilerMessages = ShaderUtil.GetShaderMessages(shader).Select(x => x.severity + ": " + x.message).ToArray(); Need(report.compilerMessages.Length == 0, "Captured wall shader compiler messages present.");
                Directory.CreateDirectory(report.output); outputOwned = true;
                report.width = 2560; report.height = 1600; report.device = SystemInfo.graphicsDeviceName; report.api = SystemInfo.graphicsDeviceType.ToString();
                colors = new[] { ColorTarget(), ColorTarget() };
                depth = new RenderTexture(new RenderTextureDescriptor(2560, 1600) { graphicsFormat = GraphicsFormat.None, depthStencilFormat = GraphicsFormat.D32_SFloat, msaaSamples = 1, useMipMap = false, autoGenerateMips = false }) { hideFlags = HideFlags.HideAndDontSave };
                Need(depth.Create() && depth.depthStencilFormat == GraphicsFormat.D32_SFloat, "Exact fixed-size D32 depth attachment unavailable."); report.depthFormat = depth.depthStencilFormat.ToString();
                using (var consumer = new EndfieldNativeMenuWallCaptured(shader, vertex, pixel, main, noise))
                {
                    for (int mode = 0; mode < 2; mode++)
                    {
                        var observation = new Observation { sampler = mode == 0 ? "ControlledTrilinearClamp" : "ControlledTrilinearRepeat" };
                        using (var commands = new CommandBuffer())
                        {
                            commands.SetRenderTarget(colors.Select(t => new RenderTargetIdentifier(t)).ToArray(), new RenderTargetIdentifier(depth));
                            commands.ClearRenderTarget(true, true, Clear, 1f); commands.SetViewport(new Rect(0, 0, 2560, 1600));
                            consumer.RecordCapturedMesh(commands, mesh, (EndfieldNativeMenuWallCaptured.ControlledMainSampler)mode); Graphics.ExecuteCommandBuffer(commands);
                        }
                        report.draws++;
                        for (int target = 0; target < 2; target++) observation.targets.Add(Save(colors[target], target, mode, report.output));
                        Need(observation.targets[0].changedPixels > 0 && observation.targets.All(x => x.nonfinite == 0), "Original wall produced no finite visible coverage."); report.observations.Add(observation);
                    }
                }
                report.meshAssetAfter = Hash(input.meshAsset); report.unchangedPreviewAssets = before.All(x => File.Exists(x.Key) && Hash(x.Key) == x.Value);
                Need(report.meshAssetBefore == report.meshAssetAfter && report.unchangedPreviewAssets, "Saved preview/native mesh assets changed.");
                report.passed = true; Debug.Log("ZMD_CAPTURED_MENU_WALL_GPU PASS draws=2 originalVertices=1028 originalIndices=5400 BC7Mips=12 viewport=2560x1600; isolated controlled states, no raster parity claim");
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                if (colors != null) foreach (var target in colors) if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (depth != null) { depth.Release(); Object.DestroyImmediate(depth); } if (main != null) Object.DestroyImmediate(main); if (noise != null) Object.DestroyImmediate(noise);
                if (outputOwned) File.WriteAllText(Path.Combine(report.output, "captured-menu-wall-gpu.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static byte[][] Constants(FileId[] identities, int[] extents)
        {
            Need(identities != null && identities.Length == extents.Length, "Raw CB set incomplete."); var raw = new byte[extents.Length][];
            for (int i = 0; i < raw.Length; i++) { Verify(identities[i]); raw[i] = File.ReadAllBytes(identities[i].path); Need(raw[i].Length == extents[i], "Raw CB extent mismatch."); } return raw;
        }
        static Raw Save(RenderTexture target, int index, int mode, string output)
        {
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion(); Need(!request.hasError, "Raw MRT readback failed."); byte[] raw = request.GetData<byte>().ToArray(); Need(raw.Length == 2560 * 1600 * 16, "Wrong physical MRT extent.");
            string stem = (mode == 0 ? "clamp" : "repeat") + "-rt" + index; var result = new Raw { target = index, raw = Path.Combine(output, stem + ".raw"), components = raw.Length / 4, minimum = float.PositiveInfinity, maximum = float.NegativeInfinity };
            File.WriteAllBytes(result.raw, raw); result.sha256 = Hash(raw); var preview = index == 0 ? new Color32[2560 * 1600] : null;
            for (int pixel = 0; pixel < 2560 * 1600; pixel++)
            {
                bool changed = false; float r = 0, g = 0, b = 0;
                for (int c = 0; c < 4; c++) { float value = BitConverter.ToSingle(raw, pixel * 16 + c * 4); if (float.IsNaN(value) || float.IsInfinity(value)) result.nonfinite++; else { result.minimum = Math.Min(result.minimum, value); result.maximum = Math.Max(result.maximum, value); } if (value != Clear[c]) changed = true; if (c == 0) r = value; else if (c == 1) g = value; else if (c == 2) b = value; }
                if (changed) result.changedPixels++; if (preview != null) preview[(1599 - pixel / 2560) * 2560 + pixel % 2560] = new Color32(Display(r), Display(g), Display(b), 255);
            }
            if (preview != null)
            {
                var png = new Texture2D(2560, 1600, TextureFormat.RGBA32, false, true);
                try { png.SetPixels32(preview); png.Apply(false, false); result.preview = Path.Combine(output, stem + "-display.png"); File.WriteAllBytes(result.preview, png.EncodeToPNG()); }
                finally { Object.DestroyImmediate(png); }
                result.previewProcessing = "Diagnostic display only: calibrated D3D11 top-down raw rows converted to Unity bottom-up Texture2D storage for PNG; IEC linear-to-sRGB transfer, clamp [0,1], opaque. No exposure/tone curve fitting. Raw MRT is the evidence.";
            }
            return result;
        }
        static byte Display(float value) { value = Mathf.Clamp01(value); return (byte)Mathf.RoundToInt((value <= .0031308f ? 12.92f * value : 1.055f * Mathf.Pow(value, 1f / 2.4f) - .055f) * 255f); }
        static RenderTexture ColorTarget()
        {
            var target = new RenderTexture(new RenderTextureDescriptor(2560, 1600) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, depthBufferBits = 0, msaaSamples = 1, sRGB = false, useMipMap = false, autoGenerateMips = false }) { hideFlags = HideFlags.HideAndDontSave };
            Need(target.Create() && target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat && !target.sRGB, "Exact linear float MRT unavailable."); return target;
        }
        static int Bits(float value) => BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
        static void Verify(FileId file) => Need(file != null && File.Exists(file.path) && new FileInfo(file.path).Length == file.bytes && Hash(file.path) == file.sha256, "Pinned captured-wall evidence changed: " + file?.path);
        static string Hash(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] raw) { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(raw)).Replace("-", ""); }
        static string Arg(string[] args, string key) { int i = Array.IndexOf(args, key); Need(i >= 0 && i + 1 < args.Length, "Supply " + key); return Path.GetFullPath(args[i + 1]); }
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }
}
