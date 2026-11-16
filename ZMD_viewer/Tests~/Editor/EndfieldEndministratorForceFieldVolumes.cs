using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Local-only exact source volume transport. Does not bind a field,
    /// change a scene, or establish original force/particle behavior.</summary>
    public static class EndfieldEndministratorForceFieldVolumes
    {
        public const string DefaultInputs = "Assets/EndfieldLocal/Endministrator/Effects/MaterialInputsV1/ForceFieldVolumes";
        public const string ExactIdentity = "CAB-40349914e91e3ff488688f280280046d:-72851360742510437";
        const string Schema = "endfield-endministrator-forcefield-volume-inputs-v1";
        const string SourceBuild = "20261016_66da2b09";
        const string PayloadSha = "778df2d4e841830ff2f23ec6de9d593971a863a9c1dfc0f84882891b8101fcd7";
        const string TreeSha = "72b2bee8d73a04010e7e63da109206f7c560f9b8518d7610c0c5c1f5ed6eec55";
        const string BundleSha = "e7cd6cb0e9272d8ecaaed107d0fd719be3f6c8c2e92b454e59a2bff353474baa";
        const string AssetFile = "Native/T_fx_noise_worley3d_01.asset";
        const string RecordFile = "Native/texture3d-import-record.json";
        static readonly string[] FieldIdentities = {
            "CAB-72044df92f6ff49458941a0aad30ac4d:3040835817142447225", "CAB-72044df92f6ff49458941a0aad30ac4d:9151654824322952313",
            "CAB-72044df92f6ff49458941a0aad30ac4d:5803149947776298105", "CAB-72044df92f6ff49458941a0aad30ac4d:6923483394376363129",
            "CAB-72044df92f6ff49458941a0aad30ac4d:-7913548314601034631", "CAB-72044df92f6ff49458941a0aad30ac4d:-3082531011633058695" };

        [Serializable] sealed class Proof { public string path, sha256; }
        [Serializable] sealed class Mip { public int level, width, height, depth, offset, bytes; public string sha256; }
        [Serializable] sealed class Volume
        {
            public string identity, name, rawFile, sha256, graphicsFormat, textureFormat;
            public int bytes, width, height, depth, mipCount, graphicsFormatId, textureFormatId, sourceColorSpaceField;
            public int filterMode, anisoLevel, wrapModeU, wrapModeV, wrapModeW, sourceTextureGroup, sourceUsageMode;
            public float mipMapBias;
            public bool sRGB, sourceReadable;
            public string[] forceFieldIdentities;
            public Mip[] mips;
        }
        [Serializable] sealed class Contract
        {
            public string schema, sourceBuild, sourceBundleSha256;
            public Proof[] proofs;
            public Volume[] volumes;
            public bool forceFieldBehaviorVerified;
        }
        [Serializable] sealed class Provenance { public string source, sourceSha256, identity, type; }
        [Serializable] sealed class ImportRecord
        {
            public string schema = "endfield-original-forcefield-volume-import-record-v1";
            public string identity, contractSha256, asset, assetSha256, assetGuid, importProcess, utc;
        }
        [Serializable] public sealed class MipReadback
        { public int level, width, height, depth, bytes; public string sha256; public bool rawBytesEqual; }
        [Serializable] public sealed class NativeHeader
        {
            public string name, textureFormat, graphicsFormat;
            public int width, height, depth, mipCount, textureFormatId, graphicsFormatId;
            public int filterMode, anisoLevel, wrapModeU, wrapModeV, wrapModeW;
            public float mipMapBias;
            public bool graphicsFormatSRGB, dataSRGB, readable;
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-endministrator-forcefield-volume-readback-v1";
            public string utc, unityVersion, graphicsDevice, process, mode, input, inputSha256, identity, asset, assetSha256, error;
            public bool passed, createdAsset, sourceProofsVerified, originalPayloadVerified, nativePropertiesVerified, rawMipsVerified;
            public bool savedAssetRecordVerified, freshProcessReadbackVerified, forceFieldBehaviorVerified, sceneModified;
            public string boundary = "Exact native Texture3D source/header/sampler and all authored mip bytes only. No scene or ForceField is edited. Force behavior, external-force environment, actor history and rendering parity require independent evidence.";
            public NativeHeader native;
            public List<MipReadback> mips = new List<MipReadback>();
        }
        public sealed class Result
        {
            public readonly Dictionary<string, Texture3D> textures = new Dictionary<string, Texture3D>(StringComparer.Ordinal);
            public Report report;
        }
        sealed class Prepared { public Contract contract; public Volume volume; public byte[] raw; public string contractHash, root, assetPath, recordPath; }

        /// <summary>Returns the exact CAB:PathID-to-Texture3D map for an importer
        /// to bind explicitly. Existing different native assets fail closed.</summary>
        public static Result Import(string sourceRoot = DefaultInputs, string reportPath = null)
            => Execute(sourceRoot, false, reportPath);

        /// <summary>Read-only verification of the saved native asset; requires
        /// a different Unity process from the one that first created it.</summary>
        public static Result VerifySaved(string sourceRoot = DefaultInputs, string reportPath = null)
            => Execute(sourceRoot, true, reportPath);

        [MenuItem("HoShader/Endfield/Import original Endministrator ForceField volume")]
        public static void Run() => Import();
        public static void ImportBatch() => Batch(false);
        public static void VerifyBatch() => Batch(true);
        static void Batch(bool verify)
        {
            string output = Full(Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_VOLUME_RESULTS")
                ?? "TestResults/EndministratorEffects/ForceFieldVolume/" + (verify ? "Verify" : "Import"));
            bool passed = false;
            try
            {
                Require(!Directory.Exists(output) || !Directory.EnumerateFileSystemEntries(output).Any(), "Require an empty new result directory.");
                var result = verify ? VerifySaved(DefaultInputs, Path.Combine(output, "volume-readback.json"))
                    : Import(DefaultInputs, Path.Combine(output, "volume-readback.json"));
                passed = result.report.passed;
            }
            catch (Exception error) { Debug.LogError(error); }
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        static Result Execute(string sourceRoot, bool verify, string reportPath)
        {
            var result = new Result { report = new Report { utc = DateTime.UtcNow.ToString("o"), unityVersion = Application.unityVersion,
                graphicsDevice = SystemInfo.graphicsDeviceType.ToString(), process = ProcessToken(), mode = verify ? "verify-existing-fresh-process" : "import-or-verify-existing" } };
            var report = result.report;
            Texture3D temporary = null;
            try
            {
                var input = Preflight(sourceRoot); var volume = input.volume;
                report.input = input.root + "/forcefield-volume-contract.json"; report.inputSha256 = input.contractHash;
                report.identity = volume.identity; report.asset = input.assetPath;
                report.sourceProofsVerified = report.originalPayloadVerified = true;
                NoLinks(Full(input.assetPath)); NoLinks(Full(input.recordPath));
                Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supports3DTextures,
                    "Verify the original volume with the configured D3D11/Texture3D host, not null graphics or a different backend.");
                Object existing = AssetDatabase.LoadMainAssetAtPath(input.assetPath);
                Texture3D asset = existing as Texture3D;
                if (existing != null) Require(asset != null, "Existing exact asset path has another native type.");
                if (asset == null)
                {
                    Require(!verify, "The saved exact volume asset does not exist.");
                    Require(!File.Exists(Full(input.assetPath)) && !File.Exists(Full(input.assetPath + ".meta")) && !File.Exists(Full(input.recordPath)),
                        "Refusing an existing/orphaned asset, meta or provenance record.");
                    temporary = new Texture3D(16, 16, 16, GraphicsFormat.R8G8B8A8_UNorm, TextureCreationFlags.MipChain, 5)
                    {
                        name = volume.name, filterMode = (FilterMode)volume.filterMode, anisoLevel = volume.anisoLevel,
                        mipMapBias = volume.mipMapBias, wrapModeU = (TextureWrapMode)volume.wrapModeU,
                        wrapModeV = (TextureWrapMode)volume.wrapModeV, wrapModeW = (TextureWrapMode)volume.wrapModeW
                    };
                    foreach (var mip in volume.mips) temporary.SetPixelData(input.raw, mip.level, mip.offset);
                    temporary.Apply(false, false);
                    VerifyNative(temporary, input, report);
                    Folder(input.root + "/Native");
                    AssetDatabase.CreateAsset(temporary, input.assetPath); asset = temporary; temporary = null;
                    AssetDatabase.SaveAssetIfDirty(asset);
                    report.createdAsset = true;
                    var record = new ImportRecord { identity = ExactIdentity, contractSha256 = input.contractHash,
                        asset = input.assetPath, assetSha256 = Sha(File.ReadAllBytes(Full(input.assetPath))),
                        assetGuid = AssetDatabase.AssetPathToGUID(input.assetPath), importProcess = report.process, utc = DateTime.UtcNow.ToString("o") };
                    WriteNew(Full(input.recordPath), JsonUtility.ToJson(record, true));
                }
                else VerifyNative(asset, input, report);

                var saved = JsonUtility.FromJson<ImportRecord>(File.ReadAllText(Full(input.recordPath)));
                report.assetSha256 = Sha(File.ReadAllBytes(Full(input.assetPath)));
                Require(saved != null && saved.schema == "endfield-original-forcefield-volume-import-record-v1"
                    && saved.identity == ExactIdentity && saved.contractSha256 == input.contractHash && saved.asset == input.assetPath
                    && saved.assetSha256 == report.assetSha256 && saved.assetGuid == AssetDatabase.AssetPathToGUID(input.assetPath)
                    && !string.IsNullOrEmpty(saved.importProcess), "Saved asset bytes/GUID/import provenance differ; no overwrite performed.");
                report.savedAssetRecordVerified = true;
                if (verify)
                {
                    Require(saved.importProcess != report.process, "Fresh-process saved-asset verification cannot run in the original import process.");
                    report.freshProcessReadbackVerified = true;
                }
                result.textures.Add(ExactIdentity, asset);
                report.passed = report.sourceProofsVerified && report.originalPayloadVerified && report.nativePropertiesVerified
                    && report.rawMipsVerified && report.savedAssetRecordVerified && (!verify || report.freshProcessReadbackVerified);
                Require(report.passed, "Original volume read-back did not complete.");
                return result;
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                if (temporary != null) Object.DestroyImmediate(temporary);
                if (!string.IsNullOrEmpty(reportPath))
                {
                    string full = Full(reportPath); Directory.CreateDirectory(Path.GetDirectoryName(full));
                    Require(!File.Exists(full), "Refusing an existing volume report.");
                    File.WriteAllText(full, JsonUtility.ToJson(report, true));
                }
            }
        }

        static Prepared Preflight(string sourceRoot)
        {
            string root = Full(sourceRoot);
            Require(root.Equals(Full(DefaultInputs), StringComparison.OrdinalIgnoreCase), "Require the sole project's exact local-only volume inputs.");
            NoLinks(root);
            byte[] data = File.ReadAllBytes(Required(root, "forcefield-volume-contract.json"));
            var input = JsonUtility.FromJson<Contract>(System.Text.Encoding.UTF8.GetString(data));
            Require(input != null && input.schema == Schema && input.sourceBuild == SourceBuild && input.sourceBundleSha256 == BundleSha
                && input.proofs?.Length == 2 && input.volumes?.Length == 1 && !input.forceFieldBehaviorVerified,
                "Require the exact independently recovered Texture3D contract.");
            Require(input.proofs.Select(p => p.path).OrderBy(p => p, StringComparer.Ordinal).SequenceEqual(
                new[] { "SourceProofs/source-provenance.json", "SourceProofs/texture3d-tree.json" }), "Source proof paths differ.");
            foreach (var proof in input.proofs) Require(Sha(File.ReadAllBytes(Required(root, proof.path))) == proof.sha256, "Source proof SHA differs: " + proof.path);
            Require(input.proofs.Single(p => p.path.EndsWith("texture3d-tree.json", StringComparison.Ordinal)).sha256 == TreeSha, "Exact TypeTree proof differs.");
            var source = JsonUtility.FromJson<Provenance>(File.ReadAllText(Required(root, "SourceProofs/source-provenance.json")));
            Require(source != null && source.identity == ExactIdentity && source.type == "Texture3D"
                && string.Equals(source.sourceSha256, BundleSha, StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(source.source) == "73680578f325514318b8b01f.ab", "Source bundle provenance differs.");
            var volume = input.volumes[0];
            Require(volume != null && volume.identity == ExactIdentity && volume.name == "T_fx_noise_worley3d_01"
                && volume.rawFile == "RawTextures/T_fx_noise_worley3d_01.bytes" && volume.sha256 == PayloadSha && volume.bytes == 18724
                && volume.width == 16 && volume.height == 16 && volume.depth == 16 && volume.mipCount == 5 && volume.mips?.Length == 5
                && volume.graphicsFormatId == 8 && volume.graphicsFormat == "R8G8B8A8_UNorm" && volume.textureFormatId == 4 && volume.textureFormat == "RGBA32"
                && !volume.sRGB && volume.sourceColorSpaceField == 0 && volume.sourceReadable && volume.filterMode == 1 && volume.anisoLevel == 1
                && volume.mipMapBias == 0 && volume.wrapModeU == 0 && volume.wrapModeV == 0 && volume.wrapModeW == 0
                && volume.sourceTextureGroup == 0 && volume.sourceUsageMode == 0
                && volume.forceFieldIdentities != null && volume.forceFieldIdentities.SequenceEqual(FieldIdentities), "Exact volume header/sampler/consumer contract differs.");
            byte[] raw = File.ReadAllBytes(Required(root, volume.rawFile));
            Require(raw.Length == volume.bytes && Sha(raw) == PayloadSha, "Original volume raw payload SHA differs.");
            int offset = 0;
            for (int level = 0; level < 5; level++)
            {
                int size = Math.Max(1, 16 >> level), count = size * size * size * 4; var mip = volume.mips[level];
                Require(mip != null && mip.level == level && mip.width == size && mip.height == size && mip.depth == size
                    && mip.offset == offset && mip.bytes == count && Sha(Slice(raw, offset, count)) == mip.sha256,
                    "Original authored mip layout/SHA differs at " + level);
                offset += count;
            }
            Require(offset == raw.Length, "Original mips do not consume the payload exactly.");
            return new Prepared { contract = input, volume = volume, raw = raw, contractHash = Sha(data), root = DefaultInputs,
                assetPath = DefaultInputs + "/" + AssetFile, recordPath = DefaultInputs + "/" + RecordFile };
        }

        static void VerifyNative(Texture3D texture, Prepared input, Report report)
        {
            var v = input.volume;
            if (texture != null) report.native = new NativeHeader { name = texture.name, width = texture.width,
                height = texture.height, depth = texture.depth, mipCount = texture.mipmapCount,
                textureFormat = texture.format.ToString(), graphicsFormat = texture.graphicsFormat.ToString(),
                textureFormatId = (int)texture.format, graphicsFormatId = (int)texture.graphicsFormat,
                graphicsFormatSRGB = GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat), dataSRGB = texture.isDataSRGB,
                readable = texture.isReadable, filterMode = (int)texture.filterMode, anisoLevel = texture.anisoLevel,
                mipMapBias = texture.mipMapBias, wrapModeU = (int)texture.wrapModeU, wrapModeV = (int)texture.wrapModeV, wrapModeW = (int)texture.wrapModeW };
            Require(texture != null && texture.name == v.name && texture.width == 16 && texture.height == 16 && texture.depth == 16
                && texture.mipmapCount == 5 && texture.format == TextureFormat.RGBA32 && texture.graphicsFormat == GraphicsFormat.R8G8B8A8_UNorm
                && !GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat) && !texture.isDataSRGB && texture.isReadable
                && texture.filterMode == FilterMode.Bilinear && texture.anisoLevel == 1 && texture.mipMapBias == 0
                && texture.wrapModeU == TextureWrapMode.Repeat && texture.wrapModeV == TextureWrapMode.Repeat && texture.wrapModeW == TextureWrapMode.Repeat,
                "Native Texture3D changed dimensions/format/sRGB/readability/mips/sampler.");
            report.nativePropertiesVerified = true; report.mips.Clear();
            foreach (var mip in v.mips)
            {
                byte[] actual = texture.GetPixelData<byte>(mip.level).ToArray();
                bool equal = actual.Length == mip.bytes && Sha(actual) == mip.sha256 && actual.SequenceEqual(Slice(input.raw, mip.offset, mip.bytes));
                report.mips.Add(new MipReadback { level = mip.level, width = mip.width, height = mip.height, depth = mip.depth,
                    bytes = actual.Length, sha256 = Sha(actual), rawBytesEqual = equal });
                Require(equal, "Native Texture3D authored mip bytes changed at " + mip.level);
            }
            report.rawMipsVerified = report.mips.Count == 5 && report.mips.All(m => m.rawBytesEqual);
        }

        static string Required(string root, string relative)
        {
            Require(!string.IsNullOrEmpty(relative) && !Path.IsPathRooted(relative), "Require a relative local source path.");
            string full = Path.GetFullPath(Path.Combine(root, relative));
            Require(full.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), "Local volume path escaped its input root.");
            NoLinks(full); Require(File.Exists(full), "Missing local volume input: " + relative); return full;
        }
        static void NoLinks(string path)
        {
            var info = new DirectoryInfo(Directory.Exists(path) ? path : Path.GetDirectoryName(path));
            for (; info != null; info = info.Parent) Require(!info.Exists || (info.Attributes & FileAttributes.ReparsePoint) == 0, "Volume input has a junction/symlink ancestor.");
            if (File.Exists(path)) Require((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0, "Volume input is a symlink.");
        }
        static void Folder(string assetPath)
        {
            string parent = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            Require(assetPath.StartsWith(DefaultInputs + "/", StringComparison.Ordinal) && AssetDatabase.IsValidFolder(parent), "Require the existing exact local-only parent folder.");
            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetPath));
        }
        static string ProcessToken()
        { using (var process = System.Diagnostics.Process.GetCurrentProcess()) return process.Id + ":" + process.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture); }
        static string Full(string path) => Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(Path.GetDirectoryName(Application.dataPath), path));
        static byte[] Slice(byte[] source, int offset, int count) { var bytes = new byte[count]; Buffer.BlockCopy(source, offset, bytes, 0, count); return bytes; }
        static string Sha(byte[] data) { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(data)).Replace("-", "").ToLowerInvariant(); }
        static void WriteNew(string path, string content) { using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write)) using (var writer = new StreamWriter(stream)) writer.Write(content); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
