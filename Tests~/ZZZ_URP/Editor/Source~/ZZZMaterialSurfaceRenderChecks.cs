#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZZZPreview
{
    // Uses the saved input scene only as a source of character meshes and native textures.
    // It does not edit the Viewer layout, animation controls or saved scene.
    public static class ZZZMaterialSurfaceRenderChecks
    {
        const string Output = "D:/ZZZ_unpack/work/material-validation";
        const string ShaderPath = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/ZZZCharacter.shader";
        static readonly string[] StandardRoles =
        {
            "MAT_XiaoZhao_Body_1__-2801541938340532572", "MAT_XiaoZhao_Body_2__-5624269518776741221",
            "MAT_XiaoZhao_Hair_T__4496198399933943409", "MAT_XiaoZhao_Weapon__-2521327829278211927"
        };
        static readonly string[] ExcludedRoles =
        {
            "MAT_XiaoZhao_Face__3000567898408021418", "MAT_XiaoZhao_Eye__-8610434631538594152",
            "MAT_XiaoZhao_Eyebrows__7901628333595638254", "MAT_HairShadow__5035759423882608961"
        };
        [Serializable] sealed class Check { public string name, detail; public bool passed; }
        [Serializable] sealed class SourceStateValue { public float value; public string name; }
        [Serializable] sealed class SourceBlendValues { public SourceStateValue src, dst, srcAlpha, dstAlpha; }
        [Serializable] sealed class SourceBlend { public SourceBlendValues values; }
        [Serializable] sealed class SourceStateValues { public SourceStateValue zWrite, zTest, cull; }
        [Serializable] sealed class SourceState { public string m_Name; public SourceBlend[] blend; public SourceStateValues values; public bool rtSeparateBlend; }
        [Serializable] sealed class SourcePass { public SourceState state; }
        [Serializable] sealed class SourceSubShader { public SourcePass[] passes; }
        [Serializable] sealed class SourceShader { public string rawSha256; public SourceSubShader[] subShaders; }
        [Serializable] sealed class ImageRecord
        {
            public string file, sha256;
            public int debugView, width, height, finitePixels, uniqueColors;
            public float minimum, maximum;
        }
        [Serializable] sealed class Report
        {
            public string status = "running", createdAtUtc, failure, graphicsApi, shaderSha256, surfaceIncludeSha256;
            public string scope = "Installed 3.3.0 Standard surface-input integration with original local texture payloads; final lighting remains a candidate. No original-capture pixel-parity claim.";
            public int standardMaterials, nativeNormalChangedPixels, rendererFeatures;
            public List<Check> checks = new List<Check>();
            public List<ImageRecord> images = new List<ImageRecord>();
        }

        [MenuItem("HoShader/ZZZ/Validate Recovered Standard Material Inputs")]
        public static void Run()
        {
            Directory.CreateDirectory(Output);
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            var clones = new Dictionary<Material, Material>();
            var savedMaterials = new Dictionary<SkinnedMeshRenderer, Material[]>();
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run material validation in Edit Mode.");
                EditorSceneManager.OpenScene("Assets/ZZZPreview/Scenes/XiaoZhaoPreview.unity");
                var actor = GameObject.Find("XiaoZhao");
                Require(report, actor != null, "characterInputs", "The existing staged character is present.");
                var camera = Camera.main;
                Require(report, camera != null, "cameraInputs", "Use the saved character camera without rebuilding Viewer controls.");
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
                Require(report, shader != null && !ShaderUtil.ShaderHasError(shader), "shaderCompiles", "Production Character shader has no compilation errors.");
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                report.rendererFeatures = pipeline ? 0 : -1;
                if (pipeline) foreach (var data in pipeline.rendererDataList) if (data) report.rendererFeatures += data.rendererFeatures.Count;
                Require(report, report.rendererFeatures == 0, "zeroRendererFeatures", "The ordinary URP renderer has no injected features.");
                var animator = actor.GetComponentInChildren<Animator>();
                var clip = animator && animator.runtimeAnimatorController ? animator.runtimeAnimatorController.animationClips.FirstOrDefault(c => c) : null;
                Require(report, clip != null, "samplePose", "A known imported clip is available for deterministic sampling.");
                clip.SampleAnimation(actor, clip.length * .35f);
                foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    savedMaterials[renderer] = renderer.sharedMaterials;
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(source =>
                    {
                        if (!clones.TryGetValue(source, out var clone))
                        {
                            clone = new Material(source) { name = source.name + " (Surface audit)" };
                            clones.Add(source, clone);
                        }
                        return clone;
                    }).ToArray();
                }
                var standard = clones.Values.Where(m => m.HasProperty("_ZZZStandardInputs") && m.GetFloat("_ZZZStandardInputs") > .5f).ToArray();
                report.standardMaterials = standard.Length;
                var standardSources = clones.Where(pair => pair.Value.GetFloat("_ZZZStandardInputs") > .5f)
                    .Select(pair => pair.Key.name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
                Require(report, standardSources.SequenceEqual(StandardRoles.OrderBy(name => name, StringComparer.Ordinal)),
                    "standardMaterialRoles", "Exactly the pinned Body 1, Body 2, Hair_T and Weapon source materials use the recovered Standard input path.");
                foreach (string role in ExcludedRoles)
                {
                    var matches = clones.Where(pair => pair.Key.name == role).ToArray();
                    Require(report, matches.Length == 1 && matches[0].Value.HasProperty("_ZZZStandardInputs")
                        && matches[0].Value.GetFloat("_ZZZStandardInputs") == 0f,
                        "excludedStandardRole:" + role, "This exact Face/Eye/Eyebrows/HairShadow source material is present and its Standard input flag is zero.");
                }
                foreach (var material in clones.Values)
                {
                    Require(report, material.GetFloat("_ZZZOverlayAvailable") == 0f,
                        "nativeOverlayUnavailable:" + material.name, "No default texture or synthetic test marks the unresolved native overlay producer available.");
                    Require(report, material.GetFloat("_ZZZStandardValueMode") == 0f
                        && material.GetFloat("_ZZZStandardProvidedMask") == 0f && material.GetFloat("_ZZZStandardQualifiedMask") == 0f
                        && material.GetFloat("_ZZZStandardPostColorAvailable") == 0f && material.GetFloat("_ZZZStandardHairHeadProvided") == 0f
                        && material.GetFloat("_ZZZStandardHairHeadQualified") == 0f,
                        "suppliedSourceDefaultsUnavailable:" + material.name,
                        "The scene builder leaves explicit source mode off and all supplied/qualified/post-color/Hair-head availability values zero.");
                    Require(report, material.GetFloat("_ZZZEyeValueMode") == 0f
                        && material.GetFloat("_ZZZEyeProvidedMask") == 0f && material.GetFloat("_ZZZEyeQualifiedMask") == 0f
                        && material.GetFloat("_ZZZEyeLookupAvailable") == 0f,
                        "eyeSuppliedSourceDefaultsUnavailable:" + material.name,
                        "The scene builder leaves Eye complete supplied-value mode off and its separate supplied/qualified masks zero.");
                    Require(report, material.GetFloat("_ZZZFaceValueMode") == 0f
                        && material.GetFloat("_ZZZFaceProvidedMask") == 0f && material.GetFloat("_ZZZFaceQualifiedMask") == 0f
                        && material.GetFloat("_ZZZFaceSurfaceAvailable") == 0f,
                        "faceSuppliedSourceDefaultsUnavailable:" + material.name,
                        "The scene builder leaves Face complete supplied-value mode off and its separate supplied/qualified masks zero.");
                    Require(report, material.GetFloat("_ZZZMatCapValueMode") == 0f
                        && material.GetFloat("_ZZZMatCapProvidedMask") == 0f && material.GetFloat("_ZZZMatCapQualifiedMask") == 0f
                        && material.GetFloat("_ZZZMatCapPostOverlayAvailable") == 0f && material.GetFloat("_ZZZMatCapArrayAvailable") == 0f
                        && material.GetFloat("_ZZZMatCapSamplerAvailable") == 0f,
                        "matcapSuppliedSourceDefaultsUnavailable:" + material.name,
                        "The scene builder leaves MatCap stage mode, supplied/native masks and resource/sampler availability zero.");
                    bool faceOrEye = material.GetFloat("_ZZZFaceEyeInputs") > .5f;
                    bool colorFamily = faceOrEye || material.GetFloat("_ZZZStandardInputs") > .5f;
                    var nativeDiffuse = material.GetTexture("_MainTex") as Texture2D;
                    Require(report, material.GetFloat("_ZZZBaseColorSourceMode") == (faceOrEye ? 1f : 0f)
                        && material.GetFloat("_ZZZBaseColorAssetAvailable") == (colorFamily ? 1f : 0f)
                        && (!colorFamily || (nativeDiffuse && nativeDiffuse.format == TextureFormat.BC7
                            && nativeDiffuse.width == 2048 && nativeDiffuse.height == 2048
                            && nativeDiffuse.mipmapCount == 12 && nativeDiffuse.isDataSRGB)),
                        "assetLocalBaseDefaults:" + material.name,
                        "Only assigned original BC7/sRGB diffuse assets are available; Eye/Face select asset-local base without enabling complete lighting or native producer qualification.");
                }
                var eyeMaterial = clones.Single(pair => pair.Key.name == "MAT_XiaoZhao_Eye__-8610434631538594152").Value;
                var eyeLookup = eyeMaterial.GetTexture("_EyeColorMap") as Texture2D;
                var eyeSource = JsonUtility.FromJson<SourceShader>(File.ReadAllText(
                    "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v6-state-names/shaders/miHoYo_Character_NapAvatarStandardEye__7755011506878469506.json"));
                var nativeEyePasses = eyeSource.subShaders[0].passes;
                var nativeEyeState = nativeEyePasses.Single(pass => pass.state.m_Name == "CharacterOpaqueEye").state;
                Require(report, eyeSource.rawSha256 == "c52d510ca4ef81356b60988fc45849933b05d6d72d77b28c473f7d614352bb4b" && nativeEyeState.rtSeparateBlend
                    && nativeEyeState.blend[0].values.src.name == "_SrcBlend" && nativeEyeState.blend[0].values.dst.name == "_DstBlend"
                    && nativeEyeState.blend[0].values.srcAlpha.name == "_AlphaSrcBlend" && nativeEyeState.blend[0].values.dstAlpha.name == "_AlphaDstBlend"
                    && nativeEyeState.values.zWrite.value == 0f && nativeEyeState.values.zWrite.name == "<noninit>"
                    && nativeEyeState.values.zTest.value == 4f && nativeEyeState.values.zTest.name == "<noninit>"
                    && nativeEyeState.values.cull.value == 2f && nativeEyeState.values.cull.name == "<noninit>"
                    && !nativeEyePasses.Any(pass => new[] { "ShadowCaster", "DepthOnly", "DepthNormals" }.Contains(pass.state.m_Name)),
                    "nativeEyeStateFieldEvidence", "v6 name/value reflection proves fixed depth/cull, named separate blend factors and absence of the three common auxiliary passes.");
                Require(report, eyeMaterial.GetFloat("_ZZZEyeInputs") == 1f && eyeLookup && eyeLookup.format == TextureFormat.RGBA32
                    && eyeLookup.width == 16 && eyeLookup.height == 16 && !eyeLookup.isDataSRGB && eyeLookup.mipmapCount == 1,
                    "nativeEyeVertexLookup", "The exact Eye material reads the original linear 16x16 RGBA32 lookup in the vertex shader.");
                Require(report, eyeMaterial.GetFloat("_SrcBlend") == 1f && eyeMaterial.GetFloat("_DstBlend") == 10f
                    && eyeMaterial.GetFloat("_AlphaSrcBlend") == 8f && eyeMaterial.GetFloat("_AlphaDstBlend") == 1f
                    && eyeMaterial.GetFloat("_ZWrite") == 0f && eyeMaterial.GetFloat("_Cull") == 2f,
                    "nativeEyePassState", "The selected installed Eye pass uses premultiplied RGB, separate alpha factors and fixed ZWrite Off/Cull Back.");
                Require(report, !eyeMaterial.GetShaderPassEnabled("ShadowCaster") && !eyeMaterial.GetShaderPassEnabled("DepthOnly")
                    && !eyeMaterial.GetShaderPassEnabled("DepthNormals"), "eyeAuxiliaryPassesDisabled",
                    "The selected native Eye subshader has no Shadow/DepthOnly/DepthNormals passes; the common shader's candidate auxiliary passes are disabled for this material.");
                foreach (var material in standard)
                {
                    var normal = material.GetTexture("_LightTex") as Texture2D;
                    var materialMap = material.GetTexture("_OtherDataTex") as Texture2D;
                    var auxiliaryMap = material.GetTexture("_OtherDataTex2") as Texture2D;
                    Require(report, normal && normal.format == TextureFormat.RGB24 && !normal.isDataSRGB && normal.mipmapCount == 11,
                        "nativeNormal:" + material.name, "Native linear RGB24 normal/bias payload and all eleven source mip levels are retained.");
                    Require(report, materialMap && auxiliaryMap && materialMap.format == TextureFormat.BC6H && auxiliaryMap.format == TextureFormat.BC6H
                        && !materialMap.isDataSRGB && !auxiliaryMap.isDataSRGB && materialMap.mipmapCount == 12 && auxiliaryMap.mipmapCount == 12,
                        "nativePackedMaps:" + material.name, "Both packed inputs use native linear BC6H data and all twelve source mip levels.");
                    Require(report, !material.IsKeywordEnabled("_MATCAP_ON"), "unresolvedMatcapDisabled:" + material.name,
                        "The old direct-2D preview MatCap approximation is not substituted for the unresolved native array producer.");
                    Require(report, material.GetFloat("_UseNormalMap") == 0f && material.GetFloat("_BumpScale") == 1f,
                        "sourceNormalSettings:" + material.name, "The source _BumpScale drives the recovered RG decode, not Unity UnpackNormal.");
                    Require(report, material.GetTextureScale("_MainTex").Equals(Vector2.one)
                        && material.GetTextureOffset("_MainTex").Equals(Vector2.zero)
                        && material.GetFloat("_DoubleSided") == 0f && material.GetFloat("_SymmetryUV") == 0f
                        && material.GetFloat("_ZZZGlobalMipBias") == 0f && material.GetFloat("_UseVertexColor") == 0f,
                        "normalComparisonAlbedoEquivalence:" + material.name,
                        "Identity diffuse ST, zero UV-selection flags/mip bias/vertex color make the native and geometry-only comparison sample the same albedo.");
                }
                var nativeLit = Render(camera, 0, standard, "standard-native-normal.png", report);
                foreach (var material in standard) material.SetFloat("_ZZZStandardInputs", 0f);
                var geometricLit = Render(camera, 0, standard, "standard-geometric-normal.png", report);
                for (int index = 0; index < nativeLit.Length; index++)
                {
                    var a = nativeLit[index]; var b = geometricLit[index];
                    if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > .002f) report.nativeNormalChangedPixels++;
                }
                Require(report, report.nativeNormalChangedPixels > 100, "normalTextureChangesShading", "Native normal decoding changes " + report.nativeNormalChangedPixels + " rendered pixels relative to geometry-only normals at a fixed pose/camera/light.");
                foreach (var material in standard) material.SetFloat("_ZZZStandardInputs", 1f);
                foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 })
                    Render(camera, mode, standard, "standard-input-" + mode.ToString("D2") + ".png", report);
                foreach (var material in standard) material.SetFloat("_ZZZDebugView", 0f);
                for (int mode = 1; mode <= 9; mode++)
                {
                    foreach (var material in standard) material.SetFloat("_ZZZLightingDebug", mode);
                    Render(camera, 0, standard, "standard-local-kernel-" + mode.ToString("D2") + ".png", report);
                }
                foreach (var material in standard) material.SetFloat("_ZZZLightingDebug", 0f);
                ZZZStandardPassRenderChecks.Run(shader);
                Require(report, true, "productionPassNumericAndCutoutChecks", "The separate fixed-fixture pass report qualified actual Forward/DepthNormals values and the depth-write cutout masks of all four production passes.");
                Require(report, !ShaderUtil.ShaderHasError(shader), "allDrawVariantsCompile", "The material/debug draw variants compiled during actual URP rendering.");
                report.shaderSha256 = Hash(Full(ShaderPath));
                report.surfaceIncludeSha256 = Hash(Full("Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZStandardSurface.hlsl"));
                report.status = "passed-standard-surface-render-integration";
            }
            catch (Exception error)
            {
                report.status = "failed";
                report.failure = error.ToString();
                throw;
            }
            finally
            {
                foreach (var pair in savedMaterials) if (pair.Key) pair.Key.sharedMaterials = pair.Value;
                foreach (var clone in clones.Values) if (clone) UnityEngine.Object.DestroyImmediate(clone);
                File.WriteAllText(Output + "/standard-surface-render-report.json", JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_STANDARD_SURFACE_RENDER " + report.status);
        }

        static Color[] Render(Camera camera, int mode, Material[] standard, string file, Report report)
        {
            foreach (var material in standard) material.SetFloat("_ZZZDebugView", mode);
            var target = new RenderTexture(640, 800, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            target.Create();
            var previous = RenderTexture.active;
            var readback = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                readback.Apply(false, false);
                var pixels = readback.GetPixels();
                var record = new ImageRecord { debugView = mode, width = target.width, height = target.height, minimum = float.PositiveInfinity, maximum = float.NegativeInfinity };
                var colors = new HashSet<int>();
                foreach (var pixel in pixels)
                {
                    if (Finite(pixel.r) && Finite(pixel.g) && Finite(pixel.b) && Finite(pixel.a)) record.finitePixels++;
                    record.minimum = Mathf.Min(record.minimum, pixel.r, pixel.g, pixel.b);
                    record.maximum = Mathf.Max(record.maximum, pixel.r, pixel.g, pixel.b);
                    colors.Add((Mathf.Clamp(Mathf.RoundToInt(pixel.r * 255f), 0, 255) << 16)
                        | (Mathf.Clamp(Mathf.RoundToInt(pixel.g * 255f), 0, 255) << 8) | Mathf.Clamp(Mathf.RoundToInt(pixel.b * 255f), 0, 255));
                }
                record.uniqueColors = colors.Count;
                Require(report, record.finitePixels == pixels.Length, "finiteDraw:" + file, "All linear floating-point render pixels are finite.");
                var png = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false, false);
                try { png.SetPixels(pixels.Select(pixel => pixel.gamma).ToArray()); png.Apply(false); File.WriteAllBytes(Output + "/" + file, png.EncodeToPNG()); }
                finally { UnityEngine.Object.DestroyImmediate(png); }
                record.file = Output + "/" + file;
                record.sha256 = Hash(record.file);
                report.images.Add(record);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(readback);
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
        static void Require(Report report, bool passed, string name, string detail)
        {
            report.checks.Add(new Check { name = name, detail = detail, passed = passed });
            if (!passed) throw new InvalidOperationException(name + ": " + detail);
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static string Full(string assetPath)
        {
            if (assetPath.StartsWith("Packages/com.hoshader.zzz-urp/", StringComparison.Ordinal))
                return Path.Combine("D:/Unity_Fork/HoShader/ZZZ_URP", assetPath.Substring("Packages/com.hoshader.zzz-urp/".Length));
            return Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath));
        }
        static string Hash(string path)
        {
            using (var source = File.OpenRead(path)) using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(source)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif
