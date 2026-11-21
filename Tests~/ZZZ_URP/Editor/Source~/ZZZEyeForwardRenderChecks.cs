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
    // Production Eye Forward fixtures. The complete scalar material/fog oracle is
    // the independently qualified compute reference, not a second GPU helper.
    public static class ZZZEyeForwardRenderChecks
    {
        const string Root = "D:/Unity_Fork/HoShader/";
        const string ShaderAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string ShaderDisk = Root + "ZZZ_URP/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string IncludeRoot = Root + "ZZZ_URP/Runtime/Shaders/Character/Includes/";
        const string Output = "D:/ZZZ_unpack/work/material-validation/eye-forward-render-report.json";
        const string NativeRoot = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/miHoYo_Character_NapAvatarStandardEye__7755011506878469506__sub00_pass00_CharacterOpaqueEye_";
        const string NativeState = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v6-state-names/shaders/miHoYo_Character_NapAvatarStandardEye__7755011506878469506.json";
        const string NativeMaterial = "D:/ZZZ_unpack/extracted/3.3.0/XiaoZhao/native-run-03/materials/MAT_XiaoZhao_Eye__-8610434631538594152__7765E064181C.json";
        const int Size = 256, MapSize = 8;
        const float AbsoluteTolerance = .0005f, RelativeTolerance = .00003f;
        static readonly Color Clear = new Color(-8192f, -8192f, -8192f, -8192f);
        static readonly string[] Keywords = { "FOG_LINEAR", "FOG_EXP", "FOG_EXP2", "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE", "_MAIN_LIGHT_SHADOWS_SCREEN", "_SHADOWS_SOFT" };
        static readonly string[] PaletteNames = { "ShallowTint", "ShallowFadeTint", "ShadowTint", "ShadowFadeTint", "FrontTint", "SssTint" };

        [Serializable] sealed class Evidence { public string path, sha256; }
        [Serializable] sealed class Result
        {
            public string fixture;
            public int debugMode, comparedPixels, coverageMismatches, nonFinitePixels, excludedDecodeBoundaryPixels;
            public int maximumErrorPixelX, maximumErrorPixelY;
            public int distinguishesPsRouting, distinguishesRepeatedLookup, distinguishesWrongFogAlpha, distinguishesDroppedAdditional, distinguishesPsLookup;
            public bool perspective, nativeBlend, passed;
            public float maximumAbsoluteError, maximumNormalizedError;
            public float maximumWrongFogAlphaDisagreement;
            public Color maximumErrorActual, maximumErrorExpected;
            public Color firstComparedActual, firstComparedExpected;
        }
        [Serializable] sealed class Report
        {
            public int schemaVersion = 1, rendererFeatures, qualifiedNativeMask = 0, rasterFixtures, maskFixtures, nativeBlendFixtures, domainFixtures;
            public string status = "running", createdAtUtc, unityVersion, graphicsApi, failure;
            public bool readbackRowsIncreaseWithWorldY, reversedWindingIsFrontFacing;
            public string scope = "Actual production Eye supplied-value Forward pass, independent scalar Eye composition/fog/weather oracle and native saved separate blending. Covers VS integer LUT decode/interpolation, bit16/UV/angle routing, geometric normal and additional-light interpolation, native Color upload types, all missing group bits, local source rejection, final premultiplication and alpha. Synthetic provided values never qualify native producers; native capture/build pixel parity, sample-frequency MSAA and external producer recovery remain unqualified.";
            public string nativeBlend = "Saved RGB One/OneMinusSrcAlpha (1/10), alpha OneMinusDstAlpha/One (8/1), native back culling, ZWrite0. Raw/status/debug cases use One/Zero RGB and alpha to read pass output before blending.";
            public string routeCoverage = "Object angle is uniform per draw, so simply moving an algebraically identical sign decision to PS cannot be distinguished by no-MSAA images. Fixtures distinguish the incorrect per-pixel actorPosition-P angle, interpolated BLUE decoding and LUT reloading, and include rotation/nonuniform scale to detect matrix transposition.";
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance;
            public int d3dRasterSubpixelBits = 8, d3dBilinearFractionBits = 8;
            public string rasterPrecision = "8-bit viewport vertex snapping is validated by raw route/LUT readback. Rounded 8-bit bilinear weights model filter precision; adjacent filter-bucket boundary selection is not fully closed. The remaining texture readback residual is tested under the unchanged absolute .0005 plus relative .00003 threshold, not asserted bit-exact filtering.";
            public Color serializedTint, linearTint, serializedOverride, uploadedHdrOverride;
            public PaletteSentinel frontSssSentinel = new PaletteSentinel();
            public FogAlphaWitness allLayersFogAlphaWitness = new FogAlphaWitness();
            public FogAlphaWitness isolatedFogAlphaWitness = new FogAlphaWitness();
            public List<Evidence> sources = new List<Evidence>();
            public List<Result> results = new List<Result>();
        }
        [Serializable] sealed class PaletteSentinel
        {
            public string source = "Eye PS480 asm506 FrontTint*currentWeights.sss + asm507 SssTint*currentWeights.front. Red Front/blue Sss, zero other palettes and ambient; angle .575 activates only the blue source.";
            public int comparedPixels, nonFinitePixels;
            public float independentlyCalculatedAngle, minimumBlue = float.MaxValue, maximumAbsoluteRed, maximumAbsoluteGreen;
            public bool passed;
        }
        [Serializable] sealed class FogAlphaWitness
        {
            public float mainLightAlpha, wrongAvatarAlpha, minimumTransmission = 1f, maximumScattering, maximumOutputDisagreement;
            public string scope = "Independent scalar fog diagnostics and complete production output comparison. Later height/radial/override layers may replace or attenuate the base scattering that consumes MainLightColor.a.";
        }
        internal sealed class Scenario
        {
            public Color diffuse = new Color(.31f, .59f, .83f, .43f), post = new Color(.74f, .36f, 1.21f, .07f);
            public Color tint = new Color(1.16f, .73f, .54f, .67f), shallow = new Color(.56f, .78f, .46f, .12f), shadow = new Color(.27f, .37f, .68f, .91f);
            public Vector4 overrideColor = new Vector4(1.23f, .41f, .79f, .58f), decolorization = new Vector4(.87f, 1.06f, 0f, 0f);
            public float smoothness = .13f, fade = .74f, receive = .83f, overrideAmount = .11f, weather = .47f;
            public Vector4 actorPositionRadius = new Vector4(.83f, .9f, .24f, 4.8f), actorColor7 = new Vector4(1.18f, .73f, 1.42f, .71f);
            public Vector4 actorOther = new Vector4(.84f, .36f, .67f, .19f), avatar = new Vector4(.53f, .92f, .68f, .76f);
            public Vector4 gradientShape = new Vector4(.21f, -.17f, .13f, .08f), gradientColor = new Vector4(.68f, .91f, 1.13f, .29f);
            public Vector4 ambientBlack = new Vector4(.08f, .13f, .04f, 0f), ambientOther = new Vector4(.11f, .06f, .17f, 0f);
            public Vector4 tonemap = new Vector4(.23f, 2.1f, 0f, 0f), shadowState = new Vector4(1f, 1f, .63f, -.28f);
            public Vector4 middle = Vector4.zero, fogLight = new Vector4(.28f, .79f, -.36f, .31f);
            public Vector4[] palette = new Vector4[6], fog = new Vector4[16];
            public bool blackLookup, noFog;
        }
        sealed class Triangle
        {
            public Mesh mesh; public Matrix4x4 model;
            public Vector3[] world, normals, additional;
            public Vector2[] uv, uv3;
            public Color[] colors;
        }
        struct Surface
        {
            public Vector3 position, normal, additional;
            public Vector2 uv;
            public Vector4 lookup, routing;
            public Vector4 lightmap;
            public float receiver;
            public bool stable;
        }

        [MenuItem("HoShader/ZZZ/Validate Production Eye Supplied Forward")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion, graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            var owned = new List<UnityEngine.Object>();
            try
            {
                PinEvidence(report);
                Require(QualitySettings.activeColorSpace == ColorSpace.Linear, "Eye fixture requires Linear Color uploads.");
                Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Pinned Eye raster validation requires Direct3D11.");
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; Require(pipeline, "Pinned URP project is required.");
                foreach (var renderer in pipeline.rendererDataList) if (renderer) report.rendererFeatures += renderer.rendererFeatures.Count;
                Require(report.rendererFeatures == 0, "Eye fixture requires zero Renderer Features.");
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderAsset); Require(shader && !ShaderUtil.ShaderHasError(shader), "Production Character shader must compile.");
                var material = Own(owned, new Material(shader)); int pass = material.FindPass("ForwardLitCandidate"); Require(pass >= 0, "Production Forward pass missing.");
                var cameraObject = Own(owned, new GameObject("ZZZ Eye supplied Forward fixture camera", typeof(Camera)));
                var camera = cameraObject.GetComponent<Camera>(); camera.enabled = false; camera.transform.position = new Vector3(0f, 0f, -3.5f);
                camera.orthographic = true; camera.orthographicSize = 1f; camera.aspect = 1f; camera.fieldOfView = 60f; camera.nearClipPlane = .1f; camera.farClipPlane = 15f;
                var initial = MakeScenario(); Bind(material, initial, owned);
                report.serializedTint = initial.tint; report.linearTint = initial.tint.linear; report.serializedOverride = initial.overrideColor; report.uploadedHdrOverride = initial.overrideColor;
                material.SetFloat("_ZZZEyeValueDebug", 1f);
                var probes = new[] { Own(owned, Corner(false)), Own(owned, Corner(true)) };
                var probePixels = probes.Select(mesh => Draw(camera, mesh, Matrix4x4.identity, material, pass)).ToArray();
                bool front0 = probePixels[0].Any(Covered), front1 = probePixels[1].Any(Covered); Require(front0 != front1, "Back culling did not establish a unique front winding.");
                report.reversedWindingIsFrontFacing = front1;
                var coveredProbe = probePixels[front1 ? 1 : 0];
                bool lower = Covered(coveredProbe[(Size / 8) * Size + Size / 8]), upper = Covered(coveredProbe[(Size - Size / 8 - 1) * Size + Size / 8]);
                Require(lower != upper && !Covered(coveredProbe[(Size / 8) * Size + Size - Size / 8 - 1]), "Corner coverage did not establish readback Y orientation.");
                report.readbackRowsIncreaseWithWorldY = lower;

                foreach (bool perspective in new[] { false, true }) foreach (bool transformed in new[] { false, true }) foreach (bool positiveAngle in new[] { false, true })
                {
                    camera.orthographic = !perspective;
                    Matrix4x4 model = transformed ? Matrix4x4.TRS(new Vector3(.13f, -.21f, .17f), Quaternion.Euler(27f, -34f, 19f), new Vector3(1.37f, .71f, 1.62f)) : Matrix4x4.identity;
                    var triangle = MakeTriangle(camera, model, perspective, front1, owned);
                    var scenario = MakeScenario(); scenario.actorPositionRadius.z = positiveAngle ? -1.7f : .24f;
                    Bind(material, scenario, owned);
                    string fixture = (perspective ? "perspective" : "orthographic") + (transformed ? "-rotated-nonuniform" : "-identity") + (positiveAngle ? "-actor-negativeZ" : "-actor-positiveZ");
                    foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 0 })
                    {
                        material.SetFloat("_ZZZEyeValueDebug", mode);
                        bool witnesses = !transformed && !positiveAngle && mode == 0;
                        var result = Check(report, fixture + "-debug" + mode, mode, camera, triangle, scenario,
                            Draw(camera, triangle.mesh, model, material, pass), surface => Expected(scenario, surface, camera, mode), mode == 1,
                            witnesses ? (Func<Surface, Color>)(surface => Expected(scenario, WrongSurface(scenario, triangle, surface, 1), camera, 0)) : null,
                            witnesses ? surface => Expected(scenario, WrongSurface(scenario, triangle, surface, 2), camera, 0) : null,
                            witnesses ? surface => WrongFogAlpha(scenario, surface, camera, report.allLayersFogAlphaWitness) : null,
                            witnesses ? surface => Expected(scenario, WrongSurface(scenario, triangle, surface, 3), camera, 0) : null,
                            witnesses ? surface => Expected(scenario, WrongSurface(scenario, triangle, surface, 4), camera, 0) : null);
                        if (witnesses) Require(result.distinguishesPsRouting > 100 && result.distinguishesRepeatedLookup > 100 && result.distinguishesDroppedAdditional > 100 && result.distinguishesPsLookup > 100,
                            "Eye witness fixtures do not distinguish incorrect PS routing/LUT/additional operations.");
                        report.rasterFixtures++;
                    }
                }

                camera.orthographic = false;
                var stateTriangle = MakeTriangle(camera, Matrix4x4.identity, true, front1, owned);
                ValidateFogAlphaWitness(report, camera, stateTriangle, material, pass, owned);
                ValidatePaletteSentinel(report, camera, material, pass, front1, owned);
                ValidateMissingAndDomain(report, camera, stateTriangle, material, pass, owned);
                ValidateNativeBlend(report, camera, stateTriangle, material, pass, owned);
                ValidateZerosAndCandidate(report, camera, stateTriangle, material, pass, owned);
                Require(!ShaderUtil.ShaderHasError(shader), "Production shader compilation failed during Eye fixtures.");
                Require(material.GetFloat("_ZZZEyeQualifiedMask") == 0f, "Synthetic fixtures must never qualify a native producer.");
                report.status = "passed-eye-supplied-forward-render-validation";
            }
            catch (Exception error) { report.status = "failed"; report.failure = error.ToString(); throw; }
            finally
            {
                for (int i = owned.Count - 1; i >= 0; i--) if (owned[i]) UnityEngine.Object.DestroyImmediate(owned[i]);
                Directory.CreateDirectory(Path.GetDirectoryName(Output)); File.WriteAllText(Output, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_EYE_FORWARD_RENDER " + report.status + " fixtures=" + report.results.Count);
        }

        static void ValidateFogAlphaWitness(Report report, Camera camera, Triangle triangle, Material material, int pass, List<UnityEngine.Object> owned)
        {
            var scenario = MakeScenario(); scenario.weather = 1f;
            scenario.fog[0] = new Vector4(.34f, 2.2f, 1.4f, 25f);
            scenario.fog[1] = new Vector4(.25f, .7f, 2.1f, .83f);
            scenario.fog[2] = new Vector4(.17f, 3.1f, .9f, 0f);
            // Isolate the native base extinction/scattering that actually uses
            // MainLightColor.a. The later fog layers have their own color sources
            // and attenuate/replace this contribution; do not weaken the check.
            scenario.fog[4].w = 0f; scenario.fog[6].x = 0f;
            scenario.fog[11].x = scenario.fog[11].y = 0f; scenario.fog[12].x = 0f;
            Bind(material, scenario, owned);
            var result = Check(report, "isolated-base-fog-main-alpha-versus-avatar-alpha", 0, camera, triangle, scenario,
                Draw(camera, triangle.mesh, triangle.model, material, pass), surface => Expected(scenario, surface, camera, 0),
                false, null, null, surface => WrongFogAlpha(scenario, surface, camera, report.isolatedFogAlphaWitness));
            Require(result.distinguishesWrongFogAlpha > 100 && report.isolatedFogAlphaWitness.minimumTransmission < .9f
                && report.isolatedFogAlphaWitness.maximumScattering > .01f, "Isolated native base-fog alpha witness did not produce visible extinction/scattering and a distinct wrong-alpha result.");
            report.rasterFixtures++;
        }

        static void ValidatePaletteSentinel(Report report, Camera camera, Material material, int pass, bool reverse, List<UnityEngine.Object> owned)
        {
            var s = MakeScenario();
            s.actorPositionRadius = new Vector4(0f, 0f, -2f, 100f); s.actorColor7 = new Vector4(.8f, .8f, .8f, 1f);
            s.actorOther = new Vector4(1f, 1f, 0f, 0f); s.avatar = new Vector4(.8f, .8f, .8f, 1f);
            s.tint = Color.white; s.post = Color.white; s.diffuse = Color.white; s.shallow = Color.white; s.shadow = Color.white;
            s.smoothness = .05f; s.gradientShape = Vector4.zero; s.ambientBlack = Vector4.zero; s.ambientOther = Vector4.zero;
            s.shadowState = new Vector4(0f, 0f, 1f, 0f); s.tonemap = new Vector4(100f, 200f, 0f, 0f);
            s.decolorization = new Vector4(1f, 1f, 0f, 0f); s.overrideAmount = 0f; s.noFog = true; s.weather = 1f;
            for (int p = 0; p < 6; p++) s.palette[p] = Vector4.zero;
            s.palette[4] = new Vector4(1f, 0f, 0f, 0f); s.palette[5] = new Vector4(0f, 0f, 1f, 0f);
            Matrix4x4 model = Matrix4x4.Rotate(Quaternion.Euler(13.5f, 0f, 0f));
            var triangle = MakeTriangle(camera, model, true, reverse, owned);
            triangle.colors = Enumerable.Repeat(new Color(0f, 0f, 16f / 255f, .27f), 3).ToArray(); triangle.mesh.colors = triangle.colors;
            triangle.additional = Enumerable.Repeat(Vector3.zero, 3).ToArray(); triangle.mesh.SetUVs(5, triangle.additional.ToList());
            triangle.mesh.normals = Enumerable.Repeat(model.transpose.MultiplyVector(Vector3.back).normalized, 3).ToArray();
            Bind(material, s, owned); material.SetTexture("_LightTex", Own(owned, Solid(new Color(.5f, .5f, 0f, 1f))));
            var lookup = new Texture2D(16, 16, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            lookup.SetPixels32(Enumerable.Repeat(new Color32(128, 128, 128, 255), 256).ToArray()); lookup.Apply(false, false);
            material.SetTexture("_EyeColorMap", Own(owned, lookup));
            Color[] pixels = Draw(camera, triangle.mesh, model, material, pass);
            var projected = triangle.world.Select(p => Project(camera, p)).ToArray();
            var sentinel = report.frontSssSentinel; sentinel.independentlyCalculatedAngle = VertexAngle(s, model, Vector3.zero).x;
            Require(Mathf.Abs(sentinel.independentlyCalculatedAngle - .575f) < .0001f, "Palette sentinel did not establish its native angle.");
            for (int y = 0; y < Size; y += 2) for (int x = 0; x < Size; x += 2)
            {
                int worldY = report.readbackRowsIncreaseWithWorldY ? y : Size - 1 - y;
                Vector3 w = Barycentric(new Vector2(2f * (x + .5f) / Size - 1f, 2f * (worldY + .5f) / Size - 1f), projected[0], projected[1], projected[2]);
                if (w.x <= .045f || w.y <= .045f || w.z <= .045f) continue;
                Color value = pixels[y * Size + x]; sentinel.comparedPixels++;
                if (!Finite(value)) { sentinel.nonFinitePixels++; continue; }
                sentinel.minimumBlue = Mathf.Min(sentinel.minimumBlue, value.b);
                sentinel.maximumAbsoluteRed = Mathf.Max(sentinel.maximumAbsoluteRed, Mathf.Abs(value.r));
                sentinel.maximumAbsoluteGreen = Mathf.Max(sentinel.maximumAbsoluteGreen, Mathf.Abs(value.g));
            }
            // This source-order sentinel intentionally uses channel bounds rather
            // than the complete Palette CPU formula that could share a typo.
            sentinel.passed = sentinel.comparedPixels > 100 && sentinel.nonFinitePixels == 0 && sentinel.minimumBlue > .05f
                && sentinel.maximumAbsoluteRed < .00001f && sentinel.maximumAbsoluteGreen < .00001f;
            Require(sentinel.passed, "Native Front/Sss red-blue source-order sentinel failed.");
        }

        static void ValidateMissingAndDomain(Report report, Camera camera, Triangle triangle, Material material, int pass, List<UnityEngine.Object> owned)
        {
            var scenario = MakeScenario(); Bind(material, scenario, owned);
            var masks = new List<int> { 0 }; for (int bit = 0; bit < 10; bit++) masks.Add(1023 ^ (1 << bit)); masks.Add(1023);
            foreach (int mask in masks)
            {
                material.SetFloat("_ZZZEyeProvidedMask", mask); int missing = 1023 & ~mask;
                material.SetFloat("_ZZZEyeValueDebug", 1f);
                Check(report, "provided" + mask + "-qualified0-status", 1, camera, triangle, scenario, Draw(camera, triangle.mesh, triangle.model, material, pass),
                    surface => new Color(missing, 1023f, missing == 0 ? 1f : 0f, missing), true); report.maskFixtures++;
                if (missing == 0) continue;
                material.SetFloat("_ZZZEyeValueDebug", 0f);
                Check(report, "provided" + mask + "-premult-diagnostic", 0, camera, triangle, scenario, Draw(camera, triangle.mesh, triangle.model, material, pass), surface => Diagnostic(scenario)); report.maskFixtures++;
            }
            foreach (string local in new[] { "post", "lookup-flag", "lookup-size", "angle" })
            {
                scenario = MakeScenario(); Bind(material, scenario, owned); int missing;
                if (local == "post") { material.SetFloat("_ZZZStandardPostColorAvailable", 0f); missing = 1; }
                else if (local == "lookup-flag") { material.SetFloat("_ZZZEyeLookupAvailable", 0f); missing = 2; }
                else if (local == "lookup-size") { material.SetTexture("_EyeColorMap", Own(owned, Solid(new Color(.8f, .4f, .2f, .6f)))); missing = 2; }
                else { material.SetVector("_ZZZEyeMiddlePosition", scenario.actorPositionRadius); missing = 4; }
                material.SetFloat("_ZZZEyeValueDebug", 1f);
                Check(report, "local-" + local + "-provided1023-status", 1, camera, triangle, scenario, Draw(camera, triangle.mesh, triangle.model, material, pass), surface => new Color(missing, 1023f, 0f, missing), true); report.maskFixtures++;
                material.SetFloat("_ZZZEyeValueDebug", 0f);
                Check(report, "local-" + local + "-premult-diagnostic", 0, camera, triangle, scenario, Draw(camera, triangle.mesh, triangle.model, material, pass), surface => Diagnostic(scenario)); report.maskFixtures++;
            }
            foreach (int invalid in new[] { 0, 1, 2 })
            {
                scenario = MakeScenario();
                if (invalid == 0) scenario.tonemap.y = scenario.tonemap.x;
                if (invalid == 1) scenario.post.r = -.2f;
                if (invalid == 2) { scenario.fog[11].x = .1f; scenario.fog[11].z = scenario.fog[10].z; }
                Bind(material, scenario, owned); material.SetFloat("_ZZZEyeValueDebug", 1f);
                Check(report, "source-domain" + invalid + "-status", 1, camera, triangle, scenario, Draw(camera, triangle.mesh, triangle.model, material, pass), surface => new Color(0f, 1023f, 0f, 1024f), true); report.domainFixtures++;
                material.SetFloat("_ZZZEyeValueDebug", 0f);
                Check(report, "source-domain" + invalid + "-premult-diagnostic", 0, camera, triangle, scenario, Draw(camera, triangle.mesh, triangle.model, material, pass), surface => Diagnostic(scenario)); report.domainFixtures++;
            }
            scenario = MakeScenario(); Bind(material, scenario, owned); material.SetFloat("_ZZZEyeValueMode", 2f); material.SetFloat("_ZZZEyeValueDebug", 1f);
            Check(report, "unsupported-mode2-unavailable", 1, camera, triangle, scenario, Draw(camera, triangle.mesh, triangle.model, material, pass), surface => new Color(1023f, 1023f, 0f, 1023f), true); report.maskFixtures++;
        }

        static void ValidateNativeBlend(Report report, Camera camera, Triangle triangle, Material material, int pass, List<UnityEngine.Object> owned)
        {
            foreach (float alpha in new[] { 0f, .25f, .71f, 1f }) foreach (float materialAlpha in new[] { .19f, .83f })
            {
                var scenario = MakeScenario(); scenario.diffuse.a = alpha; scenario.tint.a = materialAlpha; Bind(material, scenario, owned);
                material.SetFloat("_SrcBlend", 1f); material.SetFloat("_DstBlend", 10f); material.SetFloat("_AlphaSrcBlend", 8f); material.SetFloat("_AlphaDstBlend", 1f);
                foreach (Color background in new[] { new Color(.13f, .27f, .41f, 0f), new Color(1.3f, .47f, .09f, .37f), new Color(.07f, .18f, .36f, 1f) })
                {
                    Check(report, "native-separate-blend-alpha" + alpha + "-materialA" + materialAlpha + "-dstA" + background.a, 0, camera, triangle, scenario,
                        Draw(camera, triangle.mesh, triangle.model, material, pass, background), surface => NativeBlend(Expected(scenario, surface, camera, 0), background), false, null, null, null, null, null, true);
                    report.nativeBlendFixtures++;
                }
            }
        }

        static void ValidateZerosAndCandidate(Report report, Camera camera, Triangle triangle, Material material, int pass, List<UnityEngine.Object> owned)
        {
            foreach (int zero in new[] { 0, 1, 2 })
            {
                var scenario = MakeScenario(); scenario.noFog = true; scenario.weather = 1f; scenario.overrideAmount = 0f; scenario.decolorization = new Vector4(1f, 1f, 0f, 0f);
                if (zero == 0) scenario.blackLookup = true;
                if (zero == 1) { scenario.post.r = scenario.post.g = scenario.post.b = 0f; }
                if (zero == 2) scenario.post.g = 0f;
                Bind(material, scenario, owned);
                Check(report, "positive-power-zero-color" + zero, 0, camera, triangle, scenario, Draw(camera, triangle.mesh, triangle.model, material, pass), surface => Expected(scenario, surface, camera, 0)); report.rasterFixtures++;
            }
            var candidate = MakeScenario(); Bind(material, candidate, owned);
            material.SetFloat("_ZZZEyeValueMode", 0f); material.SetFloat("_ZZZEyeValueDebug", 1f); material.SetFloat("_ZZZEyeLookupAvailable", 0f);
            material.SetFloat("_AmbientStrength", 0f); material.SetColor("_ShallowColor", Color.white); material.SetColor("_ShadowColor", Color.white); material.SetColor("_FrontColor", Color.white);
            Func<Surface, Color> expected = surface =>
            {
                Color raw = DiagnosticStraight(candidate); float alpha = raw.a * surface.lookup.w;
                return new Color(raw.r * surface.lookup.x * alpha, raw.g * surface.lookup.y * alpha, raw.b * surface.lookup.z * alpha, alpha);
            };
            Check(report, "mode0-candidate-control", 0, camera, triangle, candidate, Draw(camera, triangle.mesh, triangle.model, material, pass), expected);
            material.SetFloat("_ZZZEyeProvidedMask", 0f); material.SetFloat("_ZZZStandardPostColorAvailable", 0f);
            material.SetVector("_ZZZEyeFogMainLight", new Vector4(10f, 20f, 30f, 40f)); material.SetFloat("_ZZZEyeWeatherSaturation", .07f);
            Check(report, "mode0-supplied-values-ignored", 0, camera, triangle, candidate, Draw(camera, triangle.mesh, triangle.model, material, pass), expected);
        }

        internal static Scenario MakeScenario()
        {
            var s = new Scenario();
            for (int p = 0; p < 6; p++) s.palette[p] = new Vector4(.43f + p * .11f, .97f - p * .08f, .51f + p * .075f, .73f);
            // Deliberately visible extinction makes MainLightColor.a versus
            // Avatar alpha independently distinguishable after premultiplication.
            s.fog[0] = new Vector4(.34f, .43f, .61f, 8f); s.fog[1] = new Vector4(.25f, .39f, .48f, .83f); s.fog[2] = new Vector4(.17f, .46f, .37f, 0f); s.fog[3] = new Vector4(0f, 0f, .32f, 0f);
            s.fog[4] = new Vector4(.1f, .12f, .41f, .37f); s.fog[5] = new Vector4(20f, .16f, .53f, .58f); s.fog[6] = new Vector4(-2f, .09f, .62f, 0f); s.fog[7] = new Vector4(3f, 3f, .28f, 0f);
            s.fog[8] = new Vector4(.42f, .31f, .14f, .19f); s.fog[9] = new Vector4(.53f, .41f, 2.1f, 5f); s.fog[10] = new Vector4(.61f, .48f, -1f, 20f); s.fog[11] = new Vector4(.04f, .015f, 4f, 1f);
            s.fog[12] = new Vector4(1f, -1f, .34f, 0f); s.fog[13] = new Vector4(.87f, 4f, .42f, 0f); s.fog[14] = new Vector4(.71f, .91f, .54f, 0f); s.fog[15] = new Vector4(.67f, .075f, 0f, 0f);
            return s;
        }

        internal static void Bind(Material material, Scenario s, List<UnityEngine.Object> owned)
        {
            foreach (string name in new[] { "_ZZZEyeValueMode", "_ZZZEyeProvidedMask", "_ZZZEyeQualifiedMask", "_ZZZEyeLookupAvailable", "_ZZZEyeMiddlePosition", "_ZZZEyeFogMainLight", "_ZZZEyeFogRow186", "_ZZZEyeWeatherSaturation" })
                Require(material.HasProperty(name), "Eye production binding missing: " + name);
            material.DisableKeyword("_MATCAP_ON");
            foreach (string name in new[] { "_ZZZStandardInputs", "_ZZZStandardValueMode", "_ZZZStandardProvidedMask", "_ZZZStandardQualifiedMask", "_ZZZFaceEyeInputs", "_ZZZEyeDebug", "_ZZZDebugView", "_ZZZLightingDebug", "_ZZZEyeValueDebug", "_UseVertexColor", "_UseNormalMap", "_UseOverlayTex", "_DoubleSided", "_SymmetryUV", "_ZZZGlobalMipBias", "_SurfaceType" }) material.SetFloat(name, 0f);
            material.SetFloat("_ZZZEyeInputs", 1f); material.SetFloat("_ZZZEyeValueMode", 1f); material.SetFloat("_ZZZEyeProvidedMask", 1023f);
            material.SetFloat("_ZZZEyeQualifiedMask", 0f); material.SetFloat("_ZZZEyeLookupAvailable", 1f); material.SetFloat("_ZZZStandardPostColorAvailable", 1f);
            material.SetFloat("_Cull", 2f); material.SetFloat("_ZWrite", 0f); material.SetFloat("_SrcBlend", 1f); material.SetFloat("_DstBlend", 0f); material.SetFloat("_AlphaSrcBlend", 1f); material.SetFloat("_AlphaDstBlend", 0f);
            material.SetVector("_Color", s.tint); material.SetVector("_ShallowColor", s.shallow); material.SetVector("_ShadowColor", s.shadow); material.SetVector("_OverrideColor", s.overrideColor);
            material.SetFloat("_AlbedoSmoothness", s.smoothness); material.SetFloat("_ShadowColorFadeByZ", s.fade); material.SetFloat("_ReceiveShadows", s.receive);
            material.SetVector("_DecolorizationContrast", s.decolorization); material.SetFloat("_Override", s.overrideAmount);
            material.SetTexture("_MainTex", Own(owned, Solid(s.diffuse))); material.SetTexture("_ZZZStandardPostColorMap", Own(owned, Solid(s.post)));
            material.SetTexture("_LightTex", Own(owned, Lightmap())); material.SetTexture("_EyeColorMap", Own(owned, Lookup(s.blackLookup)));
            // These deliberately nonidentity transforms must be ignored by Eye's
            // raw native UV routing in VS and PS.
            material.SetTextureScale("_MainTex", new Vector2(1.7f, .63f)); material.SetTextureOffset("_MainTex", new Vector2(.18f, -.12f));
            material.SetTextureScale("_LightTex", new Vector2(.59f, 1.4f)); material.SetTextureOffset("_LightTex", new Vector2(-.13f, .21f));
            material.SetVector("_ZZZStandardActorPositionRadius", s.actorPositionRadius); material.SetVector("_ZZZStandardActorColor7", s.actorColor7);
            material.SetVector("_ZZZStandardActor8_13_EntityY_PackedW", s.actorOther); material.SetVector("_ZZZStandardAvatarMainColor", s.avatar);
            material.SetVector("_ZZZStandardAmbientGradientShape", s.gradientShape); material.SetVector("_ZZZStandardAmbientGradientColor", s.gradientColor);
            material.SetVector("_ZZZStandardCharacterAmbientBlackCanvas", s.ambientBlack); material.SetVector("_ZZZStandardActorAmbientOther", s.ambientOther);
            material.SetVector("_ZZZStandardLightTonemap", s.tonemap); material.SetVector("_ZZZStandardShadowState", s.shadowState);
            for (int p = 0; p < 6; p++) material.SetVector("_ZZZStandardPost" + PaletteNames[p], s.palette[p]);
            material.SetVector("_ZZZEyeMiddlePosition", s.middle); material.SetVector("_ZZZEyeFogMainLight", s.fogLight); material.SetFloat("_ZZZEyeWeatherSaturation", s.weather);
            for (int row = 0; row < 16; row++) material.SetVector("_ZZZEyeFogRow" + (171 + row), s.noFog ? FogOff(row, s.fog[row]) : s.fog[row]);
            Require(material.GetFloat("_ZZZEyeQualifiedMask") == 0f && material.GetFloat("_ZZZStandardQualifiedMask") == 0f, "Fixture must not set native qualification bits.");
        }

        static Color Expected(Scenario s, Surface surface, Camera camera, int debug)
        {
            if (debug == 1) return new Color(0f, 1023f, 1f, 0f);
            if (debug == 2) return surface.lookup;
            if (debug == 3) return new Color(s.post.r, s.post.g, s.post.b, s.diffuse.a);
            if (debug == 4) return new Color(surface.lightmap.x, surface.lightmap.y, surface.lightmap.z, surface.receiver);
            if (debug == 5) return new Color(surface.routing.y, surface.routing.x, surface.routing.w, surface.routing.z);
            var result = ZZZEyeLightingChecks.Evaluate(OracleInput(s, surface, camera));
            Require(result.metadata.x == 0f, "Raster fixture unexpectedly left the qualified Eye scalar domain: " + result.metadata.x);
            return debug == 6 ? new Color(result.straight.x, result.straight.y, result.straight.z, result.target0.w) : (Color)result.target0;
        }
        static ZZZEyeLightingChecks.Input OracleInput(Scenario s, Surface f, Camera camera)
        {
            var a = new ZZZEyeLightingChecks.Input
            {
                entity = s.actorPositionRadius, middle = V4(f.position), objectX = V4(camera.transform.position), objectY = s.avatar,
                diffuse = new Vector4(s.post.r, s.post.g, s.post.b, s.diffuse.a), outline0 = s.shallow.linear, outline1 = s.shadow.linear, outline2 = DiagnosticStraight(s),
                normal = V4(f.normal), material = new Vector4(s.smoothness, 0f, s.receive, s.tint.a), map = f.lightmap,
                anglePair = new Vector4(0f, 0f, 0f, f.routing.y), view = new Vector4(0f, 0f, 0f, s.actorColor7.w),
                actor = new Vector4(s.actorColor7.w, s.actorOther.x, s.actorOther.y, f.receiver),
                shadow = new Vector4(s.actorOther.z, s.avatar.w, s.shadowState.y, s.shadowState.z),
                shadowOther = new Vector4(1f + s.shadowState.w, 0f, s.shadowState.x, s.fade), lightColor = new Vector4(s.actorColor7.x, s.actorColor7.y, s.actorColor7.z, s.actorOther.w),
                head0 = s.gradientShape, head1 = s.gradientColor, ambient = s.ambientBlack, additional = V4(f.additional), indirect = s.ambientOther,
                finalParameters = new Vector4(s.tonemap.x, s.tonemap.y, s.decolorization.x, s.decolorization.y), overrideColor = s.overrideColor,
                control = new Vector4(s.overrideAmount, s.ambientBlack.w, 1023f, s.weather), lookup = f.lookup, fogLight = s.fogLight,
                palette0 = s.palette[0], palette1 = s.palette[1], palette2 = s.palette[2], palette3 = s.palette[3], palette4 = s.palette[4], palette5 = s.palette[5]
            };
            var rows = new Vector4[16]; for (int i = 0; i < 16; i++) rows[i] = s.noFog ? FogOff(i, s.fog[i]) : s.fog[i];
            a.fog171 = rows[0]; a.fog172 = rows[1]; a.fog173 = rows[2]; a.fog174 = rows[3]; a.fog175 = rows[4]; a.fog176 = rows[5]; a.fog177 = rows[6]; a.fog178 = rows[7];
            a.fog179 = rows[8]; a.fog180 = rows[9]; a.fog181 = rows[10]; a.fog182 = rows[11]; a.fog183 = rows[12]; a.fog184 = rows[13]; a.fog185 = rows[14]; a.fog186 = rows[15];
            return a;
        }
        static Color WrongFogAlpha(Scenario s, Surface surface, Camera camera, FogAlphaWitness probe = null)
        {
            var a = OracleInput(s, surface, camera);
            var original = ZZZEyeLightingChecks.Evaluate(a); a.fogLight.w = s.avatar.w;
            var wrong = ZZZEyeLightingChecks.Evaluate(a);
            if (probe != null)
            {
                probe.mainLightAlpha = s.fogLight.w; probe.wrongAvatarAlpha = s.avatar.w;
                probe.minimumTransmission = Mathf.Min(probe.minimumTransmission, original.fogT.x, original.fogT.y, original.fogT.z);
                probe.maximumScattering = Mathf.Max(probe.maximumScattering, original.fogS.x, original.fogS.y, original.fogS.z);
                probe.maximumOutputDisagreement = Mathf.Max(probe.maximumOutputDisagreement, MaxError(original.target0, wrong.target0));
            }
            return wrong.target0;
        }
        static Surface SurfaceAt(Scenario s, Triangle triangle, Vector3 weights)
        {
            Vector2 angle = VertexAngle(s, triangle.model, XYZ(s.middle));
            Vector2 uv = Mix(triangle.uv, weights); float selectedU = 0f, fallback = 0f, flag = 0f; Vector4 lookup = Vector4.zero;
            for (int v = 0; v < 3; v++)
            {
                selectedU += (angle.x > 0f ? 1f - triangle.uv[v].x : triangle.uv[v].x) * weights[v];
                fallback += (angle.x > 0f ? triangle.uv3[v].y : triangle.uv3[v].x) * weights[v];
                uint blue = (uint)(triangle.colors[v].b * 255f + .5f); flag += (blue & 16u) * weights[v];
                lookup += (Vector4)DecodedLookup(triangle.colors[v].r, s.blackLookup) * weights[v];
            }
            Color selected = SampleLightmap(new Vector2(selectedU, uv.y)), baseSample = SampleLightmap(uv);
            return new Surface
            {
                position = Mix(triangle.world, weights), normal = Mix(triangle.normals, weights), additional = Mix(triangle.additional, weights), uv = uv,
                lookup = lookup, routing = new Vector4(selectedU, angle.x, flag, fallback), receiver = 1f - s.actorOther.y,
                lightmap = DecodeLightmap(selected, baseSample, flag, fallback),
                stable = Mathf.Abs(flag - .5f) > .0001f && Mathf.Abs(Mathf.Clamp01(selected.g) - .4f) > .00015f && Mathf.Abs(Mathf.Clamp01(selected.g) - .95f) > .00015f
            };
        }
        static Surface WrongSurface(Scenario s, Triangle triangle, Surface value, int alternative)
        {
            if (alternative == 1)
            {
                // This is the common erroneous PS path: route from actor-P and
                // decode the already interpolated blue, rather than native VS data.
                Vector2 angle = VertexAngle(s, triangle.model, value.position);
                Vector3 weights = WorldWeights(triangle.world, value.position);
                float blue = triangle.colors[0].b * weights.x + triangle.colors[1].b * weights.y + triangle.colors[2].b * weights.z;
                float flag = ((uint)(blue * 255f + .5f)) & 16u;
                Vector2 uv3 = Mix(triangle.uv3, weights); float fallback = angle.x > 0f ? uv3.y : uv3.x;
                float u = angle.x > 0f ? 1f - value.uv.x : value.uv.x;
                value.routing = new Vector4(u, angle.x, flag, fallback);
                value.lightmap = DecodeLightmap(SampleLightmap(new Vector2(u, value.uv.y)), SampleLightmap(value.uv), flag, fallback);
            }
            if (alternative == 2)
            {
                // A second LUT multiplication at the aggregate boundary.
                value.lookup = Vector4.Scale(value.lookup, value.lookup);
            }
            if (alternative == 3) value.additional = Vector3.zero;
            if (alternative == 4)
            {
                Vector3 weights = WorldWeights(triangle.world, value.position);
                float red = triangle.colors[0].r * weights.x + triangle.colors[1].r * weights.y + triangle.colors[2].r * weights.z;
                value.lookup = DecodedLookup(red, s.blackLookup);
            }
            return value;
        }
        static Result Check(Report report, string name, int debug, Camera camera, Triangle triangle, Scenario s, Color[] pixels, Func<Surface, Color> expected,
            bool exact = false, Func<Surface, Color> wrongRoute = null, Func<Surface, Color> doubleLookup = null, Func<Surface, Color> wrongFog = null,
            Func<Surface, Color> noAdditional = null, Func<Surface, Color> psLookup = null, bool nativeBlend = false)
        {
            var result = new Result { fixture = name, debugMode = debug, perspective = !camera.orthographic, nativeBlend = nativeBlend };
            var projected = triangle.world.Select(p => Project(camera, p)).ToArray();
            for (int y = 0; y < Size; y += 2) for (int x = 0; x < Size; x += 2)
            {
                int worldY = report.readbackRowsIncreaseWithWorldY ? y : Size - 1 - y;
                Vector3 screen = Barycentric(new Vector2(2f * (x + .5f) / Size - 1f, 2f * (worldY + .5f) / Size - 1f), projected[0], projected[1], projected[2]);
                bool inside = screen.x > .045f && screen.y > .045f && screen.z > .045f, outside = screen.x < -.045f || screen.y < -.045f || screen.z < -.045f;
                Color actual = pixels[y * Size + x];
                if (outside && !nativeBlend && Covered(actual)) result.coverageMismatches++;
                if (!inside) continue;
                Vector3 weights = new Vector3(screen.x / projected[0].w, screen.y / projected[1].w, screen.z / projected[2].w); weights /= weights.x + weights.y + weights.z;
                Surface surface = SurfaceAt(s, triangle, weights);
                if (!exact && !surface.stable) { result.excludedDecodeBoundaryPixels++; continue; }
                Color reference = expected(surface);
                if (MaxError(actual, reference) > result.maximumAbsoluteError) { result.maximumErrorPixelX = x; result.maximumErrorPixelY = y; }
                Compare(result, actual, reference, exact);
                if (wrongRoute != null && MaxError(reference, wrongRoute(surface)) > .002f) result.distinguishesPsRouting++;
                if (doubleLookup != null && MaxError(reference, doubleLookup(surface)) > .002f) result.distinguishesRepeatedLookup++;
                if (wrongFog != null)
                {
                    float difference = MaxError(reference, wrongFog(surface)); result.maximumWrongFogAlphaDisagreement = Mathf.Max(result.maximumWrongFogAlphaDisagreement, difference);
                    if (difference > .002f) result.distinguishesWrongFogAlpha++;
                }
                if (noAdditional != null && MaxError(reference, noAdditional(surface)) > .002f) result.distinguishesDroppedAdditional++;
                if (psLookup != null && MaxError(reference, psLookup(surface)) > .002f) result.distinguishesPsLookup++;
            }
            result.passed = result.comparedPixels > 100 && result.coverageMismatches == 0 && result.nonFinitePixels == 0 && result.maximumNormalizedError <= 1f;
            report.results.Add(result);
            Require(result.passed, name + ": error=" + result.maximumAbsoluteError + ", normalized=" + result.maximumNormalizedError + ", coverage=" + result.coverageMismatches + ", nonfinite=" + result.nonFinitePixels);
            return result;
        }
        static void Compare(Result r, Color actual, Color expected, bool exact)
        {
            if (r.comparedPixels == 0) { r.firstComparedActual = actual; r.firstComparedExpected = expected; }
            r.comparedPixels++; if (!Covered(actual)) r.coverageMismatches++;
            if (!Finite(actual) || !Finite(expected)) { r.nonFinitePixels++; return; }
            float error = MaxError(actual, expected), normalized = 0f;
            for (int c = 0; c < 4; c++)
            {
                float delta = Mathf.Abs(actual[c] - expected[c]);
                normalized = Mathf.Max(normalized, exact ? (delta == 0f ? 0f : float.MaxValue) : delta / (AbsoluteTolerance + RelativeTolerance * Mathf.Abs(expected[c])));
            }
            r.maximumNormalizedError = Mathf.Max(r.maximumNormalizedError, normalized);
            if (error > r.maximumAbsoluteError) { r.maximumAbsoluteError = error; r.maximumErrorActual = actual; r.maximumErrorExpected = expected; }
        }

        static Vector2 VertexAngle(Scenario s, Matrix4x4 model, Vector3 middle)
        {
            // Scalar instruction reference already qualified by FaceLightingChecks,
            // reproduced here to keep this fixture independent of production HLSL.
            Vector3 d = XYZ(s.actorPositionRadius) - middle, x = XYZ(model.GetColumn(0)), y = XYZ(model.GetColumn(1));
            if (!(d.sqrMagnitude > 0f) || !(x.sqrMagnitude > 0f) || !(y.sqrMagnitude > 0f)) return Vector2.zero;
            d /= Mathf.Sqrt(d.sqrMagnitude); Vector3 side = -x / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, x.sqrMagnitude));
            float upScale = 1f / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, y.sqrMagnitude)), adjustment = .5f * Mathf.Abs(Vector3.Dot(side, d));
            d.x = adjustment * y.x * upScale + d.x; d.z = adjustment * y.z * upScale + d.z;
            float square = d.sqrMagnitude; if (!(square > 0f)) return Vector2.zero;
            float scale = 1f / Mathf.Sqrt(square); d.x *= scale; d.z *= scale; d.y = .00001f; d /= Mathf.Sqrt(d.sqrMagnitude);
            Matrix4x4 inverse = model.inverse; Vector3 local = XYZ(inverse.GetColumn(1)) * d.y; local = XYZ(inverse.GetColumn(0)) * d.x + local; local = XYZ(inverse.GetColumn(2)) * d.z + local;
            square = local.sqrMagnitude; if (!(square > 0f)) return Vector2.zero; local /= Mathf.Sqrt(square);
            float z = local.z, ly = local.y, maximum = Mathf.Max(Mathf.Abs(z), Mathf.Abs(ly)); if (!(maximum > 0f)) return Vector2.zero;
            float ratio = Mathf.Min(Mathf.Abs(z), Mathf.Abs(ly)) / maximum; square = ratio * ratio;
            float p = square * .0208350997f - .0851330012f; p = square * p + .180141002f; p = square * p - .330299497f; p = square * p + .999866009f;
            float angle = ratio * p; if (Mathf.Abs(ly) < Mathf.Abs(z)) angle += angle * -2f + 1.57079637f;
            if (ly < -ly) angle += BitConverter.Int32BitsToSingle(unchecked((int)0xc0490fdbu));
            if (Mathf.Max(-z, ly) >= -Mathf.Max(-z, ly) && Mathf.Min(-z, ly) < -Mathf.Min(-z, ly)) angle = -angle;
            return new Vector2(angle * .318309873f, 1f);
        }
        static Triangle MakeTriangle(Camera camera, Matrix4x4 model, bool perspective, bool reverse, List<UnityEngine.Object> owned)
        {
            var ndc = new[] { new Vector2(-.82f, -.72f), new Vector2(.84f, -.55f), new Vector2(-.18f, .86f) };
            float[] depths = perspective ? new[] { 1.5f, 2.7f, 4.8f } : new[] { 3.2f, 3.2f, 3.2f };
            var t = new Triangle
            {
                model = model, world = new Vector3[3], normals = new Vector3[3],
                uv = new[] { new Vector2(.12f, .18f), new Vector2(.86f, .29f), new Vector2(.37f, .89f) },
                uv3 = new[] { new Vector2(.19f, .84f), new Vector2(.72f, .16f), new Vector2(.43f, .63f) },
                colors = new[] { new Color(15.25f / 255f, .21f, 15f / 255f, .14f), new Color(128.25f / 255f, .76f, 16f / 255f, .92f), new Color(240.25f / 255f, .43f, 64f / 255f, .48f) },
                additional = new[] { new Vector3(.03f, .21f, .43f), new Vector3(.61f, .07f, .16f), new Vector3(.13f, .53f, .04f) }
            };
            var objectVertices = new Vector3[3]; var objectNormals = new[] { new Vector3(.11f, -.24f, .96f).normalized, new Vector3(-.31f, .18f, .93f).normalized, new Vector3(.24f, .47f, .85f).normalized };
            for (int v = 0; v < 3; v++)
            {
                float size = perspective ? depths[v] * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) : camera.orthographicSize;
                t.world[v] = new Vector3(ndc[v].x * size, ndc[v].y * size, camera.transform.position.z + depths[v]);
                objectVertices[v] = model.inverse.MultiplyPoint3x4(t.world[v]);
                t.normals[v] = model.inverse.transpose.MultiplyVector(objectNormals[v]).normalized;
            }
            var mesh = Own(owned, new Mesh { vertices = objectVertices, normals = objectNormals, colors = t.colors });
            mesh.tangents = Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), 3).ToArray(); mesh.uv = t.uv;
            mesh.SetUVs(3, t.uv3.ToList()); mesh.SetUVs(5, t.additional.ToList()); mesh.triangles = reverse ? new[] { 0, 2, 1 } : new[] { 0, 1, 2 }; mesh.RecalculateBounds(); t.mesh = mesh;
            return t;
        }
        static Mesh Corner(bool reverse)
        {
            var mesh = new Mesh { vertices = new[] { new Vector3(-1f, -1f), new Vector3(-.5f, -1f), new Vector3(-.5f, -.5f), new Vector3(-1f, -.5f) } };
            mesh.normals = Enumerable.Repeat(Vector3.forward, 4).ToArray(); mesh.tangents = Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), 4).ToArray(); mesh.colors = Enumerable.Repeat(new Color(.1f, .2f, 0f, .5f), 4).ToArray();
            mesh.uv = Enumerable.Repeat(new Vector2(.3f, .6f), 4).ToArray(); mesh.SetUVs(3, Enumerable.Repeat(new Vector2(.2f, .8f), 4).ToList()); mesh.SetUVs(5, Enumerable.Repeat(Vector3.zero, 4).ToList());
            mesh.triangles = reverse ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateBounds(); return mesh;
        }
        static Vector4 DecodeLightmap(Color selected, Color raw, float flag, float fallback)
        {
            float green = Mathf.Clamp01(selected.g);
            return new Vector4(flag > .5f ? Mathf.Clamp01(selected.r) : fallback, green > .400000006f && green < .949999988f ? green : Mathf.Clamp01(raw.g), flag > .5f ? Mathf.Clamp01(selected.a) : 1f, Mathf.Clamp01(raw.b));
        }
        static Color LightTexel(int x, int y) => new Color(.13f + .73f * x / (MapSize - 1f), .28f + .78f * x / (MapSize - 1f) + .05f * y / (MapSize - 1f), .19f + .61f * y / (MapSize - 1f), .27f + .57f * y / (MapSize - 1f));
        static Color SampleLightmap(Vector2 uv)
        {
            float x = uv.x * MapSize - .5f, y = uv.y * MapSize - .5f; int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            // Model D3D11's finite filter precision with rounded eight-bit
            // fractions. Adjacent bucket selection at rounding boundaries is
            // still a measured hardware residual, not a bit-exact claim.
            float fx = Mathf.Round((x - ix) * 256f) / 256f, fy = Mathf.Round((y - iy) * 256f) / 256f;
            Color lower = Color.LerpUnclamped(LightTexel(Mathf.Clamp(ix, 0, MapSize - 1), Mathf.Clamp(iy, 0, MapSize - 1)), LightTexel(Mathf.Clamp(ix + 1, 0, MapSize - 1), Mathf.Clamp(iy, 0, MapSize - 1)), fx);
            Color upper = Color.LerpUnclamped(LightTexel(Mathf.Clamp(ix, 0, MapSize - 1), Mathf.Clamp(iy + 1, 0, MapSize - 1)), LightTexel(Mathf.Clamp(ix + 1, 0, MapSize - 1), Mathf.Clamp(iy + 1, 0, MapSize - 1)), fx);
            return Color.LerpUnclamped(lower, upper, fy);
        }
        static Texture2D Lightmap()
        {
            var pixels = new Color[MapSize * MapSize]; for (int y = 0; y < MapSize; y++) for (int x = 0; x < MapSize; x++) pixels[y * MapSize + x] = LightTexel(x, y);
            var texture = new Texture2D(MapSize, MapSize, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; texture.SetPixels(pixels); texture.Apply(false, false); return texture;
        }
        static Color32 LookupBytes(int code)
        {
            int x = code & 15, y = 15 - (code >> 4);
            return new Color32((byte)(23 + (x * 37 + y * 11) % 215), (byte)(31 + (x * 13 + y * 29) % 209), (byte)(19 + (x * 47 + y * 17) % 229), (byte)(39 + (x * 19 + y * 31) % 206));
        }
        static Color DecodedLookup(float red, bool black)
        {
            Color32 bytes = LookupBytes((int)(red * 255f));
            return black ? new Color(0f, 0f, 0f, .6f) : new Color(bytes.r * (2f / 255f), bytes.g * (2f / 255f), bytes.b * (2f / 255f), bytes.a / 255f);
        }
        static Texture2D Lookup(bool black)
        {
            var pixels = new Color32[256]; for (int code = 0; code < 256; code++) pixels[(15 - (code >> 4)) * 16 + (code & 15)] = black ? new Color32(0, 0, 0, 153) : LookupBytes(code);
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; texture.SetPixels32(pixels); texture.Apply(false, false); return texture;
        }
        static Texture2D Solid(Color value)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; texture.SetPixels(Enumerable.Repeat(value, 4).ToArray()); texture.Apply(false, false); return texture;
        }
        static Vector4 FogOff(int row, Vector4 value)
        {
            if (row == 0) value.w = 0f; if (row == 4) value.w = 0f; if (row == 11) value.x = value.y = 0f; if (row == 12) value.x = 0f; return value;
        }
        static Color[] Draw(Camera camera, Mesh mesh, Matrix4x4 model, Material material, int pass, Color? clear = null)
        {
            RenderTexture previous = RenderTexture.active;
            Matrix4x4 savedView = Shader.GetGlobalMatrix("unity_MatrixV"), savedProjection = Shader.GetGlobalMatrix("glstate_matrix_projection");
            string[] names = { "_WorldSpaceCameraPos", "_MainLightPosition", "_MainLightColor", "unity_LightData" }; var savedGlobals = names.Select(Shader.GetGlobalVector).ToArray(); var savedKeywords = Keywords.Select(Shader.IsKeywordEnabled).ToArray();
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
            var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true); var commands = new CommandBuffer { name = "ZZZ Eye production supplied Forward validation" };
            try
            {
                target.Create(); commands.SetRenderTarget(target); commands.SetViewport(new Rect(0f, 0f, Size, Size)); commands.ClearRenderTarget(true, true, clear ?? Clear);
                commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix); commands.SetGlobalVector("_WorldSpaceCameraPos", V4(camera.transform.position, 1f));
                commands.SetGlobalVector("_MainLightPosition", new Vector4(0f, 0f, 1f, 0f)); commands.SetGlobalVector("_MainLightColor", Vector4.one); commands.SetGlobalVector("unity_LightData", new Vector4(0f, 0f, 1f, 0f));
                foreach (string keyword in Keywords) commands.DisableShaderKeyword(keyword);
                commands.DrawMesh(mesh, model, material, 0, pass); Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); readback.Apply(false, false); return readback.GetPixels();
            }
            finally
            {
                Shader.SetGlobalMatrix("unity_MatrixV", savedView); Shader.SetGlobalMatrix("glstate_matrix_projection", savedProjection);
                for (int i = 0; i < names.Length; i++) Shader.SetGlobalVector(names[i], savedGlobals[i]);
                for (int i = 0; i < Keywords.Length; i++) if (savedKeywords[i]) Shader.EnableKeyword(Keywords[i]); else Shader.DisableKeyword(Keywords[i]);
                RenderTexture.active = previous; commands.Release(); target.Release(); UnityEngine.Object.DestroyImmediate(readback); UnityEngine.Object.DestroyImmediate(target);
            }
        }
        static void PinEvidence(Report report)
        {
            foreach (string path in new[] { ShaderDisk, IncludeRoot + "ZZZEyeMaterialBindings.hlsl", IncludeRoot + "ZZZEyeLighting.hlsl", IncludeRoot + "ZZZFaceLighting.hlsl", IncludeRoot + "ZZZFaceEyeSurface.hlsl", Root + "Tests~/ZZZ_URP/Editor/Source~/ZZZEyeLightingChecks.cs" }) report.sources.Add(new Evidence { path = path, sha256 = Hash(path) });
            Pin(report, NativeRoot + "vertex_DX11VertexSM50_00000.dxbc", "8ee10b98fb593715d31656b69d36f9f20ce145563d4c5de39ee87a83c08135b3");
            Pin(report, NativeRoot + "vertex_DX11VertexSM50_00000.parameters.json", "0bdba509799c67c92782531f5dd62d96aed322289d506b248d9c5a7b10db0a30");
            Pin(report, NativeRoot + "fragment_DX11PixelSM50_00480.dxbc", "d46cc965e64327043d47073204c13e5ea74f22965c1fad71cb45846148e21634");
            Pin(report, NativeRoot + "fragment_DX11PixelSM50_00480.parameters.json", "58b1aa022c6533932b295db05eac886685c01156e93389be1c5d25df70979ec7");
            Pin(report, NativeState, "5ba6c6d6a61b983d505ee6ddb97fb7a377a7a7420154286fb0da5630f249288b");
            Pin(report, NativeMaterial, "595c538c5d265a52476e191e1c5f28ef3411c1ee6a3553299785456fff00d7f8");
            string savedMaterial = File.ReadAllText(NativeMaterial);
            foreach (var value in new[] { Tuple.Create("_SrcBlend", 1f), Tuple.Create("_DstBlend", 10f), Tuple.Create("_AlphaSrcBlend", 8f), Tuple.Create("_AlphaDstBlend", 1f) })
            {
                var match = System.Text.RegularExpressions.Regex.Match(savedMaterial, "\"" + value.Item1 + "\"\\s*:\\s*([-+0-9.eE]+)");
                Require(match.Success && float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) == value.Item2, "Pinned native Eye blend differs: " + value.Item1);
            }
        }
        static void Pin(Report report, string path, string expected) { string actual = Hash(path); report.sources.Add(new Evidence { path = path, sha256 = actual }); Require(actual == expected, "Pinned Eye source differs: " + path); }
        static Color DiagnosticStraight(Scenario s) { Color tint = s.tint.linear; return new Color(s.diffuse.r * tint.r, s.diffuse.g * tint.g, s.diffuse.b * tint.b, s.diffuse.a); }
        static Color Diagnostic(Scenario s) { Color value = DiagnosticStraight(s); value.r *= value.a; value.g *= value.a; value.b *= value.a; return value; }
        static Color NativeBlend(Color source, Color destination) => new Color(source.r + destination.r * (1f - source.a), source.g + destination.g * (1f - source.a), source.b + destination.b * (1f - source.a), source.a * (1f - destination.a) + destination.a);
        static Vector4 Project(Camera camera, Vector3 point)
        {
            Vector4 clip = camera.projectionMatrix * camera.worldToCameraMatrix * V4(point, 1f);
            float x = clip.x / clip.w, y = clip.y / clip.w;
            // D3D11 triangle setup snaps viewport positions to 8-bit subpixels.
            // Interpolate against those raster positions, retaining original W
            // for perspective correction, not ideal projected CPU vertices.
            x = (Mathf.Round((x * .5f + .5f) * Size * 256f) / (Size * 256f) - .5f) * 2f;
            y = (Mathf.Round((y * .5f + .5f) * Size * 256f) / (Size * 256f) - .5f) * 2f;
            return new Vector4(x, y, clip.z / clip.w, clip.w);
        }
        static Vector3 Barycentric(Vector2 p, Vector4 a, Vector4 b, Vector4 c) { float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); float x = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / d, y = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / d; return new Vector3(x, y, 1f - x - y); }
        static Vector3 WorldWeights(Vector3[] vertices, Vector3 point) { Vector3 e0 = vertices[1] - vertices[0], e1 = vertices[2] - vertices[0], d = point - vertices[0]; float aa = Vector3.Dot(e0, e0), ab = Vector3.Dot(e0, e1), bb = Vector3.Dot(e1, e1), da = Vector3.Dot(d, e0), db = Vector3.Dot(d, e1), denominator = aa * bb - ab * ab; float y = (bb * da - ab * db) / denominator, z = (aa * db - ab * da) / denominator; return new Vector3(1f - y - z, y, z); }
        static Vector3 Mix(Vector3[] values, Vector3 w) => values[0] * w.x + values[1] * w.y + values[2] * w.z;
        static Vector2 Mix(Vector2[] values, Vector3 w) => values[0] * w.x + values[1] * w.y + values[2] * w.z;
        static Vector3 XYZ(Vector4 value) => new Vector3(value.x, value.y, value.z);
        static Vector4 V4(Vector3 value, float w = 0f) => new Vector4(value.x, value.y, value.z, w);
        static bool Covered(Color value) => value.r > -4096f;
        static bool Finite(Color v) => !float.IsNaN(v.r) && !float.IsInfinity(v.r) && !float.IsNaN(v.g) && !float.IsInfinity(v.g) && !float.IsNaN(v.b) && !float.IsInfinity(v.b) && !float.IsNaN(v.a) && !float.IsInfinity(v.a);
        static float MaxError(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b), Mathf.Abs(a.a - b.a));
        static T Own<T>(List<UnityEngine.Object> owned, T value) where T : UnityEngine.Object { value.hideFlags = HideFlags.HideAndDontSave; owned.Add(value); return value; }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static string Hash(string path) { using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
    }
}
#endif
