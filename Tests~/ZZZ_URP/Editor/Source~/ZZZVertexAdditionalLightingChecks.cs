#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZZZPreview
{
    // Independent branch planner and scalar DXBC instruction reference. Fixed
    // binary constants below do not use Reference() as their expected result.
    public static class ZZZVertexAdditionalLightingChecks
    {
        const string ComputeAsset = "Assets/ZZZPreview/Validation/ZZZVertexAdditionalLightingChecks.compute";
        const string IncludeAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZVertexAdditionalLighting.hlsl";
        const string IncludeDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZVertexAdditionalLighting.hlsl";
        const string NativeRoot = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/";
        const string ReportPath = "D:/ZZZ_unpack/work/material-validation/vertex-additional-gpu-report.json";
        const string StandardStem = "miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass02_CharacterToonDeferred_vertex_DX11VertexSM50_";
        const string FaceStem = "miHoYo_Character_NapAvatarStandardFace__8174284373312262851__sub00_pass02_FaceToonDeferred_vertex_DX11VertexSM50_";
        const string EyeStem = "miHoYo_Character_NapAvatarStandardEye__7755011506878469506__sub00_pass00_CharacterOpaqueEye_vertex_DX11VertexSM50_";
        const int Count = 8192, Seed = 0xA66111;
        const float AbsoluteTolerance = .00003f, RelativeTolerance = .00003f;
        static readonly float Tiny = BitConverter.Int32BitsToSingle(0x00800000);

        [StructLayout(LayoutKind.Sequential)] internal struct Record
        {
            public Vector4 position, angularVector, distanceAngular, color;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Input
        {
            public Vector4 flagsCount, positionGlobal; // provided,qualified,float count,padding; P.xyz,global
            public Record light0, light1, light2, light3;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Output
        {
            public Vector4 colorActive, weights, masks, state;
            public Vector4 intoColorActive, intoWeights, intoMasks, intoState;
        }
        sealed class Case
        {
            public string name, category; public Input input; public bool fixedConstant;
            public Vector3 constantColor; public Vector4 constantWeights;
        }
        [Serializable] sealed class Error
        {
            public string name, maximumErrorCase, firstMismatchCase;
            public int scalarCount, exactMismatches, nonFinite, maximumErrorSample;
            public double maximumAbsoluteError, maximumNormalizedError;
            public float firstMismatchActual, firstMismatchExpected;
            public bool passed;
        }
        [Serializable] sealed class Coverage
        {
            public int countBoundaries, signedCountBoundaries, conditionalMasks, qualificationMasks;
            public int strictModes, cutoffBoundaries, angularRaw, activeNonfinite, inactiveNonfinite;
            public int nativeTiny, selectedOverflow, unusedOverflow, zeroGlobalNoSkip, negativeHdr, orderedRows;
            public int fixedConstants, evaluated, missing, invalid, off, qualifiedZero, qualifiedFull, random;
        }
        [Serializable] sealed class Evidence { public string program, dxbcSha256, parameterMapSha256; public int globalIntensityByteOffset; }
        [Serializable] sealed class Witness
        {
            public string name; public Vector4 actualColorActive, expectedColorActive, actualWeights, expectedWeights;
            public bool exact;
        }
        [Serializable] sealed class Report
        {
            public string status = "running", createdAtUtc, unityVersion, graphicsApi, failure, productionIncludeSha256, computeFixtureSha256, scalarReferenceSha256;
            public int sampleCount, randomSeed = Seed, rendererFeatures = 0, qualifiedNativeMask = 0;
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance;
            public string scope = "Installed Standard VS60/65/69, Face VS60 and Eye VS0 pure supplied-record additional RGB and four scalar weights. The actual production include executes through both return and out entry points. Independent CPU conditional contract and source instruction arithmetic are checked over 8192 inputs; fixed binary sentinels independently check three modes, row order, raw angular vector, native tiny, signed/HDR values and global-before-RGB accumulation. No native count/record/global producer, vertex transport, capture parity or Renderer Feature is qualified.";
            public string availability = "Groups count1,position2,global4,records8/16/32/64. Count missing precedes interpretation; finite min(count,4) then signed truncation; supported count<=0 requires only1. Active n requires (1<<(n+3))-1. Missing precedes domain; qualified provenance is independently supplied and never auto-promoted. Any invalid path leaves all derived color/weights/activeCount zero.";
            public string domain = "Reconstruction diagnostic domain rejects nonfinite count or count<-2147483648, active consumed nonfinite fields, delta/distance/direction overflow, nonfinite selected distance argument, angular MAD linear, weight or ordered RGB. Hard-mode overflowing u is allowed if its selected step is finite; noninverse unused u*u is not checked. Inactive records and row0/1/3 W padding are unused. Tiny is exactly IEEE 0x00800000, not an artistic epsilon. Global0 and color0 do not skip active inputs.";
            public string precision = "RGB/weights use abs 3e-5 + rel 3e-5*abs(reference), chosen for scalar sqrt versus native rsqrt/DP3/MAD variation over finite controlled inputs. Count/masks/state/empty initialization, public-versus-out equality and binary fixed sentinels are exact. Scalar MAD uses one double product-plus-add rounded to float; no production arithmetic is called by the oracle. Random distance/angular values stay away from singular and extreme overflow domains, which are covered separately by fixed diagnostic inputs.";
            public Coverage coverage = new Coverage(); public List<Evidence> sources = new List<Evidence>();
            public List<Error> errors = new List<Error>(); public List<Witness> fixedWitnesses = new List<Witness>();
        }
        #pragma warning disable 0649
        [Serializable] sealed class NativeMap { public int BlobIndex; public string dxbcSha256; public Parameters subProgramParameters; }
        [Serializable] sealed class Parameters { public ConstantBuffer[] constantBuffers; }
        [Serializable] sealed class ConstantBuffer { public string name; public int byteSize; public Binding[] vectors; }
        [Serializable] sealed class Binding { public string name; public int byteOffset, arraySize; }
        #pragma warning restore 0649

        [MenuItem("HoShader/ZZZ/Validate Vertex Additional Lighting on GPU")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion, graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            try
            {
                report.productionIncludeSha256 = Hash(IncludeDisk);
                report.scalarReferenceSha256 = Hash("D:/Unity_Fork/HoShader/Tests~/ZZZ_URP/Editor/Source~/ZZZVertexAdditionalLightingChecks.cs");
                Require(SystemInfo.supportsComputeShaders, "Compute shaders unavailable.");
                Verify(report, StandardStem + "00060", 60, "01bab6897692d5ba4b63b29dd7ebd74d66ba50d673d68036ab68195f5e4841a3", "14f5907e7ef0f9d26f06060d328fae70cf420d35e8ef8914f6cf5f29532eae95", 3188);
                Verify(report, StandardStem + "00065", 65, "01bab6897692d5ba4b63b29dd7ebd74d66ba50d673d68036ab68195f5e4841a3", "c435eb949c64ff78c58c7054a4d6dabb59713e8beb4d281c467cf208c036264d", 3188);
                Verify(report, StandardStem + "00069", 69, "01bab6897692d5ba4b63b29dd7ebd74d66ba50d673d68036ab68195f5e4841a3", "6168fec8e0d10c0693e990eef12b6f51c6b812462a287ff62171006ce70a3a90", 3188);
                Verify(report, FaceStem + "00060", 60, "b5d50f9126c5ff5ac79f0a47f9eb357cdd60655c373a8950400bff761b23f0dc", "849eecde53fbbea1cfb5e2a6ec0d53a120ccb64af5fc491c7209d13012953244", 3188);
                Verify(report, EyeStem + "00000", 0, "8ee10b98fb593715d31656b69d36f9f20ce145563d4c5de39ee87a83c08135b3", "0bdba509799c67c92782531f5dd62d96aed322289d506b248d9c5a7b10db0a30", 3172);
                string fixture = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ComputeAsset);
                Require(File.ReadAllText(fixture).Contains("#include \"" + IncludeAsset + "\""), "Compute must include actual production HLSL.");
                report.computeFixtureSha256 = Hash(fixture);
                AssetDatabase.ImportAsset(IncludeAsset, ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(ComputeAsset, ImportAssetOptions.ForceSynchronousImport);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputeAsset);
                Require(compute, "Vertex additional compute fixture missing.");
                Require(Marshal.SizeOf<Record>() == 64 && Marshal.SizeOf<Input>() == 288 && Marshal.SizeOf<Output>() == 128, "Vertex additional structured-buffer stride mismatch.");
                var cases = Samples(); report.sampleCount = cases.Count; var actual = new Output[cases.Count];
                using (var source = new ComputeBuffer(cases.Count, 288))
                using (var target = new ComputeBuffer(cases.Count, 128))
                {
                    int kernel = compute.FindKernel("ValidateVertexAdditionalLighting"); source.SetData(cases.Select(c => c.input).ToArray());
                    compute.SetInt("_VertexAdditionalCount", cases.Count); compute.SetBuffer(kernel, "_VertexAdditionalInputs", source); compute.SetBuffer(kernel, "_VertexAdditionalOutputs", target);
                    compute.Dispatch(kernel, (cases.Count + 63) / 64, 1, 1); target.GetData(actual);
                }
                var errors = new[] { New("Conditional active count / required / missing / qualification / diagnostic state"),
                    New("Independent scalar per-record weights"), New("Independent source ordered RGB"),
                    New("Return entry equals out entry"), New("Independent fixed binary constants"), New("Empty derived initialization on missing or invalid") };
                for (int index = 0; index < cases.Count; index++)
                {
                    Case item = cases[index]; Output expected = Reference(item.input); Measure(report.coverage, item, expected);
                    Compare(item, actual[index], expected, index, errors, report);
                }
                foreach (var error in errors) { error.passed = error.exactMismatches == 0 && error.nonFinite == 0 && error.maximumNormalizedError <= 1; report.errors.Add(error); }
                Require(report.sampleCount == Count && report.coverage.evaluated > 5000 && report.coverage.off > 0 && report.coverage.missing > 0 && report.coverage.invalid > 0
                    && report.coverage.nativeTiny >= 5 && report.coverage.fixedConstants >= 15 && report.coverage.unusedOverflow >= 4 && report.coverage.selectedOverflow >= 4
                    && report.coverage.qualifiedZero > 0 && report.coverage.qualifiedFull > 0, "Vertex additional coverage incomplete.");
                Require(errors.All(e => e.passed), "Vertex additional differs from independent scalar/contract/fixed constants.");
                report.status = "passed-vertex-additional-lighting-gpu-numeric-validation";
            }
            catch (Exception exception) { report.status = "failed"; report.failure = exception.ToString(); throw; }
            finally { Directory.CreateDirectory(Path.GetDirectoryName(ReportPath)); File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true)); }
            Debug.Log("ZZZ_VERTEX_ADDITIONAL_GPU " + report.status + " samples=" + report.sampleCount);
        }

        static List<Case> Samples()
        {
            var cases = new List<Case>(Count); var random = new System.Random(Seed);
            Action<string, string, Input> add = (name, category, input) => cases.Add(new Case { name = name, category = category, input = input });
            foreach (float count in new[] { -100f, -3.75f, -1f, -.5f, NegativeZero(), 0f, Previous(1), 1f, Following(1), Previous(2), 2f, Following(2), Previous(3), 3f, Following(3), Previous(4), 4f, Following(4), 4.75f, float.MaxValue, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            { var a = DefaultInput(); a.flagsCount.z = count; add("count-" + FloatName(count), "count", a); }
            foreach (float count in new[] { Previous(-2147483648f), -2147483648f, Following(-2147483648f) })
            { var a = DefaultInput(); a.flagsCount.z = count; add("signed-count-" + FloatName(count), "signedCount", a); }
            for (int count = 0; count <= 4; count++)
            for (int provided = 0; provided < 128; provided++)
            foreach (int qualified in new[] { 0, 127, 85 })
            {
                var a = DefaultInput(); a.flagsCount = new Vector4(provided, qualified, count + (count == 0 ? .75f : .25f), 0);
                if (provided == 0) { a.flagsCount.z = float.NaN; a.positionGlobal = Poison4(); }
                add("mask-n" + count + "-p" + provided + "-q" + qualified, "masks", a);
            }
            for (int count = 0; count <= 4; count++)
            foreach (int qualified in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 127, 255 })
            { var a = DefaultInput(); a.flagsCount = new Vector4(127, qualified, count, 0); add("qualification-n" + count + "-q" + qualified, "qualification", a); }
            foreach (float mode in new[] { Previous(-1.5f), -1.5f, Following(-1.5f), Previous(-.5f), -.5f, Following(-.5f) })
            foreach (float u in new[] { -.5f, 0f, Previous(1), 1f, Following(1), 1.5f })
            {
                var a = DefaultInput(); a.light0.distanceAngular.x = u; a.light0.distanceAngular.y = mode;
                add("strict-mode-" + FloatName(mode) + "-u" + FloatName(u), "modes", a);
            }
            foreach (float dot in new[] { -3f, -.5f, 0f, Previous(.5f), .5f, Following(.5f), 1f, 2f, 4f })
            foreach (float scale in new[] { -2f, 0f, .5f, 1f })
            foreach (float bias in new[] { -.25f, 0f, .5f, 1f, 2f })
            {
                var a = DefaultInput(); a.light0.angularVector = new Vector4(dot, 3f, -7f, float.PositiveInfinity);
                a.light0.distanceAngular.z = scale; a.light0.distanceAngular.w = bias; add("angular-" + dot + "-" + scale + "-" + bias, "angular", a);
            }
            for (int count = 0; count < 4; count++)
            {
                var a = DefaultInput(); a.flagsCount.z = count; a.positionGlobal = count == 0 ? Poison4() : a.positionGlobal;
                for (int light = count; light < 4; light++) SetRecord(ref a, light, PoisonRecord());
                add("inactive-poison-n" + count, "inactive", a);
            }
            for (int light = 0; light < 4; light++)
            foreach (float poison in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                var a = DefaultInput(); a.flagsCount.z = 4; Record record = GetRecord(a, light);
                record.position.w = record.angularVector.w = record.color.w = poison; SetRecord(ref a, light, record);
                add("unused-padding-" + light + "-" + FloatName(poison), "inactive", a);
                for (int field = 0; field < 13; field++)
                {
                    var b = DefaultInput(); b.flagsCount.z = 4; record = GetRecord(b, light);
                    if (field < 3) record.position[field] = poison;
                    else if (field < 6) record.angularVector[field - 3] = poison;
                    else if (field < 10) record.distanceAngular[field - 6] = poison;
                    else record.color[field - 10] = poison;
                    SetRecord(ref b, light, record); add("active-poison-L" + light + "-field" + field + "-" + FloatName(poison), "activeNan", b);
                }
            }
            foreach (float poison in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            for (int field = 0; field < 4; field++)
            { var a = DefaultInput(); a.positionGlobal[field] = poison; add("world-global-poison-" + field + "-" + FloatName(poison), "activeNan", a); }
            for (int count = 0; count <= 4; count++)
            {
                var a = DefaultInput(); a.flagsCount.z = count; a.positionGlobal.w = 0;
                add("global0-valid-n" + count, "zeroGlobal", a);
                for (int light = 0; light < count; light++)
                {
                    var missing = a; missing.flagsCount.x = 127 ^ (8 << light); add("global0-missing-L" + light + "-n" + count, "zeroGlobal", missing);
                    var invalid = a; Record record = GetRecord(invalid, light); record.color.x = float.NaN; SetRecord(ref invalid, light, record);
                    add("global0-invalid-L" + light + "-n" + count, "zeroGlobal", invalid);
                }
            }
            var sourceMissing = DefaultInput(); sourceMissing.flagsCount.x = 0; sourceMissing.flagsCount.z = 0; sourceMissing.positionGlobal = Poison4();
            add("unprovided-default-count0-not-promoted", "masks", sourceMissing);
            sourceMissing.flagsCount.x = 1; sourceMissing.flagsCount.z = float.NaN; add("provided-countNaN-before-missing-world", "activeNan", sourceMissing);
            sourceMissing.flagsCount.z = 2; sourceMissing.light0 = PoisonRecord(); add("required-missing-before-active-NaN", "masks", sourceMissing);
            AddExtremeCases(cases);
            AddConstants(cases);
            while (cases.Count < Count)
            {
                var a = RandomInput(random); add("random-" + cases.Count, "random", a);
            }
            Require(cases.Count == Count, "Too many deterministic vertex additional cases.");
            return cases;
        }

        static void AddExtremeCases(List<Case> cases)
        {
            Action<string, string, Input> add = (name, category, input) => cases.Add(new Case { name = name, category = category, input = input });
            foreach (float mode in new[] { -2f, -1.5f, -.5f })
            foreach (float scale in new[] { 1e20f, -1e20f })
            { var a = DefaultInput(); a.light0.distanceAngular.x = scale; a.light0.distanceAngular.y = mode; add("unused-u-square-overflow-" + mode + "-" + scale, "unusedOverflow", a); }
            foreach (float scale in new[] { float.MaxValue, -float.MaxValue })
            {
                var a = DefaultInput(); a.light0.position.x = 2; a.light0.distanceAngular.x = scale; a.light0.distanceAngular.y = -2;
                add("hard-selected-step-of-infinite-u-" + scale, "unusedOverflow", a);
            }
            foreach (float scale in new[] { 1e20f, -1e20f, float.MaxValue })
            { var a = DefaultInput(); a.light0.distanceAngular.x = scale; a.light0.distanceAngular.y = 0; add("selected-inverse-argument-overflow-" + scale, "overflow", a); }
            var bad = DefaultInput(); bad.positionGlobal.x = -float.MaxValue; bad.light0.position.x = float.MaxValue; add("delta-overflow", "overflow", bad);
            bad = DefaultInput(); bad.light0.position.x = 1e20f; add("distance-dot-overflow", "overflow", bad);
            bad = DefaultInput(); bad.light0.angularVector.x = float.MaxValue; bad.light0.distanceAngular.z = 2; add("selected-angular-linear-overflow", "overflow", bad);
            bad = DefaultInput(); bad.light0.position = new Vector4(1, 1, 1, 0); bad.light0.angularVector = Vector4.one * float.MaxValue; bad.light0.distanceAngular.z = 0; add("projection-overflow-times-zero", "overflow", bad);
            bad = DefaultInput(); bad.light0.position = Vector4.zero; bad.light0.distanceAngular = new Vector4(0, 0, 0, 1); bad.positionGlobal.w = 4; bad.light0.color = Vector4.zero; add("weight-overflow-color0-does-not-skip", "overflow", bad);
            bad = DefaultInput(); bad.light0.position = Vector4.zero; bad.light0.distanceAngular = new Vector4(0, 0, 0, 1); bad.light0.color = Vector4.one * 8; add("ordered-color-overflow", "overflow", bad);
            for (int light = 0; light < 4; light++)
            {
                bad = DefaultInput(); bad.flagsCount.z = 4; Record record = GetRecord(bad, light); record.position.x = 1e20f; SetRecord(ref bad, light, record); add("late-invalid-empty-initialization-L" + light, "overflow", bad);
            }
            foreach (float delta in new[] { 0f, (float)Math.Pow(2, -70), (float)Math.Pow(2, -63), (float)Math.Pow(2, -62), (float)Math.Pow(2, -60) })
            {
                var a = DefaultInput(); a.light0.position = new Vector4(delta, 0, 0, 0); a.light0.distanceAngular = new Vector4(0, 0, 0, 1); a.positionGlobal.w = Tiny;
                add("native-tiny-clamp-delta-" + FloatName(delta), "tiny", a);
            }
            foreach (float global in new[] { -8f, -.125f, 0f, 2f, 16f })
            {
                var a = DefaultInput(); a.flagsCount.z = 4; a.positionGlobal.w = global;
                a.light0.color = new Vector4(-3, .5f, 8, float.NaN); a.light1.color = new Vector4(4, -7, 16, 0);
                a.light2.color = new Vector4(-2, 11, -5, 0); a.light3.color = new Vector4(8, -3, .25f, 0); add("negative-HDR-global-" + global, "hdr", a);
            }
        }

        static void AddConstants(List<Case> cases)
        {
            Action<string, Input, Vector3, Vector4> fixedCase = (name, input, color, weights) => cases.Add(new Case { name = name, category = "fixed", input = input, fixedConstant = true, constantColor = color, constantWeights = weights });
            foreach (float mode in new[] { -2f, -1.5f, -.5f, 0f })
            {
                var a = DefaultInput(); a.positionGlobal.w = 2; a.light0.distanceAngular = new Vector4(.5f, mode, 0, 1); a.light0.color = new Vector4(1, 2, 3, 0);
                float weight = mode < -1.5f ? 2 : mode <= -.5f ? .5f : 1.125f;
                fixedCase("constant-three-mode-" + mode, a, new Vector3(weight, 2 * weight, 3 * weight), new Vector4(weight, 0, 0, 0));
            }
            var inverse = DefaultInput(); inverse.positionGlobal.w = 2; inverse.light0.position.x = 2; inverse.light0.distanceAngular = new Vector4(.125f, 0, 0, 1); inverse.light0.color = new Vector4(1, 2, 3, 0);
            fixedCase("constant-inverse-distance-s4-uHalf", inverse, new Vector3(.28125f, .5625f, .84375f), new Vector4(.28125f, 0, 0, 0));
            var angular = DefaultInput(); angular.positionGlobal.w = 2; angular.light0.distanceAngular = new Vector4(.5f, -1, 0, .5f); angular.light0.color = new Vector4(1, 2, 3, 0);
            fixedCase("constant-angular-bias-squared", angular, new Vector3(.125f, .25f, .375f), new Vector4(.125f, 0, 0, 0));
            angular.light0.angularVector = new Vector4(2, 5, -7, float.PositiveInfinity); angular.light0.distanceAngular.z = .25f; angular.light0.distanceAngular.w = 0;
            fixedCase("constant-raw-nonunit-angular-vector", angular, new Vector3(.125f, .25f, .375f), new Vector4(.125f, 0, 0, 0));
            var tiny = DefaultInput(); tiny.light0.position = Vector4.zero; tiny.positionGlobal.w = Tiny; tiny.light0.distanceAngular = new Vector4(0, 0, 0, 1); tiny.light0.color = new Vector4(1, 2, 3, float.NaN);
            fixedCase("constant-native-tiny-zero-distance", tiny, new Vector3(1, 2, 3), new Vector4(1, 0, 0, 0));
            for (int count = 1; count <= 4; count++)
            {
                var a = DefaultInput(); a.flagsCount.z = count; Vector3 sum = Vector3.zero; Vector4 weights = Vector4.zero;
                for (int light = 0; light < 4; light++)
                {
                    Record record = GetRecord(a, light); record.position = new Vector4(light + 1, 0, 0, float.NaN);
                    record.angularVector = new Vector4(0, 0, 0, float.NegativeInfinity); record.distanceAngular = new Vector4(0, -2, 0, 1);
                    record.color = new Vector4(1 << light, 1 << (light + 4), 1 << (light + 8), float.PositiveInfinity); SetRecord(ref a, light, record);
                    if (light < count) { sum += XYZ(record.color); weights[light] = 1; }
                }
                fixedCase("constant-distinct-row-prefix-" + count, a, sum, weights);
            }
            var ordered = DefaultInput(); ordered.flagsCount.z = 4; ordered.positionGlobal.w = 3;
            for (int light = 0; light < 4; light++) { Record record = GetRecord(ordered, light); record.distanceAngular = new Vector4(0, -2, 0, 1); SetRecord(ref ordered, light, record); }
            ordered.light0.color = new Vector4(16777216, 0, -16777216, 0); ordered.light1.color = new Vector4(1, 16777216, 1, 0);
            ordered.light2.color = new Vector4(-16777216, 1, 16777216, 0); ordered.light3.color = new Vector4(0, -16777216, 0, 0);
            // Each channel: source scalar weight3 is applied first, then the
            // ordered 2^24 cancellation leaves4. Post-sum scaling gives0;
            // reordering the small term after cancellation gives3.
            fixedCase("constant-global-before-RGB-ordered-MUL-MAD", ordered, Vector3.one * 4, Vector4.one * 3);
            ordered.positionGlobal.w = -3; fixedCase("constant-negative-global-unclamped-HDR", ordered, Vector3.one * -4, Vector4.one * -3);
            ordered.positionGlobal.w = 0; fixedCase("constant-global0-retains-four-active-records", ordered, Vector3.zero, Vector4.zero);
            var off = DefaultInput(); off.flagsCount = new Vector4(1, 0, .99999994f, 0); off.positionGlobal = Poison4(); off.light0 = off.light1 = off.light2 = off.light3 = PoisonRecord();
            fixedCase("constant-truncated-off-uses-count-only", off, Vector3.zero, Vector4.zero);
        }

        internal static Input DefaultInput()
        {
            Record record = new Record { position = new Vector4(1, 0, 0, 0), angularVector = Vector4.zero, distanceAngular = new Vector4(.5f, -1, 0, 1), color = new Vector4(.5f, 1, 2, 0) };
            return new Input { flagsCount = new Vector4(127, 0, 1, 0), positionGlobal = new Vector4(0, 0, 0, 1), light0 = record, light1 = record, light2 = record, light3 = record };
        }
        static Input RandomInput(System.Random random)
        {
            var a = DefaultInput(); a.flagsCount.z = random.Next(1, 5) + Next(random, 0, .9f); a.flagsCount.y = random.Next(5) == 0 ? 127 : 0;
            a.positionGlobal = new Vector4(Next(random, -2, 2), Next(random, -2, 2), Next(random, -2, 2), Next(random, -3, 4));
            for (int light = 0; light < 4; light++)
            {
                var record = new Record { position = a.positionGlobal + new Vector4(Next(random, .5f, 3), Next(random, -.8f, .8f), Next(random, -.8f, .8f), 0),
                    angularVector = new Vector4(Next(random, -3, 3), Next(random, -3, 3), Next(random, -3, 3), float.NaN),
                    distanceAngular = new Vector4(Next(random, -.3f, .4f), new[] { -2f, -1f, 0f }[random.Next(3)], Next(random, -.5f, .5f), Next(random, -.25f, 1.25f)),
                    color = new Vector4(Next(random, -4, 8), Next(random, -4, 8), Next(random, -4, 8), float.PositiveInfinity) };
                SetRecord(ref a, light, record);
            }
            return a;
        }

        // Planning is independent of the HLSL's incremental OR / early checks.
        internal static Output Reference(Input input)
        {
            uint supplied = (uint)input.flagsCount.x, qualified = (uint)input.flagsCount.y, required = 1;
            int active = 0; uint invalid = 0, evaluated = 0; Vector3 color = Vector3.zero; Vector4 weights = Vector4.zero;
            uint missing = required & ~supplied, unqualified = required & ~(supplied & qualified);
            if (missing == 0)
            {
                float count = input.flagsCount.z;
                if (!Finite(count) || (double)count < -2147483648.0) invalid = 128;
                else
                {
                    int decoded = (int)Math.Truncate(Math.Min((double)count, 4.0));
                    int selected = Math.Max(0, decoded);
                    required = (1u << (selected == 0 ? 1 : selected + 3)) - 1;
                    missing = required & ~supplied; unqualified = required & ~(supplied & qualified);
                    if (missing == 0)
                    {
                        if (selected == 0) evaluated = 1;
                        else
                        {
                            bool valid = Finite4(input.positionGlobal);
                            var temporaryWeights = Vector4.zero; var temporaryColor = Vector3.zero;
                            for (int index = 0; index < selected; index++)
                            {
                                Record record = GetRecord(input, index); float weight;
                                if (!Finite3(record.position) || !Finite3(record.angularVector) || !Finite4(record.distanceAngular) || !Finite3(record.color)
                                    || !InstructionWeight(input, record, out weight)) { valid = false; break; }
                                temporaryWeights[index] = weight;
                                for (int channel = 0; channel < 3; channel++) temporaryColor[channel] = index == 0 ? record.color[channel] * weight : Mad(record.color[channel], weight, temporaryColor[channel]);
                                if (!Finite3(temporaryColor)) { valid = false; break; }
                            }
                            if (!valid) invalid = 128;
                            else { active = selected; evaluated = 1; weights = temporaryWeights; color = temporaryColor; }
                        }
                    }
                }
            }
            Vector4 ca = new Vector4(color.x, color.y, color.z, active), masks = new Vector4(required, missing, unqualified, invalid), state = new Vector4(evaluated, 0, 0, 0);
            return new Output { colorActive = ca, weights = weights, masks = masks, state = state, intoColorActive = ca, intoWeights = weights, intoMasks = masks, intoState = state };
        }
        static bool InstructionWeight(Input a, Record record, out float weight)
        {
            weight = 0;
            Vector3 delta = XYZ(record.position) - XYZ(a.positionGlobal);
            float squared = Dot(delta, delta); if (!Finite3(delta) || !Finite(squared)) return false;
            float distance = Math.Max(Tiny, squared), inverse = 1f / (float)Math.Sqrt(distance);
            Vector3 direction = delta * inverse; if (!Finite3(direction)) return false;
            float u = distance * record.distanceAngular.x;
            bool inverseMode = record.distanceAngular.y > -.5f, hardMode = record.distanceAngular.y < -1.5f;
            float argument = inverseMode ? u * u : u;
            if (hardMode) argument = argument >= 1 ? 1 : 0;
            if (!Finite(argument)) return false;
            float radial = Saturate(1 - argument); radial = radial * radial;
            radial = radial * (inverseMode ? 1f / distance : 1f);
            float linear = Mad(Dot(XYZ(record.angularVector), direction), record.distanceAngular.z, record.distanceAngular.w);
            if (!Finite(linear)) return false;
            float angular = Saturate(linear); angular = angular * angular;
            float result = radial * angular; result = result * a.positionGlobal.w;
            if (!Finite(radial) || !Finite(result)) return false;
            weight = result; return true;
        }

        static void Compare(Case item, Output actual, Output expected, int index, Error[] errors, Report report)
        {
            for (int c = 0; c < 4; c++) { Add(errors[0], actual.masks[c], expected.masks[c], item, index, true); Add(errors[0], actual.state[c], expected.state[c], item, index, true); }
            Add(errors[0], actual.colorActive.w, expected.colorActive.w, item, index, true);
            for (int c = 0; c < 4; c++) Add(errors[1], actual.weights[c], expected.weights[c], item, index, false);
            for (int c = 0; c < 3; c++) Add(errors[2], actual.colorActive[c], expected.colorActive[c], item, index, false);
            Vector4[] direct = { actual.colorActive, actual.weights, actual.masks, actual.state }, into = { actual.intoColorActive, actual.intoWeights, actual.intoMasks, actual.intoState };
            for (int group = 0; group < direct.Length; group++) for (int c = 0; c < 4; c++) Add(errors[3], into[group][c], direct[group][c], item, index, true);
            if (item.fixedConstant)
            {
                for (int c = 0; c < 3; c++) { Add(errors[4], actual.colorActive[c], item.constantColor[c], item, index, true); Add(errors[4], expected.colorActive[c], item.constantColor[c], item, index, true); }
                for (int c = 0; c < 4; c++) { Add(errors[4], actual.weights[c], item.constantWeights[c], item, index, true); Add(errors[4], expected.weights[c], item.constantWeights[c], item, index, true); }
                report.fixedWitnesses.Add(new Witness { name = item.name, actualColorActive = actual.colorActive, expectedColorActive = new Vector4(item.constantColor.x, item.constantColor.y, item.constantColor.z, expected.colorActive.w), actualWeights = actual.weights, expectedWeights = item.constantWeights, exact = true });
            }
            if (expected.state.x == 0)
            {
                for (int c = 0; c < 4; c++) { Add(errors[5], actual.colorActive[c], 0, item, index, true); Add(errors[5], actual.weights[c], 0, item, index, true); }
            }
        }
        static void Measure(Coverage coverage, Case item, Output expected)
        {
            switch (item.category)
            {
                case "count": coverage.countBoundaries++; break; case "signedCount": coverage.signedCountBoundaries++; break;
                case "masks": coverage.conditionalMasks++; break; case "qualification": coverage.qualificationMasks++; break;
                case "modes": coverage.strictModes++; coverage.cutoffBoundaries++; break; case "angular": coverage.angularRaw++; break;
                case "activeNan": coverage.activeNonfinite++; break; case "inactive": coverage.inactiveNonfinite++; break;
                case "tiny": coverage.nativeTiny++; break; case "overflow": coverage.selectedOverflow++; break;
                case "unusedOverflow": coverage.unusedOverflow++; break; case "zeroGlobal": coverage.zeroGlobalNoSkip++; break;
                case "hdr": coverage.negativeHdr++; break; case "fixed": coverage.fixedConstants++; coverage.orderedRows++; break; case "random": coverage.random++; break;
            }
            if (expected.state.x == 1) { coverage.evaluated++; if (expected.colorActive.w == 0) coverage.off++; }
            if (expected.masks.y != 0) coverage.missing++; if (expected.masks.w != 0) coverage.invalid++;
            if (item.input.flagsCount.y == 0) coverage.qualifiedZero++; if (item.input.flagsCount.y == 127) coverage.qualifiedFull++;
        }
        static void Add(Error error, float actual, float expected, Case item, int index, bool exact)
        {
            error.scalarCount++;
            if (!Finite(actual) || !Finite(expected)) { error.nonFinite++; if (error.firstMismatchCase == null) error.firstMismatchCase = item.name; return; }
            double difference = Math.Abs((double)actual - expected), limit = exact ? 1 : AbsoluteTolerance + RelativeTolerance * Math.Abs((double)expected);
            double normalized = exact ? (difference == 0 ? 0 : 2) : difference / limit;
            if (exact && actual != expected) error.exactMismatches++;
            if (difference > error.maximumAbsoluteError) { error.maximumAbsoluteError = difference; error.maximumErrorSample = index; error.maximumErrorCase = item.name; }
            error.maximumNormalizedError = Math.Max(error.maximumNormalizedError, normalized);
            if (normalized > 1 && error.firstMismatchCase == null) { error.firstMismatchCase = item.name; error.firstMismatchActual = actual; error.firstMismatchExpected = expected; }
        }
        static void Verify(Report report, string stem, int blob, string dxbcHash, string parametersHash, int globalOffset)
        {
            string parameters = NativeRoot + stem + ".parameters.json"; var map = JsonUtility.FromJson<NativeMap>(File.ReadAllText(parameters));
            Require(map.BlobIndex == blob && map.dxbcSha256 == dxbcHash && Hash(NativeRoot + stem + ".dxbc") == dxbcHash && Hash(parameters) == parametersHash, "Pinned vertex source changed: " + stem);
            ConstantBuffer nap = map.subProgramParameters.constantBuffers.Single(b => b.name == "UnityNapCB");
            Binding[] bindings = map.subProgramParameters.constantBuffers.SelectMany(b => b.vectors).ToArray();
            Require(nap.byteSize == 656 && nap.vectors.Any(b => b.name == "_PackedParams1" && b.byteOffset == 32)
                && nap.vectors.Any(b => b.name == "_AmbientLights" && b.byteOffset == 144 && b.arraySize == 16)
                && bindings.Any(b => b.name == "_GlobalAdditionalLightIntensity" && b.byteOffset == globalOffset), "Pinned vertex additional ABI differs.");
            report.sources.Add(new Evidence { program = stem, dxbcSha256 = dxbcHash, parameterMapSha256 = parametersHash, globalIntensityByteOffset = globalOffset });
        }
        internal static Record GetRecord(Input a, int index) => index == 0 ? a.light0 : index == 1 ? a.light1 : index == 2 ? a.light2 : a.light3;
        internal static void SetRecord(ref Input a, int index, Record value) { if (index == 0) a.light0 = value; else if (index == 1) a.light1 = value; else if (index == 2) a.light2 = value; else a.light3 = value; }
        static Record PoisonRecord() => new Record { position = Poison4(), angularVector = Poison4(), distanceAngular = Poison4(), color = Poison4() };
        static Vector4 Poison4() => Vector4.one * float.NaN;
        static float NegativeZero() => BitConverter.Int32BitsToSingle(unchecked((int)0x80000000));
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite3(Vector4 a) => Finite(a.x) && Finite(a.y) && Finite(a.z);
        static bool Finite3(Vector3 a) => Finite(a.x) && Finite(a.y) && Finite(a.z);
        static bool Finite4(Vector4 a) => Finite3(a) && Finite(a.w);
        static Vector3 XYZ(Vector4 a) => new Vector3(a.x, a.y, a.z);
        static float Dot(Vector3 a, Vector3 b) { float x = a.x * b.x, y = a.y * b.y, z = a.z * b.z; float sum = x + y; return sum + z; }
        static float Mad(float a, float b, float c) => (float)((double)a * b + c);
        static float Saturate(float a) => Math.Max(0, Math.Min(1, a));
        static float Next(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
        static float Previous(float value) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) + (value > 0 ? -1 : 1));
        static float Following(float value) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) + (value >= 0 ? 1 : -1));
        static string FloatName(float value) => "0x" + unchecked((uint)BitConverter.SingleToInt32Bits(value)).ToString("x8");
        static Error New(string name) => new Error { name = name };
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        static string Hash(string path) { using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
    }
}
#endif
