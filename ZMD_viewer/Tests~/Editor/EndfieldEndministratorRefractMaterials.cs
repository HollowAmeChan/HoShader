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

namespace HoShader.ZMD.Viewer.Tests
{
    /// <summary>Imports the independent, exact HGRP/Effect/VFXRefract family.
    /// The importer is identity keyed and fails closed on every source proof;
    /// The production shader is loaded from the UPM package during import.
    /// it creates no hierarchy, animation, attachment or runtime feature.</summary>
    public static class EndfieldEndministratorRefractMaterials
    {
        const string Local = "Assets/EndfieldLocal/Endministrator/Effects";
        const string ShaderName = "HoShader/Endfield/URP/Refract";
        const string SourceShader = "HGRP/Effect/VFXRefract";
        const string SourceBuild = "20261016_66da2b09";
        const string ShaderIdentity = "CAB-2e04428f53aa90c5ba670338c86ab22b:7766268189260370413";
        const string Schema = "endfield-refract-material-contracts-v1";

        [Serializable] sealed class Proof { public string path, sha256; }
        [Serializable] sealed class Stage { public string path, sha256; }
        [Serializable] sealed class Program
        {
            public int nativeEntry, parameterEntry;
            public string passName, shaderIdentity, localVariant, parameterPath, parameterSHA256;
            public string[] sourceKeywords;
            public Stage pixel, vertex;
            // The offline contract stores the original pair under `pair`.
            // Accept that explicit schema without weakening the proof checks.
            public Pair pair;
        }
        [Serializable] sealed class Pair { public Stage pixel, vertex; }
        [Serializable] sealed class Scalar { public string name; public float value; }
        [Serializable] sealed class Vector { public string name; public float[] value, sourceGammaValue; }
        [Serializable] sealed class Binding { public string name, identity; public bool defaultWhite; public float[] scale, offset; }
        [Serializable] sealed class Fixed { public string name; public float value; }
        [Serializable] sealed class Mip { public int level, width, height, offset, bytes; public string sha256; }
        [Serializable] sealed class TextureInput
        {
            public string identity, name, relativePath, sha256, format;
            public int width, height, mipCount, formatId, bytes, filterMode, anisoLevel, wrapModeU, wrapModeV, wrapModeW;
            public float mipMapBias; public bool sRGB, headerExactObjectConsumption; public Mip[] mips;
        }
        [Serializable] sealed class MaterialInput
        {
            public string identity, name, shader, shaderIdentity, sourceTree, sourceTreeSHA256;
            public string[] sourceKeywords, sourceInvalidKeywords; public int nativeEntry, parameterEntry, renderQueue;
            public Scalar[] floats; public Vector[] vectors; public Binding[] textures; public Fixed[] fixedValues;
        }
        [Serializable] sealed class Context
        { public float vfxTime, globalMipBias, exposureReciprocal, instanceAlphaSubtract; public float[] lodFade; }
        [Serializable] sealed class Document
        {
            public string schema, sourceBuild, sourceShader, sourceShaderIdentity, localShader, boundary;
            public Proof[] proofs; public Program[] programs; public MaterialInput[] materials; public TextureInput[] textures; public Binding[] physicalSlots; public Context defaultContext;
        }
        [Serializable] public sealed class MaterialRecord
        { public string identity, name, asset; public int nativeEntry, parameterEntry; public bool imported; public string[] sourceInvalidKeywords; }
        [Serializable] public sealed class TextureRecord
        { public string identity, asset, sha256, graphicsFormat; public int bytes, mipCount; public bool rawBytesEqual, headerExactObjectConsumption; }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-refract-material-import-v1", inputSha256, sourceBuild, contextKind = "explicit-preview-defaults-not-captured";
            public bool renderParityVerified, particleStreamsVerified, attachmentBasisVerified;
            public List<MaterialRecord> materials = new List<MaterialRecord>(); public List<TextureRecord> textures = new List<TextureRecord>();
        }
        public sealed class Result
        { public readonly Dictionary<string, Material> materials = new Dictionary<string, Material>(StringComparer.Ordinal); public readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal); public Report report; }

        public static void RunBatch()
        {
            Import(Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_REFRACT_INPUTS") ?? Local + "/MaterialInputsRefractV1",
                Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_REFRACT_OUTPUT") ?? Local + "/MaterialGeneratedRefractV1",
                Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_REFRACT_REPORT") ?? "TestResults/EndministratorEffects/RefractMaterialsV1/import.json");
        }

        public static Result Import(string sourceRoot, string outputFolder, string reportPath)
        {
            LocalPath(sourceRoot); LocalPath(outputFolder);
            string manifestPath = sourceRoot + "/refract-material-contracts.json"; byte[] manifest = File.ReadAllBytes(manifestPath);
            var input = JsonUtility.FromJson<Document>(File.ReadAllText(manifestPath)); ValidateDocument(input);
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) throw new InvalidDataException("Refract source import requires D3D11.");
            foreach (var proof in input.proofs) Verify(File.ReadAllBytes(Required(proof.path, "manifest proof")), proof.sha256, proof.path);
            RequireUnique(input.programs.Select(p => p.nativeEntry.ToString()), "program"); RequireUnique(input.materials.Select(m => m.identity), "material"); RequireUnique(input.textures.Select(t => t.identity), "texture");
            var shader = Shader.Find(ShaderName); if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidDataException("Compile the exact production Refract shader first.");
            var lightMode = new ShaderTagId("LightMode"); if (shader.passCount != 2 || shader.FindPassTagValue(0, lightMode).name != "EndfieldRefractBeforeDOF" || shader.FindPassTagValue(1, lightMode).name != "EndfieldRefractAfterDOF") throw new InvalidDataException("Production Refract pass contract changed.");
            VerifyPrograms(input.programs);
            var raw = new Dictionary<string, byte[]>(StringComparer.Ordinal); foreach (var texture in input.textures) raw.Add(texture.identity, VerifyTexture(sourceRoot, texture));
            foreach (var material in input.materials) VerifyMaterial(material, input, raw);
            Folder(outputFolder); Folder(outputFolder + "/Textures"); Folder(outputFolder + "/Materials");
            var result = new Result { report = new Report { inputSha256 = Sha(manifest), sourceBuild = input.sourceBuild } };
            foreach (var texture in input.textures)
            {
                var asset = new Texture2D(texture.width, texture.height, (TextureFormat)texture.formatId, texture.mipCount, !texture.sRGB) { name = texture.name, filterMode = (FilterMode)texture.filterMode, anisoLevel = texture.anisoLevel, mipMapBias = texture.mipMapBias, wrapModeU = (TextureWrapMode)texture.wrapModeU, wrapModeV = (TextureWrapMode)texture.wrapModeV, wrapModeW = (TextureWrapMode)texture.wrapModeW };
                asset.LoadRawTextureData(raw[texture.identity]); asset.Apply(false, false); string path = outputFolder + "/Textures/" + IdentityFile(texture.identity) + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (existing == null) { Empty(path); AssetDatabase.CreateAsset(asset, path); } else { EditorUtility.CopySerialized(asset, existing); Object.DestroyImmediate(asset); asset = existing; EditorUtility.SetDirty(asset); }
                bool equal = asset.GetRawTextureData<byte>().ToArray().SequenceEqual(raw[texture.identity]); if (!equal || asset.format != (TextureFormat)texture.formatId || asset.mipmapCount != texture.mipCount || GraphicsFormatUtility.IsSRGBFormat(asset.graphicsFormat) != texture.sRGB) throw new InvalidDataException("Unity modified exact Refract texture: " + texture.identity);
                result.textures.Add(texture.identity, asset); result.report.textures.Add(new TextureRecord { identity = texture.identity, asset = path, sha256 = texture.sha256, graphicsFormat = asset.graphicsFormat.ToString(), bytes = raw[texture.identity].Length, mipCount = texture.mipCount, rawBytesEqual = equal, headerExactObjectConsumption = texture.headerExactObjectConsumption });
            }
            var context = input.defaultContext;
            foreach (var source in input.materials)
            {
                var material = new Material(shader) { name = source.name, renderQueue = source.renderQueue < 0 ? 3000 : source.renderQueue, enableInstancing = false, doubleSidedGI = false, globalIlluminationFlags = MaterialGlobalIlluminationFlags.None };
                foreach (var value in source.floats) if (material.HasProperty(value.name)) material.SetFloat(value.name, value.value);
                foreach (var value in source.vectors)
                { var v = Vec(value.value); if (value.name.EndsWith("_ST", StringComparison.Ordinal)) { string slot = value.name.Substring(0, value.name.Length - 3); if (material.HasProperty(slot)) { material.SetTextureScale(slot, new Vector2(v.x, v.y)); material.SetTextureOffset(slot, new Vector2(v.z, v.w)); } } else if (material.HasProperty(value.name)) material.SetVector(value.name, v); }
                foreach (var binding in source.textures) material.SetTexture(binding.name, binding.defaultWhite ? Texture2D.whiteTexture : result.textures[binding.identity]);
                foreach (var fixedValue in source.fixedValues) if (material.HasProperty(fixedValue.name)) material.SetFloat(fixedValue.name, fixedValue.value);
                material.SetFloat("_EffectContractValid", 0); material.SetFloat("_EffectNativeProgram", source.nativeEntry); material.SetFloat("_EffectTime", context.vfxTime); material.SetFloat("_EffectGlobalMipBias", context.globalMipBias); material.SetFloat("_EffectInstanceAlphaSubtract", context.instanceAlphaSubtract); material.SetVector("_EffectLodFade", Vec(context.lodFade)); material.SetFloat("_EffectContractValid", 1); material.EnableKeyword(source.nativeEntry == 205 || source.nativeEntry == 304 ? "_ENDFIELD_REFRACT_BLEND_RGB" : "_ENDFIELD_REFRACT_DISSOLVE");
                string path = outputFolder + "/Materials/" + IdentityFile(source.identity) + ".mat"; var existing = AssetDatabase.LoadAssetAtPath<Material>(path); if (existing == null) { Empty(path); AssetDatabase.CreateAsset(material, path); } else { EditorUtility.CopySerialized(material, existing); Object.DestroyImmediate(material); material = existing; EditorUtility.SetDirty(material); }
                result.materials.Add(source.identity, material); result.report.materials.Add(new MaterialRecord { identity = source.identity, name = source.name, asset = path, nativeEntry = source.nativeEntry, parameterEntry = source.parameterEntry, imported = true, sourceInvalidKeywords = source.sourceInvalidKeywords });
            }
            AssetDatabase.SaveAssets(); string full = Path.GetFullPath(reportPath); Directory.CreateDirectory(Path.GetDirectoryName(full)); File.WriteAllText(full, JsonUtility.ToJson(result.report, true)); return result;
        }

        static void ValidateDocument(Document d)
        { if (d == null || d.schema != Schema || d.sourceBuild != SourceBuild || d.sourceShader != SourceShader || d.sourceShaderIdentity != ShaderIdentity || d.localShader != ShaderName || d.proofs == null || d.programs == null || d.programs.Length != 4 || d.materials == null || d.materials.Length != 3 || d.textures == null || d.textures.Length != 3 || d.defaultContext == null || d.defaultContext.vfxTime != 0 || d.defaultContext.globalMipBias != 0 || d.defaultContext.exposureReciprocal != 1) throw new InvalidDataException("Incomplete exact Refract material contract."); }
        static void VerifyPrograms(Program[] programs)
        {
            foreach (var p in programs)
            {
                var pixel = p.pixel ?? p.pair?.pixel;
                var vertex = p.vertex ?? p.pair?.vertex;
                if (p.passName != "Refraction" || p.shaderIdentity != ShaderIdentity || pixel == null || vertex == null
                    || (p.nativeEntry != 189 && p.nativeEntry != 288 && p.nativeEntry != 205 && p.nativeEntry != 304))
                    throw new InvalidDataException("Unverified Refract native program.");
                Verify(File.ReadAllBytes(Required(p.parameterPath, $"program {p.nativeEntry} parameter")), p.parameterSHA256, p.parameterPath);
                Verify(File.ReadAllBytes(Required(pixel.path, $"program {p.nativeEntry} pixel")), pixel.sha256, pixel.path);
                Verify(File.ReadAllBytes(Required(vertex.path, $"program {p.nativeEntry} vertex")), vertex.sha256, vertex.path);
            }
        }
        static void VerifyMaterial(MaterialInput m, Document d, Dictionary<string, byte[]> raw)
        { if (m.shader != SourceShader || m.shaderIdentity != ShaderIdentity || m.floats == null || m.vectors == null || m.textures == null || m.fixedValues == null) throw new InvalidDataException("Incomplete Refract material: " + m.identity); Verify(File.ReadAllBytes(Required(m.sourceTree, "material " + m.identity + " source tree")), m.sourceTreeSHA256, m.sourceTree); foreach (var f in m.floats) Finite(f.value, f.name); foreach (var v in m.vectors) Vec(v.value); foreach (var b in m.textures) if (!b.defaultWhite && !raw.ContainsKey(b.identity)) throw new InvalidDataException("Missing exact Refract texture: " + b.identity); string expected = m.nativeEntry == 205 || m.nativeEntry == 304 ? "blend-rgb" : "dissolve"; var p = d.programs.Single(x => x.nativeEntry == m.nativeEntry); if (p.localVariant != expected || p.parameterEntry != m.parameterEntry) throw new InvalidDataException("Material/native Refract association changed."); }
        static byte[] VerifyTexture(string root, TextureInput t)
        { if (!t.headerExactObjectConsumption || t.formatId != 25 || !t.sRGB || t.mips == null || t.mips.Length != t.mipCount) throw new InvalidDataException("Unverified Refract BC7 texture header: " + t.identity); string path = Contained(root, t.relativePath); byte[] raw = File.ReadAllBytes(path); Verify(raw, t.sha256, t.identity); long offset = 0; for (int i = 0; i < t.mips.Length; i++) { int w = Math.Max(1, t.width >> i), h = Math.Max(1, t.height >> i), bytes = Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * 16; var m = t.mips[i]; if (m.level != i || m.width != w || m.height != h || m.offset != offset || m.bytes != bytes || offset + bytes > raw.Length) throw new InvalidDataException("Refract mip layout changed: " + t.identity); Verify(raw.Skip((int)offset).Take(bytes).ToArray(), m.sha256, t.identity + ":mip" + i); offset += bytes; } if (offset != raw.Length) throw new InvalidDataException("Refract texture trailing bytes: " + t.identity); return raw; }
        static string Contained(string root, string relative) { if (Path.IsPathRooted(relative)) throw new InvalidDataException("Texture path must be relative."); string full = Path.GetFullPath(Path.Combine(root, relative)); string prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar; if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Texture escaped contract root."); return full; }
        static void LocalPath(string path) { if (string.IsNullOrEmpty(path) || !path.StartsWith(Local, StringComparison.Ordinal) || path.Contains("..") || path.Contains('\\')) throw new InvalidDataException("Refract assets must remain under local Endministrator assets."); }
        static string Required(string path, string label) { if (string.IsNullOrWhiteSpace(path)) throw new InvalidDataException("Missing proof path: " + label); return path; }
        static void Folder(string path) { if (!AssetDatabase.IsValidFolder(path)) { int slash = path.LastIndexOf('/'); Folder(path.Substring(0, slash)); AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1)); } }
        static void Empty(string path) { if (AssetDatabase.LoadMainAssetAtPath(path) != null) throw new InvalidDataException("Unexpected asset at deterministic path: " + path); }
        static void RequireUnique(IEnumerable<string> values, string label) { var set = new HashSet<string>(StringComparer.Ordinal); foreach (var x in values) if (string.IsNullOrWhiteSpace(x) || !set.Add(x)) throw new InvalidDataException("Duplicate " + label); }
        static void Finite(float x, string label) { if (float.IsNaN(x) || float.IsInfinity(x)) throw new InvalidDataException("Nonfinite " + label); }
        static Vector4 Vec(float[] x) { if (x == null || x.Length != 4 || x.Any(float.IsNaN) || x.Any(float.IsInfinity)) throw new InvalidDataException("Require four finite vector values."); return new Vector4(x[0], x[1], x[2], x[3]); }
        static string IdentityFile(string value) => Sha(System.Text.Encoding.UTF8.GetBytes(value)).Substring(0, 24).ToLowerInvariant();
        static string Sha(byte[] value) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(value)).Replace("-", ""); }
        static void Verify(byte[] value, string expected, string label) { if (!string.Equals(Sha(value), expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Proof hash mismatch: " + label); }
    }
}
