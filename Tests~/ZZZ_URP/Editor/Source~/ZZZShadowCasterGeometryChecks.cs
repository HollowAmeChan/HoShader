#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZZZPreview
{
    public static class ZZZShadowCasterGeometryChecks
    {
        const string ComputeAsset = "Assets/ZZZPreview/Validation/ZZZShadowCasterGeometryChecks.compute";
        const string IncludeAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZShadowCasterGeometry.hlsl";
        const string IncludeDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZShadowCasterGeometry.hlsl";
        const string SourceRoot = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v6-state-names/shaders/";
        const string ReportPath = "D:/ZZZ_unpack/work/material-validation/shadow-caster-geometry-gpu-report.json";
        const int Count = 8192, Seed = 0x5CA513;
        const float AbsoluteTolerance = .00003f, RelativeTolerance = .00003f;
        const float DistanceCoefficient = .009999999776482582f;
        static readonly string[] Stems =
        {
            "miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass00_ShadowCaster_vertex_DX11VertexSM40_00000",
            "miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass00_ShadowCaster_fragment_DX11PixelSM40_00016",
            "miHoYo_Character_NapAvatarStandardFace__8174284373312262851__sub00_pass00_ShadowCaster_vertex_DX11VertexSM50_00000",
            "miHoYo_Character_NapAvatarStandardFace__8174284373312262851__sub00_pass00_ShadowCaster_fragment_DX11PixelSM50_00008"
        };
        static readonly string[] Dxbc =
        {
            "9101eaf258d7813afe9b12788e1c3142722bafc81e5533f91ce007c9a0b475dd", "c3d175165f2aa4b656ddfd3c5e05987a6a8cefd8e3522a3e4b98ab2b9b80ccc6",
            "03c0567974d46664f34032aae1245beba57e27a6301d052a50af7222d16fcb4b", "60f132d9ed98b2962d730e13b72d2dc819c175f30109f39e85f46f429744709d"
        };
        static readonly string[] Maps =
        {
            "39ba68e32bff84389d2307d5d46f7dc9b3b38f0d09ec38127307bf9f35910ddf", "f63da56c791eef5d6800f68e6300ec14a232d6527b7725ff9f0b0b4d92f828b9",
            "6bc4e2e24c1bf5e662c51932c7eff21b1040efb2cc0a0e34dc3a17265a0ea87e", "270ee6091df832d1283c29d89f1418940e3a77e0d17b0c069795002e42e8a3d3"
        };
        [StructLayout(LayoutKind.Sequential)] internal struct Input
        {
            public Vector4 flags, positionBlue, object0, object1, object2, object3;
            public Vector4 directionBias, cameraZOffset, perObjectCasting, whole;
            public Vector4 projection0, projection1, projection2, projection3;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Output
        {
            public Vector4 originalPower, pancakeSelector, distanceShifted, finalEvaluated, clip, masks;
            public Vector4 intoOriginalPower, intoPancakeSelector, intoDistanceShifted, intoFinalEvaluated, intoClip, intoMasks;
        }
        sealed class Case { public string name, category; public Input input; public bool fixedConstant; public Output constant; }
        [Serializable] sealed class Error
        {
            public string name, maximumErrorCase, firstMismatchCase;
            public int scalarCount, exactMismatches, nonFinite, maximumErrorSample;
            public double maximumAbsoluteError, maximumNormalizedError;
            public float firstMismatchActual, firstMismatchExpected; public bool passed;
        }
        [Serializable] sealed class Coverage
        {
            public int standard, face, exactPancake, pancakeOff, blueCodeCases, distinctBlueCodes, blueBoundaries, rawWholeMesh;
            public int conditionalMasks, qualificationMasks, activeNonfinite, unusedNonfinite, selectedOverflow, fixedConstants;
            public int rawDirection, cameraCoincident, fourthRoot, matrixOrder, negativeW, clampCases, numericSignedZero;
            public int evaluated, missing, invalid, qualifiedZero, qualifiedFull, random;
        }
        [Serializable] sealed class Evidence { public string program, dxbcSha256, parameterMapSha256; }
        [Serializable] sealed class Witness { public string name; public Vector4 actualOriginalPower, expectedOriginalPower, actualPancakeSelector, expectedPancakeSelector, actualFinalEvaluated, expectedFinalEvaluated, actualClip, expectedClip; public bool exact = true; }
        [Serializable] sealed class Report
        {
            public string status = "running", createdAtUtc, unityVersion, graphicsApi, failure, productionIncludeSha256, computeFixtureSha256, scalarReferenceSha256;
            public int sampleCount, randomSeed = Seed, rendererFeatures = 0, qualifiedNativeMask = 0;
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance;
            public string scope = "Actual pure production Standard/Face supplied ShadowCaster geometry through return and out interfaces. Independent CPU conditional contract and direct DXBC scalar instruction sequence validate all geometry stages, four source maps/programs and binary fixed witnesses. No actual caster binding/pass scheduling, atlas/receiver/light/camera producer, shadow render state, capture pixels or Renderer Feature is qualified. Selected source PS programs are pinned constant-zero/no-sample instructions, not a recovered native scene-shadow pipeline.";
            public string availability = "Baseline31 always; only supplied CONTROL1 with known family0/1 and exact pancaking1 adds branch32 and Standard blue64/whole128. Required/missing/qualification are resolved before any missing return; absent control cannot invent conditional groups. Complete invalid controls or consumed domains report256. Native provenance is independently supplied, never promoted. Every failed result retains all geometry/power/selector/evaluated diagnostics zero.";
            public string domain = "Finite control/selected inputs and every selected source intermediate required. Standard validates the actual float blue*255 in [0,2^32), then unsigned truncation; blue is not clamped to [0,1]. Face ignores blue/whole even when pancaking. Object coefficient W and inactive pancake inputs are unused. Camera coincidence, raw nonunit/zero/negative direction, negative casting and negative clip W are valid when selected arithmetic stays finite. Zero D/casting/selector do not skip consumed operations.";
            public string precision = "General arithmetic uses abs3e-5 + rel3e-5*abs(reference), fixed before GPU execution for scalar square-root versus hardware sqrt/MAD differences. All masks/state/empty initialization, return-versus-out and independent binary constant witnesses are exact. Scalar MAD is one double product-plus-add rounded to float. Source matrices are Y MUL, X MAD, Z MAD, translation ADD. Face pancake is one MAD; Standard has an independently rounded offset MUL before selector MAD. The immediate neighbors of blue0 include subnormal operands: their multiply explicitly models D3D11 signed-zero denormal flushing before conversion/domain comparison. Source max(bit,whole) and min(w,z) operand order is retained; signed-zero ties are numeric-only and their sign bits are not qualified, since optimized DXBC may swap these operands.";
            public Coverage coverage = new Coverage(); public List<Evidence> sources = new List<Evidence>(); public List<Error> errors = new List<Error>(); public List<Witness> fixedWitnesses = new List<Witness>();
        }
        #pragma warning disable 0649
        [Serializable] sealed class NativeMap { public int BlobIndex; public string dxbcSha256; public Parameters subProgramParameters; }
        [Serializable] sealed class Parameters { public ConstantBuffer[] constantBuffers; }
        [Serializable] sealed class ConstantBuffer { public string name; public Binding[] vectors, matrices; }
        [Serializable] sealed class Binding { public string name; public int byteOffset, rowCount; }
        #pragma warning restore 0649

        [MenuItem("HoShader/ZZZ/Validate ShadowCaster Geometry on GPU")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion, graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            try
            {
                Require(SystemInfo.supportsComputeShaders && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Pinned ShadowCaster numeric fixture requires D3D11 compute.");
                VerifySources(report); report.productionIncludeSha256 = Hash(IncludeDisk);
                report.scalarReferenceSha256 = Hash("D:/Unity_Fork/HoShader/Tests~/ZZZ_URP/Editor/Source~/ZZZShadowCasterGeometryChecks.cs");
                string fixture = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ComputeAsset); report.computeFixtureSha256 = Hash(fixture);
                Require(File.ReadAllText(fixture).Contains("#include \"" + IncludeAsset + "\""), "Compute fixture must include actual production geometry.");
                AssetDatabase.ImportAsset(IncludeAsset, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(ComputeAsset, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputeAsset); Require(compute, "ShadowCaster geometry compute missing.");
                Require(Marshal.SizeOf<Input>() == 224 && Marshal.SizeOf<Output>() == 192, "ShadowCaster geometry structured-buffer stride differs.");
                var cases = Samples(); report.sampleCount = cases.Count; var actual = new Output[cases.Count];
                using (var source = new ComputeBuffer(cases.Count, 224))
                using (var target = new ComputeBuffer(cases.Count, 192))
                {
                    int kernel = compute.FindKernel("ValidateShadowCasterGeometry"); source.SetData(cases.Select(c => c.input).ToArray());
                    compute.SetInt("_ShadowCasterGeometryCount", cases.Count); compute.SetBuffer(kernel, "_ShadowCasterGeometryInputs", source); compute.SetBuffer(kernel, "_ShadowCasterGeometryOutputs", target);
                    compute.Dispatch(kernel, (cases.Count + 63) / 64, 1, 1); target.GetData(actual);
                }
                var errors = new[] { New("Exact conditional required/missing/provenance/evaluated"), New("Source ordered object transform"),
                    New("Pancake family equation and raw Standard selector"), New("Two square roots and raw direction shift"),
                    New("Per-object offset/casting and full source ordered projection/min"), New("Return entry equals out entry"),
                    New("Independent fixed binary constants"), New("All failed derived fields stay empty") };
                var codes = new HashSet<int>();
                for (int i = 0; i < cases.Count; i++) { Output expected = Reference(cases[i].input); Measure(report.coverage, cases[i], expected, codes); Compare(report, cases[i], actual[i], expected, i, errors); }
                report.coverage.distinctBlueCodes = codes.Count;
                foreach (var error in errors) { error.passed = error.exactMismatches == 0 && error.nonFinite == 0 && error.maximumNormalizedError <= 1; report.errors.Add(error); }
                Require(report.sampleCount == Count && report.coverage.standard > 0 && report.coverage.face > 0 && report.coverage.distinctBlueCodes == 256
                    && report.coverage.fixedConstants >= 20 && report.coverage.missing > 0 && report.coverage.invalid > 0 && report.coverage.evaluated > 3000, "ShadowCaster geometry coverage incomplete.");
                Require(errors.All(e => e.passed), "ShadowCaster geometry differs from independent scalar/conditional/fixed constants.");
                report.status = "passed-shadow-caster-geometry-gpu-numeric-validation";
            }
            catch (Exception exception) { report.status = "failed"; report.failure = exception.ToString(); throw; }
            finally { Directory.CreateDirectory(Path.GetDirectoryName(ReportPath)); File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true)); }
            Debug.Log("ZZZ_SHADOW_CASTER_GEOMETRY_GPU " + report.status + " samples=" + report.sampleCount);
        }
        static List<Case> Samples()
        {
            var cases = new List<Case>(Count); var random = new System.Random(Seed);
            Action<string, string, Input> add = (name, category, input) => cases.Add(new Case { name = name, category = category, input = input });
            foreach (int family in new[] { 0, 1 })
            foreach (float pancake in new[] { 0f, 1f })
            for (int supplied = 0; supplied < 256; supplied++)
            foreach (int qualified in new[] { 0, 255, 85 })
            { var a = DefaultInput(family); a.flags = new Vector4(supplied, qualified, family, pancake); if ((supplied & 1) == 0) { a.flags.z = 255; a.flags.w = float.NaN; } add("conditional-f" + family + "-p" + pancake + "-s" + supplied + "-q" + qualified, "masks", a); }
            foreach (int family in new[] { 0, 1 })
            foreach (float pancake in new[] { -2f, NegativeZero(), 0f, Previous(1), 1f, Following(1), 2f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            { var a = DefaultInput(family); a.flags.w = pancake; add("exact-pancake-f" + family + "-" + Bits(pancake), "pancake", a); }
            for (int code = 0; code < 256; code++)
            {
                var a = DefaultInput(0); a.flags.w = 1; a.positionBlue.w = code / 255f; add("blue-code-" + code, "blue", a);
                foreach (float blue in new[] { Previous(a.positionBlue.w), Following(a.positionBlue.w) }) { var b = a; b.positionBlue.w = blue; add("blue-neighbor-code-" + code + "-" + Bits(blue), "blueBoundary", b); }
                a.flags.z = 1; a.positionBlue.w = float.NaN; a.whole.x = float.NaN; add("Face-unused-blue-code-" + code, "unused", a);
            }
            foreach (float blue in new[] { -.1f, NegativeZero(), 0f, 1.5f, 2f, 256f, 1000000f, 16843008f, 16843010f, float.MaxValue, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            { var a = DefaultInput(0); a.flags.w = 1; a.positionBlue.w = blue; add("raw-unsigned-blue-domain-" + Bits(blue), "blueBoundary", a); }
            foreach (float whole in new[] { -4f, -1f, NegativeZero(), 0f, .25f, .5f, 1f, 1.5f, 2f, 8f })
            foreach (float blue in new[] { 0f, 128f / 255f })
            { var a = DefaultInput(0); a.flags.w = 1; a.whole.x = whole; a.positionBlue.w = blue; add("raw-whole-" + Bits(whole) + "-blue" + Bits(blue), "whole", a); }
            foreach (int family in new[] { 0, 1 })
            foreach (int qualified in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 255, 511 })
            foreach (float pancake in new[] { 0f, 1f })
            { var a = DefaultInput(family); a.flags.y = qualified; a.flags.w = pancake; add("qualification-f" + family + "-p" + pancake + "-q" + qualified, "qualification", a); }
            foreach (int family in new[] { 0, 1, 2, 255 })
            foreach (float pancake in new[] { 0f, 1f, float.NaN, float.PositiveInfinity })
            foreach (int supplied in new[] { 0, 1, 30, 31, 255 })
            { var a = DefaultInput(family); a.flags.w = pancake; a.flags.x = supplied; a.cameraZOffset.x = float.NaN; add("control-before-domain-f" + family + "-p" + Bits(pancake) + "-s" + supplied, "masks", a); }
            foreach (int family in new[] { 0, 1 })
            foreach (float poison in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                for (int field = 0; field < 41; field++)
                { var a = DefaultInput(family); PoisonBaseline(ref a, field, poison); add("active-nonfinite-f" + family + "-field" + field + "-" + Bits(poison), "active", a); }
                for (int field = 0; field < 4; field++)
                { var a = DefaultInput(family); a.flags.w = 1; if (field == 0) a.directionBias.w = poison; if (field == 1) a.cameraZOffset.w = poison; if (field == 2) a.positionBlue.w = poison; if (field == 3) a.whole.x = poison; add("pancake-selected-f" + family + "-field" + field + "-" + Bits(poison), family == 1 && field >= 2 ? "unused" : "active", a); }
                var off = DefaultInput(family); off.cameraZOffset.w = off.directionBias.w = off.positionBlue.w = off.whole.x = poison;
                off.object0.w = off.object1.w = off.object2.w = off.object3.w = poison; off.whole.y = off.whole.z = off.whole.w = poison;
                add("all-inactive-pancake-padding-f" + family + "-" + Bits(poison), "unused", off);
            }
            foreach (Vector3 direction in new[] { Vector3.zero, new Vector3(3, -2, 7), new Vector3(-25, 0, 0), new Vector3(25, 0, 0) })
            { var a = DefaultInput(0); a.directionBias = V4(direction); a.cameraZOffset.x = 16; add("raw-direction-" + direction, "direction", a); }
            foreach (float delta in new[] { 0f, (float)Math.Pow(2, -60), (float)Math.Pow(2, -30), 1f, 16f, 256f, 65536f })
            { var a = DefaultInput(1); a.cameraZOffset.x = delta; a.directionBias.x = 3; add("two-square-roots-delta-" + Bits(delta), delta == 0 ? "coincident" : "root", a); }
            foreach (float casting in new[] { -3f, -.5f, NegativeZero(), 0f, .5f, 2f })
            { var a = DefaultInput(0); a.perObjectCasting = new Vector4(2, -4, 8, casting); add("raw-per-object-casting-" + Bits(casting), "perObject", a); }
            AddOverflow(cases); AddConstants(cases);
            while (cases.Count < Count) add("random-" + cases.Count, "random", RandomInput(random));
            Require(cases.Count == Count, "Too many deterministic ShadowCaster samples."); return cases;
        }
        static void AddOverflow(List<Case> cases)
        {
            Action<string, Input> add = (name, input) => cases.Add(new Case { name = name, category = "overflow", input = input });
            var a = DefaultInput(0); a.positionBlue.y = 2; a.object1.x = float.MaxValue; add("object-Y-MUL-overflow", a);
            a = DefaultInput(0); a.positionBlue.x = 2; a.object0.x = float.MaxValue; add("object-X-MAD-overflow", a);
            a = DefaultInput(0); a.positionBlue.z = 2; a.object2.x = float.MaxValue; add("object-Z-MAD-overflow", a);
            a = DefaultInput(0); a.positionBlue.x = float.MaxValue; a.object3.x = float.MaxValue; add("object-translation-ADD-overflow", a);
            a = DefaultInput(0); a.flags.w = 1; a.directionBias.x = float.MaxValue; a.cameraZOffset.w = 2; a.whole.x = 0; add("Standard-offset-MUL-overflow-selector0-no-skip", a);
            a.flags.z = 1; add("Face-selected-MAD-overflow", a);
            a = DefaultInput(1); a.flags.w = 1; a.directionBias = new Vector4(float.MaxValue, 0, 0, 2); add("pancake-bias-MAD-overflow", a);
            a = DefaultInput(0); a.positionBlue.x = -float.MaxValue; a.cameraZOffset.x = float.MaxValue; add("camera-delta-overflow", a);
            a = DefaultInput(0); a.cameraZOffset.x = 1e20f; add("camera-DP3-overflow-direction0-no-skip", a);
            a = DefaultInput(0); a.cameraZOffset.x = 1e10f; a.directionBias.x = float.MaxValue; add("distance-direction-MUL-overflow", a);
            a = DefaultInput(0); a.positionBlue.x = -float.MaxValue; a.cameraZOffset = new Vector4(-float.MaxValue, 16, 0, 0); a.directionBias.x = float.MaxValue / 4; add("distance-shift-MAD-overflow", a);
            a = DefaultInput(0); a.perObjectCasting = new Vector4(float.MaxValue, 0, 0, 2); add("per-object-MAD-overflow", a);
            foreach (int axis in new[] { 0, 1, 2 })
            { a = DefaultInput(0); a.positionBlue[axis] = 2; a.cameraZOffset[axis] = 2; if (axis == 0) a.projection0.x = float.MaxValue; if (axis == 1) a.projection1.x = float.MaxValue; if (axis == 2) a.projection2.x = float.MaxValue; add("projection-stage-overflow-axis" + axis, a); }
            a = DefaultInput(0); a.positionBlue.x = a.cameraZOffset.x = float.MaxValue; a.projection3.x = float.MaxValue; add("late-projection-translation-failure-empty-derived", a);
            a = DefaultInput(1); a.flags.w = 1; a.positionBlue.x = 2e38f; a.cameraZOffset = new Vector4(-2e38f, 0, 0, 2); a.directionBias.x = 2e38f;
            cases.Add(new Case { name = "Face-MAD-finite-despite-unrounded-product-overflow", category = "root", input = a }); a.flags.z = 0; a.whole.x = 1; add("Standard-same-operands-separate-MUL-overflows", a);
        }
        static void AddConstants(List<Case> cases)
        {
            Action<string, Input, Vector3, Vector3, Vector3, Vector3, Vector4, float, float> add = (name, input, original, pancake, shifted, final, clip, power, selector) =>
                cases.Add(new Case { name = name, category = "fixed", input = input, fixedConstant = true, constant = Pack(original, pancake, shifted, final, clip, power, selector, 1, Vector4.zero) });
            foreach (int family in new[] { 0, 1 })
            {
                var a = DefaultInput(family); add("binary-zero-coincident-family" + family, a, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, new Vector4(0, 0, 0, 1), 0, 0);
                a.cameraZOffset.x = 16; a.directionBias.x = 25; add("binary-fourth-root-raw-direction-family" + family, a, Vector3.zero, Vector3.zero, Vector3.left, Vector3.left, new Vector4(-1, 0, 0, 1), 4, 0);
                a.directionBias.x = -25; add("binary-negative-raw-direction-family" + family, a, Vector3.zero, Vector3.zero, Vector3.right, Vector3.right, new Vector4(1, 0, 0, 1), 4, 0);
                a.directionBias.x = 0; add("binary-zero-direction-still-evaluates-fourth-root-family" + family, a, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, new Vector4(0, 0, 0, 1), 4, 0);
                a = DefaultInput(family); a.positionBlue = new Vector4(2, -4, 8, 0); a.cameraZOffset = new Vector4(2, -4, 8, 0); a.directionBias = new Vector4(3, -2, 7, 0); a.perObjectCasting = new Vector4(2, -4, 8, -.5f);
                add("binary-coincident-negative-casting-family" + family, a, new Vector3(2, -4, 8), new Vector3(2, -4, 8), new Vector3(2, -4, 8), new Vector3(3, -6, 12), new Vector4(3, -6, 1, 1), 0, 0);
                a = DefaultInput(family); a.flags.w = 1; a.positionBlue.x = 16785408; a.directionBias.x = 4097; a.cameraZOffset.w = 4097; a.whole.x = 1;
                float residual = family == 1 ? -1 : 0; a.cameraZOffset.x = residual; var p = new Vector3(residual, 0, 0);
                add("binary-Face-single-MAD-versus-Standard-rounded-MUL-family" + family, a, new Vector3(16785408, 0, 0), p, p, p, new Vector4(residual, 0, 0, 1), 0, family == 0 ? 1 : 0);
                a = DefaultInput(family); a.flags.w = 1; a.directionBias = new Vector4(2, 0, 0, .25f); a.cameraZOffset.w = 4; a.whole.x = .5f;
                residual = family == 0 ? -3.5f : -7.5f; a.cameraZOffset.x = residual; p = new Vector3(residual, 0, 0);
                if (family == 1) { a.positionBlue.w = float.NaN; a.whole.x = float.NaN; }
                add("binary-pancake-then-bias-family" + family, a, Vector3.zero, p, p, p, new Vector4(residual, 0, 0, 1), 0, family == 0 ? .5f : 0);
            }
            foreach (float whole in new[] { .25f, .5f, 2f, 8f })
            {
                var a = DefaultInput(0); a.flags.w = 1; a.directionBias.x = 1; a.cameraZOffset.w = 4; a.whole.x = whole; a.cameraZOffset.x = -4 * whole; var p = new Vector3(-4 * whole, 0, 0);
                add("binary-raw-whole-not-clamped-" + whole, a, Vector3.zero, p, p, p, new Vector4(p.x, 0, 0, 1), 0, whole);
            }
            var bit = DefaultInput(0); bit.flags.w = 1; bit.positionBlue.w = 128f / 255f; bit.directionBias.x = 1; bit.cameraZOffset = new Vector4(-4, 0, 0, 4); bit.whole.x = .5f;
            add("binary-blue128-truncate-without-rounding", bit, Vector3.zero, Vector3.left * 4, Vector3.left * 4, Vector3.left * 4, new Vector4(-4, 0, 0, 1), 0, 1);
            var obj = DefaultInput(0); obj.positionBlue = new Vector4(1, 4097, 1, 0); obj.object0 = new Vector4(-16785408, 0, 0, float.NaN); obj.object1 = new Vector4(4097, 0, 0, float.NaN); obj.object2 = new Vector4(1, 0, 0, float.NaN); obj.object3 = Vector4.zero; obj.cameraZOffset.x = 1;
            add("binary-object-Y-MUL-X-MAD-Z-MAD-order", obj, Vector3.right, Vector3.right, Vector3.right, Vector3.right, new Vector4(1, 0, 0, 1), 0, 0);
            var vp = DefaultInput(1); vp.positionBlue = new Vector4(1, 4097, 1, 0); vp.cameraZOffset = new Vector4(1, 4097, 1, 0); vp.projection0 = new Vector4(-16785408, 0, 0, 0); vp.projection1 = new Vector4(4097, 0, 0, 0); vp.projection2 = new Vector4(1, 0, 0, 0); vp.projection3 = new Vector4(0, 0, 0, 1); var original = new Vector3(1, 4097, 1);
            add("binary-VP-Y-MUL-X-MAD-Z-MAD-order", vp, original, original, original, original, new Vector4(1, 0, 0, 1), 0, 0);
            foreach (Vector2 zw in new[] { new Vector2(2, 1), new Vector2(1, 1), new Vector2(-2, -1), new Vector2(-1, -2), new Vector2(0, NegativeZero()), new Vector2(NegativeZero(), 0) })
            {
                var a = DefaultInput(0); a.projection3 = new Vector4(2, -3, zw.x, zw.y); add("binary-min-w-z-" + Bits(zw.x) + "-" + Bits(zw.y), a, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, new Vector4(2, -3, SourceMin(zw.y, zw.x), zw.y), 0, 0);
            }
        }
        internal static Input DefaultInput(int family = 0) => new Input
        {
            flags = new Vector4(255, 0, family, 0), object0 = new Vector4(1, 0, 0, 0), object1 = new Vector4(0, 1, 0, 0), object2 = new Vector4(0, 0, 1, 0),
            projection0 = new Vector4(1, 0, 0, 0), projection1 = new Vector4(0, 1, 0, 0), projection2 = new Vector4(0, 0, 1, 0), projection3 = new Vector4(0, 0, 0, 1)
        };
        static Input RandomInput(System.Random random)
        {
            var a = DefaultInput(random.Next(2)); a.flags.w = random.Next(2); a.flags.y = random.Next(5) == 0 ? 255 : 0; a.positionBlue = V(random, -2, 2); a.positionBlue.w = Next(random, 0, 2);
            a.object0 = V(random, -.7f, .7f) + new Vector4(1, 0, 0, 0); a.object1 = V(random, -.7f, .7f) + new Vector4(0, 1, 0, 0); a.object2 = V(random, -.7f, .7f) + new Vector4(0, 0, 1, 0); a.object3 = V(random, -2, 2);
            a.directionBias = V(random, -3, 3); a.cameraZOffset = V(random, -6, 6); a.cameraZOffset.w = Next(random, -2, 2); a.perObjectCasting = V(random, -2, 2); a.whole.x = Next(random, -1, 3);
            a.projection0 = V(random, -2, 2); a.projection1 = V(random, -2, 2); a.projection2 = V(random, -2, 2); a.projection3 = V(random, -2, 2); return a;
        }
        internal static Output Reference(Input a)
        {
            uint supplied = (uint)a.flags.x, qualified = (uint)a.flags.y; int family = (int)a.flags.z; bool known = family == 0 || family == 1;
            bool pancake = (supplied & 1) != 0 && known && a.flags.w == 1;
            uint required = 31u + (pancake ? family == 0 ? 224u : 32u : 0u);
            var masks = new Vector4(required, required & ~supplied, required & ~(supplied & qualified), 0);
            if (masks.y != 0) return Pack(Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector4.zero, 0, 0, 0, masks);
            bool valid = known && Finite(a.flags.w) && Finite3(a.positionBlue) && Finite3(a.object0) && Finite3(a.object1) && Finite3(a.object2) && Finite3(a.object3)
                && Finite3(a.directionBias) && Finite3(a.cameraZOffset) && Finite4(a.projection0) && Finite4(a.projection1) && Finite4(a.projection2) && Finite4(a.projection3) && Finite4(a.perObjectCasting);
            float selector = 0;
            if (pancake) valid &= Finite(a.cameraZOffset.w) && Finite(a.directionBias.w);
            if (pancake && family == 0)
            {
                float product = FlushDenormal(FlushDenormal(a.positionBlue.w) * 255f);
                valid &= Finite(product) && product >= 0 && (double)product < 4294967296.0 && Finite(a.whole.x);
                if (valid) selector = SourceMax((((uint)product & 128u) != 0) ? 1 : 0, a.whole.x);
            }
            Vector3 p = Vector3.zero, original = Vector3.zero, pancaked = Vector3.zero, shifted = Vector3.zero; Vector4 clip = Vector4.zero; float power = 0;
            if (valid)
            {
                for (int c = 0; c < 3; c++) p[c] = a.positionBlue.y * a.object1[c]; valid &= Finite3(p);
                for (int c = 0; c < 3; c++) p[c] = Mad(a.object0[c], a.positionBlue.x, p[c]); valid &= Finite3(p);
                for (int c = 0; c < 3; c++) p[c] = Mad(a.object2[c], a.positionBlue.z, p[c]); valid &= Finite3(p);
                p += XYZ(a.object3); valid &= Finite3(p); original = p;
                if (pancake)
                {
                    for (int c = 0; c < 3; c++)
                    {
                        if (family == 0) { float offset = a.directionBias[c] * a.cameraZOffset.w; valid &= Finite(offset); p[c] = Mad(-offset, selector, p[c]); }
                        else p[c] = Mad(-a.cameraZOffset.w, a.directionBias[c], p[c]);
                    }
                    valid &= Finite3(p);
                    for (int c = 0; c < 3; c++) p[c] = Mad(a.directionBias[c], a.directionBias.w, p[c]); valid &= Finite3(p);
                }
                pancaked = p; Vector3 delta = XYZ(a.cameraZOffset) - p; float squared = Dot(delta, delta); valid &= Finite3(delta) && Finite(squared);
                float distance = (float)Math.Sqrt(squared); power = (float)Math.Sqrt(distance); valid &= Finite(distance) && Finite(power);
                Vector3 scaled = XYZ(a.directionBias) * power; valid &= Finite3(scaled);
                for (int c = 0; c < 3; c++) p[c] = Mad(-scaled[c], DistanceCoefficient, p[c]); valid &= Finite3(p); shifted = p;
                for (int c = 0; c < 3; c++) p[c] = Mad(-a.perObjectCasting[c], a.perObjectCasting.w, p[c]); valid &= Finite3(p);
                for (int c = 0; c < 4; c++) clip[c] = p.y * a.projection1[c]; valid &= Finite4(clip);
                for (int c = 0; c < 4; c++) clip[c] = Mad(a.projection0[c], p.x, clip[c]); valid &= Finite4(clip);
                for (int c = 0; c < 4; c++) clip[c] = Mad(a.projection2[c], p.z, clip[c]); valid &= Finite4(clip);
                clip += a.projection3; valid &= Finite4(clip); clip.z = SourceMin(clip.w, clip.z);
            }
            if (!valid) { masks.w = 256; return Pack(Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector4.zero, 0, 0, 0, masks); }
            return Pack(original, pancaked, shifted, p, clip, power, selector, 1, masks);
        }
        static Output Pack(Vector3 original, Vector3 pancake, Vector3 shifted, Vector3 final, Vector4 clip, float power, float selector, int evaluated, Vector4 masks)
        {
            Vector4 o = V4(original, power), p = V4(pancake, selector), d = V4(shifted), f = V4(final, evaluated);
            return new Output { originalPower = o, pancakeSelector = p, distanceShifted = d, finalEvaluated = f, clip = clip, masks = masks, intoOriginalPower = o, intoPancakeSelector = p, intoDistanceShifted = d, intoFinalEvaluated = f, intoClip = clip, intoMasks = masks };
        }
        static void Compare(Report report, Case item, Output actual, Output expected, int index, Error[] errors)
        {
            for (int c = 0; c < 4; c++) Add(errors[0], actual.masks[c], expected.masks[c], item, index, true); Add(errors[0], actual.finalEvaluated.w, expected.finalEvaluated.w, item, index, true);
            Add4(errors[1], actual.originalPower, expected.originalPower, item, index, false, 3);
            Add4(errors[2], actual.pancakeSelector, expected.pancakeSelector, item, index);
            Add(errors[3], actual.originalPower.w, expected.originalPower.w, item, index, false); Add4(errors[3], actual.distanceShifted, expected.distanceShifted, item, index);
            Add4(errors[4], actual.finalEvaluated, expected.finalEvaluated, item, index, false, 3); Add4(errors[4], actual.clip, expected.clip, item, index);
            Vector4[] direct = Vectors(actual), into = { actual.intoOriginalPower, actual.intoPancakeSelector, actual.intoDistanceShifted, actual.intoFinalEvaluated, actual.intoClip, actual.intoMasks };
            for (int group = 0; group < 6; group++) Add4(errors[5], into[group], direct[group], item, index, true);
            if (item.fixedConstant)
            {
                Vector4[] fixedValues = Vectors(item.constant), cpuValues = Vectors(expected);
                for (int group = 0; group < 5; group++) { Add4(errors[6], direct[group], fixedValues[group], item, index, true); Add4(errors[6], cpuValues[group], fixedValues[group], item, index, true); }
                report.fixedWitnesses.Add(new Witness { name = item.name, actualOriginalPower = actual.originalPower, expectedOriginalPower = item.constant.originalPower, actualPancakeSelector = actual.pancakeSelector, expectedPancakeSelector = item.constant.pancakeSelector, actualFinalEvaluated = actual.finalEvaluated, expectedFinalEvaluated = item.constant.finalEvaluated, actualClip = actual.clip, expectedClip = item.constant.clip });
            }
            if (expected.finalEvaluated.w == 0) for (int group = 0; group < 5; group++) Add4(errors[7], direct[group], Vector4.zero, item, index, true);
        }
        static void Measure(Coverage c, Case item, Output result, HashSet<int> codes)
        {
            if (item.input.flags.z == 0) c.standard++; if (item.input.flags.z == 1) c.face++;
            if (item.input.flags.w == 1) c.exactPancake++; else c.pancakeOff++;
            switch (item.category)
            {
                case "blue": c.blueCodeCases++; codes.Add((int)Math.Round(item.input.positionBlue.w * 255)); break; case "blueBoundary": c.blueBoundaries++; break;
                case "whole": c.rawWholeMesh++; break; case "masks": c.conditionalMasks++; break; case "qualification": c.qualificationMasks++; break;
                case "active": c.activeNonfinite++; break; case "unused": c.unusedNonfinite++; break; case "overflow": c.selectedOverflow++; break;
                case "direction": c.rawDirection++; break; case "coincident": c.cameraCoincident++; break; case "root": c.fourthRoot++; break; case "fixed": c.fixedConstants++; break; case "random": c.random++; break;
            }
            if (item.name.Contains("order")) c.matrixOrder++; if (result.clip.w < 0) c.negativeW++; if (item.name.Contains("min-w-z")) c.clampCases++; if (item.name.Contains("80000000")) c.numericSignedZero++;
            if (result.finalEvaluated.w == 1) c.evaluated++; if (result.masks.y != 0) c.missing++; if (result.masks.w != 0) c.invalid++;
            if (item.input.flags.y == 0) c.qualifiedZero++; if (item.input.flags.y == 255) c.qualifiedFull++;
        }
        static void PoisonBaseline(ref Input a, int field, float poison)
        {
            if (field < 3) a.positionBlue[field] = poison;
            else if (field < 15) { int row = (field - 3) / 3, component = (field - 3) % 3; Vector4 v = row == 0 ? a.object0 : row == 1 ? a.object1 : row == 2 ? a.object2 : a.object3; v[component] = poison; if (row == 0) a.object0 = v; if (row == 1) a.object1 = v; if (row == 2) a.object2 = v; if (row == 3) a.object3 = v; }
            else if (field < 18) a.directionBias[field - 15] = poison;
            else if (field < 21) a.cameraZOffset[field - 18] = poison;
            else if (field < 37) { int row = (field - 21) / 4, component = (field - 21) % 4; Vector4 v = row == 0 ? a.projection0 : row == 1 ? a.projection1 : row == 2 ? a.projection2 : a.projection3; v[component] = poison; if (row == 0) a.projection0 = v; if (row == 1) a.projection1 = v; if (row == 2) a.projection2 = v; if (row == 3) a.projection3 = v; }
            else a.perObjectCasting[field - 37] = poison;
        }
        static void VerifySources(Report report)
        {
            for (int i = 0; i < Stems.Length; i++)
            {
                string path = SourceRoot + Stems[i] + ".parameters.json"; var map = JsonUtility.FromJson<NativeMap>(File.ReadAllText(path));
                Require(map.dxbcSha256 == Dxbc[i] && Hash(SourceRoot + Stems[i] + ".dxbc") == Dxbc[i] && Hash(path) == Maps[i] && map.BlobIndex == (i == 1 ? 16 : i == 3 ? 8 : 0), "Pinned ShadowCaster source changed: " + Stems[i]);
                report.sources.Add(new Evidence { program = Stems[i], dxbcSha256 = Dxbc[i], parameterMapSha256 = Maps[i] });
                if ((i & 1) != 0) continue;
                var fields = map.subProgramParameters.constantBuffers.SelectMany(b => (b.vectors ?? Array.Empty<Binding>()).Concat(b.matrices ?? Array.Empty<Binding>())).ToArray();
                string[] names = { "_PerObjectShadowPassOffsetWS", "_ShadowPancaking", "_WorldSpaceCameraPos", "unity_MatrixVP", "_ShadowBias", "_PerObjectShadowCasting", "_LightDirection", "unity_ObjectToWorld", "_ShadowZOffset" };
                int[] offsets = { 16, 800, 848, 2000, 3040, 3152, 3296, 0, i == 0 ? 2672 : 2088 };
                for (int n = 0; n < names.Length; n++) Require(fields.Any(b => b.name == names[n] && b.byteOffset == offsets[n]), "Pinned ShadowCaster ABI differs: " + names[n]);
                if (i == 0) Require(fields.Any(b => b.name == "_ShadowZOffsetWholeMesh" && b.byteOffset == 2676), "Standard whole-mesh offset differs.");
                Require(fields.Any(b => b.name == "unity_ObjectToWorld" && b.rowCount == 4) && fields.Any(b => b.name == "unity_MatrixVP" && b.rowCount == 4), "Source matrix vector count differs.");
            }
        }
        static void Add4(Error error, Vector4 actual, Vector4 expected, Case item, int index, bool exact = false, int count = 4) { for (int c = 0; c < count; c++) Add(error, actual[c], expected[c], item, index, exact); }
        static void Add(Error error, float actual, float expected, Case item, int index, bool exact)
        {
            error.scalarCount++; if (!Finite(actual) || !Finite(expected)) { error.nonFinite++; if (error.firstMismatchCase == null) error.firstMismatchCase = item.name; return; }
            double difference = Math.Abs((double)actual - expected), ratio = exact ? difference == 0 ? 0 : 2 : difference / (AbsoluteTolerance + RelativeTolerance * Math.Abs((double)expected));
            if (exact && actual != expected) error.exactMismatches++; if (difference > error.maximumAbsoluteError) { error.maximumAbsoluteError = difference; error.maximumErrorCase = item.name; error.maximumErrorSample = index; }
            error.maximumNormalizedError = Math.Max(error.maximumNormalizedError, ratio); if (ratio > 1 && error.firstMismatchCase == null) { error.firstMismatchCase = item.name; error.firstMismatchActual = actual; error.firstMismatchExpected = expected; }
        }
        static Vector4[] Vectors(Output a) => new[] { a.originalPower, a.pancakeSelector, a.distanceShifted, a.finalEvaluated, a.clip, a.masks };
        static Vector3 XYZ(Vector4 a) => new Vector3(a.x, a.y, a.z);
        static Vector4 V4(Vector3 a, float w = 0) => new Vector4(a.x, a.y, a.z, w);
        static bool Finite(float a) => !float.IsNaN(a) && !float.IsInfinity(a);
        static bool Finite3(Vector4 a) => Finite(a.x) && Finite(a.y) && Finite(a.z);
        static bool Finite3(Vector3 a) => Finite(a.x) && Finite(a.y) && Finite(a.z);
        static bool Finite4(Vector4 a) => Finite3(a) && Finite(a.w);
        static float Dot(Vector3 a, Vector3 b) { float x = a.x * b.x, y = a.y * b.y, z = a.z * b.z; float sum = x + y; return sum + z; }
        static float Mad(float a, float b, float c) => (float)((double)a * b + c);
        static float FlushDenormal(float value)
        {
            int bits = BitConverter.SingleToInt32Bits(value); return (bits & 0x7f800000) == 0 ? BitConverter.Int32BitsToSingle(bits & unchecked((int)0x80000000)) : value;
        }
        static float SourceMax(float first, float second) => Math.Max(first, second); // Numeric ties only; no signed-zero bit claim.
        static float SourceMin(float first, float second) => Math.Min(first, second);
        static float NegativeZero() => BitConverter.Int32BitsToSingle(unchecked((int)0x80000000));
        static float Previous(float a) => a == 0 ? BitConverter.Int32BitsToSingle(unchecked((int)0x80000001)) : BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(a) + (a > 0 ? -1 : 1));
        static float Following(float a) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(a) + (a >= 0 ? 1 : -1));
        static string Bits(float a) => "0x" + unchecked((uint)BitConverter.SingleToInt32Bits(a)).ToString("x8");
        static float Next(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);
        static Vector4 V(System.Random r, float min, float max) => new Vector4(Next(r, min, max), Next(r, min, max), Next(r, min, max), Next(r, min, max));
        static Error New(string name) => new Error { name = name };
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        static string Hash(string path) { using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
    }
}
#endif
