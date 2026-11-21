#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZZZPreview
{
    // Exercises the shipped Forward pass, not a validation/replacement shader.
    // Synthetic supplied values never set a native qualification bit.
    public static class ZZZStandardForwardRenderChecks
    {
        const string ShaderAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string PackageDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/";
        const string Output = "D:/ZZZ_unpack/work/material-validation/standard-forward-render-report.json";
        const string NativeStem = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass02_CharacterToonDeferred_";
        const int Size = 256;
        const float AbsoluteTolerance = .001f, RelativeTolerance = .00003f;
        static readonly Color Clear = new Color(-8192f, -8192f, -8192f, -8192f);
        static readonly string[] LightingKeywords = { "FOG_LINEAR", "FOG_EXP", "FOG_EXP2", "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE", "_MAIN_LIGHT_SHADOWS_SCREEN", "_SHADOWS_SOFT" };
        static readonly string[] PaletteNames = { "ShallowTint", "ShallowFadeTint", "ShadowTint", "FrontTint", "SssTint", "ShadowFadeTint" };

        [Serializable] sealed class Result
        {
            public string fixture;
            public bool perspective, statusDiagnostic, passed;
            public int comparedPixels, coverageMismatches, nonFinitePixels, excludedBlueThresholdPixels;
            public int distinguishesPixelBlueDecode, distinguishesConstantJ, distinguishesMissingAdditionalLight, distinguishesPremultipliedHair;
            public float maximumAbsoluteError, maximumNormalizedError;
            public Color maximumErrorActual, maximumErrorExpected;
        }
        [Serializable] sealed class Evidence
        {
            public string path, sha256;
        }
        [Serializable] sealed class UniformUploadResult
        {
            public string property, upload;
            public int region, valueDebugMode, comparedPixels;
            public Color serialized, actual, expected;
            public float maximumAbsoluteError;
            public bool passed;
        }
        [Serializable] sealed class Report
        {
            public int schemaVersion = 1, rendererFeatures, regionColorFixtures, skinFixtures, nonSkinFixtures, maskFixtures, hairFixtures;
            public int qualifiedNativeMask = 0, qualifiedHairHead = 0;
            public string status = "running", createdAtUtc, unityVersion, graphicsApi, failure;
            public string productionShaderSha256, productionBindingSha256, compositionOracleSha256;
            public bool readbackRowsIncreaseWithWorldY, reversedWindingIsFrontFacing;
            public bool hdrOutputObserved, specularOverflowObserved, nonPremultipliedHairObserved;
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance;
            public Color serializedTint, shaderLinearTint, serializedHdrEmission, shaderHdrEmission;
            public string scope = "Actual production Standard supplied-value Forward raster consumer. Independent CPU composition oracle, native N/M/A decoding, all five regions and skin selection, ShaderLab Color uploads in Linear, perspective-correct VS controls and UV5 light interpolation, explicit missing/provided/unqualified states, and supplied Hair head transparency. No native producer, native render-state closure, capture pixel parity, fog or deferred resolve is qualified.";
            public string fixtureState = "One/Zero RGB and alpha blending, back-face culling and depth writing are fixture state only. Hair RGB is tested before blending; native Hair blend-state provenance remains unresolved. All native qualification properties remain zero.";
            public string finiteDomain = "Positive actor radius, nonzero camera and actor distance, valid light-tonemap interval, finite nonnegative input colors, non-singular diffuse smoothness, and nonzero specular half vector. No reconstruction-specific clamp repairs source singularities.";
            public List<Evidence> evidence = new List<Evidence>();
            public List<UniformUploadResult> uniformUploads = new List<UniformUploadResult>();
            public List<Result> results = new List<Result>();
        }
        sealed class Scenario
        {
            public int region, skinMaterialID;
            public Color diffuse = new Color(.23f, .47f, .71f, .31f);
            public Color postColor = new Color(1.45f, .42f, 1.12f, .17f);
            public Color tint = new Color(1.18f, .73f, .52f, .63f);
            public Color light, materialData, auxiliary;
            public float bumpScale, metallic, glossiness, specularIntensity, emission, useMatcapMask;
            public float shadowFade, receiveShadows, overrideAmount;
            public Vector4 decolorization, overrideColor;
            public Vector4 actorPositionRadius = new Vector4(.9f, 1.8f, -3.8f, 5.2f);
            public Vector4 actorColor7 = new Vector4(1.35f, .82f, .61f, .72f);
            public Vector4 actor8_13_EntityY_PackedW = new Vector4(.84f, .73f, .68f, .23f);
            public Vector4 avatar = new Vector4(.53f, .91f, 1.21f, .76f);
            public Vector4 gradientShape = new Vector4(.13f, -.19f, .08f, .09f);
            public Vector4 gradientColor = new Vector4(.72f, 1.12f, .45f, .37f);
            public Vector4 ambientBlackCanvas = new Vector4(.11f, .09f, .16f, 0f);
            public Vector4 tonemap = new Vector4(.18f, 2.2f, 0f, 0f);
            public Vector4 shadowState = new Vector4(1f, 1f, .64f, -.31f);
            public Vector4 ambientSkin = new Vector4(.13f, .07f, .04f, 0f);
            public Vector4 ambientOther = new Vector4(.03f, .12f, .09f, 0f);
            public Vector4[] postPalette = new Vector4[6], skinPalette = new Vector4[6];
            public float[] smooth = new float[5], shape = new float[5], softness = new float[5], range = new float[5], toon = new float[5], modelSize = new float[5];
            public Color[] shallow = new Color[5], shadow = new Color[5], specular = new Color[5], emissionColor = new Color[5];
        }
        sealed class Triangle
        {
            public Mesh mesh;
            public Vector3[] positions, normals, tangents, bitangents, additional;
            public Color[] colors;
        }

        [MenuItem("HoShader/ZZZ/Validate Production Standard Supplied Forward")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion, graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            var owned = new List<UnityEngine.Object>();
            try
            {
                PinEvidence(report);
                if (QualitySettings.activeColorSpace != ColorSpace.Linear) throw new InvalidOperationException("ShaderLab Color upload validation requires the Linear test project.");
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) throw new InvalidOperationException("Pinned Standard raster validation requires Direct3D11.");
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (!pipeline) throw new InvalidOperationException("Pinned URP project is required.");
                foreach (var data in pipeline.rendererDataList) if (data) report.rendererFeatures += data.rendererFeatures.Count;
                if (report.rendererFeatures != 0) throw new InvalidOperationException("Standard supplied-value validation requires zero Renderer Features.");
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderAsset);
                if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Production Character shader must compile.");
                var material = Own(owned, new Material(shader));
                int pass = material.FindPass("ForwardLitCandidate");
                if (pass < 0) throw new InvalidOperationException("Production Forward pass is missing.");
                var cameraObject = Own(owned, new GameObject("ZZZ Standard supplied-value raster camera", typeof(Camera)));
                var camera = cameraObject.GetComponent<Camera>(); camera.enabled = false;
                camera.transform.position = new Vector3(0f, 0f, -3f);
                camera.orthographic = true; camera.orthographicSize = 1f; camera.aspect = 1f;
                camera.nearClipPlane = .1f; camera.farClipPlane = 12f; camera.fieldOfView = 60f;
                var initial = MakeScenario(0, false);
                report.serializedTint = initial.tint; report.shaderLinearTint = initial.tint.linear;
                report.serializedHdrEmission = initial.emissionColor[0]; report.shaderHdrEmission = initial.emissionColor[0];
                ValidateUniformUploads(report, camera, material, pass, owned);
                Bind(material, initial, owned);
                material.SetFloat("_ZZZStandardValueDebug", 1f);
                var forwardProbe = Own(owned, Quad(false));
                var reverseProbe = Own(owned, Quad(true));
                bool forwardCovered = Draw(camera, forwardProbe, material, pass).Any(Covered);
                bool reverseCovered = Draw(camera, reverseProbe, material, pass).Any(Covered);
                if (forwardCovered == reverseCovered) throw new InvalidOperationException("Back-culling coverage did not identify exactly one front-facing winding.");
                report.reversedWindingIsFrontFacing = reverseCovered;
                var orientation = Draw(camera, reverseCovered ? reverseProbe : forwardProbe, material, pass);
                bool lower = Covered(orientation[(Size / 8) * Size + Size / 8]);
                bool upper = Covered(orientation[(Size - Size / 8 - 1) * Size + Size / 8]);
                if (lower == upper || Covered(orientation[(Size / 8) * Size + Size - Size / 8 - 1]))
                    throw new InvalidOperationException("Position-only corner coverage did not establish readback Y orientation.");
                report.readbackRowsIncreaseWithWorldY = lower;

                foreach (bool perspective in new[] { false, true })
                {
                    camera.orthographic = !perspective;
                    var triangle = MakeTriangle(camera, perspective, reverseCovered, owned);
                    for (int region = 0; region < 5; region++) foreach (bool skin in new[] { false, true })
                    {
                        var scenario = MakeScenario(region, skin);
                        Bind(material, scenario, owned);
                        bool witnesses = region == 0 && !skin;
                        var result = CheckTriangle(report, (perspective ? "perspective" : "orthographic") + "-region" + region + (skin ? "-skin" : "-other"),
                            camera, triangle, Draw(camera, triangle.mesh, material, pass), weights => Expected(scenario, triangle, camera, weights, report),
                            false, witnesses ? weights => Expected(scenario, triangle, camera, weights, null, 1) : null,
                            witnesses ? weights => Expected(scenario, triangle, camera, weights, null, 2) : null,
                            witnesses ? weights => Expected(scenario, triangle, camera, weights, null, 3) : null);
                        if (witnesses && (result.distinguishesPixelBlueDecode < 100 || result.distinguishesConstantJ < 100 || result.distinguishesMissingAdditionalLight < 100))
                            throw new InvalidOperationException("Controls/additional-light fixture cannot distinguish a wrong interpolation implementation.");
                        report.regionColorFixtures++; if (skin) report.skinFixtures++; else report.nonSkinFixtures++;
                    }
                }

                camera.orthographic = false;
                var stateTriangle = MakeTriangle(camera, true, reverseCovered, owned);
                var stateScenario = MakeScenario(2, false);
                Bind(material, stateScenario, owned);
                foreach (int mask in new[] { 0, 62, 61, 59, 55, 47, 31, 63 })
                {
                    material.SetFloat("_ZZZStandardProvidedMask", mask);
                    material.SetFloat("_ZZZStandardValueDebug", 1f);
                    int missing = 63 & ~mask;
                    CheckTriangle(report, "provided" + mask + "-qualified0-status", camera, stateTriangle,
                        Draw(camera, stateTriangle.mesh, material, pass), weights => new Color(missing, 63f, missing == 0 ? 1f : 0f, 1f), true);
                    report.maskFixtures++;
                    if (missing == 0) continue;
                    material.SetFloat("_ZZZStandardValueDebug", 0f);
                    CheckTriangle(report, "provided" + mask + "-diagnostic-fallback", camera, stateTriangle,
                        Draw(camera, stateTriangle.mesh, material, pass), weights => Diagnostic(stateScenario));
                    report.maskFixtures++;
                }
                material.SetFloat("_ZZZStandardProvidedMask", 63f); material.SetFloat("_ZZZStandardPostColorAvailable", 0f);
                material.SetFloat("_ZZZStandardValueDebug", 1f);
                CheckTriangle(report, "provided63-post-color-unavailable-status", camera, stateTriangle,
                    Draw(camera, stateTriangle.mesh, material, pass), weights => new Color(32f, 63f, 0f, 1f), true);
                material.SetFloat("_ZZZStandardValueDebug", 0f);
                CheckTriangle(report, "provided63-post-color-unavailable-fallback", camera, stateTriangle,
                    Draw(camera, stateTriangle.mesh, material, pass), weights => Diagnostic(stateScenario));
                report.maskFixtures += 2;

                // The mode-zero path must ignore the supplied consumer and its status
                // debug, even with complete provided data and deliberately changed values.
                Bind(material, stateScenario, owned);
                material.SetFloat("_ZZZStandardValueMode", 0f); material.SetFloat("_ZZZStandardValueDebug", 1f);
                material.SetColor("_ShadowColor", Color.white); material.SetColor("_ShallowColor", Color.white); material.SetColor("_FrontColor", Color.white);
                material.SetFloat("_AmbientStrength", 0f);
                Color candidate = Diagnostic(stateScenario); candidate.a = stateScenario.diffuse.a * stateScenario.tint.a;
                CheckTriangle(report, "mode0-candidate-control", camera, stateTriangle,
                    Draw(camera, stateTriangle.mesh, material, pass), weights => candidate);
                material.SetVector("_ZZZStandardActorColor7", new Vector4(20f, 30f, 40f, 1f));
                material.SetVector("_ZZZStandardLightTonemap", new Vector4(.1f, .11f, 0f, 0f));
                material.SetFloat("_ZZZStandardProvidedMask", 0f); material.SetFloat("_ZZZStandardPostColorAvailable", 0f);
                CheckTriangle(report, "mode0-supplied-values-ignored", camera, stateTriangle,
                    Draw(camera, stateTriangle.mesh, material, pass), weights => candidate);

                ValidateHair(report, camera, stateTriangle, material, pass, owned);
                if (!report.hdrOutputObserved || !report.specularOverflowObserved || !report.nonPremultipliedHairObserved)
                    throw new InvalidOperationException("HDR, additional specular overflow or non-premultiplied Hair coverage is missing.");
                if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Production shader compilation failed during raster fixtures.");
                report.status = "passed-standard-supplied-forward-render-validation";
            }
            catch (Exception error) { report.status = "failed"; report.failure = error.ToString(); throw; }
            finally
            {
                for (int i = owned.Count - 1; i >= 0; i--) if (owned[i]) UnityEngine.Object.DestroyImmediate(owned[i]);
                Directory.CreateDirectory(Path.GetDirectoryName(Output)); File.WriteAllText(Output, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_STANDARD_FORWARD_RENDER " + report.status + " fixtures=" + report.results.Count);
        }

        static void ValidateUniformUploads(Report report, Camera camera, Material material, int pass, List<UnityEngine.Object> owned)
        {
            var mesh = Own(owned, Quad(false));
            foreach (int region in new[] { 0, 2, 4 })
            {
                var scenario = MakeScenario(region, false);
                Bind(material, scenario, owned); material.SetFloat("_Cull", (float)CullMode.Off);
                foreach (int mode in new[] { 2, 3, 4, 5 })
                {
                    Color serialized = mode == 2 ? scenario.shallow[region] : mode == 3 ? scenario.specular[region]
                        : mode == 4 ? scenario.emissionColor[region] : (Color)scenario.overrideColor;
                    Color expected = mode == 2 ? serialized.linear : serialized;
                    if (mode != 5) expected.a = 1f;
                    string suffix = region == 0 ? "" : (region + 1).ToString();
                    var probe = new UniformUploadResult
                    {
                        property = mode == 2 ? "_ShallowColor" + suffix : mode == 3 ? "_SpecularColor" + suffix
                            : mode == 4 ? "_EmissionColor" + suffix : "_OverrideColor",
                        region = region, valueDebugMode = mode, serialized = serialized, expected = expected,
                        upload = mode == 2 ? "Color RGB gamma-to-linear; alpha replaced by diagnostic1" : "HDR Color raw RGB and alpha; diagnostic RGB-only modes return alpha1"
                    };
                    material.SetFloat("_ZZZStandardValueDebug", mode);
                    var pixels = Draw(camera, mesh, material, pass);
                    foreach (Color pixel in pixels.Where(Covered))
                    {
                        probe.comparedPixels++; probe.actual = pixel;
                        probe.maximumAbsoluteError = Mathf.Max(probe.maximumAbsoluteError, Finite(pixel) ? MaxError(pixel, expected) : float.MaxValue);
                    }
                    probe.passed = probe.comparedPixels >= 100 && probe.maximumAbsoluteError <= .000005f;
                    report.uniformUploads.Add(probe);
                    if (!probe.passed) throw new InvalidOperationException("ShaderLab upload differs for " + probe.property + ": " + probe.maximumAbsoluteError);
                }
            }
        }

        static void ValidateHair(Report report, Camera camera, Triangle triangle, Material material, int pass, List<UnityEngine.Object> owned)
        {
            var scenario = MakeScenario(1, false);
            Bind(material, scenario, owned);
            material.SetFloat("_ZZZStandardHairInputs", 1f);
            material.SetFloat("_ZZZStandardHairHeadProvided", 0f);
            material.SetFloat("_ZZZStandardValueDebug", 1f);
            CheckTriangle(report, "hair-head-unavailable-status", camera, triangle, Draw(camera, triangle.mesh, material, pass), weights => new Color(64f, 127f, 0f, 1f), true);
            material.SetFloat("_ZZZStandardValueDebug", 0f);
            CheckTriangle(report, "hair-head-unavailable-diagnostic", camera, triangle, Draw(camera, triangle.mesh, material, pass), weights => Diagnostic(scenario));
            report.hairFixtures += 2;
            var head0 = new Vector3(.1f, -.05f, -1f); var head1 = new Vector3(-.15f, .05f, -1f);
            material.SetVector("_ZZZStandardHairHead0", V4(head0)); material.SetVector("_ZZZStandardHairHead1", V4(head1));
            material.SetFloat("_ZZZStandardHairHeadProvided", 1f);
            material.SetFloat("_ZZZStandardHairHeadQualified", 0f);
            material.SetFloat("_ZZZStandardValueDebug", 1f);
            CheckTriangle(report, "hair-head-supplied-native-unqualified-status", camera, triangle, Draw(camera, triangle.mesh, material, pass), weights => new Color(0f, 127f, 1f, 1f), true);
            report.hairFixtures++;
            material.SetFloat("_ZZZStandardValueDebug", 0f);
            foreach (float transparency in new[] { 0f, .35f, 1f })
            {
                scenario.auxiliary.r = transparency;
                material.SetTexture("_OtherDataTex2", Own(owned, Texture(scenario.auxiliary)));
                Func<Vector3, Color> expected = weights =>
                {
                    Color result = Expected(scenario, triangle, camera, weights, report);
                    Vector3 position = Interpolate(triangle.positions, weights), view = (camera.transform.position - position).normalized;
                    float a = Mathf.Clamp01((Vector3.Dot(head0, view) + .449999988f) * 2.22222233f);
                    float b = Mathf.Clamp01((Vector3.Dot(head1, view) - .400000006f) * 1.66666663f);
                    result.a = Mathf.Min(a, b) * (Mathf.Clamp01(transparency) - 1f) + 1f;
                    return result;
                };
                var fixture = CheckTriangle(report, "hair-supplied-head-Ared" + transparency, camera, triangle,
                    Draw(camera, triangle.mesh, material, pass), expected, false, null, null, null, true);
                if (transparency < 1f && fixture.distinguishesPremultipliedHair < 100) throw new InvalidOperationException("Hair fixture cannot distinguish premature RGB premultiplication.");
                report.nonPremultipliedHairObserved |= fixture.distinguishesPremultipliedHair >= 100;
                report.hairFixtures++;
            }
        }

        static Scenario MakeScenario(int region, bool skin)
        {
            var f = new Scenario { region = region, skinMaterialID = skin ? region : (region + 1) % 5 };
            // Region zero stays in the shadow-side W0 interval so interpolated J
            // contributes measurably; later regions cross the remaining ramps.
            f.light = new Color(.31f + .07f * region, .64f - .04f * region, .17f + .105f * region, 1f);
            f.materialData = new Color((4f - region + .5f) / 5f, .24f + .13f * region, .72f - .08f * region, 1f);
            f.auxiliary = new Color(.37f, .28f + .11f * region, .69f - .08f * region, 1f);
            f.bumpScale = .7f + .12f * region; f.metallic = .77f; f.glossiness = .71f;
            f.specularIntensity = .53f; f.emission = region == 3 ? .5f : 1f;
            f.useMatcapMask = region % 2; f.shadowFade = .45f + .12f * region;
            f.receiveShadows = .83f; f.overrideAmount = region == 4 ? .23f : 0f;
            f.decolorization = new Vector4(.93f, 1.04f, 0f, 0f); f.overrideColor = new Vector4(1.2f, .36f, .77f, .58f);
            f.ambientBlackCanvas.w = region == 4 ? 1f : 0f;
            for (int r = 0; r < 5; r++)
            {
                f.smooth[r] = .11f + .045f * r;
                f.shape[r] = new[] { 0f, .5f, .86f, 0f, 1f }[r];
                f.softness[r] = .08f + .035f * r; f.range[r] = .78f + .07f * r;
                f.toon[r] = .015f + .009f * r; f.modelSize[r] = .8f + .13f * r;
                f.shallow[r] = new Color(.43f + .08f * r, .72f - .06f * r, .38f + .07f * r, .37f);
                f.shadow[r] = new Color(.23f + .06f * r, .32f + .04f * r, .68f - .07f * r, .81f);
                f.specular[r] = new Color(1.7f + .11f * r, 1.12f + .09f * r, .83f + .13f * r, .29f);
                f.emissionColor[r] = new Color(2.3f + .2f * r, .64f + .11f * r, 1.3f + .16f * r, .19f);
            }
            for (int p = 0; p < 6; p++)
            {
                f.postPalette[p] = new Vector4(.42f + p * .12f, .94f - p * .075f, .56f + p * .08f, .13f);
                f.skinPalette[p] = new Vector4(.91f - p * .07f, .38f + p * .095f, 1.04f - p * .06f, .87f);
            }
            return f;
        }

        static void Bind(Material material, Scenario f, List<UnityEngine.Object> owned)
        {
            foreach (string name in new[] { "_ZZZStandardValueMode", "_ZZZStandardProvidedMask", "_ZZZStandardQualifiedMask", "_ZZZStandardPostColorAvailable", "_ZZZStandardHairHeadQualified", "_SkinMatId", "_EmissionColor5" })
                if (!material.HasProperty(name)) throw new InvalidOperationException("Production Standard property is missing: " + name);
            material.DisableKeyword("_MATCAP_ON");
            foreach (string name in new[] { "_ZZZEyeInputs", "_ZZZFaceEyeInputs", "_ZZZEyeDebug", "_ZZZDebugView", "_ZZZLightingDebug", "_UseVertexColor", "_UseNormalMap", "_UseOverlayTex", "_DoubleSided", "_SymmetryUV", "_ZZZGlobalMipBias", "_ZZZStandardValueDebug", "_ZZZStandardHairInputs", "_ZZZStandardHairHeadProvided", "_ZZZStandardHairHeadQualified", "_ZZZStandardQualifiedMask", "_SurfaceType" }) material.SetFloat(name, 0f);
            material.SetFloat("_ZZZStandardInputs", 1f); material.SetFloat("_ZZZStandardValueMode", 1f);
            material.SetFloat("_ZZZStandardProvidedMask", 63f); material.SetFloat("_ZZZStandardPostColorAvailable", 1f);
            material.SetFloat("_Cull", (float)CullMode.Back); material.SetFloat("_ZWrite", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One); material.SetFloat("_DstBlend", (float)BlendMode.Zero);
            material.SetFloat("_AlphaSrcBlend", (float)BlendMode.One); material.SetFloat("_AlphaDstBlend", (float)BlendMode.Zero);
            // SetVector still obeys ShaderLab Color flags: non-HDR RGB is
            // gamma-to-linear, HDR RGB remains raw. Alpha is always raw.
            material.SetVector("_Color", f.tint);
            material.SetTexture("_MainTex", Own(owned, Texture(f.diffuse)));
            material.SetTexture("_ZZZStandardPostColorMap", Own(owned, Texture(f.postColor)));
            material.SetTexture("_LightTex", Own(owned, Texture(f.light)));
            material.SetTexture("_OtherDataTex", Own(owned, Texture(f.materialData)));
            material.SetTexture("_OtherDataTex2", Own(owned, Texture(f.auxiliary)));
            material.SetFloat("_SkinMatId", f.skinMaterialID); material.SetFloat("_BumpScale", f.bumpScale); material.SetFloat("_Metallic", f.metallic);
            material.SetFloat("_Glossiness", f.glossiness); material.SetFloat("_SpecIntensity", f.specularIntensity);
            material.SetFloat("_Emission", f.emission); material.SetFloat("_UseMatCapMask", f.useMatcapMask);
            material.SetFloat("_ShadowColorFadeByZ", f.shadowFade); material.SetFloat("_ReceiveShadows", f.receiveShadows);
            material.SetFloat("_Override", f.overrideAmount); material.SetVector("_OverrideColor", f.overrideColor);
            material.SetVector("_DecolorizationContrast", f.decolorization);
            for (int r = 0; r < 5; r++)
            {
                string suffix = r == 0 ? "" : (r + 1).ToString();
                material.SetFloat("_AlbedoSmoothness" + suffix, f.smooth[r]); material.SetFloat("_HighlightShape" + suffix, f.shape[r]);
                material.SetFloat("_ShapeSoftness" + suffix, f.softness[r]); material.SetFloat("_SpecularRange" + suffix, f.range[r]);
                material.SetFloat("_ToonSpecular" + suffix, f.toon[r]); material.SetFloat("_ModelSize" + suffix, f.modelSize[r]);
                material.SetVector("_ShallowColor" + suffix, f.shallow[r]); material.SetVector("_ShadowColor" + suffix, f.shadow[r]);
                material.SetVector("_SpecularColor" + suffix, f.specular[r]); material.SetVector("_EmissionColor" + suffix, f.emissionColor[r]);
            }
            material.SetVector("_ZZZStandardActorPositionRadius", f.actorPositionRadius);
            material.SetVector("_ZZZStandardActorColor7", f.actorColor7);
            material.SetVector("_ZZZStandardActor8_13_EntityY_PackedW", f.actor8_13_EntityY_PackedW);
            material.SetVector("_ZZZStandardAvatarMainColor", f.avatar);
            material.SetVector("_ZZZStandardAmbientGradientShape", f.gradientShape); material.SetVector("_ZZZStandardAmbientGradientColor", f.gradientColor);
            material.SetVector("_ZZZStandardCharacterAmbientBlackCanvas", f.ambientBlackCanvas); material.SetVector("_ZZZStandardLightTonemap", f.tonemap);
            material.SetVector("_ZZZStandardShadowState", f.shadowState);
            material.SetVector("_ZZZStandardActorAmbientSkin", f.ambientSkin); material.SetVector("_ZZZStandardActorAmbientOther", f.ambientOther);
            for (int p = 0; p < 6; p++)
            {
                material.SetVector("_ZZZStandardPost" + PaletteNames[p], f.postPalette[p]);
                material.SetVector("_ZZZStandardSkin" + PaletteNames[p], f.skinPalette[p]);
            }
        }

        static Color Expected(Scenario f, Triangle triangle, Camera camera, Vector3 weights, Report report, int wrongAlternative = 0)
        {
            Vector3 position = Interpolate(triangle.positions, weights), geometric = Interpolate(triangle.normals, weights);
            Vector3 tangent = Interpolate(triangle.tangents, weights), bitangent = Interpolate(triangle.bitangents, weights);
            float nx = (Mathf.Clamp01(f.light.r) * 2f - 1.00399995f) * f.bumpScale;
            float ny = (Mathf.Clamp01(f.light.g) * 2f - 1.00399995f) * f.bumpScale;
            float nz = Mathf.Sqrt(1f - Mathf.Min(1f, nx * nx + ny * ny));
            Vector3 normal = (nx * tangent + ny * bitangent + nz * geometric).normalized;
            Vector3 view = camera.transform.position - position; float cameraDistance = view.magnitude; view /= cameraDistance;
            float alpha = 0f, alphaWeight = 0f, blueFlag = 0f, control = 0f, blue = 0f;
            for (int v = 0; v < 3; v++)
            {
                Color color = triangle.colors[v];
                bool flag = (((uint)(color.b * 255f + .5f)) & 32u) != 0u;
                control += (1f - f.actor8_13_EntityY_PackedW.y * color.a) * weights[v];
                alphaWeight += (flag ? 0f : color.a) * weights[v]; blueFlag += (flag ? 1f : 0f) * weights[v];
                alpha += color.a * weights[v]; blue += color.b * weights[v];
            }
            if (wrongAlternative == 1)
            {
                bool flag = (((uint)(blue * 255f + .5f)) & 32u) != 0u;
                alphaWeight = flag ? 0f : alpha; blueFlag = flag ? 1f : 0f;
            }
            if (wrongAlternative == 2) control = 1f;
            Vector3 additional = wrongAlternative == 3 ? Vector3.zero : Interpolate(triangle.additional, weights);
            int region = Mathf.Max(0, 4 - Mathf.FloorToInt(5f * Mathf.Clamp01(f.materialData.r)));
            bool skin = region == f.skinMaterialID;
            var palette = skin ? f.skinPalette : f.postPalette;
            var input = new ZZZStandardCompositionChecks.Input
            {
                positionAndRadius = V4(position, f.actorPositionRadius.w),
                actorPositionAndAlpha = new Vector4(f.actorPositionRadius.x, f.actorPositionRadius.y, f.actorPositionRadius.z, f.tint.a),
                actorColorAnd7 = f.actorColor7,
                avatarColorAnd8 = new Vector4(f.avatar.x, f.avatar.y, f.avatar.z, f.actor8_13_EntityY_PackedW.x),
                gradientShape = f.gradientShape, gradientColor = f.gradientColor,
                shadowSamples = new Vector4(f.shadowState.z, f.shadowState.w, f.shadowState.x, f.shadowState.y),
                shadowSettings = new Vector4(f.avatar.w, f.receiveShadows, f.actor8_13_EntityY_PackedW.z, f.actor8_13_EntityY_PackedW.w),
                rampUpperControl = new Vector4(0f, 0f, 0f, control),
                shallowAndSkin = V4(XYZ(f.shallow[region].linear), skin ? 1f : 0f), shadowColor = f.shadow[region].linear,
                paletteShallow = palette[0], paletteShallowFade = palette[1], paletteShadow = palette[2],
                paletteFront = palette[3], paletteSSS = palette[4], paletteShadowFade = palette[5],
                albedoAndFlag = V4(XYZ(f.postColor), blueFlag), normalAndMetallic = V4(normal, f.metallic * Mathf.Clamp01(f.materialData.g)),
                geometricNormalAndBlackCanvas = V4(geometric, f.ambientBlackCanvas.w), lightAndEmission = new Vector4(0f, 0f, 0f, f.emission),
                localSpecular = V4(XYZ(f.specular[region]), Mathf.Clamp01(f.materialData.b)),
                ambientAndRangeLow = V4(XYZ(f.ambientBlackCanvas), f.tonemap.x), additionalAndRangeHigh = V4(additional, f.tonemap.y),
                actorAmbientSkin = f.ambientSkin, actorAmbientOther = f.ambientOther, emissionColor = f.emissionColor[region],
                auxiliaryAndMask = new Vector4(Mathf.Clamp01(f.auxiliary.r), Mathf.Clamp01(f.auxiliary.g), Mathf.Clamp01(f.auxiliary.b), f.useMatcapMask),
                decolorizationAndOverride = new Vector4(f.decolorization.x, f.decolorization.y, f.overrideAmount, 0f),
                overrideColor = f.overrideColor,
                aggregateViewAndDistance = V4(view, cameraDistance),
                aggregateControls = new Vector4(Mathf.Clamp01(f.light.b) * 2f - 1f, f.smooth[region], f.glossiness, f.shape[region]),
                aggregateAvailability = new Vector4(63f, 0f, 0f, 0f)
            };
            var result = ZZZStandardCompositionChecks.AggregateReference(input, alphaWeight, true, f.specularIntensity,
                f.softness[region], f.range[region], f.toon[region], f.modelSize[region], f.shadowFade);
            Color expected = new Color(result.aggregateColor.x, result.aggregateColor.y, result.aggregateColor.z, 1f);
            if (report != null)
            {
                report.hdrOutputObserved |= Mathf.Max(expected.r, expected.g, expected.b) > 1f;
                report.specularOverflowObserved |= Mathf.Max(result.aggregateOverflow.x, result.aggregateOverflow.y, result.aggregateOverflow.z) > .01f;
            }
            return expected;
        }

        static Result CheckTriangle(Report report, string name, Camera camera, Triangle triangle, Color[] pixels, Func<Vector3, Color> expected,
            bool status = false, Func<Vector3, Color> wrongBlue = null, Func<Vector3, Color> constantJ = null,
            Func<Vector3, Color> noAdditional = null, bool hair = false)
        {
            var result = new Result { fixture = name, perspective = !camera.orthographic, statusDiagnostic = status };
            var projected = triangle.positions.Select(vertex => Project(camera, vertex)).ToArray();
            for (int y = 0; y < Size; y += 2) for (int x = 0; x < Size; x += 2)
            {
                int worldY = report.readbackRowsIncreaseWithWorldY ? y : Size - 1 - y;
                var ndc = new Vector2(2f * (x + .5f) / Size - 1f, 2f * (worldY + .5f) / Size - 1f);
                Vector3 screen = Barycentric(ndc, projected[0], projected[1], projected[2]);
                bool inside = screen.x > .04f && screen.y > .04f && screen.z > .04f;
                bool outside = screen.x < -.04f || screen.y < -.04f || screen.z < -.04f;
                Color actual = pixels[y * Size + x];
                if (outside && Covered(actual)) result.coverageMismatches++;
                if (!inside) continue;
                Vector3 weights = new Vector3(screen.x / projected[0].w, screen.y / projected[1].w, screen.z / projected[2].w);
                weights /= weights.x + weights.y + weights.z;
                // The native float flag has a real .5 branch. Exclude its narrow
                // raster precision boundary from color comparison, not coverage.
                if (!status && Mathf.Abs(weights.y - .5f) < .0001f) { result.excludedBlueThresholdPixels++; continue; }
                Color reference = expected(weights);
                Compare(result, actual, reference, status);
                if (wrongBlue != null && MaxError(reference, wrongBlue(weights)) > .005f) result.distinguishesPixelBlueDecode++;
                if (constantJ != null && MaxError(reference, constantJ(weights)) > .005f) result.distinguishesConstantJ++;
                if (noAdditional != null && MaxError(reference, noAdditional(weights)) > .005f) result.distinguishesMissingAdditionalLight++;
                if (hair)
                {
                    Color premultiplied = reference; premultiplied.r *= reference.a; premultiplied.g *= reference.a; premultiplied.b *= reference.a;
                    if (MaxError(reference, premultiplied) > .005f) result.distinguishesPremultipliedHair++;
                }
            }
            result.passed = result.comparedPixels > 100 && result.coverageMismatches == 0 && result.nonFinitePixels == 0 && result.maximumNormalizedError <= 1f;
            report.results.Add(result);
            if (!result.passed) throw new InvalidOperationException(name + ": error=" + result.maximumAbsoluteError + ", normalized=" + result.maximumNormalizedError + ", coverage=" + result.coverageMismatches + ", nonfinite=" + result.nonFinitePixels);
            return result;
        }

        static void Compare(Result result, Color actual, Color expected, bool status)
        {
            result.comparedPixels++;
            if (!Covered(actual)) result.coverageMismatches++;
            if (!Finite(actual) || !Finite(expected)) { result.nonFinitePixels++; return; }
            float absolute = MaxError(actual, expected), normalized = 0f;
            for (int c = 0; c < 4; c++)
            {
                float difference = Mathf.Abs(actual[c] - expected[c]);
                float value = status ? (difference == 0f ? 0f : float.MaxValue) : difference / (AbsoluteTolerance + RelativeTolerance * Mathf.Abs(expected[c]));
                normalized = Mathf.Max(normalized, value);
            }
            result.maximumNormalizedError = Mathf.Max(result.maximumNormalizedError, normalized);
            if (absolute > result.maximumAbsoluteError) { result.maximumAbsoluteError = absolute; result.maximumErrorActual = actual; result.maximumErrorExpected = expected; }
        }
        static Triangle MakeTriangle(Camera camera, bool perspective, bool reverse, List<UnityEngine.Object> owned)
        {
            var ndc = new[] { new Vector2(-.82f, -.72f), new Vector2(.84f, -.55f), new Vector2(-.18f, .86f) };
            float[] depths = perspective ? new[] { 1.5f, 2.4f, 4f } : new[] { 2f, 2f, 2f };
            var triangle = new Triangle
            {
                positions = new Vector3[3],
                normals = new[] { new Vector3(0f, -.4f, -.9165151f).normalized, new Vector3(.25f, -.35f, -.9027735f).normalized, new Vector3(-.15f, -.55f, -.8215838f).normalized },
                tangents = Enumerable.Repeat(Vector3.right, 3).ToArray(), bitangents = new Vector3[3],
                additional = new[] { new Vector3(.02f, .19f, .41f), new Vector3(.63f, .07f, .14f), new Vector3(.11f, .52f, .03f) },
                colors = new[] { new Color(.11f, .71f, 31f / 255f, .16f), new Color(.82f, .21f, 32f / 255f, .91f), new Color(.37f, .53f, 64f / 255f, .47f) }
            };
            for (int v = 0; v < 3; v++)
            {
                float scale = perspective ? depths[v] * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) : camera.orthographicSize;
                triangle.positions[v] = new Vector3(ndc[v].x * scale, ndc[v].y * scale, depths[v] - 3f);
                triangle.bitangents[v] = Vector3.Cross(triangle.normals[v], triangle.tangents[v]);
            }
            var mesh = Own(owned, new Mesh { vertices = triangle.positions, normals = triangle.normals, colors = triangle.colors });
            mesh.tangents = triangle.tangents.Select(tangent => V4(tangent, 1f)).ToArray();
            mesh.uv = Enumerable.Repeat(new Vector2(.31f, .67f), 3).ToArray();
            mesh.SetUVs(5, triangle.additional.ToList());
            mesh.triangles = reverse ? new[] { 0, 2, 1 } : new[] { 0, 1, 2 }; mesh.RecalculateBounds(); triangle.mesh = mesh;
            return triangle;
        }
        static Mesh Quad(bool reverse)
        {
            var mesh = new Mesh { vertices = new[] { new Vector3(-1f, -1f), new Vector3(-.5f, -1f), new Vector3(-.5f, -.5f), new Vector3(-1f, -.5f) } };
            mesh.normals = Enumerable.Repeat(Vector3.back, 4).ToArray(); mesh.tangents = Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), 4).ToArray();
            mesh.colors = Enumerable.Repeat(Color.white, 4).ToArray(); mesh.uv = Enumerable.Repeat(Vector2.zero, 4).ToArray();
            mesh.SetUVs(5, Enumerable.Repeat(Vector3.zero, 4).ToList());
            mesh.triangles = reverse ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateBounds(); return mesh;
        }
        static Color[] Draw(Camera camera, Mesh mesh, Material material, int pass)
        {
            var previous = RenderTexture.active;
            var savedView = Shader.GetGlobalMatrix("unity_MatrixV"); var savedProjection = Shader.GetGlobalMatrix("glstate_matrix_projection");
            string[] globalNames = { "_WorldSpaceCameraPos", "_MainLightPosition", "_MainLightColor", "unity_LightData" };
            var savedGlobals = globalNames.Select(Shader.GetGlobalVector).ToArray(); var savedKeywords = LightingKeywords.Select(Shader.IsKeywordEnabled).ToArray();
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
            var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
            var commands = new CommandBuffer { name = "ZZZ Standard production supplied Forward validation" };
            try
            {
                target.Create(); commands.SetRenderTarget(target); commands.SetViewport(new Rect(0f, 0f, Size, Size)); commands.ClearRenderTarget(true, true, Clear);
                // CommandBuffer performs the API projection conversion itself.
                commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
                commands.SetGlobalVector("_WorldSpaceCameraPos", V4(camera.transform.position, 1f));
                commands.SetGlobalVector("_MainLightPosition", new Vector4(0f, 0f, -1f, 0f)); commands.SetGlobalVector("_MainLightColor", Vector4.one);
                commands.SetGlobalVector("unity_LightData", new Vector4(0f, 0f, 1f, 0f));
                foreach (string keyword in LightingKeywords) commands.DisableShaderKeyword(keyword);
                commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, pass); Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); readback.Apply(false, false); return readback.GetPixels();
            }
            finally
            {
                Shader.SetGlobalMatrix("unity_MatrixV", savedView); Shader.SetGlobalMatrix("glstate_matrix_projection", savedProjection);
                for (int i = 0; i < globalNames.Length; i++) Shader.SetGlobalVector(globalNames[i], savedGlobals[i]);
                for (int i = 0; i < LightingKeywords.Length; i++) if (savedKeywords[i]) Shader.EnableKeyword(LightingKeywords[i]); else Shader.DisableKeyword(LightingKeywords[i]);
                RenderTexture.active = previous; commands.Release(); target.Release(); UnityEngine.Object.DestroyImmediate(readback); UnityEngine.Object.DestroyImmediate(target);
            }
        }
        static void PinEvidence(Report report)
        {
            report.productionShaderSha256 = Hash(PackageDisk + "ZZZCharacter.shader");
            report.productionBindingSha256 = Hash(PackageDisk + "Includes/ZZZStandardMaterialBindings.hlsl");
            report.compositionOracleSha256 = Hash("D:/Unity_Fork/HoShader/Tests~/ZZZ_URP/Editor/Source~/ZZZStandardCompositionChecks.cs");
            Pin(report, "fragment_DX11PixelSM50_03665.dxbc", "746cc55f9b3b2d4de72e42d12eaea862d9ba8cc7ea6c6500d1587a76c0ed5a78");
            Pin(report, "fragment_DX11PixelSM50_03665.parameters.json", "f8962395c4268c15fa2b9c46abfc21bd4142ecbd19171e7425d06a5726b84b4d");
            Pin(report, "fragment_DX11PixelSM50_03669.dxbc", "0d1eb23e4422e55bd66e52b1a2c373b383740fadde882eb69937d4550f172b82");
            Pin(report, "fragment_DX11PixelSM50_03669.parameters.json", "467c4e0365fdf059ecfe67092492aba86f72270b6edfb0ada9af773b009cbe40");
            Pin(report, "vertex_DX11VertexSM50_00065.dxbc", "01bab6897692d5ba4b63b29dd7ebd74d66ba50d673d68036ab68195f5e4841a3");
            Pin(report, "vertex_DX11VertexSM50_00065.parameters.json", "c435eb949c64ff78c58c7054a4d6dabb59713e8beb4d281c467cf208c036264d");
        }
        static void Pin(Report report, string name, string expected)
        {
            string path = NativeStem + name, actual = Hash(path);
            report.evidence.Add(new Evidence { path = path, sha256 = actual });
            if (actual != expected) throw new InvalidDataException("Pinned installed Standard source changed: " + name);
        }
        static Texture2D Texture(Color value)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(Enumerable.Repeat(value, 4).ToArray()); texture.Apply(false, false); return texture;
        }
        static Color Diagnostic(Scenario scenario)
        {
            Color linear = scenario.tint.linear;
            return new Color(scenario.diffuse.r * linear.r, scenario.diffuse.g * linear.g, scenario.diffuse.b * linear.b, 1f);
        }
        static Vector4 Project(Camera camera, Vector3 vertex)
        {
            Vector4 clip = camera.projectionMatrix * camera.worldToCameraMatrix * V4(vertex, 1f);
            return new Vector4(clip.x / clip.w, clip.y / clip.w, clip.z / clip.w, clip.w);
        }
        static Vector3 Barycentric(Vector2 p, Vector4 a, Vector4 b, Vector4 c)
        {
            float denominator = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
            float x = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / denominator;
            float y = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / denominator;
            return new Vector3(x, y, 1f - x - y);
        }
        static Vector3 Interpolate(Vector3[] values, Vector3 weights) => values[0] * weights.x + values[1] * weights.y + values[2] * weights.z;
        static Vector3 XYZ(Vector4 value) => new Vector3(value.x, value.y, value.z);
        static Vector3 XYZ(Color value) => new Vector3(value.r, value.g, value.b);
        static Vector4 V4(Vector3 value, float w = 0f) => new Vector4(value.x, value.y, value.z, w);
        static bool Covered(Color value) => value.r > -4096f;
        static bool Finite(Color value) => !float.IsNaN(value.r) && !float.IsInfinity(value.r) && !float.IsNaN(value.g) && !float.IsInfinity(value.g) && !float.IsNaN(value.b) && !float.IsInfinity(value.b) && !float.IsNaN(value.a) && !float.IsInfinity(value.a);
        static float MaxError(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b), Mathf.Abs(a.a - b.a));
        static T Own<T>(List<UnityEngine.Object> owned, T value) where T : UnityEngine.Object { value.hideFlags = HideFlags.HideAndDontSave; owned.Add(value); return value; }
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif
