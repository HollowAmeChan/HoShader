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
    public static class ZZZMatCapChecks
    {
        const string ComputeAsset = "Assets/ZZZPreview/Validation/ZZZMatCapChecks.compute";
        const string IncludeAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZMatCap.hlsl";
        const string IncludeDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZMatCap.hlsl";
        const string NativeStem = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass02_CharacterToonDeferred_fragment_DX11PixelSM50_03665";
        const string HairNativeStem = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass02_CharacterToonDeferred_fragment_DX11PixelSM50_03669";
        const string ReportFile = "D:/ZZZ_unpack/work/material-validation/matcap-gpu-report.json";
        const int Count = 4096, Seed = 0x5A4D43;
        const float Tolerance = .00005f;

        [StructLayout(LayoutKind.Sequential)] internal struct Input
        {
            public Vector4 auxiliaryAndEmission, flags, normal, viewX, viewY, viewZ,
                uvAndSpeed, refractST, depthAndTime, albedoAndMode, sample, tintAndColorBurst, alphaAndGate,
                hairView, hairBasisA, hairBasisB;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Output
        {
            public Vector4 masksAndGate, uv, blended;
        }
        [Serializable] sealed class Error
        {
            public string name;
            public int scalarCount, maximumErrorSample, nonFinite, exactMismatches;
            public float maximumAbsoluteError;
            public bool passed;
        }
        [Serializable] sealed class Coverage
        {
            public int replacement, additive, overlay, modeAtHalf, modeAtOneHalf,
                maskFlagAtHalf, emissionFlagAtHalf, emissionMaskAtPointTwo, emissionMaskAbovePointTwo,
                saturatedAuxiliary, refractionOn, refractionOff, refractionAtHalf,
                alternateTime, timeFlagAtHalf, negativeTime, hdrOrNegativeColor, enabledGate, disabledGate, layerAtFifty, layerAtOneHundred,
                hairTransparencyForUv, standardTransparencyForUv, headAngleBoundaryCases;
        }
        [Serializable] sealed class Report
        {
            public int schemaVersion = 1, sampleCount, randomSeed = Seed;
            public string status = "running", createdAtUtc, unityVersion, graphicsApi, failure,
                productionInclude = IncludeAsset, productionIncludeSha256, nativeDxbcSha256, nativeParameterMapSha256,
                hairNativeDxbcSha256, hairNativeParameterMapSha256;
            public string scope = "Installed 3.3.0 Standard/Hair MatCap local mask, UV and supplied-sample blend arithmetic only. No Texture2DArray/table/sampler/time producer is bound, no Feature or native MatCap activation, and no captured/full-lighting parity.";
            public string[] sourceParameterOffsets = { "b0:360 _CharacterMatCapEnable", "b4:0+16*i _RefractParamArray", "b4:80+16*i _MatCapColorTintArray", "b4:160+16*i layer/colorBurst/alphaBurst/uSpeed", "b4:240+16*i vSpeed/blendMode/refract/depth", "b4:2236 _IgnoreTimeScale", "b4:2356 _Emission", "b4:2360 _UseMatCapMask", "b0:592 timeA", "b0:644 timeB", "b0:1872 unity_MatrixV", "Hair b3:80 _HeadMatrixWS2OS0", "Hair b3:96 _HeadMatrixWS2OS1" };
            public float maximumAllowedAbsoluteError = Tolerance;
            public Coverage coverage = new Coverage();
            public List<Error> errors = new List<Error>();
        }
        [Serializable] sealed class NativeEvidence { public int BlobIndex = 0; public string dxbcSha256 = ""; public NativeParameters subProgramParameters = new NativeParameters(); }
        [Serializable] sealed class NativeParameters { public NativeBuffer[] constantBuffers = Array.Empty<NativeBuffer>(); public NativeTexture[] textures = Array.Empty<NativeTexture>(); }
        [Serializable] sealed class NativeBuffer { public string name = ""; public NativeVector[] vectors = Array.Empty<NativeVector>(); }
        [Serializable] sealed class NativeVector { public string name = ""; public int byteOffset = 0, arraySize = 0; }
        [Serializable] sealed class NativeTexture { public string name = ""; public int register = 0, samplerRegister = 0; }

        [MenuItem("HoShader/ZZZ/Validate Native MatCap Local Arithmetic")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            try
            {
                if (!SystemInfo.supportsComputeShaders) throw new NotSupportedException("Compute shaders are required.");
                CheckEvidence(report);
                report.productionIncludeSha256 = Hash(IncludeDisk);
                string computePath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ComputeAsset);
                if (!File.ReadAllText(computePath).Contains("#include \"" + IncludeAsset + "\""))
                    throw new InvalidDataException("The GPU test must include the production helper directly.");
                AssetDatabase.ImportAsset(ComputeAsset, ImportAssetOptions.ForceSynchronousImport);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputeAsset);
                if (!compute) throw new FileNotFoundException("MatCap compute fixture missing.", ComputeAsset);
                var samples = BuildSamples();
                report.sampleCount = samples.Length;
                MeasureCoverage(samples, report.coverage);
                if (Marshal.SizeOf<Input>() != 256 || Marshal.SizeOf<Output>() != 48)
                    throw new InvalidDataException("MatCap structured input/output stride differs from HLSL.");
                var actual = new Output[samples.Length];
                int kernel = compute.FindKernel("ValidateMatCap");
                using (var inputs = new ComputeBuffer(samples.Length, 256))
                using (var outputs = new ComputeBuffer(samples.Length, 48))
                {
                    inputs.SetData(samples);
                    compute.SetInt("_MatCapCount", samples.Length);
                    compute.SetBuffer(kernel, "_MatCapInputs", inputs);
                    compute.SetBuffer(kernel, "_MatCapOutputs", outputs);
                    compute.Dispatch(kernel, (samples.Length + 63) / 64, 1, 1);
                    outputs.GetData(actual);
                }
                var mask = new Error { name = "Native A saturation and MatCap/emission masks" };
                var gate = new Error { name = "Global/layer gate" };
                var uv = new Error { name = "View/refraction/time UV" };
                var blend = new Error { name = "Three supplied-sample blend modes" };
                for (int i = 0; i < samples.Length; i++)
                {
                    Output expected = Reference(samples[i]);
                    for (int channel = 0; channel < 3; channel++) Add(mask, actual[i].masksAndGate[channel], expected.masksAndGate[channel], i);
                    Add(gate, actual[i].masksAndGate.w, expected.masksAndGate.w, i, true);
                    for (int channel = 0; channel < 3; channel++) Add(uv, actual[i].uv[channel], expected.uv[channel], i);
                    for (int channel = 0; channel < 3; channel++) Add(blend, actual[i].blended[channel], expected.blended[channel], i);
                }
                report.errors.AddRange(new[] { mask, gate, uv, blend });
                foreach (var error in report.errors) error.passed = error.nonFinite == 0 && error.exactMismatches == 0 && error.maximumAbsoluteError <= Tolerance;
                if (report.errors.Any(error => !error.passed)) throw new InvalidDataException("MatCap numeric errors exceeded the recorded tolerance.");
                report.status = "passed-matcap-local-gpu-numeric-validation";
            }
            catch (Exception error) { report.status = "failed"; report.failure = error.ToString(); throw; }
            finally
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ReportFile));
                File.WriteAllText(ReportFile, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_MATCAP_GPU " + report.status + " samples=" + report.sampleCount);
        }

        static void CheckEvidence(Report report)
        {
            var native = JsonUtility.FromJson<NativeEvidence>(File.ReadAllText(NativeStem + ".parameters.json"));
            report.nativeParameterMapSha256 = Hash(NativeStem + ".parameters.json");
            report.nativeDxbcSha256 = Hash(NativeStem + ".dxbc");
            if (native.BlobIndex != 3665 || native.dxbcSha256 != report.nativeDxbcSha256
                || report.nativeDxbcSha256 != "746cc55f9b3b2d4de72e42d12eaea862d9ba8cc7ea6c6500d1587a76c0ed5a78"
                || report.nativeParameterMapSha256 != "f8962395c4268c15fa2b9c46abfc21bd4142ecbd19171e7425d06a5726b84b4d")
                throw new InvalidDataException("Pinned Standard MatCap source identity differs.");
            var buffer = native.subProgramParameters.constantBuffers.Single(value => value.name == "UnityPerMaterial");
            var names = new[] { "_RefractParamArray", "_MatCapColorTintArray", "_MatCapTexID_MatCapColorBurst_MatCapAlphaBurst_MatCapUSpeed", "_MatCapVSpeed_MatCapBlendMode_MatCapRefract_RefractDepth" };
            for (int i = 0; i < names.Length; i++)
                if (!buffer.vectors.Any(value => value.name == names[i] && value.byteOffset == i * 80 && value.arraySize == 5))
                    throw new InvalidDataException("MatCap five-region table offset changed: " + names[i]);
            if (!native.subProgramParameters.textures.Any(value => value.name == "_MatCap2DArray" && value.register == 7 && value.samplerRegister == 2))
                throw new InvalidDataException("Native MatCap array/sampler identity differs.");
            var hair = JsonUtility.FromJson<NativeEvidence>(File.ReadAllText(HairNativeStem + ".parameters.json"));
            report.hairNativeDxbcSha256 = Hash(HairNativeStem + ".dxbc");
            report.hairNativeParameterMapSha256 = Hash(HairNativeStem + ".parameters.json");
            var headVectors = hair.subProgramParameters.constantBuffers.Single(value => value.name == "UnityNapCB").vectors;
            if (hair.BlobIndex != 3669 || hair.dxbcSha256 != report.hairNativeDxbcSha256
                || report.hairNativeDxbcSha256 != "0d1eb23e4422e55bd66e52b1a2c373b383740fadde882eb69937d4550f172b82"
                || report.hairNativeParameterMapSha256 != "467c4e0365fdf059ecfe67092492aba86f72270b6edfb0ada9af773b009cbe40"
                || !headVectors.Any(value => value.name == "_HeadMatrixWS2OS0" && value.byteOffset == 80)
                || !headVectors.Any(value => value.name == "_HeadMatrixWS2OS1" && value.byteOffset == 96))
                throw new InvalidDataException("Pinned Hair MatCap head/view evidence differs.");
        }

        static Input[] BuildSamples()
        {
            var random = new System.Random(Seed);
            var samples = new List<Input>(Count);
            float[] flags = { .49999997f, .5f, .50000006f };
            float[] modes = { .49999997f, .5f, .50000006f, 1.49999988f, 1.5f, 1.50000012f };
            float[] masks = { -1f, 0f, .19999999f, .2f, .20000002f, .5f, 1f, 2f };
            foreach (float mask in masks) foreach (float useMask in flags) foreach (float emission in flags) foreach (float mode in modes)
            {
                Input sample = RandomSample(random);
                sample.auxiliaryAndEmission.z = mask; sample.auxiliaryAndEmission.w = emission;
                sample.flags.x = useMask; sample.albedoAndMode.w = mode;
                samples.Add(sample);
            }
            foreach (float refract in flags) foreach (float ignoreTime in flags) foreach (float alpha in masks)
            {
                Input sample = RandomSample(random);
                sample.flags.y = refract; sample.flags.z = ignoreTime;
                sample.auxiliaryAndEmission.x = alpha;
                sample.depthAndTime = new Vector4(-2f, -17f, 23f, 0f);
                samples.Add(sample);
            }
            foreach (float baseValue in new[] { -1f, 0f, .49999997f, .5f, .50000006f, 1f, 2f }) foreach (float mode in modes)
            {
                Input sample = RandomSample(random);
                sample.albedoAndMode = new Vector4(baseValue, .5f, -baseValue, mode);
                samples.Add(sample);
            }
            foreach (float global in flags) foreach (float layer in new[] { -1f, 0f, 49.999996f, 50f, 50.000004f, 100f })
            {
                Input sample = RandomSample(random);
                sample.alphaAndGate.y = global; sample.alphaAndGate.z = layer;
                samples.Add(sample);
            }
            foreach (float dotA in new[] { -.45000002f, -.45f, -.44999996f, 0f, .00000001f })
            foreach (float dotB in new[] { .39999997f, .4f, .40000004f, .99999994f, 1f, 1.0000001f })
            foreach (float transparency in new[] { 0f, .2f, .5f, 1f })
            {
                Input sample = RandomSample(random);
                sample.hairView = new Vector4(1f, 0f, 0f, 0f);
                sample.hairBasisA = new Vector4(dotA, 0f, 0f, 0f);
                sample.hairBasisB = new Vector4(dotB, 0f, 0f, 0f);
                sample.auxiliaryAndEmission.x = transparency;
                sample.flags.y = 1f; sample.flags.w = 1f;
                samples.Add(sample);
            }
            while (samples.Count < Count) samples.Add(RandomSample(random));
            return samples.ToArray();
        }

        static Input RandomSample(System.Random random)
        {
            Func<float, float, float> next = (a, b) => a + (b - a) * (float)random.NextDouble();
            var normal = new Vector3(next(-1f, 1f), next(-1f, 1f), next(-1f, 1f)).normalized;
            return new Input
            {
                auxiliaryAndEmission = new Vector4(next(-.5f, 1.5f), next(-.5f, 1.5f), next(-.5f, 1.5f), next(0f, 1f)),
                flags = new Vector4(next(0f, 1f), next(0f, 1f), next(0f, 1f), next(0f, 1f)),
                normal = new Vector4(normal.x, normal.y, normal.z, 0f),
                viewX = new Vector4(next(-2f, 2f), next(-2f, 2f), 0f, 0f),
                viewY = new Vector4(next(-2f, 2f), next(-2f, 2f), 0f, 0f),
                viewZ = new Vector4(next(-2f, 2f), next(-2f, 2f), 0f, 0f),
                uvAndSpeed = new Vector4(next(-4f, 4f), next(-4f, 4f), next(-1.5f, 1.5f), next(-1.5f, 1.5f)),
                refractST = new Vector4(next(-2f, 2f), next(-2f, 2f), next(-2f, 2f), next(-2f, 2f)),
                depthAndTime = new Vector4(next(-4f, 4f), next(-30f, 30f), next(-30f, 30f), 0f),
                albedoAndMode = new Vector4(next(-.5f, 2f), next(-.5f, 2f), next(-.5f, 2f), next(-1f, 3f)),
                sample = new Vector4(next(-.5f, 2f), next(-.5f, 2f), next(-.5f, 2f), next(-.5f, 1.5f)),
                tintAndColorBurst = new Vector4(next(-1f, 2f), next(-1f, 2f), next(-1f, 2f), next(-1f, 3f)),
                alphaAndGate = new Vector4(next(-1f, 3f), next(0f, 1f), next(-10f, 110f), 0f),
                hairView = new Vector4(normal.z, normal.x, normal.y, 0f),
                hairBasisA = new Vector4(next(-1f, 1f), next(-1f, 1f), next(-1f, 1f), 0f),
                hairBasisB = new Vector4(next(-1f, 1f), next(-1f, 1f), next(-1f, 1f), 0f)
            };
        }

        static void MeasureCoverage(Input[] samples, Coverage coverage)
        {
            foreach (var s in samples)
            {
                if (s.albedoAndMode.w < .5f) coverage.replacement++; else if (s.albedoAndMode.w < 1.5f) coverage.additive++; else coverage.overlay++;
                if (s.albedoAndMode.w == .5f) coverage.modeAtHalf++;
                if (s.albedoAndMode.w == 1.5f) coverage.modeAtOneHalf++;
                if (s.flags.x == .5f) coverage.maskFlagAtHalf++;
                if (s.auxiliaryAndEmission.w == .5f) coverage.emissionFlagAtHalf++;
                if (s.auxiliaryAndEmission.z == .2f) coverage.emissionMaskAtPointTwo++;
                if (s.auxiliaryAndEmission.z == .20000002f) coverage.emissionMaskAbovePointTwo++;
                if (s.auxiliaryAndEmission.x < 0f || s.auxiliaryAndEmission.x > 1f || s.auxiliaryAndEmission.z < 0f || s.auxiliaryAndEmission.z > 1f) coverage.saturatedAuxiliary++;
                if (s.flags.y > .5f) coverage.refractionOn++; else coverage.refractionOff++;
                if (s.flags.y == .5f) coverage.refractionAtHalf++;
                if (s.flags.z > .5f) coverage.alternateTime++;
                if (s.flags.z == .5f) coverage.timeFlagAtHalf++;
                if (s.depthAndTime.y < 0f || s.depthAndTime.z < 0f) coverage.negativeTime++;
                if (s.albedoAndMode.x < 0f || s.albedoAndMode.x > 1f || s.sample.x < 0f || s.sample.x > 1f) coverage.hdrOrNegativeColor++;
                if (s.alphaAndGate.y >= .5f && s.alphaAndGate.z < 50f) coverage.enabledGate++; else coverage.disabledGate++;
                if (s.alphaAndGate.z == 50f) coverage.layerAtFifty++;
                if (s.alphaAndGate.z == 100f) coverage.layerAtOneHundred++;
                if (s.flags.w > .5f) coverage.hairTransparencyForUv++; else coverage.standardTransparencyForUv++;
                if (s.hairView.x == 1f && s.hairView.y == 0f && s.hairView.z == 0f) coverage.headAngleBoundaryCases++;
            }
            if (samples.Length < Count || coverage.modeAtHalf == 0 || coverage.modeAtOneHalf == 0 || coverage.maskFlagAtHalf == 0
                || coverage.emissionMaskAtPointTwo == 0 || coverage.emissionMaskAbovePointTwo == 0 || coverage.layerAtFifty == 0 || coverage.layerAtOneHundred == 0
                || coverage.refractionOn == 0 || coverage.refractionOff == 0 || coverage.timeFlagAtHalf == 0 || coverage.headAngleBoundaryCases < 120)
                throw new InvalidDataException("MatCap fixtures lack required branch/boundary coverage.");
        }

        // Independent scalar instruction reference; does not call production helpers.
        internal static Output Reference(Input s)
        {
            float transparency = Mathf.Clamp01(s.auxiliaryAndEmission.x);
            float emissionMask = Mathf.Clamp01(s.auxiliaryAndEmission.z);
            bool emissionOn = s.auxiliaryAndEmission.w > .5f;
            bool both = s.flags.x > .5f && emissionOn;
            float small = Mathf.Min(1f, 5.0999999f * emissionMask);
            small *= emissionMask <= .200000003f ? 1f : 0f;
            float mask = both ? small : emissionMask;
            mask = s.flags.x >= .5f ? mask : 1f;
            float emission = Mathf.Max(0f, (emissionMask - .200000003f) * 1.25f);
            emission = emissionOn ? (both ? emission : emissionMask) : 0f;
            var result = new Output { masksAndGate = new Vector4(transparency, mask, emission,
                s.alphaAndGate.y >= .5f && s.alphaAndGate.z < 50f ? 1f : 0f) };
            float hairA = s.hairBasisA.x * s.hairView.x + s.hairBasisA.y * s.hairView.y + s.hairBasisA.z * s.hairView.z;
            float hairB = s.hairBasisB.x * s.hairView.x + s.hairBasisB.y * s.hairView.y + s.hairBasisB.z * s.hairView.z;
            hairA += .449999988f;
            hairB -= .400000006f;
            hairA = Mathf.Clamp01(2.22222233f * hairA);
            hairB = Mathf.Clamp01(1.66666663f * hairB);
            float hairTransparency = Mathf.Min(hairA, hairB) * (transparency - 1f) + 1f;
            result.uv.z = hairTransparency;
            float effectiveTransparency = s.flags.w > .5f ? hairTransparency : transparency;
            for (int channel = 0; channel < 2; channel++)
            {
                float view = s.viewY[channel] * s.normal.y;
                view = s.viewX[channel] * s.normal.x + view;
                view = s.viewZ[channel] * s.normal.z + view;
                float uv = view * .5f + .5f;
                if (s.flags.y > .5f)
                {
                    float depth = s.depthAndTime.x * effectiveTransparency;
                    float transformed = s.refractST[channel] * s.uvAndSpeed[channel] + s.refractST[channel + 2];
                    uv = depth * uv + transformed;
                }
                float time = s.flags.z > .5f ? s.depthAndTime.y : s.depthAndTime.z;
                result.uv[channel] = s.uvAndSpeed[channel + 2] * time + uv;
            }
            float weight = Mathf.Clamp01(s.alphaAndGate.x * (s.sample.w * mask));
            for (int channel = 0; channel < 3; channel++)
            {
                float a = s.albedoAndMode[channel];
                float c = s.tintAndColorBurst[channel] * s.sample[channel];
                float value;
                if (s.albedoAndMode.w < .5f)
                {
                    float delta = c * s.tintAndColorBurst.w - a;
                    value = weight * delta + a;
                }
                else if (s.albedoAndMode.w < 1.5f)
                {
                    float scaled = c * weight;
                    value = scaled * s.tintAndColorBurst.w + a;
                }
                else
                {
                    float f = c - .5f;
                    f = Mathf.Clamp01(f * s.tintAndColorBurst.w + c);
                    f -= .5f;
                    f = weight * f + .5f;
                    float product = f * a;
                    float low = product + product;
                    float high = 1f - a;
                    high += high;
                    high = -high * (1f - f) + 1f;
                    float delta = -product * 2f + high;
                    value = (a >= .5f ? 1f : 0f) * delta + low;
                }
                result.blended[channel] = value;
            }
            return result;
        }
        static void Add(Error summary, float actual, float expected, int sample, bool exact = false)
        {
            summary.scalarCount++;
            if (float.IsNaN(actual) || float.IsInfinity(actual) || float.IsNaN(expected) || float.IsInfinity(expected)) { summary.nonFinite++; return; }
            if (exact && actual != expected) summary.exactMismatches++;
            float error = Mathf.Abs(actual - expected);
            if (error > summary.maximumAbsoluteError) { summary.maximumAbsoluteError = error; summary.maximumErrorSample = sample; }
        }
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif
