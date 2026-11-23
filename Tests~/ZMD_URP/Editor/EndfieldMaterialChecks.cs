using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Behavioral GPU regressions in an additive, generated, feature-free URP scene.</summary>
    public static class EndfieldMaterialChecks
    {
        [Serializable] sealed class Check { public string name; public bool passed; public float value; public string boundary; }
        [Serializable] sealed class BindingProbe
        {
            public string property, texture, graphicsFormat, pixelSampleNote;
            public Vector2 scale, offset;
            public bool pixelReadable, compressedTexture, pixelSampleCaptured;
            public Color pixel00;
        }
        [Serializable] sealed class KeywordState
        {
            public string stage;
            public string[] keywords;
            // x/y/z/w: StrokeOn, SpecularLine, UseEmotionMap, UseNativeHighlight.
            public Vector4 nativeToggles;
        }
        [Serializable] sealed class NormalReference
        {
            public string capture, evidence, toleranceBasis;
            public Color rawRGBA;
            public float bumpScale, tolerance;
            public double[] normalWS64, encodedRGB64;
            public bool originalFaceImport, sourceNormalKeywordAbsent, sourceNormalSlotEmpty, importedNormalSlotEmpty;
            public float sourceBumpScale;
        }
        [Serializable] sealed class CaptureRecord
        {
            public string name;
            public int width, height, nonfinitePixels;
            public Color centerMean;
            public float centerLuma;
            public string[] localKeywords, globalKeywords, globalKeywordsAfterDraw;
            public bool compiledBeforePreparation, compiledBeforeDraw, compiledAfterDraw, isolatedMaterialSnapshot;
            public int frameCount;
            public float strokeScale, emotionIndex, emotionBlend;
            public float bumpScale, normalEncoding, materialType, skinNative;
            public Vector4 highlightMapVector;
            public Vector3 referenceX, referenceY;
            public List<BindingProbe> bindings;
            public string[] targetLocalKeywords;
            public Vector4 targetNativeToggles;
            public bool targetStateVerifiedBeforeDraw, targetStateVerifiedAfterDraw;
            public int renderRequests;
            public List<KeywordState> keywordStates = new List<KeywordState>();
        }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-material-gpu-checks-v1", unity, device, api, colorSpace;
            public bool passed;
            public int rendererFeatures;
            public List<Check> checks = new List<Check>();
            public List<CaptureRecord> captures = new List<CaptureRecord>();
            public List<NormalReference> normalReferences = new List<NormalReference>();
            public List<ScreenLoadReference> screenLoadReferences = new List<ScreenLoadReference>();
            public string error;
        }
        [Serializable] sealed class ScreenLoadReference
        {
            public string sourceSha256, mode;
            public int width,height,drawCalls,nonfinitePixels;
        }
        sealed class Frame
        {
            public Color[] pixels;
            public Color[] fullPixels;
            public int width, height;
            public float Luma => pixels.Average(p => .2126f * p.r + .7152f * p.g + .0722f * p.b);
        }
        const int Size = 160;
        static string tempAssets;
        static readonly Vector3 Origin = new Vector3(9000, 9000, 9000);
        static Report report;
        static string output;
        static int tick;
        static Scene scene, priorScene;
        static RenderPipelineAsset oldDefault, oldQuality;
        static UniversalRenderPipelineAsset pipeline;
        static UniversalRendererData rendererData;
        static Material material;
        static Mesh mesh;
        static Camera camera;
        static Light key, point;
        static MeshRenderer surface;
        static List<Object> disposable;
        static List<Light> priorLights;
        static bool oldAsync;
        static bool globalsCaptured;
        static bool overlayRoutingOnly;
        static Frame lightsOff;

        [MenuItem("HoShader/Endfield/Run material GPU checks")]
        public static void Run()
        {
            try
            {
                globalsCaptured = false;
                overlayRoutingOnly = Environment.GetCommandLineArgs().Contains("--zmd-overlay-routing-only");
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Material checks require a real graphics device; do not pass -nographics.");
                output = Path.GetFullPath(overlayRoutingOnly ? "TestResults/OverlayRoutingChecks" : "TestResults/MaterialChecks");
                Directory.CreateDirectory(output);
                report = new Report { unity = Application.unityVersion, device = SystemInfo.graphicsDeviceName,
                    api = SystemInfo.graphicsDeviceType.ToString(), colorSpace = QualitySettings.activeColorSpace.ToString() };
                disposable = new List<Object>();
                oldDefault = GraphicsSettings.defaultRenderPipeline; oldQuality = QualitySettings.renderPipeline;
                oldAsync = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
                globalsCaptured = true;
                priorScene = SceneManager.GetActiveScene();
                priorLights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled).ToList();
                foreach (var light in priorLights) light.enabled = false;
                // Unity rejects additive scene creation beside its untitled startup scene.
                // A CLI process may replace that startup scene; interactive saved scenes stay loaded.
                if (Application.isBatchMode && string.IsNullOrEmpty(priorScene.path))
                {
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    priorScene = default;
                }
                else
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                tempAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldMaterialChecks");
                Directory.CreateDirectory(tempAssets); AssetDatabase.Refresh();
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                rendererData.renderingMode = RenderingMode.Forward;
                AssetDatabase.CreateAsset(rendererData, tempAssets + "/Renderer.asset");
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                pipeline.supportsHDR = true; pipeline.msaaSampleCount = 1;
                AssetDatabase.CreateAsset(pipeline, tempAssets + "/Pipeline.asset");
                GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.black;
                RenderSettings.reflectionIntensity = 0; RenderSettings.fog = false;
                var cameraObject = new GameObject("Material regression camera");
                camera = cameraObject.AddComponent<Camera>();
                camera.transform.position = Origin + Vector3.back * 3; camera.transform.LookAt(Origin);
                camera.orthographic = true; camera.orthographicSize = 1.2f; camera.nearClipPlane = .1f; camera.farClipPlane = 10;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << 30; camera.allowHDR = true;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                var quad = new GameObject("Procedural quad"); quad.layer = 30; quad.transform.position = Origin;
                mesh = Quad(); disposable.Add(mesh); quad.AddComponent<MeshFilter>().sharedMesh = mesh;
                surface = quad.AddComponent<MeshRenderer>();
                material = new Material(Shader.Find("HoShader/Endfield/URP/Character")); disposable.Add(material);
                surface.sharedMaterial = material;
                key = new GameObject("Directional key").AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1;
                key.cullingMask = 1 << 30; key.shadows = LightShadows.None; RenderSettings.sun = key;
                point = new GameObject("Additional point light").AddComponent<Light>(); point.type = LightType.Point;
                point.transform.position = Origin + Vector3.back * 1.5f; point.range = 6; point.intensity = 2;
                point.cullingMask = 1 << 30; point.shadows = LightShadows.None; point.enabled = false;
                report.rendererFeatures = rendererData.rendererFeatures.Count;
                tick = -5;
                EditorApplication.update += Tick;
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception e) { Finish(e); }
        }

        static void Tick()
        {
            try
            {
                if (++tick < 0) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                if (tick == 0)
                {
                    OverlayRoutingChecks();
                    if (overlayRoutingOnly) { FinishMaterialChecks(); return; }
                    CommonChecks(); RampChecks(); ClothSpecularChecks(); NativeHairChecks(); NativeEyeChecks(); NativeSkinChecks(); NativeSkinNormalChecks(); NativeSourceFrontBackChecks(); NativeIlluminationChecks(); PrepareAdditional(LightRenderingMode.PerVertex, RenderingMode.Forward);
                }
                if (tick == 3) { AdditionalCheck("PerVertex"); PrepareAdditional(LightRenderingMode.PerPixel, RenderingMode.Forward); }
                if (tick == 6) { AdditionalCheck("PerPixel"); PrepareAdditional(LightRenderingMode.PerPixel, RenderingMode.ForwardPlus); }
                if (tick == 9) { AdditionalCheck("ForwardPlus"); rendererData.renderingMode = RenderingMode.Forward; rendererData.SetDirty(); }
                if (tick == 12) PrepareAO();
                if (tick == 15)
                {
                    AOChecks();
                    FaceChecks();
                    OutlineChecks();
                    FinishMaterialChecks(); return;
                }
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception e) { Finish(e); }
        }

        static void FinishMaterialChecks()
        {
            CheckThat("Zero renderer features", report.rendererFeatures == 0, report.rendererFeatures, "exactly 0");
            var errors = ShaderUtil.GetShaderMessages(material.shader).Where(m => m.severity.ToString() == "Error").ToArray();
            CheckThat("No shader compiler errors", errors.Length == 0, errors.Length, "exactly 0");
            Finish(null);
        }

        static void Reset()
        {
            surface.SetPropertyBlock(null);
            material.CopyPropertiesFromMaterial(newMaterialDefaults());
            material.SetTexture("_BumpMap", Solid(new Color(.5f, .5f, .5f, .5f)));
            material.SetFloat("_NormalEncoding", 1);
            material.SetFloat("_RimStrength", 0); material.SetFloat("_IndirectIntensity", 0);
            material.SetFloat("_SpecularStrength", 0); material.SetFloat("_ReceiveShadows", 0);
            material.SetColor("_ShadowColor", Color.black);
            material.SetFloat("_ShadowSoftness", .15f);
            material.SetFloat("_Cull", 0);
            point.enabled = false; key.enabled = true; key.color = Color.white;
            key.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            RenderSettings.sun = key;
            EndfieldMaterialUtility.Validate(material, true);
        }

        static Material newMaterialDefaults()
        {
            var defaults = new Material(material.shader); disposable.Add(defaults); return defaults;
        }

        static void CommonChecks()
        {
            Reset();
            material.SetTexture("_BaseMap", Solid(Color.red)); var red = Capture("01-base-red");
            material.SetTexture("_BaseMap", Solid(Color.blue)); var blue = Capture("02-base-blue");
            float baseDifference = Difference(red, blue);
            CheckThat("Base texture changes rendered color", baseDifference > .15f, baseDifference, "mean RGB difference > 0.15");

            material.SetTexture("_BaseMap", AlphaSplit()); material.SetFloat("_AlphaClip", 0);
            var uncut = Capture("03-opaque-alpha-ignored");
            material.SetFloat("_AlphaClip", 1); material.SetFloat("_Cutoff", .5f); EndfieldMaterialUtility.Validate(material, true);
            var cut = Capture("04-alpha-clip");
            float cutRatio = cut.Luma / Mathf.Max(.0001f, uncut.Luma);
            CheckThat("Alpha clip removes actual opaque fragments", cutRatio > .35f && cutRatio < .65f, cutRatio, "clipped/opaque luminance ratio in (0.35, 0.65)");
            material.SetFloat("_AlphaClip", 0); material.SetTexture("_BaseMap", Solid(Color.white));
            material.SetColor("_BaseColor", Color.white); var opaque = Capture("05-opaque");
            material.SetFloat("_Surface", 1); material.SetColor("_BaseColor", new Color(1, 1, 1, .25f));
            EndfieldMaterialUtility.Validate(material, true);
            bool transparentState = material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") &&
                !material.GetShaderPassEnabled("ShadowCaster") && !material.GetShaderPassEnabled("DepthOnly") &&
                !material.GetShaderPassEnabled("DepthNormalsOnly") && material.GetFloat("_ZWrite") == 0 && material.renderQueue >= 3000;
            CheckThat("Transparent keyword, depth/shadow passes and queue", transparentState, transparentState ? 1 : 0, "all transparent render-state invariants true");
            var transparent = Capture("06-transparent"); float blendRatio = transparent.Luma / Mathf.Max(.0001f, opaque.Luma);
            CheckThat("Transparent surface actually blends", blendRatio > .1f && blendRatio < .5f, blendRatio, "transparent/opaque luminance ratio in (0.1, 0.5)");
            material.SetFloat("_Surface", 0); EndfieldMaterialUtility.Validate(material, true);
            bool restored = !material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && material.GetShaderPassEnabled("DepthOnly") && material.GetShaderPassEnabled("ShadowCaster");
            CheckThat("Switching opaque restores keyword and passes", restored, restored ? 1 : 0, "opaque state restored");

            Reset(); material.SetColor("_BaseColor", new Color(.5f, .5f, .5f));
            key.transform.rotation = Quaternion.LookRotation(-new Vector3(-1, 0, -.2f).normalized);
            var flat = Capture("07-normal-flat");
            material.SetTexture("_BumpMap", Solid(new Color(.85f, .5f, .5f, .5f)));
            var tilted = Capture("08-normal-tilted"); float normalDifference = Difference(flat, tilted);
            CheckThat("Raw normal changes lit material response", normalDifference > .025f, normalDifference, "mean RGB difference > 0.025");

            Reset(); key.enabled = false; material.SetColor("_BaseColor", Color.gray);
            var dark = Capture("09-emission-off");
            material.SetColor("_EmissionColor", new Color(.5f, .3f, .1f)); material.SetFloat("_EmissionStrength", 1);
            var glow = Capture("10-emission-on"); float emissionGain = glow.Luma - dark.Luma;
            CheckThat("Emission adds visible radiance without lights", emissionGain > .05f, emissionGain, "mean luminance gain > 0.05");

            Reset(); material.SetFloat("_UsePackedMap", 1); material.SetFloat("_Metallic", 1); material.SetColor("_BaseColor", Color.gray);
            material.SetTexture("_PackedMap", Solid(new Color(0, .5f, 1, .5f))); var dielectric = Capture("11-packed-r-zero");
            material.SetTexture("_PackedMap", Solid(new Color(1, .5f, 1, .5f))); var metallic = Capture("12-packed-r-one");
            CheckThat("Packed R changes final diffuse/metal response", Difference(dielectric, metallic) > .04f, Difference(dielectric, metallic), "mean RGB difference > 0.04");

            Reset(); material.SetFloat("_UsePackedMap", 1); material.SetFloat("_DebugMode", 5); material.SetFloat("_SpecularStrength", 2);
            material.SetFloat("_Roughness", 1f);
            material.SetTexture("_PackedMap", Solid(new Color(0, 0, 1, 0))); var reflectOff = Capture("13-packed-g-zero");
            material.SetTexture("_PackedMap", Solid(new Color(0, 1, 1, 0))); var reflectOn = Capture("14-packed-g-one");
            CheckThat("Packed G changes rendered specular response", Difference(reflectOff, reflectOn) > .005f, Difference(reflectOff, reflectOn), "specular RGB difference > 0.005");
            material.SetTexture("_PackedMap", Solid(new Color(0, 1, 1, .9f))); var smooth = Capture("15-packed-a-smooth");
            CheckThat("Packed A changes rendered lobe response", Difference(reflectOn, smooth) > .01f, Difference(reflectOn, smooth), "specular RGB difference > 0.01");

            Reset(); material.SetFloat("_SpecularStrength", 1.5f); material.SetFloat("_ClearCoatSmoothness", .9f);
            material.SetFloat("_ClearCoatMask", 0); var coatOff = Capture("15-clearcoat-off");
            material.SetFloat("_ClearCoatMask", 1); var coatOn = Capture("15-clearcoat-on");
            CheckThat("Clear coat mask changes the specular lobe", Difference(coatOff, coatOn) > .005f,
                Difference(coatOff, coatOn), "mean RGB difference > 0.005");

        }

        static void PrepareAO()
        {
            Reset(); material.SetFloat("_UsePackedMap", 1); material.SetFloat("_IndirectIntensity", 1); material.SetFloat("_DirectIntensity", 0);
            RenderSettings.ambientMode = AmbientMode.Custom;
            var ambient = new SphericalHarmonicsL2(); ambient.AddAmbientLight(Color.gray); RenderSettings.ambientProbe = ambient;
        }

        static void RampChecks()
        {
            Reset(); material.SetFloat("_MaterialType", 1);
            material.SetTexture("_BaseMap", Solid(Color.white));
            material.SetColor("_BaseColor", Color.gray);
            material.SetColor("_ShadowColor", Color.white);
            material.SetFloat("_ShadowColorBrightness", .5f);
            material.SetFloat("_ShadowColorSaturation", 1);
            material.SetFloat("_ShadowDiffuseScale", .7f);
            material.SetFloat("_UseDiffRamp", 1);
            material.SetFloat("_UsePackedMap", 0);
            material.SetFloat("_Metallic", 0);
            material.SetFloat("_SpecularStrength", 0);
            material.SetFloat("_IndirectIntensity", 0);
            material.SetFloat("_RimStrength", 0);
            material.SetFloat("_MatcapStrength", 0);
            material.SetFloat("_ClothBroadStrength", 0);
            material.SetFloat("_ClothAnisoStrength", 0);
            material.SetFloat("_ClothRsStrength", 0);
            material.SetFloat("_ClearCoatMask", 0);
            // Same alpha makes the albedo/shadow branch weight identical. The
            // two frames differ only in the chromatic RD operator, not lighting.
            material.SetTexture("_DiffRampMap", Solid(new Color(.5f, .5f, .5f, .5f)));
            var neutral = Capture("31-rd-synthetic-neutral");
            var authoredTint = new Color(.33f, .035f, .024f, .5f);
            material.SetTexture("_DiffRampMap", Solid(authoredTint));
            var tinted = Capture("32-rd-synthetic-tinted");
            // Runtime RGBA32 fixtures quantize the authored values to UNorm8.
            // Use those exact stored values for the independent expected ratio.
            var stored = (Color)(Color32)authoredTint;
            float chroma = Mathf.Max(stored.r, Mathf.Max(stored.g, stored.b)) -
                Mathf.Min(stored.r, Mathf.Min(stored.g, stored.b));
            float expectedRG = (stored.r * chroma + 1 - chroma) /
                Mathf.Max(stored.g * chroma + 1 - chroma, .001f);
            float meanR = tinted.pixels.Average(p => p.r), meanG = tinted.pixels.Average(p => p.g);
            float actualRG = meanR / Mathf.Max(meanG, .001f);
            CheckThat("RD uses chroma-weighted tint instead of multiplying raw lookup RGB",
                neutral.Luma > .02f && Mathf.Abs(actualRG - expectedRG) < .03f,
                actualRG, "neutral luminance > 0.02; rendered R/G within 0.03 of independently computed 1 + chroma * (RGB - 1) ratio");
            float lumaRatio = tinted.Luma / Mathf.Max(neutral.Luma, .001f);
            CheckThat("RD tint preserves shadow/albedo branch luminance",
                neutral.Luma > .02f && lumaRatio > .98f && lumaRatio < 1.02f,
                lumaRatio, "same-alpha colored/neutral ramp luminance ratio in (0.98, 1.02)");

            material.SetTexture("_DiffRampMap", Solid(Color.clear));
            var zeroRamp = Capture("33-rd-zero-rgba");
            CheckThat("Zero RGB ramp does not erase the authored shadow branch",
                zeroRamp.Luma > .02f, zeroRamp.Luma,
                "nonzero albedo and shadow produce central luminance > 0.02 with an all-zero RGBA ramp");
            material.SetColor("_BaseColor", Color.black);
            var zeroEnergy = Capture("34-rd-zero-energy");
            CheckThat("Zero-energy ramp normalization stays finite and black",
                zeroEnergy.fullPixels.All(Finite) && zeroEnergy.Luma < .0001f,
                zeroEnergy.Luma, "every full-frame RGB finite and central luminance < 0.0001");
        }

        static void ClothSpecularChecks()
        {
            Reset(); material.SetFloat("_MaterialType", 1); material.SetFloat("_DebugMode", 5);
            material.SetFloat("_UsePackedMap", 1); material.SetFloat("_Metallic", 1);
            material.SetFloat("_Roughness", 1); material.SetFloat("_SpecularStrength", 1);
            material.SetFloat("_ClothBroadStrength", 0); material.SetFloat("_ClothAnisoStrength", 0);
            material.SetFloat("_ClearCoatMask", 0); material.SetFloat("_UseSpecRamp", 0);
            material.SetFloat("_SpecRampStrength", 1); material.SetFloat("_ClothRsStrength", 1);
            material.SetColor("_BaseColor", Color.gray);
            // The native packed workflow uses .04*P.G, independently of the
            // predecessor reconstruction's generic _SpecColor multiplier.
            material.SetColor("_SpecColor", new Color(.2f, .2f, .2f));
            var authoredPacked = new Color(0, 1, 1, .7f);
            material.SetTexture("_PackedMap", Solid(authoredPacked));
            key.transform.rotation = Quaternion.LookRotation(-new Vector3(.6f, .2f, -.77f).normalized);
            var native = Capture("35-cloth-native-no-rs");
            var packed = (Color)(Color32)authoredPacked;
            float roughness = 1 - packed.a;
            float expected = ReferenceClothSpecular(packed.r, packed.g, roughness, out _);
            float relativeError = Mathf.Abs(native.Luma - expected) / Mathf.Max(expected, .001f);
            CheckThat("Cloth native GGX matches independent half-vector, NDF and visibility math",
                expected > .01f && relativeError < .05f, relativeError,
                "CPU expected luminance > 0.01 and GPU relative luminance error < 5%; optional lobes and RS disabled");

            // Encode native RS U/V in independent RGB ratios. Blue is constant,
            // so the GGX scalar and equal-channel F0 cancel from R/B and G/B.
            authoredPacked.r = .8f; material.SetTexture("_PackedMap", Solid(authoredPacked));
            packed = (Color)(Color32)authoredPacked;
            material.SetTexture("_SpecRampMap", CoordinateLookup()); material.SetFloat("_UseSpecRamp", 1);
            var coordinateFrame = Capture("36-cloth-native-rs-coordinates");
            var mean = Mean(coordinateFrame);
            ReferenceClothSpecular(packed.r, packed.g, 1 - packed.a, out var expectedUV);
            float measuredU = (mean.r / Mathf.Max(mean.b, .001f) - .25f) / .75f;
            float measuredV = (mean.g / Mathf.Max(mean.b, .001f) - .25f) / .75f;
            CheckThat("Cloth RS U follows the native NDF coordinate",
                mean.b > .005f && Mathf.Abs(measuredU - Mathf.Clamp01(expectedUV.x)) < .015f,
                measuredU, "blue radiance > 0.005; decoded U within 0.015 of D_raw*(alphaSq+0.0001)");
            CheckThat("Cloth RS V follows metallic times perceptual roughness",
                mean.b > .005f && Mathf.Abs(measuredV - Mathf.Clamp01(expectedUV.y)) < .015f,
                measuredV, "blue radiance > 0.005; decoded V within 0.015 of (1-metallic)*(1-smoothness)");

            authoredPacked.r = 0; material.SetTexture("_PackedMap", Solid(authoredPacked));
            material.SetFloat("_ClothRsStrength", 0);
            var zeroRsWeight = Capture("37-cloth-native-rs-weight-zero");
            CheckThat("Cloth RS zero weight restores uncolored native GGX",
                Difference(native, zeroRsWeight) < .001f && native.Luma > .01f,
                Difference(native, zeroRsWeight), "central mean RGB difference from no-RS native lobe < 0.001");
            material.SetFloat("_ClothRsStrength", 1); material.SetFloat("_SpecRampStrength", 0);
            var zeroTintWeight = Capture("38-cloth-native-rs-tint-zero");
            CheckThat("Generic ramp tint zero cannot recolor the native cloth lobe a second time",
                Difference(native, zeroTintWeight) < .001f && native.Luma > .01f,
                Difference(native, zeroTintWeight), "central mean RGB difference from no-RS native lobe < 0.001");

            material.SetFloat("_UseSpecRamp", 0); material.SetTexture("_PackedMap", Solid(new Color(0, 1, 1, 1)));
            key.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            var mirrorLimit = Capture("39-cloth-native-near-mirror-boundary");
            float maximum = mirrorLimit.pixels.Max(p => Mathf.Max(p.r, Mathf.Max(p.g, p.b)));
            CheckThat("Cloth near-mirror NDF remains finite and respects the native lobe cap",
                mirrorLimit.fullPixels.All(Finite) && mirrorLimit.Luma > .1f && maximum <= .805f,
                maximum, "all RGB finite, visible lobe, and maximum <= 20*0.04 + 0.005");
            Reset();
        }

        static float ReferenceClothSpecular(float metallic, float reflectivity, float roughness, out Vector2 lookup)
        {
            // Independent CPU evaluation of HGRP_CharacterNPR_Fix 550-595.
            // The raw RG fixture is RGBA32(.5,.5,.5,.5); reconstruct its actual
            // quantized tangent-space normal and the procedural quad's TBN.
            var normalSample = (Color)(Color32)new Color(.5f, .5f, .5f, .5f);
            float x = normalSample.r * 2 - 1, y = normalSample.g * 2 - 1;
            var normal = new Vector3(x, y, -Mathf.Sqrt(Mathf.Clamp01(1 - x*x - y*y))).normalized;
            var view = -camera.transform.forward;
            var light = -key.transform.forward;
            var cameraToWorld = camera.cameraToWorldMatrix;
            var cameraBack = new Vector3(cameraToWorld.m02, cameraToWorld.m12, cameraToWorld.m22);
            var modified = new Vector3(cameraBack.x, light.y, cameraBack.z).normalized;
            var halfVector = (view * 3 + light + modified * 2).normalized;
            double nh = Math.Max(-1, Math.Min(1, Vector3.Dot(normal, halfVector)));
            double nv = Math.Max(0, Math.Min(1, Vector3.Dot(normal, view)));
            double alpha = Math.Max(roughness * roughness, .0078125);
            double alphaSq = alpha * alpha;
            double denominator = (nh * alphaSq - nh) * nh + 1;
            double ndf = alphaSq / Math.Max(denominator * denominator, 1e-12);
            double lobe = Math.Max(0, Math.Min(20, .5 * ndf / (2 * nv + alpha + .0001) - .00006103515625));
            lookup = new Vector2((float)(ndf * (alphaSq + .0001)), (1-metallic) * roughness);
            double f0 = (1-metallic) * .04 * reflectivity + metallic * .5;
            return (float)(f0 * lobe);
        }

        static Texture2D CoordinateLookup()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y=0; y<size; y++) for (int x=0; x<size; x++)
                pixels[y*size+x] = new Color(.25f + .75f * (x+.5f)/size, .25f + .75f * (y+.5f)/size, 1, 1);
            texture.SetPixels(pixels); texture.Apply(); disposable.Add(texture); return texture;
        }

        static void NativeHairFixture()
        {
            Reset();
            material.SetFloat("_MaterialType", 3); material.SetFloat("_HairNative", 1);
            material.SetFloat("_SpecularStrength", 1); material.SetFloat("_DebugMode", 5);
            material.SetFloat("_UsePackedMap", 1); material.SetFloat("_UseBumpMap", 1); material.SetFloat("_UseSpecBumpMap", 1);
            material.SetFloat("_BumpScale", 1); material.SetFloat("_SpecBumpScale", 1);
            material.SetFloat("_AnisotropyDirX", 0); material.SetFloat("_AnisotropyValue", .5f); material.SetFloat("_AnisotropyValue2", .5f);
            material.SetFloat("_AnisotropyRange2", .6f); material.SetFloat("_AnisotropyEdgeFade", 3); material.SetFloat("_AnisotropyIntensity", 1);
            material.SetColor("_AnisotropyColor2", new Color(.25f, .215f, .175f));
            material.SetFloat("_UseSpecRamp", 1); material.SetTexture("_SpecRampMap", FloatSolid(new Color(.25f,.25f,.25f,1)));
            material.SetTexture("_PackedMap", FloatSolid(new Color(1,.5f,1,.4f)));
            material.SetTexture("_BumpMap", FloatSolid(new Color(.5f,.5f,.5f,.5f)));
            // _BaseColor is a non-HDR Color property: Unity decodes it on GPU
            // upload in a Linear project. Use a linear float texture and a
            // neutral white color so the numeric fixture is exactly .4.
            material.SetTexture("_BaseMap", FloatSolid(new Color(.4f,.4f,.4f,1))); material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_StrokeScale", .2f); material.SetFloat("_StrokeOn", 1); material.DisableKeyword("_STROKE_ON");
            material.SetFloat("_SpecularLine", 1); material.DisableKeyword("_SPECULAR_LINE");
            material.SetFloat("_LineValue", .5f); material.SetFloat("_LineAmount", 2); material.SetFloat("_LineRange", .85f);
            material.SetFloat("_LineIntensity", .55f); material.SetFloat("_LineSaturation", 1); material.SetFloat("_UseLineMap", 1);
        }

        static void NativeHairChecks()
        {
            NativeHairFixture();
            var aligned = Capture("40-hair-native-aligned-lobes");
            // Aligned H=N, zero shifts: sin=1, strand=.5, ramp=.25,
            // primary=.125, secondary=.4*color2. Native .04*P.G and
            // primary-maximum suppression yield (.1,.08775,.07375).
            var alignedExpected = ReferenceAlignedHair(0);
            float error = ColorError(Mean(aligned), alignedExpected);
            CheckThat("Native Hair primary and suppressed secondary match absolute source math",
                aligned.Luma > .05f && error < .002f, error,
                "max mean RGB error < 0.002 from independent aligned .04*P.G/RS/secondary calculation");

            material.SetColor("_AnisotropyColor2", Color.black);
            material.SetTexture("_SpecRampMap", CoordinateLookup());
            var coordinates = Capture("41-hair-native-rs-zero-sign"); var mean = Mean(coordinates);
            float u = (mean.r / Mathf.Max(mean.b,.0001f) - .25f) / .75f;
            float v = (mean.g / Mathf.Max(mean.b,.0001f) - .25f) / .75f;
            CheckThat("Native Hair RS U is reflectivity times sin-power rather than NdotH",
                mean.b > .01f && Mathf.Abs(u-.5f) < .015f, u, "decoded U within 0.015 of P.G=.5 for sin=1");
            CheckThat("Native Hair zero toHalf uses the strict false RS V branch",
                mean.b > .01f && v < .015f, v, "decoded V < 0.015 when toHalf is exactly zero");
            material.SetFloat("_AnisotropyValue", .55f); var positive = Capture("42-hair-native-rs-positive-sign");
            material.SetFloat("_AnisotropyValue", .45f); var negative = Capture("43-hair-native-rs-negative-sign");
            var positiveMean = Mean(positive); var negativeMean = Mean(negative);
            float positiveV = (positiveMean.g / Mathf.Max(positiveMean.b,.0001f) - .25f) / .75f;
            float negativeV = (negativeMean.g / Mathf.Max(negativeMean.b,.0001f) - .25f) / .75f;
            float positiveU = (positiveMean.r / Mathf.Max(positiveMean.b,.0001f) - .25f) / .75f;
            float expectedShiftU = .5f * Mathf.Pow(1f/1.01f,100);
            CheckThat("Native Hair RS positive and negative shifts choose opposite V edges",
                positiveMean.b > .005f && negativeMean.b > .005f && positiveV > .985f && negativeV < .015f,
                positiveV-negativeV, "both blue channels > .005; positive V > .985 and negative V < .015");
            CheckThat("Native Hair RS U follows the authored 200-power shifted strand",
                Mathf.Abs(positiveU-expectedShiftU) < .015f, positiveU,
                "decoded U within .015 of .5*(1/1.01)^100, independently of V sign");

            NativeHairFixture();
            material.SetTexture("_HairStrokeMap", FloatSolid(Color.black)); var strokeOffBlack = Capture("44-hair-stroke-keyword-off-black");
            material.SetTexture("_HairStrokeMap", FloatSolid(Color.white)); var strokeOffWhite = Capture("45-hair-stroke-keyword-off-white");
            CheckThat("Native Hair ignores bound Stroke textures while its real keyword is disabled",
                Difference(strokeOffBlack,strokeOffWhite) < .0001f, Difference(strokeOffBlack,strokeOffWhite),
                "mean RGB difference < .0001 with _StrokeOn=1 but _STROKE_ON absent");
            material.EnableKeyword("_STROKE_ON"); var strokeOn = Capture("46-hair-stroke-keyword-on");
            error = ColorError(Mean(strokeOn),ReferenceAlignedHair(.2f));
            CheckThat("Native Hair Stroke keyword adds the source signed shift to both lobes",
                Difference(aligned,strokeOn) > .02f && error < .002f, error,
                "visible mean RGB difference > .02 and absolute CPU error < .002 for Stroke.R=1, scale=.2");
            material.SetFloat("_StrokeScale",0);var strokeScaleZero=Capture("46a-hair-stroke-keyword-on-zero-scale");
            CheckThat("Native Hair Stroke zero scale restores the aligned source lobes",
                ColorError(Mean(strokeScaleZero),alignedExpected) < .002f,ColorError(Mean(strokeScaleZero),alignedExpected),
                "absolute RGB error < .002 with _STROKE_ON present and scale=0");
            material.SetFloat("_StrokeScale",.2f);material.SetTexture("_HairStrokeMap",FloatSolid(new Color(.5f,.5f,.5f,1)));
            var neutralStroke=Capture("46b-hair-stroke-keyword-on-neutral-map");
            CheckThat("Native Hair neutral Stroke R preserves both unshifted lobes",
                ColorError(Mean(neutralStroke),alignedExpected) < .002f,ColorError(Mean(neutralStroke),alignedExpected),
                "absolute RGB error < .002 for Stroke.R=.5, independently of the nonzero scale");
            material.SetTexture("_HairStrokeMap",FloatSolid(Color.white));material.SetFloat("_StrokeScale",.1f);
            var smallStroke=Capture("46c-hair-stroke-keyword-on-small-scale");
            CheckThat("Native Hair small signed Stroke shift follows both native exponents",
                ColorError(Mean(smallStroke),ReferenceAlignedHair(.1f)) < .002f,ColorError(Mean(smallStroke),ReferenceAlignedHair(.1f)),
                "absolute RGB error < .002 for Stroke.R=1, scale=.1; exponent/secondary diagnostic");

            NativeHairFixture(); material.SetFloat("_DebugMode",4); material.SetFloat("_SpecularStrength",0);
            material.SetTexture("_HairLineMap", FloatSolid(new Color(.2f,.2f,.2f,1))); var lineOff = Capture("47-hair-line-keyword-off");
            material.SetTexture("_HairLineMap", FloatSolid(Color.white)); var lineOffWhite = Capture("48-hair-line-keyword-off-white");
            CheckThat("Native Hair ignores Line maps while its real keyword is disabled",
                Difference(lineOff,lineOffWhite) < .0001f, Difference(lineOff,lineOffWhite),
                "mean RGB difference < .0001 with _SpecularLine=1 but _SPECULAR_LINE absent");
            material.SetTexture("_HairLineMap", FloatSolid(new Color(.2f,.2f,.2f,1))); material.EnableKeyword("_SPECULAR_LINE");
            var lineOn = Capture("49-hair-line-keyword-on");
            const float expectedLine = .951875f; float lineRatio = lineOn.Luma / Mathf.Max(lineOff.Luma,.0001f);
            CheckThat("Native Hair Line darkens diffuse by the original reflectivity/primary composition",
                lineOff.Luma > .2f && Mathf.Abs(lineRatio-expectedLine) < .003f && lineOn.Luma < lineOff.Luma,
                lineRatio, "on/off diffuse ratio within .003 of .951875; it is a multiplicative darkening");
            material.SetTexture("_BaseMap",FloatSolid(new Color(.2f,.4f,.6f,1))); material.SetFloat("_LineSaturation",2.6f);
            var saturated = Capture("50-hair-line-native-saturation");
            var lineLit = new Color(.2f,.4f,.6f) * (.96f*expectedLine);
            float luminance = lineLit.r*.2126729f+lineLit.g*.7151522f+lineLit.b*.072175f;
            float saturation = expectedLine*(1-2.6f)+2.6f;
            var expectedSaturation = new Color(luminance+saturation*(lineLit.r-luminance),luminance+saturation*(lineLit.g-luminance),luminance+saturation*(lineLit.b-luminance));
            error = ColorError(Mean(saturated),expectedSaturation);
            CheckThat("Native Hair Line saturation preserves the original luma/chroma formula",
                error < .002f,error,"max mean RGB error < .002 from lineMod*(1-S)+S chroma multiplier");

            NativeHairFixture(); material.SetFloat("_DebugMode",4);
            var tangentR1 = Capture("51-hair-packed-r-frame-one");
            material.SetTexture("_PackedMap",FloatSolid(new Color(0,.5f,1,.4f))); var tangentR0 = Capture("52-hair-packed-r-frame-zero");
            CheckThat("Native Hair packed R does not remove diffuse through metallic workflow",
                tangentR0.Luma > .2f && Difference(tangentR1,tangentR0) < .0001f,Difference(tangentR1,tangentR0),
                "both frame choices retain diffuse; mean RGB difference < .0001 at aligned zero-shift light");
            material.SetFloat("_DebugMode",5); material.SetFloat("_AnisotropyValue",.55f); material.SetFloat("_AnisotropyValue2",.55f);
            key.transform.rotation = Quaternion.LookRotation(-new Vector3(.35f,.2f,-.91f).normalized);
            var frameR0 = Capture("53-hair-packed-r-oblique-zero");
            material.SetTexture("_PackedMap",FloatSolid(new Color(1,.5f,1,.4f))); var frameR1 = Capture("54-hair-packed-r-oblique-one");
            CheckThat("Native Hair packed R selects the anisotropy frame under oblique light",
                Difference(frameR0,frameR1) > .005f,Difference(frameR0,frameR1),"specular mean RGB difference > .005 with source frame blending");

            NativeHairFixture(); material.SetFloat("_DebugMode",2);
            material.SetTexture("_BumpMap",FloatSolid(new Color(.5f,.5f,.65f,.5f)));
            material.SetFloat("_UseSpecBumpMap",0); var splitOff = Capture("55-hair-split-spec-normal-off");
            material.SetFloat("_UseSpecBumpMap",1); var splitOn = Capture("56-hair-split-spec-normal-on");
            var specNormal = new Vector3(.3f,0,-Mathf.Sqrt(.91f)).normalized;
            error = ColorError(Mean(splitOn),new Color(specNormal.x*.5f+.5f,specNormal.y*.5f+.5f,specNormal.z*.5f+.5f));
            CheckThat("Native Hair HN BA independently reconstructs the specular normal",
                Difference(splitOff,splitOn) > .04f && error < .002f,error,
                "normal visualization changes > .04 and matches independent BA-derived normal within .002");
            material.SetFloat("_DebugMode",5); material.SetTexture("_BumpMap",FloatSolid(new Color(.5f,.5f,.5f,1)));
            var axial = Capture("57-hair-zero-xz-normal-boundary");
            CheckThat("Native Hair degenerate XZ normal remains finite and has zero edge response",
                axial.fullPixels.All(Finite) && axial.Luma < .0001f,axial.Luma,
                "all RGB finite; zero projected normal's edge-weighted specular luminance < .0001");
            Reset();
        }

        static Color ReferenceAlignedHair(float shift)
        {
            double squaredSin = 1.0/(1.0+shift*shift);
            double strand = .5*Math.Pow(squaredSin,100);
            double primary = strand*.25;
            // Source trunc is applied after float32 arithmetic. The authored
            // .6f is .60000002384, giving trunc((1-.6f)*200)=79, not 80.
            float range2 = .6f;
            int secondaryPower = (int)(Mathf.Max(1f-range2,0f)*200f);
            double secondary = .4*Math.Pow(squaredSin,secondaryPower*.5)*(1-primary);
            double first = .04*.5*primary*5;
            return new Color((float)(first+secondary*.25),(float)(first+secondary*.215),(float)(first+secondary*.175));
        }

        static void NativeSkinFixture(bool face = false)
        {
            Reset(); material.SetFloat("_MaterialType",face ? 2 : 0); material.SetFloat("_SkinNative",1);
            material.SetFloat("_UsePackedMap",0); material.SetFloat("_Metallic",0); material.SetFloat("_Reflectivity",.5f);
            material.SetFloat("_Roughness",.5f); material.SetFloat("_SpecularStrength",1); material.SetFloat("_DebugMode",5);
            material.SetTexture("_BumpMap",FloatSolid(new Color(.5f,.5f,.5f,1))); material.SetFloat("_BumpScale",1);
            material.SetTexture("_BaseMap",FloatSolid(new Color(.2f,.4f,.6f,1))); material.SetColor("_BaseColor",Color.white);
            material.SetFloat("_UseDiffRamp",1); material.SetTexture("_DiffRampMap",FloatSolid(Color.white));
            material.SetColor("_ShadowColor",Color.white); material.SetFloat("_ShadowColorBrightness",1);
            material.SetFloat("_ShadowColorSaturation",1); material.SetFloat("_ShadowDiffuseScale",1);
            material.SetFloat("_SkinLutStrength",0); material.SetFloat("_SkinSSSStrength",0); material.SetFloat("_ClearCoatMask",0);
            material.SetFloat("_SkinRimOffScale",0); material.SetFloat("_FaceRimOffScale",0); material.SetColor("_SDFRimColor",Color.white);
            material.SetFloat("_FaceHighlightStrength",0); material.SetFloat("_FaceLipStrength",1); material.SetFloat("_FaceRimStrength",0);
            material.SetFloat("_UseNativeHighlight",0); material.DisableKeyword("_HIGHLIGHT_MAP");
            material.SetFloat("_UseEmotionMap",0); material.SetFloat("_EmotionBlend",0); material.DisableKeyword("_EMOTION_MAP");
            material.SetFloat("_SkinNativeReferenceFrameEnabled",0); material.SetFloat("_UseSpecRamp",0);
            material.SetTexture("_SDFMask",FloatSolid(new Color(1,1,0,0))); material.SetTexture("_SDFLightmap",FloatSolid(Color.white));
            material.SetFloat("_FaceSDFChannelMode",3); material.SetFloat("_FaceGeometryBlend",1);
            material.SetFloat("_DirectIntensity",1); material.SetFloat("_OcclusionStrength",1);
            // A colored generic SpecColor must not recolor native Skin F0.
            material.SetColor("_SpecColor",Color.red);
        }

        static void NativeSkinChecks()
        {
            var filter=surface.GetComponent<MeshFilter>();var oldMesh=filter.sharedMesh;
            var oldPosition=camera.transform.position;var oldRotation=camera.transform.rotation;
            var oldScale=surface.transform.localScale;
            var oldFlags=Shader.GetGlobalVector("_EndfieldExternalFlags");
            var oldSelfShadow=Shader.GetGlobalTexture("_EndfieldSelfShadowTexture");
            try
            {
                Shader.SetGlobalVector("_EndfieldExternalFlags",Vector4.zero);
                NativeSkinFixture();
                var aligned=Capture("70-skin-native-body-aligned-ndf");
                var expected=ReferenceNativeSkinSpecular(.5f,.5f,0,new Color(.2f,.4f,.6f));
                float error=ColorError(Mean(aligned),expected);
                CheckThat("Native Skin body NDF and dielectric F0 match absolute release math",
                    aligned.Luma > .05f && error < .002f,error,
                    "max RGB error < .002 for native capped NDF*.04*.5, without generic SpecColor, Schlick, PI or NdotL");
                key.transform.rotation=Quaternion.LookRotation(-new Vector3(.35f,.2f,-.915f).normalized);
                var oblique=Capture("71-skin-native-body-oblique-ndf");
                expected=ReferenceNativeSkinSpecular(.5f,.5f,0,new Color(.2f,.4f,.6f));
                error=ColorError(Mean(oblique),expected);
                CheckThat("Native Skin oblique lobe follows the camera-modified half-vector",
                    expected.r > .01f && error < .002f,error,
                    "absolute RGB error < .002 from independently evaluated 3V+L+2*cameraModified at castShadow=1");
                material.SetFloat("_ExternalSelfShadow",1);
                Shader.SetGlobalTexture("_EndfieldSelfShadowTexture",FloatSolid(new Color(.4f,.4f,.4f,1)));
                Shader.SetGlobalVector("_EndfieldExternalFlags",new Vector4(1,0,0,0));
                var shadowed=Capture("71a-skin-native-shadow-dependent-half-vector");
                expected=ReferenceNativeSkinSpecular(.5f,.5f,0,new Color(.2f,.4f,.6f),.4f)*.7f;
                error=ColorError(Mean(shadowed),expected);
                CheckThat("Native Skin explicit shadow input changes its half-vector before lobe evaluation",
                    shadowed.Luma > .005f && error < .002f && Difference(oblique,shadowed) > .005f,error,
                    "a=.4 source half-vector and current adapter (.5+.5*a)=.7; absolute RGB error < .002");
                Shader.SetGlobalVector("_EndfieldExternalFlags",Vector4.zero);
                NativeSkinFixture(); material.SetFloat("_Roughness",0);
                var mirror=Capture("72-skin-native-zero-roughness-boundary");
                error=ColorError(Mean(mirror),new Color(.4f,.4f,.4f));
                CheckThat("Native Skin zero perceptual roughness stays finite and reaches its original cap",
                    mirror.fullPixels.All(Finite) && error < .002f,error,
                    "alpha floor .0078125 and lobe cap 20 give RGB=.04*.5*20=.4 within .002");

                NativeSkinFixture(); material.SetFloat("_SpecularStrength",0);material.SetFloat("_DebugMode",4);
                var diffuse=Capture("73-skin-native-diffuse-energy");
                expected=new Color(.2f,.4f,.6f)*.96f;error=ColorError(Mean(diffuse),expected);
                CheckThat("Native Skin diffuse retains the original .96 dielectric energy factor",
                    error < .002f,error,"absolute RGB equals linear base (.2,.4,.6)*.96 within .002");
                material.SetFloat("_Metallic",.25f);var metallicDiffuse=Capture("74-skin-native-metallic-diffuse-energy");
                expected=new Color(.2f,.4f,.6f)*(.96f*.75f);error=ColorError(Mean(metallicDiffuse),expected);
                CheckThat("Native Skin applies metallic diffuse energy exactly once",
                    error < .002f,error,"absolute RGB equals base*.96*(1-.25), not a duplicate metallic factor, within .002");

                NativeSkinFixture(true);material.SetFloat("_Reflectivity",1);
                material.SetTexture("_SDFMask",FloatSolid(new Color(1,.25f,0,0)));
                var quarter=Capture("75-skin-native-face-cmm-g-quarter");
                expected=ReferenceNativeSkinSpecular(.25f,.5f,0,new Color(.2f,.4f,.6f));
                error=ColorError(Mean(quarter),expected);
                CheckThat("Native Skin face CMM G scales the dielectric F0 before the NDF",
                    quarter.Luma > .02f && error < .002f,error,
                    "CMM.G=.25, Specular=1 gives F0=.01; absolute native lobe RGB error < .002");
                material.SetTexture("_SDFMask",FloatSolid(new Color(1,0,0,0)));
                var noFaceSpec=Capture("76-skin-native-face-cmm-g-zero");
                CheckThat("Native Skin face CMM G zero suppresses direct dielectric specular",
                    noFaceSpec.Luma < .0001f,noFaceSpec.Luma,
                    "luminance < .0001 at CMM.G=0; no generic GGX or legacy face highlight leakage");

                NativeSkinFixture(true);material.SetFloat("_DebugMode",4);material.SetFloat("_SpecularStrength",0);
                material.SetTexture("_BaseMap",FloatSolid(new Color(.4f,.4f,.4f,1)));
                material.SetColor("_SDFRimColor",Color.red);material.SetFloat("_FaceRimOffScale",1);material.SetFloat("_SkinRimOffScale",.2f);
                var normal=new Vector3(Mathf.Sqrt(.75f),0,-.5f);
                var tilted=Object.Instantiate(mesh);tilted.name="Native Skin constant tilted normal";disposable.Add(tilted);
                tilted.normals=Enumerable.Repeat(normal,4).ToArray();
                var tangent=Vector3.Cross(normal,Vector3.up).normalized;
                tilted.tangents=Enumerable.Repeat(new Vector4(tangent.x,tangent.y,tangent.z,-1),4).ToArray();filter.sharedMesh=tilted;
                material.SetTexture("_SDFMask",FloatSolid(new Color(0,1,0,0)));
                var rimR0=Capture("77-skin-native-face-rim-cmm-r-zero");
                error=ColorError(Mean(rimR0),new Color(.384f,.384f,.384f));
                CheckThat("Native Skin CMM R zero removes the albedo rim tint",error < .002f,error,
                    "grazing-normal diffuse stays .4*.96 gray within .002 when CMM.R=0");
                material.SetTexture("_SDFMask",FloatSolid(new Color(1,1,0,0)));
                var rimFace=Capture("78-skin-native-face-rim-face-scale");
                error=ColorError(Mean(rimFace),new Color(.384f,.2208f,.2208f));
                CheckThat("Native Skin SDFRimColor tints albedo through the original CMM R formula",
                    error < .002f,error,"NdotV=.5, CMM.R/G=1 and FaceScale=1 yield rim=.425 and diffuse (.384,.2208,.2208)");
                material.SetTexture("_SDFMask",FloatSolid(new Color(1,1,1,0)));
                var rimBodyScale=Capture("79-skin-native-face-rim-cmm-b-skin-scale");
                error=ColorError(Mean(rimBodyScale),new Color(.384f,.35136f,.35136f));
                CheckThat("Native Skin CMM B blends FaceRimOffScale to SkinRimOffScale",
                    error < .002f,error,"CMM.B=1 selects SkinScale=.2, rim=.085; RGB within .002 of (.384,.35136,.35136)");
                material.SetTexture("_SDFMask",FloatSolid(new Color(1,0,0,0)));
                var rimCameraGate=Capture("80-skin-native-face-rim-camera-gate");
                error=ColorError(Mean(rimCameraGate),new Color(.384f,.384f,.384f));
                CheckThat("Native Skin CMM G zero retains the original reference-camera rim gate",
                    error < .002f,error,"object-reference cameraForwardXZ=-1 gates face rim to zero when CMM.G=0");

                // The release LUT is indexed after Emotion but before albedo
                // rim. Exercise the actual diffuse composition, not debug 11,
                // which samples the lookup directly and could miss a bad wire.
                NativeSkinFixture(true);material.SetFloat("_DebugMode",4);material.SetFloat("_SpecularStrength",0);
                material.SetTexture("_EmotionMap",FloatSolid(new Color(.6f,.2f,.4f,.5f)));
                material.SetFloat("_UseEmotionMap",1);material.EnableKeyword("_EMOTION_MAP");material.SetFloat("_EmotionBlend",.4f);
                material.SetFloat("_FaceRimOffScale",1);material.SetTexture("_SDFMask",FloatSolid(new Color(1,1,0,0)));
                material.SetTexture("_SkinShadowLUT",IdentitySkinLookup());material.SetFloat("_SkinLutStrength",1);
                material.SetFloat("_SkinLutLayout",0);material.SetFloat("_SkinLutFlipY",0);
                material.SetFloat("_UseDiffRamp",0);material.SetFloat("_ShadowThreshold",2);
                material.SetColor("_SDFRimColor",Color.white);var lutNeutral=Capture("80a-skin-native-lut-before-rim-neutral");
                var emotionAlbedo=new Color(.28f,.36f,.56f);
                expected=new Color(Mathf.LinearToGammaSpace(emotionAlbedo.r),Mathf.LinearToGammaSpace(emotionAlbedo.g),Mathf.LinearToGammaSpace(emotionAlbedo.b))*.96f;
                error=ColorError(Mean(lutNeutral),expected);
                CheckThat("Native Skin shadow LUT indexes the post-Emotion pre-rim color",
                    error < .004f,error,"actual dark diffuse RGB equals identity LUT of Emotion result (.28,.36,.56), times .96, within .004");
                material.SetColor("_SDFRimColor",Color.red);var lutRim=Capture("80b-skin-native-lut-before-rim-tinted");
                error=ColorError(Mean(lutRim),expected);float lutDifference=Difference(lutNeutral,lutRim);
                CheckThat("Native Skin changing albedo rim tint cannot move the shadow LUT index",
                    error < .004f && lutDifference < .0001f,Mathf.Max(error,lutDifference),
                    "white-to-red SDFRimColor leaves the actual shadow branch identical within .0001, and absolute pre-rim LUT RGB within .004");
                material.SetFloat("_ShadowThreshold",-1);var lutBrightRim=Capture("80c-skin-native-lut-rim-active-positive-control");
                expected=new Color(emotionAlbedo.r,emotionAlbedo.g*.575f,emotionAlbedo.b*.575f)*.96f;
                error=ColorError(Mean(lutBrightRim),expected);
                CheckThat("Native Skin pre-rim LUT regression keeps a real active rim positive control",
                    error < .002f && Difference(lutNeutral,lutBrightRim) > .08f,error,
                    "bright branch at NdotV=.5 still has rim=.425 and RGB=EmotionAlbedo*(1,.575,.575)*.96 within .002");
                filter.sharedMesh=oldMesh;

                NativeSkinFixture(true);filter.sharedMesh=ConstantUV(new Vector2(.4f,.6f));material.SetFloat("_DebugMode",1);
                material.SetTexture("_BaseMap",FloatSolid(new Color(.2f,.4f,.6f,.7f)));material.SetColor("_BaseColor",Color.red);
                var atlasColors=new[] {new Color(.8f,.2f,.1f,.5f),new Color(.1f,.7f,.3f,.5f),new Color(.4f,.1f,.9f,.5f),new Color(.6f,.5f,.2f,.5f)};
                var atlas=new Texture2D(2,2,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                atlas.SetPixels(atlasColors);atlas.Apply();disposable.Add(atlas);material.SetTexture("_EmotionMap",atlas);
                material.SetFloat("_UseEmotionMap",1);material.SetFloat("_EmotionBlend",.4f);material.SetFloat("_EmotionIndex",3);
                material.DisableKeyword("_EMOTION_MAP");var emotionOff=Capture("81-skin-emotion-keyword-off");
                var baseEmotion=new Color(.2f,0,0);
                error=ColorError(Mean(emotionOff),baseEmotion);
                CheckThat("Native Skin Emotion property cannot bypass its real keyword",
                    error < .002f,error,"_UseEmotionMap=1 and nonzero atlas/blend retain base RGB when _EMOTION_MAP is absent");
                material.EnableKeyword("_EMOTION_MAP");
                for(int index=0;index<4;index++)
                {
                    material.SetFloat("_EmotionIndex",index);var emotion=Capture((82+index)+"-skin-emotion-atlas-cell-"+index);
                    expected=baseEmotion*.8f+atlasColors[index]*.2f;error=ColorError(Mean(emotion),expected);
                    CheckThat("Native Skin Emotion atlas cell "+index+" uses source UV and alpha blend",
                        error < .002f,error,"RGB within .002 of .8*(baseRGB*BaseColor)+.2*atlasRGB; atlas RGB is not tinted by red BaseColor again");
                }
                material.SetFloat("_EmotionBlend",0);var emotionBlend0=Capture("86-skin-emotion-blend-zero");
                error=ColorError(Mean(emotionBlend0),baseEmotion);
                CheckThat("Native Skin Emotion zero blend restores the original base RGB",
                    error < .002f,error,"keyword remains on but EmotionBlend=0 yields base RGB within .002");

                NativeSkinFixture(true);filter.sharedMesh=ConstantUV(new Vector2(.3f,.55f));surface.transform.localScale=new Vector3(2,2,1);
                camera.transform.position=Origin+new Vector3(-1,-1.5f,-3);camera.transform.LookAt(Origin);
                var highlightBase=FloatSolid(new Color(0,0,0,1));highlightBase.filterMode=FilterMode.Bilinear;
                material.SetTexture("_BaseMap",highlightBase);material.SetFloat("_DebugMode",0);material.SetFloat("_SpecularStrength",0);
                material.SetTexture("_FaceLipMap",CoordinateLookup());material.SetFloat("_UseNativeHighlight",1);
                material.SetVector("_HighlightMapVector",Vector4.zero);material.SetFloat("_FaceLipLightFade",10);
                material.DisableKeyword("_HIGHLIGHT_MAP");var highlightOff=Capture("87-skin-highlight-keyword-off");
                CheckThat("Native Skin Highlight property cannot bypass its real keyword",
                    highlightOff.Luma < .0001f,highlightOff.Luma,"black base/specular with _UseNativeHighlight=1 stays black while _HIGHLIGHT_MAP is absent");
                material.EnableKeyword("_HIGHLIGHT_MAP");var highlightNeutral=Capture("88-skin-highlight-rgb-neutral-offset");
                var uv=new Vector2(.3f,.55f);expected=ReferenceCoordinateColor(uv);error=ColorError(Mean(highlightNeutral),expected);
                CheckThat("Native Skin Highlight preserves all original RGB channels",
                    error < .004f,error,"RGB lookup at (.3,.55) matches (.25+.75U,.25+.75V,1) within .004; no red-only lip mask or SpecColor tint");
                var view=-camera.transform.forward;
                // The source uses the actual reference columns, including their
                // scale. This fixture scales the quad by 2 for tilted-camera
                // coverage; normalizing its columns would halve the offsets.
                var referenceX=surface.transform.localToWorldMatrix.MultiplyVector(Vector3.right);
                var referenceY=surface.transform.localToWorldMatrix.MultiplyVector(Vector3.up);
                float viewX=Vector3.Dot(view,referenceX),viewY=Vector3.Dot(view,referenceY);
                material.SetVector("_HighlightMapVector",new Vector4(.2f,0,0,0));var highlightX=Capture("89-skin-highlight-offset-x");
                var xUV=uv+new Vector2(viewX*.2f,0);expected=ReferenceCoordinateColor(xUV);error=ColorError(Mean(highlightX),expected);
                CheckThat("Native Skin Highlight X uses the reference X dot view",
                    error < .004f && Mathf.Abs(Mean(highlightX).r-Mean(highlightNeutral).r) > .03f,error,
                    "absolute RGB within .004 of UV+(.2*dot(V,referenceX),0), retaining the fixture's column length 2");
                material.SetVector("_HighlightMapVector",new Vector4(0,-.15f,0,0));var highlightY=Capture("90-skin-highlight-offset-y");
                var yUV=uv+new Vector2(0,viewY*-.15f);expected=ReferenceCoordinateColor(yUV);error=ColorError(Mean(highlightY),expected);
                CheckThat("Native Skin Highlight Y uses the independent reference Y dot view",
                    error < .004f && Mathf.Abs(Mean(highlightY).g-Mean(highlightNeutral).g) > .03f,error,
                    "absolute RGB within .004 of UV+(0,-.15*dot(V,referenceY)), retaining the fixture's column length 2");
                material.SetVector("_HighlightMapVector",new Vector4(.2f,-.15f,0,0));var highlightXY=Capture("91-skin-highlight-offset-xy");
                expected=ReferenceCoordinateColor(uv+new Vector2(viewX*.2f,viewY*-.15f));error=ColorError(Mean(highlightXY),expected);
                CheckThat("Native Skin Highlight composes both authored offsets without replacing RGB",
                    error < .004f,error,"combined XY UV shift matches all three lookup channels within .004");
                key.transform.rotation=Quaternion.LookRotation(Vector3.back);var highlightBack=Capture("92-skin-highlight-backlight-no-front-fade");
                float difference=Difference(highlightXY,highlightBack);
                CheckThat("Native Skin Highlight has no invented light-facing fade",
                    highlightBack.Luma > .3f && difference < .0001f,difference,
                    "same white RD alpha gives identical front/back-light highlight despite legacy FaceLipLightFade=10");
                material.SetFloat("_ShadowDiffuseScale",.7f);material.SetTexture("_DiffRampMap",FloatSolid(new Color(1,1,1,.4f)));
                var highlightRamp=Capture("93-skin-highlight-urp-rd-alpha-adapter");
                expected=ReferenceCoordinateColor(uv+new Vector2(viewX*.2f,viewY*-.15f))*(.82f*.7f);error=ColorError(Mean(highlightRamp),expected);
                CheckThat("Native Skin current URP Highlight adapter uses the declared RD-alpha radiance factor",
                    error < .004f,error,"RD.a=.4, shadowScale=.7 yield lerp(.7,1,.4)*(.5+.5*.4)=.574, absolute RGB error < .004; not original CP validation");
            }
            finally
            {
                Shader.SetGlobalVector("_EndfieldExternalFlags",oldFlags);Shader.SetGlobalTexture("_EndfieldSelfShadowTexture",oldSelfShadow);
                filter.sharedMesh=oldMesh;surface.transform.localScale=oldScale;camera.transform.SetPositionAndRotation(oldPosition,oldRotation);Reset();
            }
        }

        static Color ReferenceCoordinateColor(Vector2 uv) => new Color(.25f+.75f*uv.x,.25f+.75f*uv.y,1);

        static void NativeSkinNormalChecks()
        {
            var filter=surface.GetComponent<MeshFilter>();var oldMesh=filter.sharedMesh;
            var oldPosition=camera.transform.position;var oldRotation=camera.transform.rotation;
            var oldScale=surface.transform.localScale;var oldFlags=Shader.GetGlobalVector("_EndfieldExternalFlags");
            try
            {
                Shader.SetGlobalVector("_EndfieldExternalFlags",Vector4.zero);
                filter.sharedMesh=mesh;surface.transform.localScale=Vector3.one;
                camera.transform.position=Origin+Vector3.back*3;camera.transform.LookAt(Origin);
                NativeSkinFixture();material.SetFloat("_DebugMode",2);
                var raw=new Color(.875f,.25f,.125f,.75f);
                material.SetTexture("_BumpMap",FloatSolid(raw));material.SetFloat("_BumpScale",.5f);
                const float tolerance=.001f;
                // Release body PS lines 319-324, 338-346. All authored inputs
                // are exact binary fractions, including half texture storage.
                // R*A gives X=5/16, G gives Y=-1/2, unscaled Z=sqrt(167)/16.
                // Scale XY by 1/2, then normalize in our known quad frame:
                // WS=(5,-8,-sqrt(668))/sqrt(757). Evaluate in float64 rather
                // than reusing shader code or Unity's normal helper.
                double length=Math.Sqrt(757);
                var expectedWS=new[]{5/length,-8/length,-Math.Sqrt(668)/length};
                var reference=RecordNormalReference("98-skin-native-body-normal-alpha-and-scale",raw,.5f,expectedWS,
                    "Selected original body PS 319-324 and 338-346; WS=(5,-8,-sqrt(668))/sqrt(757), tangent=+X, bitangent=+Y, geometry=-Z.");
                var nonflat=Capture(reference.capture);
                float error=ColorError(Mean(nonflat),NormalReferenceColor(reference));
                CheckThat("Native Skin Body nonflat normal preserves R times alpha and reconstructs Z before XY scale",
                    error < tolerance,error,
                    "float64 encoded RGB=(.5908640455231018,.3546175271630372,.0303111010221920), max error < .001; wrong alpha/order differ by .20914/.02038");

                material.SetFloat("_BumpScale",0);
                reference=RecordNormalReference("99-skin-native-body-normal-zero-scale",raw,0,new[]{0.0,0.0,-1.0},
                    "Same nonflat texture; native BumpScale=0 early return (0,0,1) must produce the known quad's -Z geometry normal.");
                var zeroScale=Capture(reference.capture);error=ColorError(Mean(zeroScale),NormalReferenceColor(reference));
                CheckThat("Native Skin Body zero BumpScale restores geometric normal despite nonflat texture alpha",
                    error < tolerance && Difference(nonflat,zeroScale) > .05f,error,
                    "encoded geometric normal (.5,.5,0) within .001; nonflat/zero-scale RGB difference > .05 proves the normal input was active");

                // Re-run the real importer on the real target DTO, in its own
                // audit directory. Do not manually force BumpScale=0: this
                // observation specifically guards the empty-slot import chain.
                const string inputPath="Assets/EndfieldLocal/Original/unity_material_inputs.json";
                if(!EndfieldOriginalMaterials.Enabled || !File.Exists(inputPath))
                    throw new InvalidOperationException("Original Face normal regression requires Original source mode and the actual target material DTO at "+inputPath);
                var inputs=JsonUtility.FromJson<EndfieldOriginalMaterials.MaterialDocument>(File.ReadAllText(inputPath));
                var source=inputs?.materials?.SingleOrDefault(x=>x.name=="M_actor_endminf_face_01");
                if(source==null)throw new InvalidOperationException("Target original Face DTO is missing; no synthetic substitute is permitted for its normal import regression.");
                var bumpSlot=source.textures?.SingleOrDefault(x=>x.name=="_BumpMap");
                bool noNormalKeyword=!(source.keywords??Array.Empty<string>()).Contains("_NORMALMAP");
                bool emptySourceSlot=bumpSlot!=null && string.IsNullOrEmpty(bumpSlot.textureName);
                string importOutput=Path.Combine(output,"OriginalFaceNormalImport");
                EndfieldOriginalMaterials.BeginImport(importOutput);
                bool imported=EndfieldOriginalMaterials.Apply(material,source.name,importOutput);
                bool importedEmptySlot=material.GetTexture("_BumpMap")==null;
                bool importState=imported && noNormalKeyword && emptySourceSlot && importedEmptySlot
                    && material.GetFloat("_BumpScale")==0 && material.GetFloat("_NormalEncoding")==1
                    && material.GetFloat("_SkinNative")==1 && material.GetFloat("_MaterialType")==2;
                CheckThat("Original Face empty normal import selects native zero-scale geometric-normal path",
                    importState,material.GetFloat("_BumpScale"),
                    "fresh actual DTO import: no _NORMALMAP, source/target BumpMap slot empty, BumpScale=0, RawRG=1, SkinNative=1, MaterialType=Face; no manual scale override");
                if(!importState)throw new InvalidOperationException("Original Face import did not preserve its source-backed empty-normal/zero-scale contract; first draw was not substituted.");
                var tilted=Object.Instantiate(mesh);tilted.name="Original Face empty-normal tilted geometry fixture";disposable.Add(tilted);
                tilted.normals=Enumerable.Repeat(new Vector3(.6f,0,-.8f),4).ToArray();
                tilted.tangents=Enumerable.Repeat(new Vector4(.8f,0,.6f,-1),4).ToArray();filter.sharedMesh=tilted;
                material.SetFloat("_DebugMode",2);material.SetFloat("_OutlineStrength",0);material.SetFloat("_Cull",0);
                reference=RecordNormalReference("100-skin-native-original-face-empty-normal-import",Color.clear,0,new[]{.6,0.0,-.8},
                    "Actual original Face DTO has no _NORMALMAP and empty BumpMap; importer line 265 sets BumpScale=0; native early return preserves independently tilted geometry normal (3/5,0,-4/5).");
                reference.originalFaceImport=true;reference.sourceNormalKeywordAbsent=noNormalKeyword;
                reference.sourceNormalSlotEmpty=emptySourceSlot;reference.importedNormalSlotEmpty=importedEmptySlot;
                reference.sourceBumpScale=source.floats?.SingleOrDefault(x=>x.name=="_BumpScale")?.value ?? float.NaN;
                var faceGeometry=Capture(reference.capture);error=ColorError(Mean(faceGeometry),NormalReferenceColor(reference));
                CheckThat("Original Face empty BumpMap after import renders the actual tilted geometric normal",
                    error < tolerance,error,
                    "first draw after fresh original import gives encoded (3/5,0,-4/5)*.5+.5=(.8,.5,.1) within .001, without setting its BumpScale manually");
            }
            finally
            {
                filter.sharedMesh=oldMesh;surface.transform.localScale=oldScale;
                camera.transform.SetPositionAndRotation(oldPosition,oldRotation);Shader.SetGlobalVector("_EndfieldExternalFlags",oldFlags);Reset();
            }
        }

        static NormalReference RecordNormalReference(string capture,Color raw,float scale,double[] normalWS,string evidence)
        {
            var reference=new NormalReference {capture=capture,rawRGBA=raw,bumpScale=scale,normalWS64=normalWS,
                encodedRGB64=normalWS.Select(x=>(x+1)*.5).ToArray(),evidence=evidence,tolerance=.001f,
                toleranceBasis=".001 covers two worst-case binary16 encoded-normal ULP near .5..1 (2*2^-11=.0009765625) plus float32/readback rounding; Float render target, no PNG quantization. Alpha/order mutations are .20914/.02038 away."};
            report.normalReferences.Add(reference);return reference;
        }

        static Color NormalReferenceColor(NormalReference reference) =>
            new Color((float)reference.encodedRGB64[0],(float)reference.encodedRGB64[1],(float)reference.encodedRGB64[2]);

        static Texture2D IdentitySkinLookup()
        {
            // Each texel stores its logical RGB cube coordinate in a linear
            // Float texture. Bilinear XY and explicit Z interpolation should
            // recover the shader's sRGB-coordinate lookup input exactly.
            var texture=new Texture2D(1024,32,TextureFormat.RGBAFloat,false,true)
                {name="Identity native Skin 32-cube LUT",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var colors=new Color[1024*32];
            for(int b=0;b<32;b++)for(int g=0;g<32;g++)for(int r=0;r<32;r++)
                colors[g*1024+b*32+r]=new Color(r/31f,g/31f,b/31f,1);
            texture.SetPixels(colors);texture.Apply();disposable.Add(texture);return texture;
        }

        static Color ReferenceNativeSkinSpecular(float reflectivity,float perceptualRoughness,float metallic,Color albedo,float castShadow=1)
        {
            // Independent scalar evaluation of release face lines 986-1029 and
            // body 1186-1209. This fixture uses exact flat FloatSolid normal RG.
            var normal=Vector3.back;var view=-camera.transform.forward;var light=-key.transform.forward;
            var cameraToWorld=camera.cameraToWorldMatrix;
            var cameraBack=new Vector3(cameraToWorld.m02,cameraToWorld.m12,cameraToWorld.m22);
            var modified=new Vector3(cameraBack.x,.5f+castShadow*(light.y-.5f),cameraBack.z).normalized;
            var h=(view*(castShadow+2)+light*castShadow+modified*2).normalized;
            double nh=Vector3.Dot(normal,h),nv=Math.Max(0,Math.Min(1,Vector3.Dot(normal,view)));
            double alpha=Math.Max(perceptualRoughness*perceptualRoughness,.0078125),alphaSquared=alpha*alpha;
            double denominator=(nh*alphaSquared-nh)*nh+1,denominatorSquared=denominator*denominator;
            double distribution=denominatorSquared!=alphaSquared ? alphaSquared/denominatorSquared : 1;
            double lobe=Math.Max(0,Math.Min(20,distribution*.5/(nv*2+alpha+.0001)-.00006103515625));
            float dielectric=.04f*reflectivity;
            return Color.LerpUnclamped(new Color(dielectric,dielectric,dielectric),albedo,metallic)*(float)lobe;
        }

        static void NativeEyeChecks()
        {
            var filter = surface.GetComponent<MeshFilter>(); var oldMesh = filter.sharedMesh;
            var oldPosition = camera.transform.position; var oldRotation = camera.transform.rotation;
            var oldScale = surface.transform.localScale;
            try
            {
                Reset(); material.SetFloat("_MaterialType",4); material.SetFloat("_EyeNative",1);
                filter.sharedMesh=ConstantUV(new Vector2(.5f,.5f));
                material.SetTexture("_BaseMap",FloatSolid(new Color(0,0,0,1)));
                material.SetFloat("_UseDiffRamp",1); material.SetTexture("_DiffRampMap",FloatSolid(new Color(1,1,1,.4f)));
                material.SetFloat("_ShadowDiffuseScale",.7f); material.SetFloat("_EyeMatcapStrength",.8f);
                var cap = new Color(.2f,.4f,.6f,.3f); var capColor = new Color(.1f,.2f,.4f,.5f);
                material.SetTexture("_EyeMatcap",FloatSolid(cap)); material.SetColor("_EyeMatcapColor",capColor);
                var matcap = Capture("58-eye-native-matcap-rgba");
                float intensity = Mathf.Lerp(.7f,1,.4f)*(.4f*.5f+.5f)*.8f;
                var expected = new Color(cap.r*capColor.a+cap.a*capColor.r,cap.g*capColor.a+cap.a*capColor.g,cap.b*capColor.a+cap.a*capColor.b)*intensity;
                float error = ColorError(Mean(matcap),expected);
                CheckThat("Native Eye MatCap matches original RGBA cross-blend and RD-alpha intensity",
                    matcap.Luma > .05f && error < .002f,error,
                    "absolute RGB error < .002 for (tex.rgb*color.a+tex.a*color.rgb)*lerp(.7,1,RD.a)*(.5+.5*RD.a)*strength");
                material.SetFloat("_EyeMatcapStrength",0); var capOff = Capture("59-eye-native-matcap-off");
                CheckThat("Native Eye MatCap strength gates the complete lobe",capOff.Luma < .0001f,capOff.Luma,"black albedo plus zero MatCap yields luminance < .0001");
                material.SetFloat("_SpecularStrength",3); material.SetFloat("_Reflectivity",1); material.SetFloat("_DebugMode",5);
                var irisGgx = Capture("60-eye-native-no-generic-ggx");
                material.SetFloat("_EyeNative",0); material.SetFloat("_EyeParallax",0); var browGgx = Capture("61-eye-brow-no-generic-ggx");
                CheckThat("Eye-family iris and brow reject unsourced generic GGX",
                    irisGgx.Luma < .0001f && browGgx.Luma < .0001f,Mathf.Max(irisGgx.Luma,browGgx.Luma),
                    "both native iris and non-iris Eye-family direct-specular luminance < .0001 even with reflectivity=1 and strength=3");

                material.SetFloat("_EyeNative",1); material.SetFloat("_DebugMode",0); material.SetFloat("_SpecularStrength",0);
                material.SetTexture("_DiffRampMap",FloatSolid(Color.white));
                material.SetTexture("_BaseMap",FloatSolid(new Color(.25f,.25f,.25f,0)));
                material.SetFloat("_EyeScatteringStrength",0); material.SetFloat("_EyeHighlightStrength",1);
                material.SetColor("_EyeHighlightColor",new Color(2,.5f,.25f));
                var irisInterior = Capture("62-eye-uv-circle-interior");
                filter.sharedMesh=ConstantUV(new Vector2(.99f,.99f)); var exterior = Capture("63-eye-uv-circle-exterior");
                float interiorError=ColorError(Mean(irisInterior),new Color(.25f,.25f,.25f));
                float exteriorError=ColorError(Mean(exterior),new Color(.5f,.125f,.0625f));
                CheckThat("Native Eye UV circle applies highlight tint only outside the iris disk",
                    interiorError < .002f && exteriorError < .002f,Mathf.Max(interiorError,exteriorError),
                    "interior remains .25 gray; exterior equals .25*(2,.5,.25), each within .002");
                filter.sharedMesh=ConstantUV(new Vector2(.5f,.5f)); material.SetColor("_EyeHighlightColor",Color.white);
                material.SetColor("_EyeScatteringColor",new Color(.8f,.5f,.2f)); material.SetFloat("_EyeScatteringStrength",1);
                material.SetTexture("_BaseMap",FloatSolid(new Color(.25f,.25f,.25f,1))); var scattering = Capture("64-eye-native-alpha-scattering");
                error=ColorError(Mean(scattering),new Color(.2f,.125f,.05f));
                CheckThat("Native Eye base alpha selects the original scattering color",
                    error < .002f,error,"alpha=1 interior diffuse equals .25*(.8,.5,.2) within .002");

                filter.sharedMesh=ConstantUV(new Vector2(.65f,.4f)); material.SetFloat("_DebugMode",2);
                material.SetFloat("_EyeMatcapNormalScale",.9f); var sphere = Capture("65-eye-native-lighting-pseudo-sphere");
                float z=Mathf.Sqrt(1-.3f*.3f-.2f*.2f);
                var lightingNormal=new Vector3(.3f*.9f*.125f,-.2f*.9f*.125f,-z).normalized;
                error=ColorError(Mean(sphere),new Color(lightingNormal.x*.5f+.5f,lightingNormal.y*.5f+.5f,lightingNormal.z*.5f+.5f));
                CheckThat("Native Eye lighting pseudo-sphere uses the original one-eighth mask",
                    error < .003f,error,"independent UV-disk pseudo normal matches encoded GPU XYZ within .003");
                material.SetFloat("_DebugMode",0); material.SetTexture("_BaseMap",FloatSolid(Color.black));
                material.SetFloat("_EyeMatcapStrength",1); material.SetColor("_EyeMatcapColor",new Color(0,0,0,1));
                material.SetTexture("_EyeMatcap",CoordinateLookup()); var capSphere=Capture("66-eye-native-matcap-pseudo-sphere");
                var matcapNormal=new Vector3(-.3f*.9f,.2f*.9f,-z).normalized;
                var viewNormal=camera.worldToCameraMatrix.MultiplyVector(matcapNormal).normalized;
                var capMean=Mean(capSphere);
                float measuredU=(capMean.r/Mathf.Max(capMean.b,.0001f)-.25f)/.75f;
                float measuredV=(capMean.g/Mathf.Max(capMean.b,.0001f)-.25f)/.75f;
                float uvError=Mathf.Max(Mathf.Abs(measuredU-(viewNormal.x*.5f+.5f)),Mathf.Abs(measuredV-(viewNormal.y*.5f+.5f)));
                CheckThat("Native Eye MatCap uses its separate full pseudo-sphere normal",
                    capMean.b > .5f && uvError < .015f,uvError,"decoded MatCap UV matches full scaled disk normal within .015, not the lighting normal");

                filter.sharedMesh=ConstantUV(new Vector2(.8f,.5f)); surface.transform.localScale=new Vector3(2,2,1);
                camera.transform.position=Origin+new Vector3(-1,-2.5f,-3);camera.transform.LookAt(Origin);
                material.SetFloat("_DebugMode",1);material.SetTexture("_BaseMap",CoordinateLookup());material.SetFloat("_EyeParallax",0);
                var noParallax=Capture("67-eye-native-parallax-zero"); material.SetFloat("_EyeParallax",.1f);var parallax=Capture("68-eye-native-parallax");
                var before=Mean(noParallax);var after=Mean(parallax);var view=-camera.transform.forward;
                float measuredX=(after.r-before.r)/.75f, measuredY=(after.g-before.g)/.75f;
                const float smoothDisk=.896f;
                float expectedX=-view.x*.1f*smoothDisk,expectedY=-view.y*.1f*.25f*smoothDisk;
                CheckThat("Native Eye parallax X follows tangent view and smooth iris mask",
                    Mathf.Abs(measuredX-expectedX) < .004f && measuredX > .01f,measuredX,"decoded X offset within .004 of -Vt.x*.1*.896 and visibly nonzero");
                CheckThat("Native Eye parallax Y retains the original quarter-scale asymmetry",
                    Mathf.Abs(measuredY-expectedY) < .004f && measuredY > .005f,measuredY,"decoded Y offset within .004 of -Vt.y*.1*.25*.896");
                filter.sharedMesh=ConstantUV(new Vector2(0,.5f));material.SetFloat("_DebugMode",0);material.SetFloat("_EyeMatcapNormalScale",1.5f);
                var boundary=Capture("69-eye-native-disk-boundary-finite");
                CheckThat("Native Eye radius-one boundary and tilted view remain finite",
                    boundary.fullPixels.All(Finite) && boundary.Luma > .001f,boundary.Luma,
                    "all RGB finite at sphereZ=0; nonzero MatCap confirms the material was actually drawn");
            }
            finally
            {
                filter.sharedMesh=oldMesh; surface.transform.localScale=oldScale;
                camera.transform.SetPositionAndRotation(oldPosition,oldRotation);Reset();
            }
        }

        static Mesh ConstantUV(Vector2 value)
        {
            var result=Object.Instantiate(mesh);result.name="Constant UV material formula fixture";
            result.uv=Enumerable.Repeat(value,4).ToArray();disposable.Add(result);return result;
        }
        static Texture2D FloatSolid(Color value)
        {
            var texture=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixel(0,0,value);texture.Apply();disposable.Add(texture);return texture;
        }
        static Texture2D ScreenSolid(Color value)
        {
            var texture=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels(Enumerable.Repeat(value,Size*Size).ToArray());texture.Apply();disposable.Add(texture);return texture;
        }
        static void NativeSourceFrontBackChecks()
        {
            var filter=surface.GetComponent<MeshFilter>();var oldMesh=filter.sharedMesh;
            var reverse=Object.Instantiate(mesh);reverse.name="Native normal opposite winding";disposable.Add(reverse);
            var indices=reverse.triangles;
            for(int i=0;i<indices.Length;i+=3){int swap=indices[i+1];indices[i+1]=indices[i+2];indices[i+2]=swap;}
            reverse.triangles=indices;
            try
            {
                for(int family=0;family<3;family++)
                {
                    Reset();material.SetFloat("_MaterialType",family);material.SetFloat("_SkinNative",1);
                    material.SetFloat("_NativeIllumination",1);material.SetFloat("_DebugMode",2);
                    material.SetFloat("_BackFaceNormalFlip",.25f);material.SetFloat("_NormalEncoding",1);
                    material.SetTexture("_BumpMap",FloatSolid(new Color(.7f,.3f,.2f,.4f)));
                    material.SetFloat("_BumpScale",family==2?0:.6f);
                    double x=family==2?0:((double).7f*.4f*2-1)*.6f,y=family==2?0:((double).3f*2-1)*.6f;
                    double z=family==2?1:Math.Sqrt(Math.Max(1-Math.Pow((double).7f*.4f*2-1,2)-Math.Pow((double).3f*2-1,2),0));
                    double length=Math.Sqrt(x*x+y*y+z*z);x/=length;y/=length;z=-z/length;
                    filter.sharedMesh=mesh;var front=Capture("116-native-family-"+family+"-normal-front");
                    filter.sharedMesh=reverse;var back=Capture("117-native-family-"+family+"-normal-back");
                    var expectedFront=new Color((float)(x*.5+.5),(float)(y*.5+.5),(float)(z*.5+.5),1);
                    var expectedBack=new Color((float)(x*-.25+.5),(float)(y*-.25+.5),(float)(z*-.25+.5),1);
                    float error=Mathf.Max(ColorError(Mean(front),expectedFront),ColorError(Mean(back),expectedBack));
                    CheckThat("Native family "+family+" fragment passes source front/back factor after normalization",error<.001f,error,
                        "actual production ForwardLit and opposite winding; BackFaceNormalFlip=.25 gives factor=-.5, not fixed -1 or renormalized sign; error<.001");
                }
            }
            finally{filter.sharedMesh=oldMesh;Reset();}
        }
        static float ColorError(Color actual,Color expected) => Mathf.Max(Mathf.Abs(actual.r-expected.r),Mathf.Max(Mathf.Abs(actual.g-expected.g),Mathf.Abs(actual.b-expected.b)));

        static Color Mean(Frame frame) => new Color(frame.pixels.Average(p => p.r), frame.pixels.Average(p => p.g), frame.pixels.Average(p => p.b), 1);

        static void AOChecks()
        {
            material.SetTexture("_PackedMap", Solid(new Color(0, .5f, 0, .5f))); var aoZero = Capture("16-packed-b-zero");
            material.SetTexture("_PackedMap", Solid(new Color(0, .5f, 1, .5f))); var aoOne = Capture("17-packed-b-one");
            CheckThat("Packed B changes indirect-light visibility", aoOne.Luma - aoZero.Luma > .04f, aoOne.Luma - aoZero.Luma, "indirect luminance gain > 0.04");
        }

        static void PrepareAdditional(LightRenderingMode lights, RenderingMode mode)
        {
            Reset(); key.enabled = false;
            material.SetColor("_BaseColor", new Color(.35f, .35f, .35f));
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)lights;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            rendererData.renderingMode = mode; rendererData.SetDirty();
        }

        static void AdditionalCheck(string mode)
        {
            point.enabled = false; lightsOff = Capture("18-" + mode + "-off");
            point.enabled = true; var on = Capture("19-" + mode + "-on");
            bool variant = mode == "PerVertex" ? Shader.IsKeywordEnabled("_ADDITIONAL_LIGHTS_VERTEX") :
                mode == "ForwardPlus" ? Shader.IsKeywordEnabled("_CLUSTER_LIGHT_LOOP") :
                Shader.IsKeywordEnabled("_ADDITIONAL_LIGHTS") && !Shader.IsKeywordEnabled("_CLUSTER_LIGHT_LOOP");
            CheckThat("URP activated the requested " + mode + " lighting variant", variant, variant ? 1 : 0, "requested renderer/lighting keyword is active after the GPU draw");
            float gain = on.Luma - lightsOff.Luma;
            CheckThat("Additional point light works in " + mode, gain > .01f, gain, "mean luminance gain > 0.01");
            NativeSkinAdditionalHighlightChecks(mode);
        }

        static void NativeSkinAdditionalHighlightChecks(string mode)
        {
            var oldFlags=Shader.GetGlobalVector("_EndfieldExternalFlags");
            try
            {
                Shader.SetGlobalVector("_EndfieldExternalFlags",Vector4.zero);
                NativeSkinFixture(true);material.SetFloat("_DebugMode",4);material.SetFloat("_SpecularStrength",0);
                point.enabled=false;var diffuseOff=Capture("94-skin-"+mode+"-additional-diffuse-off");
                point.enabled=true;var diffuseOn=Capture("95-skin-"+mode+"-additional-diffuse-on");
                float diffuseGain=diffuseOn.Luma-diffuseOff.Luma;
                CheckThat("Native Skin additional-light Highlight regression has an active "+mode+" point-light control",
                    diffuseGain > .01f,diffuseGain,"same native face draw gains > .01 mean diffuse luminance when the point light is enabled");

                // Black albedo and zero native specular isolate Highlight in
                // the real final direct-specular accumulator. Additional
                // lights must work (above) without accumulating this sample.
                material.SetTexture("_BaseMap",FloatSolid(new Color(0,0,0,1)));material.SetFloat("_DebugMode",5);
                var highlightColor=new Color(.25f,.5f,.75f);
                material.SetTexture("_FaceLipMap",FloatSolid(highlightColor));material.SetVector("_HighlightMapVector",Vector4.zero);
                material.SetFloat("_UseNativeHighlight",1);material.SetFloat("_FaceLipStrength",1);material.EnableKeyword("_HIGHLIGHT_MAP");
                point.enabled=false;var highlightOff=Capture("96-skin-"+mode+"-highlight-point-off");
                point.enabled=true;var highlightOn=Capture("97-skin-"+mode+"-highlight-point-on");
                float offError=ColorError(Mean(highlightOff),highlightColor),onError=ColorError(Mean(highlightOn),highlightColor);
                CheckThat("Native Skin "+mode+" Highlight main-light baseline has its absolute RGB contribution",
                    offError < .002f,offError,"white main light gives source Highlight RGB (.25,.5,.75) within .002; black base/specular exclude other terms");
                float difference=Difference(highlightOff,highlightOn);
                CheckThat("Native Skin "+mode+" additional light does not repeat main-light Highlight",
                    onError < .002f && difference < .0001f,Mathf.Max(onError,difference),
                    "point light is proven active by native diffuse control; main Highlight remains identical within .0001 and absolute RGB error < .002");
            }
            finally {Shader.SetGlobalVector("_EndfieldExternalFlags",oldFlags);Reset();}
        }

        static void NativeIlluminationChecks()
        {
            Vector4 oldMaskFlag=Shader.GetGlobalVector("_EndfieldExternalFlags");
            float oldNativeMask=Shader.GetGlobalFloat("_EndfieldIlluminationScreenMaskValid");
            Texture oldNativeMaskTexture=Shader.GetGlobalTexture("_EndfieldIlluminationScreenShadowMask");
            Color oldAmbient=RenderSettings.ambientLight;
            var mask=ScreenSolid(new Color(.25f,.8f,1,1));
            var cp=new Vector4[17];
            cp[0]=new Vector4(1,1.05f,.45f,.9f);cp[1]=new Vector4(0,1,0,1);
            cp[2]=new Vector4(.8f,.9f,1.1f,1);cp[3]=new Vector4(1.2f,.7f,.7f,1);
            cp[4]=new Vector4(1,.9f,.85f,1);cp[5]=new Vector4(.8f,1,.6f,1);
            cp[6]=Vector4.zero;cp[7]=new Vector4(0,0,.75f,0);
            cp[11]=new Vector4(.3f,.4f,-.8660254f,-.1f);cp[12]=new Vector4(1,1,1,0);cp[13]=new Vector4(0,0,0,1);
            Color albedo=new Color(.2f,.35f,.6f,.7f);
            Action Publish=()=>{
                var block=new MaterialPropertyBlock();surface.GetPropertyBlock(block);
                block.SetVector("_EndfieldIlluminationState",new Vector4(1,1,0,0));
                for(int slot=0;slot<17;slot++)block.SetVector("_EndfieldCharacterParams"+slot,cp[slot]);
                block.SetVector("_EndfieldSceneEnvironment0",new Vector4(.28772247f,.28772247f,1,0));
                block.SetVector("_EndfieldSceneExposure",new Vector4(1,1.3f,0,0));
                block.SetVector("_EndfieldSceneDirectionalCustomData1",new Vector4(.4f,.5f,.6f,1.25f));
                block.SetFloat("_EndfieldSceneDirectionalShadowStrength",1);
                surface.SetPropertyBlock(block);
            };
            try
            {
                Shader.SetGlobalVector("_EndfieldExternalFlags",Vector4.zero);
                Shader.SetGlobalFloat("_EndfieldIlluminationScreenMaskValid",1);
                Shader.SetGlobalTexture("_EndfieldIlluminationScreenShadowMask",mask);
                for(int family=0;family<6;family++)
                {
                    Reset();material.SetFloat("_MaterialType",Mathf.Min(family,4));
                    material.SetFloat("_NativeIllumination",1);material.SetFloat("_SkinNative",1);
                    material.SetFloat("_SkinRimOffScale",0);material.SetFloat("_FaceRimOffScale",0);
                    material.SetFloat("_HairNative",1);material.SetFloat("_EyeNative",family==4?1:0);
                    material.SetFloat("_UseBumpMap",0);material.SetFloat("_UseSpecBumpMap",0);
                    material.SetFloat("_UsePackedMap",1);material.SetFloat("_Metallic",0);
                    material.SetFloat("_OcclusionStrength",1);material.SetFloat("_Roughness",.4f);
                    material.SetFloat("_BumpScale",0);material.SetFloat("_UseDiffRamp",1);
                    material.SetFloat("_SkinLutStrength",0);material.SetFloat("_ShadowColorBrightness",1);
                    material.SetFloat("_ShadowColorSaturation",1);material.SetFloat("_FaceLipStrength",0);
                    material.SetFloat("_EyeMatcapStrength",0);material.SetFloat("_EyeHighlightStrength",1);
                    material.SetFloat("_EyeScatteringStrength",0);material.SetFloat("_MatcapStrength",0);
                    material.SetFloat("_EmissionStrength",0);material.SetFloat("_NativeAlphaPremultiply",0);
                    material.SetTexture("_BaseMap",FloatSolid(albedo));
                    material.SetTexture("_PackedMap",FloatSolid(new Color(0,.5f,.7f,.5f)));
                    material.SetTexture("_DiffRampMap",FloatSolid(new Color(1,1,1,.6f)));
                    material.SetTexture("_SDFMask",FloatSolid(new Color(0,1,0,0)));
                    material.SetTexture("_SDFLightmap",FloatSolid(new Color(.5f,.5f,.5f,1)));
                    Publish();var frame=Capture("98-native-illumination-family-"+family);
                    Color expected=IlluminationReference(albedo,family,cp);
                    float error=ColorError(Mean(frame),expected);
                    CheckThat("Native CP family "+family+" production shader matches absolute source composition",
                        error<.004f,error,"double CPU cutpoint reference; includes RG shadow, family AO/fallback, energy, tint/radiance, CP0 and once-only exposure; RGB error < .004");
                    if(family==0)BoundPunctualChecks(frame,cp,Publish);
                    if(family==0||family==2||family==3)BoundSecondarySpecularChecks(frame,family,cp,Publish);
                    if(family==0)NativeScreenMaskTexelChecks(mask);
                    if(family==1)
                    {
                        material.SetTexture("_PackedMap",FloatSolid(new Color(.65f,.5f,.7f,.5f)));
                        var metal=Capture("98-native-cloth-packed-metallic");
                        float metalError=ColorError(Mean(metal),IlluminationReference(albedo,family,cp,.65));
                        CheckThat("Native Cloth takes metallic directly from Packed.R despite scalar zero",metalError<.004f,metalError,"source map branch energy=.96*(1-.65); scalar _Metallic=0 must not erase Packed.R; RGB error < .004");
                        material.SetFloat("_DebugMode",10);
                        var roughness=Capture("98-native-cloth-packed-roughness");
                        float roughnessError=ColorError(Mean(roughness),new Color(.5f,.5f,.5f,1));
                        CheckThat("Native Cloth takes roughness directly from 1-Packed.A",roughnessError<.0001f,roughnessError,"Packed.A=.5 gives roughness=.5 despite scalar _Roughness=.4; no duplicate variance/scalar modulation");
                        material.SetFloat("_DebugMode",0);
                    }
                    if(family==2)
                    {
                        RenderSettings.ambientLight=new Color(4,2,1);
                        var ambient=Capture("99-native-illumination-no-duplicate-sh");
                        float difference=Difference(frame,ambient);
                        CheckThat("Native CP illumination does not add generic URP SH twice",difference<.0001f,difference,"same native result when generic ambient changes from black to HDR; difference < .0001");
                        RenderSettings.ambientLight=oldAmbient;
                    }
                }
                // A live camera publication must use a pitch minimum, not pitch+bias.
                Vector3 a=EndfieldIlluminationProfile.CameraFollowDirection(Quaternion.Euler(10,70,0)*Vector3.forward,new Vector2(32,-19));
                Vector3 expectedA=new Vector3(-Mathf.Sin(51*Mathf.Deg2Rad)*Mathf.Cos(32*Mathf.Deg2Rad),Mathf.Sin(32*Mathf.Deg2Rad),-Mathf.Cos(51*Mathf.Deg2Rad)*Mathf.Cos(32*Mathf.Deg2Rad));
                CheckThat("Camera-follow publisher clamps pitch and adds yaw bias",Vector3.Distance(a,expectedA)<1e-6f,Vector3.Distance(a,expectedA),"camera pitch10/yaw70 and bias32/-19 => pitch32/yaw51 within 1e-6");
                var incomplete=ScriptableObject.CreateInstance<EndfieldIlluminationProfile>();
                disposable.Add(incomplete);
                CheckThat("Unresolved CP profiles fail closed",!incomplete.CanPublish(out _),0,"zero-filled storage without evidence must not enable native illumination");
            }
            finally
            {
                Shader.SetGlobalVector("_EndfieldExternalFlags",oldMaskFlag);
                Shader.SetGlobalFloat("_EndfieldIlluminationScreenMaskValid",oldNativeMask);
                Shader.SetGlobalTexture("_EndfieldIlluminationScreenShadowMask",oldNativeMaskTexture);
                RenderSettings.ambientLight=oldAmbient;Reset();
            }
        }

        // An active viewport can occupy a subrectangle of a larger allocation.
        // Native Load uses SV_Position pixels without rescaling that rectangle
        // to the whole texture. This exercises the actual production fragment.
        static void NativeScreenMaskTexelChecks(Texture originalMask)
        {
            float oldDebug=material.GetFloat("_DebugMode");
            const int Width=Size*2,Height=Size+32;
            var pixels=new Color[Width*Height];
            Color Texel(int x,int y)=>new Color(.125f+((3*x+5*y)%17)/32f,.0625f+((7*x+11*y)%19)/32f,0,1);
            for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)pixels[y*Width+x]=Texel(x,y);
            var texture=new Texture2D(Width,Height,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            disposable.Add(texture);texture.SetPixels(pixels);texture.Apply();
            try
            {
                Shader.SetGlobalTexture("_EndfieldIlluminationScreenShadowMask",texture);material.SetFloat("_DebugMode",17);
                var frame=Capture("115-bound-screen-mask-integer-pixel-load");
                string oraclePath=tempAssets+"/NativeScreenLoadOracle.shader";
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl");
                if(package==null)throw new InvalidOperationException("Production package path missing for screen oracle.");
                byte[] oracleBytes=File.ReadAllBytes(Path.GetFullPath(Path.Combine(package.resolvedPath,"..","Tests~","ZMD_URP","Tools","endfield-screen-load-oracle.shader.txt")));
                File.WriteAllBytes(oraclePath,oracleBytes);AssetDatabase.ImportAsset(oraclePath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                var oracleShader=AssetDatabase.LoadAssetAtPath<Shader>(oraclePath);
                if(oracleShader==null)throw new InvalidDataException("Independent native screen Load shader did not import.");
                var oracle=new Material(oracleShader);disposable.Add(oracle);oracle.SetTexture("_OracleMask",texture);oracle.SetFloat("_OracleViewportSize",Size);
                ShaderUtil.CompilePass(oracle,0,true);
                var errors=ShaderUtil.GetShaderMessages(oracleShader).Where(m=>m.severity.ToString()=="Error").ToArray();
                if(errors.Length!=0)throw new InvalidDataException(string.Join("\n",errors.Select(m=>m.message)));
                string hash;
                using(var sha=System.Security.Cryptography.SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(oracleBytes)).Replace("-","");
                var expectedPixels=DrawScreenLoadReference(oracle,0,hash);
                var flippedPixels=DrawScreenLoadReference(oracle,1,hash);
                var scaledPixels=DrawScreenLoadReference(oracle,2,hash);
                float maximum=0,flippedError=0,scaledError=0;
                for(int y=Size/4;y<Size*3/4;y++)for(int x=Size/4;x<Size*3/4;x++)
                {
                    int pixel=y*Size+x;Color actual=frame.fullPixels[pixel];
                    maximum=Mathf.Max(maximum,ColorError(actual,expectedPixels[pixel]));
                    flippedError=Mathf.Max(flippedError,ColorError(actual,flippedPixels[pixel]));
                    scaledError=Mathf.Max(scaledError,ColorError(actual,scaledPixels[pixel]));
                }
                CheckThat("Native screen RG uses exact current integer pixels in a padded allocation",maximum<1e-4f,maximum,
                    "6400 production fragment pixels versus independent GPU literal source Load; separate R cast and G AO gates; max RGB error<1e-4");
                CheckThat("Native screen RG rejects a vertically flipped source-coordinate oracle",flippedError>.05f,flippedError,
                    "same asymmetric mask; wrong vertical origin differs by >.05 from actual GPU gates");
                CheckThat("Native screen RG rejects normalized bilinear rescaling of the allocation",scaledError>.05f,scaledError,
                    "same asymmetric padded texture and active viewport; previous normalized Sample reference differs by >.05");
            }
            finally{Shader.SetGlobalTexture("_EndfieldIlluminationScreenShadowMask",originalMask);material.SetFloat("_DebugMode",oldDebug);}
        }
        static Color[] DrawScreenLoadReference(Material oracle,int mode,string sourceHash)
        {
            string name=mode==0?"literal-load":mode==1?"wrong-vertical-origin":"wrong-normalized-bilinear";
            var row=new ScreenLoadReference{sourceSha256=sourceHash,mode=name,width=Size,height=Size};report.screenLoadReferences.Add(row);
            var target=new RenderTexture(Size,Size,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);target.Create();
            var readback=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true);var previous=RenderTexture.active;
            var command=new CommandBuffer{name="Independent original screen Load coordinate reference"};
            try
            {
                oracle.SetFloat("_OracleMode",mode);command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,Size,Size));
                command.ClearRenderTarget(false,true,new Color(float.NaN,float.NaN,float.NaN,float.NaN));
                command.DrawProcedural(Matrix4x4.identity,oracle,0,MeshTopology.Triangles,3,1);row.drawCalls++;
                Graphics.ExecuteCommandBuffer(command);RenderTexture.active=target;
                readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply();var pixels=readback.GetPixels();
                row.nonfinitePixels=pixels.Count(p=>!Finite(p));
                CheckThat("Independent screen reference "+name+" writes finite pixels",row.nonfinitePixels==0,row.nonfinitePixels,
                    "one separate full-screen GPU draw; zero NaN guards remain; no CPU row-direction assumption");
                File.WriteAllBytes(Path.Combine(output,"115-oracle-"+name+".exr"),readback.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
                return pixels;
            }
            finally{command.Release();RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(readback);}
        }

        // Exercises the actual fragment light loop and MPB transport, not just
        // the standalone arithmetic. Huge finite ranges make every tested
        // center pixel's float32 normalized distance round to zero exactly.
        static void BoundPunctualChecks(Frame baseline,Vector4[] cp,Action publish)
        {
            var originalBlock=new MaterialPropertyBlock();surface.GetPropertyBlock(originalBlock);
            Vector4 oldResources=Shader.GetGlobalVector("_EndfieldPunctualResources");
            float oldReceiver=cp[12].z;
            var records=new Vector4[EndfieldPunctualPublisher.MaximumLights*8];
            var metadata=new Vector4[EndfieldPunctualPublisher.MaximumLights];
            void Lamp(int index,int type,Color rgb,float alpha)
            {
                int b=index*8;
                records[b]=new Vector4(rgb.r,rgb.g,rgb.b,1);
                records[b+1]=new Vector4(Origin.x,Origin.y,Origin.z-2,1e-20f);
                records[b+2]=new Vector4(.5f,0,-1,0);
                records[b+3]=new Vector4(0,0,1,BitConverter.Int32BitsToSingle(type));
                records[b+4]=new Vector4(alpha,1,0,0);
                records[b+6]=Vector4.zero;
                records[b+7]=Vector4.zero; // Independent punctual spec multiplier zero.
                metadata[index]=new Vector4(0,0,type,index);
            }
            void Bind(int count)
            {
                publish();var block=new MaterialPropertyBlock();surface.GetPropertyBlock(block);
                block.SetVector("_EndfieldPunctualState",new Vector4(1,count,0,0));
                block.SetVectorArray("_EndfieldPunctualRecords",records);
                block.SetVectorArray("_EndfieldPunctualMetadata",metadata);surface.SetPropertyBlock(block);
            }
            Color Fog(Color rgb,Color light,float alpha)=>new Color(
                rgb.r+(light.r*1.3f-rgb.r)*alpha,rgb.g+(light.g*1.3f-rgb.g)*alpha,
                rgb.b+(light.b*1.3f-rgb.b)*alpha,1);
            try
            {
                Shader.SetGlobalVector("_EndfieldPunctualResources",Vector4.zero);
                cp[12].z=0;
                Color a=new Color(.2f,.7f,.1f),b=new Color(.8f,.1f,.5f);
                Lamp(0,4,a,.25f);Lamp(1,4,b,.5f);Bind(2);
                var ab=Capture("100-bound-punctual-fog-ab");
                float error=ColorError(Mean(ab),Fog(Fog(Mean(baseline),a,.25f),b,.5f));
                CheckThat("Bound punctual Fog follows source order before once-only exposure",error<1e-4f,error,
                    "actual MPB NPR bitcast4; two Fog lerps on current total RGB, before exposure1.3; absolute RGB error <1e-4");
                Lamp(0,4,b,.5f);Lamp(1,4,a,.25f);Bind(2);
                var ba=Capture("101-bound-punctual-fog-ba");
                float reverseError=ColorError(Mean(ba),Fog(Fog(Mean(baseline),b,.5f),a,.25f));
                CheckThat("Bound punctual Fog reverse order has the independently predicted different RGB",reverseError<1e-4f&&Difference(ab,ba)>.02f,
                    reverseError,"reverse float4 record order reverses source lerps; not additive diffuse-only fog");
                records[3].z=0;records[11].z=0;Bind(2);
                var rejected=Capture("102-bound-punctual-noncharacter-rejected");
                CheckThat("Bound punctual eligibility uses CP12.z plus record character-only",Difference(rejected,baseline)<1e-4f,
                    Difference(rejected,baseline),"CP12.z0 + characterOnly0 rejects, while prior two captures prove CP12.z0 + characterOnly1 accepts");
                Lamp(0,3,Color.white,.5f);metadata[0]=new Vector4(1,0,3,0);Bind(1);
                var missingShadow=Capture("103-bound-punctual-missing-shadow");
                CheckThat("Bound source Rim requires its explicit current-camera shadow producer",Difference(missingShadow,baseline)<1e-4f,
                    Difference(missingShadow,baseline),"required shadow resource absent; no implicit unshadowed Rim contribution");
                surface.SetPropertyBlock(originalBlock);material.SetFloat("_DebugMode",18);
                var diffuseCutpoint=Capture("104-bound-punctual-main-diffuse-cutpoint");
                material.SetFloat("_DebugMode",0);
                Color lightColor=new Color(.3f,.6f,.9f);Lamp(0,0,lightColor,0);metadata[0]=Vector4.zero;
                records[4]=Vector4.zero;Bind(1);
                var added=Capture("105-bound-punctual-default-main-cutpoint");
                Color expected=Mean(baseline)+Mean(diffuseCutpoint)*lightColor*1.3f;
                float defaultError=ColorError(Mean(added),expected);
                CheckThat("Bound Default reuses pre-radiance source main diffuse color",defaultError<1e-4f,defaultError,
                    "independently established native main-diffuse diagnostic times new lightRGB once; no second main radiance/NoL/CP13 multiplier; error<1e-4");
            }
            finally
            {
                cp[12].z=oldReceiver;material.SetFloat("_DebugMode",0);
                surface.SetPropertyBlock(originalBlock);Shader.SetGlobalVector("_EndfieldPunctualResources",oldResources);
            }
        }

        static void BoundSecondarySpecularChecks(Frame baseline,int family,Vector4[] cp,Action publish)
        {
            var blockBefore=new MaterialPropertyBlock();surface.GetPropertyBlock(blockBefore);
            var filter=surface.GetComponent<MeshFilter>();var meshBefore=filter.sharedMesh;
            var old8=cp[8];var old9=cp[9];var old14=cp[14];var old15=cp[15];
            float oldSurface=material.GetFloat("_Surface");
            var oldMask=material.GetTexture("_SDFMask");
            var oldResources=Shader.GetGlobalVector("_EndfieldPunctualResources");
            float oldCharacterShadow=Shader.GetGlobalFloat("_EndfieldSecondaryCharacterShadowValid");
            float oldNativeMask=Shader.GetGlobalFloat("_EndfieldIlluminationScreenMaskValid");
            void Bind(float originX)
            {
                publish();var block=new MaterialPropertyBlock();surface.GetPropertyBlock(block);
                block.SetFloat("_SkinNativeReferenceFrameEnabled",1);
                block.SetVector("_SkinNativeReferenceFrameOrigin",new Vector4(originX,Origin.y,Origin.z,1));
                surface.SetPropertyBlock(block);
            }
            try
            {
                cp[9]=new Vector4(0,1,.8f,1);cp[15]=Vector4.zero;
                if(family==0)
                {
                    var tilted=Object.Instantiate(mesh);tilted.normals=Enumerable.Repeat(new Vector3(.8f,0,-.6f),4).ToArray();
                    disposable.Add(tilted);filter.sharedMesh=tilted;
                    Bind(Origin.x-100);var before=Capture("106-bound-secondary-body-zero");
                    cp[8]=new Vector4(.3f,.5f,.7f,.6f);Bind(Origin.x-100);
                    var on=Capture("107-bound-secondary-body-auto-rim");
                    // Orthographic V=-Z, N=(.8,0,-.6), cross(-Z,+Y)=+X.
                    // Source width1: smooth((.4-.2)/(.5-.2))=20/27.
                    // min(screenG .8, AO .7, radial gate1)=.7; energy=.96.
                    var baseRgb=new[]{.2,.35,.6};var tint=new[]{.3,.5,.7};
                    var expected=Mean(before);
                    for(int c=0;c<3;c++)expected[c]+=(float)(.7*(20.0/27)*.6*.8*tint[c]*(.25+.8*(baseRgb[c]*.9599999785423279-.25))*1.3);
                    float error=ColorError(Mean(on),expected);
                    CheckThat("Bound AutoRim uses source palette radial, native diffuse and camera direction",error<1e-4f,error,
                        "absolute original cutpoint expression on fixed tilted plane; energy once, no main radiance/CP13 multiplier; error<1e-4");
                    Bind(Origin.x+100);var opposite=Capture("108-bound-secondary-body-opposite-origin");
                    float rejected=Difference(opposite,before);
                    CheckThat("Bound AutoRim reads the per-renderer origin rather than the global Face origin",rejected<1e-4f,rejected,
                        "moving only the supplied renderer origin to +X makes normalized radial dot rim=-1 and eligibility zero; source-positive control above");
                    cp[8]=Vector4.zero;Shader.SetGlobalFloat("_EndfieldIlluminationScreenMaskValid",0);Bind(Origin.x-100);
                    var missingBefore=Capture("113-bound-secondary-screen-mask-absent-zero");
                    cp[8]=new Vector4(.3f,.5f,.7f,.6f);Bind(Origin.x-100);
                    var missingOn=Capture("114-bound-secondary-screen-mask-absent-nonzero");
                    float missingError=Difference(missingBefore,missingOn);
                    CheckThat("Bound AutoRim requires an original screen G producer",missingError<1e-4f,missingError,
                        "nonzero CP8 and valid renderer frame cannot consume the ordinary preview fallback G=1 as original visibility");
                }
                else if(family==2)
                {
                    material.SetTexture("_SDFMask",FloatSolid(Color.clear));cp[14]=Vector4.zero;Bind(Origin.x);
                    var before=Capture("109-bound-secondary-face-rim-zero");
                    cp[14]=new Vector4(.2f,.4f,.6f,.8f);Bind(Origin.x);
                    var on=Capture("110-bound-secondary-face-rim-positive");
                    // CP15.z0, main SDF.r+g=1 and CMM.G0 give source gate=.5.
                    var baseRgb=new[]{.2,.35,.6};var tint=new[]{.2,.4,.6};var expected=Mean(before);
                    for(int c=0;c<3;c++)expected[c]+=(float)(baseRgb[c]*.9599999785423279*.5*.8*tint[c]*1.3);
                    float error=ColorError(Mean(on),expected);
                    CheckThat("Bound Face CP14 reuses main-direction SDF RG before exposure",error<1e-4f,error,
                        "independent fixed-SDF source gate=.5 times native energy/tint; no CP13/main radiance; absolute error<1e-4");
                }
                else
                {
                    cp[8]=new Vector4(.3f,.5f,.7f,.6f);
                    Shader.SetGlobalVector("_EndfieldPunctualResources",Vector4.zero);
                    Shader.SetGlobalFloat("_EndfieldSecondaryCharacterShadowValid",0);
                    Bind(Origin.x-100);var opaque=Capture("111-bound-secondary-hair-missing-depth");
                    float opaqueError=Difference(opaque,baseline);
                    CheckThat("Opaque Hair AutoRim skips when its current-camera depth producer is absent",opaqueError<1e-4f,opaqueError,
                        "nonzero CP8 and resolved source frame cannot synthesize a valid depth query");
                    // HairT deliberately has a distinct main scene/role
                    // shadow contract. Isolate CP8 against another HairT
                    // draw; opaque main-shadow RGB is not its baseline.
                    material.SetFloat("_Surface",1);cp[8]=Vector4.zero;Bind(Origin.x-100);
                    var transparentBefore=Capture("111b-bound-secondary-hairt-zero-auto-rim");
                    cp[8]=new Vector4(.3f,.5f,.7f,.6f);Bind(Origin.x-100);
                    var transparent=Capture("112-bound-secondary-hairt-missing-character-shadow");
                    float transparentError=Difference(transparent,transparentBefore);
                    CheckThat("HairT AutoRim requires the separate original character-atlas visibility",transparentError<1e-4f,transparentError,
                        "nonzero CP8 with missing character-shadow flag; main CSM R or raw screen G cannot substitute");
                }
            }
            finally
            {
                cp[8]=old8;cp[9]=old9;cp[14]=old14;cp[15]=old15;filter.sharedMesh=meshBefore;
                material.SetTexture("_SDFMask",oldMask);material.SetFloat("_Surface",oldSurface);
                surface.SetPropertyBlock(blockBefore);Shader.SetGlobalVector("_EndfieldPunctualResources",oldResources);
                Shader.SetGlobalFloat("_EndfieldSecondaryCharacterShadowValid",oldCharacterShadow);
                Shader.SetGlobalFloat("_EndfieldIlluminationScreenMaskValid",oldNativeMask);
            }
        }

        // Deliberately independent CPU expression of the selected source cutpoints.
        // White RD eliminates the chroma-only luma recovery without removing
        // the distinct body / cloth+hair / iris fallback and light composition.
        static Color IlluminationReference(Color baseColor,int family,Vector4[] cp,double metallic=0)
        {
            bool skin=family==0||family==2,hair=family==3,iris=family==4;
            double gate=.6,fallback=family<3&&family!=1?.7*.8:(family==1||hair?.6*.7*.8:.6);
            double lift=Math.Min(fallback+.6,1),cast=.25,energy=.9599999785423279*(hair?1:1-metallic);
            double e=.28772247,shadowAmbient=Math.Min(e*.3500000238418579+.6499999761581421,1.5);
            Vector4 tint=skin?cp[3]:cp[2],light=skin?cp[4]:cp[5];
            double lumaLight=1.25*(light.x*.2126729041+light.y*.7151522040+light.z*.0721750036);
            double lumaBase=(baseColor.r*.2126729041+baseColor.g*.7151522040+baseColor.b*.0721750036)*energy;
            var values=new double[3];
            for(int c=0;c<3;c++)
            {
                double albedo=baseColor[c]*energy,shadow=albedo*.45;
                double deepY=lumaBase*.45*.65;
                double deep=deepY+1.2*(shadow*.65-deepY);
                double colored=(deep+(shadow-deep)*lift)*(1-gate)+albedo*gate;
                double fallbackBase=iris?albedo:lumaBase+1.2*(albedo-lumaBase);
                double fallbackColor=shadow+(fallbackBase-shadow)*fallback;
                double diffuseColor=fallbackColor+(colored-fallbackColor)*cast;
                double ambientTint=.75*(tint[c]+(1-tint[c])*gate);
                double shadowRadiance=shadowAmbient*ambientTint*.9;
                double lit=(ambientTint*e*light[c]+lumaLight+(light[c]*1.25-lumaLight)*gate)*1.05;
                values[c]=diffuseColor*(shadowRadiance+(lit-shadowRadiance)*cast)*1.3;
            }
            return new Color((float)values[0],(float)values[1],(float)values[2],1);
        }

        static void FaceChecks()
        {
            Reset(); material.SetFloat("_MaterialType", 2); material.SetFloat("_DebugMode", 6);
            material.SetTexture("_SDFLightmap", Gradient()); material.SetTexture("_SDFMask", Solid(Color.white));
            var head = new GameObject("Animated head frame"); head.transform.position = Origin;
            var basis = surface.gameObject.AddComponent<EndfieldHeadBasis>(); basis.head = head.transform;
            basis.localForward = Vector3.back; basis.localUp = Vector3.up; basis.targetRenderers = new Renderer[] { surface };
            key.transform.rotation = Quaternion.LookRotation(-new Vector3(.5f, .2f, -1).normalized);
            basis.Apply(); var first = Capture("20-face-basis-zero");
            var block = new MaterialPropertyBlock(); surface.GetPropertyBlock(block); Vector3 forward0 = block.GetVector("_HeadForward");
            head.transform.rotation = Quaternion.Euler(0, 120, 0); basis.Apply(); surface.GetPropertyBlock(block);
            Vector3 forward1 = block.GetVector("_HeadForward"), right = block.GetVector("_HeadRight"), up = block.GetVector("_HeadUp");
            var rotated = Capture("21-face-basis-rotated");
            bool basisValid = Vector3.Distance(forward0, forward1) > .5f && Mathf.Abs(forward1.magnitude - 1) < .001f &&
                Mathf.Abs(Vector3.Dot(forward1, right)) < .001f && Mathf.Abs(Vector3.Dot(forward1, up)) < .001f;
            CheckThat("Head component publishes a rotating orthonormal frame", basisValid, Vector3.Distance(forward0, forward1), "frame changes and remains unit/orthogonal within 0.001");
            CheckThat("Face SDF image follows the head frame", Difference(first, rotated) > .04f, Difference(first, rotated), "SDF image mean RGB difference > 0.04");
            key.transform.rotation = Quaternion.LookRotation(-head.transform.up, Vector3.forward);
            var vertical = Capture("22-face-vertical-light");
            bool finite = vertical.pixels.All(Finite);
            CheckThat("Vertical face light stays finite and renders", finite && vertical.Luma > .01f, vertical.Luma, "all float pixels finite and mean luminance > 0.01");

            // CMM.R is the face scattering region mask; isolate it under backlight.
            Reset(); material.SetFloat("_MaterialType", 2); material.SetFloat("_SkinSSSStrength", 2);
            key.transform.rotation = Quaternion.LookRotation(Vector3.back);
            material.SetTexture("_SDFMask", Solid(Color.black)); var scatterOff = Capture("23-face-sss-mask-off");
            material.SetTexture("_SDFMask", Solid(Color.white)); var scatterOn = Capture("23-face-sss-mask-on");
            CheckThat("Face CMM R gates skin scattering", Difference(scatterOff, scatterOn) > .005f,
                Difference(scatterOff, scatterOn), "mean RGB difference > 0.005");
        }

        static void OutlineChecks()
        {
            // A flat quad has no projected normal at its silhouette. Use a closed
            // convex mesh and a larger image so a valid, thin inverted hull is
            // observed by the GPU instead of disappearing between sample points.
            Reset();
            material.SetTexture("_BaseMap", Solid(Color.white));
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_EmissionColor", Color.white);
            material.SetFloat("_EmissionStrength", 1);
            material.SetColor("_OutlineColor", Color.red);
            material.SetFloat("_OutlineColorBrightness", 1);
            material.SetFloat("_OutlineColorSaturation", 1);
            material.SetFloat("_OutlineAverageNormal", 0);
            material.SetFloat("_OutlineWidth", 2);
            material.SetFloat("_OutlineOffsetZ", 0);
            key.enabled = false;
            var filter = surface.GetComponent<MeshFilter>();
            var originalMesh = filter.sharedMesh;
            var sphere = OutlineSphere(); disposable.Add(sphere); filter.sharedMesh = sphere;
            const int outlineSize = 640;
            try
            {
                material.SetFloat("_OutlineStrength", 0);
                var off = Capture("24-outline-off", outlineSize);
                material.SetFloat("_OutlineStrength", 1);
                var on = Capture("25-outline-on", outlineSize);
                int redOff = OutlinePixels(off), redOn = OutlinePixels(on);
                int added = AddedOutlinePixels(off, on);
                CheckThat("Outline off keeps the filled surface visible without red hull pixels",
                    redOff == 0 && off.Luma > .8f, redOff,
                    "exactly 0 red pixels and central unlit surface luminance > 0.8");
                CheckThat("Outline on adds visible pixels outside the original silhouette",
                    added > 64 && redOn > 64, added,
                    "more than 64 red hull pixels over previously black full-frame pixels");
                float boundaryFraction = OutlineBoundaryFraction(off, on, 4);
                CheckThat("Outline changes stay near the original silhouette",
                    boundaryFraction > .98f && Difference(off, on) < .002f, boundaryFraction,
                    "more than 98% of red pixels lie within 4 pixels of the filled silhouette; central RGB difference < 0.002");

                material.SetFloat("_OutlineMaskEnable", 1);
                material.SetTexture("_OutlineMask", Solid(new Color(0, 1, 0, 1)));
                var zeroMask = Capture("26-outline-mask-r-zero", outlineSize);
                int maskedAdded = AddedOutlinePixels(off, zeroMask);
                CheckThat("Outline mask R zero suppresses the external hull",
                    added > 64 && maskedAdded <= Mathf.Max(4, added / 20), maskedAdded,
                    "external red pixels <= 5% of unmasked hull (minimum tolerance 4 pixels)");
                material.SetTexture("_OutlineMask", Solid(Color.white));
                var fullMask = Capture("27-outline-mask-r-one", outlineSize);
                float maskDifference = FullDifference(on, fullMask);
                CheckThat("Outline mask R one restores the same hull",
                    OutlinePixels(fullMask) > 64 && maskDifference < .0001f, maskDifference,
                    "more than 64 red pixels and full-frame mean RGB difference from unmasked hull < 0.0001");

                // UV.x is mapped from mesh X for both front and back vertices,
                // making this a real left/right cut instead of a longitude seam.
                material.SetFloat("_OutlineMaskEnable", 0);
                material.SetTexture("_BaseMap", AlphaSplit());
                material.SetFloat("_AlphaClip", 1); material.SetFloat("_Cutoff", .5f);
                EndfieldMaterialUtility.Validate(material, true);
                var halfCut = Capture("28-outline-alpha-half", outlineSize);
                float halfRatio = OutlinePixels(halfCut) / Mathf.Max(1f, redOn);
                CheckThat("Alpha clip removes the matching half of the outline",
                    redOn > 64 && halfRatio > .3f && halfRatio < .7f, halfRatio,
                    "remaining red hull pixels / uncut hull pixels in (0.3, 0.7)");

                material.SetTexture("_BaseMap", Solid(new Color(1, 1, 1, 0)));
                material.SetFloat("_AlphaClip", 0); EndfieldMaterialUtility.Validate(material, true);
                var alphaIgnored = Capture("29-outline-alpha-zero-ignored", outlineSize);
                CheckThat("Zero alpha remains visible when alpha clip is disabled",
                    OutlinePixels(alphaIgnored) > 64 && alphaIgnored.Luma > .8f,
                    OutlinePixels(alphaIgnored), "more than 64 red hull pixels and central luminance > 0.8");
                material.SetFloat("_AlphaClip", 1); EndfieldMaterialUtility.Validate(material, true);
                var fullyCut = Capture("30-outline-alpha-zero-clipped", outlineSize);
                float maximum = fullyCut.fullPixels.Max(p => Mathf.Max(p.r, Mathf.Max(p.g, p.b)));
                CheckThat("Alpha clip removes both surface and outline fragments",
                    OutlinePixels(fullyCut) == 0 && maximum < .005f, maximum,
                    "exactly 0 red hull pixels and maximum full-frame RGB channel < 0.005");
            }
            finally { filter.sharedMesh = originalMesh; Reset(); }
        }

        static void OverlayRoutingChecks()
        {
            Reset();
            material.SetTexture("_BaseMap", Solid(Color.white));
            material.SetColor("_EmissionColor", Color.white);
            material.SetFloat("_EmissionStrength", 1);
            material.SetColor("_OutlineColor", Color.red);
            material.SetFloat("_OutlineColorBrightness", 1);
            material.SetFloat("_OutlineColorSaturation", 1);
            material.SetFloat("_OutlineStrength", 1);
            material.SetFloat("_OutlineWidth", 2);
            material.SetFloat("_OutlineAverageNormal", 0);
            key.enabled = false;
            var filter = surface.GetComponent<MeshFilter>();
            var sphere = OutlineSphere();
            disposable.Add(sphere);
            filter.sharedMesh = sphere;
            try
            {
                var opaque = Capture("overlay-routing-surface-control", 640);
                int hullPixels = OutlinePixels(opaque);
                CheckThat("An ordinary surface and its outline both render", opaque.Luma > .8f && hullPixels > 64,
                    hullPixels, "center luminance > 0.8 and more than 64 red outline pixels");

                material.SetFloat("_MaterialType", 5);
                var overlay = Capture("overlay-routing-no-compositor", 640);
                float overlayMaximum = overlay.fullPixels.Max(p => Mathf.Max(p.r, Mathf.Max(p.g, p.b)));
                CheckThat("Overlay cannot draw ordinary surface color or outline without a compositor",
                    overlayMaximum < .005f, overlayMaximum, "maximum full-frame RGB channel < 0.005");

                // Positive composition is covered by EndfieldCapabilityPreviewChecks with real receiver depth and stencil.
            }
            finally { filter.sharedMesh = mesh; Reset(); }
        }

        static Frame Capture(string name, int resolution = Size)
        {
            // Cold first uses after keyword changes produced missing texture
            // contributions within one Editor tick. Separate compilation and
            // binding lifetime from the numeric equations: each observation gets an
            // isolated material snapshot and an explicitly synchronous pass
            // compile. Material construction/property drawers can synchronize
            // [Toggle] keywords. Keep the caller's exact requested state before
            // cloning: several probes deliberately use scalar=1/keyword=off.
            // Compile with matching scalars, then restore those contradictory
            // target scalars AND keywords before the FIRST and only draw.
            // No failed frame is discarded and no warm-up draw is substituted.
            var targetKeywords=MaterialKeywords(material);
            var targetToggles=NativeToggleValues(material);
            var record=new CaptureRecord {name=name,width=resolution,height=resolution,
                targetLocalKeywords=targetKeywords,targetNativeToggles=targetToggles,
                globalKeywords=Shader.enabledGlobalKeywords.Select(x=>x.name).OrderBy(x=>x,StringComparer.Ordinal).ToArray(),
                isolatedMaterialSnapshot=true,frameCount=Time.frameCount};
            report.captures.Add(record);
            record.keywordStates.Add(ReadKeywordState("source-before-snapshot",material));
            var drawMaterial=new Material(material);
            disposable.Add(drawMaterial);
            record.keywordStates.Add(ReadKeywordState("snapshot-after-constructor",drawMaterial));
            record.keywordStates.Add(ReadKeywordState("source-after-snapshot",material));
            drawMaterial.name="Capture snapshot - "+name;
            int forwardPass=drawMaterial.FindPass("ForwardLit");
            if(forwardPass<0) {Object.DestroyImmediate(drawMaterial);throw new InvalidOperationException("ForwardLit pass missing for "+name);}
            try
            {
                AlignNativeToggleValuesToKeywords(drawMaterial,targetKeywords);
                drawMaterial.shaderKeywords=targetKeywords;
                record.keywordStates.Add(ReadKeywordState("snapshot-aligned-for-compile",drawMaterial));
                record.compiledBeforePreparation=ShaderUtil.IsPassCompiled(drawMaterial,forwardPass);
                record.keywordStates.Add(ReadKeywordState("snapshot-after-initial-compile-query",drawMaterial));
                ShaderUtil.CompilePass(drawMaterial,forwardPass,true);
                record.keywordStates.Add(ReadKeywordState("snapshot-after-compile-pass",drawMaterial));
            }
            finally
            {
                SetNativeToggleValues(drawMaterial,targetToggles);
                drawMaterial.shaderKeywords=targetKeywords;
                record.keywordStates.Add(ReadKeywordState("snapshot-restored-target-state",drawMaterial));
            }
            record.compiledBeforeDraw=ShaderUtil.IsPassCompiled(drawMaterial,forwardPass);
            record.keywordStates.Add(ReadKeywordState("snapshot-after-final-compile-query",drawMaterial));
            if(!record.compiledBeforeDraw)
            {
                Object.DestroyImmediate(drawMaterial);
                throw new InvalidOperationException("Synchronous ForwardLit preparation did not complete before first draw: "+name);
            }
            surface.sharedMaterial=drawMaterial;
            record.keywordStates.Add(ReadKeywordState("snapshot-before-first-draw",drawMaterial));
            record.targetStateVerifiedBeforeDraw=MatchesKeywordTarget(drawMaterial,targetKeywords,targetToggles)
                && MatchesKeywordTarget(material,targetKeywords,targetToggles);
            CheckThat(name+" requested keyword/property state preserved before first draw",
                record.targetStateVerifiedBeforeDraw,record.targetStateVerifiedBeforeDraw ? 0 : 1,
                "snapshot and source exactly retain requested keyword set and all four native toggle scalars after compilation");
            if(!record.targetStateVerifiedBeforeDraw)
            {
                surface.sharedMaterial=material;Object.DestroyImmediate(drawMaterial);
                throw new InvalidOperationException("Material preparation changed requested keyword/property state before first draw: "+name);
            }
            record.localKeywords=MaterialKeywords(drawMaterial);
            record.strokeScale=drawMaterial.GetFloat("_StrokeScale");record.emotionIndex=drawMaterial.GetFloat("_EmotionIndex");
            record.emotionBlend=drawMaterial.GetFloat("_EmotionBlend");record.highlightMapVector=drawMaterial.GetVector("_HighlightMapVector");
            record.bumpScale=drawMaterial.GetFloat("_BumpScale");record.normalEncoding=drawMaterial.GetFloat("_NormalEncoding");
            record.materialType=drawMaterial.GetFloat("_MaterialType");record.skinNative=drawMaterial.GetFloat("_SkinNative");
            record.referenceX=surface.transform.localToWorldMatrix.MultiplyVector(Vector3.right);
            record.referenceY=surface.transform.localToWorldMatrix.MultiplyVector(Vector3.up);record.bindings=CaptureBindings(drawMaterial);
            var rt = new RenderTexture(resolution, resolution, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            rt.Create(); var previous = RenderTexture.active;
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBAFloat, false, true);
            try
            {
                record.renderRequests++;
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                record.keywordStates.Add(ReadKeywordState("snapshot-after-first-draw",drawMaterial));
                record.keywordStates.Add(ReadKeywordState("source-after-first-draw",material));
                record.targetStateVerifiedAfterDraw=MatchesKeywordTarget(drawMaterial,targetKeywords,targetToggles)
                    && MatchesKeywordTarget(material,targetKeywords,targetToggles);
                CheckThat(name+" requested keyword/property state survives first draw",
                    record.targetStateVerifiedAfterDraw && record.renderRequests==1,record.targetStateVerifiedAfterDraw ? 0 : 1,
                    "exact requested keyword/scalar state remains on snapshot and source; exactly one render request and no warm-up/retry");
                RenderTexture.active = rt; texture.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0); texture.Apply();
                // Central 50% is safely inside the procedural quad: no background/edge pixels affect response checks.
                var values = texture.GetPixels(resolution / 4, resolution / 4, resolution / 2, resolution / 2);
                var full = texture.GetPixels();
                CheckThat(name + " finite pixels", full.All(Finite), full.Count(v => !Finite(v)), "exactly 0 non-finite RGB pixels across the full frame");
                var preview = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true);
                try
                {
                    preview.SetPixels(full); preview.Apply();
                    File.WriteAllBytes(Path.Combine(output, name + ".png"), preview.EncodeToPNG());
                }
                finally { Object.DestroyImmediate(preview); }
                var frame = new Frame { pixels = values, fullPixels = full, width = resolution, height = resolution };
                bool valid = values.All(Finite);
                record.nonfinitePixels=full.Count(v=>!Finite(v));record.centerMean=valid ? Mean(frame) : Color.clear;
                record.centerLuma=valid ? frame.Luma : 0;record.compiledAfterDraw=ShaderUtil.IsPassCompiled(drawMaterial,forwardPass);
                record.globalKeywordsAfterDraw=Shader.enabledGlobalKeywords.Select(x=>x.name).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
                return frame;
            }
            finally
            {
                surface.sharedMaterial=material;RenderTexture.active = previous; rt.Release();
                Object.DestroyImmediate(rt); Object.DestroyImmediate(texture);Object.DestroyImmediate(drawMaterial);
            }
        }

        static string[] MaterialKeywords(Material value) => value.shaderKeywords.OrderBy(x=>x,StringComparer.Ordinal).ToArray();

        static Vector4 NativeToggleValues(Material value) => new Vector4(value.GetFloat("_StrokeOn"),value.GetFloat("_SpecularLine"),
            value.GetFloat("_UseEmotionMap"),value.GetFloat("_UseNativeHighlight"));

        static KeywordState ReadKeywordState(string stage,Material value) => new KeywordState
            {stage=stage,keywords=MaterialKeywords(value),nativeToggles=NativeToggleValues(value)};

        static void SetNativeToggleValues(Material value,Vector4 toggles)
        {
            value.SetFloat("_StrokeOn",toggles.x);value.SetFloat("_SpecularLine",toggles.y);
            value.SetFloat("_UseEmotionMap",toggles.z);value.SetFloat("_UseNativeHighlight",toggles.w);
        }

        static void AlignNativeToggleValuesToKeywords(Material value,string[] keywords)
        {
            SetNativeToggleValues(value,new Vector4(keywords.Contains("_STROKE_ON") ? 1 : 0,keywords.Contains("_SPECULAR_LINE") ? 1 : 0,
                keywords.Contains("_EMOTION_MAP") ? 1 : 0,keywords.Contains("_HIGHLIGHT_MAP") ? 1 : 0));
        }

        static bool MatchesKeywordTarget(Material value,string[] keywords,Vector4 toggles) =>
            MaterialKeywords(value).SequenceEqual(keywords) && NativeToggleValues(value).Equals(toggles);

        static List<BindingProbe> CaptureBindings(Material snapshot)
        {
            var probes=new List<BindingProbe>();
            foreach(string property in new[]{"_BaseMap","_BumpMap","_HairStrokeMap","_HairLineMap","_EmotionMap","_FaceLipMap"})
            {
                var texture=snapshot.GetTexture(property) as Texture2D;
                var probe=new BindingProbe {property=property,texture=texture!=null ? texture.name : "null",
                    scale=snapshot.GetTextureScale(property),offset=snapshot.GetTextureOffset(property),
                    pixelReadable=texture!=null && texture.isReadable,
                    graphicsFormat=texture!=null ? texture.graphicsFormat.ToString() : "null",
                    compressedTexture=texture!=null && UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(texture.graphicsFormat)};
                if(probe.pixelReadable && !probe.compressedTexture)
                {probe.pixel00=texture.GetPixel(0,0);probe.pixelSampleCaptured=true;}
                else if(probe.compressedTexture)
                    probe.pixelSampleNote="Original compressed GPU payload retained; this binding probe does not invoke a CPU BC decoder. Raw/mip hashes are audited by the original payload importer.";
                probes.Add(probe);
            }
            return probes;
        }

        static bool Finite(Color c) => !float.IsNaN(c.r) && !float.IsNaN(c.g) && !float.IsNaN(c.b) &&
            !float.IsInfinity(c.r) && !float.IsInfinity(c.g) && !float.IsInfinity(c.b);
        static float Difference(Frame a, Frame b) => a.pixels.Zip(b.pixels, (x, y) => (Mathf.Abs(x.r-y.r)+Mathf.Abs(x.g-y.g)+Mathf.Abs(x.b-y.b))/3).Average();
        static float FullDifference(Frame a, Frame b) => a.fullPixels.Zip(b.fullPixels, (x, y) => (Mathf.Abs(x.r-y.r)+Mathf.Abs(x.g-y.g)+Mathf.Abs(x.b-y.b))/3).Average();
        static bool IsOutline(Color c) => c.r > .1f && c.r > c.g * 1.5f + .05f && c.r > c.b * 1.5f + .05f;
        static bool IsCovered(Color c) => c.r + c.g + c.b > .3f;
        static int OutlinePixels(Frame frame) => frame.fullPixels.Count(IsOutline);
        static int AddedOutlinePixels(Frame baseline, Frame frame) => frame.fullPixels.Where((p, i) => IsOutline(p) && !IsCovered(baseline.fullPixels[i])).Count();
        static float OutlineBoundaryFraction(Frame baseline, Frame frame, int radius)
        {
            int total = 0, nearBoundary = 0;
            for (int y = 0; y < frame.height; y++) for (int x = 0; x < frame.width; x++)
            {
                if (!IsOutline(frame.fullPixels[y * frame.width + x])) continue;
                total++;
                bool near = false;
                for (int dy = -radius; dy <= radius && !near; dy++) for (int dx = -radius; dx <= radius; dx++)
                {
                    int px = x + dx, py = y + dy;
                    if (px >= 0 && px < baseline.width && py >= 0 && py < baseline.height &&
                        IsCovered(baseline.fullPixels[py * baseline.width + px])) { near = true; break; }
                }
                if (near) nearBoundary++;
            }
            return nearBoundary / Mathf.Max(1f, total);
        }
        static void CheckThat(string name, bool passed, float value, string boundary)
        {
            report.checks.Add(new Check { name = name, passed = passed, value = value, boundary = boundary });
            Debug.Log("ZMD_MATERIAL_CHECK " + (passed ? "PASS " : "FAIL ") + name + " = " + value + " | " + boundary);
        }
        static Texture2D Solid(Color value) => Texture((x,y) => value);
        static Texture2D AlphaSplit() => Texture((x,y) => new Color(1,1,1,x < 4 ? 0 : 1));
        static Texture2D Gradient() => Texture((x,y) => new Color(x/7f,x/7f,0,1));
        static Texture2D Texture(Func<int,int,Color> color)
        {
            var texture = new Texture2D(8,8,TextureFormat.RGBA32,false,true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[64]; for (int y=0;y<8;y++) for (int x=0;x<8;x++) pixels[y*8+x]=color(x,y);
            texture.SetPixels(pixels); texture.Apply(); disposable.Add(texture); return texture;
        }
        static Mesh Quad()
        {
            var quad = new Mesh { name = "Procedural regression quad" };
            quad.vertices = new[] {new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
            quad.uv = new[] {Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            quad.normals = Enumerable.Repeat(Vector3.back,4).ToArray(); quad.tangents = Enumerable.Repeat(new Vector4(1,0,0,-1),4).ToArray();
            quad.triangles = new[] {0,2,1,0,3,2}; quad.RecalculateBounds(); return quad;
        }
        static Mesh OutlineSphere()
        {
            const int longitude = 64, latitude = 32;
            const float radius = .8f;
            var vertices = new Vector3[(longitude + 1) * (latitude + 1)];
            var normals = new Vector3[vertices.Length]; var tangents = new Vector4[vertices.Length];
            var uv = new Vector2[vertices.Length]; var indices = new List<int>();
            for (int y = 0; y <= latitude; y++) for (int x = 0; x <= longitude; x++)
            {
                float theta = y * Mathf.PI / latitude, phi = x * 2 * Mathf.PI / longitude;
                var normal = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                int i = y * (longitude + 1) + x;
                vertices[i] = normal * radius; normals[i] = normal;
                tangents[i] = new Vector4(-Mathf.Sin(phi), 0, Mathf.Cos(phi), 1);
                uv[i] = new Vector2(normal.x * .5f + .5f, normal.y * .5f + .5f);
                if (y == latitude || x == longitude) continue;
                int a = i, b = i + 1, c = i + longitude + 1, d = c + 1;
                indices.AddRange(new[] { a, b, c, b, d, c });
            }
            var result = new Mesh { name = "Closed outline GPU regression sphere" };
            result.vertices = vertices; result.normals = normals; result.tangents = tangents; result.uv = uv;
            result.SetTriangles(indices, 0); result.RecalculateBounds(); return result;
        }
        static void Finish(Exception exception)
        {
            EditorApplication.update -= Tick;
            if (report == null) report = new Report { unity = Application.unityVersion };
            if (exception != null) report.error = exception.ToString();
            report.passed = exception == null && report.checks.Count > 0 && report.checks.All(c => c.passed);
            try
            {
                output = output ?? Path.GetFullPath(overlayRoutingOnly ? "TestResults/OverlayRoutingChecks" : "TestResults/MaterialChecks"); Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output,"material-checks.json"),JsonUtility.ToJson(report,true));
            }
            finally
            {
                if (globalsCaptured)
                {
                    GraphicsSettings.defaultRenderPipeline = oldDefault; QualitySettings.renderPipeline = oldQuality;
                    ShaderUtil.allowAsyncCompilation = oldAsync;
                }
                if (scene.IsValid() && priorScene.IsValid()) EditorSceneManager.CloseScene(scene,true);
                else if (scene.IsValid()) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if (priorScene.IsValid()) SceneManager.SetActiveScene(priorScene);
                if (priorLights != null) foreach (var light in priorLights) if (light != null) light.enabled=true;
                if (disposable != null) foreach (var item in disposable) if (item != null) Object.DestroyImmediate(item);
                if (!string.IsNullOrEmpty(tempAssets) && AssetDatabase.IsValidFolder(tempAssets)) AssetDatabase.DeleteAsset(tempAssets);
            }
            Debug.Log("ZMD_MATERIAL_CHECKS " + (report.passed ? "PASS " : "FAIL ") + output + " " + report.error);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }
    }
}
