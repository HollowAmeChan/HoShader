using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Direct packed 10:10:10:2 channel/format probe, no scene or production edits.</summary>
    public static class EndfieldNativeVisibilityFormatChecks
    {
        [Serializable] sealed class Row
        {
            public string requested, actual, error, packedRaw, rgbaFloatRaw, sha256;
            public int enumValue, mismatchedPackedPixels;
            public bool sample, render, loadStore, textureCreated, rawMappingExact;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-visibility-packed-format-probe-v1", device, api, error;
            public string boundary = "Only actual Unity format support and GPU Load channel mapping for fixed original DXGI R10G10B10A2 packed markers. No VisibilitySH material or scene-rendering acceptance.";
            public bool passed; public string inputPackedRaw, inputSha256; public int exactCandidates;
            public List<Row> candidates = new List<Row>();
        }
        static readonly uint[] Markers = { 0u, 0x000003FFu, 0x000FFC00u, 0x3FF00000u, 0xC0000000u, 0x155AAA33u, 0xAAAAAAAAu, 0xFFFFFFFFu };
        public static void Run()
        {
            var result = new Report { device = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString() };
            string output = null, temporary = null; bool owned = false;
            try
            {
                var args = Environment.GetCommandLineArgs(); int arg = Array.IndexOf(args, "-endfieldVisibilityFormatOutput"); Need(arg >= 0 && arg + 1 < args.Length, "Supply fresh -endfieldVisibilityFormatOutput."); output = Path.GetFullPath(args[arg + 1]); Need(!Directory.Exists(output), "Fresh format-probe output required."); Directory.CreateDirectory(output); owned = true;
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsComputeShaders && SystemInfo.supportsAsyncGPUReadback, "Real D3D11 compute/raw readback required.");
                byte[] packed = new byte[Markers.Length * 4]; Buffer.BlockCopy(Markers, 0, packed, 0, packed.Length); result.inputPackedRaw = Path.Combine(output, "original-dxgi-r10g10b10a2-markers.bin"); File.WriteAllBytes(result.inputPackedRaw, packed); result.inputSha256 = Hash(packed);
                temporary = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldVisibilityFormatProbe"); Directory.CreateDirectory(temporary); string source = temporary + "/Probe.compute"; File.WriteAllText(source, ComputeSource); AssetDatabase.ImportAsset(source, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(source); Need(compute != null, "Format probe compute import failed.");
                foreach (var format in new[] { GraphicsFormat.A2B10G10R10_UNormPack32, GraphicsFormat.A2R10G10B10_UNormPack32 })
                {
                    var row = new Row { requested = format.ToString(), enumValue = (int)format, sample = SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample), render = SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render), loadStore = SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.LoadStore) }; result.candidates.Add(row);
                    if (!row.sample) continue;
                    Texture2D texture = null; RenderTexture outputPacked = null, outputRgba = null;
                    try
                    {
                        texture = new Texture2D(8, 1, format, TextureCreationFlags.None); Need(texture != null, "Native Texture2D allocation returned null."); texture.hideFlags = HideFlags.HideAndDontSave; texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
                        texture.LoadRawTextureData(packed); texture.Apply(false, false); row.textureCreated = true; row.actual = texture.graphicsFormat.ToString(); Need(texture.graphicsFormat == format, "Texture2D changed declared format.");
                        outputPacked = Target(GraphicsFormat.R32_UInt); outputRgba = Target(GraphicsFormat.R32G32B32A32_SFloat); int kernel = compute.FindKernel("KProbe");
                        using (var command = new CommandBuffer()) { command.SetComputeTextureParam(compute, kernel, "_Input", texture); command.SetComputeTextureParam(compute, kernel, "_Packed", outputPacked); command.SetComputeTextureParam(compute, kernel, "_Rgba", outputRgba); command.DispatchCompute(compute, kernel, 1, 1, 1); Graphics.ExecuteCommandBuffer(command); }
                        byte[] actual = Readback(outputPacked), rgba = Readback(outputRgba); Need(actual.Length == packed.Length && rgba.Length == 128, "Format probe storage extent differs.");
                        for (int i = 0; i < Markers.Length; i++) if (BitConverter.ToUInt32(actual, i * 4) != Markers[i]) row.mismatchedPackedPixels++;
                        row.rawMappingExact = row.mismatchedPackedPixels == 0; row.sha256 = Hash(actual); row.packedRaw = Path.Combine(output, row.requested + "-repacked.u32"); row.rgbaFloatRaw = Path.Combine(output, row.requested + "-sampled.rgba32f"); File.WriteAllBytes(row.packedRaw, actual); File.WriteAllBytes(row.rgbaFloatRaw, rgba);
                    }
                    catch (Exception error) { row.error = error.ToString(); }
                    finally { if (texture != null) Object.DestroyImmediate(texture); Release(outputPacked); Release(outputRgba); }
                }
                result.exactCandidates = result.candidates.Count(r => r.textureCreated && r.rawMappingExact && string.IsNullOrEmpty(r.error)); result.passed = result.exactCandidates > 0; Need(result.passed, "No one-to-one original packed channel mapping proved.");
            }
            catch (Exception error) { result.error = error.ToString(); result.passed = false; Debug.LogException(error); }
            finally
            {
                try { if (temporary != null && Directory.Exists(temporary)) Need(AssetDatabase.DeleteAsset(temporary), "Temporary format-probe cleanup failed."); }
                catch (Exception error) { result.passed = false; result.error = (result.error ?? "") + "\nCleanup: " + error; }
                if (owned) File.WriteAllText(Path.Combine(output, "visibility-packed-format-probe.json"), JsonUtility.ToJson(result, true));
                Debug.Log("ENDFIELD_VISIBILITY_FORMAT_PROBE " + (result.passed ? "PASS " : "FAIL ") + output); if (Application.isBatchMode) EditorApplication.Exit(result.passed ? 0 : 1);
            }
        }
        static RenderTexture Target(GraphicsFormat format) { var t = new RenderTexture(new RenderTextureDescriptor(8, 1) { graphicsFormat = format, enableRandomWrite = true, msaaSamples = 1, useMipMap = false, autoGenerateMips = false, sRGB = false }) { hideFlags = HideFlags.HideAndDontSave }; Need(t.Create() && t.graphicsFormat == format, "Exact calibration UAV unavailable."); return t; }
        static byte[] Readback(RenderTexture target) { var r = AsyncGPUReadback.Request(target, 0); r.WaitForCompletion(); Need(!r.hasError, "Format-probe GPU readback failed."); return r.GetData<byte>().ToArray(); }
        static void Release(RenderTexture target) { if (target == null) return; target.Release(); Object.DestroyImmediate(target); }
        static string Hash(byte[] raw) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(raw)).Replace("-", ""); }
        static void Need(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); }
        const string ComputeSource = @"#pragma kernel KProbe
Texture2D<float4> _Input;
RWTexture2D<uint> _Packed;
RWTexture2D<float4> _Rgba;
[numthreads(8,1,1)]
void KProbe(uint3 id : SV_DispatchThreadID)
{
    float4 value = _Input.Load(int3(id.xy,0));
    uint4 q = (uint4)round(value * float4(1023,1023,1023,3));
    _Packed[id.xy] = q.x | (q.y << 10) | (q.z << 20) | (q.w << 30);
    _Rgba[id.xy] = value;
}";
    }
}
