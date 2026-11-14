using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    /// <summary>Imports an observed sampling constant only after checking the isolated capture evidence.</summary>
    public static class EndfieldCapturedSampling
    {
        const string InputPath = "ProjectSettings/EndfieldCapturedSamplingInputs.json";
        const string SourceSha256 = "8CC3F3F594149B1FFCFE54E8237367901B6646FACC7FC3983DBD1A15DB04BC12";
        const uint ExpectedBits = 0xBF800000u;
        static readonly string[] Materials = {
            "M_actor_endminf_body_01", "M_actor_endminf_brow_01", "M_actor_endminf_cloth_01",
            "M_actor_endminf_cloth_02", "M_actor_endminf_cloth_03", "M_actor_endminf_cloth_04",
            "M_actor_endminf_face_01", "M_actor_endminf_hair_01", "M_actor_endminf_hairt_01", "M_actor_endminf_iris_01"
        };

        [Serializable] public sealed class Window
        {
            public string capture, stage, pool, poolSha256, windowSha256;
            public int slot, firstConstant, numConstants;
        }
        [Serializable] public sealed class Inputs
        {
            public string schema, evidence, sourceReport, sourceReportSha256;
            public Window[] windows;
        }
        [Serializable] sealed class FileProof { public string path, sha256; public long bytes; }
        [Serializable] sealed class Shaders { public string ps, vs; }
        [Serializable] sealed class BufferProof
        {
            public string stage, pool, windowSha256, api, status, dumpEntry, resourceHash;
            public int slot, firstConstant, numConstants, byteOffset, byteLength, bindEvent;
        }
        [Serializable] sealed class NamedField
        {
            public string name, @array, components, windowSha256;
            public int @register, slot, poolRegister;
            public float[] float32;
            public long[] uint32;
        }
        [Serializable] sealed class ArrayProof { public int slot, registerCount; }
        [Serializable] sealed class DeclaredArrays { public ArrayProof ShaderVariablesGlobal_raw; }
        [Serializable] sealed class PositionProof { public bool countMatch, exactFloat32AfterAxisTransform; public float maxAbsoluteError; }
        [Serializable] sealed class IndexProof { public bool sameLength; }
        [Serializable] sealed class GeometryProof
        {
            public string meshName;
            public int vertexCount;
            public PositionProof positionComparison;
            public IndexProof indexComparison;
        }
        [Serializable] sealed class SourceRow
        {
            public string capture, materialCandidate, identityBoundary;
            public int @event, indexCount;
            public Shaders shaders;
            public GeometryProof geometry;
            public DeclaredArrays declaredArrays;
            public BufferProof[] constantBuffers;
            public NamedField[] namedFields;
        }
        [Serializable] sealed class SourceCapture { public string name; public FileProof cbIndex; public int uniqueSelectedDraws; }
        [Serializable] sealed class SourceReport
        {
            public string schema;
            public FileProof identity, nativeEvidenceMap, geometryIdentity, mapper;
            public SourceCapture[] captures;
            public SourceRow[] rows;
        }
        [Serializable] sealed class ProgramProof { public string path, sha256, runtimeHash; public long bytes; }
        [Serializable] sealed class ProgramPair { public ProgramProof ps, vs; }
        [Serializable] sealed class DrawProof { public int @event; public string operation; public Shaders shaders; }
        [Serializable] sealed class MaterialIdentity
        {
            public string material;
            public ProgramPair expectedPrograms;
            public DrawProof[] exactVsPsPairDraws;
        }
        [Serializable] sealed class IdentityCapture { public string name; public FileProof log; public MaterialIdentity[] selectedMaterialMatches; }
        [Serializable] sealed class IdentityReport { public string schema; public IdentityCapture[] captures; }
        [Serializable] sealed class NativeBuffer { public string rawName; public int slot, float4Rows; }
        [Serializable] sealed class Alias { public string name, rawName, components; public int row, byteOffset; }
        [Serializable] sealed class NativeMaterial
        {
            public string material;
            public FileProof pixelBytecode, vertexBytecode, sourceHlsl;
            public NativeBuffer[] constantBuffers;
            public Alias[] aliases;
        }
        [Serializable] sealed class NativeReport { public string schema; public NativeMaterial[] materials; }
        [Serializable] sealed class GeometryReport { public string schema; public FileProof model, materialInput, texturePayloadManifest; }
        [Serializable] sealed class PoolProof { public string path, sha256; public int byteLength; }
        [Serializable] sealed class SavedWindow { public string sha256, binary; public int byteLength; }
        [Serializable] sealed class ActionProof { public int @event; public string action; public Shaders shaders; public BufferProof[] constantBuffers; }
        [Serializable] sealed class CbIndex
        {
            public string schema, capture, logSha256;
            public PoolProof[] pools;
            public SavedWindow[] windows;
            public ActionProof[] actions;
        }
        [Serializable] sealed class Observation
        {
            public string capture, material, ps, vs, windowSha256, rawBits;
            public int drawEvent, poolRegister;
            public Vector4 row26;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-captured-surface-sampling-import-v1";
            public string boundary = "Only the observed ShaderVariablesGlobal PS b1 row26.x is imported as a native surface sampling override. Both captured display states and all 20 identified character draws agree. This does not alter URP globals, texture import settings, or establish complete material/image parity.";
            public Inputs inputs;
            public List<Observation> observations = new List<Observation>();
            public float nativeSurfaceMipBias;
            public bool enabled;
        }

        public static bool Configure(EndfieldIlluminationProfile profile, string results)
        {
            if (!File.Exists(InputPath)) return false;
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            if (!BitConverter.IsLittleEndian) throw new PlatformNotSupportedException("Captured D3D11 constant buffers are little endian.");
            var input = JsonUtility.FromJson<Inputs>(File.ReadAllText(InputPath));
            Require(input?.schema == "endfield-captured-surface-sampling-inputs-v1" && input.windows?.Length == 2
                && !string.IsNullOrWhiteSpace(input.evidence) && SameHash(input.sourceReportSha256, SourceSha256),
                "Expected the two-state, pinned captured sampling input DTO.");
            VerifyFile(input.sourceReport, SourceSha256, 1421185);
            var source = JsonUtility.FromJson<SourceReport>(File.ReadAllText(input.sourceReport));
            Require(source?.schema == "endfield-live-character-cb-semantics-v1" && source.captures?.Length == 2
                && source.rows?.Length == 20, "Expected complete original character CB semantics report.");
            VerifyFile(source.identity); VerifyFile(source.nativeEvidenceMap); VerifyFile(source.geometryIdentity); VerifyFile(source.mapper);
            var identity = JsonUtility.FromJson<IdentityReport>(File.ReadAllText(source.identity.path));
            var native = JsonUtility.FromJson<NativeReport>(File.ReadAllText(source.nativeEvidenceMap.path));
            var geometry = JsonUtility.FromJson<GeometryReport>(File.ReadAllText(source.geometryIdentity.path));
            Require(identity?.schema == "endfield-offline-live-shader-identity-v1" && identity.captures?.Length == 2
                && native?.schema == "endfield-live-capture-native-evidence-extraction-map-v1" && native.materials != null
                && geometry?.schema == "endfield-capture-mesh-identity-v1", "Original source identity/schema changed.");
            VerifyFile(geometry.model); VerifyFile(geometry.materialInput); VerifyFile(geometry.texturePayloadManifest);
            Require(source.captures.Select(x => x.name).Distinct().Count() == 2
                && input.windows.Select(x => x.capture).OrderBy(x => x).SequenceEqual(source.captures.Select(x => x.name).OrderBy(x => x)),
                "DTO must cover both distinct captured display states exactly once.");
            var report = new Report { inputs = input };
            var verifiedPrograms = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var verifiedHlsl = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            uint? commonBits = null;
            foreach (var window in input.windows)
            {
                Require(window.stage == "ps" && window.slot == 1 && window.firstConstant == 4128 && window.numConstants == 208,
                    "Expected actual ShaderVariablesGlobal PS b1 bound window, not the CB pool origin.");
                var sourceCapture = source.captures.Single(x => x.name == window.capture);
                Require(sourceCapture.uniqueSelectedDraws == 10, "Captured state is missing selected character draws.");
                VerifyFile(sourceCapture.cbIndex);
                var index = JsonUtility.FromJson<CbIndex>(File.ReadAllText(sourceCapture.cbIndex.path));
                var identityCapture = identity.captures.Single(x => x.name == window.capture);
                Require(index?.schema == "efmi-draw-cb-windows-v1" && index.actions != null && index.pools != null && index.windows != null
                    && string.Equals(Path.GetFileName(index.capture.TrimEnd('\\', '/')), window.capture, StringComparison.Ordinal)
                    && SamePath(identityCapture.log.path, Path.Combine(index.capture, "log.txt"))
                    && SameHash(index.logSha256, identityCapture.log.sha256), "CB window index does not match the captured log identity.");
                VerifyFile(identityCapture.log);
                var rows = source.rows.Where(x => x.capture == window.capture).ToArray();
                Require(rows.Length == 10 && rows.Select(x => x.@event).Distinct().Count() == 10
                    && rows.Select(x => x.materialCandidate).OrderBy(x => x).SequenceEqual(Materials.OrderBy(x => x)),
                    "Each display state must contain all ten distinct identified materials.");
                var poolProof = index.pools.Single(x => SamePath(Path.Combine(index.capture, x.path), window.pool));
                Require(SameHash(poolProof.sha256, window.poolSha256), "DTO pool SHA disagrees with original CB index.");
                VerifyFile(window.pool, poolProof.sha256, poolProof.byteLength);
                byte[] pool = File.ReadAllBytes(window.pool);
                int offset = checked(window.firstConstant * 16), length = checked(window.numConstants * 16);
                Require((long)offset + length <= pool.LongLength, "Captured CB window exceeds actual pool payload.");
                var bytes = new byte[length]; Buffer.BlockCopy(pool, offset, bytes, 0, length);
                Require(SameHash(Hash(bytes), window.windowSha256), "Actual bound CB window SHA256 changed.");
                var saved = index.windows.Single(x => SameHash(x.sha256, window.windowSha256));
                string savedPath = ResolveInside(Path.GetDirectoryName(sourceCapture.cbIndex.path), saved.binary);
                Require(saved.byteLength == length, "Saved CB window size does not match bound range.");
                VerifyFile(savedPath, window.windowSha256, length);
                Require(bytes.SequenceEqual(File.ReadAllBytes(savedPath)), "Saved and freshly sliced CB windows disagree.");
                uint bits = BitConverter.ToUInt32(bytes, 26 * 16);
                float bias = BitConverter.ToSingle(bytes, 26 * 16);
                Require(bits == ExpectedBits && Finite(bias) && bias == -1f
                    && (!commonBits.HasValue || commonBits.Value == bits), "Captured row26.x states do not consistently contain exact float32 -1.");
                commonBits = bits;
                foreach (var row in rows)
                {
                    Require(row.identityBoundary == "VS+PS plus complete geometry proof" && row.geometry?.vertexCount > 0
                        && row.geometry.indexComparison?.sameLength == true && row.geometry.positionComparison?.countMatch == true
                        && row.geometry.positionComparison.exactFloat32AfterAxisTransform && row.geometry.positionComparison.maxAbsoluteError == 0,
                        "Character draw lacks the original complete geometry identity proof.");
                    var materialIdentity = identityCapture.selectedMaterialMatches.Single(x => x.material == row.materialCandidate);
                    var identityDraw = materialIdentity.exactVsPsPairDraws.Single(x => x.@event == row.@event);
                    Require(identityDraw.operation == "DrawIndexedInstanced" && SameShaders(identityDraw.shaders, row.shaders),
                        "Selected draw does not match the observed original VS+PS pair.");
                    var material = native.materials.Single(x => x.material == row.materialCandidate);
                    VerifyProgram(materialIdentity.expectedPrograms.ps, material.pixelBytecode, row.shaders.ps, verifiedPrograms);
                    VerifyProgram(materialIdentity.expectedPrograms.vs, material.vertexBytecode, row.shaders.vs, verifiedPrograms);
                    if (verifiedHlsl.Add(material.sourceHlsl.path))
                    {
                        VerifyFile(material.sourceHlsl);
                        string hlsl = File.ReadAllText(material.sourceHlsl.path);
                        Require(hlsl.Contains("cbuffer ShaderVariablesGlobalUBO : register(b1)")
                            && hlsl.Contains("#define _GlobalMipBias (ShaderVariablesGlobal_raw[26u].x)"),
                            "Original symbol HLSL no longer proves PS b1 row26.x sampling alias.");
                    }
                    var array = row.declaredArrays?.ShaderVariablesGlobal_raw;
                    var nativeBuffer = material.constantBuffers.Single(x => x.rawName == "ShaderVariablesGlobal_raw");
                    var alias = material.aliases.Single(x => x.name == "_GlobalMipBias");
                    Require(array != null && array.slot == 1 && array.registerCount == nativeBuffer.float4Rows && array.registerCount > 26
                        && nativeBuffer.slot == 1 && alias.rawName == "ShaderVariablesGlobal_raw" && alias.row == 26
                        && alias.byteOffset == 416 && alias.components == "x", "Original sampling field layout changed.");
                    var bound = row.constantBuffers.Single(x => x.stage == "ps" && x.slot == 1);
                    var action = index.actions.Single(x => x.@event == row.@event);
                    var indexed = action.constantBuffers.Single(x => x.stage == "ps" && x.slot == 1);
                    Require(action.action == "DrawIndexedInstanced" && SameShaders(action.shaders, row.shaders)
                        && SameBuffer(bound, indexed) && bound.api == "PSSetConstantBuffers1" && bound.status == "extracted"
                        && bound.firstConstant == window.firstConstant && bound.numConstants == window.numConstants
                        && bound.byteOffset == offset && bound.byteLength == length && SameHash(bound.windowSha256, window.windowSha256)
                        && SamePath(Path.Combine(index.capture, bound.pool), window.pool), "Material draw is not bound to the verified global CB window.");
                    var field = row.namedFields.Single(x => x.name == "_GlobalMipBias");
                    Require(field.@array == "ShaderVariablesGlobal_raw" && field.@register == 26 && field.slot == 1 && field.components == "x"
                        && field.poolRegister == window.firstConstant + 26 && SameHash(field.windowSha256, window.windowSha256)
                        && field.float32?.Length == 1 && field.float32[0] == bias && field.uint32?.Length == 1 && field.uint32[0] == bits,
                        "Named field report disagrees with the physically verified raw sampling bits.");
                    report.observations.Add(new Observation { capture = window.capture, drawEvent = row.@event,
                        material = row.materialCandidate, ps = row.shaders.ps, vs = row.shaders.vs, windowSha256 = window.windowSha256,
                        rawBits = bits.ToString("X8"), poolRegister = field.poolRegister, row26 = Read(bytes, 26) });
                }
            }
            Require(report.observations.Count == 20 && commonBits == ExpectedBits, "Incomplete captured sampling verification.");
            report.nativeSurfaceMipBias = -1f; report.enabled = true;
            Directory.CreateDirectory(results);
            File.WriteAllText(Path.Combine(results, "captured-surface-sampling-import.json"), JsonUtility.ToJson(report, true));
            profile.nativeSurfaceMipBiasEnabled = true;
            profile.nativeSurfaceMipBias = report.nativeSurfaceMipBias;
            profile.nativeSurfaceMipBiasEvidence = input.evidence + "; source report SHA256=" + SourceSha256 + "; 20/20 draws, two physical CB windows, row26.x=0xBF800000";
            return true;
        }

        static void VerifyProgram(ProgramProof proof, FileProof original, string observed, Dictionary<string, string> verified)
        {
            Require(proof != null && original != null && SameHash(proof.sha256, original.sha256)
                && string.Equals(proof.runtimeHash, observed, StringComparison.OrdinalIgnoreCase), "Original program linkage disagrees with captured shader identity.");
            VerifyFile(original);
            if (!verified.TryGetValue(proof.path, out string runtime))
            {
                VerifyFile(proof.path, proof.sha256, proof.bytes);
                ulong fnv = 0; foreach (byte b in File.ReadAllBytes(proof.path)) unchecked { fnv = (fnv * 1099511628211UL) ^ b; }
                runtime = fnv.ToString("x16"); verified.Add(proof.path, runtime);
            }
            Require(string.Equals(runtime, observed, StringComparison.OrdinalIgnoreCase), "Original DXBC bytes do not reproduce captured FNV-0 shader identity.");
        }
        static bool SameShaders(Shaders a, Shaders b) => a != null && b != null
            && string.Equals(a.ps, b.ps, StringComparison.OrdinalIgnoreCase) && string.Equals(a.vs, b.vs, StringComparison.OrdinalIgnoreCase);
        static bool SameBuffer(BufferProof a, BufferProof b) => a != null && b != null && a.stage == b.stage && a.slot == b.slot
            && a.firstConstant == b.firstConstant && a.numConstants == b.numConstants && a.byteOffset == b.byteOffset && a.byteLength == b.byteLength
            && a.bindEvent == b.bindEvent && a.api == b.api && a.status == b.status && a.dumpEntry == b.dumpEntry
            && a.resourceHash == b.resourceHash && a.pool == b.pool && SameHash(a.windowSha256, b.windowSha256);
        static Vector4 Read(byte[] bytes, int register) => new Vector4(BitConverter.ToSingle(bytes, register * 16),
            BitConverter.ToSingle(bytes, register * 16 + 4), BitConverter.ToSingle(bytes, register * 16 + 8), BitConverter.ToSingle(bytes, register * 16 + 12));
        static string ResolveInside(string root, string relative)
        {
            string full = Path.GetFullPath(Path.Combine(root, relative));
            Require(full.StartsWith(Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase),
                "Saved CB window path escapes its evidence directory.");
            return full;
        }
        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        static bool SamePath(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b)
            && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        static bool SameHash(string a, string b) => !string.IsNullOrWhiteSpace(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        static void VerifyFile(FileProof proof)
        {
            Require(proof != null, "Missing original evidence file proof."); VerifyFile(proof.path, proof.sha256, proof.bytes);
        }
        static void VerifyFile(string path, string expected, long length)
        {
            Require(!string.IsNullOrWhiteSpace(path) && !string.IsNullOrWhiteSpace(expected) && File.Exists(path)
                && new FileInfo(path).Length == length && SameHash(Hash(File.ReadAllBytes(path)), expected),
                "Captured evidence file missing, resized, or SHA256 changed: " + path);
        }
    }
}
