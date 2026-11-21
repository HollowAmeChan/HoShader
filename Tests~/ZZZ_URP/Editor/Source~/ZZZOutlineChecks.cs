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
    public static class ZZZOutlineChecks
    {
        const string ComputeAsset = "Assets/ZZZPreview/Validation/ZZZOutlineChecks.compute";
        const string IncludeAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZOutline.hlsl";
        const string IncludeDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZOutline.hlsl";
        const string SourceRoot = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v6-state-names/shaders/";
        const string ReportPath = "D:/ZZZ_unpack/work/material-validation/outline-gpu-report.json";
        const int Count = 4096, Seed = 0x5A4F55;
        const float Tolerance = .00005f;
        static readonly string[] SourceStems =
        {
            "miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass01_CharacterOutlineDeferred_vertex_DX11VertexSM50_00024",
            "miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass01_CharacterOutlineDeferred_fragment_DX11PixelSM50_00048",
            "miHoYo_Character_NapAvatarStandardFace__8174284373312262851__sub00_pass01_FaceOutlineDeferred_vertex_DX11VertexSM50_00012",
            "miHoYo_Character_NapAvatarStandardFace__8174284373312262851__sub00_pass01_FaceOutlineDeferred_fragment_DX11PixelSM50_00044"
        };
        static readonly string[] SourceDxbc =
        {
            "97348470ed406174738fdd6f66f25a7ee24d55c0f1fc894187b1a7891d9aa256",
            "c5492e1b8005b4567c9aed47a72f8b7050dedfd34dfee48eef6c9f47356ecbec",
            "08326fec0bcaf59d8343fb985c026903ba282e794bd18a9dcceba9fd6409e05f",
            "b2165f0759d0d14e6549b184d8604aae6a80e4c4616e93372acf87f1c6455c35"
        };
        static readonly string[] SourceMaps =
        {
            "56471aefc0d3bc3efedbfe4765692cb9d22c7bb9e59304822630ee2a5fc980ce",
            "b4348972af69625b4e85d054d348e826c7a756ce26746103f3723b0c6589e9c9",
            "31fd41f30f82674efa3bdff06b9498383252a05ae65b4c7a6407f2bcc50e5459",
            "45e7ee0b17c49bb01a40a1a914c4129cde431986af088b027ebc970111e8f945"
        };

        [StructLayout(LayoutKind.Sequential)] struct Input
        {
            public Vector4 normal, tangent, uvAndColors, inverseRow0, inverseRow1, inverseRow2,
                viewX, viewY, viewZ, positionAndInverseProjection, orthoParams, charStyle, parameters;
        }
        [StructLayout(LayoutKind.Sequential)] struct Output
        {
            public Vector4 objectDirectionAndFaceRegion, worldDirection, viewDirectionAndWidthStyle, displacedPosition;
        }
        [Serializable] sealed class Error
        {
            public string name;
            public int scalarCount, nonFinite, maximumErrorSample;
            public float maximumAbsoluteError;
            public bool passed;
        }
        [Serializable] sealed class Coverage
        {
            public int tangentPositive, tangentNegative, uvOutsideUnitDisk, uvAtUnitDisk, zeroWorldDirection, axialViewDirection,
                orthoZero, orthoOne, styleEnabled, styleDisabled, styleAtHalf, widthZero, depthOffsetZero, depthOffsetPositive,
                depthOffsetNegative, greenAtOffsetOrigin, thicknessCurveBoundarySamples, faceQuantizationSamples, faceDistinctCodes;
        }
        [Serializable] sealed class SourceRecord { public string stem, dxbcSha256, parameterMapSha256; }
        [Serializable] sealed class Report
        {
            public int schemaVersion = 1, sampleCount, randomSeed = Seed;
            public string status = "running", createdAtUtc, unityVersion, graphicsApi, failure, productionIncludeSha256;
            public string productionInclude = IncludeAsset;
            public string scope = "Installed Standard/Face ordinary-outline local geometry arithmetic only. No draw scheduling, Renderer Feature, outline pixel-lighting/MRT/stencil/resolve or previous-frame-motion parity is implemented or qualified.";
            public string[] parameterOffsets = { "Standard b4:2696 _OutlineWidth", "Standard b4:2224 _MaxOutlineZOffset", "Face b4:2112 _OutlineWidth", "Face b4:1792 _MaxOutlineZOffset", "b0:336 _CharStyleParams", "b0:1376 unity_OrthoParams", "b0:1508 unity_CameraProjection[1].y", "b0:1872 unity_MatrixV", "b1:64 unity_WorldToObject" };
            public float maximumAllowedAbsoluteError = Tolerance;
            public Coverage coverage = new Coverage();
            public List<SourceRecord> sources = new List<SourceRecord>();
            public List<Error> errors = new List<Error>();
        }
        [Serializable] sealed class NativeEvidence { public string dxbcSha256 = ""; public NativeParameters subProgramParameters = new NativeParameters(); }
        [Serializable] sealed class NativeParameters { public NativeBuffer[] constantBuffers = Array.Empty<NativeBuffer>(); }
        [Serializable] sealed class NativeBuffer { public string name = ""; public NativeVector[] vectors = Array.Empty<NativeVector>(); }
        [Serializable] sealed class NativeVector { public string name = ""; public int byteOffset = 0; }

        [MenuItem("HoShader/ZZZ/Validate Ordinary Outline Geometry on GPU")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            try
            {
                if (!SystemInfo.supportsComputeShaders) throw new NotSupportedException("Compute support is required.");
                PinEvidence(report);
                report.productionIncludeSha256 = Hash(IncludeDisk);
                string computeFile = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ComputeAsset);
                if (!File.ReadAllText(computeFile).Contains("#include \"" + IncludeAsset + "\"")) throw new InvalidDataException("GPU fixture must include the production helper.");
                AssetDatabase.ImportAsset(ComputeAsset, ImportAssetOptions.ForceSynchronousImport);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputeAsset);
                if (!compute) throw new InvalidDataException("Outline GPU fixture is missing.");
                var samples = Samples(report.coverage);
                report.sampleCount = samples.Length;
                MeasureCoverage(samples, report.coverage);
                if (Marshal.SizeOf<Input>() != 208 || Marshal.SizeOf<Output>() != 64) throw new InvalidDataException("Outline structured-buffer stride differs.");
                var actual = new Output[samples.Length];
                int kernel = compute.FindKernel("ValidateOutline");
                using (var inputs = new ComputeBuffer(samples.Length, 208))
                using (var outputs = new ComputeBuffer(samples.Length, 64))
                {
                    inputs.SetData(samples); compute.SetInt("_OutlineCount", samples.Length);
                    compute.SetBuffer(kernel, "_OutlineInputs", inputs); compute.SetBuffer(kernel, "_OutlineOutputs", outputs);
                    compute.Dispatch(kernel, (samples.Length + 63) / 64, 1, 1); outputs.GetData(actual);
                }
                var directionOS = new Error { name = "UV1/tangent normal reconstruction" };
                var directionWS = new Error { name = "Inverse-transform direction normalization" };
                var directionVS = new Error { name = "View XY epsilon normalization" };
                var widthStyle = new Error { name = "Depth/ortho thickness and character style" };
                var position = new Error { name = "View extrusion and ray depth offset" };
                var region = new Error { name = "Face ordinary-outline truncating region code" };
                for (int i = 0; i < samples.Length; i++)
                {
                    Output expected = Reference(samples[i]);
                    for (int c = 0; c < 3; c++) Add(directionOS, actual[i].objectDirectionAndFaceRegion[c], expected.objectDirectionAndFaceRegion[c], i);
                    Add(region, actual[i].objectDirectionAndFaceRegion.w, expected.objectDirectionAndFaceRegion.w, i);
                    for (int c = 0; c < 3; c++) Add(directionWS, actual[i].worldDirection[c], expected.worldDirection[c], i);
                    for (int c = 0; c < 2; c++) Add(directionVS, actual[i].viewDirectionAndWidthStyle[c], expected.viewDirectionAndWidthStyle[c], i);
                    for (int c = 2; c < 4; c++) Add(widthStyle, actual[i].viewDirectionAndWidthStyle[c], expected.viewDirectionAndWidthStyle[c], i);
                    for (int c = 0; c < 3; c++) Add(position, actual[i].displacedPosition[c], expected.displacedPosition[c], i);
                }
                report.errors.AddRange(new[] { directionOS, directionWS, directionVS, widthStyle, position, region });
                foreach (var error in report.errors) error.passed = error.nonFinite == 0 && error.maximumAbsoluteError <= Tolerance;
                if (report.errors.Any(error => !error.passed)) throw new InvalidDataException("Outline GPU/reference comparison exceeded its tolerance.");
                report.status = "passed-ordinary-outline-local-gpu-numeric-validation";
            }
            catch (Exception error) { report.status = "failed"; report.failure = error.ToString(); throw; }
            finally
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
                File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_OUTLINE_GPU " + report.status + " samples=" + report.sampleCount);
        }

        static void PinEvidence(Report report)
        {
            for (int i = 0; i < SourceStems.Length; i++)
            {
                string stem = SourceRoot + SourceStems[i];
                var record = new SourceRecord { stem = SourceStems[i], dxbcSha256 = Hash(stem + ".dxbc"), parameterMapSha256 = Hash(stem + ".parameters.json") };
                var native = JsonUtility.FromJson<NativeEvidence>(File.ReadAllText(stem + ".parameters.json"));
                if (record.dxbcSha256 != SourceDxbc[i] || record.parameterMapSha256 != SourceMaps[i] || native.dxbcSha256 != record.dxbcSha256)
                    throw new InvalidDataException("Pinned ordinary outline program identity changed: " + record.stem);
                if (i == 0 || i == 2)
                {
                    var vectors = native.subProgramParameters.constantBuffers.Single(value => value.name == "UnityPerMaterial").vectors;
                    int widthOffset = i == 0 ? 2696 : 2112, depthOffset = i == 0 ? 2224 : 1792;
                    if (!vectors.Any(value => value.name == "_OutlineWidth" && value.byteOffset == widthOffset)
                        || !vectors.Any(value => value.name == "_MaxOutlineZOffset" && value.byteOffset == depthOffset))
                        throw new InvalidDataException("Ordinary outline material offsets changed.");
                }
                report.sources.Add(record);
            }
        }

        static Input[] Samples(Coverage coverage)
        {
            var random = new System.Random(Seed);
            var samples = new List<Input>(Count);
            foreach (float distance in new[] { 0f, .1f, .10000001f, 1.1f, 2.1f, 4.1f, 8f })
            foreach (float ortho in new[] { 0f, 1f }) foreach (float styleFlag in new[] { .49999997f, .5f, .50000006f, 1f })
            {
                var s = RandomSample(random);
                s.positionAndInverseProjection = new Vector4(.2f, -.3f, -distance, 1f);
                s.orthoParams.w = ortho; s.charStyle.w = styleFlag;
                samples.Add(s); coverage.thicknessCurveBoundarySamples++;
            }
            foreach (Vector2 uv in new[] { Vector2.zero, Vector2.right, Vector2.up, new Vector2(.6f, .8f), new Vector2(-.6f, -.8f), new Vector2(1.01f, 0f), new Vector2(-2f, 3f) })
            foreach (float sign in new[] { -1f, 1f }) foreach (float green in new[] { 0f, .501999974f, 1f })
            {
                var s = IdentitySample(); s.uvAndColors = new Vector4(uv.x, uv.y, 1f, green); s.tangent.w = sign;
                samples.Add(s);
            }
            var zero = IdentitySample(); zero.normal = Vector4.zero; zero.tangent = Vector4.zero; samples.Add(zero);
            foreach (float blue in FaceColorCases())
            {
                var s = RandomSample(random); s.parameters.z = blue; samples.Add(s); coverage.faceQuantizationSamples++;
            }
            while (samples.Count < Count) samples.Add(RandomSample(random));
            return samples.ToArray();
        }
        static IEnumerable<float> FaceColorCases()
        {
            for (int code = 0; code < 256; code++) yield return code / 255f;
            for (int code = 1; code < 255; code++)
            {
                float boundary = code / 255f;
                yield return Adjacent(boundary, -1); yield return Adjacent(boundary, 1);
            }
        }
        static Input IdentitySample() => new Input
        {
            normal = new Vector4(0f, 0f, 1f, 0f), tangent = new Vector4(1f, 0f, 0f, 1f), uvAndColors = new Vector4(0f, 0f, 1f, .501999974f),
            inverseRow0 = new Vector4(1f, 0f, 0f, 0f), inverseRow1 = new Vector4(0f, 1f, 0f, 0f), inverseRow2 = new Vector4(0f, 0f, 1f, 0f),
            viewX = new Vector4(1f, 0f, 0f, 0f), viewY = new Vector4(0f, 1f, 0f, 0f), viewZ = Vector4.zero,
            positionAndInverseProjection = new Vector4(.2f, -.3f, -2f, 1f), orthoParams = new Vector4(1f, 2f, 0f, 0f),
            charStyle = new Vector4(0f, 1f, .5f, 0f), parameters = new Vector4(1f, .01f, 0f, 0f)
        };
        static Input RandomSample(System.Random random)
        {
            Func<float, float, float> n = (min, max) => min + (max - min) * (float)random.NextDouble();
            return new Input
            {
                normal = new Vector4(n(-1f, 1f), n(-1f, 1f), n(-1f, 1f), 0f),
                tangent = new Vector4(n(-1f, 1f), n(-1f, 1f), n(-1f, 1f), random.Next(2) == 0 ? -1f : 1f),
                uvAndColors = new Vector4(n(-1.5f, 1.5f), n(-1.5f, 1.5f), n(0f, 1f), n(0f, 1f)),
                inverseRow0 = new Vector4(n(.7f, 1.3f), n(-.15f, .15f), n(-.15f, .15f), 0f),
                inverseRow1 = new Vector4(n(-.15f, .15f), n(.7f, 1.3f), n(-.15f, .15f), 0f),
                inverseRow2 = new Vector4(n(-.15f, .15f), n(-.15f, .15f), n(.7f, 1.3f), 0f),
                viewX = new Vector4(n(-1f, 1f), n(-1f, 1f), 0f, 0f), viewY = new Vector4(n(-1f, 1f), n(-1f, 1f), 0f, 0f), viewZ = new Vector4(n(-1f, 1f), n(-1f, 1f), 0f, 0f),
                positionAndInverseProjection = new Vector4(n(-2f, 2f), n(-2f, 2f), n(-20f, -.2f), n(.3f, 2f)),
                orthoParams = new Vector4(1f, n(.2f, 8f), 0f, random.Next(2)),
                charStyle = new Vector4(n(-2f, 2f), n(.1f, 4f), n(-.5f, 1.5f), n(0f, 1f)),
                parameters = new Vector4(random.Next(20) == 0 ? 0f : n(.1f, 5f), random.Next(20) == 0 ? 0f : n(-.05f, .05f), n(0f, 1f), 0f)
            };
        }
        static void MeasureCoverage(Input[] samples, Coverage coverage)
        {
            var codes = new HashSet<int>();
            foreach (var s in samples)
            {
                if (s.tangent.w > 0f) coverage.tangentPositive++; else coverage.tangentNegative++;
                float radius = s.uvAndColors.x * s.uvAndColors.x + s.uvAndColors.y * s.uvAndColors.y;
                if (radius > 1f) coverage.uvOutsideUnitDisk++; if (radius == 1f) coverage.uvAtUnitDisk++;
                if (s.normal == Vector4.zero && s.tangent == Vector4.zero) coverage.zeroWorldDirection++;
                if (s.uvAndColors.x == 0f && s.uvAndColors.y == 0f && s.viewZ == Vector4.zero) coverage.axialViewDirection++;
                if (s.orthoParams.w == 0f) coverage.orthoZero++; if (s.orthoParams.w == 1f) coverage.orthoOne++;
                if (s.charStyle.w > .5f) coverage.styleEnabled++; else coverage.styleDisabled++;
                if (s.charStyle.w == .5f) coverage.styleAtHalf++;
                if (s.parameters.x == 0f) coverage.widthZero++;
                if (s.parameters.y == 0f) coverage.depthOffsetZero++; else if (s.parameters.y > 0f) coverage.depthOffsetPositive++; else coverage.depthOffsetNegative++;
                if (s.uvAndColors.w == .501999974f) coverage.greenAtOffsetOrigin++;
                codes.Add(((int)(255f * s.parameters.z)) & 3);
            }
            coverage.faceDistinctCodes = codes.Count;
            if (samples.Length < Count || coverage.faceDistinctCodes != 4 || coverage.tangentPositive == 0 || coverage.tangentNegative == 0
                || coverage.zeroWorldDirection == 0 || coverage.axialViewDirection == 0 || coverage.styleAtHalf == 0 || coverage.thicknessCurveBoundarySamples == 0)
                throw new InvalidDataException("Outline adversarial coverage is incomplete.");
        }

        // Independent scalar reference preserves instruction sequence without using HLSL helpers.
        static Output Reference(Input s)
        {
            float z = Mathf.Sqrt(1f - Mathf.Min(1f, s.uvAndColors.x * s.uvAndColors.x + s.uvAndColors.y * s.uvAndColors.y));
            var bitangent = new Vector3(s.normal.y * s.tangent.z - s.tangent.y * s.normal.z,
                s.normal.z * s.tangent.x - s.tangent.z * s.normal.x, s.normal.x * s.tangent.y - s.tangent.x * s.normal.y);
            bitangent *= s.tangent.w;
            var objectDirection = bitangent * s.uvAndColors.y;
            objectDirection = new Vector3(s.tangent.x, s.tangent.y, s.tangent.z) * s.uvAndColors.x + objectDirection;
            objectDirection = new Vector3(s.normal.x, s.normal.y, s.normal.z) * z + objectDirection;
            var world = new Vector3(Dot(objectDirection, s.inverseRow0), Dot(objectDirection, s.inverseRow1), Dot(objectDirection, s.inverseRow2));
            world *= 1f / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, world.x * world.x + world.y * world.y + world.z * world.z));
            float dx = s.viewY.x * world.y, dy = s.viewY.y * world.y;
            dx = s.viewX.x * world.x + dx; dy = s.viewX.y * world.x + dy;
            dx = s.viewZ.x * world.z + dx; dy = s.viewZ.y * world.z + dy;
            float inverseLength = 1f / Mathf.Sqrt(dx * dx + dy * dy + 9.99999975e-06f * 9.99999975e-06f);
            dx *= inverseLength; dy *= inverseLength;
            float distance = -s.positionAndInverseProjection.z * s.positionAndInverseProjection.w;
            float f0 = Mathf.Clamp01(distance * 10f), f1 = Mathf.Clamp01(distance - .100000001f), f2 = Mathf.Clamp01(distance * .5f - 1.04999995f);
            float width = .00104999996f * f0;
            float transition = -f0 * .00104999996f + .00499999989f;
            width = f1 * transition + width;
            transition = .00350000011f - width; width = f2 * transition + width;
            transition = s.orthoParams.y * .00499999989f - width; width = s.orthoParams.w * transition + width;
            float style = s.positionAndInverseProjection.z * s.positionAndInverseProjection.w + s.charStyle.x;
            style /= s.charStyle.y; style = Mathf.Min(1f, Mathf.Abs(style));
            style = style * (1f - s.charStyle.z) + s.charStyle.z;
            style = s.charStyle.w > .5f ? style : 1f;
            float vertexWidth = s.parameters.x * s.uvAndColors.z;
            float actualWidth = vertexWidth * width;
            float x = dx * actualWidth, y = dy * actualWidth;
            var displaced = new Vector3(x * style + s.positionAndInverseProjection.x, y * style + s.positionAndInverseProjection.y, s.positionAndInverseProjection.z);
            float rayScale = 1f / Mathf.Sqrt(displaced.x * displaced.x + displaced.y * displaced.y + displaced.z * displaced.z);
            var ray = displaced * rayScale;
            ray *= s.uvAndColors.w - .501999974f;
            displaced = ray * s.parameters.y + displaced;
            float region = -(((int)(255f * s.parameters.z)) & 3) * .200000003f + .899999976f;
            return new Output
            {
                objectDirectionAndFaceRegion = new Vector4(objectDirection.x, objectDirection.y, objectDirection.z, region),
                worldDirection = new Vector4(world.x, world.y, world.z, 0f),
                viewDirectionAndWidthStyle = new Vector4(dx, dy, width, style),
                displacedPosition = new Vector4(displaced.x, displaced.y, displaced.z, 0f)
            };
        }
        static float Dot(Vector3 value, Vector4 row) => value.x * row.x + value.y * row.y + value.z * row.z;
        static float Adjacent(float value, int direction) => BitConverter.ToSingle(BitConverter.GetBytes(BitConverter.ToInt32(BitConverter.GetBytes(value), 0) + direction), 0);
        static void Add(Error error, float actual, float expected, int sample)
        {
            error.scalarCount++;
            if (float.IsNaN(actual) || float.IsInfinity(actual) || float.IsNaN(expected) || float.IsInfinity(expected)) { error.nonFinite++; return; }
            float difference = Mathf.Abs(actual - expected);
            if (difference > error.maximumAbsoluteError) { error.maximumAbsoluteError = difference; error.maximumErrorSample = sample; }
        }
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif
