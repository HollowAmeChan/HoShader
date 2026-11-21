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
    public static class ZZZStandardLightingChecks
    {
        const string ComputePath = "Assets/ZZZPreview/Validation/ZZZStandardLightingChecks.compute";
        const string IncludePath = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZStandardLighting.hlsl";
        const string IncludeDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZStandardLighting.hlsl";
        const string EvidenceStem = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass02_CharacterToonDeferred_fragment_DX11PixelSM50_03665";
        const string Output = "D:/ZZZ_unpack/work/material-validation/standard-lighting-gpu-report.json";
        const string NativeDxbc = "746cc55f9b3b2d4de72e42d12eaea862d9ba8cc7ea6c6500d1587a76c0ed5a78";
        const string NativeMap = "f8962395c4268c15fa2b9c46abfc21bd4142ecbd19171e7425d06a5726b84b4d";
        const int SampleCount = 8192, Seed = 0x5A7714;

        [StructLayout(LayoutKind.Sequential)] struct Input
        {
            public Vector4 normalAndBias, lightAndVertexWeight, viewAndDistance, rampAndFade,
                maskAndShape, specularSettings, albedoAndMetallic, regionColor, specularColor, regionID;
        }
        [StructLayout(LayoutKind.Sequential)] struct OutputValues
        {
            public Vector4 coordinateAndResponse, rampLower, rampUpper, fadedColor,
                specularColor, diffuseColor, reflectance, regionSelection;
        }
        [Serializable] sealed class Error
        {
            public string name;
            public int scalarCount, maximumErrorSample, nonFiniteGpu, nonFiniteReference, exactMismatches;
            public float maximumAbsoluteError, absoluteErrorLimit;
            public bool passed;
            public void Add(float gpu, float reference, int sample, bool exact = false)
            {
                scalarCount++;
                if (!Finite(gpu)) nonFiniteGpu++;
                if (!Finite(reference)) nonFiniteReference++;
                if (exact && gpu != reference) exactMismatches++;
                float difference = Mathf.Abs(gpu - reference);
                if (difference > maximumAbsoluteError) { maximumAbsoluteError = difference; maximumErrorSample = sample; }
            }
            public void Finish() => passed = nonFiniteGpu == 0 && nonFiniteReference == 0 && exactMismatches == 0
                && maximumAbsoluteError <= absoluteErrorLimit;
        }
        [Serializable] sealed class Coverage
        {
            public int regionBins, materialIDEdges, shapeBelowHalf, shapeAtHalf, shapeAboveHalf,
                rampLowerClamp, rampNearSingularity, zeroSmoothness, fullSmoothness,
                softnessLowerClamp, vertexWeightZero, vertexWeightOne, hdrColors,
                zeroDistance, farDistance, fadeZero, fadeOne, packedParamsZero, packedParamsOne;
        }
        [Serializable] sealed class Report
        {
            public int schemaVersion = 1, sampleCount, seed = Seed;
            public string status = "running", createdAtUtc, graphicsApi, unityVersion, productionInclude = IncludePath,
                productionIncludeSha256, nativeDxbcSha256, nativeParameterMapSha256, failure;
            public string scope = "Pure installed Standard region/diffuse-coordinate/seven-basis/color-fade/specular arithmetic only. External light/entity/actor values are explicit synthetic inputs; no producer, native final lighting or captured-frame pixel parity is qualified.";
            public string finiteDomain = "Nonnegative color/distance, nonzero V+L; ramp smoothness excludes the native s=2/3 singularity. Shapes include exact .5. No native denominator guards are invented.";
            public Coverage coverage = new Coverage();
            public List<Error> errors = new List<Error>();
        }

        [MenuItem("HoShader/ZZZ/Validate Standard Lighting Kernels on GPU")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), graphicsApi = SystemInfo.graphicsDeviceType.ToString(), unityVersion = Application.unityVersion };
            try
            {
                report.productionIncludeSha256 = Hash(IncludeDisk);
                report.nativeDxbcSha256 = Hash(EvidenceStem + ".dxbc");
                report.nativeParameterMapSha256 = Hash(EvidenceStem + ".parameters.json");
                if (report.nativeDxbcSha256 != NativeDxbc || report.nativeParameterMapSha256 != NativeMap)
                    throw new InvalidDataException("The pinned Standard source program/parameter evidence changed.");
                if (!SystemInfo.supportsComputeShaders) throw new NotSupportedException("Compute shaders are required for numeric qualification.");
                string computeDisk = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ComputePath);
                if (!File.ReadAllText(computeDisk).Contains("#include \"" + IncludePath + "\""))
                    throw new InvalidDataException("The validation compute must include the production HLSL.");
                AssetDatabase.ImportAsset(ComputePath, ImportAssetOptions.ForceSynchronousImport);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputePath);
                if (!compute) throw new InvalidDataException("Missing lighting compute validation asset.");
                var samples = Samples(report.coverage);
                report.sampleCount = samples.Length;
                if (Marshal.SizeOf<Input>() != 160 || Marshal.SizeOf<OutputValues>() != 128)
                    throw new InvalidDataException("Lighting compute buffer layout changed.");
                var output = new OutputValues[samples.Length];
                using (var inputBuffer = new ComputeBuffer(samples.Length, 160))
                using (var outputBuffer = new ComputeBuffer(samples.Length, 128))
                {
                    inputBuffer.SetData(samples);
                    int kernel = compute.FindKernel("ValidateStandardLighting");
                    compute.SetInt("_LightingCount", samples.Length);
                    compute.SetBuffer(kernel, "_LightingInputs", inputBuffer);
                    compute.SetBuffer(kernel, "_LightingOutputs", outputBuffer);
                    compute.Dispatch(kernel, (samples.Length + 63) / 64, 1, 1);
                    outputBuffer.GetData(output);
                }
                var coordinate = NewError("Vertex-controlled NdotL and diffuse coordinate", .00005f);
                var ramp = NewError("Seven diffuse basis weights", .00005f);
                var fade = NewError("Regional shadow/shallow color distance adjustment", .00005f);
                var material = NewError("Diffuse and metallic reflectance colors", .00005f);
                var shape = NewError("Strict highlight-shape mask", .0001f);
                var response = NewError("Native local specular response", .001f);
                var color = NewError("Native local HDR specular color", .003f);
                var region = NewError("Exact five-region property selection", 0f);
                for (int index = 0; index < samples.Length; index++)
                {
                    var expected = Reference(samples[index]); var actual = output[index];
                    coordinate.Add(actual.coordinateAndResponse.x, expected.coordinateAndResponse.x, index);
                    coordinate.Add(actual.coordinateAndResponse.y, expected.coordinateAndResponse.y, index);
                    shape.Add(actual.coordinateAndResponse.z, expected.coordinateAndResponse.z, index);
                    response.Add(actual.coordinateAndResponse.w, expected.coordinateAndResponse.w, index);
                    Compare(ramp, actual.rampLower, expected.rampLower, 4, index);
                    Compare(ramp, actual.rampUpper, expected.rampUpper, 3, index);
                    Compare(fade, actual.fadedColor, expected.fadedColor, 3, index);
                    Compare(material, actual.diffuseColor, expected.diffuseColor, 3, index);
                    Compare(material, actual.reflectance, expected.reflectance, 3, index);
                    Compare(color, actual.specularColor, expected.specularColor, 3, index);
                    for (int component = 0; component < 4; component++) region.Add(actual.regionSelection[component], expected.regionSelection[component], index, true);
                }
                report.errors.AddRange(new[] { coordinate, ramp, fade, material, shape, response, color, region });
                foreach (var error in report.errors) error.Finish();
                report.status = report.errors.All(error => error.passed) ? "passed-standard-lighting-gpu-numeric-validation" : "failed-standard-lighting-numeric-comparison";
                if (report.status != "passed-standard-lighting-gpu-numeric-validation")
                    throw new InvalidDataException("One or more lighting kernels failed their independent scalar reference.");
            }
            catch (Exception error) { report.failure = error.ToString(); if (report.status == "running") report.status = "failed"; throw; }
            finally
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Output));
                File.WriteAllText(Output, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_STANDARD_LIGHTING_GPU " + report.status + " samples=" + report.sampleCount);
        }

        static Error NewError(string name, float limit) => new Error { name = name, absoluteErrorLimit = limit };
        static void Compare(Error error, Vector4 actual, Vector4 expected, int count, int sample)
        { for (int index = 0; index < count; index++) error.Add(actual[index], expected[index], sample); }

        static Input[] Samples(Coverage coverage)
        {
            var samples = new List<Input>(SampleCount);
            var random = new System.Random(Seed);
            float[] shapes = { .49999997f, .5f, .50000006f, 0f, 1f };
            float[] smoothnesses = { -1f, 0f, .000001f, .00001f, .05f, .1f, .2f, .4f, .65f, .666f, .667f, .8f, 1f };
            float[] ids = { -.1f, 0f, .1f, .19999999f, .2f, .20000002f, .3f, .39999998f, .4f, .40000004f,
                .5f, .59999996f, .6f, .60000008f, .7f, .79999995f, .8f, .80000007f, .9f, 1f, 1.1f };
            foreach (float smoothness in smoothnesses)
            {
                float[] boundaries = { -1f, -1f / 3f - smoothness, smoothness * .5f - 1f / 3f,
                    1f / 3f - smoothness * .5f, 1f / 3f + 1.5f * smoothness, 1f + .5f * smoothness,
                    -.333299994f - .5f * smoothness, -.333299994f + .5f * smoothness,
                    .333299994f - .5f * smoothness, .333299994f + .5f * smoothness, 0f };
                foreach (float boundary in boundaries)
                foreach (float coordinate in new[] { Neighbor(boundary, false), boundary, Neighbor(boundary, true) })
                foreach (float shape in shapes)
                {
                    var input = RandomInput(random, samples.Count);
                    // NdotL and its vertex adjustment are exactly zero, isolating q boundaries.
                    input.normalAndBias = new Vector4(0f, 1f, 0f, coordinate * .5f);
                    input.lightAndVertexWeight = new Vector4(1f, 0f, 0f, 1f);
                    input.rampAndFade.x = smoothness;
                    input.maskAndShape.z = shape;
                    input.regionID.x = ids[samples.Count % ids.Length];
                    samples.Add(input);
                }
            }
            while (samples.Count < SampleCount)
            {
                var input = RandomInput(random, samples.Count);
                input.regionID.x = ids[samples.Count % ids.Length];
                samples.Add(input);
            }
            var bins = new HashSet<int>();
            foreach (var sample in samples)
            {
                bins.Add(Region(sample.regionID.x));
                if (new[] { 0f, .2f, .4f, .6f, .8f, 1f }.Any(edge => Mathf.Abs(sample.regionID.x - edge) < .000001f)) coverage.materialIDEdges++;
                if (sample.maskAndShape.z < .5f) coverage.shapeBelowHalf++; else if (sample.maskAndShape.z == .5f) coverage.shapeAtHalf++; else coverage.shapeAboveHalf++;
                if (sample.rampAndFade.x < .00001f) coverage.rampLowerClamp++;
                if (Mathf.Abs(sample.rampAndFade.x - 2f / 3f) < .001f) coverage.rampNearSingularity++;
                if (sample.maskAndShape.y == 0f) coverage.zeroSmoothness++;
                if (sample.maskAndShape.y == 1f) coverage.fullSmoothness++;
                if (sample.maskAndShape.w < .00001f) coverage.softnessLowerClamp++;
                if (sample.lightAndVertexWeight.w == 0f) coverage.vertexWeightZero++;
                if (sample.lightAndVertexWeight.w == 1f) coverage.vertexWeightOne++;
                if (sample.regionColor.x > 1f || sample.specularColor.x > 1f) coverage.hdrColors++;
                if (sample.viewAndDistance.w == 0f) coverage.zeroDistance++;
                if (sample.viewAndDistance.w > 1f / .437249988f) coverage.farDistance++;
                if (sample.rampAndFade.z == 0f) coverage.fadeZero++;
                if (sample.rampAndFade.z == 1f) coverage.fadeOne++;
                if (sample.rampAndFade.y == 0f) coverage.packedParamsZero++;
                if (sample.rampAndFade.y == 1f) coverage.packedParamsOne++;
            }
            coverage.regionBins = bins.Count;
            if (coverage.regionBins != 5 || coverage.shapeAtHalf == 0 || coverage.shapeBelowHalf == 0 || coverage.shapeAboveHalf == 0
                || coverage.rampLowerClamp == 0 || coverage.softnessLowerClamp == 0 || coverage.zeroDistance == 0 || coverage.fullSmoothness == 0)
                throw new InvalidDataException("Lighting fixture branch/region coverage is incomplete.");
            return samples.ToArray();
        }

        static Input RandomInput(System.Random random, int index)
        {
            var normal = Unit(new Vector3(Next(random, -.8f, .8f), Next(random, -.8f, .8f), Next(random, .3f, 1f)));
            var light = Unit(new Vector3(Next(random, -.8f, .8f), Next(random, -.8f, .8f), Next(random, .3f, 1f)));
            var view = Unit(new Vector3(Next(random, -.8f, .8f), Next(random, -.8f, .8f), Next(random, .3f, 1f)));
            float[] edges = { 0f, 1f, .5f, .999f };
            return new Input
            {
                normalAndBias = new Vector4(normal.x, normal.y, normal.z, Next(random, -1f, 1f)),
                lightAndVertexWeight = new Vector4(light.x, light.y, light.z, index % 3 == 0 ? 0f : index % 3 == 1 ? 1f : Next(random, -.5f, 1.5f)),
                viewAndDistance = new Vector4(view.x, view.y, view.z, index % 8 == 0 ? 0f : index % 8 == 1 ? 1f / .437249988f : Next(random, .001f, 20f)),
                rampAndFade = new Vector4(Next(random, .01f, .5f), index % 3 == 0 ? 0f : index % 3 == 1 ? 1f : Next(random, -.2f, 1.2f), index % 3 == 0 ? 0f : index % 3 == 1 ? 1f : Next(random, -.2f, 1.2f), index % 3 == 0 ? 0f : index % 3 == 1 ? .5f : 1f),
                maskAndShape = new Vector4(Next(random, 0f, 1f), edges[index % edges.Length], index % 3 == 0 ? 0f : index % 3 == 1 ? .5f : 1f, index % 11 == 0 ? 0f : index % 11 == 1 ? -.1f : Next(random, .02f, .3f)),
                specularSettings = new Vector4(Next(random, 0f, 2f), index % 3 == 0 ? 0f : index % 3 == 1 ? .01f : .2f, index % 4 == 0 ? 0f : Next(random, .2f, 2f), Next(random, 0f, .5f)),
                albedoAndMetallic = new Vector4(Next(random, 0f, 2f), Next(random, 0f, 2f), Next(random, 0f, 2f), index % 3 == 0 ? 0f : index % 3 == 1 ? 1f : Next(random, 0f, 1f)),
                regionColor = index % 13 == 0 ? Vector4.zero : new Vector4(Next(random, 0f, 4f), Next(random, 0f, 4f), Next(random, 0f, 4f), 0f),
                specularColor = new Vector4(Next(random, 0f, 2f), Next(random, 0f, 2f), Next(random, 0f, 2f), 0f)
            };
        }

        static OutputValues Reference(Input input)
        {
            var n = XYZ(input.normalAndBias); var l = XYZ(input.lightAndVertexWeight); var v = XYZ(input.viewAndDistance);
            float ndotl = Dot(n, l);
            float vertical = Mathf.Min(1f, 3f * l.y);
            vertical = -vertical * .5f + n.y;
            vertical = Sat(1.5f + vertical);
            float corrected = (1f + ndotl) * vertical - 1f;
            corrected = corrected - ndotl;
            corrected = input.lightAndVertexWeight.w * corrected + ndotl;
            float q = input.normalAndBias.w * 2f + corrected;
            float s = Mathf.Max(.00001f, input.rampAndFade.x), inverseS = 1f / s;
            float numeratorA = 3f * q, numeratorB = Mad(q, 3f, -(1.5f * s)), numeratorC = Mad(q, 3f, -(4.5f * s));
            numeratorA = 3f + numeratorA; numeratorB = 1f + numeratorB; numeratorC = -1f + numeratorC;
            float denominator = Mad(-s, 3f, 2f);
            float a = numeratorA / denominator, b = numeratorB / denominator, c = numeratorC / denominator;
            float u = Mad(q + .333299994f, inverseS, .5f), z = Mad(q - .333299994f, inverseS, .5f), w = Mad(q - .333299994f, inverseS, -.5f);
            var output = new OutputValues
            {
                rampLower = new Vector4(Sat(1f - a), Sat(Mathf.Min(1f - u, a)), Sat(Mathf.Min(u, 1f - b)), Sat(Mathf.Min(1f - z, b))),
                rampUpper = new Vector4(Sat(Mathf.Min(1f - w, z)), Sat(Mathf.Min(w, 1f - c)), Sat(c), 0f)
            };
            float f = Mathf.Min(1f, .437249988f * input.viewAndDistance.w);
            float normalizedWeight = f * input.rampAndFade.y - f, originalWeight = -f * input.rampAndFade.y + f;
            normalizedWeight = normalizedWeight + 1f; originalWeight = originalWeight - 1f;
            normalizedWeight = input.rampAndFade.z * normalizedWeight;
            originalWeight = input.rampAndFade.z * originalWeight + 1f;
            var sourceColor = XYZ(input.regionColor) + Vector3.one * 6.10351562e-05f;
            float average = sourceColor.x + sourceColor.y;
            average = average + sourceColor.z; average = .333330005f * average;
            for (int component = 0; component < 3; component++) output.fadedColor[component] = Sat(sourceColor[component] / average) * normalizedWeight + sourceColor[component] * originalWeight;

            float metallic = input.albedoAndMetallic.w;
            float diffuseScale = -metallic * .959999979f + .959999979f;
            var reflectance = Vector3.zero;
            for (int component = 0; component < 3; component++)
            {
                output.diffuseColor[component] = input.albedoAndMetallic[component] * diffuseScale;
                reflectance[component] = metallic * (input.albedoAndMetallic[component] - .0399999991f) + .0399999991f;
                output.reflectance[component] = reflectance[component];
            }
            float rough = -input.maskAndShape.y * input.rampAndFade.w + 1f;
            rough = rough * rough;
            float normalization = rough * 4f + 2f, squaredRough = rough * rough;
            var h = Unit(v + l);
            float mask = input.maskAndShape.x;
            if (input.maskAndShape.z > .5f)
            {
                float shape = Sat(q * 1.5f - .5f);
                float ndoth = Sat(Dot(n, h));
                shape = shape * shape;
                shape = -shape * ndoth + 1f;
                shape = input.maskAndShape.x - shape;
                mask = Sat(shape / Mathf.Max(.00001f, input.maskAndShape.w));
            }
            float nl = input.specularSettings.x * ndotl; nl = Sat(nl * .75f + .25f);
            float nh = Dot(n, h) * input.specularSettings.x; nh = Sat(nh * .75f + .25f);
            float lh = Dot(l, h) * input.specularSettings.x; lh = Sat(lh * .75f + .25f);
            nh = nh * nh;
            float den = nh * (squaredRough - 1f) + 1.00001001f;
            lh = lh * lh; den = den * den; lh = Mathf.Max(.100000001f, lh);
            den = den * lh; den = den * normalization;
            float response = squaredRough / den;
            response = Sat(-input.maskAndShape.y * input.rampAndFade.w + response);
            response = response * nl; response = response / Mathf.Max(.00001f, rough);
            response = (input.specularSettings.z * input.specularSettings.y) * response;
            response = Sat(10f * response); response = 100f * response;
            float alternate = Mathf.Min(1f, .166663334f / lh); alternate = alternate * nl; alternate = 100f * alternate;
            if (!(input.maskAndShape.z < .5f)) response = alternate;
            float intensity = input.specularSettings.w * mask;
            for (int component = 0; component < 3; component++)
            {
                float value = intensity * input.specularColor[component]; value = value * reflectance[component];
                output.specularColor[component] = response * value;
            }
            output.coordinateAndResponse = new Vector4(corrected, q, mask, response);
            int region = Region(input.regionID.x);
            float[] scalars = { .05f, .10f, .15f, .20f, .25f };
            Vector3[] colors = { new Vector3(.1f, .2f, .3f), new Vector3(.4f, .5f, .6f), new Vector3(.7f, .8f, .9f), new Vector3(1f, 1.1f, 1.2f), new Vector3(1.3f, 1.4f, 1.5f) };
            output.regionSelection = new Vector4(scalars[region], colors[region].x, colors[region].y, colors[region].z);
            return output;
        }

        static float Neighbor(float value, bool upward)
        {
            if (value == 0f) return upward ? float.Epsilon : -float.Epsilon;
            int bits = BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
            bits += (value > 0f) == upward ? 1 : -1;
            return BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
        }
        static int Region(float id) => (int)Mathf.Max(0f, 4f - Mathf.Floor(5f * Sat(id)));
        static Vector3 XYZ(Vector4 value) => new Vector3(value.x, value.y, value.z);
        static Vector3 Unit(Vector3 value) => value * (1f / Mathf.Sqrt(Dot(value, value)));
        static float Dot(Vector3 a, Vector3 b) => (a.x * b.x + a.y * b.y) + a.z * b.z;
        // The pinned DXBC explicitly distinguishes MAD from separate MUL/ADD.
        // A product of binary32 inputs is exactly representable in binary64;
        // rounding the sum once supplies an independent scalar MAD oracle.
        static float Mad(float a, float b, float c) => (float)((double)a * b + c);
        static float Sat(float value) => Mathf.Clamp01(value);
        static float Next(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif
