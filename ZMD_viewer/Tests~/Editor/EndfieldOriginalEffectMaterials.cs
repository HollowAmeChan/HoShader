using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests
{
    /// <summary>Local original GPU payloads and identity-keyed VFX materials.
    /// No scene, fallback material, hierarchy, animation or attachment is created.
    /// Native input coverage is separate from rendering/particle acceptance.</summary>
    public static class EndfieldOriginalEffectMaterials
    {
        public const string ShaderName = "HoShader/Endfield/URP/Effect";
        [Serializable] sealed class Proof { public string path, sha256; }
        [Serializable] sealed class Stage { public string runtimeHash, sha256, path; }
        [Serializable] sealed class Pair { public Stage pixel, vertex; }
        [Serializable] sealed class Program
        { public int nativeEntry, parameterEntry; public string passName; public Pair pair; public int[] captureEvents; }
        [Serializable] sealed class Window
        { public string stage, pool, poolSha256, windowSha256; public int slot, byteOffset, byteLength; }
        [Serializable] sealed class Context
        {
            public float globalMipBias, exposureReciprocal, vfxTime;
            public float[] lodFade, instanceColorSubtract, timeControls;
            public Window[] windows;
        }
        [Serializable] sealed class Scalar { public string name; public float value; }
        [Serializable] sealed class Vector { public string name; public float[] value, sourceGammaValue; }
        [Serializable] sealed class Binding { public string name, identity; public bool defaultWhite; }
        [Serializable] sealed class MaterialInput
        {
            public string identity, name;
            public string[] sourceKeywords, reasons;
            public bool supported;
            public int nativeEntry, parameterEntry, renderQueue;
            public Scalar[] floats;
            public Vector[] vectors;
            public Binding[] textures;
        }
        [Serializable] sealed class Mip { public int level, offset, bytes; public string sha256; }
        [Serializable] sealed class TextureInput
        {
            public string identity, name, relativePath, sha256, format;
            public int width, height, mipCount, formatId, bytes, filterMode, anisoLevel, wrapModeU, wrapModeV, wrapModeW;
            public float mipMapBias;
            public bool sRGB, headerExactObjectConsumption;
            public Mip[] mips;
        }
        [Serializable] sealed class Document
        {
            public string schema, sourceShader, sourceBuild;
            public Proof[] proofs;
            public Program[] programs;
            public Context capturedContext;
            public MaterialInput[] materials;
            public TextureInput[] textures;
        }
        [Serializable] public sealed class MaterialRecord
        { public string identity, name, asset; public int nativeEntry, parameterEntry; public bool imported; public string[] reasons; }
        [Serializable] public sealed class TextureRecord
        { public string identity, asset, sha256, graphicsFormat; public int bytes, mipCount; public bool rawBytesEqual, headerExactObjectConsumption; }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-original-effect-material-import-v1", inputSha256, sourceBuild;
            public bool renderParityVerified, particleStreamsVerified, attachmentBasisVerified;
            public float capturedVfxTime;
            public List<MaterialRecord> materials = new List<MaterialRecord>();
            public List<TextureRecord> textures = new List<TextureRecord>();
        }
        public sealed class Result
        {
            public readonly Dictionary<string, Material> materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            public readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            public Report report;
        }

        public static Result Import(string sourceRoot, string outputFolder, string reportPath, bool verifyOriginalPools = true)
        {
            Local(sourceRoot); Local(outputFolder);
            string manifestPath = sourceRoot + "/effect-material-contracts.json";
            byte[] manifest = File.ReadAllBytes(manifestPath);
            var input = JsonUtility.FromJson<Document>(File.ReadAllText(manifestPath));
            if (input == null || input.schema != "endfield-original-effect-material-contracts-v1"
                || input.sourceShader != "HGRP/Effect/VFXBaseV2" || input.programs?.Length != 5
                || input.capturedContext == null || input.proofs?.Length != 6)
                throw new InvalidDataException("Require original effect shader, exact captured pairs and complete source contracts.");
            if (input.programs.Select(p => p.nativeEntry).Distinct().Count() != 5)
                throw new InvalidDataException("Require five distinct observed native program pairs.");
            foreach (var proof in input.proofs) Verify(File.ReadAllBytes(proof.path), proof.sha256, proof.path);
            foreach (var program in input.programs)
            {
                string expected = ExactPair(program.nativeEntry);
                string actual = program.parameterEntry + "|" + program.pair?.pixel?.runtimeHash + "|" + program.pair?.vertex?.runtimeHash
                    + "|" + program.pair?.pixel?.sha256 + "|" + program.pair?.vertex?.sha256;
                if (expected == null || actual != expected || program.passName != "ForwardOnly" || program.captureEvents == null || program.captureEvents.Length == 0)
                    throw new InvalidDataException("Unverified original effect program/pass association.");
            }
            if (verifyOriginalPools) foreach (var window in input.capturedContext.windows)
            {
                byte[] pool = File.ReadAllBytes(window.pool);
                Verify(pool, window.poolSha256, window.pool);
                if (window.byteOffset < 0 || window.byteLength < 0 || window.byteOffset + window.byteLength > pool.Length)
                    throw new InvalidDataException("Original CB window is out of bounds.");
                Verify(pool.Skip(window.byteOffset).Take(window.byteLength).ToArray(), window.windowSha256, "original constant window");
            }
            var shader = Shader.Find(ShaderName);
            if (shader == null || shader.FindPassTagValue(0, new UnityEngine.Rendering.ShaderTagId("LightMode")).name != "EndfieldEffectAfterDOF"
                || ShaderUtil.ShaderHasError(shader)) throw new InvalidDataException("Compile the exact effect color port before material import.");
            Folder(outputFolder); Folder(outputFolder + "/Textures"); Folder(outputFolder + "/Materials");
            var result = new Result { report = new Report { inputSha256 = Sha(manifest), sourceBuild = input.sourceBuild,
                capturedVfxTime = input.capturedContext.vfxTime } };
            foreach (var texture in input.textures)
            {
                string path = Path.GetFullPath(Path.Combine(sourceRoot, texture.relativePath));
                if (!path.StartsWith(Path.GetFullPath(sourceRoot) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Original texture payload escaped source root.");
                byte[] raw = File.ReadAllBytes(path);
                Verify(raw, texture.sha256, texture.identity);
                if (raw.Length != texture.bytes || !Enum.TryParse(texture.format, out TextureFormat format)
                    || (int)format != texture.formatId || !SystemInfo.SupportsTextureFormat(format))
                    throw new InvalidDataException("Original texture layout/format mismatch.");
                int offset = 0, level = 0;
                foreach (var mip in texture.mips)
                {
                    if (mip.level != level++ || mip.offset != offset || mip.bytes < 0 || offset + mip.bytes > raw.Length)
                        throw new InvalidDataException("Authored mip layout changed.");
                    Verify(raw.Skip(offset).Take(mip.bytes).ToArray(), mip.sha256, texture.identity + ":mip" + mip.level);
                    offset += mip.bytes;
                }
                if (level != texture.mipCount || offset != raw.Length) throw new InvalidDataException("Authored mip chain is incomplete.");
                var asset = new Texture2D(texture.width, texture.height, format, texture.mipCount, !texture.sRGB)
                { name = texture.name, filterMode = (FilterMode)texture.filterMode, anisoLevel = texture.anisoLevel,
                    mipMapBias = texture.mipMapBias, wrapModeU = (TextureWrapMode)texture.wrapModeU,
                    wrapModeV = (TextureWrapMode)texture.wrapModeV, wrapModeW = (TextureWrapMode)texture.wrapModeW };
                asset.LoadRawTextureData(raw); asset.Apply(false, false);
                string assetPath = outputFolder + "/Textures/" + IdentityFile(texture.identity) + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (existing == null) AssetDatabase.CreateAsset(asset, assetPath);
                else { EditorUtility.CopySerialized(asset, existing); Object.DestroyImmediate(asset); asset = existing; EditorUtility.SetDirty(asset); }
                bool equal = asset.GetRawTextureData<byte>().ToArray().SequenceEqual(raw);
                if (!equal || asset.mipmapCount != texture.mipCount || GraphicsFormatUtility.IsSRGBFormat(asset.graphicsFormat) != texture.sRGB)
                    throw new InvalidDataException("Unity modified original GPU texture bytes, mips or color space.");
                result.textures.Add(texture.identity, asset);
                result.report.textures.Add(new TextureRecord { identity = texture.identity, asset = assetPath, sha256 = texture.sha256,
                    graphicsFormat = asset.graphicsFormat.ToString(), bytes = raw.Length, mipCount = asset.mipmapCount, rawBytesEqual = equal,
                    headerExactObjectConsumption = texture.headerExactObjectConsumption });
            }
            foreach (var source in input.materials)
            {
                var record = new MaterialRecord { identity = source.identity, name = source.name, nativeEntry = source.nativeEntry,
                    parameterEntry = source.parameterEntry, reasons = source.reasons ?? Array.Empty<string>() };
                result.report.materials.Add(record);
                if (!source.supported) continue;
                var program = input.programs.SingleOrDefault(p => p.nativeEntry == source.nativeEntry && p.parameterEntry == source.parameterEntry);
                var keywords = SourceKeywords(source.nativeEntry);
                if (program == null || keywords == null || source.sourceKeywords == null || !source.sourceKeywords.SequenceEqual(keywords)
                    || record.reasons.Length != 0) throw new InvalidDataException("Supported material has an unported exact variant.");
                foreach (string gate in new[] { "_UseScreenUV", "_UseDisturb2", "_SampleTex1UseWeight1" })
                    if (source.floats.SingleOrDefault(v => v.name == gate)?.value != 0)
                        throw new InvalidDataException("Active unported effect branch: " + gate);
                if (source.floats.SingleOrDefault(v => v.name == "_UsePolarUV")?.value != (source.nativeEntry == 2182 ? 1 : 0))
                    throw new InvalidDataException("Polar branch does not match the observed exact program.");
                string[] slots = new[] { "_MainTex", "_SampleTex0", "_SampleTex1", "_SampleTex2" }
                    .Take(source.nativeEntry == 2149 ? 1 : source.nativeEntry == 2152 ? 2 : source.nativeEntry == 2159 ? 4 : 3).ToArray();
                if (source.textures == null || !source.textures.Select(t => t.name).SequenceEqual(slots))
                    throw new InvalidDataException("Original physical sample slots are incomplete.");
                foreach (var binding in source.textures)
                    if (!binding.defaultWhite && !result.textures.ContainsKey(binding.identity)) throw new InvalidDataException("Missing original source texture identity.");
                var material = new Material(shader) { name = source.name, renderQueue = source.renderQueue < 0 ? 3000 : source.renderQueue,
                    enableInstancing = false, doubleSidedGI = false, globalIlluminationFlags = MaterialGlobalIlluminationFlags.None };
                material.SetFloat("_EffectContractValid", 0);
                foreach (var value in source.floats) if (material.HasProperty(value.name)) material.SetFloat(value.name, value.value);
                foreach (var value in source.vectors)
                {
                    var vector = Vec(value.value);
                    if (value.name == "_MainTex_ST")
                    { material.SetTextureScale("_MainTex", new Vector2(vector.x, vector.y)); material.SetTextureOffset("_MainTex", new Vector2(vector.z, vector.w)); }
                    else if (material.HasProperty(value.name)) material.SetVector(value.name, vector);
                    if (value.sourceGammaValue?.Length == 4 && material.HasProperty(value.name + "SourceGamma"))
                        material.SetVector(value.name + "SourceGamma", Vec(value.sourceGammaValue));
                }
                foreach (var binding in source.textures) material.SetTexture(binding.name, binding.defaultWhite ? Texture2D.whiteTexture : result.textures[binding.identity]);
                string keyword = LocalKeyword(source.nativeEntry);
                if (keyword != null) material.EnableKeyword(keyword);
                var context = input.capturedContext;
                material.SetFloat("_EffectTime", context.vfxTime);
                material.SetFloat("_EffectExposure", context.exposureReciprocal);
                material.SetFloat("_EffectGlobalMipBias", context.globalMipBias);
                material.SetVector("_EffectTimeControls", Vec(context.timeControls));
                material.SetVector("_EffectLodFade", Vec(context.lodFade));
                material.SetVector("_EffectInstanceColorSubtract", Vec(context.instanceColorSubtract));
                material.SetFloat("_EffectContractValid", 1);
                string assetPath = outputFolder + "/Materials/" + IdentityFile(source.identity) + ".mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (existing == null) AssetDatabase.CreateAsset(material, assetPath);
                else { EditorUtility.CopySerialized(material, existing); Object.DestroyImmediate(material); material = existing; EditorUtility.SetDirty(material); }
                result.materials.Add(source.identity, material);
                record.asset = assetPath; record.imported = true;
            }
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(reportPath))
            { Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath))); File.WriteAllText(reportPath, JsonUtility.ToJson(result.report, true)); }
            return result;
        }

        static string ExactPair(int native)
        {
            switch (native)
            {
                case 2149: return "698|50d5e538409d32dc|0b2c21d04a1299b5|F8849E812223C15F5099686A703E37929432A9C621DCB89538FEC81FE3E7271E|0BC5F2D341EF5019247EFCE481BDB94DA87BB65DA736E204A1D41016A33A4F7A";
                case 2152: return "701|369de99524644b35|df89c509defc7b01|DCD5F21B48FA278AF58E8C785346B475865C2EA8045422E16E4B6AD7D4E0BDB3|9B2B010B2446DCCB17F0261338645BAF6990D332CA37278C4D9E6CDE5E3CE406";
                case 2155: return "704|6caddaedd2615236|bec65b9fe1355139|7E0C3A0F1A07BF43FB91B76685A6660F722C5B603BCFFADBBC5412562D6FD4C4|B81A1960A1C1A11834BD182352DCE7328A06664CD329720AA64ED080CC78D023";
                case 2159: return "708|68156e3f8c4cc734|73ede71f3f6ccf3c|1F2CAA465450DCB22C244585C89A0EEAFA0010E0D531211A1A91FA72F4A1DCDE|802F5B3E180ADACFF4372A86A4D4C2311D1ABB34E5737C972B8278E8E4C07121";
                case 2182: return "731|ad97878819b11e97|ca63b9acfdba7c64|CF5C6EFD8E43AC6D8803CF1CAB4D298C72D5E1C904E1522BC67A6B4672B63B59|EE0936F2572111F5B48FD1254BD5972A18A048465B9AF01CE8545EDFD994A928";
                default: return null;
            }
        }
        static string[] SourceKeywords(int native)
        {
            switch (native)
            {
                case 2149: return Array.Empty<string>();
                case 2152: return new[] { "_SAMPLE_TEX0" };
                case 2155: return new[] { "_SAMPLE_TEX0", "_SAMPLE_TEX1" };
                case 2159: return new[] { "_SAMPLE_TEX0", "_SAMPLE_TEX1", "_SAMPLE_TEX2" };
                case 2182: return new[] { "_SAMPLE_TEX0", "_SAMPLE_TEX1", "_USE_POLARUV", "_USE_SCREENUV" };
                default: return null;
            }
        }
        static string LocalKeyword(int native)
        {
            switch (native)
            {
                case 2152: return "_ENDFIELD_EFFECT_SAMPLE0";
                case 2155: return "_ENDFIELD_EFFECT_SAMPLE01";
                case 2159: return "_ENDFIELD_EFFECT_SAMPLE012";
                case 2182: return "_ENDFIELD_EFFECT_POLAR01";
                default: return null;
            }
        }
        static string IdentityFile(string identity) => Sha(System.Text.Encoding.UTF8.GetBytes(identity)).Substring(0, 24).ToLowerInvariant();
        static Vector4 Vec(float[] value)
        {
            if (value?.Length != 4 || value.Any(v => float.IsNaN(v) || float.IsInfinity(v))) throw new InvalidDataException("Require four finite native components.");
            return new Vector4(value[0], value[1], value[2], value[3]);
        }
        static string Sha(byte[] value) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(value)).Replace("-", ""); }
        static void Verify(byte[] value, string expected, string label)
        { if (!string.Equals(Sha(value), expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Original effect proof integrity mismatch: " + label); }
        static void Local(string path)
        { if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/EndfieldLocal/", StringComparison.Ordinal) || path.Contains("..") || path.Contains('\\')) throw new InvalidDataException("Game-derived effect assets must remain beneath local ignored assets."); }
        static void Folder(string path)
        { if (!AssetDatabase.IsValidFolder(path)) { int slash = path.LastIndexOf('/'); Folder(path.Substring(0, slash)); AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1)); } }
    }
}
