#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZZZPreview
{
    public static class ZZZStandardSurfaceChecks
    {
        private const string ComputeAssetPath = "Assets/ZZZPreview/Validation/ZZZStandardSurfaceChecks.compute";
        private const string ProductionIncludePath = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZStandardSurface.hlsl";
        private const string ProductionIncludeDiskPath = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZStandardSurface.hlsl";
        private const string ReportPath = "D:/ZZZ_unpack/work/material-validation/standard-surface-gpu-report.json";
        private const int RandomSeed = 0x5A7713;
        private const int TargetSampleCount = 4096;
        private const float MaxAbsoluteErrorThreshold = 0.00005f;
        private const string NativeParameterPath = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass02_CharacterToonDeferred_fragment_DX11PixelSM50_03665.parameters.json";

        [StructLayout(LayoutKind.Sequential)]
        private struct SurfaceInput
        {
            public Vector4 uv0, uv3, flags, light, normal, tangent, bitangent, packed, auxiliary, scales;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SurfaceOutput
        {
            public Vector4 uv, normalAndBias, worldNormalAndMaterialID, packed0, packed1;
        }

        [Serializable]
        private sealed class ErrorSummary
        {
            public string name;
            public int scalarCount;
            public float maxAbsoluteError;
            public int maxErrorSample;
            public int nonFiniteGpu, nonFiniteReference, exactIntegerMismatches;
            public bool passed;
        }

        [Serializable]
        private sealed class Coverage
        {
            public int uvBackfaceAlternate, uvEncodedDiffuseAlternate, uvBackfaceData, uvFrontfaceBaseline;
            public int uvFlagsAtHalfBoundary, uv3AtOneBoundary, uv3AboveOne;
            public int normalFront, normalBack, normalSaturatedInput, nonOrthogonalBasis;
            public int packedIdEdgeSamples, packedRegionBins, packedOutOfRangeInputs;
        }

        [Serializable]
        private sealed class Report
        {
            public int schemaVersion = 1;
            public string status = "running", createdAtUtc, unityVersion, graphicsApi, computeAsset,
                productionInclude, productionIncludeSha256, failure;
            public string scope = "GPU numeric validation of the installed ZZZ Standard surface helpers only; not capture-build shader identity, deferred resolve, or original-game pixel parity.";
            public string nativeParameterMapSha256, nativeDxbcSha256;
            public int sampleCount, randomSeed;
            public float maximumAllowedAbsoluteError;
            public bool supportsComputeShaders, shaderIncludeResolved, outputsFinite;
            public Coverage coverage = new Coverage();
            public List<ErrorSummary> errors = new List<ErrorSummary>();
        }

        private sealed class ErrorAccumulator
        {
            public readonly ErrorSummary Summary;
            private int sampleIndex;
            public ErrorAccumulator(string name) { Summary = new ErrorSummary { name = name }; }
            public void Add(float gpu, float reference, int index, bool exactInteger = false)
            {
                Summary.scalarCount++;
                if (!Finite(gpu)) Summary.nonFiniteGpu++;
                if (!Finite(reference)) Summary.nonFiniteReference++;
                if (exactInteger && (!Finite(gpu) || !Finite(reference) || Mathf.RoundToInt(gpu) != Mathf.RoundToInt(reference)))
                    Summary.exactIntegerMismatches++;
                if (Finite(gpu) && Finite(reference))
                {
                    float error = Mathf.Abs(gpu - reference);
                    if (error > Summary.maxAbsoluteError)
                    {
                        Summary.maxAbsoluteError = error;
                        Summary.maxErrorSample = index;
                    }
                }
                sampleIndex++;
            }
        }

        [MenuItem("HoShader/ZZZ/Validate Standard Surface Helpers on GPU")]
        public static void Run()
        {
            var report = new Report
            {
                createdAtUtc = DateTime.UtcNow.ToString("O"),
                unityVersion = Application.unityVersion,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                computeAsset = ComputeAssetPath,
                productionInclude = ProductionIncludePath,
                productionIncludeSha256 = File.Exists(ProductionIncludeDiskPath) ? Sha256(ProductionIncludeDiskPath) : "missing",
                randomSeed = RandomSeed,
                maximumAllowedAbsoluteError = MaxAbsoluteErrorThreshold,
                supportsComputeShaders = SystemInfo.supportsComputeShaders
            };

            try
            {
                if (!Application.unityVersion.StartsWith("6000.3.15f1", StringComparison.Ordinal))
                    throw new InvalidOperationException("Expected Unity 6000.3.15f1; got " + Application.unityVersion);
                if (!SystemInfo.supportsComputeShaders)
                    throw new NotSupportedException("The current graphics device does not support compute shaders.");
                if (!File.Exists(ProductionIncludeDiskPath))
                    throw new FileNotFoundException("Production surface helper source is missing.", ProductionIncludeDiskPath);
                var native = JsonUtility.FromJson<ParameterEvidence>(File.ReadAllText(NativeParameterPath));
                report.nativeParameterMapSha256 = Sha256(NativeParameterPath);
                report.nativeDxbcSha256 = native.dxbcSha256;
                var sourceVectors = native.subProgramParameters.constantBuffers.SelectMany(buffer => buffer.vectors).ToArray();
                if (native.BlobIndex != 3665 || native.dxbcSha256 != "746cc55f9b3b2d4de72e42d12eaea862d9ba8cc7ea6c6500d1587a76c0ed5a78"
                    || !sourceVectors.Any(value => value.name == "_BumpScale" && value.byteOffset == 2248)
                    || !sourceVectors.Any(value => value.name == "_Metallic" && value.byteOffset == 2252)
                    || !native.subProgramParameters.textures.Any(value => value.name == "_LightTex" && value.register == 4))
                    throw new InvalidDataException("The pinned native source/parameter evidence does not match the recovered surface kernel.");

                AssetDatabase.ImportAsset(ComputeAssetPath, ImportAssetOptions.ForceSynchronousImport);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputeAssetPath);
                if (!compute) throw new InvalidDataException("GPU verification compute asset is missing: " + ComputeAssetPath);
                report.shaderIncludeResolved = Encoding.UTF8.GetString(File.ReadAllBytes(ToFull(ComputeAssetPath)))
                    .Contains("#include \"" + ProductionIncludePath + "\"", StringComparison.Ordinal);
                if (!report.shaderIncludeResolved)
                    throw new InvalidDataException("Compute validation must include the production surface helper directly.");

                var samples = BuildSamples(report.coverage);
                MeasureCoverage(samples, report.coverage);
                report.sampleCount = samples.Length;
                if (samples.Length < 2048) throw new InvalidOperationException("Expected at least 2048 adversarial/random samples.");

                int kernel = compute.FindKernel("ValidateStandardSurface");
                int inputStride = Marshal.SizeOf<SurfaceInput>();
                int outputStride = Marshal.SizeOf<SurfaceOutput>();
                if (inputStride != 160 || outputStride != 80)
                    throw new InvalidDataException("Structured-buffer layout mismatch: input=" + inputStride + ", output=" + outputStride);

                var outputs = new SurfaceOutput[samples.Length];
                using (var inputBuffer = new ComputeBuffer(samples.Length, inputStride, ComputeBufferType.Structured))
                using (var outputBuffer = new ComputeBuffer(samples.Length, outputStride, ComputeBufferType.Structured))
                {
                    inputBuffer.SetData(samples);
                    compute.SetInt("_SurfaceCount", samples.Length);
                    compute.SetBuffer(kernel, "_SurfaceInputs", inputBuffer);
                    compute.SetBuffer(kernel, "_SurfaceOutputs", outputBuffer);
                    compute.Dispatch(kernel, (samples.Length + 63) / 64, 1, 1);
                    outputBuffer.GetData(outputs);
                }

                var uvErrors = new ErrorAccumulator("UV selection");
                var normalErrors = new ErrorAccumulator("Tangent-space normal decode");
                var tbnErrors = new ErrorAccumulator("Interpolated TBN normalization");
                var packedErrors = new ErrorAccumulator("M/A packed channel decode");
                var biasErrors = new ErrorAccumulator("Diffuse-bias channel decode");

                for (int index = 0; index < samples.Length; index++)
                    Compare(samples[index], outputs[index], index, uvErrors, normalErrors, tbnErrors, packedErrors, biasErrors);

                report.errors.AddRange(new[] { uvErrors.Summary, normalErrors.Summary, tbnErrors.Summary,
                    packedErrors.Summary, biasErrors.Summary });
                report.outputsFinite = report.errors.All(error => error.nonFiniteGpu == 0 && error.nonFiniteReference == 0);
                foreach (var error in report.errors)
                {
                    error.passed = error.maxAbsoluteError <= MaxAbsoluteErrorThreshold
                        && error.nonFiniteGpu == 0 && error.nonFiniteReference == 0 && error.exactIntegerMismatches == 0;
                }
                report.status = report.errors.All(error => error.passed) && report.outputsFinite
                    ? "passed-standard-surface-gpu-numeric-validation" : "failed-numeric-comparison";
            }
            catch (Exception error)
            {
                report.status = "failed";
                report.failure = error.ToString();
                Debug.LogException(error);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            Debug.Log("ZZZ_STANDARD_SURFACE_GPU " + report.status + " samples=" + report.sampleCount + " report=" + ReportPath);
            if (Application.isBatchMode && report.status != "passed-standard-surface-gpu-numeric-validation")
                EditorApplication.Exit(1);
        }

        private static SurfaceInput[] BuildSamples(Coverage coverage)
        {
            var samples = new List<SurfaceInput>(TargetSampleCount + 256);
            float[] uv3X = { .5f, .500001f, .999999f, 1f, 1.000001f, 1.5f };
            float[] flags = { .499999f, .5f, .500001f, 1f };
            foreach (float x in uv3X)
            foreach (float backFlag in flags)
            foreach (float encodedFlag in flags)
            foreach (float front in new[] { 0f, 1f })
            {
                samples.Add(CreateSample(new Vector2(.13f, .91f), new Vector2(x, .73f),
                    front, backFlag, encodedFlag, new Vector3(.5f, .5f, .5f), 1f,
                    new Vector3(.2f, .8f, .4f), .37f));
                if (!front.Equals(0f) && backFlag <= .5f && encodedFlag <= .5f && x > 1f) coverage.uv3AtOneBoundary++;
                if (backFlag > .5f || encodedFlag > .5f) coverage.uvFlagsAtHalfBoundary++;
                if (x > 1f) coverage.uv3AboveOne++;
            }

            float[] idEdges = { -0.1f, 0f, .000001f, .19999999f, .2f, .20000002f,
                .39999998f, .4f, .40000004f, .59999996f, .6f, .60000002f,
                .79999995f, .8f, .8000001f, .99999994f, 1f, 1.2f };
            float[] channelCases = { -0.25f, 0f, .25f, .5f, .75f, 1f, 1.25f };
            foreach (float id in idEdges)
            foreach (float green in channelCases)
            foreach (float blue in channelCases)
            {
                var sample = CreateSample(new Vector2(.17f, .83f), new Vector2(1.1f, .2f),
                    (samples.Count & 1) == 0 ? 1f : 0f, .500001f, .500001f,
                    new Vector3(.3f, .7f, blue), 1.25f, new Vector3(id, green, blue), .625f);
                sample.auxiliary = new Vector4(blue, 1f - green, green, 0f);
                samples.Add(sample);
                coverage.packedIdEdgeSamples++;
                if (id < 0f || id > 1f || green < 0f || green > 1f || blue < 0f || blue > 1f)
                    coverage.packedOutOfRangeInputs++;
            }

            float[] normals = { -1f, 0f, .001f, .25f, .5f, .75f, .999f, 1f, 2f };
            float[] bumpScales = { -5f, -1f, 0f, .5f, 1f, 1.75f, 3f, 5f };
            foreach (float x in normals)
            foreach (float y in normals)
            foreach (float scale in bumpScales)
            foreach (float front in new[] { 0f, 1f })
            {
                samples.Add(CreateSample(new Vector2(.25f, .75f), new Vector2(.4f, .6f),
                    front, 0f, 0f, new Vector3(x, y, 1f - x), scale,
                    new Vector3(.35f, .45f, .65f), .8f));
                if (front > .5f) coverage.normalFront++; else coverage.normalBack++;
                if (x < 0f || x > 1f || y < 0f || y > 1f) coverage.normalSaturatedInput++;
            }

            var random = new System.Random(RandomSeed);
            while (samples.Count < TargetSampleCount)
            {
                var uv3 = new Vector2(Next(random, -.2f, 1.8f), Next(random, -1f, 2f));
                var sample = CreateSample(new Vector2(Next(random, -1f, 2f), Next(random, -1f, 2f)), uv3,
                    random.Next(2), Next(random, 0f, 1f), Next(random, 0f, 1f),
                    new Vector3(Next(random, -1f, 2f), Next(random, -1f, 2f), Next(random, -1f, 2f)),
                    Next(random, 0f, 3f), new Vector3(Next(random, -1f, 2f), Next(random, -1f, 2f), Next(random, -1f, 2f)),
                    Next(random, -1f, 2f));
                sample.auxiliary = new Vector4(Next(random, -1f, 2f), Next(random, -1f, 2f), Next(random, -1f, 2f), 0f);
                samples.Add(sample);
                if (sample.flags.x > .5f && sample.flags.y <= .5f && sample.flags.z <= .5f) coverage.uvFrontfaceBaseline++;
                if (sample.flags.x <= .5f && sample.flags.y > .5f) coverage.uvBackfaceAlternate++;
                if (sample.flags.x <= .5f && sample.flags.y <= .5f && sample.uv3.x > 1f && sample.flags.z > .5f)
                    coverage.uvEncodedDiffuseAlternate++;
                if (sample.flags.x <= .5f && sample.flags.y > .5f) coverage.uvBackfaceData++;
                coverage.nonOrthogonalBasis++;
            }
            return samples.ToArray();
        }

        [Serializable] sealed class ParameterEvidence { public int BlobIndex; public string dxbcSha256; public ParameterSet subProgramParameters; }
        [Serializable] sealed class ParameterSet { public BufferEvidence[] constantBuffers; public TextureEvidence[] textures; }
        [Serializable] sealed class BufferEvidence { public VectorEvidence[] vectors; }
        [Serializable] sealed class VectorEvidence { public string name; public int byteOffset; }
        [Serializable] sealed class TextureEvidence { public string name; public int register; }

        private static void MeasureCoverage(SurfaceInput[] samples, Coverage coverage)
        {
            var regions = new HashSet<int>();
            coverage.uvBackfaceAlternate = coverage.uvEncodedDiffuseAlternate = coverage.uvBackfaceData = coverage.uvFrontfaceBaseline = 0;
            coverage.uvFlagsAtHalfBoundary = coverage.uv3AtOneBoundary = coverage.uv3AboveOne = 0;
            coverage.normalFront = coverage.normalBack = coverage.normalSaturatedInput = coverage.nonOrthogonalBasis = 0;
            coverage.packedOutOfRangeInputs = 0;
            foreach (var sample in samples)
            {
                bool front = sample.flags.x > .5f;
                bool backAlternate = !front && sample.flags.y > .5f;
                if (backAlternate) { coverage.uvBackfaceAlternate++; coverage.uvBackfaceData++; }
                else if (sample.flags.z > .5f && sample.uv3.x > 1f) coverage.uvEncodedDiffuseAlternate++;
                if (front && !backAlternate && !(sample.flags.z > .5f && sample.uv3.x > 1f)) coverage.uvFrontfaceBaseline++;
                if (sample.flags.y == .5f || sample.flags.z == .5f) coverage.uvFlagsAtHalfBoundary++;
                if (sample.uv3.x == 1f) coverage.uv3AtOneBoundary++;
                if (sample.uv3.x > 1f) coverage.uv3AboveOne++;
                if (front) coverage.normalFront++; else coverage.normalBack++;
                if (sample.light.x < 0f || sample.light.x > 1f || sample.light.y < 0f || sample.light.y > 1f || sample.light.z < 0f || sample.light.z > 1f) coverage.normalSaturatedInput++;
                if (Mathf.Abs(Vector3.Dot(sample.normal, sample.tangent)) > .001f) coverage.nonOrthogonalBasis++;
                regions.Add((int)Mathf.Max(0f, 4f - Mathf.Floor(5f * Mathf.Clamp01(sample.packed.x))));
                if (sample.packed.x < 0f || sample.packed.x > 1f || sample.packed.y < 0f || sample.packed.y > 1f || sample.packed.z < 0f || sample.packed.z > 1f) coverage.packedOutOfRangeInputs++;
            }
            coverage.packedRegionBins = regions.Count;
            if (regions.Count != 5 || coverage.normalFront == 0 || coverage.normalBack == 0 || coverage.uvBackfaceAlternate == 0
                || coverage.uvEncodedDiffuseAlternate == 0 || coverage.uvFlagsAtHalfBoundary == 0 || coverage.uv3AtOneBoundary == 0)
                throw new InvalidDataException("Missing adversarial branch/region coverage.");
        }

        private static SurfaceInput CreateSample(Vector2 uv0, Vector2 uv3, float front,
            float backFlag, float encodedFlag, Vector3 light, float bump, Vector3 packed, float metallicScale)
        {
            var basisJitter = (samplesSeed(uv0.x, uv3.x) - .5f) * .42f;
            return new SurfaceInput
            {
                uv0 = new Vector4(uv0.x, uv0.y, 0f, 0f),
                uv3 = new Vector4(uv3.x, uv3.y, 0f, 0f),
                flags = new Vector4(front, backFlag, encodedFlag, bump),
                light = new Vector4(light.x, light.y, light.z, 0f),
                normal = new Vector4(basisJitter * .2f, -basisJitter * .12f, 1f, 0f),
                tangent = new Vector4(1f, basisJitter, .15f + basisJitter * .2f, 0f),
                bitangent = new Vector4(basisJitter * .7f, 1f, -.1f + basisJitter * .15f, 0f),
                packed = new Vector4(packed.x, packed.y, packed.z, 0f),
                auxiliary = new Vector4(.25f, .75f, .5f, 0f),
                scales = new Vector4(metallicScale, 0f, 0f, 0f)
            };
        }

        private static float samplesSeed(float a, float b) => Mathf.Repeat(a * 17.13f + b * 31.71f, 1f);
        private static float Next(System.Random random, float minimum, float maximum)
            => minimum + (float)random.NextDouble() * (maximum - minimum);

        private static void Compare(SurfaceInput input, SurfaceOutput gpu, int index,
            ErrorAccumulator uvErrors, ErrorAccumulator normalErrors, ErrorAccumulator tbnErrors,
            ErrorAccumulator packedErrors, ErrorAccumulator biasErrors)
        {
            bool front = input.flags.x > .5f;
            bool backfaceAlternate = !front && input.flags.y > .5f;
            bool diffuseAlternate = backfaceAlternate || (input.uv3.x > 1f && input.flags.z > .5f);
            Vector2 diffuseUv = diffuseAlternate ? new Vector2(input.uv3.x, input.uv3.y) : new Vector2(input.uv0.x, input.uv0.y);
            Vector2 dataUv = backfaceAlternate ? new Vector2(input.uv3.x, input.uv3.y) : new Vector2(input.uv0.x, input.uv0.y);
            uvErrors.Add(gpu.uv.x, diffuseUv.x, index);
            uvErrors.Add(gpu.uv.y, diffuseUv.y, index);
            uvErrors.Add(gpu.uv.z, dataUv.x, index);
            uvErrors.Add(gpu.uv.w, dataUv.y, index);

            float normalX = Mathf.Clamp01(input.light.x) * 2f - 1.00399995f;
            float normalY = Mathf.Clamp01(input.light.y) * 2f - 1.00399995f;
            normalX *= input.flags.w;
            normalY *= input.flags.w;
            float normalZ = Mathf.Sqrt(1f - Mathf.Min(1f, normalX * normalX + normalY * normalY));
            if (!front) normalZ = -normalZ;
            var normalTS = new Vector3(normalX, normalY, normalZ);
            normalErrors.Add(gpu.normalAndBias.x, normalTS.x, index);
            normalErrors.Add(gpu.normalAndBias.y, normalTS.y, index);
            normalErrors.Add(gpu.normalAndBias.z, normalTS.z, index);
            biasErrors.Add(gpu.normalAndBias.w, Mathf.Clamp01(input.light.z) * 2f - 1f, index);

            var normal = new Vector3(input.normal.x, input.normal.y, input.normal.z);
            var tangent = new Vector3(input.tangent.x, input.tangent.y, input.tangent.z);
            var bitangent = new Vector3(input.bitangent.x, input.bitangent.y, input.bitangent.z);
            var world = bitangent * normalTS.y;
            world = tangent * normalTS.x + world;
            world = normal * normalTS.z + world;
            float reciprocalLength = 1f / Mathf.Sqrt(world.x * world.x + world.y * world.y + world.z * world.z);
            world *= reciprocalLength;
            tbnErrors.Add(gpu.worldNormalAndMaterialID.x, world.x, index);
            tbnErrors.Add(gpu.worldNormalAndMaterialID.y, world.y, index);
            tbnErrors.Add(gpu.worldNormalAndMaterialID.z, world.z, index);

            float materialR = Mathf.Clamp01(input.packed.x);
            float materialG = Mathf.Clamp01(input.packed.y);
            float materialB = Mathf.Clamp01(input.packed.z);
            float auxiliaryR = Mathf.Clamp01(input.auxiliary.x);
            float auxiliaryG = Mathf.Clamp01(input.auxiliary.y);
            float auxiliaryB = Mathf.Clamp01(input.auxiliary.z);
            float region = Mathf.Max(0f, 4f - Mathf.Floor(5f * materialR));
            packedErrors.Add(gpu.worldNormalAndMaterialID.w, materialR, index);
            packedErrors.Add(gpu.packed0.x, region, index, exactInteger: true);
            packedErrors.Add(gpu.packed0.y, input.scales.x * materialG, index);
            packedErrors.Add(gpu.packed0.z, materialB, index);
            packedErrors.Add(gpu.packed0.w, auxiliaryR, index);
            packedErrors.Add(gpu.packed1.x, auxiliaryG, index);
            packedErrors.Add(gpu.packed1.y, auxiliaryB, index);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static string ToFull(string assetPath)
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            return Path.GetFullPath(Path.Combine(project, assetPath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static string Sha256(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif
