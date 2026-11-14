using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using HoShader.ZMDURP;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>New multi-mip sampling fixtures; never rewrites historical whole-PS expectations.</summary>
    public static class EndfieldNativeMipBiasGpuChecks
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const int TextureSize = 64, Width = 64, Height = 8, MipCount = 7;
        const float FilterTolerance = 0.004f, MipTagTolerance = 0.00001f;
        static readonly int[] Pixels = { 3, 17, 39, 57 };
        static readonly string[] Modes = { "surface-base", "native-cmm-clamp", "native-highlight", "hair-line-production",
            "wrong-trilinear", "wrong-line-biased", "urp-control", "unbiased-reference", "surface-packed", "derivative-and-bias" };

        [Serializable] sealed class Proof { public string path, sha256; public long bytes; }
        [Serializable] sealed class Fixture
        {
            public string name;
            public bool nativeSurface, nativeOverride;
            public float nativeBias, urpBias, implicitLod, uvScale, uvOffset;
            public float DirectBias => nativeOverride ? nativeBias : urpBias;
            public float SurfaceBias => nativeSurface ? DirectBias : urpBias;
        }
        [Serializable] sealed class FrozenExpectation
        {
            public string fixture, mode;
            public int pixelX, pixelY, selectedMip;
            public float implicitLod, effectiveBias, absoluteTolerance, mipTagTolerance;
            public Color expected, mipPointReference;
            public bool negativeControl, expectedToDiffer;
        }
        [Serializable] sealed class Row
        {
            public FrozenExpectation frozen;
            public Color gpu;
            public float maximumAbsoluteError, mipTagError, separationFromMipPoint;
            public bool finite, passed, negativeControlSeparated;
        }
        [Serializable] sealed class BindingCheck
        {
            public string fixture;
            public Vector4 urpBefore, urpAfter, nativeState;
            public bool urpUnchanged, nativeStateCorrect;
        }
        [Serializable] sealed class QualityContract
        {
            public string schema = "endfield-native-mip-bias-quality-contract-v1";
            public string invariant = "Under ForceEnable, static native Repeat/Clamp and the diagnostic must equal their Disable physical-model-passing baseline, within the original per-row tolerance and red-tag tolerance.";
            public string assetControl = "Under ForceEnable, texture-owned wrong-trilinear/URP samplers and compatibility Base/Packed must differ in red mip tag by more than 0.01 from their Disable physical-model-passing baseline. Compatibility Base/Packed must equal the ForceEnable URP control.";
            public int invariantObservations = 152, assetControlObservations = 48;
            public float minimumAssetMipTagSeparation = .01f;
        }
        [Serializable] sealed class QualityRow
        {
            public string fixture, mode;
            public int pixelX, pixelY;
            public Color baseline, gpu;
            public float maximumAbsoluteError, mipTagDifference;
            public bool invariantExpected, finite, baselinePassed, passed;
        }
        [Serializable] sealed class FixtureDocument
        {
            public string schema = "endfield-native-mip-bias-fixtures-v1";
            public string expectedBoundary = "Analytic implicit derivative LOD and CPU bilinear/mip-point reference, frozen before first GPU draw. Each mip has a distinct exact red tag, a spatial green gradient and a spatial blue alternating pattern. Wrong trilinear is a separate physical control, not an alternative expected for production.";
            public int textureSize = TextureSize, mipCount = MipCount, width = Width, height = Height;
            public float filterTolerance = FilterTolerance, mipTagTolerance = MipTagTolerance;
            public List<Fixture> fixtures = new List<Fixture>();
            public List<FrozenExpectation> observations = new List<FrozenExpectation>();
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-mip-bias-gpu-v2";
            public string startedUtc, completedUtc, unity, api, device, colorSpace, error;
            public string anisotropicFilteringBefore, anisotropicFilteringDuring, anisotropicFilteringForced, anisotropicFilteringRestored;
            public string boundary = "Production sampling include plus actual NativeHairSetup/CMM/Highlight functions; synthetic authored multiple mips with implicit pixel derivatives, no game operation or new capture. This is sampler/bias transport validation, not full shader, texture or image parity.";
            public bool passed, fixturesFrozenBeforeGpu, noAsyncCompilation, allPixelsFinite;
            public bool invalidBiasRejected, hairLineMatchesUnbiasedReference, legacyFollowsUrp, nonNativeIgnoresNativeOverride;
            public bool wrongTrilinearSeparated, wrongHairBiasSeparated, anisotropicFilteringDisabled, anisotropicFilteringWasRestored;
            public bool nativeForceEnableInvariant, assetSamplerForceEnableChanges, compatibilityForceEnableFollowsUrp;
            public int drawCalls, observationCount, forcedObservationCount, synchronousCompilations;
            public Proof fixtures, qualityContract, generatedShader, bilinearMipPayload, trilinearMipPayload;
            public List<Proof> production = new List<Proof>(), gpuReadbacks = new List<Proof>();
            public List<BindingCheck> bindings = new List<BindingCheck>();
            public List<Row> rows = new List<Row>();
            public List<QualityRow> forcedRows = new List<QualityRow>();
        }

        public static void Run()
        {
            string output = Path.GetFullPath(Argument("-endfieldNativeMipBiasOutput"));
            Require(!Directory.Exists(output), "Refusing to overwrite an existing mip-bias run.");
            Directory.CreateDirectory(output);
            var report = new Report { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName,
                colorSpace = QualitySettings.activeColorSpace.ToString(), allPixelsFinite = true };
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            AnisotropicFiltering oldAnisotropic = QualitySettings.anisotropicFiltering;
            report.anisotropicFilteringBefore = oldAnisotropic.ToString();
            Vector4 oldUrp = Shader.GetGlobalVector("_GlobalMipBias"), oldNative = Shader.GetGlobalVector(EndfieldExternalInputs.NativeMipBias);
            var disposables = new List<Object>();
            string temporary = null;
            try
            {
                Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "Real GPU is required; do not use -nographics.");
                Require(QualitySettings.activeColorSpace == ColorSpace.Linear, "Probe requires a Linear project.");
                // ForceEnable overrides texture.anisoLevel=1. With this deliberately one-dimensional
                // footprint that changes mip selection, so isolate the intended non-anisotropic
                // bilinear/mip-point contract, and restore the project's quality policy on exit.
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                report.anisotropicFilteringDuring = QualitySettings.anisotropicFiltering.ToString();
                report.anisotropicFilteringDisabled = QualitySettings.anisotropicFiltering == AnisotropicFiltering.Disable;
                Require(report.anisotropicFilteringDisabled, "Could not disable anisotropic filtering for the mip-point fixture.");
                string input = Resolve(Package + "/Runtime/Shaders/EndfieldInput.hlsl");
                string lighting = Resolve(Package + "/Runtime/Shaders/EndfieldLighting.hlsl");
                foreach (string file in new[] { "EndfieldInput.hlsl", "EndfieldNativeSampling.hlsl", "EndfieldLighting.hlsl", "EndfieldHair.hlsl", "EndfieldSkin.hlsl" })
                    report.production.Add(FileProof(Resolve(Package + "/Runtime/Shaders/" + file)));
                report.production.Add(FileProof(Resolve(Package + "/Runtime/EndfieldExternalInputs.cs")));
                var fixtures = CreateFixtures();
                string fixturePath = Path.Combine(output, "native-mip-bias-fixtures.json");
                File.WriteAllText(fixturePath, JsonUtility.ToJson(fixtures, true)); report.fixtures = FileProof(fixturePath);
                string qualityPath = Path.Combine(output, "native-mip-bias-quality-contract.json");
                File.WriteAllText(qualityPath, JsonUtility.ToJson(new QualityContract(), true)); report.qualityContract = FileProof(qualityPath);
                report.fixturesFrozenBeforeGpu = report.drawCalls == 0;
                temporary = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldNativeMipBiasGpu");
                Directory.CreateDirectory(temporary);
                string shaderAsset = temporary + "/NativeMipBiasProbe.shader";
                string source = ShaderSource(input.Replace('\\', '/'), lighting.Replace('\\', '/'));
                File.WriteAllText(shaderAsset, source);
                string savedShader = Path.Combine(output, "NativeMipBiasProbe.shader.txt");
                File.WriteAllText(savedShader, source); report.generatedShader = FileProof(savedShader);
                AssetDatabase.ImportAsset(shaderAsset, ImportAssetOptions.ForceSynchronousImport);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderAsset);
                Require(shader != null, "Probe shader import failed.");
                var material = new Material(shader); disposables.Add(material);
                ShaderUtil.allowAsyncCompilation = false; report.noAsyncCompilation = true;
                ShaderUtil.CompilePass(material, 0, true); report.synchronousCompilations++;
                Require(ShaderUtil.IsPassCompiled(material, 0), "Synchronous probe pass is not compiled.");
                Require(!ShaderUtil.GetShaderMessages(shader).Any(x => x.severity == ShaderCompilerMessageSeverity.Error), "Probe shader has compilation errors.");
                Texture2D bilinear = MakeTexture(FilterMode.Bilinear), trilinear = MakeTexture(FilterMode.Trilinear);
                disposables.Add(bilinear); disposables.Add(trilinear);
                string bilinearPath = Path.Combine(output, "bilinear-authored-mips-rgba32f.bin");
                string trilinearPath = Path.Combine(output, "trilinear-authored-mips-rgba32f.bin");
                File.WriteAllBytes(bilinearPath, bilinear.GetRawTextureData<byte>().ToArray()); report.bilinearMipPayload = FileProof(bilinearPath);
                File.WriteAllBytes(trilinearPath, trilinear.GetRawTextureData<byte>().ToArray()); report.trilinearMipPayload = FileProof(trilinearPath);
                Require(report.bilinearMipPayload.sha256 == report.trilinearMipPayload.sha256, "Control textures must have identical authored mip pixels.");
                foreach (string texture in new[] { "_BaseMap", "_PackedMap", "_BumpMap", "_HairLineMap", "_SDFMask", "_FaceLipMap" }) material.SetTexture(texture, bilinear);
                material.SetTexture("_WrongTrilinear", trilinear);
                material.SetTextureScale("_HairLineMap", Vector2.one); material.SetTextureOffset("_HairLineMap", Vector2.zero);
                material.SetVector("_HighlightMapVector", Vector4.zero); material.SetFloat("_MaterialType", 3);
                material.SetFloat("_UseBumpMap", 0); material.SetFloat("_UseSpecBumpMap", 0); material.SetFloat("_UseLineMap", 1);
                var target = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                target.Create(); disposables.Add(target);
                Require(target.IsCreated() && !target.sRGB, "Linear float render target unavailable.");
                var readback = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true); disposables.Add(readback);
                using (var invalid = new CommandBuffer())
                {
                    try { EndfieldExternalInputs.BindNativeSurfaceMipBias(invalid, float.NaN); }
                    catch (ArgumentOutOfRangeException) { report.invalidBiasRejected = true; }
                }
                for (int phase = 0; phase < 2; phase++)
                {
                if (phase == 1)
                {
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                    report.anisotropicFilteringForced = QualitySettings.anisotropicFiltering.ToString();
                    Require(QualitySettings.anisotropicFiltering == AnisotropicFiltering.ForceEnable, "Could not force anisotropic filtering for the quality control.");
                }
                foreach (var fixture in fixtures.fixtures)
                {
                    Shader.SetGlobalVector("_GlobalMipBias", new Vector4(fixture.urpBias, Mathf.Pow(2, fixture.urpBias), 0, 0));
                    var binding = new BindingCheck { fixture = (phase == 0 ? "disable/" : "force-enable/") + fixture.name, urpBefore = Shader.GetGlobalVector("_GlobalMipBias") };
                    using (var command = new CommandBuffer())
                    {
                        EndfieldExternalInputs.ClearNativeSurfaceMipBias(command);
                        if (fixture.nativeOverride) EndfieldExternalInputs.BindNativeSurfaceMipBias(command, fixture.nativeBias);
                        Graphics.ExecuteCommandBuffer(command);
                    }
                    binding.urpAfter = Shader.GetGlobalVector("_GlobalMipBias");
                    binding.nativeState = Shader.GetGlobalVector(EndfieldExternalInputs.NativeMipBias);
                    binding.urpUnchanged = binding.urpAfter == binding.urpBefore;
                    binding.nativeStateCorrect = binding.nativeState == (fixture.nativeOverride ? new Vector4(1, fixture.nativeBias, 0, 0) : Vector4.zero);
                    report.bindings.Add(binding);
                    material.SetFloat("_NativeIllumination", fixture.nativeSurface ? 1 : 0);
                    material.SetFloat("_HairNative", fixture.nativeSurface ? 1 : 0);
                    material.SetFloat("_SkinNative", 0); material.SetFloat("_EyeNative", 0);
                    for (int mode = 0; mode < Modes.Length; mode++)
                    {
                        using (var command = new CommandBuffer())
                        {
                            command.SetGlobalVector("_EndfieldMipProbe", new Vector4(fixture.uvScale, Width, fixture.uvOffset, .375f));
                            command.SetGlobalFloat("_EndfieldMipProbeMode", mode);
                            command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, Width, Height));
                            command.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN));
                            command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                            Graphics.ExecuteCommandBuffer(command); report.drawCalls++;
                        }
                        var previous = RenderTexture.active;
                        try { RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); readback.Apply(false, false); }
                        finally { RenderTexture.active = previous; }
                        bool finite = readback.GetPixels().All(Finite); report.allPixelsFinite &= finite;
                        string raw = Path.Combine(output, (phase == 0 ? "" : "force-enable-") + fixture.name + "-" + Modes[mode] + "-rgba32f.bin");
                        File.WriteAllBytes(raw, readback.GetRawTextureData<byte>().ToArray()); report.gpuReadbacks.Add(FileProof(raw));
                        foreach (var frozen in fixtures.observations.Where(x => x.fixture == fixture.name && x.mode == Modes[mode]))
                        {
                            if (phase == 1)
                            {
                                var baseline = report.rows.Single(x => x.frozen.fixture == fixture.name && x.frozen.mode == Modes[mode] && x.frozen.pixelX == frozen.pixelX);
                                bool invariant = mode != 4 && mode != 6 && (fixture.nativeSurface || (mode != 0 && mode != 8));
                                var quality = new QualityRow { fixture = fixture.name, mode = Modes[mode], pixelX = frozen.pixelX, pixelY = frozen.pixelY,
                                    baseline = baseline.gpu, gpu = readback.GetPixel(frozen.pixelX, frozen.pixelY), invariantExpected = invariant,
                                    finite = finite, baselinePassed = baseline.passed };
                                quality.maximumAbsoluteError = Error(quality.gpu, quality.baseline);
                                quality.mipTagDifference = Mathf.Abs(quality.gpu.r - quality.baseline.r);
                                quality.passed = finite && baseline.passed && (invariant
                                    ? quality.maximumAbsoluteError <= frozen.absoluteTolerance && quality.mipTagDifference <= frozen.mipTagTolerance
                                    : quality.mipTagDifference > .01f);
                                report.forcedRows.Add(quality);
                                continue;
                            }
                            var row = new Row { frozen = frozen, gpu = readback.GetPixel(frozen.pixelX, frozen.pixelY), finite = finite };
                            row.maximumAbsoluteError = Error(row.gpu, frozen.expected);
                            row.mipTagError = Mathf.Abs(row.gpu.r - frozen.expected.r);
                            row.separationFromMipPoint = Mathf.Abs(row.gpu.r - frozen.mipPointReference.r);
                            row.negativeControlSeparated = !frozen.expectedToDiffer || row.separationFromMipPoint > .01f;
                            row.passed = row.finite && row.maximumAbsoluteError <= frozen.absoluteTolerance
                                && row.mipTagError <= frozen.mipTagTolerance && row.negativeControlSeparated;
                            report.rows.Add(row);
                        }
                    }
                }
                }
                report.observationCount = report.rows.Count;
                report.forcedObservationCount = report.forcedRows.Count;
                report.hairLineMatchesUnbiasedReference = CompareModes(report, "hair-line-production", "unbiased-reference", _ => true);
                report.legacyFollowsUrp = CompareModes(report, "surface-base", "urp-control", x => x == "native-default-follows-urp");
                report.nonNativeIgnoresNativeOverride = CompareModes(report, "surface-base", "urp-control", x => x == "compatibility-material");
                report.wrongTrilinearSeparated = NegativeControlPassed(report, "wrong-trilinear");
                report.wrongHairBiasSeparated = NegativeControlPassed(report, "wrong-line-biased");
                var invariantRows = report.forcedRows.Where(x => x.invariantExpected).ToArray();
                var assetRows = report.forcedRows.Where(x => !x.invariantExpected).ToArray();
                report.nativeForceEnableInvariant = invariantRows.Length == 152 && invariantRows.All(x => x.passed);
                report.assetSamplerForceEnableChanges = assetRows.Length == 48 && assetRows.All(x => x.passed);
                report.compatibilityForceEnableFollowsUrp = report.forcedRows.Where(x => x.fixture == "compatibility-material" && (x.mode == "surface-base" || x.mode == "surface-packed"))
                    .All(x => x.passed && Error(x.gpu, report.forcedRows.Single(y => y.fixture == x.fixture && y.mode == "urp-control" && y.pixelX == x.pixelX).gpu) <= MipTagTolerance);
                report.passed = report.fixturesFrozenBeforeGpu && report.synchronousCompilations == 1 && report.drawCalls == 100
                    && report.observationCount == 200 && report.rows.All(x => x.passed) && report.bindings.All(x => x.urpUnchanged && x.nativeStateCorrect)
                    && report.anisotropicFilteringDisabled && report.invalidBiasRejected && report.allPixelsFinite && report.hairLineMatchesUnbiasedReference && report.legacyFollowsUrp
                    && report.nonNativeIgnoresNativeOverride && report.wrongTrilinearSeparated && report.wrongHairBiasSeparated
                    && report.forcedObservationCount == 200 && report.nativeForceEnableInvariant && report.assetSamplerForceEnableChanges && report.compatibilityForceEnableFollowsUrp;
                Require(report.passed, "Native mip-bias GPU matrix failed; inspect immutable report and raw readbacks.");
            }
            catch (Exception error) { report.error = error.ToString(); report.passed = false; Debug.LogException(error); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                QualitySettings.anisotropicFiltering = oldAnisotropic;
                report.anisotropicFilteringRestored = QualitySettings.anisotropicFiltering.ToString();
                report.anisotropicFilteringWasRestored = QualitySettings.anisotropicFiltering == oldAnisotropic;
                report.passed &= report.anisotropicFilteringWasRestored;
                Shader.SetGlobalVector("_GlobalMipBias", oldUrp); Shader.SetGlobalVector(EndfieldExternalInputs.NativeMipBias, oldNative);
                Shader.SetGlobalVector("_EndfieldMipProbe", Vector4.zero); Shader.SetGlobalFloat("_EndfieldMipProbeMode", 0);
                foreach (var item in disposables) if (item) Object.DestroyImmediate(item);
                if (temporary != null) AssetDatabase.DeleteAsset(temporary);
                report.completedUtc = DateTime.UtcNow.ToString("O");
                File.WriteAllText(Path.Combine(output, "native-mip-bias-gpu.json"), JsonUtility.ToJson(report, true));
                Debug.Log("ENDFIELD_NATIVE_MIP_BIAS_GPU passed=" + report.passed + "; " + output);
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static FixtureDocument CreateFixtures()
        {
            var result = new FixtureDocument();
            result.fixtures.Add(new Fixture { name = "native-default-follows-urp", nativeSurface = true, nativeOverride = false, nativeBias = -1, urpBias = .5f, implicitLod = 2.25f, uvOffset = -.7f });
            result.fixtures.Add(new Fixture { name = "captured-minus-one", nativeSurface = true, nativeOverride = true, nativeBias = -1, urpBias = .75f, implicitLod = 2.25f, uvOffset = -.7f });
            result.fixtures.Add(new Fixture { name = "positive-native-bias", nativeSurface = true, nativeOverride = true, nativeBias = .5f, urpBias = -1, implicitLod = 2.25f, uvOffset = .17f });
            result.fixtures.Add(new Fixture { name = "different-implicit-derivative", nativeSurface = true, nativeOverride = true, nativeBias = -1, urpBias = 1, implicitLod = 3.25f, uvOffset = -.31f });
            result.fixtures.Add(new Fixture { name = "compatibility-material", nativeSurface = false, nativeOverride = true, nativeBias = -1, urpBias = .5f, implicitLod = 2.25f, uvOffset = -.7f });
            foreach (var fixture in result.fixtures)
            {
                fixture.uvScale = Mathf.Pow(2, fixture.implicitLod) * Width / TextureSize;
                for (int mode = 0; mode < Modes.Length; mode++) foreach (int x in Pixels)
                {
                    float u = (x + .5f) / Width * fixture.uvScale + fixture.uvOffset;
                    float bias = mode == 1 || mode == 2 || mode == 5 ? fixture.DirectBias
                        : mode == 3 || mode == 7 ? 0 : mode == 6 ? fixture.urpBias : fixture.SurfaceBias;
                    float lod = fixture.implicitLod + bias;
                    int mip = Mathf.Clamp(Mathf.FloorToInt(lod + .5f), 0, MipCount - 1);
                    bool clamp = mode == 1;
                    Color expected = SampleMip(mip, u, clamp), reference = expected;
                    if (mode == 4) expected = SampleTrilinear(lod, u);
                    if (mode == 3 || mode == 5 || mode == 7)
                    {
                        expected = new Color(expected.r, 0, 0, 1);
                        reference = new Color(SampleMip(Mathf.Clamp(Mathf.FloorToInt(fixture.implicitLod + .5f), 0, MipCount - 1), u, false).r, 0, 0, 1);
                    }
                    if (mode == 9) expected = reference = new Color(fixture.implicitLod, fixture.SurfaceBias, fixture.urpBias, fixture.nativeOverride ? 1 : 0);
                    result.observations.Add(new FrozenExpectation { fixture = fixture.name, mode = Modes[mode], pixelX = x, pixelY = 3,
                        selectedMip = mode == 9 ? -1 : mip, implicitLod = fixture.implicitLod, effectiveBias = bias,
                        expected = expected, mipPointReference = reference, negativeControl = mode == 4 || mode == 5,
                        expectedToDiffer = (mode == 4 || mode == 5) && Mathf.Abs(expected.r - reference.r) > .01f,
                        absoluteTolerance = mode == 9 ? .0005f : FilterTolerance,
                        mipTagTolerance = mode == 4 ? .001f : mode == 9 ? .0005f : MipTagTolerance });
                }
            }
            return result;
        }

        static Texture2D MakeTexture(FilterMode filter)
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBAFloat, true, true)
            { filterMode = filter, wrapMode = TextureWrapMode.Repeat, anisoLevel = 1, mipMapBias = 0, name = "AuthoredMips-" + filter };
            Require(texture.mipmapCount == MipCount, "Unexpected complete mip count.");
            for (int mip = 0; mip < MipCount; mip++)
            {
                int size = Mathf.Max(1, TextureSize >> mip); var colors = new Color[size * size];
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) colors[y * size + x] = Texel(mip, size, x);
                texture.SetPixels(colors, mip);
            }
            texture.Apply(false, false); return texture;
        }
        static Color Texel(int mip, int size, int x)
            => new Color((mip + 1) / 8f, (x + .25f) / (size + 1), ((x + mip) & 1) == 0 ? .125f : .875f, 1);
        static Color SampleMip(int mip, float u, bool clamp)
        {
            int size = Mathf.Max(1, TextureSize >> mip); float position = u * size - .5f;
            int lower = Mathf.FloorToInt(position); float fraction = position - lower;
            int a = clamp ? Mathf.Clamp(lower, 0, size - 1) : (lower % size + size) % size;
            int b = clamp ? Mathf.Clamp(lower + 1, 0, size - 1) : ((lower + 1) % size + size) % size;
            return Color.LerpUnclamped(Texel(mip, size, a), Texel(mip, size, b), fraction);
        }
        static Color SampleTrilinear(float lod, float u)
        {
            lod = Mathf.Clamp(lod, 0, MipCount - 1); int low = Mathf.FloorToInt(lod);
            return Color.LerpUnclamped(SampleMip(low, u, false), SampleMip(Mathf.Min(low + 1, MipCount - 1), u, false), lod - low);
        }
        static bool CompareModes(Report report, string first, string second, Func<string, bool> accepts)
        {
            var rows = report.rows.Where(x => x.frozen.mode == first && accepts(x.frozen.fixture)).ToArray();
            return rows.Length > 0 && rows.All(x => Error(x.gpu,
                report.rows.Single(y => y.frozen.fixture == x.frozen.fixture && y.frozen.mode == second && y.frozen.pixelX == x.frozen.pixelX).gpu) <= MipTagTolerance);
        }
        static bool NegativeControlPassed(Report report, string mode)
        {
            var rows = report.rows.Where(x => x.frozen.mode == mode).ToArray();
            return rows.Length == 20 && rows.All(x => x.passed && x.frozen.expectedToDiffer && x.negativeControlSeparated);
        }
        static string Argument(string key) { var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, key); Require(at >= 0 && at + 1 < args.Length, "Missing " + key); return args[at + 1]; }
        static bool Finite(Color color) { for (int i = 0; i < 4; i++) if (float.IsNaN(color[i]) || float.IsInfinity(color[i])) return false; return true; }
        static float Error(Color a, Color b) { float value = 0; for (int i = 0; i < 4; i++) value = Mathf.Max(value, Mathf.Abs(a[i] - b[i])); return value; }
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
        static Proof FileProof(string path) { var bytes = File.ReadAllBytes(path); return new Proof { path = Path.GetFullPath(path), bytes = bytes.LongLength, sha256 = Hash(bytes) }; }
        static string Resolve(string asset) { var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(asset); return package == null ? Path.GetFullPath(asset) : Path.Combine(package.resolvedPath, asset.Substring(package.assetPath.Length).TrimStart('/', '\\')); }
        static string ShaderSource(string input, string lighting) => @"Shader ""Hidden/HoShader/Endfield/NativeMipBiasGpu"" {
