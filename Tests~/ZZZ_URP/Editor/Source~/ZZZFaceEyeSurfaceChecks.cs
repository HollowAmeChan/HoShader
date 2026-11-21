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
    public static class ZZZFaceEyeSurfaceChecks
    {
        const string ComputeAsset = "Assets/ZZZPreview/Validation/ZZZFaceEyeSurfaceChecks.compute";
        const string IncludeAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZFaceEyeSurface.hlsl";
        const string IncludeDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZFaceEyeSurface.hlsl";
        const string NativeRoot = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/";
        const string Output = "D:/ZZZ_unpack/work/material-validation/face-eye-surface-gpu-report.json";
        const string FaceStem = "miHoYo_Character_NapAvatarStandardFace__8174284373312262851__sub00_pass02_FaceToonDeferred_";
        const string EyeStem = "miHoYo_Character_NapAvatarStandardEye__7755011506878469506__sub00_pass00_CharacterOpaqueEye_";
        const int Count = 4096;
        const int Seed = 0xFEAC31;
        const float Tolerance = .00005f;

        [StructLayout(LayoutKind.Sequential)] struct Input
        {
            public Vector4 vertex, uv, selectedSample, baseSample, noseParameters;
            public Vector4 normal, view, headRow0, headRow1, lookup, diffuse;
        }
        [StructLayout(LayoutKind.Sequential)] struct GpuOutput
        {
            public Vector4 vertex, uvAndFallback, lightmap, normalAndNose;
            public Vector4 lookupCoordinate, decodedLookup, eyeColor, loadedLookup;
        }
        // Evidence DTO fields are assigned by JsonUtility.
        #pragma warning disable 0649
        [Serializable] sealed class NativeMap
        {
            public int BlobIndex;
            public string dxbcSha256;
            public Parameters subProgramParameters;
        }
        [Serializable] sealed class Parameters { public TextureBinding[] textures; public ConstantBuffer[] constantBuffers; }
        [Serializable] sealed class TextureBinding { public string name; public int register; }
        [Serializable] sealed class ConstantBuffer { public string name; public VectorBinding[] vectors; }
        [Serializable] sealed class VectorBinding { public string name; public int byteOffset; }
        #pragma warning restore 0649
        [Serializable] sealed class Source
        {
            public string program, dxbcSha256, parameterMapSha256;
        }
        [Serializable] sealed class Error
        {
            public string name;
            public int scalarCount, exactMismatches, nonFinite, maxErrorSample;
            public float maxAbsoluteError;
            public bool passed;
        }
        [Serializable] sealed class Coverage
        {
            public int nativeBlueByteCases, nativeRedByteCases, packedBlueValues, regions, lookupCells;
            public int selectedGAtPoint4, selectedGAtPoint95, selectedGBetween, selectedGOutside;
            public int flagAtPoint5, positiveAngle, nonPositiveAngle, noseEqualityCases;
        }
        [Serializable] sealed class Report
        {
            public string status = "running", createdAtUtc, failure, graphicsApi, productionIncludeSha256;
            public string scope = "Installed Face/Eye local arithmetic and synthetic integer LUT loads only. Entity light/head producers, native COLOR preservation, pass selection and capture pixel parity are not qualified by this check.";
            public string qualifiedOffsets = "Face PS b4: _Color864, _UseOverlayTex1812, _OverlayTexScale1816, _NoseLineHoriDisp1824, _NoseLineLkDnDisp1828. Face PS b3 _HeadMatrixWS2OS0/1:80/96. Eye VS t1:_EyeColorMap. COLOR.b:+.5 quantization; Eye COLOR.r:truncation.";
            public int sampleCount, seed;
            public float maximumAllowedAbsoluteError = Tolerance;
            public Coverage coverage = new Coverage();
            public List<Source> sources = new List<Source>();
            public List<Error> errors = new List<Error>();
        }

        [MenuItem("HoShader/ZZZ/Validate Face Eye Surface Kernels on GPU")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), seed = Seed,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(), productionIncludeSha256 = Hash(IncludeDisk) };
            Texture2D fixture = null;
            try
            {
                if (!SystemInfo.supportsComputeShaders) throw new NotSupportedException("Compute shaders are unavailable.");
                var face = VerifySource(report, FaceStem + "fragment_DX11PixelSM50_01500", 1500, "19fb654a71207f0e464e3e24d9b10a3695962feb06f1d88b1918c9c0a0f1cbc5");
                VerifySource(report, FaceStem + "vertex_DX11VertexSM50_00060", 60, "b5d50f9126c5ff5ac79f0a47f9eb357cdd60655c373a8950400bff761b23f0dc");
                var eyeFragment = VerifySource(report, EyeStem + "fragment_DX11PixelSM50_00480", 480, "d46cc965e64327043d47073204c13e5ea74f22965c1fad71cb45846148e21634");
                var eyeVertex = VerifySource(report, EyeStem + "vertex_DX11VertexSM50_00000", 0, "8ee10b98fb593715d31656b69d36f9f20ce145563d4c5de39ee87a83c08135b3");
                Require(face.subProgramParameters.textures.Any(t => t.name == "_LightTex" && t.register == 4), "Face LightTex register changed.");
                Require(eyeVertex.subProgramParameters.textures.Any(t => t.name == "_EyeColorMap" && t.register == 1), "Eye VS LUT register changed.");
                Require(!eyeFragment.subProgramParameters.textures.Any(t => t.name == "_EyeColorMap"), "The selected Eye PS identity no longer has the expected texture table.");
                var faceVectors = face.subProgramParameters.constantBuffers.SelectMany(b => b.vectors).ToArray();
                Require(faceVectors.Any(v => v.name == "_NoseLineHoriDisp" && v.byteOffset == 1824)
                    && faceVectors.Any(v => v.name == "_NoseLineLkDnDisp" && v.byteOffset == 1828), "Face nose parameter offsets changed.");
                var project = Directory.GetParent(Application.dataPath).FullName;
                string computeDisk = Path.Combine(project, ComputeAsset);
                Require(File.ReadAllText(computeDisk).Contains("#include \"" + IncludeAsset + "\""), "The GPU check must include the production implementation.");
                AssetDatabase.ImportAsset(ComputeAsset, ImportAssetOptions.ForceSynchronousImport);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputeAsset);
                if (!compute) throw new FileNotFoundException("Face/Eye GPU compute asset is missing.", ComputeAsset);
                var samples = Samples(report.coverage);
                report.sampleCount = samples.Length;
                Require(Marshal.SizeOf<Input>() == 176 && Marshal.SizeOf<GpuOutput>() == 128, "GPU structured-buffer stride differs from the declared fixture layout.");
                var colors = new Color[256];
                for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) colors[y * 16 + x] = LookupTexel(x, y);
                fixture = new Texture2D(16, 16, TextureFormat.RGBAFloat, false, true);
                fixture.SetPixels(colors); fixture.Apply(false, false);
                var gpu = new GpuOutput[samples.Length];
                using (var input = new ComputeBuffer(samples.Length, 176))
                using (var output = new ComputeBuffer(samples.Length, 128))
                {
                    int kernel = compute.FindKernel("ValidateFaceEyeSurface");
                    input.SetData(samples);
                    compute.SetInt("_FaceEyeCount", samples.Length);
                    compute.SetBuffer(kernel, "_FaceEyeInputs", input);
                    compute.SetBuffer(kernel, "_FaceEyeOutputs", output);
                    compute.SetTexture(kernel, "_EyeLookupFixture", fixture);
                    compute.Dispatch(kernel, (samples.Length + 63) / 64, 1, 1);
                    output.GetData(gpu);
                }
                var errors = new[] { NewError("Blue bitfield and regions"), NewError("UV and fallback selection"), NewError("Lightmap channel decode"),
                    NewError("Geometric normal"), NewError("Nose selector"), NewError("Eye integer coordinate"), NewError("Eye texel decode"),
                    NewError("Eye color application"), NewError("Eye integer texture load") };
                for (int i = 0; i < samples.Length; i++) Compare(samples[i], gpu[i], i, errors);
                foreach (var error in errors)
                {
                    error.passed = error.maxAbsoluteError <= Tolerance && error.exactMismatches == 0 && error.nonFinite == 0;
                    report.errors.Add(error);
                }
                Require(errors.All(e => e.passed), "A Face/Eye kernel differs from its independent scalar reference. Inspect the error groups.");
                report.status = "passed-face-eye-surface-gpu-numeric-validation";
            }
            catch (Exception error)
            {
                report.status = "failed"; report.failure = error.ToString(); throw;
            }
            finally
            {
                if (fixture) UnityEngine.Object.DestroyImmediate(fixture);
                Directory.CreateDirectory(Path.GetDirectoryName(Output));
                File.WriteAllText(Output, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_FACE_EYE_SURFACE_GPU " + report.status + " samples=" + report.sampleCount);
        }

        static NativeMap VerifySource(Report report, string stem, int blob, string hash)
        {
            string path = NativeRoot + stem + ".parameters.json";
            var source = JsonUtility.FromJson<NativeMap>(File.ReadAllText(path));
            Require(source.BlobIndex == blob && source.dxbcSha256 == hash && Hash(NativeRoot + stem + ".dxbc") == hash,
                "Pinned Face/Eye bytecode or parameter map differs: " + stem);
            report.sources.Add(new Source { program = stem, dxbcSha256 = hash, parameterMapSha256 = Hash(path) });
            return source;
        }
        static Input[] Samples(Coverage coverage)
        {
            var random = new System.Random(Seed);
            var samples = new List<Input>(Count);
            for (int code = 0; code < 256; code++)
            {
                var value = RandomInput(random);
                value.vertex.x = code / 255f; value.vertex.y = code / 255f;
                samples.Add(value); coverage.nativeBlueByteCases++; coverage.nativeRedByteCases++;
            }
            var greenEdges = new[] { Adjacent(.4f, -1), .4f, Adjacent(.4f, 1), Adjacent(.95f, -1), .95f, Adjacent(.95f, 1), -1f, 0f, .7f, 1f, 2f };
            var flags = new[] { -1f, 0f, Adjacent(.5f, -1), .5f, Adjacent(.5f, 1), 1f, 16f };
            foreach (float green in greenEdges) foreach (float flag in flags) foreach (float angle in new[] { -1f, 0f, 1f })
            {
                var value = RandomInput(random); value.selectedSample.y = green; value.noseParameters.x = flag; value.vertex.z = angle; samples.Add(value);
            }
            foreach (float code in new[] { Adjacent(.6f, -1), .6f, Adjacent(.6f, 1), Adjacent(.8f, -1), .8f, Adjacent(.8f, 1) })
            {
                var value = RandomInput(random); value.vertex.w = code; samples.Add(value);
            }
            foreach (float alpha in new[] { -.01f, 0f, .01f, Adjacent(1f, -1), 1f, Adjacent(1f, 1) })
            {
                var value = RandomInput(random); value.view = new Vector4(0, 1, 0, 0); value.headRow0 = Vector4.zero;
                value.headRow1 = new Vector4(0, .5f, 0, 0); value.noseParameters.y = .5f; value.noseParameters.z = .5f;
                value.noseParameters.w = alpha; samples.Add(value); if (alpha == 0f) coverage.noseEqualityCases++;
            }
            while (samples.Count < Count) samples.Add(RandomInput(random));
            var packed = new HashSet<uint>(); var regions = new HashSet<int>(); var cells = new HashSet<int>();
            foreach (var value in samples)
            {
                uint blue = (uint)(value.vertex.y * 255f + .5f); packed.Add(blue);
                float region = -(float)(blue & 3u) * .2f + .9f; regions.Add(region < .6f ? 2 : region < .8f ? 1 : 0);
                uint red = (uint)(255f * value.vertex.x); cells.Add((int)red);
                float green = Mathf.Clamp01(value.selectedSample.y);
                if (green == .4f) coverage.selectedGAtPoint4++;
                if (green == .95f) coverage.selectedGAtPoint95++;
                if (green > .4f && green < .95f) coverage.selectedGBetween++; else coverage.selectedGOutside++;
                if (value.noseParameters.x == .5f) coverage.flagAtPoint5++;
                if (value.vertex.z > 0f) coverage.positiveAngle++; else coverage.nonPositiveAngle++;
            }
            coverage.packedBlueValues = packed.Count; coverage.regions = regions.Count; coverage.lookupCells = cells.Count;
            Require(packed.Count == 256 && regions.Count == 3 && cells.Count == 256 && coverage.selectedGAtPoint4 > 0
                && coverage.selectedGAtPoint95 > 0 && coverage.flagAtPoint5 > 0 && coverage.noseEqualityCases > 0, "Missing Face/Eye edge coverage.");
            return samples.ToArray();
        }
        static Input RandomInput(System.Random random)
        {
            var normal = new Vector3(Next(random, -.8f, .8f), Next(random, -.8f, .8f), Next(random, .5f, 2f));
            var view = new Vector3(Next(random, -1f, 1f), Next(random, -1f, 1f), Next(random, .3f, 1f)).normalized;
            return new Input
            {
                vertex = new Vector4(Next(random, 0f, 1f), Next(random, 0f, 1f), Next(random, -1f, 1f), Next(random, -.2f, 1.2f)),
                uv = RandomVector(random, -1f, 2f), selectedSample = RandomVector(random, -.5f, 1.5f), baseSample = RandomVector(random, -.5f, 1.5f),
                noseParameters = new Vector4(Next(random, -.5f, 16f), Next(random, -.5f, 1.5f), Next(random, -.5f, 1.5f), Next(random, -.2f, 1.2f)),
                normal = new Vector4(normal.x, normal.y, normal.z, 0), view = new Vector4(view.x, view.y, view.z, 0),
                headRow0 = RandomVector(random, -1f, 1f), headRow1 = RandomVector(random, -1f, 1f), lookup = RandomVector(random, -1f, 3f), diffuse = RandomVector(random, -1f, 3f)
            };
        }
        static void Compare(Input a, GpuOutput b, int index, Error[] errors)
        {
            uint packed = (uint)(a.vertex.y * 255f + .5f);
            float regionCode = -(float)(packed & 3u) * .200000003f + .899999976f;
            int region = regionCode < .600000024f ? 2 : regionCode < .800000012f ? 1 : 0;
            Add(errors[0], b.vertex.x, packed, index, true); Add(errors[0], b.vertex.y, packed & 16u, index, true);
            Add(errors[0], b.vertex.z, regionCode, index); Add(errors[0], b.vertex.w, region, index, true);
            bool positive = a.vertex.z > 0f;
            Add(errors[1], b.uvAndFallback.x, positive ? 1f - a.uv.x : a.uv.x, index);
            Add(errors[1], b.uvAndFallback.y, a.uv.y, index);
            Add(errors[1], b.uvAndFallback.z, positive ? a.uv.w : a.uv.z, index);
            Add(errors[1], b.uvAndFallback.w, a.vertex.w < .600000024f ? 2f : a.vertex.w < .800000012f ? 1f : 0f, index, true);
            float r = Mathf.Clamp01(a.selectedSample.x), g = Mathf.Clamp01(a.selectedSample.y), alpha = Mathf.Clamp01(a.selectedSample.w);
            Add(errors[2], b.lightmap.x, a.noseParameters.x > .5f ? r : a.uv.z, index);
            Add(errors[2], b.lightmap.y, g > .400000006f && g < .949999988f ? g : Mathf.Clamp01(a.baseSample.y), index);
            Add(errors[2], b.lightmap.z, a.noseParameters.x > .5f ? alpha : 1f, index);
            Add(errors[2], b.lightmap.w, Mathf.Clamp01(a.baseSample.z), index);
            float inverse = 1f / Mathf.Sqrt(a.normal.x * a.normal.x + a.normal.y * a.normal.y + a.normal.z * a.normal.z);
            Add(errors[3], b.normalAndNose.x, a.normal.x * inverse, index); Add(errors[3], b.normalAndNose.y, a.normal.y * inverse, index); Add(errors[3], b.normalAndNose.z, a.normal.z * inverse, index);
            float horizontal = a.headRow0.x * a.view.x + a.headRow0.y * a.view.y + a.headRow0.z * a.view.z;
            float vertical = a.headRow1.x * a.view.x + a.headRow1.y * a.view.y + a.headRow1.z * a.view.z;
            float threshold = Mathf.Clamp01((.850000024f + horizontal) * 1.33333337f);
            threshold = threshold * (a.noseParameters.y - a.noseParameters.z) + a.noseParameters.z;
            float selector = Mathf.Clamp01((vertical - threshold) * 50f);
            Add(errors[4], b.normalAndNose.w, selector - a.noseParameters.w >= 0f ? 1f : 0f, index, true);
            uint red = (uint)(255f * a.vertex.x); int x = (int)(red & 15u), y = 15 - (int)(red >> 4);
            Add(errors[5], b.lookupCoordinate.x, x, index, true); Add(errors[5], b.lookupCoordinate.y, y, index, true);
            var texel = LookupTexel(x, y);
            for (int channel = 0; channel < 4; channel++)
            {
                float scale = channel < 3 ? 2f : 1f;
                Add(errors[6], b.decodedLookup[channel], a.lookup[channel] * scale, index);
                Add(errors[7], b.eyeColor[channel], a.diffuse[channel] * a.lookup[channel], index);
                Add(errors[8], b.loadedLookup[channel], texel[channel] * scale, index);
            }
        }
        static Color LookupTexel(int x, int y) => new Color(x * .125f, y * .0625f, (x + 16 * y) * .0078125f, (x ^ y) * .0625f);
        static Error NewError(string name) => new Error { name = name };
        static void Add(Error error, float actual, float expected, int sample, bool exact = false)
        {
            error.scalarCount++;
            if (float.IsNaN(actual) || float.IsInfinity(actual) || float.IsNaN(expected) || float.IsInfinity(expected)) { error.nonFinite++; return; }
            if (exact && actual != expected) error.exactMismatches++;
            float absolute = Mathf.Abs(actual - expected);
            if (absolute > error.maxAbsoluteError) { error.maxAbsoluteError = absolute; error.maxErrorSample = sample; }
        }
        static Vector4 RandomVector(System.Random random, float minimum, float maximum) => new Vector4(Next(random, minimum, maximum), Next(random, minimum, maximum), Next(random, minimum, maximum), Next(random, minimum, maximum));
        static float Next(System.Random random, float minimum, float maximum) => minimum + (float)random.NextDouble() * (maximum - minimum);
        static float Adjacent(float value, int step) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) + step);
        static void Require(bool condition, string detail) { if (!condition) throw new InvalidDataException(detail); }
        static string Hash(string path) { using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
    }
}
#endif
