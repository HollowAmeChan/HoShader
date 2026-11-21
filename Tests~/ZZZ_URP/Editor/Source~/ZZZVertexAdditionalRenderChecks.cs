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
using Scalar = HoShader.ZZZPreview.ZZZVertexAdditionalLightingChecks;
using Eye = HoShader.ZZZPreview.ZZZEyeForwardRenderChecks;
using Face = HoShader.ZZZPreview.ZZZFaceForwardRenderChecks;
using Standard = HoShader.ZZZPreview.ZZZMatCapStageRenderChecks;

namespace HoShader.ZZZPreview
{
    public static class ZZZVertexAdditionalRenderChecks
    {
        const string Root = "D:/Unity_Fork/HoShader/";
        const string ShaderAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string OutputPath = "D:/ZZZ_unpack/work/material-validation/vertex-additional-render-report.json";
        const int Size = 192;
        const float AbsoluteTolerance = .0005f, RelativeTolerance = .00003f;
        static readonly Color Clear = new Color(-8192, -8192, -8192, -8192);
        static readonly string[] Keywords = { "FOG_LINEAR", "FOG_EXP", "FOG_EXP2", "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE", "_MAIN_LIGHT_SHADOWS_SCREEN", "_SHADOWS_SOFT" };
        [Serializable] sealed class Evidence { public string path, sha256; }
        [Serializable] sealed class Result
        {
            public string family, fixture;
            public int debugMode, comparedPixels, coverageMismatches, nonFinitePixels, subHalfInvalidStatePixels;
            public int distinguishesPsEvaluation, distinguishesDroppedGlobal, distinguishesRowPairing, distinguishesNormalizedAngular, distinguishesRecordOrder, distinguishesPostSumGlobal;
            public float maximumAbsoluteError, maximumNormalizedError;
            public Color maximumErrorActual, maximumErrorExpected, firstActual, firstExpected;
            public bool perspective, transformed, passed, establishedConsumerComparison, provenancePropagationOnly;
        }
        [Serializable] sealed class Report
        {
            public string status = "running", createdAtUtc, unityVersion, graphicsApi, failure;
            public int schemaVersion = 1, rendererFeatures, qualifiedNativeMask = 0, rasterFixtures, finalFixtures, missingFixtures, qualificationFixtures, domainFixtures, countFixtures, zeroEdgeFixtures, savedLegacyMaterials;
            public bool readbackRowsIncreaseWithWorldY, newMaterialDefaultsVerified;
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance;
            public string scope = "Actual production Character Forward VS record evaluator and perspective interpolation, then Standard/Face/Eye material consumers. CPU source values are computed independently once per vertex by the separately qualified instruction scalar reference, never recomputed at pixel P for the expected image. Final colors compare with the established mode0 UV5 consumer carrying those CPU vertex results. Synthetic records and propagation-only qualification fixtures do not qualify native producers, native record allocation, capture pixels, deferred scheduling or any Renderer Feature.";
            public string precision = "D3D11 8-bit viewport snapping and original clip W define perspective-correct interpolation. Pixels within .045 screen barycentric weight of ordinary triangle edges are excluded, matching established raster fixtures. Debug RGB/required, actual interpolated binary sentinels and final consumer differences retain the unchanged .0005 absolute plus .00003 relative threshold. Integer source/consumer status is exact; source binary constants were separately exact in the batch11 compute checker. The zero-edge status fixture samples its explicitly aligned covered edge independently of this interior loop. No equation, mask or threshold is relaxed to match.";
            public string availability = "Mode0 preserves UV5 and ignores all new source inputs. Strict .5<mode<1.5 uses explicit record inputs; unsupported nonzero modes report missing count1. Interpolated raw missing/invalid>0 clears only the selected consumer additional provided bit, and raw unqualified>0 clears its qualified bit; bits are never ORed. Required mask and RGB interpolate; source debug alone rounds masks. Invalid vertices0/1/2 are rotated through far-depth witnesses, including counted raw invalid values below .5. A separate binary-aligned orthographic shared-edge witness checks only actually covered zero-weight edge pixels: that edge remains complete, unlike any whole-primitive failure reduction. Nonfinite requested modes are checked via finite RGB/consumer diagnostics, not their intentionally raw debug1 mode channel.";
            public List<Evidence> evidence = new List<Evidence>(); public List<Result> results = new List<Result>();
        }
        sealed class Fixture
        {
            public string family, providedName, qualifiedName, debugName;
            public int required, additionalBit, pass; public Material material; public Camera camera;
        }
        sealed class Triangle
        {
            public Mesh mesh; public Matrix4x4 model; public Vector3[] world;
            public bool transformed;
        }

        [MenuItem("HoShader/ZZZ/Validate Production Vertex Additional Forward")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion, graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            var owned = new List<UnityEngine.Object>();
            try
            {
                Require(QualitySettings.activeColorSpace == ColorSpace.Linear && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Vertex additional fixtures require pinned Linear D3D11.");
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; Require(pipeline, "Pinned URP project required.");
                foreach (var data in pipeline.rendererDataList) if (data) report.rendererFeatures += data.rendererFeatures.Count;
                Require(report.rendererFeatures == 0, "Pure vertex additional must not install Renderer Features.");
                PinEvidence(report); AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                foreach (string asset in new[] { "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZVertexAdditionalLighting.hlsl", "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZVertexAdditionalMaterialBindings.hlsl", ShaderAsset })
                    AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderAsset); Require(shader && !ShaderUtil.ShaderHasError(shader), "Production Character shader must compile.");
                ShaderUtil.ClearCachedData(shader);
                VerifySavedLegacyMaterials(report, shader);
                var cameraObject = Own(owned, new GameObject("ZZZ vertex additional validation camera", typeof(Camera)));
                var camera = cameraObject.GetComponent<Camera>(); camera.enabled = false; camera.transform.position = new Vector3(0, 0, -3.5f);
                camera.orthographic = true; camera.orthographicSize = 1; camera.aspect = 1; camera.fieldOfView = 60; camera.nearClipPlane = .1f; camera.farClipPlane = 15;
                var probe = Create("Eye", shader, camera, owned); BindSource(probe, Scalar.DefaultInput(), 0); SetDebug(probe, 2);
                report.newMaterialDefaultsVerified = true;
                var corner = Own(owned, Corner()); Color[] pixels = Draw(probe, corner, Matrix4x4.identity);
                bool lower = Covered(pixels[(Size / 8) * Size + Size / 8]), upper = Covered(pixels[(Size - Size / 8 - 1) * Size + Size / 8]);
                Require(lower != upper && !Covered(pixels[(Size / 8) * Size + Size - Size / 8 - 1]), "Corner probe did not establish readback Y orientation.");
                report.readbackRowsIncreaseWithWorldY = lower;
                foreach (string family in new[] { "Eye", "Face", "Standard" })
                {
                    var fixture = Create(family, shader, camera, owned);
                    ValidateGeometry(report, fixture, owned);
                    camera.orthographic = false; var triangle = MakeTriangle(camera, false, owned);
                    ValidateCountsAndModes(report, fixture, triangle);
                    ValidateAvailability(report, fixture, triangle);
                    ValidateDomains(report, fixture, triangle, owned);
                    ValidateZeroWeightEdge(report, fixture, owned);
                    ValidateOrderedConstants(report, fixture, triangle);
                    SetFamily(fixture, fixture.required, 0); fixture.material.SetFloat("_ZZZVertexAdditionalQualifiedMask", 0);
                    Require(fixture.material.GetFloat(fixture.qualifiedName) == 0 && fixture.material.GetFloat("_ZZZVertexAdditionalQualifiedMask") == 0, "Synthetic fixture retained native qualification.");
                }
                Require(!ShaderUtil.ShaderHasError(shader), "Production shader failed during vertex additional raster checks.");
                report.status = "passed-vertex-additional-forward-render-validation";
            }
            catch (Exception exception) { report.status = "failed"; report.failure = exception.ToString(); throw; }
            finally
            {
                for (int index = owned.Count - 1; index >= 0; index--) if (owned[index]) UnityEngine.Object.DestroyImmediate(owned[index]);
                Directory.CreateDirectory(Path.GetDirectoryName(OutputPath)); File.WriteAllText(OutputPath, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_VERTEX_ADDITIONAL_RENDER " + report.status + " fixtures=" + report.results.Count);
        }

        static Fixture Create(string family, Shader shader, Camera camera, List<UnityEngine.Object> owned)
        {
                var m = Own(owned, new Material(shader)); VerifyDefaults(m); var f = new Fixture { family = family, material = m, camera = camera, pass = m.FindPass("ForwardLitCandidate") };
            Require(f.pass >= 0, "Production Forward pass missing.");
            if (family == "Eye") { var s = Eye.MakeScenario(); Eye.Bind(m, s, owned); f.required = 1023; f.additionalBit = 128; }
            else if (family == "Face") { var s = Face.MakeScenario(); s.head0 = Vector4.zero; s.head1 = new Vector4(0, 0, -1.6f, 0); s.head2 = new Vector4(.1f, 1, .1f, 0); Face.Bind(m, s, owned); f.required = 511; f.additionalBit = 128; }
            else
            {
                var s = Standard.MakeScenario(0); s.variant = 0; s.mode = 0;
                // This inactive MatCap binding is local to this fixture rather
                // than borrowing the helper's temporary array cache lifetime.
                var array = Own(owned, new Texture2DArray(1, 1, 1, TextureFormat.RGBAFloat, false, true)); array.SetPixels(new[] { Color.white }, 0); array.Apply(false, false);
                Standard.Bind(m, s, owned, array); m.SetFloat("_ZZZMatCapValueMode", 0); f.required = 63; f.additionalBit = 16;
            }
            string prefix = family == "Eye" ? "_ZZZEye" : family == "Face" ? "_ZZZFace" : "_ZZZStandard";
            f.providedName = prefix + "ProvidedMask"; f.qualifiedName = prefix + "QualifiedMask"; f.debugName = prefix + "ValueDebug";
            foreach (string property in new[] { "_ZZZVertexAdditionalSourceMode", "_ZZZVertexAdditionalProvidedMask", "_ZZZVertexAdditionalQualifiedMask", "_ZZZVertexAdditionalCount", "_ZZZVertexAdditionalGlobalIntensity", "_ZZZVertexAdditionalValueDebug" })
                Require(m.HasProperty(property), "Vertex additional production property missing: " + property);
            m.SetFloat("_Cull", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", 1); m.SetFloat("_DstBlend", 0); m.SetFloat("_AlphaSrcBlend", 1); m.SetFloat("_AlphaDstBlend", 0);
            m.SetFloat("_ZZZBaseColorSourceMode", 0); m.SetFloat("_ZZZBaseColorValueDebug", 0); m.SetFloat("_ZZZMatCapValueDebug", 0);
            SetFamily(f, f.required, 0); SetDebug(f, 0); return f;
        }
        static void ValidateGeometry(Report r, Fixture f, List<UnityEngine.Object> owned)
        {
            foreach (int geometry in new[] { 0, 1, 2 })
            {
                f.camera.orthographic = geometry == 0; var triangle = MakeTriangle(f.camera, geometry == 2, owned);
                var input = VariableInput(); string name = (geometry == 0 ? "orthographic" : "perspective") + (geometry == 2 ? "-rotated-nonuniform" : "-identity");
                BindSource(f, input, 1); SetDebug(f, 2); var expected = ReferenceVertices(input, triangle.world);
                Result numeric = Check(r, f, triangle, name + "-actual-VS-RGB", 2, Draw(f, triangle), w => InterpolatedSource(expected, w, 2, 1), witnesses: geometry == 1 ? input : (Scalar.Input?)null);
                if (geometry == 1) Require(numeric.distinguishesPsEvaluation > 100 && numeric.distinguishesDroppedGlobal > 100 && numeric.distinguishesRowPairing > 100 && numeric.distinguishesNormalizedAngular > 100, "Perspective vertex witness failed to distinguish incorrect evaluation/routing.");
                SetDebug(f, 1); Check(r, f, triangle, name + "-all-supplied-native-unqualified", 1, Draw(f, triangle), w => new Color(1, 0, 127, 0), true);
                CompareFinal(r, f, triangle, input, name + "-final-versus-CPU-UV5");
                r.rasterFixtures += 2;
            }
            var stateTriangle = MakeTriangle(f.camera, false, owned); SetDebug(f, 0); SetFamilyDebug(f, 1); Check(r, f, stateTriangle, "normal-family-native-qualified-zero", 1, Draw(f, stateTriangle), w => FamilyStatus(f, f.required, 0, false, true), true);
            SetFamilyDebug(f, 0);
        }
        static void ValidateCountsAndModes(Report r, Fixture f, Triangle t)
        {
            foreach (float count in new[] { -.5f, .99999994f, 1.75f, 2.25f, 3.75f, 4.25f, float.MaxValue })
            {
                var a = VariableInput(); a.flagsCount.z = count; BindSource(f, a, 1); SetDebug(f, 2); var expected = ReferenceVertices(a, t.world);
                Check(r, f, t, "float-count-" + FloatName(count), 2, Draw(f, t), w => InterpolatedSource(expected, w, 2, 1)); r.countFixtures++;
                if (count == 1.75f) CompareFinal(r, f, t, a, "fractional-count-final-versus-CPU-UV5");
            }
            foreach (float mode in new[] { Previous(-1.5f), -1.5f, Following(-1.5f), Previous(-.5f), -.5f, Following(-.5f) })
            {
                var a = VariableInput(); a.flagsCount.z = 1; a.light0.distanceAngular.y = mode;
                BindSource(f, a, 1); SetDebug(f, 2); var expected = ReferenceVertices(a, t.world);
                Check(r, f, t, "strict-distance-mode-" + FloatName(mode), 2, Draw(f, t), w => InterpolatedSource(expected, w, 2, 1)); r.rasterFixtures++;
            }
            foreach (float mode in new[] { .5f, Following(.5f), Previous(1.5f), 1.5f, 2f, -1f })
            {
                var a = VariableInput(); BindSource(f, a, mode); SetDebug(f, 1);
                bool supported = mode > .5f && mode < 1.5f;
                Check(r, f, t, "strict-source-mode-" + FloatName(mode), 1, Draw(f, t), w => supported ? new Color(mode, 0, 127, 0) : new Color(mode, 1, 1, 0), true); r.countFixtures++;
            }
            foreach (float mode in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                var a = VariableInput(); BindSource(f, a, mode); SetDebug(f, 2);
                Check(r, f, t, "nonfinite-requested-mode-finite-RGB-diagnostic-" + FloatName(mode), 2, Draw(f, t), w => new Color(0, 0, 0, 1));
                SetDebug(f, 0); SetFamilyDebug(f, 1); Check(r, f, t, "nonfinite-mode-clears-family-" + FloatName(mode), 1, Draw(f, t), w => FamilyStatus(f, f.required, 0, true, true), true); SetFamilyDebug(f, 0); r.countFixtures += 2;
            }
            var off = VariableInput(); off.flagsCount = new Vector4(1, 0, 0, 0); off.positionGlobal = Vector4.one * float.NaN;
            off.light0 = off.light1 = off.light2 = off.light3 = PoisonRecord();
            BindSource(f, off, 1); SetDebug(f, 1); Check(r, f, t, "explicit-count0-only-count-provided", 1, Draw(f, t), w => new Color(1, 0, 1, 0), true);
            SetDebug(f, 2); Check(r, f, t, "explicit-count0-RGB-zero-required1", 2, Draw(f, t), w => new Color(0, 0, 0, 1));
            CompareFinal(r, f, t, off, "explicit-count0-final-versus-UV5-zero"); r.countFixtures += 2;
            off.flagsCount.x = 0; BindSource(f, off, 1); SetDebug(f, 1); Check(r, f, t, "default-count0-unprovided-remains-missing", 1, Draw(f, t), w => new Color(1, 1, 1, 0), true);
            SetDebug(f, 0); SetFamilyDebug(f, 1); Check(r, f, t, "default-count0-clears-consumer-additional", 1, Draw(f, t), w => FamilyStatus(f, f.required, 0, true, true), true); SetFamilyDebug(f, 0); r.countFixtures += 2;
        }
        static void ValidateAvailability(Report r, Fixture f, Triangle t)
        {
            foreach (int bit in new[] { 1, 2, 4, 8, 16, 32, 64 })
            {
                var a = VariableInput(); a.flagsCount = new Vector4(127 ^ bit, 127, 4, 0); BindSource(f, a, 1); SetFamily(f, f.required, 0); SetDebug(f, 1);
                int required = bit == 1 ? 1 : 127;
                Check(r, f, t, "missing-source-bit" + bit, 1, Draw(f, t), w => new Color(1, bit, bit, 0), true);
                SetDebug(f, 2); Check(r, f, t, "missing-source-empty-derived-bit" + bit, 2, Draw(f, t), w => new Color(0, 0, 0, required));
                SetDebug(f, 0); SetFamilyDebug(f, 1); Check(r, f, t, "missing-source-tightens-family-bit" + bit, 1, Draw(f, t), w => FamilyStatus(f, f.required, 0, true, true), true);
                SetFamilyDebug(f, 0); r.missingFixtures += 3;
                a.flagsCount.x = 127; a.flagsCount.y = 127 ^ bit; BindSource(f, a, 1); SetFamily(f, f.required, f.required); SetDebug(f, 1);
                Check(r, f, t, "propagation-only-unqualified-source-bit" + bit, 1, Draw(f, t), w => new Color(1, 0, bit, 0), true, provenance: true);
                SetDebug(f, 0); SetFamilyDebug(f, 1); Check(r, f, t, "propagation-only-clears-family-qualified-bit" + bit, 1, Draw(f, t), w => FamilyStatus(f, f.required, f.required, false, true), true, provenance: true);
                SetFamilyDebug(f, 0); r.qualificationFixtures += 2;
            }
            var full = VariableInput(); full.flagsCount.y = 127; BindSource(f, full, 1); SetFamily(f, f.required, f.required); SetDebug(f, 0); SetFamilyDebug(f, 1);
            Check(r, f, t, "propagation-only-all-required-qualified-retains-family", 1, Draw(f, t), w => FamilyStatus(f, f.required, f.required, false, false), true, provenance: true);
            SetFamily(f, f.required ^ f.additionalBit, f.required);
            Check(r, f, t, "propagation-only-source-success-never-ORs-old-consumer-provided", 1, Draw(f, t), w => FamilyStatus(f, f.required ^ f.additionalBit, f.required, false, false), true, provenance: true);
            SetFamilyDebug(f, 0); SetFamily(f, f.required, 0); r.qualificationFixtures += 2;
        }
        static void ValidateDomains(Report r, Fixture f, Triangle t, List<UnityEngine.Object> owned)
        {
            var a = VariableInput(); a.flagsCount.z = 1; a.light0.position.w = float.NaN; a.light0.angularVector.w = float.PositiveInfinity; a.light0.color.w = float.NegativeInfinity;
            a.light1 = a.light2 = a.light3 = PoisonRecord(); BindSource(f, a, 1); SetDebug(f, 2); var expected = ReferenceVertices(a, t.world);
            Check(r, f, t, "inactive-records-and-padding-nonfinite-unused", 2, Draw(f, t), w => InterpolatedSource(expected, w, 2, 1));
            CompareFinal(r, f, t, a, "inactive-poison-final-versus-CPU-UV5"); r.domainFixtures++;
            a.light0.angularVector.x = float.NaN; a.positionGlobal.w = 0; BindSource(f, a, 1); SetDebug(f, 1);
            Check(r, f, t, "active-NaN-global0-does-not-skip-record", 1, Draw(f, t), w => new Color(1, 0, 15, 128), true);
            SetDebug(f, 0); SetFamilyDebug(f, 1); Check(r, f, t, "active-invalid-clears-family-additional", 1, Draw(f, t), w => FamilyStatus(f, f.required, 0, true, true), true); SetFamilyDebug(f, 0); r.domainFixtures += 2;
            f.camera.farClipPlane = 256; Triangle single = null;
            for (int invalidVertex = 0; invalidVertex < 3; invalidVertex++)
            {
                single = MakeTriangle(f.camera, false, owned, invalidVertex); a = VariableInput(); a.flagsCount.z = 1; a.positionGlobal.w = 4;
                a.light0.position = V4(single.world[invalidVertex]); a.light0.angularVector = Vector4.zero; a.light0.distanceAngular = new Vector4(0, 0, 0, 1); a.light0.color = new Vector4(.3f, .5f, .7f, 0);
                expected = ReferenceVertices(a, single.world);
                for (int i = 0; i < 3; i++) Require(expected[i].masks.w == (i == invalidVertex ? 128 : 0), "Single-vertex source invalid fixture is not isolated.");
                string suffix = "-vertex" + invalidVertex;
                BindSource(f, a, 1); SetDebug(f, 2); Check(r, f, single, "single-invalid-interpolates-empty-local-RGB" + suffix, 2, Draw(f, single), w => InterpolatedSource(expected, w, 2, 1));
                SetDebug(f, 1); Result sourceState = Check(r, f, single, "single-invalid-positive-weight-state" + suffix, 1, Draw(f, single), w => new Color(1, 0, 15, 128), true, invalidVertex: invalidVertex);
                SetDebug(f, 0); SetFamilyDebug(f, 1); Result familyState = Check(r, f, single, "single-invalid-clears-family-throughout-interior" + suffix, 1, Draw(f, single), w => FamilyStatus(f, f.required, 0, true, true), true, invalidVertex: invalidVertex);
                Require(sourceState.subHalfInvalidStatePixels > 100 && familyState.subHalfInvalidStatePixels > 100, "Single-invalid fixture did not distinguish raw>0 from an incorrect .5 threshold.");
                SetFamilyDebug(f, 0); r.domainFixtures += 3;
            }
            // Legacy mode must ignore every record input even when poisoned.
            single.mesh.SetUVs(5, new List<Vector3> { new Vector3(.13f, .27f, .49f), new Vector3(.61f, .08f, .21f), new Vector3(.17f, .53f, .06f) });
            var stream = new[] { new Vector3(.13f, .27f, .49f), new Vector3(.61f, .08f, .21f), new Vector3(.17f, .53f, .06f) };
            var poison = Scalar.DefaultInput(); poison.flagsCount = new Vector4(0, 0, float.NaN, 0); poison.positionGlobal.w = float.NaN; poison.light0 = poison.light1 = poison.light2 = poison.light3 = PoisonRecord();
            BindSource(f, poison, 0); SetDebug(f, 2); Check(r, f, single, "mode0-UV5-ignores-all-poisoned-new-values", 2, Draw(f, single), w => C(Mix(stream, w), 0));
            SetDebug(f, 1); Check(r, f, single, "mode0-all-source-status-remains-zero", 1, Draw(f, single), w => Color.clear, true); r.domainFixtures += 2; f.camera.farClipPlane = 15;
        }
        static void ValidateOrderedConstants(Report r, Fixture f, Triangle t)
        {
            var a = VariableInput(); a.flagsCount.z = 4; a.positionGlobal.w = 3;
            for (int i = 0; i < 4; i++) { var light = Scalar.GetRecord(a, i); light.angularVector = Vector4.zero; light.distanceAngular = new Vector4(0, -2, 0, 1); Scalar.SetRecord(ref a, i, light); }
            a.light0.color = new Vector4(16777216, 0, -16777216, 0); a.light1.color = new Vector4(1, 16777216, 1, 0);
            a.light2.color = new Vector4(-16777216, 1, 16777216, 0); a.light3.color = new Vector4(0, -16777216, 0, 0);
            BindSource(f, a, 1); SetDebug(f, 2);
            Result fixedResult = Check(r, f, t, "independent-binary-global-before-RGB-and-ordered-MAD", 2, Draw(f, t), w => new Color(4, 4, 4, 127), orderedWitness: true);
            // These constants are independent of Scalar.Reference: moving
            // global3 outside the sum yields (0,0,3); swapping rows1/2 gives
            // (3,4,3), unlike the source's (4,4,4).
            Require(fixedResult.distinguishesRecordOrder > 100 && fixedResult.distinguishesPostSumGlobal > 100, "Ordered fixed witness does not distinguish record order / post-sum global."); r.rasterFixtures++;
        }
        static void ValidateZeroWeightEdge(Report report, Fixture f, List<UnityEngine.Object> owned)
        {
            bool previousOrthographic = f.camera.orthographic; f.camera.orthographic = true;
            var source = new Result { family = f.family, fixture = "zero-weight-shared-edge-source-remains-valid", debugMode = 1 };
            var consumer = new Result { family = f.family, fixture = "zero-weight-shared-edge-family-remains-complete", debugMode = 1 };
            // All coordinates are binary-exact. At Size192 the horizontal edge
            // is exactly viewport Y49.5, through pixel centers. Its first two
            // vertex failure values are0. The third vertex alone is invalid.
            foreach (float thirdY in new[] { .75f, -.9375f })
            {
                var world = new[] { new Vector3(-.828125f, -.484375f, 0), new Vector3(.828125f, -.484375f, 0), new Vector3(0, thirdY, 0) };
                var mesh = Own(owned, new Mesh { vertices = world, normals = Enumerable.Repeat(Vector3.forward, 3).ToArray(), tangents = Enumerable.Repeat(new Vector4(1, 0, 0, 1), 3).ToArray(), colors = Enumerable.Repeat(new Color(64.25f / 255f, .7f, 16f / 255f, .17f), 3).ToArray(), uv = Enumerable.Repeat(new Vector2(.3125f, .6875f), 3).ToArray(), triangles = new[] { 0, 2, 1 } });
                mesh.SetUVs(3, Enumerable.Repeat(new Vector2(.25f, .75f), 3).ToList()); mesh.SetUVs(5, Enumerable.Repeat(new Vector3(8, 7, 6), 3).ToList()); mesh.RecalculateBounds();
                var input = VariableInput(); input.flagsCount.z = 1; input.positionGlobal.w = 4;
                input.light0.position = V4(world[2]); input.light0.angularVector = Vector4.zero; input.light0.distanceAngular = new Vector4(0, 0, 0, 1);
                var vertices = ReferenceVertices(input, world); Require(vertices[0].masks.w == 0 && vertices[1].masks.w == 0 && vertices[2].masks.w == 128, "Zero-edge witness is not isolated.");
                SetFamily(f, f.required, 0); BindSource(f, input, 1); SetDebug(f, 1);
                Color[] sourcePixels = Draw(f, mesh, Matrix4x4.identity);
                SetDebug(f, 0); SetFamilyDebug(f, 1); Color[] consumerPixels = Draw(f, mesh, Matrix4x4.identity);
                int row = report.readbackRowsIncreaseWithWorldY ? 49 : Size - 1 - 49;
                for (int x = 24; x < Size - 24; x++)
                {
                    // D3D's top-left coverage includes one side of the shared
                    // edge. Only pixels actually covered by that draw qualify.
                    Color a = sourcePixels[row * Size + x], b = consumerPixels[row * Size + x];
                    if (Covered(a)) AddExactEdge(source, a, new Color(1, 0, 15, 0));
                    if (Covered(b)) AddExactEdge(consumer, b, FamilyStatus(f, f.required, 0, false, true));
                }
            }
            foreach (Result result in new[] { source, consumer })
            {
                result.passed = result.comparedPixels > 100 && result.nonFinitePixels == 0 && result.maximumNormalizedError == 0;
                report.results.Add(result); Require(result.passed, f.family + "/" + result.fixture + ": pixels=" + result.comparedPixels + " error=" + result.maximumAbsoluteError); report.zeroEdgeFixtures++;
            }
            SetFamilyDebug(f, 0); f.camera.orthographic = previousOrthographic;
        }
        static void AddExactEdge(Result result, Color actual, Color expected)
        {
            if (result.comparedPixels == 0) { result.firstActual = actual; result.firstExpected = expected; }
            result.comparedPixels++; if (!Finite(actual)) { result.nonFinitePixels++; return; }
            float error = 0; for (int c = 0; c < 4; c++) error = Mathf.Max(error, Mathf.Abs(actual[c] - expected[c]));
            if (error > result.maximumAbsoluteError) { result.maximumAbsoluteError = error; result.maximumErrorActual = actual; result.maximumErrorExpected = expected; }
            if (error != 0) result.maximumNormalizedError = float.MaxValue;
        }
        static void CompareFinal(Report r, Fixture f, Triangle t, Scalar.Input input, string name)
        {
            var reference = ReferenceVertices(input, t.world); Require(reference.All(v => v.state.x == 1), "Final complete-input comparison requires all vertices evaluated.");
            t.mesh.SetUVs(5, Enumerable.Repeat(new Vector3(8, 7, 6), 3).ToList()); BindSource(f, input, 1); SetFamily(f, f.required, 0); SetDebug(f, 0); Color[] actual = Draw(f, t);
            t.mesh.SetUVs(5, reference.Select(v => XYZ(v.colorActive)).ToList()); var poison = input; poison.flagsCount.x = 0; poison.flagsCount.z = float.NaN; poison.positionGlobal.w = float.NaN; poison.light0 = poison.light1 = poison.light2 = poison.light3 = PoisonRecord(); BindSource(f, poison, 0);
            Color[] established = Draw(f, t); Check(r, f, t, name, 0, actual, null, referencePixels: established, established: true); r.finalFixtures++;
            t.mesh.SetUVs(5, Enumerable.Repeat(new Vector3(8, 7, 6), 3).ToList()); BindSource(f, input, 1);
        }
        static Color FamilyStatus(Fixture f, int provided, int qualified, bool upstreamBad, bool upstreamUnqualified)
        {
            if (upstreamBad) provided &= ~f.additionalBit;
            if (upstreamBad || upstreamUnqualified) qualified &= ~f.additionalBit;
            int missing = f.required & ~provided, unqualified = f.required & ~(provided & qualified);
            return new Color(missing, unqualified, missing == 0 ? 1 : 0, f.family == "Standard" ? 1 : missing);
        }
        static void BindSource(Fixture f, Scalar.Input input, float mode)
        {
            Material m = f.material; m.SetFloat("_ZZZVertexAdditionalSourceMode", mode); m.SetFloat("_ZZZVertexAdditionalProvidedMask", input.flagsCount.x);
            m.SetFloat("_ZZZVertexAdditionalQualifiedMask", input.flagsCount.y); m.SetFloat("_ZZZVertexAdditionalCount", input.flagsCount.z); m.SetFloat("_ZZZVertexAdditionalGlobalIntensity", input.positionGlobal.w);
            for (int i = 0; i < 4; i++)
            {
                var light = Scalar.GetRecord(input, i); string prefix = "_ZZZVertexAdditionalLight" + i;
                m.SetVector(prefix + "Position", light.position); m.SetVector(prefix + "AngularVector", light.angularVector); m.SetVector(prefix + "DistanceAngular", light.distanceAngular); m.SetVector(prefix + "Color", light.color);
            }
        }
        static Scalar.Input VariableInput()
        {
            var a = Scalar.DefaultInput(); a.flagsCount = new Vector4(127, 0, 4, 0); a.positionGlobal.w = 1.7f;
            a.light0 = Light(new Vector3(-.4f, -.2f, -1.2f), new Vector3(2.4f, -.7f, .4f), new Vector4(.08f, -1, .5f, .45f), new Vector3(.7f, .18f, .4f));
            a.light1 = Light(new Vector3(.8f, .1f, -.2f), new Vector3(-1.3f, .8f, -.4f), new Vector4(.11f, 0, .6f, .55f), new Vector3(.15f, .85f, .3f));
            a.light2 = Light(new Vector3(0, 1.1f, .6f), Vector3.zero, new Vector4(.045f, -2, 0, .8f), new Vector3(.35f, .21f, .9f));
            a.light3 = Light(new Vector3(-1, .7f, -.5f), new Vector3(.6f, 1.7f, .2f), new Vector4(.04f, -.5f, .3f, .6f), new Vector3(.8f, .4f, .13f)); return a;
        }
        static Scalar.Record Light(Vector3 p, Vector3 q, Vector4 parameters, Vector3 color) => new Scalar.Record { position = V4(p), angularVector = V4(q), distanceAngular = parameters, color = V4(color) };
        static Scalar.Record PoisonRecord() => new Scalar.Record { position = Vector4.one * float.NaN, angularVector = Vector4.one * float.NaN, distanceAngular = Vector4.one * float.NaN, color = Vector4.one * float.NaN };
        static Scalar.Output[] ReferenceVertices(Scalar.Input input, Vector3[] world) => world.Select(p => AtWorld(input, p)).ToArray();
        static Scalar.Output AtWorld(Scalar.Input input, Vector3 p) { input.positionGlobal.x = p.x; input.positionGlobal.y = p.y; input.positionGlobal.z = p.z; return Scalar.Reference(input); }
        static Color InterpolatedSource(Scalar.Output[] vertices, Vector3 w, int debug, float mode)
        {
            if (debug == 2) return C(XYZ(vertices[0].colorActive) * w.x + XYZ(vertices[1].colorActive) * w.y + XYZ(vertices[2].colorActive) * w.z, vertices[0].masks.x * w.x + vertices[1].masks.x * w.y + vertices[2].masks.x * w.z);
            Vector4 masks = vertices[0].masks * w.x + vertices[1].masks * w.y + vertices[2].masks * w.z;
            return new Color(mode, Mathf.Round(masks.y), Mathf.Round(masks.z), masks.w > 0 ? 128 : 0);
        }
        static Result Check(Report report, Fixture f, Triangle t, string name, int debug, Color[] pixels, Func<Vector3, Color> expected, bool exact = false,
            bool provenance = false, bool established = false, Color[] referencePixels = null, Scalar.Input? witnesses = null, bool orderedWitness = false, int invalidVertex = -1)
        {
            var result = new Result { family = f.family, fixture = name, debugMode = debug, perspective = !f.camera.orthographic, transformed = t.transformed, establishedConsumerComparison = established, provenancePropagationOnly = provenance };
            Vector4[] projected = t.world.Select(p => Project(f.camera, p)).ToArray(); Scalar.Output[] noGlobal = null, wrongRows = null, normalized = null;
            if (witnesses.HasValue)
            {
                var a = witnesses.Value; a.positionGlobal.w = 1; noGlobal = ReferenceVertices(a, t.world);
                a = witnesses.Value; Vector4 first = a.light0.color; a.light0.color = a.light1.color; a.light1.color = first; wrongRows = ReferenceVertices(a, t.world);
                a = witnesses.Value; for (int i = 0; i < 4; i++) { var light = Scalar.GetRecord(a, i); light.angularVector = V4(XYZ(light.angularVector).normalized); Scalar.SetRecord(ref a, i, light); } normalized = ReferenceVertices(a, t.world);
            }
            for (int y = 0; y < Size; y += 2) for (int x = 0; x < Size; x += 2)
            {
                int worldY = report.readbackRowsIncreaseWithWorldY ? y : Size - 1 - y;
                Vector3 screen = Barycentric(new Vector2(2f * (x + .5f) / Size - 1, 2f * (worldY + .5f) / Size - 1), projected[0], projected[1], projected[2]);
                bool inside = screen.x > .045f && screen.y > .045f && screen.z > .045f, outside = screen.x < -.045f || screen.y < -.045f || screen.z < -.045f;
                Color actual = pixels[y * Size + x]; if (outside && Covered(actual)) result.coverageMismatches++; if (!inside) continue;
                Vector3 w = new Vector3(screen.x / projected[0].w, screen.y / projected[1].w, screen.z / projected[2].w); w /= w.x + w.y + w.z;
                if (invalidVertex >= 0 && w[invalidVertex] > 0 && 128f * w[invalidVertex] < .5f) result.subHalfInvalidStatePixels++;
                Color wanted = referencePixels == null ? expected(w) : referencePixels[y * Size + x];
                if (result.comparedPixels == 0) { result.firstActual = actual; result.firstExpected = wanted; }
                result.comparedPixels++; if (!Covered(actual) || !Covered(wanted)) result.coverageMismatches++;
                if (!Finite(actual) || !Finite(wanted)) { result.nonFinitePixels++; continue; }
                float maximum = 0, ratio = 0;
                for (int c = 0; c < 4; c++) { float delta = Mathf.Abs(actual[c] - wanted[c]); maximum = Mathf.Max(maximum, delta); ratio = Mathf.Max(ratio, exact ? delta == 0 ? 0 : float.MaxValue : delta / (AbsoluteTolerance + RelativeTolerance * Mathf.Abs(wanted[c]))); }
                result.maximumNormalizedError = Mathf.Max(result.maximumNormalizedError, ratio);
                if (maximum > result.maximumAbsoluteError) { result.maximumAbsoluteError = maximum; result.maximumErrorActual = actual; result.maximumErrorExpected = wanted; }
                if (witnesses.HasValue)
                {
                    if (RgbError(actual, C(XYZ(AtWorld(witnesses.Value, Mix(t.world, w)).colorActive), 127)) > .005f) result.distinguishesPsEvaluation++;
                    if (RgbError(actual, InterpolatedSource(noGlobal, w, 2, 1)) > .005f) result.distinguishesDroppedGlobal++;
                    if (RgbError(actual, InterpolatedSource(wrongRows, w, 2, 1)) > .005f) result.distinguishesRowPairing++;
                    if (RgbError(actual, InterpolatedSource(normalized, w, 2, 1)) > .005f) result.distinguishesNormalizedAngular++;
                }
                if (orderedWitness)
                {
                    if (RgbError(actual, new Color(3, 4, 3, 127)) > .5f) result.distinguishesRecordOrder++;
                    if (RgbError(actual, new Color(0, 0, 3, 127)) > .5f) result.distinguishesPostSumGlobal++;
                }
            }
            result.passed = result.comparedPixels > 100 && result.coverageMismatches == 0 && result.nonFinitePixels == 0 && result.maximumNormalizedError <= 1; report.results.Add(result);
            Require(result.passed, f.family + "/" + name + ": error=" + result.maximumAbsoluteError + " normalized=" + result.maximumNormalizedError + " coverage=" + result.coverageMismatches); return result;
        }
        static Triangle MakeTriangle(Camera camera, bool transformed, List<UnityEngine.Object> owned, int farInvalidVertex = -1)
        {
            Matrix4x4 model = transformed ? Matrix4x4.TRS(new Vector3(.13f, -.21f, .17f), Quaternion.Euler(27, -34, 19), new Vector3(1.37f, .71f, 1.62f)) : Matrix4x4.identity;
            var ndc = new[] { new Vector2(-.82f, -.72f), new Vector2(.84f, -.55f), new Vector2(-.18f, .86f) }; float[] depths = camera.orthographic ? new[] { 3.2f, 3.2f, 3.2f } : new[] { 1.5f, 2.7f, 4.8f };
            if (farInvalidVertex >= 0) depths[farInvalidVertex] = 128;
            var vertices = new Vector3[3]; var world = new Vector3[3];
            for (int i = 0; i < 3; i++) { float scale = camera.orthographic ? camera.orthographicSize : depths[i] * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f); Vector3 desired = new Vector3(ndc[i].x * scale, ndc[i].y * scale, camera.transform.position.z + depths[i]); vertices[i] = model.inverse.MultiplyPoint3x4(desired); world[i] = model.MultiplyPoint3x4(vertices[i]); }
            var mesh = Own(owned, new Mesh { vertices = vertices, normals = Enumerable.Repeat(Vector3.forward, 3).ToArray(), tangents = Enumerable.Repeat(new Vector4(1, 0, 0, 1), 3).ToArray(), colors = Enumerable.Repeat(new Color(64.25f / 255f, .7f, 16f / 255f, .17f), 3).ToArray(), uv = Enumerable.Repeat(new Vector2(.3125f, .6875f), 3).ToArray(), triangles = new[] { 0, 2, 1 } });
            mesh.SetUVs(3, Enumerable.Repeat(new Vector2(.25f, .75f), 3).ToList()); mesh.SetUVs(5, Enumerable.Repeat(new Vector3(8, 7, 6), 3).ToList()); mesh.RecalculateBounds();
            return new Triangle { mesh = mesh, world = world, model = model, transformed = transformed };
        }
        static Mesh Corner()
        {
            var mesh = new Mesh { vertices = new[] { new Vector3(-1, -1, 0), new Vector3(-.5f, -1, 0), new Vector3(-.5f, -.5f, 0), new Vector3(-1, -.5f, 0) }, normals = Enumerable.Repeat(Vector3.forward, 4).ToArray(), tangents = Enumerable.Repeat(new Vector4(1, 0, 0, 1), 4).ToArray(), colors = Enumerable.Repeat(new Color(.25f, .5f, 16f / 255f, .17f), 4).ToArray(), uv = Enumerable.Repeat(new Vector2(.3125f, .6875f), 4).ToArray(), triangles = new[] { 0, 2, 1, 0, 3, 2 } };
            mesh.SetUVs(3, Enumerable.Repeat(new Vector2(.25f, .75f), 4).ToList()); mesh.SetUVs(5, Enumerable.Repeat(new Vector3(.125f, .25f, .5f), 4).ToList()); mesh.RecalculateBounds(); return mesh;
        }
        static void SetFamily(Fixture f, int provided, int qualified) { f.material.SetFloat(f.providedName, provided); f.material.SetFloat(f.qualifiedName, qualified); }
        static void SetDebug(Fixture f, int debug) { f.material.SetFloat("_ZZZVertexAdditionalValueDebug", debug); f.material.SetFloat(f.debugName, 0); }
        static void SetFamilyDebug(Fixture f, int debug) { f.material.SetFloat("_ZZZVertexAdditionalValueDebug", 0); f.material.SetFloat(f.debugName, debug); }
        static Color[] Draw(Fixture f, Triangle t) => Draw(f, t.mesh, t.model);
        static Color[] Draw(Fixture f, Mesh mesh, Matrix4x4 model)
        {
            RenderTexture previous = RenderTexture.active; Matrix4x4 savedView = Shader.GetGlobalMatrix("unity_MatrixV"), savedProjection = Shader.GetGlobalMatrix("glstate_matrix_projection");
            string[] names = { "_WorldSpaceCameraPos", "_MainLightPosition", "_MainLightColor", "unity_LightData" }; var globals = names.Select(Shader.GetGlobalVector).ToArray(); var keywords = Keywords.Select(Shader.IsKeywordEnabled).ToArray();
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = 1 }; var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true); var commands = new CommandBuffer { name = "ZZZ actual VS additional-light Forward fixture" };
            try
            {
                target.Create(); commands.SetRenderTarget(target); commands.SetViewport(new Rect(0, 0, Size, Size)); commands.ClearRenderTarget(true, true, Clear); commands.SetViewProjectionMatrices(f.camera.worldToCameraMatrix, f.camera.projectionMatrix);
                commands.SetGlobalVector("_WorldSpaceCameraPos", V4(f.camera.transform.position, 1)); commands.SetGlobalVector("_MainLightPosition", new Vector4(0, 0, 1, 0)); commands.SetGlobalVector("_MainLightColor", Vector4.one); commands.SetGlobalVector("unity_LightData", new Vector4(0, 0, 1, 0));
                foreach (string keyword in Keywords) commands.DisableShaderKeyword(keyword);
                commands.DrawMesh(mesh, model, f.material, 0, f.pass); Graphics.ExecuteCommandBuffer(commands); RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); readback.Apply(false, false); return readback.GetPixels();
            }
            finally
            {
                Shader.SetGlobalMatrix("unity_MatrixV", savedView); Shader.SetGlobalMatrix("glstate_matrix_projection", savedProjection); for (int i = 0; i < names.Length; i++) Shader.SetGlobalVector(names[i], globals[i]);
                for (int i = 0; i < Keywords.Length; i++) if (keywords[i]) Shader.EnableKeyword(Keywords[i]); else Shader.DisableKeyword(Keywords[i]);
                RenderTexture.active = previous; commands.Release(); target.Release(); UnityEngine.Object.DestroyImmediate(readback); UnityEngine.Object.DestroyImmediate(target);
            }
        }
        static Vector4 Project(Camera camera, Vector3 point)
        {
            Vector4 clip = camera.projectionMatrix * camera.worldToCameraMatrix * V4(point, 1); float x = clip.x / clip.w, y = clip.y / clip.w;
            x = (Mathf.Round((x * .5f + .5f) * Size * 256) / (Size * 256) - .5f) * 2; y = (Mathf.Round((y * .5f + .5f) * Size * 256) / (Size * 256) - .5f) * 2;
            return new Vector4(x, y, clip.z / clip.w, clip.w);
        }
        static Vector3 Barycentric(Vector2 p, Vector4 a, Vector4 b, Vector4 c) { float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); float x = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / d, y = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / d; return new Vector3(x, y, 1 - x - y); }
        static void PinEvidence(Report report)
        {
            foreach (string path in new[] { Root + "ZZZ_URP/Runtime/Shaders/Character/ZZZCharacter.shader", Root + "ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZVertexAdditionalLighting.hlsl", Root + "ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZVertexAdditionalMaterialBindings.hlsl", Root + "Tests~/ZZZ_URP/Editor/Source~/ZZZVertexAdditionalLightingChecks.cs" }) report.evidence.Add(new Evidence { path = path, sha256 = Hash(path) });
        }
        static void VerifyDefaults(Material material)
        {
            foreach (string suffix in new[] { "SourceMode", "ProvidedMask", "QualifiedMask", "Count", "GlobalIntensity", "ValueDebug" })
            {
                string name = "_ZZZVertexAdditional" + suffix; Require(material.HasProperty(name) && material.GetFloat(name) == 0, "New production material default must remain0: " + name);
            }
            for (int light = 0; light < 4; light++) foreach (string row in new[] { "Position", "AngularVector", "DistanceAngular", "Color" })
            {
                string name = "_ZZZVertexAdditionalLight" + light + row; Require(material.HasProperty(name), "Missing source record default property: " + name);
                Vector4 value = material.GetVector(name); for (int c = 0; c < 4; c++) Require(value[c] == 0, "New production record vector default must remain0: " + name);
            }
        }
        static void VerifySavedLegacyMaterials(Report report, Shader shader)
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            foreach (string path in AssetDatabase.FindAssets("t:Material", new[] { "Assets/ZZZPreview/Materials" }).Select(AssetDatabase.GUIDToAssetPath).Where(p => Path.GetFileName(p).StartsWith("MAT_XiaoZhao_", StringComparison.Ordinal)))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(path); Require(material && material.shader == shader, "Saved color material shader differs: " + path);
                foreach (string suffix in new[] { "SourceMode", "ProvidedMask", "QualifiedMask" }) Require(material.GetFloat("_ZZZVertexAdditional" + suffix) == 0, "Saved material must retain legacy source/default qualification0: " + path);
                report.evidence.Add(new Evidence { path = path, sha256 = Hash(Path.Combine(project, path)) }); report.savedLegacyMaterials++;
            }
            Require(report.savedLegacyMaterials == 7, "Expected exactly seven saved XiaoZhao color materials.");
        }
        static Vector3 Mix(Vector3[] values, Vector3 w) => values[0] * w.x + values[1] * w.y + values[2] * w.z;
        static Vector3 XYZ(Vector4 value) => new Vector3(value.x, value.y, value.z);
        static Vector4 V4(Vector3 value, float w = 0) => new Vector4(value.x, value.y, value.z, w);
        static Color C(Vector3 value, float a) => new Color(value.x, value.y, value.z, a);
        static float RgbError(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
        static bool Covered(Color value) => value.r > -4096;
        static bool Finite(Color value) { for (int i = 0; i < 4; i++) if (float.IsNaN(value[i]) || float.IsInfinity(value[i])) return false; return true; }
        static float Previous(float value) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) + (value > 0 ? -1 : 1));
        static float Following(float value) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) + (value >= 0 ? 1 : -1));
        static string FloatName(float value) => "0x" + unchecked((uint)BitConverter.SingleToInt32Bits(value)).ToString("x8");
        static T Own<T>(List<UnityEngine.Object> owned, T value) where T : UnityEngine.Object { value.hideFlags = HideFlags.HideAndDontSave; owned.Add(value); return value; }
        static string Hash(string path) { using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
#endif
