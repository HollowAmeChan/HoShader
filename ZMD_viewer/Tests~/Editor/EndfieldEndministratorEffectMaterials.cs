using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests
{
    /// <summary>Exact Endministrator source-program/material contracts and original GPU textures.
    /// The explicit context is a preview default, never a captured global-constant claim.
    /// This importer creates neither hierarchy, animation nor renderer acceptance evidence.</summary>
    public static class EndfieldEndministratorEffectMaterials
    {
        public const string ShaderName = "HoShader/Endfield/URP/Effect";
        public const string SourceShader = "HGRP/Effect/VFXBaseV2";
        public const string SourceBuild = "20261016_66da2b09";
        const string SourceShaderIdentity = "CAB-9fe1ba4f3ce8edb2f54eb3e35709a336:-1430105248647086886";
        const string Schema = "endfield-endministrator-effect-material-contracts-v1";

        [Serializable] sealed class Proof { public string path, sha256; }
        [Serializable] sealed class Stage { public string sha256, path; }
        [Serializable] sealed class Pair { public Stage pixel, vertex; }
        [Serializable] sealed class Program
        {
            public int nativeEntry, parameterEntry;
            public string passName, parameterPath, parameterSHA256, shaderIdentity;
            public string[] sourceKeywords, localKeywords;
            public Pair pair;
        }
        [Serializable] sealed class Context
        {
            public float globalMipBias, exposureReciprocal, vfxTime;
            public float[] lodFade, instanceColorSubtract, timeControls;
        }
        [Serializable] sealed class Scalar { public string name; public float value; }
        [Serializable] sealed class Vector { public string name; public float[] value, sourceGammaValue; }
        [Serializable] sealed class Binding { public string name, identity; public bool defaultWhite; }
        [Serializable] sealed class Gate
        { public string name, mode; public float value, minimum, maximum; }
        [Serializable] sealed class MaterialInput
        {
            public string identity, name, shader, shaderIdentity;
            public string[] sourceKeywords, reasons;
            public bool supported;
            public int nativeEntry, parameterEntry, renderQueue;
            public Scalar[] floats;
            public Vector[] vectors;
            public Binding[] textures;
            public Gate[] activeGates;
        }
        [Serializable] sealed class Mip
        { public int level, width, height, offset, bytes; public string sha256; }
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
            public Context defaultContext;
            public MaterialInput[] materials;
            public TextureInput[] textures;
        }
        [Serializable] public sealed class MaterialRecord
        {
            public string identity, name, shader, shaderIdentity, asset;
            public int nativeEntry, parameterEntry, checkedGateCount;
            public bool declaredSupported, sourceContractAccepted, imported;
            public string[] reasons;
        }
        [Serializable] public sealed class TextureRecord
        {
            public string identity, asset, sha256, graphicsFormat;
            public int bytes, mipCount;
            public bool rawBytesEqual, headerExactObjectConsumption;
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-endministrator-effect-material-import-v1", inputSha256, sourceBuild;
            public string contextKind = "explicit-preview-defaults-not-captured";
            public bool renderParityVerified, particleStreamsVerified, attachmentBasisVerified;
            public float previewVfxTime, previewGlobalMipBias, previewExposureReciprocal;
            public List<MaterialRecord> materials = new List<MaterialRecord>();
            public List<TextureRecord> textures = new List<TextureRecord>();
        }
        public sealed class Result
        {
            public readonly Dictionary<string, Material> materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            public readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            public Report report;
        }

        sealed class ExactProgram
        {
            public readonly int native, parameter;
            public readonly string pixel, vertex, parameterHash;
            public readonly string[] sourceKeywords, localKeywords;
            public ExactProgram(int n, int p, string ps, string vs, string ph, string[] source, params string[] local)
            { native = n; parameter = p; pixel = ps; vertex = vs; parameterHash = ph; sourceKeywords = source; localKeywords = local; }
        }
        sealed class GateRule
        {
            public readonly string name, mode;
            public readonly float minimum, maximum;
            public GateRule(string n, float value) { name = n; mode = "equal"; minimum = maximum = value; }
            public GateRule(string n, float min, float max) { name = n; mode = "range"; minimum = min; maximum = max; }
        }

        public static void RunBatch()
        {
            string source = Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_MATERIAL_INPUTS");
            string output = Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_MATERIAL_OUTPUT");
            string report = Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_MATERIAL_REPORT");
            var result = Import(string.IsNullOrEmpty(source) ? "Assets/EndfieldLocal/Endministrator/Effects/MaterialInputsV1" : source,
                string.IsNullOrEmpty(output) ? "Assets/EndfieldLocal/Endministrator/Effects/MaterialGeneratedV1" : output,
                string.IsNullOrEmpty(report) ? "TestResults/EndministratorEffects/MaterialsV1/import.json" : report);
            Debug.Log("Endministrator source material import: " + result.materials.Count + " materials, " + result.textures.Count
                + " original GPU textures. Preview defaults are not captured context; render parity remains separately unverified.");
        }

        public static Result Import(string sourceRoot, string outputFolder, string reportPath)
        {
            Local(sourceRoot); Local(outputFolder);
            string manifestPath = sourceRoot + "/effect-material-contracts.json";
            byte[] manifest = File.ReadAllBytes(manifestPath);
            var input = JsonUtility.FromJson<Document>(File.ReadAllText(manifestPath));
            if (input == null || input.schema != Schema || input.sourceShader != SourceShader || input.sourceBuild != SourceBuild
                || input.programs == null || input.programs.Length != ExactPrograms.Length || input.materials == null
                || input.textures == null || input.proofs == null || input.proofs.Length == 0)
                throw new InvalidDataException("Require the independently audited Endministrator source contract.");
            VerifyDefaultContext(input.defaultContext);
            RequireUnique(input.programs.Select(p => p == null ? null : p.nativeEntry.ToString()), "native program");
            RequireUnique(input.proofs.Select(p => p?.path), "proof path");
            foreach (var proof in input.proofs) Verify(File.ReadAllBytes(Required(proof.path)), proof.sha256, proof.path);
            foreach (var program in input.programs) VerifyProgram(program);
            RequireUnique(input.textures.Select(t => t?.identity), "texture identity");
            RequireUnique(input.materials.Select(m => m?.identity), "material identity");

            // Preflight every material and payload before writing the first Unity asset.
            var rawTextures = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var texture in input.textures) rawTextures.Add(texture.identity, VerifyTexture(sourceRoot, texture));
            var records = new Dictionary<string, MaterialRecord>(StringComparer.Ordinal);
            foreach (var material in input.materials) records.Add(material.identity, VerifyMaterial(material, input.programs, rawTextures));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
                throw new InvalidDataException("Original Endministrator GPU texture/material verification requires D3D11.");
            var shader = Shader.Find(ShaderName);
            var lightMode = new ShaderTagId("LightMode");
            if (shader == null || shader.passCount < 2
                || shader.FindPassTagValue(0, lightMode).name != "EndfieldEffectAfterDOF"
                || shader.FindPassTagValue(1, lightMode).name != "EndfieldEffectBeforeDOF" || ShaderUtil.ShaderHasError(shader))
                throw new InvalidDataException("Compile both exact effect color stages before importing materials.");
            foreach (string keyword in ExactPrograms.SelectMany(p => p.localKeywords).Distinct())
                if (!shader.keywordSpace.FindKeyword(keyword).isValid)
                    throw new InvalidDataException("The production effect shader is missing an audited local keyword: " + keyword);

            Folder(outputFolder); Folder(outputFolder + "/Textures"); Folder(outputFolder + "/Materials");
            var context = input.defaultContext;
            var result = new Result { report = new Report { inputSha256 = Sha(manifest), sourceBuild = input.sourceBuild,
                previewVfxTime = context.vfxTime, previewGlobalMipBias = context.globalMipBias,
                previewExposureReciprocal = context.exposureReciprocal } };
            foreach (var texture in input.textures)
            {
                byte[] raw = rawTextures[texture.identity];
                var format = (TextureFormat)texture.formatId;
                var asset = new Texture2D(texture.width, texture.height, format, texture.mipCount, !texture.sRGB)
                {
                    name = texture.name, filterMode = (FilterMode)texture.filterMode, anisoLevel = texture.anisoLevel,
                    mipMapBias = texture.mipMapBias, wrapModeU = (TextureWrapMode)texture.wrapModeU,
                    wrapModeV = (TextureWrapMode)texture.wrapModeV, wrapModeW = (TextureWrapMode)texture.wrapModeW
                };
                asset.LoadRawTextureData(raw); asset.Apply(false, false);
                string assetPath = outputFolder + "/Textures/" + IdentityFile(texture.identity) + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (existing == null)
                {
                    RequireEmptyAssetPath(assetPath);
                    AssetDatabase.CreateAsset(asset, assetPath);
                }
                else { EditorUtility.CopySerialized(asset, existing); Object.DestroyImmediate(asset); asset = existing; EditorUtility.SetDirty(asset); }
                bool equal = asset.GetRawTextureData<byte>().ToArray().SequenceEqual(raw);
                if (!equal || asset.width != texture.width || asset.height != texture.height || asset.format != format
                    || asset.mipmapCount != texture.mipCount || GraphicsFormatUtility.IsSRGBFormat(asset.graphicsFormat) != texture.sRGB
                    || asset.filterMode != (FilterMode)texture.filterMode || asset.anisoLevel != texture.anisoLevel
                    || asset.mipMapBias != texture.mipMapBias || asset.wrapModeU != (TextureWrapMode)texture.wrapModeU
                    || asset.wrapModeV != (TextureWrapMode)texture.wrapModeV || asset.wrapModeW != (TextureWrapMode)texture.wrapModeW)
                    throw new InvalidDataException("Unity changed the original texture bytes, format, dimensions, mips, color space or sampler: " + texture.identity);
                result.textures.Add(texture.identity, asset);
                result.report.textures.Add(new TextureRecord { identity = texture.identity, asset = assetPath, sha256 = texture.sha256,
                    graphicsFormat = asset.graphicsFormat.ToString(), bytes = raw.Length, mipCount = asset.mipmapCount,
                    rawBytesEqual = equal, headerExactObjectConsumption = true });
            }
            foreach (var source in input.materials)
            {
                var record = records[source.identity]; result.report.materials.Add(record);
                if (!source.supported) continue;
                var program = ExactPrograms.Single(p => p.native == source.nativeEntry);
                var material = new Material(shader) { name = source.name, renderQueue = source.renderQueue < 0 ? 3000 : source.renderQueue,
                    enableInstancing = false, doubleSidedGI = false, globalIlluminationFlags = MaterialGlobalIlluminationFlags.None };
                material.SetFloat("_EffectContractValid", 0);
                foreach (var value in source.floats)
                    if (!Reserved(value.name) && material.HasProperty(value.name)) material.SetFloat(value.name, value.value);
                foreach (var value in source.vectors)
                {
                    var vector = Vec(value.value);
                    if (value.name == "_MainTex_ST" || value.name == "_OffsetTex_ST")
                    {
                        string slot = value.name == "_MainTex_ST" ? "_MainTex" : "_OffsetTex";
                        material.SetTextureScale(slot, new Vector2(vector.x, vector.y));
                        material.SetTextureOffset(slot, new Vector2(vector.z, vector.w));
                    }
                    else if (!Reserved(value.name) && material.HasProperty(value.name)) material.SetVector(value.name, vector);
                    if (value.sourceGammaValue != null && value.sourceGammaValue.Length != 0 && material.HasProperty(value.name + "SourceGamma"))
                        material.SetVector(value.name + "SourceGamma", Vec(value.sourceGammaValue));
                }
                foreach (var binding in source.textures)
                    material.SetTexture(binding.name, binding.defaultWhite ? Texture2D.whiteTexture : result.textures[binding.identity]);
                foreach (var keyword in program.localKeywords) material.EnableKeyword(keyword);
                material.SetFloat("_EffectTime", context.vfxTime);
                material.SetFloat("_EffectExposure", context.exposureReciprocal);
                material.SetFloat("_EffectGlobalMipBias", context.globalMipBias);
                material.SetVector("_EffectTimeControls", Vec(context.timeControls));
                material.SetVector("_EffectLodFade", Vec(context.lodFade));
                material.SetVector("_EffectInstanceColorSubtract", Vec(context.instanceColorSubtract));
                material.SetFloat("_EffectContractValid", 1);
                string assetPath = outputFolder + "/Materials/" + IdentityFile(source.identity) + ".mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (existing == null) { RequireEmptyAssetPath(assetPath); AssetDatabase.CreateAsset(material, assetPath); }
                else { EditorUtility.CopySerialized(material, existing); Object.DestroyImmediate(material); material = existing; EditorUtility.SetDirty(material); }
                result.materials.Add(source.identity, material);
                record.asset = assetPath; record.imported = true;
            }
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(reportPath))
            {
                string full = Path.GetFullPath(reportPath);
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllText(full, JsonUtility.ToJson(result.report, true));
            }
            return result;
        }

        static void VerifyProgram(Program source)
        {
            if (source == null) throw new InvalidDataException("Null source program.");
            var exact = ExactPrograms.SingleOrDefault(p => p.native == source.nativeEntry);
            if (exact == null || source.parameterEntry != exact.parameter || source.shaderIdentity != SourceShaderIdentity
                || source.passName != "ForwardOnly" || source.pair?.pixel == null || source.pair.vertex == null
                || !Same(source.sourceKeywords, exact.sourceKeywords) || !Same(source.localKeywords, exact.localKeywords)
                || !HashEqual(source.pair.pixel.sha256, exact.pixel) || !HashEqual(source.pair.vertex.sha256, exact.vertex)
                || !HashEqual(source.parameterSHA256, exact.parameterHash))
                throw new InvalidDataException("Unverified source shader / pass / exact native-parameter-keyword association.");
            VerifyDXBC(source.pair.pixel.path, exact.pixel); VerifyDXBC(source.pair.vertex.path, exact.vertex);
            Verify(File.ReadAllBytes(Required(source.parameterPath)), exact.parameterHash, source.parameterPath);
        }

        static MaterialRecord VerifyMaterial(MaterialInput source, Program[] programs, Dictionary<string, byte[]> textures)
        {
            if (source == null) throw new InvalidDataException("Null source material.");
            Identity(source.identity); Required(source.name); Identity(source.shaderIdentity);
            if (source.floats == null || source.vectors == null || source.textures == null || source.sourceKeywords == null)
                throw new InvalidDataException("Incomplete source material properties: " + source.identity);
            RequireUnique(source.floats.Select(v => v?.name), "material scalar");
            RequireUnique(source.vectors.Select(v => v?.name), "material vector");
            RequireUnique(source.textures.Select(v => v?.name), "material texture binding");
            RequireUnique(source.sourceKeywords, "material source keyword");
            foreach (var scalar in source.floats) Finite(scalar.value, scalar.name);
            foreach (var vector in source.vectors)
            {
                Vec(vector.value);
                if (vector.sourceGammaValue != null && vector.sourceGammaValue.Length != 0) Vec(vector.sourceGammaValue);
            }
            foreach (var binding in source.textures)
            {
                if (binding.defaultWhite)
                {
                    if (!string.IsNullOrEmpty(binding.identity)) throw new InvalidDataException("Default white must not alias a source texture identity.");
                }
                else { Identity(binding.identity); if (!textures.ContainsKey(binding.identity)) throw new InvalidDataException("Missing original texture identity: " + binding.identity); }
            }
            var reasons = source.reasons ?? Array.Empty<string>();
            if (reasons.Any(string.IsNullOrWhiteSpace)) throw new InvalidDataException("Empty unsupported-material reason.");
            var record = new MaterialRecord { identity = source.identity, name = source.name, shader = source.shader,
                shaderIdentity = source.shaderIdentity, nativeEntry = source.nativeEntry, parameterEntry = source.parameterEntry,
                declaredSupported = source.supported, reasons = reasons };
            if (source.shader != SourceShader)
            {
                bool known = source.shader == "HGRP/LitEffect" && source.shaderIdentity == "CAB-2c811ef28608ab220ecdb5c4e0629d2d:6428594484694422749"
                    || source.shader == "HGRP/Effect/VFXRefract" && source.shaderIdentity == "CAB-2e04428f53aa90c5ba670338c86ab22b:7766268189260370413";
                if (!known || source.supported || reasons.Length == 0 || source.activeGates != null && source.activeGates.Length != 0)
                    throw new InvalidDataException("Unported LitEffect / VFXRefract must remain explicitly withheld with reasons.");
                return record;
            }
            var exact = ExactPrograms.SingleOrDefault(p => p.native == source.nativeEntry);
            if (source.shaderIdentity != SourceShaderIdentity || exact == null || source.parameterEntry != exact.parameter
                || !Same(source.sourceKeywords, exact.sourceKeywords)
                || !programs.Any(p => p.nativeEntry == exact.native && p.parameterEntry == exact.parameter))
                throw new InvalidDataException("Source material is not associated with its exact audited program.");
            var rules = Rules(exact.native);
            if (source.activeGates == null || source.activeGates.Length != rules.Count)
                throw new InvalidDataException("Complete source-consumed gate evidence is required for every VFX material.");
            RequireUnique(source.activeGates.Select(g => g?.name), "material gate");
            var rejected = new List<string>();
            foreach (var rule in rules)
            {
                var gate = source.activeGates.SingleOrDefault(g => g.name == rule.name);
                var scalar = source.floats.SingleOrDefault(v => v.name == rule.name);
                if (gate == null || scalar == null || gate.mode != rule.mode || gate.minimum != rule.minimum || gate.maximum != rule.maximum
                    || !IsFinite(gate.value) || !IsFinite(gate.minimum) || !IsFinite(gate.maximum) || gate.value != scalar.value)
                    throw new InvalidDataException("Gate metadata/value does not match its fixed allowlist and source scalar: " + rule.name);
                if (gate.value < rule.minimum || gate.value > rule.maximum) rejected.Add("Active unsupported source control: " + rule.name);
            }
            record.checkedGateCount = rules.Count;
            string[] slots = Slots(exact);
            if (!Same(source.textures.Select(t => t.name).ToArray(), slots))
                throw new InvalidDataException("Exact physical sample slots are incomplete or reordered.");
            record.sourceContractAccepted = rejected.Count == 0;
            if (source.supported && (reasons.Length != 0 || rejected.Count != 0))
                throw new InvalidDataException("A declared-supported material failed independent source-control validation: " + source.identity);
            if (!source.supported && reasons.Length == 0) throw new InvalidDataException("Withheld material requires an explicit reason.");
            if (rejected.Count != 0) record.reasons = reasons.Concat(rejected).Distinct().ToArray();
            return record;
        }

        static List<GateRule> Rules(int native)
        {
            var result = new List<GateRule>
            {
                new GateRule("_SurfaceType", 1), new GateRule("_UseNearCameraFade", 0), new GateRule("_SyncDisturbWithInkWash", 0),
                new GateRule("_OnlyShowAfterInkWash", 0), new GateRule("_PaintOnVFX", 0), new GateRule("_IsSceneEffect", 0),
                new GateRule("_EnableHoudiniVAT", 0), new GateRule("_SrcBlend", 1), new GateRule("_DstBlend", 10),
                new GateRule("_AlphaSrcBlend", 1), new GateRule("_AlphaDstBlend", 10), new GateRule("_ZWrite", 0),
                new GateRule("_StencilComp", 8), new GateRule("_StencilOp", 0), new GateRule("_BlendMode", 0, 1),
                new GateRule("_RenderTransparentAfterDOF", 0, 1), new GateRule("_ZTest", 1, 8), new GateRule("_CullMode", 0, 2)
            };
            if (native == 2179 || native == 2182 || native == 2186 || native == 2323)
            { result.Add(new GateRule("_UseScreenUV", 0)); result.Add(new GateRule("_UsePolarUV", 0, 1)); }
            if (native == 2296 || native == 2302 || native == 2323) result.Add(new GateRule("_SoftDistance", .000001f, 1000000));
            if (native == 2202) result.Add(new GateRule("_OffsetSwitchDir", 0, 2));
            return result;
        }

        static byte[] VerifyTexture(string root, TextureInput texture)
        {
            if (texture == null) throw new InvalidDataException("Null original texture.");
            Identity(texture.identity); Required(texture.name);
            string path = ContainedPath(root, texture.relativePath);
            byte[] raw = File.ReadAllBytes(path); Verify(raw, texture.sha256, texture.identity);
            if (texture.bytes <= 0 || raw.Length != texture.bytes || texture.width <= 0 || texture.height <= 0
                || texture.width > SystemInfo.maxTextureSize || texture.height > SystemInfo.maxTextureSize
                || texture.mipCount <= 0 || texture.mipCount > 1 + (int)Math.Floor(Math.Log(Math.Max(texture.width, texture.height), 2))
                || texture.mips == null || texture.mips.Length != texture.mipCount || !texture.headerExactObjectConsumption
                || !Enum.TryParse(texture.format, false, out TextureFormat format) || (int)format != texture.formatId
                || !AllowedFormat(format) || !SystemInfo.SupportsTextureFormat(format)
                || texture.filterMode < 0 || texture.filterMode > 2 || texture.anisoLevel < 0 || texture.anisoLevel > 16
                || !ValidWrap(texture.wrapModeU) || !ValidWrap(texture.wrapModeV) || !ValidWrap(texture.wrapModeW) || !IsFinite(texture.mipMapBias))
                throw new InvalidDataException("Original texture format/header/sampler contract is unsupported or incomplete: " + texture.identity);
            long offset = 0;
            for (int level = 0; level < texture.mipCount; level++)
            {
                var mip = texture.mips[level];
                int width = Math.Max(1, texture.width >> level), height = Math.Max(1, texture.height >> level);
                long bytes = MipBytes(format, width, height);
                if (mip == null || mip.level != level || mip.width != width || mip.height != height || mip.offset != offset
                    || mip.bytes != bytes || offset + bytes > raw.Length) throw new InvalidDataException("Authored mip dimensions/layout changed: " + texture.identity);
                Verify(raw.Skip((int)offset).Take(mip.bytes).ToArray(), mip.sha256, texture.identity + ":mip" + level);
                offset += bytes;
            }
            if (offset != raw.Length) throw new InvalidDataException("Original GPU mip chain contains trailing or missing bytes.");
            return raw;
        }

        static bool AllowedFormat(TextureFormat format)
        {
            return format == TextureFormat.BC7 || format == TextureFormat.RGBA32 || format == TextureFormat.BC4 || format == TextureFormat.BC5
                || format == TextureFormat.DXT1 || format == TextureFormat.DXT5 || format == TextureFormat.Alpha8 || format == TextureFormat.R8;
        }
        static long MipBytes(TextureFormat format, int width, int height)
        {
            if (format == TextureFormat.RGBA32) return (long)width * height * 4;
            if (format == TextureFormat.Alpha8 || format == TextureFormat.R8) return (long)width * height;
            return (long)((width + 3) / 4) * ((height + 3) / 4) * (format == TextureFormat.BC4 || format == TextureFormat.DXT1 ? 8 : 16);
        }
        static string[] Slots(ExactProgram program)
        {
            int samples = program.sourceKeywords.Count(k => k.StartsWith("_SAMPLE_TEX", StringComparison.Ordinal));
            var result = new List<string> { "_MainTex" };
            for (int i = 0; i < samples; i++) result.Add("_SampleTex" + i);
            if (program.native == 2202) result.Add("_OffsetTex");
            return result.ToArray();
        }
        static void VerifyDefaultContext(Context context)
        {
            if (context == null || context.globalMipBias != 0 || context.exposureReciprocal != 1 || context.vfxTime != 0
                || !VecEqual(context.lodFade, 1000, 0, 0, 0) || !VecEqual(context.instanceColorSubtract, 0, 0, 0, 0)
                || !VecEqual(context.timeControls, 0, 0, 0, 0))
                throw new InvalidDataException("Require explicitly labelled, uncaptured neutral preview defaults.");
        }
        static void VerifyDXBC(string path, string hash)
        {
            byte[] bytes = File.ReadAllBytes(Required(path)); Verify(bytes, hash, path);
            if (bytes.Length < 32 || bytes[0] != 'D' || bytes[1] != 'X' || bytes[2] != 'B' || bytes[3] != 'C')
                throw new InvalidDataException("Exact shader proof is not original DXBC.");
        }
        static string ContainedPath(string root, string relative)
        {
            Required(relative);
            if (Path.IsPathRooted(relative)) throw new InvalidDataException("Texture payload path must be source-root relative.");
            string full = Path.GetFullPath(Path.Combine(root, relative));
            if (!full.StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Original texture payload escaped its local source root.");
            return full;
        }
        static void RequireEmptyAssetPath(string path)
        { if (AssetDatabase.LoadMainAssetAtPath(path) != null) throw new InvalidDataException("Unexpected asset type at deterministic identity path: " + path); }
        static bool Reserved(string name) => name.StartsWith("_Effect", StringComparison.Ordinal) || name.EndsWith("UsesSourceCurve", StringComparison.Ordinal) || name.EndsWith("SourceGamma", StringComparison.Ordinal);
        static bool ValidWrap(int value) => Enum.IsDefined(typeof(TextureWrapMode), value);
        static bool Same(string[] a, string[] b) => a != null && b != null && a.SequenceEqual(b, StringComparer.Ordinal);
        static bool VecEqual(float[] values, params float[] expected) => values != null && values.SequenceEqual(expected);
        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static void Finite(float value, string label) { if (!IsFinite(value)) throw new InvalidDataException("Non-finite original scalar: " + label); }
        static string Required(string value) { if (string.IsNullOrWhiteSpace(value)) throw new InvalidDataException("Required source contract field is empty."); return value; }
        static void Identity(string identity)
        { if (identity == null || !Regex.IsMatch(identity, @"^CAB-[0-9a-f]{32}:-?[0-9]+$", RegexOptions.CultureInvariant)) throw new InvalidDataException("Require exact CAB:PathID source identity."); }
        static void RequireUnique(IEnumerable<string> values, string label)
        {
            var found = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in values) if (string.IsNullOrWhiteSpace(value) || !found.Add(value)) throw new InvalidDataException("Missing or duplicate " + label + ".");
        }
        static string IdentityFile(string identity) => Sha(System.Text.Encoding.UTF8.GetBytes(identity)).Substring(0, 24).ToLowerInvariant();
        static Vector4 Vec(float[] value)
        {
            if (value == null || value.Length != 4 || value.Any(v => !IsFinite(v))) throw new InvalidDataException("Require four finite original components.");
            return new Vector4(value[0], value[1], value[2], value[3]);
        }
        static string Sha(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
        static bool HashEqual(string a, string b) => !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        static void Verify(byte[] bytes, string expected, string label)
        { if (!HashEqual(Sha(bytes), expected)) throw new InvalidDataException("Original Endministrator proof integrity mismatch: " + label); }
        static void Local(string path)
        { if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/EndfieldLocal/", StringComparison.Ordinal) || path.Contains("..") || path.Contains('\\')) throw new InvalidDataException("Original game assets must remain beneath local ignored Assets/EndfieldLocal."); }
        static void Folder(string path)
        { if (!AssetDatabase.IsValidFolder(path)) { int slash = path.LastIndexOf('/'); Folder(path.Substring(0, slash)); AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1)); } }

        // Original same-build DXBC and serialized parameter blobs; no captured
        // Seraph runtime hashes, event selection or global context are reused.
        static readonly ExactProgram[] ExactPrograms =
        {
            new ExactProgram(2149,698,"F8849E812223C15F5099686A703E37929432A9C621DCB89538FEC81FE3E7271E","0BC5F2D341EF5019247EFCE481BDB94DA87BB65DA736E204A1D41016A33A4F7A","484FC4C5834F60BD381FEF04B10C0557427A3CADF8A84411B5C69D13605BA5DB",Array.Empty<string>()),
            new ExactProgram(2152,701,"DCD5F21B48FA278AF58E8C785346B475865C2EA8045422E16E4B6AD7D4E0BDB3","9B2B010B2446DCCB17F0261338645BAF6990D332CA37278C4D9E6CDE5E3CE406","72533714874E02E0369712010CBC4D2FEEB5EDC620FA4E5F247563076F1EBB59",new[]{"_SAMPLE_TEX0"},"_ENDFIELD_EFFECT_SAMPLE0"),
            new ExactProgram(2155,704,"7E0C3A0F1A07BF43FB91B76685A6660F722C5B603BCFFADBBC5412562D6FD4C4","B81A1960A1C1A11834BD182352DCE7328A06664CD329720AA64ED080CC78D023","F951497DDD306134F79FDBE9A69F1712CD75BE846C484B5F7A3703E88F10A7BE",new[]{"_SAMPLE_TEX0","_SAMPLE_TEX1"},"_ENDFIELD_EFFECT_SAMPLE01"),
            new ExactProgram(2162,711,"BA7425887EE82409CFF4B34F4D206EA6B62FFBA604B6E64E038635CC823BB06E","F7700C0AC4E910B18BBC7E02204190D67620B058477F7865E0E796EDBB768A61","579FE45F5B8644F3D9919AF9BABADC53CDE565517BAB8BBD3E4A81ACD11EC676",new[]{"_SAMPLE_TEX0","_SAMPLE_TEX1","_SAMPLE_TEX2","_SAMPLE_TEX3"},"_ENDFIELD_EFFECT_SAMPLE0123"),
            new ExactProgram(2167,716,"1EABBA4EEF5B3D037949A1844EA7D957B72633CBE38DB9D4DACC87A0C245F66F","9E87B36B0585AC18A6B5F8B2E64172752D0E38367072722FA2847576E2098E67","FFC861FD038ACF74643D3DBFC92A605BE1C55AD49087383802B40623C6680FD4",new[]{"_USE_FRESNEL"},"_ENDFIELD_EFFECT_FRESNEL"),
            new ExactProgram(2179,728,"AF5A351779BC42826664B93BDFBC852300B4B1500FE5900D7E96C09F8C8DEF26","64DCAA7DDB9CA0E86CDD57C33A98F0B74CF6BA5F9C19B281E3EF6EF981EE78BC","2C361CEDFE68B020791DB1BE728D6EF2F6321D1D452836EA5D6AEEB12E442C85",new[]{"_SAMPLE_TEX0","_USE_POLARUV","_USE_SCREENUV"},"_ENDFIELD_EFFECT_POLAR0"),
            new ExactProgram(2182,731,"CF5C6EFD8E43AC6D8803CF1CAB4D298C72D5E1C904E1522BC67A6B4672B63B59","EE0936F2572111F5B48FD1254BD5972A18A048465B9AF01CE8545EDFD994A928","6777618EC001CAB4364497F66BE0FB67D68686E2DAD6EF7A9EDBA5FCC11893A5",new[]{"_SAMPLE_TEX0","_SAMPLE_TEX1","_USE_POLARUV","_USE_SCREENUV"},"_ENDFIELD_EFFECT_POLAR01"),
            new ExactProgram(2186,735,"D2EA43C2DC66783B67AE57EDC07279F89BD6F4C94366ED4FA2C0580F18A3F8E7","7C12A4C21024FF0A30118F2BF52EB4FBD6CF8AD38D7FE0BA4546301F495D28AD","D6F9BFCF2A2DD2464375B031650D2B04F7F1D90D55456C58FFD9123B5B933007",new[]{"_SAMPLE_TEX0","_SAMPLE_TEX1","_SAMPLE_TEX2","_SAMPLE_TEX3","_USE_POLARUV","_USE_SCREENUV"},"_ENDFIELD_EFFECT_POLAR0123"),
            new ExactProgram(2202,751,"8232E80DDDD70B528E7D7806E991DF0F445087EEE4ABAF846F0C330AFF7829A3","465DBB79CC1F7979BA925EAEA599516EE12FEF40B0D3B4EED6ED738279ED8E58","3A7C8BF51216E72BCCAF67104DE88E960B4A7656F35893911215960219DF6C42",new[]{"_SAMPLE_TEX0","_SAMPLE_TEX1","_SAMPLE_TEX2","_USE_VERTOFFSET"},"_ENDFIELD_EFFECT_SAMPLE012","_ENDFIELD_EFFECT_VERTEX_OFFSET"),
            new ExactProgram(2296,832,"FEF95AFF6F03E0A1B179C2C13CD72196549A6B96F4605F34507F8D3DA04F80C3","38B5F354863FB9935D87592FF8B0552729128A3D5027D2A4A5BFD2F81D9188BC","2F8CE634D6F7F1886C409F3D75CFB9F168F39D223485C83F9A341B01DB3DF016",new[]{"_USE_SOFTBLEND"},"_ENDFIELD_EFFECT_SOFT"),
            new ExactProgram(2302,838,"6E76D631B32EDE3C2FB6CC47E75CEAE8CBCD77B372235053E43B4EE055F01158","2614187E1847D40E984B65D1AF8DBE963E4CBD57819A356D2811C43A49510F9B","309450333426E88825A6AFD5570400D791648DE828B963FF8F8C4A085908E595",new[]{"_SAMPLE_TEX0","_SAMPLE_TEX1","_USE_SOFTBLEND"},"_ENDFIELD_EFFECT_SAMPLE01","_ENDFIELD_EFFECT_SOFT"),
            new ExactProgram(2323,859,"A1DD9BD259A6C7123B84E8EE5072C19218CD1063107560E7D8E98031D4D5EBA7","EBACB5749A173A97373F4FF39E62FB14575A19661320075C82073D7C1633C342","CFF6404FFA40EA846454202616BB245200924740BAF9BFA0D379200EF8901257",new[]{"_SAMPLE_TEX0","_USE_POLARUV","_USE_SCREENUV","_USE_SOFTBLEND"},"_ENDFIELD_EFFECT_POLAR0","_ENDFIELD_EFFECT_SOFT")
        };
    }
}
