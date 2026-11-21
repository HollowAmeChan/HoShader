#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Scalar = HoShader.ZZZPreview.ZZZMatCapChecks;

namespace HoShader.ZZZPreview
{
    // Tests the real Prepare/Finish/Evaluate production include. The contract
    // planner is independent of the shader, and local arithmetic reuses the
    // separately qualified instruction scalar oracle, never production HLSL.
    public static class ZZZMatCapStageChecks
    {
        const string ComputeAsset = "Assets/ZZZPreview/Validation/ZZZMatCapStageChecks.compute";
        const string IncludeAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZMatCapStage.hlsl";
        const string IncludeRoot = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/";
        const string NativeRoot = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/";
        const string NativePrefix = "miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass02_CharacterToonDeferred_fragment_DX11PixelSM50_";
        const string ReportPath = "D:/ZZZ_unpack/work/material-validation/matcap-stage-gpu-report.json";
        const int Count = 8192, Seed = 0x5A5708;
        const float Tolerance = .00005f;

        [StructLayout(LayoutKind.Sequential)] internal struct Input
        {
            public Vector4 diagnostic, post, controls, auxiliaryEmission, normalMask;
            public Vector4 viewX, viewY, viewZ, rawTime, hairViewTimeB, head0, head1, flags, sample;
            public Vector4 refract0, refract1, refract2, refract3, refract4;
            public Vector4 tint0, tint1, tint2, tint3, tint4;
            public Vector4 layer0, layer1, layer2, layer3, layer4;
            public Vector4 blend0, blend1, blend2, blend3, blend4;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Output
        {
            public Vector4 preparedColorLayer, preparedTintBurst, preparedUvBlend, preparedMasksReady;
            public Vector4 preparedRequirements, preparedStatus;
            public Vector4 colorEffective, uvLayerMask, emissionFlags, finalStatus;
            public Vector4 combinedColorEffective, combinedUvLayerMask, combinedEmissionFlags, combinedStatus;
        }
        [Serializable] sealed class Error
        {
            public string name;
            public int scalarCount, exactMismatches, nonFinite, maximumErrorSample;
            public float maximumAbsoluteError;
            public bool passed;
        }
        [Serializable] sealed class Coverage
        {
            public int outerOff, variantOff, globalOff, hair, standard, layer50, layer100, fractionalInactive;
            public int sampleRequested, sampleNotRequested, missing, invalid, evaluated, qualifiedZero, qualifiedFull, callerMissing;
            public int missingBeforeInvalid, unusedNan, usedNan, invalidLayer, zeroHairView, nonUnitNormal, negativeTime;
            public int flagBoundary, maskBoundary, blendBoundary, refractionBoundary, timeBoundary, rowSentinels, fixedConstants;
            public int region0, region1, region2, region3, region4;
        }
        [Serializable] sealed class Evidence { public string program, dxbcSha256, parameterMapSha256; }
        [Serializable] sealed class Report
        {
            public string status = "running", createdAtUtc, unityVersion, graphicsApi, failure;
            public string productionIncludeSha256, localDependencySha256, scalarReferenceSha256;
            public int sampleCount, randomSeed = Seed, rendererFeatures = 0, qualifiedNativeMask = 0;
            public float maximumAllowedAbsoluteError = Tolerance;
            public string scope = "Installed Standard PS3665 / Hair PS3669 complete supplied MatCap stage: conditional groups, five decoded-region table rows, native masks/Hair transparency, view/refraction/time UV and sampled-RGBA blending. Production Prepare, Finish and combined Evaluate run directly in the compute fixture. No texture array, native sampler, author-slot conversion, table/time/head producer, Renderer Feature or captured-build/full-lighting parity is qualified.";
            public string availability = "Required post1 always includes explicit variant/global/Hair/A/mask flags; Hair adds16 even when disabled; outer enabled adds tables2; active layer<50 adds viewTime4/sample8. Prepare defers missing sample8 to Finish. Finish clears8 when callerSampleAvailable=0. Missing inputs precede invalid32 and retain diagnostic RGB/all numeric derived zero. Qualified bits are independently supplied provenance, not auto-promoted by success.";
            public string oracle = "Independent C# contract planning with separately qualified MatCap instruction scalar arithmetic. Fixed replacement/additive/overlay/passthrough/Hair-UV and distinct-row constants are checked without that scalar reference. Inactive source operands may contain NaN and must not be evaluated; used nonfinite inputs and active negative/fractional layers report invalid32.";
            public Coverage coverage = new Coverage();
            public List<Evidence> sources = new List<Evidence>();
            public List<Error> errors = new List<Error>();
        }
        #pragma warning disable 0649
        [Serializable] sealed class NativeMap { public int BlobIndex; public string dxbcSha256; }
        #pragma warning restore 0649

        [MenuItem("HoShader/ZZZ/Validate Complete MatCap Stage on GPU")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(), productionIncludeSha256 = Hash(IncludeRoot + "ZZZMatCapStage.hlsl"),
                localDependencySha256 = Hash(IncludeRoot + "ZZZMatCap.hlsl"),
                scalarReferenceSha256 = Hash("D:/Unity_Fork/HoShader/Tests~/ZZZ_URP/Editor/Source~/ZZZMatCapChecks.cs") };
            try
            {
                Require(SystemInfo.supportsComputeShaders, "Compute shaders unavailable.");
                Verify(report, "03665", 3665, "746cc55f9b3b2d4de72e42d12eaea862d9ba8cc7ea6c6500d1587a76c0ed5a78",
                    "f8962395c4268c15fa2b9c46abfc21bd4142ecbd19171e7425d06a5726b84b4d");
                Verify(report, "03669", 3669, "0d1eb23e4422e55bd66e52b1a2c373b383740fadde882eb69937d4550f172b82",
                    "467c4e0365fdf059ecfe67092492aba86f72270b6edfb0ada9af773b009cbe40");
                string fixture = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ComputeAsset);
                Require(File.ReadAllText(fixture).Contains("#include \"" + IncludeAsset + "\""), "GPU fixture must include the production stage.");
                AssetDatabase.ImportAsset(ComputeAsset, ImportAssetOptions.ForceSynchronousImport);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputeAsset);
                Require(compute, "MatCap stage compute fixture is missing.");
                Require(Marshal.SizeOf<Input>() == 544 && Marshal.SizeOf<Output>() == 224, "MatCap stage buffer stride differs.");
                var inputs = BuildSamples(); report.sampleCount = inputs.Length;
                var actual = new Output[inputs.Length];
                using (var source = new ComputeBuffer(inputs.Length, 544))
                using (var target = new ComputeBuffer(inputs.Length, 224))
                {
                    int kernel = compute.FindKernel("ValidateMatCapStage"); source.SetData(inputs);
                    compute.SetInt("_MatCapStageCount", inputs.Length);
                    compute.SetBuffer(kernel, "_MatCapStageInputs", source); compute.SetBuffer(kernel, "_MatCapStageOutputs", target);
                    compute.Dispatch(kernel, (inputs.Length + 63) / 64, 1, 1); target.GetData(actual);
                }
                var errors = new[] { New("Prepared post/color/burst"), New("Prepared view/refraction/time UV"), New("Prepared masks/Hair/ready"),
                    New("Exact conditional Prepare availability and provenance"), New("Final sampled blend and masks"), New("Exact Finish availability/provenance/state"),
                    New("Combined entry equals separate Prepare/Finish"), New("Independent source constant sentinels"), New("Diagnostic empty-derived initialization") };
                for (int i = 0; i < inputs.Length; i++)
                {
                    Output expected = Reference(inputs[i]); Measure(inputs[i], expected, report.coverage);
                    Compare(inputs[i], actual[i], expected, i, errors);
                }
                foreach (var error in errors)
                {
                    error.passed = error.nonFinite == 0 && error.exactMismatches == 0 && error.maximumAbsoluteError <= Tolerance;
                    report.errors.Add(error);
                }
                Require(report.coverage.evaluated > 3000 && report.coverage.missing > 0 && report.coverage.invalid > 0
                    && report.coverage.region0 > 0 && report.coverage.region1 > 0 && report.coverage.region2 > 0
                    && report.coverage.region3 > 0 && report.coverage.region4 > 0 && report.coverage.fixedConstants >= 12,
                    "MatCap stage coverage is incomplete.");
                Require(errors.All(e => e.passed), "MatCap stage differs from the independent contract/instruction oracle.");
                report.status = "passed-matcap-stage-gpu-numeric-validation";
            }
            catch (Exception exception) { report.status = "failed"; report.failure = exception.ToString(); throw; }
            finally { Directory.CreateDirectory(Path.GetDirectoryName(ReportPath)); File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true)); }
            Debug.Log("ZZZ_MATCAP_STAGE_GPU " + report.status + " samples=" + report.sampleCount);
        }

        static Input[] BuildSamples()
        {
            var random = new System.Random(Seed); var samples = new List<Input>(Count);
            // Every caller/provided/provenance combination under each conditional
            // resource requirement, including missing8 deferred until Finish.
            for (int gate = 0; gate < 5; gate++) for (int hair = 0; hair < 2; hair++)
            for (int provided = 0; provided < 32; provided++) foreach (int qualified in new[] { 0, 31 })
            {
                var a = RandomInput(random); a.controls.z = hair; a.flags = new Vector4(provided, qualified, provided % 3 == 0 ? 0 : 1, 0);
                if (gate == 0) a.controls.x = 0;
                if (gate == 1) a.controls.y = Previous(.5f);
                SetSelectedLayer(ref a, gate == 2 ? 50 : gate == 3 ? 100 : 3); samples.Add(a);
            }
            foreach (float variant in Boundary(.5f)) foreach (float global in Boundary(.5f))
            foreach (float hair in Boundary(.5f)) foreach (float layer in new[] { -1f, 0f, .5f, 49f, Previous(50f), 50f, Adjacent(50f), 100f })
            {
                var a = RandomInput(random); a.controls = new Vector4(variant, global, hair, a.controls.w); SetSelectedLayer(ref a, layer);
                a.flags.w = 20; samples.Add(a);
            }
            foreach (float emission in Boundary(.5f)) foreach (float maskFlag in Boundary(.5f))
            foreach (float mask in new[] { -1f, 0f, Previous(.2f), .2f, Adjacent(.2f), 1f, 2f })
            foreach (float mode in Boundary(.5f).Concat(Boundary(1.5f)))
            {
                var a = RandomInput(random); a.auxiliaryEmission.z = mask; a.auxiliaryEmission.w = emission;
                a.normalMask.w = maskFlag; SetSelectedBlend(ref a, mode); a.flags.w = 21; samples.Add(a);
            }
            foreach (float refract in Boundary(.5f)) foreach (float timeFlag in Boundary(.5f))
            foreach (float alpha in new[] { -1f, 0f, .2f, 1f, 2f })
            {
                var a = RandomInput(random); a.controls.z = 1; a.rawTime.z = timeFlag;
                a.auxiliaryEmission.x = alpha; SetSelectedRefract(ref a, refract); a.flags.w = 22; samples.Add(a);
            }
            // Used values rejected; unused values remain legal under explicit
            // disabled/refraction/time/Hair/row contracts. Missing always wins.
            for (int domain = 0; domain < 22; domain++)
            {
                var a = RandomInput(random); a.flags.w = 30;
                if (domain == 0) a.post.x = float.NaN;
                if (domain == 1) a.auxiliaryEmission.x = float.NaN;
                if (domain == 2) a.controls.y = float.NaN;
                if (domain == 3) a.normalMask.w = float.PositiveInfinity;
                if (domain == 4) { a.controls.z = 1; a.hairViewTimeB.x = float.NaN; }
                if (domain == 5) { a.controls.z = 1; a.head0.x = float.PositiveInfinity; }
                if (domain == 6) a.controls.w = 5;
                if (domain == 7) SetSelectedLayer(ref a, float.NaN);
                if (domain == 8) SetSelectedLayer(ref a, -.5f);
                if (domain == 9) SetSelectedLayer(ref a, .25f);
                if (domain == 10) { a.normalMask.x = a.normalMask.y = a.normalMask.z = 0; }
                if (domain == 11) a.viewX.y = float.NaN;
                if (domain == 12) { a.rawTime.z = 1; a.rawTime.w = float.NaN; }
                if (domain == 13) { a.rawTime.z = 0; a.hairViewTimeB.w = float.NaN; }
                if (domain == 14) { SetSelectedRefract(ref a, 1); a.rawTime.x = float.NaN; }
                if (domain == 15) a.sample.z = float.NaN;
                if (domain == 16) { SetSelectedRefract(ref a, 1); SetSelectedDepth(ref a, float.PositiveInfinity); }
                if (domain == 17) a.rawTime.z = float.NaN;
                if (domain == 18)
                {
                    a.controls.z = 1; a.hairViewTimeB.x = float.MaxValue;
                }
                if (domain == 19)
                {
                    a.rawTime.z = 1; a.rawTime.w = float.MaxValue;
                    int row = (int)a.controls.w; Vector4 layer = TableRow(a, 2, row); layer.w = float.MaxValue;
                    SetTableRow(ref a, row, TableRow(a, 0, row), TableRow(a, 1, row), layer, TableRow(a, 3, row));
                }
                if (domain == 20)
                {
                    int row = (int)a.controls.w;
                    SetTableRow(ref a, row, Vector4.zero, new Vector4(float.MaxValue, 1, 1, 0),
                        new Vector4(2, 2, 1, 0), new Vector4(0, 1, 0, 0));
                    a.sample = new Vector4(2, 1, 1, 1); a.normalMask.w = 0;
                }
                if (domain == 21)
                {
                    a.flags.x = 23; a.sample.x = float.NaN; // Explicit missing8 wins over a bad sample.
                }
                samples.Add(a);
                var missing = a; missing.flags.x = 0; missing.flags.w = 31; samples.Add(missing);
            }
            for (int unused = 0; unused < 8; unused++)
            {
                var a = RandomInput(random); a.flags.w = 32;
                if (unused == 0) { a.controls.x = 0; a.controls.w = 99; a.normalMask.x = float.NaN; a.sample = Nan(); }
                if (unused == 1) { a.controls.y = 0; a.normalMask.x = float.NaN; a.rawTime.z = float.NaN; }
                if (unused == 2)
                {
                    int row = (int)a.controls.w;
                    SetTableRow(ref a, row, Nan(), Nan(), new Vector4(50.5f, float.NaN, float.NaN, float.NaN), Nan());
                    a.sample = Nan(); a.viewX = Nan();
                }
                if (unused == 3) { SetSelectedLayer(ref a, 100); a.sample = Nan(); a.head0 = Nan(); a.controls.z = 0; }
                if (unused == 4) { a.controls.z = 0; a.head0 = a.head1 = Nan(); a.hairViewTimeB.x = float.NaN; }
                if (unused == 5) { SetSelectedRefract(ref a, .5f); a.refract0 = a.refract1 = a.refract2 = a.refract3 = a.refract4 = Nan(); a.rawTime.x = float.NaN; SetSelectedDepth(ref a, float.NaN); }
                if (unused == 6) { a.rawTime.z = 1; a.hairViewTimeB.w = float.NaN; }
                if (unused == 7) { a.rawTime.z = .5f; a.rawTime.w = float.NaN; }
                samples.Add(a);
            }
            // Nonselected table rows are not operands of the native material.
            for (int region = 0; region < 5; region++)
            {
                var a = ConstantInput(random); a.controls.w = region; a.flags.w = 8;
                for (int row = 0; row < 5; row++)
                {
                    SetTableRow(ref a, row, new Vector4(1, 1, 0, 0), new Vector4(row + .125f, row + .25f, row + .375f, float.NaN),
                        new Vector4(row, 1, 1, 0), Vector4.zero);
                }
                for (int row = 0; row < 5; row++) if (row != region) SetTableRow(ref a, row, Nan(), Nan(), Nan(), Nan());
                samples.Add(a);
            }
            for (int sentinel = 1; sentinel <= 7; sentinel++)
            {
                var a = ConstantInput(random); a.flags.w = sentinel;
                if (sentinel == 1) { a.controls.x = 0; a.sample = Nan(); a.flags.x = 1; a.flags.z = 0; }
                if (sentinel == 2 || sentinel == 3)
                {
                    a.post = new Vector4(.2f, .4f, .8f, 0); a.sample = new Vector4(.25f, .5f, 1, .25f);
                    SetTableRow(ref a, 0, Vector4.zero, new Vector4(2, 1, .5f, 0), new Vector4(3, 2, 1, 0), new Vector4(0, sentinel == 2 ? 0 : 1, 0, 0));
                }
                if (sentinel == 4)
                {
                    a.post = new Vector4(.25f, .5f, .75f, 0); a.sample = new Vector4(.25f, .5f, .75f, 1);
                    SetTableRow(ref a, 0, Vector4.zero, Vector4.one, new Vector4(3, 1, 1, 0), new Vector4(0, 2, 0, 0));
                }
                if (sentinel == 5) { a.normalMask.w = 1; a.auxiliaryEmission.z = 0; a.auxiliaryEmission.w = 0; }
                if (sentinel == 6 || sentinel == 7)
                {
                    a.controls.z = 1; a.auxiliaryEmission.x = 0; a.hairViewTimeB = new Vector4(sentinel == 6 ? 1 : 0, 0, 0, 2);
                    a.head0 = a.head1 = new Vector4(1, 0, 0, 0); a.rawTime = new Vector4(.2f, .3f, 0, -3);
                    SetTableRow(ref a, 0, new Vector4(2, 3, 4, 5), Vector4.one, new Vector4(3, 1, 1, .1f), new Vector4(-.2f, 0, 1, 7));
                }
                samples.Add(a);
            }
            while (samples.Count < Count)
            {
                var a = RandomInput(random);
                if (samples.Count % 5 == 0) a.flags.x = random.Next(32);
                if (samples.Count % 11 == 0) a.controls.x = 0;
                if (samples.Count % 17 == 0) SetSelectedLayer(ref a, 100);
                samples.Add(a);
            }
            Require(samples.Count == Count, "Too many fixed MatCap stage cases."); return samples.ToArray();
        }

        static Input RandomInput(System.Random r)
        {
            Vector4 normal = Unit(r); if (r.Next(7) == 0) normal *= 1.7f;
            var a = new Input { diagnostic = V(r, -.2f, 1.1f), post = V(r, -.3f, 1.7f),
                controls = new Vector4(1, 1, r.Next(2), r.Next(5)), auxiliaryEmission = V(r, -.3f, 1.3f),
                normalMask = new Vector4(normal.x, normal.y, normal.z, Next(r, 0, 1)), viewX = V(r, -1.5f, 1.5f),
                viewY = V(r, -1.5f, 1.5f), viewZ = V(r, -1.5f, 1.5f), rawTime = new Vector4(Next(r, -2, 2), Next(r, -2, 2), r.Next(2), Next(r, -10, 10)),
                hairViewTimeB = new Vector4(Next(r, -2, 2), Next(r, -2, 2), Next(r, -2, 2), Next(r, -10, 10)),
                head0 = V(r, -1, 1), head1 = V(r, -1, 1), flags = new Vector4(31, r.Next(2) == 0 ? 0 : 31, 1, 0), sample = V(r, -.2f, 1.5f) };
            for (int row = 0; row < 5; row++) SetTableRow(ref a, row, V(r, -2, 2), V(r, -.2f, 1.5f),
                new Vector4(row + 1, Next(r, -.2f, 2), Next(r, -.2f, 2), Next(r, -.7f, .7f)),
                new Vector4(Next(r, -.7f, .7f), Next(r, -.3f, 2.3f), r.Next(2), Next(r, -2, 2)));
            return a;
        }
        static Input ConstantInput(System.Random r)
        {
            var a = RandomInput(r); a.controls = new Vector4(1, 1, 0, 0); a.normalMask = new Vector4(0, 0, 1, 0);
            a.auxiliaryEmission = new Vector4(.3f, 0, .7f, 0); a.flags = new Vector4(31, 0, 1, 0);
            a.viewX = new Vector4(1, 0, 0, 0); a.viewY = new Vector4(0, 1, 0, 0); a.viewZ = Vector4.zero;
            a.rawTime = new Vector4(0, 0, 0, 0); a.hairViewTimeB = new Vector4(1, 0, 0, 0); a.sample = Vector4.one;
            for (int i = 0; i < 5; i++) SetTableRow(ref a, i, new Vector4(1, 1, 0, 0), Vector4.one, new Vector4(i, 1, 1, 0), Vector4.zero);
            return a;
        }

        // A contract planner, rather than a line-for-line shader guard copy:
        // resolve required groups in two phases, validate only declared operands,
        // then construct an old scalar case for independent arithmetic.
        internal static Output Reference(Input x)
        {
            bool hair = x.controls.z > .5f, outer = x.controls.x > .5f && x.controls.y >= .5f;
            int provided = (int)x.flags.x & 31, qualified = (int)x.flags.y & 31;
            int required = 1 | (hair ? 16 : 0) | (outer ? 2 : 0);
            var p = new Prepared { required = required, provided = provided, qualified = qualified,
                post = XYZ(x.diagnostic), missing = required & ~provided, unqualified = required & ~(qualified & provided) };
            if (p.missing != 0) return FinishReference(x, p);
            if (!Finite(XYZ(x.post)) || !Finite(XYZ(x.auxiliaryEmission)) || !Finite(x.auxiliaryEmission.w)
                || !Finite(x.normalMask.w) || !Finite(XYZ(x.controls)))
            { p.invalid = 32; return FinishReference(x, p); }
            Vector3 hairDirection = Vector3.zero;
            if (hair)
            {
                Vector3 delta = XYZ(x.hairViewTimeB); float squared = Dot(delta, delta);
                if (!Finite(delta) || !Finite(squared) || !Finite(XYZ(x.head0)) || !Finite(XYZ(x.head1)))
                { p.invalid = 32; return FinishReference(x, p); }
                hairDirection = delta * (1f / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, squared)));
            }
            Vector4 row = Vector4.zero, blend = Vector4.zero, refract = Vector4.zero, tint = Vector4.zero;
            if (outer)
            {
                if ((uint)x.controls.w > 4u) { p.invalid = 32; return FinishReference(x, p); }
                row = TableRow(x, 2, (int)x.controls.w);
                if (!Finite(row.x)) { p.invalid = 32; return FinishReference(x, p); }
                p.sampleRequired = row.x < 50 ? 1 : 0;
                if (p.sampleRequired != 0)
                {
                    p.required |= 12; p.missing = (p.required & ~8) & ~provided; p.unqualified = p.required & ~(qualified & provided);
                    if (p.missing != 0) return FinishReference(x, p);
                    blend = TableRow(x, 3, (int)x.controls.w); refract = TableRow(x, 0, (int)x.controls.w); tint = TableRow(x, 1, (int)x.controls.w);
                    bool goodLayer = row.x >= 0 && (float)Math.Floor(row.x) == row.x;
                    bool usedView = Finite(XYZ(x.normalMask)) && Dot(XYZ(x.normalMask), XYZ(x.normalMask)) > 0
                        && Finite(Dot(XYZ(x.normalMask), XYZ(x.normalMask))) && Finite(XY(x.viewX)) && Finite(XY(x.viewY)) && Finite(XY(x.viewZ));
                    bool usedTime = Finite(x.rawTime.z) && Finite(x.rawTime.z > .5f ? x.rawTime.w : x.hairViewTimeB.w);
                    bool usedTables = Finite(new Vector3(row.y, row.z, row.w)) && Finite(XYZ(blend)) && Finite(XYZ(tint));
                    bool usedRefraction = blend.z <= .5f || (Finite(blend.w) && Finite(refract) && Finite(XY(x.rawTime)));
                    if (!goodLayer || !usedView || !usedTime || !usedTables || !usedRefraction)
                    { p.invalid = 32; return FinishReference(x, p); }
                }
            }
            // Unused old-oracle operands are neutralized locally. This does not
            // repair a stage input: its active operand contract was checked above.
            var local = new Scalar.Input { auxiliaryAndEmission = x.auxiliaryEmission,
                flags = new Vector4(x.normalMask.w, p.sampleRequired != 0 ? blend.z : 0, p.sampleRequired != 0 ? x.rawTime.z : 0, hair ? 1 : 0),
                normal = p.sampleRequired != 0 ? x.normalMask : new Vector4(0, 0, 1, 0),
                viewX = p.sampleRequired != 0 ? x.viewX : Vector4.zero, viewY = p.sampleRequired != 0 ? x.viewY : Vector4.zero,
                viewZ = p.sampleRequired != 0 ? x.viewZ : Vector4.zero,
                uvAndSpeed = p.sampleRequired != 0 ? new Vector4(blend.z > .5f ? x.rawTime.x : 0, blend.z > .5f ? x.rawTime.y : 0, row.w, blend.x) : Vector4.zero,
                refractST = p.sampleRequired != 0 && blend.z > .5f ? refract : Vector4.zero,
                depthAndTime = p.sampleRequired != 0 ? new Vector4(blend.z > .5f ? blend.w : 0, x.rawTime.z > .5f ? x.rawTime.w : 0, x.rawTime.z > .5f ? 0 : x.hairViewTimeB.w, 0) : Vector4.zero,
                albedoAndMode = new Vector4(x.post.x, x.post.y, x.post.z, p.sampleRequired != 0 ? blend.y : 0),
                sample = Finite(x.sample) ? x.sample : Vector4.zero,
                tintAndColorBurst = p.sampleRequired != 0 ? new Vector4(tint.x, tint.y, tint.z, row.y) : Vector4.zero,
                alphaAndGate = new Vector4(p.sampleRequired != 0 ? row.z : 0, x.controls.y, row.x, 0),
                hairView = new Vector4(hairDirection.x, hairDirection.y, hairDirection.z, 0),
                hairBasisA = hair ? x.head0 : Vector4.zero, hairBasisB = hair ? x.head1 : Vector4.zero };
            Scalar.Output arithmetic = Scalar.Reference(local);
            float effective = hair ? arithmetic.uv.z : arithmetic.masksAndGate.x;
            Vector2 uv = p.sampleRequired != 0 ? new Vector2(arithmetic.uv.x, arithmetic.uv.y) : Vector2.zero;
            if (!Finite(effective) || !Finite(uv)) { p.invalid = 32; return FinishReference(x, p); }
            p.effective = effective; p.mask = arithmetic.masksAndGate.y; p.emission = arithmetic.masksAndGate.z; p.uv = uv;
            p.post = XYZ(x.post); p.tint = XYZ(tint); p.layer = row.x;
            p.colorBurst = p.sampleRequired != 0 ? row.y : 0; p.alphaBurst = p.sampleRequired != 0 ? row.z : 0;
            p.blend = blend.y; p.ready = 1;
            p.color = XYZ(arithmetic.blended);
            return FinishReference(x, p);
        }
        struct Prepared
        {
            public Vector3 post, tint, color;
            public Vector2 uv;
            public float layer, colorBurst, alphaBurst, blend, effective, mask, emission;
            public int required, provided, qualified, missing, unqualified, invalid, ready, sampleRequired;
        }
        static Output FinishReference(Input x, Prepared p)
        {
            var r = new Output { preparedColorLayer = new Vector4(p.post.x, p.post.y, p.post.z, p.layer),
                preparedTintBurst = new Vector4(p.tint.x, p.tint.y, p.tint.z, p.colorBurst),
                preparedUvBlend = new Vector4(p.uv.x, p.uv.y, p.alphaBurst, p.blend),
                preparedMasksReady = new Vector4(p.effective, p.mask, p.emission, p.ready),
                preparedRequirements = new Vector4(p.required, p.provided, p.qualified, p.sampleRequired),
                preparedStatus = new Vector4(p.missing, p.unqualified, p.invalid, 0),
                colorEffective = new Vector4(x.diagnostic.x, x.diagnostic.y, x.diagnostic.z, 0),
                emissionFlags = new Vector4(0, 0, p.sampleRequired, 0) };
            int effectiveProvided = p.provided; if ((uint)x.flags.z == 0) effectiveProvided &= ~8;
            int missing = p.required & ~effectiveProvided, unqualified = p.required & ~(p.qualified & effectiveProvided);
            r.finalStatus = new Vector4(p.required, missing, unqualified, 0);
            if (missing == 0)
            {
                r.finalStatus.w = p.invalid;
                if (p.ready != 0 && p.invalid == 0)
                {
                    Vector3 color = p.sampleRequired != 0 ? p.color : p.post;
                    bool validSample = p.sampleRequired == 0 || Finite(x.sample);
                    if (!validSample || !Finite(color)) r.finalStatus.w = 32;
                    else
                    {
                        r.colorEffective = new Vector4(color.x, color.y, color.z, p.effective);
                        r.uvLayerMask = new Vector4(p.uv.x, p.uv.y, p.layer, p.mask);
                        r.emissionFlags = new Vector4(p.emission, 1, p.sampleRequired, p.sampleRequired);
                    }
                }
            }
            r.combinedColorEffective = r.colorEffective; r.combinedUvLayerMask = r.uvLayerMask;
            r.combinedEmissionFlags = r.emissionFlags; r.combinedStatus = r.finalStatus; return r;
        }

        static void Compare(Input input, Output a, Output b, int index, Error[] e)
        {
            Add4(e[0], a.preparedColorLayer, b.preparedColorLayer, index); Add4(e[0], a.preparedTintBurst, b.preparedTintBurst, index);
            Add4(e[1], a.preparedUvBlend, b.preparedUvBlend, index); Add4(e[2], a.preparedMasksReady, b.preparedMasksReady, index);
            Add(e[3], a.preparedMasksReady.w, b.preparedMasksReady.w, index, true);
            Add4(e[3], a.preparedRequirements, b.preparedRequirements, index, true); Add4(e[3], a.preparedStatus, b.preparedStatus, index, true);
            Add4(e[4], a.colorEffective, b.colorEffective, index); Add4(e[4], a.uvLayerMask, b.uvLayerMask, index);
            Add4(e[4], a.emissionFlags, b.emissionFlags, index); Add4(e[5], a.finalStatus, b.finalStatus, index, true);
            for (int c = 1; c < 4; c++) Add(e[5], a.emissionFlags[c], b.emissionFlags[c], index, true);
            Add4(e[6], a.combinedColorEffective, a.colorEffective, index, true); Add4(e[6], a.combinedUvLayerMask, a.uvLayerMask, index, true);
            Add4(e[6], a.combinedEmissionFlags, a.emissionFlags, index, true); Add4(e[6], a.combinedStatus, a.finalStatus, index, true);
            int sentinel = (int)input.flags.w;
            if (sentinel == 1 || sentinel == 5) Add3(e[7], a.colorEffective, XYZ(input.post), index, true);
            if (sentinel == 2) Add3(e[7], a.colorEffective, new Vector3(.4f, .55f, .85f), index);
            if (sentinel == 3) Add3(e[7], a.colorEffective, new Vector3(.45f, .65f, 1.05f), index);
            if (sentinel == 4) Add3(e[7], a.colorEffective, new Vector3(0, .5f, 1), index);
            if (sentinel == 5) Add(e[7], a.emissionFlags.w, 1, index, true);
            if (sentinel == 6) { Add(e[7], a.colorEffective.w, 0, index, true); Add(e[7], a.uvLayerMask.x, 4.6f, index); Add(e[7], a.uvLayerMask.y, 5.5f, index); }
            if (sentinel == 7) { Add(e[7], a.colorEffective.w, 1, index, true); Add(e[7], a.uvLayerMask.x, 8.1f, index); Add(e[7], a.uvLayerMask.y, 9, index); }
            if (sentinel == 8) { float row = input.controls.w; Add3(e[7], a.colorEffective, new Vector3(row + .125f, row + .25f, row + .375f), index); Add(e[7], a.uvLayerMask.z, row, index, true); }
            if (b.emissionFlags.y == 0)
            {
                Add3(e[8], a.colorEffective, XYZ(input.diagnostic), index, true); Add(e[8], a.colorEffective.w, 0, index, true);
                Add4(e[8], a.uvLayerMask, Vector4.zero, index, true);
                Add(e[8], a.emissionFlags.x, 0, index, true); Add(e[8], a.emissionFlags.w, 0, index, true);
            }
        }
        static void Measure(Input x, Output expected, Coverage c)
        {
            bool outer = x.controls.x > .5f && x.controls.y >= .5f;
            if (!outer) c.outerOff++; if (x.controls.x <= .5f) c.variantOff++; if (x.controls.y < .5f) c.globalOff++;
            if (x.controls.z > .5f) c.hair++; else c.standard++;
            int region = (int)x.controls.w; if (region >= 0 && region < 5)
            {
                float layer = TableRow(x, 2, region).x; if (layer == 50) c.layer50++; if (layer == 100) c.layer100++;
                if (layer >= 50 && layer != (float)Math.Floor(layer)) c.fractionalInactive++;
                if (region == 0) c.region0++; if (region == 1) c.region1++; if (region == 2) c.region2++; if (region == 3) c.region3++; if (region == 4) c.region4++;
            }
            if (expected.emissionFlags.z != 0) c.sampleRequested++; else c.sampleNotRequested++;
            if (expected.finalStatus.y != 0) c.missing++; if (expected.finalStatus.w == 32) c.invalid++;
            if (expected.emissionFlags.y == 1) c.evaluated++; if (x.flags.y == 0) c.qualifiedZero++; if (x.flags.y == 31) c.qualifiedFull++;
            if (x.flags.z == 0) c.callerMissing++; if (x.flags.w == 31) c.missingBeforeInvalid++; if (x.flags.w == 30) c.usedNan++;
            if (x.flags.w == 32) c.unusedNan++; if (expected.preparedStatus.z == 32 && region >= 0 && region < 5 && TableRow(x, 2, region).x < 0) c.invalidLayer++;
            if (x.flags.w == 7) c.zeroHairView++; if (Dot(XYZ(x.normalMask), XYZ(x.normalMask)) > 1.1f) c.nonUnitNormal++;
            if (x.rawTime.w < 0 || x.hairViewTimeB.w < 0) c.negativeTime++;
            if (x.flags.w == 20) c.flagBoundary++; if (x.flags.w == 21) { c.maskBoundary++; c.blendBoundary++; }
            if (x.flags.w == 22) { c.refractionBoundary++; c.timeBoundary++; }
            if (x.flags.w == 8) c.rowSentinels++; if (x.flags.w >= 1 && x.flags.w <= 8) c.fixedConstants++;
        }
        static Vector4 TableRow(Input x, int table, int row)
        {
            if (table == 0) return new[] { x.refract0, x.refract1, x.refract2, x.refract3, x.refract4 }[row];
            if (table == 1) return new[] { x.tint0, x.tint1, x.tint2, x.tint3, x.tint4 }[row];
            if (table == 2) return new[] { x.layer0, x.layer1, x.layer2, x.layer3, x.layer4 }[row];
            return new[] { x.blend0, x.blend1, x.blend2, x.blend3, x.blend4 }[row];
        }
        static void SetTableRow(ref Input x, int row, Vector4 refract, Vector4 tint, Vector4 layer, Vector4 blend)
        {
            if (row == 0) { x.refract0 = refract; x.tint0 = tint; x.layer0 = layer; x.blend0 = blend; }
            if (row == 1) { x.refract1 = refract; x.tint1 = tint; x.layer1 = layer; x.blend1 = blend; }
            if (row == 2) { x.refract2 = refract; x.tint2 = tint; x.layer2 = layer; x.blend2 = blend; }
            if (row == 3) { x.refract3 = refract; x.tint3 = tint; x.layer3 = layer; x.blend3 = blend; }
            if (row == 4) { x.refract4 = refract; x.tint4 = tint; x.layer4 = layer; x.blend4 = blend; }
        }
        static void SetSelectedLayer(ref Input x, float value) { int i = (int)x.controls.w; Vector4 a = TableRow(x, 2, i); a.x = value; SetTableRow(ref x, i, TableRow(x, 0, i), TableRow(x, 1, i), a, TableRow(x, 3, i)); }
        static void SetSelectedBlend(ref Input x, float value) { int i = (int)x.controls.w; Vector4 a = TableRow(x, 3, i); a.y = value; SetTableRow(ref x, i, TableRow(x, 0, i), TableRow(x, 1, i), TableRow(x, 2, i), a); }
        static void SetSelectedRefract(ref Input x, float value) { int i = (int)x.controls.w; Vector4 a = TableRow(x, 3, i); a.z = value; SetTableRow(ref x, i, TableRow(x, 0, i), TableRow(x, 1, i), TableRow(x, 2, i), a); }
        static void SetSelectedDepth(ref Input x, float value) { int i = (int)x.controls.w; Vector4 a = TableRow(x, 3, i); a.w = value; SetTableRow(ref x, i, TableRow(x, 0, i), TableRow(x, 1, i), TableRow(x, 2, i), a); }
        static bool Finite(float a) => !float.IsNaN(a) && !float.IsInfinity(a);
        static bool Finite(Vector2 a) => Finite(a.x) && Finite(a.y);
        static bool Finite(Vector3 a) => Finite(a.x) && Finite(a.y) && Finite(a.z);
        static bool Finite(Vector4 a) => Finite(XYZ(a)) && Finite(a.w);
        static Vector4 Nan() => new Vector4(float.NaN, float.NaN, float.NaN, float.NaN);
        static Vector2 XY(Vector4 a) => new Vector2(a.x, a.y);
        static Vector3 XYZ(Vector4 a) => new Vector3(a.x, a.y, a.z);
        static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        static Vector4 V(System.Random r, float min, float max) => new Vector4(Next(r, min, max), Next(r, min, max), Next(r, min, max), Next(r, min, max));
        static Vector4 Unit(System.Random r) { Vector3 a = XYZ(V(r, -1, 1)); if (a.sqrMagnitude < .01f) a.z += 1; a.Normalize(); return new Vector4(a.x, a.y, a.z, 0); }
        static float Next(System.Random r, float min, float max) => min + (max - min) * (float)r.NextDouble();
        static float Previous(float a) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(a) - 1);
        static float Adjacent(float a) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(a) + 1);
        static float[] Boundary(float a) => new[] { Previous(a), a, Adjacent(a) };
        static Error New(string name) => new Error { name = name };
        static void Add(Error e, float actual, float expected, int index, bool exact = false)
        {
            e.scalarCount++; if (!Finite(actual) || !Finite(expected)) { e.nonFinite++; return; }
            if (exact && actual != expected) e.exactMismatches++;
            float error = Mathf.Abs(actual - expected); if (error > e.maximumAbsoluteError) { e.maximumAbsoluteError = error; e.maximumErrorSample = index; }
        }
        static void Add4(Error e, Vector4 a, Vector4 b, int index, bool exact = false) { for (int i = 0; i < 4; i++) Add(e, a[i], b[i], index, exact); }
        static void Add3(Error e, Vector4 a, Vector3 b, int index, bool exact = false) { for (int i = 0; i < 3; i++) Add(e, a[i], b[i], index, exact); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        static void Verify(Report report, string suffix, int blob, string dxbc, string mapHash)
        {
            string stem = NativeRoot + NativePrefix + suffix; var metadata = JsonUtility.FromJson<NativeMap>(File.ReadAllText(stem + ".parameters.json"));
            Require(metadata.BlobIndex == blob && metadata.dxbcSha256 == dxbc && Hash(stem + ".dxbc") == dxbc && Hash(stem + ".parameters.json") == mapHash, "Pinned MatCap stage source changed: " + suffix);
            report.sources.Add(new Evidence { program = NativePrefix + suffix, dxbcSha256 = dxbc, parameterMapSha256 = mapHash });
        }
        static string Hash(string path) { using (var s = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant(); }
    }
}
#endif
