using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchStageBoundaryDepthAuditV1
{
    /// <summary>Read-only queued snapshots. Does not change raster state, depth,
    /// color contents, draw order, projection or an acceptance predicate.</summary>
    public sealed class EndfieldNativeStageBoundaryDiagnosticsV1 : IDisposable
    {
        public static readonly string[] OrderedBoundaries =
            { "post-floor54", "beforeWall", "afterWall", "after87", "final" };
        [Serializable] public sealed class Saved
        { public string name, path, sha256, producer; public long bytes; }
        [Serializable] public sealed class Boundary
        {
            public string name, hdrStatus;
            public Saved depth32, stencil32, hdrR11;
        }
        [Serializable] public sealed class Receipt
        {
            public string schema = "endfield-stage-boundary-raw-evidence-v1";
            public string qualification = "DIAGNOSTIC_ONLY_NOT_ORIGINAL_NATIVE_STAGE_OR_WHOLE_SCENE_ACCEPTANCE";
            public string packetSha256, currentGpuStateSha256, previousGpuStateSha256;
            public long sourceFrame, previousSourceFrame;
            public int width, height;
            public bool allSnapshotReadbacksCompleted;
            public string rowOrder = "Raw AsyncGPUReadback native row order; no flip, decode, tonemap or upload";
            public List<Boundary> boundaries = new List<Boundary>();
        }
        sealed class Snapshot
        { public string name; public ComputeBuffer ds; public RenderTexture hdr; }

        readonly ComputeShader helper;
        readonly int width, height, kernel;
        readonly List<Snapshot> snapshots = new List<Snapshot>();
        Receipt receipt;
        bool gpuUsePending, submitted, captured, disposed;
        public bool IsGpuUsePending => gpuUsePending;
        public bool HasFrame => receipt != null;

        public EndfieldNativeStageBoundaryDiagnosticsV1(ComputeShader acceptedDumpNativeHelper, int sourceWidth, int sourceHeight)
        {
            helper = acceptedDumpNativeHelper != null ? acceptedDumpNativeHelper : throw new ArgumentNullException(nameof(acceptedDumpNativeHelper));
            if (sourceWidth <= 0 || sourceHeight <= 0) throw new ArgumentOutOfRangeException(nameof(sourceWidth));
            width = sourceWidth; height = sourceHeight; kernel = helper.FindKernel("DumpNative");
        }
        public void BeginFrame(long sourceFrame, long previousSourceFrame, string packetSha256, string currentGpuStateSha256, string previousGpuStateSha256)
        {
            Alive();
            if (receipt != null || snapshots.Count != 0 || gpuUsePending) throw new InvalidOperationException("Complete, persist and release the previous diagnostic frame first.");
            if (sourceFrame != previousSourceFrame + 1 || !IsHash(packetSha256) || !IsHash(currentGpuStateSha256) || !IsHash(previousGpuStateSha256)) throw new ArgumentException("Exact consecutive frame identity and SHA256 values required.");
            receipt = new Receipt { width = width, height = height, sourceFrame = sourceFrame, previousSourceFrame = previousSourceFrame, packetSha256 = packetSha256, currentGpuStateSha256 = currentGpuStateSha256, previousGpuStateSha256 = previousGpuStateSha256 };
            submitted = false; captured = false;
        }
        public void Record(CommandBuffer commands, string boundary, RenderTexture sourceDepthStencil, RenderTexture producedHdrR11)
        {
            Alive();
            if (receipt == null || captured || submitted || snapshots.Count >= OrderedBoundaries.Length || boundary != OrderedBoundaries[snapshots.Count]) throw new InvalidOperationException("Record exactly the five declared boundaries in source order before submission.");
            if (commands == null || sourceDepthStencil == null || !sourceDepthStencil.IsCreated() || sourceDepthStencil.width != width || sourceDepthStencil.height != height || sourceDepthStencil.depthStencilFormat != GraphicsFormat.D32_SFloat_S8_UInt || sourceDepthStencil.antiAliasing != 1) throw new ArgumentException("Exact current full-size single-sample D32S8 source required.");
            if (snapshots.Count == 0 ? producedHdrR11 != null : producedHdrR11 == null) throw new ArgumentException("post-floor54 has no produced HDR; every later boundary requires produced HDR.");
            if (producedHdrR11 != null && (!producedHdrR11.IsCreated() || producedHdrR11.width != width || producedHdrR11.height != height || producedHdrR11.graphicsFormat != GraphicsFormat.B10G11R11_UFloatPack32 || producedHdrR11.antiAliasing != 1)) throw new ArgumentException("Exact full-size single-sample R11G11B10 HDR source required.");
            var s = new Snapshot { name = boundary };
            try
            {
                s.ds = new ComputeBuffer(checked(width * height * 2), 4, ComputeBufferType.Structured);
                if (producedHdrR11 != null)
                {
                    s.hdr = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = GraphicsFormat.B10G11R11_UFloatPack32, depthStencilFormat = GraphicsFormat.None, msaaSamples = 1, mipCount = 1, useMipMap = false, autoGenerateMips = false }) { name = "Diagnostic raw R11 " + boundary, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0, mipMapBias = 0 };
                    if (!s.hdr.Create()) throw new InvalidOperationException("Diagnostic same-format R11 allocation failed.");
                }
            }
            catch { ReleaseSnapshot(s); throw; }
            snapshots.Add(s); gpuUsePending = true;
            commands.SetComputeIntParams(helper, "_Size", width, height);
            commands.SetComputeTextureParam(helper, kernel, Shader.PropertyToID("_NativeDepth"), sourceDepthStencil, 0, RenderTextureSubElement.Depth);
            commands.SetComputeTextureParam(helper, kernel, Shader.PropertyToID("_NativeStencil"), sourceDepthStencil, 0, RenderTextureSubElement.Stencil);
            commands.SetComputeBufferParam(helper, kernel, "_NativeWords", s.ds);
            commands.DispatchCompute(helper, kernel, (width + 7) / 8, (height + 7) / 8, 1);
            if (s.hdr != null) commands.CopyTexture(producedHdrR11, s.hdr);
        }
        // Call only immediately AFTER the owning stage executes its command stream.
        // This explicit handshake does not execute or acknowledge the stage itself.
        public void MarkOwnerCommandStreamSubmitted()
        {
            Alive();
            if (receipt == null || submitted || snapshots.Count != OrderedBoundaries.Length || !gpuUsePending) throw new InvalidOperationException("All five queued snapshots and one actual owner submission required.");
            submitted = true;
        }
        public string CaptureAndPersist(string freshFrameDirectory)
        {
            Alive();
            if (!submitted || !gpuUsePending || captured || snapshots.Count != OrderedBoundaries.Length) throw new InvalidOperationException("Submit the complete owner stream before diagnostic readback.");
            string dir = Path.GetFullPath(freshFrameDirectory);
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (dir.StartsWith(assets, StringComparison.OrdinalIgnoreCase) || Directory.Exists(dir) || File.Exists(dir)) throw new IOException("Fresh evidence directory outside Assets required.");
            Directory.CreateDirectory(dir);
            foreach (var s in snapshots)
            {
                // Persist each boundary as soon as it is available. A later failed
                // guard cannot erase the already-observed baseline/earlier stage.
                var r = AsyncGPUReadback.Request(s.ds); r.WaitForCompletion();
                if (!r.done || r.hasError) throw new InvalidOperationException("Native DS diagnostic readback failed at " + s.name + "; retain owners.");
                var words = r.GetData<uint>();
                if (words.Length != width * height * 2) throw new InvalidDataException("Native DS diagnostic extent mismatch.");
                var d = new uint[width * height]; var st = new uint[d.Length];
                for (int i = 0; i < d.Length; i++) { d[i] = words[2 * i]; st[i] = words[2 * i + 1]; }
                var db = new byte[d.Length * 4]; var sb = new byte[db.Length];
                Buffer.BlockCopy(d, 0, db, 0, db.Length); Buffer.BlockCopy(st, 0, sb, 0, sb.Length);
                var b = new Boundary { name = s.name, hdrStatus = s.hdr == null ? "not-yet-produced" : "same-format-command-copy-of-produced-R11" };
                b.depth32 = Save(dir, s.name + "-depth32.raw", db, "Accepted DumpNative depth aspect; exact float32 bits");
                b.stencil32 = Save(dir, s.name + "-stencil32.raw", sb, "Accepted DumpNative stencil aspect; one uint32 per pixel");
                if (s.hdr != null)
                {
                    var c = AsyncGPUReadback.Request(s.hdr, 0); c.WaitForCompletion();
                    if (!c.done || c.hasError) throw new InvalidOperationException("Native R11 diagnostic readback failed at " + s.name + "; retain owners.");
                    byte[] raw = c.GetData<byte>().ToArray();
                    if (raw.Length != width * height * 4) throw new InvalidDataException("Native R11 diagnostic extent mismatch.");
                    b.hdrR11 = Save(dir, s.name + "-hdr-r11.raw", raw, "Raw same-format R11 command CopyTexture; no shader, conversion or resolve");
                }
                receipt.boundaries.Add(b);
                WriteNew(Path.Combine(dir, s.name + "-boundary-receipt-v1.json"), JsonUtility.ToJson(b, true));
            }
            // The last successful readback proves all preceding snapshots complete.
            // Keep immutable raw evidence before returning to any acceptance guard.
            gpuUsePending = false; captured = true; receipt.allSnapshotReadbacksCompleted = true;
            string path = Path.Combine(dir, "stage-boundary-raw-receipt-v1.json");
            WriteNew(path, JsonUtility.ToJson(receipt, true)); return path;
        }
        public void ReleaseCompletedFrame()
        {
            Alive();
            if (gpuUsePending || !captured) throw new InvalidOperationException("Persist every successful diagnostic readback before release.");
            foreach (var s in snapshots) ReleaseSnapshot(s); snapshots.Clear(); receipt = null; submitted = false; captured = false;
        }
        public void Dispose()
        {
            if (disposed) return;
            if (gpuUsePending) throw new InvalidOperationException("Retain queued diagnostic resources until real successful GPU readback.");
            foreach (var s in snapshots) ReleaseSnapshot(s); snapshots.Clear(); receipt = null; disposed = true;
        }
        static Saved Save(string dir, string name, byte[] bytes, string producer)
        {
            string path = Path.Combine(dir, name);
            using (var f = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) f.Write(bytes, 0, bytes.Length);
            using (var sha = SHA256.Create()) return new Saved { name = name, path = path, bytes = bytes.LongLength, sha256 = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""), producer = producer };
        }
        static void WriteNew(string path, string text)
        { using (var f = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) using (var w = new StreamWriter(f, new System.Text.UTF8Encoding(false))) w.Write(text); }
        static bool IsHash(string s) => s != null && s.Length == 64 && s.All(Uri.IsHexDigit);
        static void ReleaseSnapshot(Snapshot s)
        { s.ds?.Dispose(); if (s.hdr != null) { s.hdr.Release(); if (Application.isPlaying) Object.Destroy(s.hdr); else Object.DestroyImmediate(s.hdr); } }
        void Alive() { if (disposed) throw new ObjectDisposedException(GetType().Name); }
    }
}