Properties {
_BaseMap(""Base"",2D)=""white""{} _PackedMap(""Packed"",2D)=""white""{}
_BumpMap(""Bump"",2D)=""bump""{} _HairLineMap(""Line"",2D)=""white""{}
_SDFMask(""CMM"",2D)=""white""{} _FaceLipMap(""Highlight"",2D)=""white""{}
_WrongTrilinear(""Wrong trilinear"",2D)=""white""{}
_NativeIllumination(""Native"",Float)=0 _HairNative(""Hair"",Float)=0
_SkinNative(""Skin"",Float)=0 _EyeNative(""Eye"",Float)=0
_MaterialType(""Family"",Float)=3 _UseBumpMap(""Use bump"",Float)=0
_UseSpecBumpMap(""Use spec bump"",Float)=0 _UseLineMap(""Use line"",Float)=1
_HighlightMapVector(""Highlight offset"",Vector)=(0,0,0,0)
}
SubShader { Tags { ""RenderPipeline""=""UniversalPipeline"" } Pass {
Cull Off ZWrite Off ZTest Always Blend Off
HLSLPROGRAM
#pragma target 4.5
#pragma vertex ProbeVertex
#pragma fragment ProbeFragment
#define _SPECULAR_LINE 1
#define _HIGHLIGHT_MAP 1
" + "#include \"" + input + "\"\n#include \"" + lighting + "\"\n" + @"
TEXTURE2D(_WrongTrilinear); SAMPLER(sampler_WrongTrilinear);
float4 _EndfieldMipProbe;
float _EndfieldMipProbeMode;
float4 ProbeVertex(uint id : SV_VertexID) : SV_POSITION {
float2 corner=float2((id<<1)&2,id&2); return float4(corner*2.0-1.0,0,1); }
float4 ProbeFragment(float4 positionCS : SV_POSITION) : SV_Target {
float2 uv=float2(positionCS.x/_EndfieldMipProbe.y*_EndfieldMipProbe.x+_EndfieldMipProbe.z,_EndfieldMipProbe.w);
uint mode=(uint)_EndfieldMipProbeMode;
if(mode==0) return ENDFIELD_SAMPLE_SURFACE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv,EndfieldNativeSurfaceSamplingEnabled());
if(mode==1) return EndfieldNativeSkinCmm(uv);
if(mode==2) return float4(EndfieldNativeSkinHighlight(uv,0.0.xxx,0.0.xxx,0.0.xxx),1);
if(mode==3) {
EndfieldVaryings input=(EndfieldVaryings)0; input.normalWS=float3(0,0,1); input.tangentWS=float4(1,0,0,1);
EndfieldSurface surface=(EndfieldSurface)0; surface.uv=uv;
EndfieldNativeHairSetup(input,1.0,float4(1,1,1,1),surface); return float4(surface.hairLineSample,0,0,1); }
if(mode==4) return PLATFORM_SAMPLE_TEXTURE2D_BIAS(_WrongTrilinear,sampler_WrongTrilinear,uv,EndfieldNativeSamplingBias(EndfieldNativeSurfaceSamplingEnabled()));
if(mode==5) return float4(ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_HairLineMap,sampler_LinearRepeat,uv).r,0,0,1);
if(mode==6) return SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv);
if(mode==7) return float4(PLATFORM_SAMPLE_TEXTURE2D(_HairLineMap,sampler_LinearRepeat,uv).r,0,0,1);
if(mode==8) return ENDFIELD_SAMPLE_SURFACE_TEXTURE2D(_PackedMap,sampler_PackedMap,uv,EndfieldNativeSurfaceSamplingEnabled());
float rho=max(length(ddx(uv)*64.0),length(ddy(uv)*64.0));
return float4(log2(rho),EndfieldNativeSamplingBias(EndfieldNativeSurfaceSamplingEnabled()),_GlobalMipBias.x,_EndfieldNativeMipBias.x);
}
ENDHLSL
} } }
";
    }
}
