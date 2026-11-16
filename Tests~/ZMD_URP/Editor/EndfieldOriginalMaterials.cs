using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    // Local, decoded game assets are deliberately confined to the ignored project.
    // This importer records every source field, including fields without a consumer.
    public static class EndfieldOriginalMaterials
    {
        const string DefaultRoot = "Assets/EndfieldLocal/Original";
        static string Root = DefaultRoot;
        static string Textures => Root + "/Textures";
        static MaterialDocument inputs;
        static ResourceDocument settings;
        static ImportAudit audit;
        static string output;
        public static bool Enabled => !File.Exists("ProjectSettings/EndfieldSourceMode.txt")
            || File.ReadAllText("ProjectSettings/EndfieldSourceMode.txt").Trim() != "Legacy";

        [Serializable] public class FloatInput { public string name; public float value; }
        [Serializable] public class ColorInput { public string name; public Color value; }
        [Serializable] public class TextureInput { public string name, textureName; public Vector2 scale, offset; }
        [Serializable] public class MaterialInput
        {
            public string name, shader;
            public string[] keywords;
            public FloatInput[] floats;
            public ColorInput[] colors;
            public TextureInput[] textures;
        }
        [Serializable] public class MaterialDocument { public string schema, sourceBuild; public MaterialInput[] materials; }
        [Serializable] public class TagInput { public string name, value; }
        [Serializable] public class MaterialSettings
        {
            public string name;
            public int renderQueue;
            public bool enableInstancing, doubleSidedGI;
            public TagInput[] tags;
            public string[] disabledPasses;
        }
        [Serializable] public class TextureSettings
        {
            public string name, sourceFormat;
            public int width, height, sourceColorSpace, filterMode, anisoLevel;
            public int wrapModeU, wrapModeV, wrapModeW, sourceMipCount;
            public bool sRGB, mipmapEnabled, exportedPngExists;
            public float mipMapBias;
        }
        [Serializable] public class ResourceDocument
        {
            public string schema, sourceBuild;
            public TextureSettings[] textures;
            public MaterialSettings[] materials;
        }
        [Serializable] public class FieldAudit
        {
            public string kind, source, target, state, note;
        }
        [Serializable] public class MaterialAudit
        {
            public string name, status, targetAsset;
            public MaterialInput original;
            public List<FieldAudit> fields = new List<FieldAudit>();
            public List<string> notes = new List<string>();
        }
        [Serializable] public class TextureAudit
        {
            public string name, asset, status, note;
            public TextureSettings original;
            public bool sRGB, mipmapEnabled;
            public int width, height, mipCount, filterMode, anisoLevel, wrapModeU, wrapModeV, wrapModeW;
            public float mipMapBias;
        }
        [Serializable] public class ImportAudit
        {
            public string schema = "endfield-original-material-import-audit-v1";
            public string sourceBuild, meshSource, textureRepresentation;
            public ResourceDocument resourceSettings;
            public List<MaterialAudit> materials = new List<MaterialAudit>();
            public List<TextureAudit> textures = new List<TextureAudit>();
            public List<string> unmatchedRequests = new List<string>();
            public List<string> limitations = new List<string>();
        }

        public static void BeginImport(string resultsDirectory)
            => BeginImport(resultsDirectory, DefaultRoot);

        // Each actor owns its original sidecars and native texture assets.
        // Existing Endministrator calls retain their original default directory.
        public static void BeginImport(string resultsDirectory, string sourceRoot)
        {
            sourceRoot = sourceRoot.Replace('\\', '/').TrimEnd('/');
            if (!sourceRoot.StartsWith("Assets/EndfieldLocal/", StringComparison.Ordinal)
                || sourceRoot.Split('/').Any(p => p == ".." || p == "."))
                throw new ArgumentException("Original character sources must stay below Assets/EndfieldLocal.", nameof(sourceRoot));
            Root = sourceRoot;
            output = resultsDirectory;
            EndfieldOriginalTexturePayloads.Reset(Root);
            inputs = Enabled ? Read<MaterialDocument>(Root + "/unity_material_inputs.json") : null;
            settings = Enabled ? Read<ResourceDocument>(Root + "/unity_resource_settings.json") : null;
            audit = new ImportAudit
            {
                sourceBuild = inputs != null ? inputs.sourceBuild : "unavailable",
                meshSource = "Actor-local source directory: " + Root + "; provenance: "
                    + (File.Exists(Root + "/model-provenance.json") ? File.ReadAllText(Root + "/model-provenance.json") : "unrecorded")
                    + "; geometry, animation and rendering require their separate verification reports.",
                textureRepresentation = EndfieldOriginalTexturePayloads.Available
                    ? "Original GPU texture blocks and complete authored mip chains; native Texture2D assets verified by payload and per-mip SHA256. PNGs are inspection copies."
                    : "Decoded source PNGs, uncompressed Unity import. Original BC encoding and original authored mip-chain pixels are not preserved.",
                resourceSettings = settings
            };
            audit.limitations.Add("A successful import is a data-provenance result, not a declaration of complete shader parity.");
            audit.limitations.Add("Per-character runtime CharacterParams, feature buffers, screen-space overlay identity/depth and game lighting are not recovered by material sidecars.");
            audit.limitations.Add("Only exact material names match. In particular, M_eyeshadow_common_01 is not silently aliased to M_eyeshadow_common_03.");
            if (inputs == null) audit.limitations.Add("Original material inputs are absent; the legacy community conversion remains a visibly recorded fallback.");
            if (settings == null) audit.limitations.Add("Original resource settings are absent; no claim of original sampler/render-state import can be made.");
            foreach (var source in inputs?.materials ?? Array.Empty<MaterialInput>())
            {
                var entry = new MaterialAudit { name = source.name, status = "not-instantiated", original = source };
                foreach (var value in source.floats ?? Array.Empty<FloatInput>()) Add(entry, "float", value.name, null, "unmapped", "Not instantiated; original value retained in this audit.");
                foreach (var value in source.colors ?? Array.Empty<ColorInput>()) Add(entry, "color", value.name, null, "unmapped", "Not instantiated; original value retained in this audit.");
                foreach (var value in source.textures ?? Array.Empty<TextureInput>()) Add(entry, "texture", value.name, null, "unmapped", "Not instantiated; original texture name and ST retained in this audit.");
                foreach (string keyword in source.keywords ?? Array.Empty<string>()) Add(entry, "keyword", keyword, null, "unmapped", "Not instantiated.");
                audit.materials.Add(entry);
            }
            FlushAudit();
        }

        public static void ImportTextures()
        {
            EnsureLoaded();
            audit.textures.Clear();
            EndfieldOriginalTexturePayloads.Import(settings?.textures??Array.Empty<TextureSettings>(),output);
            foreach (var source in settings?.textures ?? Array.Empty<TextureSettings>())
            {
                var native=EndfieldOriginalTexturePayloads.Load(source.name);
                if(native!=null)
                {
                    audit.textures.Add(new TextureAudit{name=source.name,asset=AssetDatabase.GetAssetPath(native),original=source,
                        status="imported-original-gpu-payload",sRGB=source.sRGB,mipmapEnabled=native.mipmapCount>1,
                        width=native.width,height=native.height,mipCount=native.mipmapCount,filterMode=(int)native.filterMode,
                        anisoLevel=native.anisoLevel,mipMapBias=native.mipMapBias,wrapModeU=(int)native.wrapModeU,
                        wrapModeV=(int)native.wrapModeV,wrapModeW=(int)native.wrapModeW,
                        note="Original compressed blocks and every authored mip preserved; see original-texture-payload-import.json for SHA256 verification."});
                    continue;
                }
                string path = Textures + "/" + source.name + ".png";
                var item = new TextureAudit { name = source.name, asset = path, original = source };
                audit.textures.Add(item);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    item.status = "missing";
                    item.note = source.exportedPngExists ? "Sidecar expects an exported PNG, but no TextureImporter exists." : "Original exporter did not produce this PNG; no substitute was guessed.";
                    continue;
                }
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = source.sRGB;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.crunchedCompression = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(source.width, source.height)), 32, 16384);
                importer.mipmapEnabled = source.mipmapEnabled;
                importer.filterMode = (FilterMode)source.filterMode;
                importer.anisoLevel = source.anisoLevel;
                importer.mipMapBias = source.mipMapBias;
                importer.wrapModeU = (TextureWrapMode)source.wrapModeU;
                importer.wrapModeV = (TextureWrapMode)source.wrapModeV;
                importer.wrapModeW = (TextureWrapMode)source.wrapModeW;
                importer.SaveAndReimport();
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                item.status = texture != null ? "imported" : "failed";
                item.sRGB = importer.sRGBTexture;
                item.mipmapEnabled = importer.mipmapEnabled;
                item.filterMode = (int)importer.filterMode;
                item.anisoLevel = importer.anisoLevel;
                item.mipMapBias = importer.mipMapBias;
                item.wrapModeU = (int)importer.wrapModeU;
                item.wrapModeV = (int)importer.wrapModeV;
                item.wrapModeW = (int)importer.wrapModeW;
                if (texture != null) { item.width = texture.width; item.height = texture.height; item.mipCount = texture.mipmapCount; }
                item.note = source.mipmapEnabled ? "Sampler/color-space settings copied; Unity regenerates mip pixels from the decoded PNG." : "Sampler/color-space settings copied; no mips requested by the source.";
                if (texture != null && (texture.width != source.width || texture.height != source.height))
                    item.note += " WARNING: imported dimensions differ from the source sidecar.";
            }
            FlushAudit();
        }

        public static bool Apply(Material target, string originalName, string resultsDirectory)
        {
            if (audit == null) BeginImport(resultsDirectory);
            var source = Find(originalName);
            if (source == null)
            {
                if (!audit.unmatchedRequests.Contains(originalName)) audit.unmatchedRequests.Add(originalName);
                FlushAudit();
                return false;
            }
            var report = audit.materials.First(x => x.name == source.name);
            report.fields.Clear(); report.notes.Clear();
            report.status = "instantiated-original-inputs";
            report.targetAsset = AssetDatabase.GetAssetPath(target);
            Reset(target);
            int type = Family(source);
            Set(target, "_MaterialType", type);
            bool hair = type == 3, eye = type == 4, cloth = type == 1;
            bool unsupportedVfx = source.shader.IndexOf("VFX", StringComparison.OrdinalIgnoreCase) >= 0;
            if (type == 5)
            {
                report.status = unsupportedVfx ? "unsupported-vfx-disabled-renderer" : "overlay-inputs-retained-disabled-renderer";
                report.notes.Add("This helper/VFX renderer is disabled by PreviewBuilder until its original depth/sorting/composition contract is implemented.");
            }

            foreach (var value in source.floats ?? Array.Empty<FloatInput>())
            {
                string destination = FloatDestination(value.name, type);
                if (destination == null || !Has(target, destination, ShaderPropertyType.Float, ShaderPropertyType.Range, ShaderPropertyType.Int))
                { Add(report, "float", value.name, destination, "unmapped", "No implemented source-backed consumer; raw value retained."); continue; }
                float converted = value.value;
                string note = "Original scalar copied.";
                string state = "mapped";
                if (value.name == "_Smoothness")
                { converted = 1f - converted; note = "Unpacked roughness = 1 - source smoothness; packed P alpha has its own scale contract."; }
                if (value.name == "_UseShadowLutTex" || value.name == "_UseDiffRampMap" || value.name == "_UseSpecRampMap" || value.name == "_UseMetallicGlossMap" || value.name == "_AlphaClip" || value.name == "_EnableAlphaTest" || value.name == "_UseEmission" || value.name == "_UseMatcap" || value.name == "_EyeHighLight" || value.name == "_StrokeOn" || value.name == "_SpecularLine" || value.name == "_DrawUnderBrow")
                    note = "Original scalar retained; effective enable is reconciled with the authoritative shader keyword below.";
                if (value.name == "_FaceHighlightMap")
                    note = "Native RGB highlight sample uses the complete XY vector; radiance/palette frame remain documented URP adapters.";
                if (value.name == "_ParallaxScale" && !eye)
                { Add(report, "float", value.name, null, "unmapped", "Non-eye parallax is not mapped onto the unrelated iris parallax control."); continue; }
                target.SetFloat(destination, converted);
                Add(report, "float", value.name, destination, state, note);
            }
            foreach (var value in source.colors ?? Array.Empty<ColorInput>())
            {
                string destination = ColorDestination(value.name, type);
                if (destination == null || !Has(target, destination, ShaderPropertyType.Color, ShaderPropertyType.Vector))
                { Add(report, "color", value.name, destination, "unmapped", "No implemented source-backed consumer; raw RGBA retained."); continue; }
                Color converted = value.value;
                string note = "Original RGBA copied, including HDR values and alpha.";
                int propertyIndex = target.shader.FindPropertyIndex(destination);
                if (QualitySettings.activeColorSpace == ColorSpace.Linear
                    && CapturedLinearColorContract(source.shader, value.name)
                    && target.shader.GetPropertyType(propertyIndex) == ShaderPropertyType.Color
                    && (target.shader.GetPropertyFlags(propertyIndex) & ShaderPropertyFlags.HDR) != 0)
                {
                    // Source sidecars omit ShaderLab property flags. Limit this
                    // conversion to source shader/field pairs verified by the
                    // captured native CB and real-D3D11 saved-material probe.
                    // Target HDR Color uploads raw RGB; ordinary source Color
                    // was linearized by the original material transport.
                    converted = converted.linear;
                    note = "Captured source-color transport contract: source RGBA RGB converted to linear once for the target HDR Color; alpha preserved. Limited to this audited source shader/field pair; source property flags are not present in the sidecar. See ColorTransportAudit.md.";
                }
                target.SetColor(destination, converted);
                Add(report, "color", value.name, destination, "mapped", note);
            }
            foreach (var value in source.textures ?? Array.Empty<TextureInput>())
            {
                string destination = TextureDestination(value.name, type);
                if (destination == null || !Has(target, destination, ShaderPropertyType.Texture))
                { Add(report, "texture", value.name, destination, "unmapped", string.IsNullOrEmpty(value.textureName) ? "Empty original slot; no consumer implemented." : "No implemented source-backed consumer; original texture and ST retained."); continue; }
                // Hair's source _BumpMap is empty; HN is a split diffuse/spec normal resource.
                // Do not let an empty generic slot erase it due to sidecar ordering.
                if (hair && value.name == "_BumpMap")
                { Add(report, "texture", value.name, null, "unmapped", "Native Hair consumes _SplitNormalMap rather than this generic slot."); continue; }
                Texture texture = LoadTexture(value.textureName);
                target.SetTexture(destination, texture);
                target.SetTextureScale(destination, value.scale);
                target.SetTextureOffset(destination, value.offset);
                bool missing = !string.IsNullOrEmpty(value.textureName) && texture == null;
                string state = missing ? "missing" : "mapped";
                Add(report, "texture", value.name, destination, state, missing ? "Original texture missing; slot cleared, without a community fallback." : string.IsNullOrEmpty(value.textureName) ? "Empty original slot explicitly cleared." : "Original texture and ST copied; native payload asset is preferred when its manifest is present.");
            }

            bool packed = Keyword(source, "_METALLICSPECGLOSSMAP") && target.GetTexture("_PackedMap") != null;
            Set(target, "_UsePackedMap", packed ? 1 : 0);
            if (packed)
            {
                Set(target, "_Metallic", 1); Set(target, "_Roughness", 1);
                report.notes.Add("Packed P.R and P.A are authoritative. _Metallic/_Roughness are set to unit scales; raw material constants are not multiplied into them.");
            }
            Set(target, "_Reflectivity", Float(source, "_Specular", .5f));
            Set(target, "_SpecularStrength", 1);
            Set(target, "_NativeAlphaPremultiply", Float(source, "_AlphaPremultiply", 0));
            Set(target, "_UseDiffRamp", Keyword(source, "_DIFF_RAMP_ON") && target.GetTexture("_DiffRampMap") != null ? 1 : 0);
            Set(target, "_UseSpecRamp", Keyword(source, "_SPEC_RAMP_ON") && target.GetTexture("_SpecRampMap") != null ? 1 : 0);
            Set(target, "_SilkStockings", cloth && Keyword(source, "_SILK_STOCKINGS") ? 1 : 0);
            SetKeyword(target, "_SILK_STOCKINGS", cloth && Keyword(source, "_SILK_STOCKINGS"));
            if (cloth && Keyword(source, "_SILK_STOCKINGS"))
                report.notes.Add("Silk uses exact native696/parameter134 material tint, opacity and two-axis main-light NDF, not the ordinary cloth lobe alone. Captured showroom dry branch is implemented; original weather-byte/rain-streak/snow producers are not supplied by this material importer.");
            Set(target, "_SpecRampStrength", 1);
            Set(target, "_AlphaClip", Keyword(source, "_ALPHATEST_ON") ? 1 : 0);
            Set(target, "_Surface", Keyword(source, "_ALPHABLEND_ON") || Float(source, "_SurfaceType", 0) > .5f ? 1 : 0);
            if (!Keyword(source, "_NORMALMAP") || target.GetTexture("_BumpMap") == null) Set(target, "_BumpScale", 0);
            Set(target, "_SkinLutStrength", Keyword(source, "_SHADOW_LUT_TEX") && target.GetTexture("_SkinShadowLUT") != null ? 1 : 0);
            Set(target, "_EmissionStrength", Keyword(source, "_EMISSION") ? Float(source, "_EmissionBrightness", 1) : 0);
            Set(target, "_OutlineMaskEnable", Keyword(source, "_OUTLINE_MASK") && target.GetTexture("_OutlineMask") != null ? 1 : 0);
            if (cloth)
            {
                Set(target, "_ClothRsStrength", 1);
                report.notes.Add("Cloth uses the source-backed native specular/RS path.");
            }
            if (type == 2)
            {
                Set(target, "_FaceLipStrength", Keyword(source, "_HIGHLIGHT_MAP") ? Float(source, "_FaceHighlightMap", 0) : 0);
                report.notes.Add("Native wrapped SDF/CMM, skin rim-albedo, RGB highlight and emotion inputs mapped. Runtime palette frames and CharacterParams are published separately.");
            }
            if (type == 0 || type == 2)
            {
                Set(target, "_UseEmotionMap", Keyword(source, "_EMOTION_MAP") ? 1 : 0);
                Set(target, "_UseNativeHighlight", Keyword(source, "_HIGHLIGHT_MAP") ? 1 : 0);
                SetKeyword(target, "_EMOTION_MAP", Keyword(source, "_EMOTION_MAP"));
                SetKeyword(target, "_HIGHLIGHT_MAP", Keyword(source, "_HIGHLIGHT_MAP"));
                report.notes.Add("Native skin NDF, .04 reflectivity/CMM.G and .96 diffuse selected. Original roughness may be zero; generic GGX, extra variance filtering and generic environment reflection are bypassed.");
            }
            if (hair)
            {
                Set(target, "_UseBumpMap", Keyword(source, "_NORMALMAP") ? Float(source, "_UseBumpMap", 1) : 0);
                Set(target, "_UseSpecBumpMap", Keyword(source, "_SPECULAR_NORMALMAP") ? Float(source, "_UseSpecBumpMap", 1) : 0);
                Set(target, "_StrokeOn", Keyword(source, "_STROKE_ON") ? Float(source, "_StrokeOn", 1) : 0);
                Set(target, "_SpecularLine", Keyword(source, "_SPECULAR_LINE") ? Float(source, "_SpecularLine", 1) : 0);
                Set(target, "_HairDrawUnderBrow", Keyword(source, "_DRAW_UNDER_BROW") ? 1 : 0);
                SetKeyword(target, "_STROKE_ON", Keyword(source, "_STROKE_ON"));
                SetKeyword(target, "_SPECULAR_LINE", Keyword(source, "_SPECULAR_LINE"));
                report.notes.Add("Native split HN, RS, line and stroke inputs selected. Texture presence never turns on the absent _STROKE_ON keyword.");
                report.notes.Add("Original _DRAW_UNDER_BROW controls the native HairBrow mask discard in receiver/pre-depth passes only; complete original stencil scheduling remains a renderer adapter boundary.");
            }
            if (eye)
            {
                // Eye and Brow share the source shader. Known native iris
                // variants carry these source features; the material's name
                // is not a rendering contract (Seraph calls it eye_01).
                bool iris = Keyword(source, "_EYE_HIGHLIGHT") || Keyword(source, "_MATCAP_ON");
                Set(target, "_EyeNative", iris ? 1 : 0);
                Set(target, "_EyeMatcapStrength", Keyword(source, "_MATCAP_ON") ? Float(source, "_UseMatcap", 1) : 0);
                Set(target, "_EyeHighlightStrength", Keyword(source, "_EYE_HIGHLIGHT") ? Float(source, "_EyeHighLight", 1) : 0);
                Set(target, "_EyeScatteringStrength", iris ? 1 : 0);
                if (!iris) { Set(target, "_EyeParallax", 0); report.notes.Add("Brow remains Eye-family but does not enable native iris geometry, parallax, MatCap or highlight."); }
                else report.notes.Add("Native iris geometry is selected by the original Eye highlight/MatCap variant keywords, independently of the material asset name.");
            }
            foreach (string keyword in source.keywords ?? Array.Empty<string>())
            {
                string consumer = KeywordDestination(keyword, type);
                Add(report, "keyword", keyword, consumer, consumer == null ? "unmapped" : keyword == "_HIGHLIGHT_MAP" || keyword == "_DRAW_UNDER_BROW" ? "partial" : "mapped", consumer == null ? "Original feature/keyword has no implemented consumer." : keyword == "_DRAW_UNDER_BROW" ? "Original HairBrow mask discard is consumed by receiver/pre-depth passes; full original stencil scheduling is not restored." : "Keyword controls effective enable; it is not inferred from texture presence.");
            }
            ApplyRenderState(target, originalName);
            EditorUtility.SetDirty(target);
            FlushAudit();
            return true;
        }

        public static void ApplyRenderState(Material target, string originalName)
        {
            EnsureLoaded();
            var source = settings?.materials?.FirstOrDefault(x => x.name == originalName);
            if (source == null) return;
            var input = Find(originalName);
            // Validate computes conventional URP defaults; source Hairt writes
            // depth despite being transparent, so restore the real values last.
            foreach (string property in new[] { "_SrcBlend", "_DstBlend", "_AlphaSrcBlend", "_AlphaDstBlend", "_ZWrite" })
            {
                var value = input?.floats?.FirstOrDefault(x => x.name == property);
                if (value != null) Set(target, property, value.value);
            }
            if (target.shader.name == "HoShader/Endfield/URP/Character")
            {
                Set(target, "_RenderStateMode", 1);
                // The Hair + ALPHABLEND variant has its own transparent-depth
                // contract. Endministrator and Seraph both author numeric Less
                // (2); this selection belongs to the source family/keyword,
                // never an actor name. Opaque Forward's source Equal still
                // requires a complete matching pre-depth stage, so retain the
                // declared LessEqual adapter for those variants.
                bool hairTransparent = input != null && input.shader == "HGRP/CharacterNPR_Hair"
                    && Keyword(input, "_ALPHABLEND_ON") && Float(input, "_SurfaceType", 0) > .5f;
                Set(target, "_ZTest", hairTransparent ? Float(input, "_ZTest", 2) : 4);
            }
            target.renderQueue = source.renderQueue;
            target.enableInstancing = source.enableInstancing;
            target.doubleSidedGI = source.doubleSidedGI;
            foreach (var tag in source.tags ?? Array.Empty<TagInput>()) target.SetOverrideTag(tag.name, tag.value);
            // Validate may disable conventional transparent Shadow/Depth passes.
            // Reconstruct this shader's enabled set before replaying source
            // disabledPasses, rather than only adding more disabled entries.
            for(int passIndex=0;passIndex<target.passCount;passIndex++)
            {
                string passName=target.GetPassName(passIndex);
                if(!string.IsNullOrEmpty(passName))target.SetShaderPassEnabled(passName,true);
            }
            foreach (string pass in source.disabledPasses ?? Array.Empty<string>())
                target.SetShaderPassEnabled(PassName(target, pass), false);
            // Reference materials have their own pass set; they must not rewrite
            // the primary package import's coverage accounting.
            if (target.shader.name != "HoShader/Endfield/URP/Character") return;
            var report = audit.materials.FirstOrDefault(x => x.name == originalName);
            if (report == null) return;
            report.fields.RemoveAll(x => x.kind == "render-state");
            bool sourceAlpha = new[] { "_AlphaSrcBlend", "_AlphaDstBlend" }.All(name => input?.floats?.Any(x => x.name == name) == true);
            Add(report, "render-state", "_AlphaSrcBlend/_AlphaDstBlend", "_AlphaSrcBlend/_AlphaDstBlend", sourceAlpha ? "mapped" : "not-provided",
                sourceAlpha ? "Independent original alpha blending; RGB source-alpha must not square the output alpha."
                : "This helper material supplies no source alpha-blend pair. Local defaults remain; no original-state mapping is claimed.");
            var sourceDepth = input?.floats?.FirstOrDefault(x => x.name == "_ZTest");
            bool sameDepth = sourceDepth != null && target.GetFloat("_ZTest") == sourceDepth.value;
            Add(report, "render-state", "_ZTest", "_ZTest", sourceDepth == null ? "not-provided" : sameDepth ? "mapped" : "partial",
                sourceDepth == null ? "No source depth-test property is supplied by this helper; the local LessEqual adapter is not an original-state observation."
                : sameDepth ? "Source numeric depth test matches this local adapter; this does not establish live target/depth-state parity."
                : "Source opaque pre-depth stage is absent. Preserve the existing local LessEqual(4) adapter; source Equal-style state is not blindly applied.");
            Add(report, "render-state", "source-state-lifetime", "_RenderStateMode", "mapped", "Explicit mode preserves imported blend/depth/pass/queue state across ordinary inspector validation; deliberate surface synchronization opts back into presets.");
            Add(report, "render-state", "renderQueue", "renderQueue", "mapped", "Exact original queue restored after Validate.");
            Add(report, "render-state", "enableInstancing", "enableInstancing", "mapped", "Original instancing flag copied.");
            Add(report, "render-state", "doubleSidedGI", "doubleSidedGI", "mapped", "Original GI flag copied; it is not inferred from cull mode.");
            Add(report, "render-state", "pass-enable-set", "shader passes", "mapped", "Current shader passes reset enabled before replaying original disabledPasses; conventional transparent Validate defaults cannot suppress an originally enabled ShadowCaster.");
            foreach (var tag in source.tags ?? Array.Empty<TagInput>())
                Add(report, "render-state", "tag:" + tag.name, tag.name, "mapped", "Original tag value: " + tag.value);
            foreach (string pass in source.disabledPasses ?? Array.Empty<string>())
            {
                string destination = PassName(target, pass);
                bool exists = target.FindPass(destination) >= 0;
                Add(report, "render-state", "disabledPass:" + pass, destination, exists ? "mapped" : "unmapped", exists ? "Original disabled pass restored after Validate." : "No identically scoped package pass exists; this disabled-pass record alone does not recreate the original render graph.");
            }
            FlushAudit();
        }

        // The reference harness must start clean too: do not back-convert our
        // already transformed controls into original HGRP properties.
        public static bool ApplyToReference(Material target, string originalName)
        {
            EnsureLoaded();
            var source = Find(originalName);
            if (source == null || target == null) return false;
            Reset(target);
            foreach (var value in source.floats ?? Array.Empty<FloatInput>())
                if (Has(target, value.name, ShaderPropertyType.Float, ShaderPropertyType.Range, ShaderPropertyType.Int)) target.SetFloat(value.name, value.value);
            foreach (var value in source.colors ?? Array.Empty<ColorInput>())
                if (Has(target, value.name, ShaderPropertyType.Color, ShaderPropertyType.Vector)) target.SetColor(value.name, value.value);
            foreach (var value in source.textures ?? Array.Empty<TextureInput>())
                if (Has(target, value.name, ShaderPropertyType.Texture))
                {
                    target.SetTexture(value.name, LoadTexture(value.textureName));
                    target.SetTextureScale(value.name, value.scale); target.SetTextureOffset(value.name, value.offset);
                }
            target.shaderKeywords = source.keywords ?? Array.Empty<string>();
            ApplyRenderState(target, originalName);
            return true;
        }

        static string FloatDestination(string name, int type)
        {
            switch (name)
            {
                case "_BaseColor": return null;
                case "_Specular": return "_Reflectivity";
                case "_Smoothness": return "_Roughness";
                case "_UseMetallicGlossMap": return "_UsePackedMap";
                case "_UseDiffRampMap": return "_UseDiffRamp";
                case "_UseSpecRampMap": return "_UseSpecRamp";
                case "_UseShadowLutTex": return "_SkinLutStrength";
                case "_SurfaceType": return "_Surface";
                case "_AlphaClipThreshold": return "_Cutoff";
                case "_EnableAlphaTest": return "_AlphaClip";
                case "_EnableOutline": return "_OutlineStrength";
                case "_EnableOutlineMask": return "_OutlineMaskEnable";
                case "_EmissionBrightness": case "_UseEmission": return "_EmissionStrength";
                case "_EyeHighLight": return type == 4 ? "_EyeHighlightStrength" : null;
                case "_ParallaxScale": return type == 4 ? "_EyeParallax" : null;
                case "_UseMatcap": return type == 4 ? "_EyeMatcapStrength" : null;
                case "_DrawUnderBrow": return type == 3 ? "_HairDrawUnderBrow" : null;
                case "_HairBrowMaskThreshold": return type == 3 ? name : null;
                case "_MatcapNormalScale": return type == 4 ? "_EyeMatcapNormalScale" : null;
                case "_FaceHighlightMap": return type == 2 ? "_FaceLipStrength" : null;
                case "_SkinRimOffScale": case "_FaceRimOffScale": case "_EmotionIndex": case "_EmotionBlend":
                case "_UseEmotionMap": return type == 0 || type == 2 ? name : null;
                case "_SilkStockings": case "_SilkStockingsAdvance":
                case "_SilkStockingsMinAffect": case "_SilkStockingsMaxAffect": case "_SilkStockingsAnisoDirection":
                case "_SilkStockingsSpecularInt": case "_SilkStockingsSpecularFalloff":
                case "_SilkStockingsSpecularMinAtMinWetness": case "_SilkStockingsSpecularValue": return type == 1 ? name : null;
                case "_BumpScale": case "_Metallic": case "_Cull": case "_AlphaClip":
                case "_SrcBlend": case "_DstBlend": case "_AlphaSrcBlend": case "_AlphaDstBlend": case "_ZWrite": case "_BackFaceNormalFlip":
                case "_ShadowColorBrightness": case "_ShadowColorSaturation":
                case "_OutlineWidth": case "_OutlineAverageNormal": case "_OutlineColorBrightness": case "_OutlineColorSaturation": case "_OutlineOffsetZ": return name;
                case "_SpecBumpScale": case "_UseBumpMap": case "_UseSpecBumpMap":
                case "_AnisotropyDirX": case "_AnisotropyValue": case "_AnisotropyValue2": case "_AnisotropyRange2":
                case "_AnisotropyEdgeFade": case "_AnisotropyIntensity": case "_StrokeScale": case "_StrokeOn":
                case "_SpecularLine": case "_LineAmount": case "_LineValue": case "_LineRange": case "_LineIntensity":
                case "_LineSaturation": case "_UseLineMap": return type == 3 ? name : null;
                default: return null;
            }
        }

        static bool CapturedLinearColorContract(string sourceShader, string sourceField)
        {
            return sourceShader == "HGRP/CharacterNPR_Hair" && sourceField == "_AnisotropyColor2"
                || sourceShader == "HGRP/CharacterNPR" && sourceField == "_EmissionColor";
        }

        static string ColorDestination(string name, int type)
        {
            switch (name)
            {
                case "_BaseColor": case "_EmissionColor": case "_OutlineColor": case "_OutlineTintColor": return name;
                case "_AnisotropyColor2": return type == 3 ? name : null;
                case "_SilkStockingsColor": case "_SilkStockingsDryColor": case "_SilkStockingsWetColor": return type == 1 ? name : null;
                case "_MatcapColor": return type == 4 ? "_EyeMatcapColor" : null;
                case "_EyeHighLightColor": return type == 4 ? "_EyeHighlightColor" : null;
                case "_EyeScatteringColor": return type == 4 ? name : null;
                case "_HighlightMapVector": return type == 2 ? name : null;
                case "_SDFRimColor": return type == 0 || type == 2 ? name : null;
                default: return null;
            }
        }

        static string TextureDestination(string name, int type)
        {
            switch (name)
            {
                case "_BaseMap": case "_BumpMap": case "_DiffRampMap": case "_SpecRampMap":
                case "_EmissionMap": case "_OutlineMask": case "_SDFLightmap": case "_SDFMask": return name;
                case "_MetallicGlossMap": return "_PackedMap";
                case "_ShadowLutTex": return "_SkinShadowLUT";
                case "_SplitNormalMap": return type == 3 ? "_BumpMap" : null;
                case "_StrokeMap": return type == 3 ? "_HairStrokeMap" : null;
                case "_LineMap": return type == 3 ? "_HairLineMap" : null;
                case "_HairBrowMask": return type == 3 ? name : null;
                case "_MatcapTex": return type == 4 ? "_EyeMatcap" : null;
                case "_HighlightMap": return type == 2 ? "_FaceLipMap" : null;
                case "_EmotionMap": return type == 2 ? name : null;
                case "_SilkStockingsMask": return type == 1 ? name : null;
                default: return null;
            }
        }

        static string KeywordDestination(string keyword, int type)
        {
            switch (keyword)
            {
                case "_DIFF_RAMP_ON": return "_UseDiffRamp";
                case "_NORMALMAP": return type == 3 ? "_UseBumpMap" : "_BumpScale";
                case "_SHADOW_LUT_TEX": return "_SkinLutStrength";
                case "_METALLICSPECGLOSSMAP": return "_UsePackedMap";
                case "_SPEC_RAMP_ON": return "_UseSpecRamp";
                case "_ALPHABLEND_ON": return "_Surface";
                case "_ALPHATEST_ON": return "_AlphaClip";
                case "_EMISSION": return "_EmissionStrength";
                case "_OUTLINE_MASK": return "_OutlineMaskEnable";
                case "_SDFLIGHTMAP": return type == 2 ? "_SDFLightmap" : null;
                case "_HIGHLIGHT_MAP": return type == 2 ? "_UseNativeHighlight" : null;
                case "_EMOTION_MAP": return type == 2 ? "_UseEmotionMap" : null;
                case "_SPECULAR_NORMALMAP": return type == 3 ? "_UseSpecBumpMap" : null;
                case "_SPECULAR_LINE": return type == 3 ? "_SpecularLine" : null;
                case "_STROKE_ON": return type == 3 ? "_StrokeOn" : null;
                case "_DRAW_UNDER_BROW": return type == 3 ? "_HairDrawUnderBrow" : null;
                case "_SILK_STOCKINGS": return type == 1 ? "_SilkStockings" : null;
                case "_EYE_HIGHLIGHT": return type == 4 ? "_EyeHighlightStrength" : null;
                case "_MATCAP_ON": return type == 4 ? "_EyeMatcapStrength" : null;
                default: return null;
            }
        }

        static int Family(MaterialInput source)
        {
            if (source.shader.EndsWith("_Hair", StringComparison.Ordinal)) return 3;
            if (source.shader.EndsWith("_Eye", StringComparison.Ordinal)) return 4;
            if (source.shader.EndsWith("_Skin", StringComparison.Ordinal)) return Keyword(source, "_SDFLIGHTMAP") ? 2 : 0;
            if (source.shader.EndsWith("_OverlayShadow", StringComparison.Ordinal) || source.shader.EndsWith("_VFX", StringComparison.Ordinal)) return 5;
            return 1;
        }
        static T Read<T>(string path) where T : class => File.Exists(path) ? JsonUtility.FromJson<T>(File.ReadAllText(path)) : null;
        static void EnsureLoaded() { if (audit == null) BeginImport(Path.GetFullPath("TestResults/Endfield")); }
        static MaterialInput Find(string name) => inputs?.materials?.FirstOrDefault(x => x.name == name);
        static bool Keyword(MaterialInput source, string name) => source.keywords != null && Array.IndexOf(source.keywords, name) >= 0;
        static float Float(MaterialInput source, string name, float fallback) => source.floats?.FirstOrDefault(x => x.name == name)?.value ?? fallback;
        static Texture LoadTexture(string name) => string.IsNullOrEmpty(name) ? null
            : EndfieldOriginalTexturePayloads.Load(name) ?? AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + "/" + name + ".png");
        static void Set(Material target, string property, float value) { if (target.HasProperty(property)) target.SetFloat(property, value); }
        static void SetKeyword(Material target, string keyword, bool enabled) { if (enabled) target.EnableKeyword(keyword); else target.DisableKeyword(keyword); }
        static string PassName(Material target, string source)
            => target.FindPass(source) >= 0 ? source : source.Equals("SHADOWCASTER", StringComparison.OrdinalIgnoreCase) ? "ShadowCaster" : source;
        static bool Has(Material target, string property, params ShaderPropertyType[] types)
        {
            if (target == null || string.IsNullOrEmpty(property)) return false;
            int index = target.shader.FindPropertyIndex(property);
            return index >= 0 && Array.IndexOf(types, target.shader.GetPropertyType(index)) >= 0;
        }
        static void Reset(Material target)
        {
            var defaults = new Material(target.shader);
            target.CopyPropertiesFromMaterial(defaults);
            Object.DestroyImmediate(defaults);
            target.shaderKeywords = Array.Empty<string>();
            target.SetOverrideTag("RenderType", "");
            for (int i = 0; i < target.passCount; i++) target.SetShaderPassEnabled(target.GetPassName(i), true);
            for (int i = 0; i < target.shader.GetPropertyCount(); i++)
                if (target.shader.GetPropertyType(i) == ShaderPropertyType.Texture)
                {
                    string property = target.shader.GetPropertyName(i);
                    target.SetTexture(property, null); target.SetTextureScale(property, Vector2.one); target.SetTextureOffset(property, Vector2.zero);
                }
        }
        static void Add(MaterialAudit target, string kind, string source, string destination, string state, string note)
            => target.fields.Add(new FieldAudit { kind = kind, source = source, target = destination, state = state, note = note });
        static void FlushAudit()
        {
            if (audit == null || string.IsNullOrEmpty(output)) return;
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "original-material-import.json"), JsonUtility.ToJson(audit, true));
            var text = new StringBuilder("# Original material input import\n\n");
            text.Append("Source build: ").Append(audit.sourceBuild).Append("\n\n").Append(audit.meshSource).Append("\n\n").Append(audit.textureRepresentation).Append("\n\n");
            text.Append("| Original material | State | Mapped | Partial | Unmapped | Missing |\n|---|---|---:|---:|---:|---:|\n");
            foreach (var item in audit.materials)
                text.Append('|').Append(item.name).Append('|').Append(item.status).Append('|').Append(item.fields.Count(x => x.state == "mapped")).Append('|').Append(item.fields.Count(x => x.state == "partial")).Append('|').Append(item.fields.Count(x => x.state == "unmapped")).Append('|').Append(item.fields.Count(x => x.state == "missing")).Append("|\n");
            text.Append("\nEvery original float, RGBA, texture name/ST, keyword, texture setting and material render state is retained in original-material-import.json. Counts describe data mapping, not visual parity.\n\n");
            foreach (string limitation in audit.limitations) text.Append("- ").Append(limitation).Append('\n');
            foreach (string request in audit.unmatchedRequests) text.Append("- Unmatched legacy material: ").Append(request).Append(" (no inferred alias).\n");
            text.Append("\n## Remaining material/feature interfaces\n\n| Interface | Current evidence | Disposition |\n|---|---|---|\n");
            text.Append("| Emotion runtime driver | Native 2x2 atlas sampling, index and blend implemented | Original animation/controller expression updates still need recovery |\n");
            text.Append("| Skin palette frame / illumination | Native rim-albedo, NDF/F0 and full XY RGB highlight implemented | Renderer-object frame and URP radiance/shadow are explicit provisional adapters |\n");
            text.Append("| Draw-under-brow / overlay shadow identity and depth | Original keywords, masks, disabled passes and queues retained | Requires a renderer integration decision; helpers disabled |\n");
            text.Append("| Character self-shadow / screen rim / hair shadow / GI | Shader exposes external producer interfaces | Requires validated HoURP adapters or a dedicated feature |\n");
            text.Append("| Top-potential VFX | Entire original VFX field set retained | Unsupported; disabled in material preview |\n");
            text.Append("| Per-character runtime CharacterParams | Material sidecars do not contain controller-populated globals | Must recover and validate separately; not replaced by artistic guesses |\n");
            File.WriteAllText(Path.Combine(output, "original-material-import.md"), text.ToString());
        }
    }
}
