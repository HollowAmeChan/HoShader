using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMD.Tests
{
    /// <summary>
    /// Independent real-GPU arithmetic checks of the production punctual includes.
    /// Expectations are numeric, fixed before GPU execution and SHA-locked. This
    /// does not enumerate scene lights, bind a depth/shadow/cookie texture, test a
    /// native light publisher or certify image parity or half integration.
    /// </summary>
    public static class EndfieldPunctualGpuChecks
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const string SpecFile = "endfield-punctual-gpu-fixtures.json";
        const string DiffuseFile = "endfield-punctual-default-ramp-gpu-fixtures.json";
        const string AttenuationFile = "endfield-punctual-attenuation-gpu-fixtures.json";
        const string InputQuantizedAttenuationFile = "endfield-punctual-attenuation-input-f32-gpu-fixtures.json";
        const string SpecHash = "EA05B28D34D9AF2AF9A290B82AB79766503BD32CA829C35BB5DE8892B5A09B9B";
        const string DiffuseHash = "0388D029CC9B819E3E6F2CD224033C07BE2747AD3D2354EB5A469E14D1A77CC0";
        const string AttenuationHash = "760FAAAB60B244FFE6D450899F55E5FF57BA9DF814C249D0DF74AB8BEAA900F5";
        const string OriginalAttenuationHash = "A68875DC42D9838211F151293CF2C0D58B3B0E298FBE1AD2240290F820FDD058";
        const string InputQuantizedAttenuationHash = "E33767AFE4226E2CBB5CE3A9BDA248EE79C5EB9E8495F4A9B1D86C818EFC6FC1";
        const string InputPrecisionAuditHash = "7C2E0B7362216B0EF046B2C4F3317B5AC2FD0288BCC56FD16C3BBED4BAC3A4F3";
        const string OriginalFailedGpuReportHash = "D670BF015F642381097C16B341E6A268270E2A3998C3F3A3CAD982A3063B9EE2";
        const double FloatTolerance = 0.0001;
        const double ReservedHalfTolerance = 0.001;
        const int MaterialInputVectors = 20;
        const int SpecOutputVectors = 11;
        const int DiffuseOutputVectors = 28; // Four vectors for each of seven families.
        const int AttenuationOutputVectors = 11;
        const int SpecComparisons = 51;
        const int DiffuseComparisonsPerFamily = 15;
        const int AttenuationComparisons = 43; // 28 original + 12 half-row + 3 identity/gate.
        const int ContractComparisons = 5;
        static readonly int[] SpecIndices = { 0, 15, 127, 511, 512, 546, 600, 615 };
        static readonly int[] DiffuseIndices = { 0, 15, 127, 511, 512, 537, 550 };
        static readonly int[] AttenuationIndices = { 0, 1, 5, 27, 127, 511, 512, 513, 514, 515, 516, 517, 518, 519, 520, 521, 522, 523, 524, 543 };
        static readonly string[] Families = { "body_01", "cloth_01", "face_01", "hair_01", "hairt_01", "iris_01", "brow_01" };

#pragma warning disable 0649
        [Serializable] sealed class LightInput
        {
            public float[] direction, color, npr;
            public float attenuation, shadow, specularMultiplier;
        }
        [Serializable] sealed class MaterialInput
        {
            public LightInput light;
            public float[] geom, normal, specNormal, view, specColor, current, camera, diffuse;
            public float[] screen, screenUV, normalViewXY, tangent, rampRGB;
            public float[] mainDiffuse, shadowColor, defaultNormal;
            public float NoV, rough, metal, alpha, cmmA, cameraForwardXZ, fragmentDepth, depthGap;
            public float reflectivity, edge, weather, anisotropy, cast, cmmG, sdfA;
        }
        [Serializable] sealed class FogExpected { public double alpha; public double[] result; }
        [Serializable] sealed class SkinExpected { public double mask, lobe; public double[] specularColor, result; }
        [Serializable] sealed class HairExpected { public double strand; public double[] rampUV, specularColor, result; }
        [Serializable] sealed class RimExpected { public double gate; public double[] direction, result, uv; }
        [Serializable] sealed class SpecExpected
        {
            public FogExpected fog;
            public SkinExpected skinSpec;
            public HairExpected hairSpec;
            public RimExpected bodyClothRim, faceRim, hairRim, hairTRim;
        }
        [Serializable] sealed class SpecFixture
        {
            public int index;
            public MaterialInput input;
            public float[] nativeScreenParams;
            public SpecExpected expected;
        }
        [Serializable] sealed class SpecDocument
        {
            public string schema, status;
            public double predeclaredFloatAbsoluteTolerance, predeclaredHalfIntegrationAbsoluteTolerance;
            public SpecFixture[] fixtures;
        }
        [Serializable] sealed class FamilyExpected
        {
            public double autoLimitScale, normalLight, rampGate;
            public double[] adjustedLightColor, unmaskedSpecularColor, @default, ramp;
        }
        [Serializable] sealed class DiffuseExpected
        {
            public FamilyExpected body_01, cloth_01, face_01, hair_01, hairt_01, iris_01, brow_01;
            public FamilyExpected[] InOrder() => new[] { body_01, cloth_01, face_01, hair_01, hairt_01, iris_01, brow_01 };
        }
        [Serializable] sealed class DiffuseFixture { public int index; public MaterialInput input; public DiffuseExpected expected; }
        [Serializable] sealed class DiffuseDocument
        {
            public string schema, status;
            public double predeclaredFloatAbsoluteTolerance, predeclaredHalfIntegrationAbsoluteTolerance;
            public DiffuseFixture[] fixtures;
        }
        [Serializable] sealed class GeometryExpected { public double[] direction, axis; public double volume, attenuation; }
        [Serializable] sealed class LeafExpected
        {
            public double[] axis, delta, pointDirection, direction;
            public double effective, distanceSquared, tube, distance, spot, spotDistance, volume, attenuation;
        }
        [Serializable] sealed class AttenuationFixture
        {
            public int index, expectedNprTypeBits, expectedPackedType, expectedMaterialEligible;
            public float[] record0, record1, record2, record3, record4, record5, record6, record7, position;
            public float characterReceiver, cookie;
            public GeometryExpected expectedQuery;
            public LeafExpected expectedLeaf;
            public double[] expectedObbRow0, expectedObbRow1, expectedObbRow2;
            public float[][] Records() => new[] { record0, record1, record2, record3, record4, record5, record6, record7 };
        }
        [Serializable] sealed class ApiProbe
        {
            public float[] forward, visibleFinalColor;
            public float cameraDistanceFade, flickerScale;
            public double[] expectedEncoded, expectedPublishedRGB;
        }
        [Serializable] sealed class AttenuationDocument
        {
            public string schema, status, sourceFixtureSha256, projection;
            public string originalUnprojectedSourceFixtureSha256, precisionAuditSha256, originalFailedGpuReportSha256;
            public double floatAbsoluteTolerance, halfIntegrationAbsoluteTolerance;
            public AttenuationFixture[] fixtures;
            public ApiProbe apiProbe;
        }
#pragma warning restore 0649
        [Serializable] sealed class Component
        {
            public string name, nonfiniteActual;
            public double expected, actual, absoluteError, absoluteTolerance;
            public bool passed;
        }
        [Serializable] sealed class Row
        {
            public string suite, family;
            public int sourceIndex;
            public bool gpuWriteTagsValid, passed;
            public double maximumAbsoluteError;
            public List<Component> components = new List<Component>();
            public List<string> undefinedSourceExpectations = new List<string>();
        }
        [Serializable] sealed class FixtureIdentity { public string path, sha256, originalSourceSha256; public int fixtureCount; }
        [Serializable] sealed class IncludeIdentity { public string path, sha256; }
        [Serializable] sealed class CompilerMessage { public string severity, message, file; public int line; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-punctual-production-gpu-checks-v1";
            public string startedUtc, completedUtc, unity, device, api, colorSpace, computeSourceSha256, error;
            public string boundary = "Production float HLSL arithmetic with the fixed 8+7+20 source fixtures. Numeric depth/ramp/cookie inputs only; no sampled resources, light enumeration/order, native publisher, half integration, game frame or image-parity claim.";
            public string inputPrecisionBoundary = "Original expected values retain float64 CPU algebra. GPU inputs use float32 as declared in production; index524 is a near-coincident attenuation cancellation case. No tolerance or expectation is changed after dispatch.";
            public string suiteVariant = "original-float64-input-algebra-baseline";
            public string originalFailedGpuReportSha256, inputPrecisionAuditSha256;
            public bool passed, halfIntegrationExercised = false;
            public int sourceFixtureCount, expectedSourceFixtureCount = 35, dispatchedKernelCount;
            public int expectedKernelCount = 4, publicApiCount = 41, supplementalContractFixtureCount = 1;
            public int expectedOutputRows = 78, expectedScalarComparisons = 2004, scalarComparisons;
            public double predeclaredFloatAbsoluteTolerance = FloatTolerance;
            public double reservedHalfIntegrationAbsoluteTolerance = ReservedHalfTolerance;
            public double maximumAbsoluteError;
            public List<FixtureIdentity> fixtureFiles = new List<FixtureIdentity>();
            public List<IncludeIdentity> productionIncludes = new List<IncludeIdentity>();
            public List<CompilerMessage> compilerMessages = new List<CompilerMessage>();
            public List<Row> fixtures = new List<Row>();
        }

        // This wrapper only calls production functions, composes their exposed
        // cut points, and serializes outputs. It contains no copied native shader.
        const string ComputeSource = @"#pragma kernel ValidateSpecRimFog
#pragma kernel ValidateDefaultRamp
#pragma kernel ValidateAttenuation
#pragma kernel ValidateContracts
#pragma target 5.0
#include ""Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldPunctual.hlsl""
#include ""Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldPunctualDiffuse.hlsl""
#include ""Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldPunctualAttenuation.hlsl""
StructuredBuffer<float4> _FixtureInputs;
RWStructuredBuffer<float4> _FixtureOutputs;
uint _FixtureCount;
struct MaterialFixture
{
    EndfieldPunctualLight light;
    float4 materialParams, geometricReflectivity, normalAlpha, specNormalEdge;
    float4 viewWeather, specularAnisotropy, currentCmmAlpha, cameraForwardXZ;
    float4 diffuseCast, screenParams, screenUVNormalXY, depth, tangent, rampRGB;
    float4 defaultNormalCmmGreen, mainDiffuseSdfAlpha, shadowColor;
};
MaterialFixture ReadMaterial(uint i)
{
    uint b = i * 20;
    MaterialFixture f;
    f.light.direction = _FixtureInputs[b].xyz;
    f.light.attenuation = _FixtureInputs[b].w;
    f.light.color = _FixtureInputs[b+1].xyz;
    f.light.shadow = _FixtureInputs[b+1].w;
    f.light.npr = _FixtureInputs[b+2];
    f.materialParams = _FixtureInputs[b+3];
    f.light.specularMultiplier = f.materialParams.x;
    f.geometricReflectivity = _FixtureInputs[b+4];
    f.normalAlpha = _FixtureInputs[b+5];
    f.specNormalEdge = _FixtureInputs[b+6];
    f.viewWeather = _FixtureInputs[b+7];
    f.specularAnisotropy = _FixtureInputs[b+8];
    f.currentCmmAlpha = _FixtureInputs[b+9];
    f.cameraForwardXZ = _FixtureInputs[b+10];
    f.diffuseCast = _FixtureInputs[b+11];
    f.screenParams = _FixtureInputs[b+12];
    f.screenUVNormalXY = _FixtureInputs[b+13];
    f.depth = _FixtureInputs[b+14];
    f.tangent = _FixtureInputs[b+15];
    f.rampRGB = _FixtureInputs[b+16];
    f.defaultNormalCmmGreen = _FixtureInputs[b+17];
    f.mainDiffuseSdfAlpha = _FixtureInputs[b+18];
    f.shadowColor = _FixtureInputs[b+19];
    return f;
}
EndfieldPunctualHairSpecularQuery HairQuery(MaterialFixture f)
{
    return EndfieldPunctualHairSpecQuery(f.tangent.xyz, f.viewWeather.xyz,
        f.light.direction, f.geometricReflectivity.w, f.specNormalEdge.w);
}
float3 HairColor(MaterialFixture f, EndfieldPunctualHairSpecularQuery q)
{
    return EndfieldPunctualHairPrimarySpecularColor(f.light, f.geometricReflectivity.w,
        f.specNormalEdge.w, f.viewWeather.w, f.specularAnisotropy.w, q, f.rampRGB.xyz);
}
[numthreads(8,1,1)]
void ValidateSpecRimFog(uint3 id : SV_DispatchThreadID)
{
    uint i = id.x;
    if (i >= _FixtureCount) return;
    MaterialFixture f = ReadMaterial(i);
    float rough = f.materialParams.y;
    float mask = EndfieldPunctualSpecMask(rough, f.materialParams.z, f.light.npr);
    float lobe = EndfieldPunctualSkinClothLobe(f.specNormalEdge.xyz, f.viewWeather.xyz,
        f.light.direction, f.materialParams.w, max(rough*rough, 0.0078125), f.light.npr.y);
    float3 skinColor = (mask * (lobe * f.specularAnisotropy.xyz)) * f.light.specularMultiplier;
    EndfieldPunctualHairSpecularQuery query = HairQuery(f);
    float3 direction = EndfieldPunctualRimDirection(f.cameraForwardXZ.xyz, f.light.direction);
    float bodyGate = EndfieldPunctualBodyClothRimGate(f.viewWeather.xyz, f.normalAlpha.xyz, f.light.npr.x);
    float faceGate = EndfieldPunctualFaceRimGate(f.viewWeather.xyz, f.normalAlpha.xyz,
        f.cameraForwardXZ.xyz, direction, f.cameraForwardXZ.w, f.currentCmmAlpha.w, f.light.npr.x);
    float hairGate = EndfieldPunctualHairRimDepthGate(f.depth.y, f.depth.x);
    float2 hairUV = EndfieldPunctualHairRimSampleUV(f.screenUVNormalXY.xy,
        f.screenUVNormalXY.zw, f.screenParams, f.light.npr.x);
    uint o = i * 11;
    _FixtureOutputs[o] = float4(EndfieldApplyPunctualFog(f.currentCmmAlpha.xyz,
        f.light, f.geometricReflectivity.xyz), EndfieldPunctualFogAlpha(f.light, f.geometricReflectivity.xyz));
    _FixtureOutputs[o+1] = float4(EndfieldEvaluatePunctualSkinClothSpec(f.light,
        f.normalAlpha.xyz, f.specNormalEdge.xyz, f.viewWeather.xyz, f.materialParams.w,
        rough, f.materialParams.z, f.specularAnisotropy.xyz), mask);
    _FixtureOutputs[o+2] = float4(skinColor, lobe);
    _FixtureOutputs[o+3] = float4(EndfieldEvaluatePunctualHairSpec(f.light, f.normalAlpha.xyz,
        f.geometricReflectivity.w, f.specNormalEdge.w, f.viewWeather.w,
        f.specularAnisotropy.w, query, f.rampRGB.xyz), query.strand);
    _FixtureOutputs[o+4] = float4(HairColor(f, query), 137.25);
    _FixtureOutputs[o+5] = float4(hairUV, query.rampUV);
    _FixtureOutputs[o+6] = float4(direction, bodyGate);
    _FixtureOutputs[o+7] = float4(EndfieldEvaluatePunctualRim(f.light, f.normalAlpha.xyz,
        direction, f.diffuseCast.xyz, bodyGate, f.normalAlpha.w), faceGate);
    _FixtureOutputs[o+8] = float4(EndfieldEvaluatePunctualRim(f.light, f.normalAlpha.xyz,
        direction, f.diffuseCast.xyz, faceGate, 1.0), hairGate);
    _FixtureOutputs[o+9] = float4(EndfieldEvaluatePunctualRim(f.light, f.normalAlpha.xyz,
        direction, f.diffuseCast.xyz, hairGate, f.normalAlpha.w), bodyGate);
    _FixtureOutputs[o+10] = float4(EndfieldEvaluatePunctualRim(f.light, f.normalAlpha.xyz,
        direction, f.diffuseCast.xyz, bodyGate, f.normalAlpha.w), 4096.0 + float(i));
}
[numthreads(8,1,1)]
void ValidateDefaultRamp(uint3 id : SV_DispatchThreadID)
{
    uint i = id.x;
    if (i >= _FixtureCount) return;
    MaterialFixture f = ReadMaterial(i);
    EndfieldPunctualHairSpecularQuery query = HairQuery(f);
    float rawNormalLight = dot(f.normalAlpha.xyz, f.light.direction);
    float normalLight = saturate(rawNormalLight);
    [unroll] for (uint family = 0; family < 7; family++)
    {
        bool face = family == 2;
        bool skinFace = family == 0 || face;
        float rawDefaultNormalLight = dot(face ? f.defaultNormalCmmGreen.xyz : f.normalAlpha.xyz, f.light.direction);
        float3 adjusted = EndfieldPunctualDefaultLightColor(f.light, rawDefaultNormalLight, f.diffuseCast.w, skinFace);
        float3 specular = 0.0;
        if (family <= 2)
            specular = EndfieldPunctualSkinClothUnmaskedSpecularColor(f.light,
                f.specNormalEdge.xyz, f.viewWeather.xyz, f.materialParams.w,
                f.materialParams.y, f.specularAnisotropy.xyz);
        else if (family <= 4) specular = HairColor(f, query);
        float gate = face ? EndfieldPunctualFaceRampGate(f.light, rawNormalLight,
            f.defaultNormalCmmGreen.w, f.mainDiffuseSdfAlpha.w)
            : EndfieldPunctualRampGate(f.light, rawNormalLight);
        float alpha = skinFace ? 1.0 : f.normalAlpha.w;
        uint o = i * 28 + family * 4;
        _FixtureOutputs[o] = float4(adjusted, EndfieldPunctualDefaultAutoLimitScale(f.diffuseCast.w));
        _FixtureOutputs[o+1] = float4(specular, normalLight);
        _FixtureOutputs[o+2] = float4(EndfieldEvaluatePunctualDefault(f.light, adjusted,
            f.mainDiffuseSdfAlpha.xyz, specular, normalLight, alpha), gate);
        _FixtureOutputs[o+3] = float4(EndfieldEvaluatePunctualRamp(f.light, f.diffuseCast.xyz,
            f.shadowColor.xyz, specular, gate, alpha), 8192.0 + float(i*8+family));
    }
}
[numthreads(8,1,1)]
void ValidateAttenuation(uint3 id : SV_DispatchThreadID)
{
    uint i = id.x;
    if (i >= _FixtureCount) return;
    uint b = i * 10;
    EndfieldPunctualPackedLight light;
    light.record0 = _FixtureInputs[b]; light.record1 = _FixtureInputs[b+1];
    light.record2 = _FixtureInputs[b+2]; light.record3 = _FixtureInputs[b+3];
    light.record4 = _FixtureInputs[b+4]; light.record5 = _FixtureInputs[b+5];
    light.record6 = _FixtureInputs[b+6]; light.record7 = _FixtureInputs[b+7];
    float3 position = _FixtureInputs[b+8].xyz;
    float characterReceiver = _FixtureInputs[b+8].w;
    float cookie = _FixtureInputs[b+9].x;
    EndfieldPunctualGeometry query = EndfieldResolvePunctualGeometry(light, position, characterReceiver, cookie);
    uint packedType = uint(light.record0.w), nprType = asuint(light.record3.w);
    float3 axis = EndfieldDecodePunctualAxis(light.record2.xy);
    float effective = EndfieldPunctualEffectiveFalloff(light.record6.w, nprType, light.record4);
    float3 delta = EndfieldPunctualProjectedDelta(light.record1.xyz-position, axis, packedType, nprType, light.record4);
    float distanceSquared = dot(delta,delta);
    float3 pointDirection = delta * rsqrt(distanceSquared);
    bool tubeFlag = (packedType & 1u) != 0u && light.record2.z > 0.0;
    float3 direction = tubeFlag ? EndfieldPunctualTubeDirection(pointDirection,axis) : pointDirection;
    float tube = tubeFlag ? EndfieldPunctualTubeAttenuation(delta,axis,light.record2.z,direction) : 1.0;
    float distance = effective < 0.0
        ? EndfieldPunctualInverseSquareRange(distanceSquared,light.record1.w,tubeFlag ? 1.0 : 0.0,tube)
        : EndfieldPunctualExponentRange(delta,light.record1.w,effective,tube);
    float spot = EndfieldPunctualSpotAttenuation(direction,axis,light.record2.z,light.record2.w,packedType);
    float4 row0 = EndfieldPunctualOBBRow0(light.record5);
    float4 row1 = EndfieldPunctualOBBRow1(light.record5,light.record6);
    float4 row2 = EndfieldPunctualOBBRow2(light.record6);
    float volume = (uint(light.record5.w) & 1u) != 0u
        ? EndfieldPunctualVolumeAttenuation(position-light.record1.xyz,row0,row1,row2,light.record7.x) : 1.0;
    float attenuation = volume * ((tubeFlag ? 1.0 : cookie) * (spot * distance));
    uint o = i * 11;
    _FixtureOutputs[o] = float4(query.direction,query.volume);
    _FixtureOutputs[o+1] = float4(query.axis,query.attenuation);
    _FixtureOutputs[o+2] = float4(axis,effective);
    _FixtureOutputs[o+3] = float4(delta,distanceSquared);
    _FixtureOutputs[o+4] = float4(pointDirection,tube);
    _FixtureOutputs[o+5] = float4(direction,distance);
    _FixtureOutputs[o+6] = float4(spot,spot*distance,volume,attenuation);
    _FixtureOutputs[o+7] = row0; _FixtureOutputs[o+8] = row1; _FixtureOutputs[o+9] = row2;
    _FixtureOutputs[o+10] = float4(EndfieldPunctualMaterialEligible(light,characterReceiver) ? 1.0 : 0.0,
        float(nprType),float(packedType),16384.0+float(i));
}
[numthreads(8,1,1)]
void ValidateContracts(uint3 id : SV_DispatchThreadID)
{
    uint i = id.x;
    if (i >= _FixtureCount) return;
    float4 axisFade = _FixtureInputs[i*2];
    float4 colorFlicker = _FixtureInputs[i*2+1];
    float2 encoded = EndfieldEncodePunctualAxis(axisFade.xyz);
    float3 published = EndfieldPunctualPublishRGB(colorFlicker.xyz,axisFade.w,colorFlicker.w);
    _FixtureOutputs[i*2] = float4(encoded,published.xy);
    _FixtureOutputs[i*2+1] = float4(published.z,241.5,float(i),-137.25);
}
";

        [MenuItem("HoShader/Endfield/Run punctual GPU checks")]
        public static void Run() => RunSuite(false);

        [MenuItem("HoShader/Endfield/Run separate punctual input-f32 GPU checks")]
        public static void RunInputQuantized() => RunSuite(true);

        static void RunSuite(bool inputQuantized)
        {
            string output = Path.GetFullPath(inputQuantized ? "TestResults/PunctualInputPrecisionGpuChecks" : "TestResults/PunctualGpuChecks");
            var report = new Report { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                device = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString(),
                colorSpace = QualitySettings.activeColorSpace.ToString() };
            if (inputQuantized)
            {
                report.schema = "endfield-punctual-production-input-f32-gpu-checks-v1";
                report.suiteVariant = "secondary-original-source-with-float32-attenuation-inputs";
                report.originalFailedGpuReportSha256 = OriginalFailedGpuReportHash;
                report.inputPrecisionAuditSha256 = InputPrecisionAuditHash;
                report.inputPrecisionBoundary = "Independent secondary attenuation expectations use recovered original source expressions after inputs are quantized to their declared float32 buffer values; all ten selected original programs agree. Spec/diffuse expectations and fixed API probe remain unchanged. Original 2004-comparison baseline remains FAIL, SHA-locked separately; no tolerance is relaxed and no GPU output derives expectations.";
            }
            string temporaryAssets = null;
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                Directory.CreateDirectory(output);
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders)
                    throw new InvalidOperationException("A real compute-capable graphics device is required; -nographics is invalid.");
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(Package + "/Runtime/Shaders/EndfieldPunctual.hlsl");
                if (package == null || string.IsNullOrEmpty(package.resolvedPath))
                    throw new InvalidOperationException("Cannot resolve the production Endfield UPM package.");
                string fixtureRoot = Path.GetFullPath(Path.Combine(package.resolvedPath, "..", "Tests~", "ZMD_URP", "Tools"));
                var spec = Read<SpecDocument>(fixtureRoot, SpecFile, SpecHash, output, 8, SpecHash, report);
                var diffuse = Read<DiffuseDocument>(fixtureRoot, DiffuseFile, DiffuseHash, output, 7, DiffuseHash, report);
                var attenuation = Read<AttenuationDocument>(fixtureRoot,
                    inputQuantized ? InputQuantizedAttenuationFile : AttenuationFile,
                    inputQuantized ? InputQuantizedAttenuationHash : AttenuationHash, output, 20,
                    inputQuantized ? AttenuationHash : OriginalAttenuationHash, report);
                Validate(spec, diffuse, attenuation, inputQuantized);
                report.sourceFixtureCount = spec.fixtures.Length + diffuse.fixtures.Length + attenuation.fixtures.Length;
                foreach (string include in new[] { "EndfieldPunctual.hlsl", "EndfieldPunctualDiffuse.hlsl", "EndfieldPunctualAttenuation.hlsl" })
                {
                    string path = Path.Combine(package.resolvedPath, "Runtime", "Shaders", include);
                    report.productionIncludes.Add(new IncludeIdentity { path = path, sha256 = Hash(File.ReadAllBytes(path)) });
                }
                byte[] source = new UTF8Encoding(false).GetBytes(ComputeSource);
                report.computeSourceSha256 = Hash(source);
                File.WriteAllBytes(Path.Combine(output, "production-punctual-checks.compute"), source);
                ShaderUtil.allowAsyncCompilation = false;
                temporaryAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldPunctualGpuChecks");
                Directory.CreateDirectory(temporaryAssets);
                string computePath = temporaryAssets + "/ProductionPunctualChecks.compute";
                File.WriteAllBytes(computePath, source);
                AssetDatabase.ImportAsset(computePath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(computePath);
                if (compute == null) throw new InvalidOperationException("Unity did not import the production compute wrapper.");
                foreach (var message in ShaderUtil.GetComputeShaderMessages(compute))
                    report.compilerMessages.Add(new CompilerMessage { severity = message.severity.ToString(),
                        message = message.message, file = message.file, line = message.line });
                if (report.compilerMessages.Any(m => m.severity == "Error"))
                    throw new InvalidOperationException("The production compute wrapper has shader compiler errors.");
                var specInputs = new List<Vector4>();
                foreach (var f in spec.fixtures) AddMaterial(specInputs, f.input, f.nativeScreenParams);
                Vector4[] specActual = Dispatch(compute, "ValidateSpecRimFog", specInputs.ToArray(),
                    spec.fixtures.Length, MaterialInputVectors, SpecOutputVectors, report);
                CompareSpec(spec, specActual, report);
                var diffuseInputs = new List<Vector4>();
                foreach (var f in diffuse.fixtures) AddMaterial(diffuseInputs, f.input, null);
                Vector4[] diffuseActual = Dispatch(compute, "ValidateDefaultRamp", diffuseInputs.ToArray(),
                    diffuse.fixtures.Length, MaterialInputVectors, DiffuseOutputVectors, report);
                CompareDiffuse(diffuse, diffuseActual, report);
                var geometryInputs = new List<Vector4>();
                foreach (var f in attenuation.fixtures)
                {
                    foreach (var record in f.Records()) geometryInputs.Add(V(record));
                    geometryInputs.Add(V(f.position, f.characterReceiver));
                    geometryInputs.Add(new Vector4(f.cookie, 0, 0, 0));
                }
                Vector4[] geometryActual = Dispatch(compute, "ValidateAttenuation", geometryInputs.ToArray(),
                    attenuation.fixtures.Length, 10, AttenuationOutputVectors, report);
                CompareAttenuation(attenuation, geometryActual, report);
                var probe = attenuation.apiProbe;
                Vector4[] contractActual = Dispatch(compute, "ValidateContracts", new[] {
                    V(probe.forward, probe.cameraDistanceFade), V(probe.visibleFinalColor, probe.flickerScale) }, 1, 2, 2, report);
                var contractRow = new Row { suite = "supplemental-native-contracts", sourceIndex = 0,
                    gpuWriteTagsValid = contractActual[1].y == 241.5f && contractActual[1].z == 0 && contractActual[1].w == -137.25f };
                Compare(contractRow, "encode.x", probe.expectedEncoded[0], contractActual[0].x);
                Compare(contractRow, "encode.y", probe.expectedEncoded[1], contractActual[0].y);
                Compare(contractRow, "publish.r", probe.expectedPublishedRGB[0], contractActual[0].z);
                Compare(contractRow, "publish.g", probe.expectedPublishedRGB[1], contractActual[0].w);
                Compare(contractRow, "publish.b", probe.expectedPublishedRGB[2], contractActual[1].x);
                Finish(contractRow, ContractComparisons, report);
            }
            catch (Exception e) { report.error = e.ToString(); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                try
                {
                    if (temporaryAssets != null && AssetDatabase.IsValidFolder(temporaryAssets) && !AssetDatabase.DeleteAsset(temporaryAssets))
                        throw new IOException("Could not remove generated compute test folder: " + temporaryAssets);
                }
                catch (Exception e) { report.error = (report.error ?? "") + "\nCleanup: " + e; }
            }
            report.completedUtc = DateTime.UtcNow.ToString("O");
            report.scalarComparisons = report.fixtures.Sum(r => r.components.Count);
            report.maximumAbsoluteError = report.fixtures.Count > 0 ? report.fixtures.Max(r => r.maximumAbsoluteError) : 0;
            report.passed = string.IsNullOrEmpty(report.error) && report.sourceFixtureCount == report.expectedSourceFixtureCount
                && report.dispatchedKernelCount == report.expectedKernelCount && report.fixtures.Count == report.expectedOutputRows
                && report.scalarComparisons == report.expectedScalarComparisons && report.fixtures.All(r => r.passed);
            try
            {
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "punctual-gpu-checks.json"), JsonUtility.ToJson(report, true));
            }
            catch (Exception e) { report.passed = false; report.error = (report.error ?? "") + "\nReport write: " + e; }
            string summary = (inputQuantized ? "ZMD_PUNCTUAL_INPUT_F32_GPU_CHECKS " : "ZMD_PUNCTUAL_GPU_CHECKS ") + (report.passed ? "PASS " : "FAIL ") + output
                + " scalarComparisons=" + report.scalarComparisons + "/" + report.expectedScalarComparisons
                + " maxAbsError=" + report.maximumAbsoluteError.ToString("R", CultureInfo.InvariantCulture) + " " + report.error;
            if (report.passed) Debug.Log(summary); else Debug.LogError(summary);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static T Read<T>(string root, string file, string hash, string output, int count, string originalHash, Report report)
        {
            string path = Path.Combine(root, file);
            byte[] bytes = File.ReadAllBytes(path);
            string actualHash = Hash(bytes);
            report.fixtureFiles.Add(new FixtureIdentity { path = path, sha256 = actualHash, originalSourceSha256 = originalHash, fixtureCount = count });
            if (actualHash != hash) throw new InvalidDataException("Pre-dispatch fixture changed: " + path + ". Review and predeclare; never replace expected data with GPU results.");
            File.WriteAllBytes(Path.Combine(output, file), bytes);
            return JsonUtility.FromJson<T>(Encoding.UTF8.GetString(bytes));
        }

        static Vector4[] Dispatch(ComputeShader compute, string kernelName, Vector4[] inputs,
            int count, int inputVectors, int outputVectors, Report report)
        {
            if (count <= 0 || inputs == null || inputs.Length != count * inputVectors || outputVectors <= 0)
                throw new InvalidDataException("Empty or mismatched GPU input layout: " + kernelName);
            int kernel = compute.FindKernel(kernelName);
            if (!compute.IsSupported(kernel)) throw new InvalidOperationException("Unsupported compute kernel: " + kernelName);
            compute.GetKernelThreadGroupSizes(kernel, out uint x, out uint y, out uint z);
            if (x != 8 || y != 1 || z != 1) throw new InvalidDataException("Unexpected kernel group size: " + kernelName);
            var actual = Enumerable.Repeat(new Vector4(float.NaN, float.NaN, float.NaN, float.NaN), count * outputVectors).ToArray();
            ComputeBuffer input = null, output = null;
            try
            {
                input = new ComputeBuffer(inputs.Length, 16, ComputeBufferType.Structured);
                output = new ComputeBuffer(actual.Length, 16, ComputeBufferType.Structured);
                input.SetData(inputs); output.SetData(actual);
                compute.SetBuffer(kernel, "_FixtureInputs", input); compute.SetBuffer(kernel, "_FixtureOutputs", output);
                compute.SetInt("_FixtureCount", count);
                compute.Dispatch(kernel, (count + 7) / 8, 1, 1);
                output.GetData(actual); // Synchronous real-GPU readback, not a CPU implementation.
                report.dispatchedKernelCount++;
                return actual;
            }
            finally { if (input != null) input.Release(); if (output != null) output.Release(); }
        }

        static void AddMaterial(List<Vector4> inputs, MaterialInput f, float[] screenParams)
        {
            int start = inputs.Count;
            inputs.Add(V(f.light.direction, f.light.attenuation)); inputs.Add(V(f.light.color, f.light.shadow));
            inputs.Add(V(f.light.npr)); inputs.Add(new Vector4(f.light.specularMultiplier, f.rough, f.metal, f.NoV));
            inputs.Add(V(f.geom, f.reflectivity)); inputs.Add(V(f.normal, f.alpha)); inputs.Add(V(f.specNormal, f.edge));
            inputs.Add(V(f.view, f.weather)); inputs.Add(V(f.specColor, f.anisotropy)); inputs.Add(V(f.current, f.cmmA));
            inputs.Add(V(f.camera, f.cameraForwardXZ)); inputs.Add(V(f.diffuse, f.cast));
            inputs.Add(screenParams == null ? Vector4.zero : V(screenParams));
            inputs.Add(new Vector4(f.screenUV[0], f.screenUV[1], f.normalViewXY[0], f.normalViewXY[1]));
            inputs.Add(new Vector4(f.fragmentDepth, (float)((double)f.fragmentDepth + f.depthGap), 0, 0));
            inputs.Add(V(f.tangent)); inputs.Add(V(f.rampRGB));
            inputs.Add(f.defaultNormal == null ? Vector4.zero : V(f.defaultNormal, f.cmmG));
            inputs.Add(f.mainDiffuse == null ? Vector4.zero : V(f.mainDiffuse, f.sdfA));
            inputs.Add(f.shadowColor == null ? Vector4.zero : V(f.shadowColor));
            if (inputs.Count - start != MaterialInputVectors) throw new InvalidDataException("Material fixture stride changed.");
        }

        static void CompareSpec(SpecDocument doc, Vector4[] a, Report report)
        {
            for (int i = 0; i < doc.fixtures.Length; i++)
            {
                var f = doc.fixtures[i]; var e = f.expected; int o = i * SpecOutputVectors;
                var row = new Row { suite = "spec-rim-fog", sourceIndex = f.index,
                    gpuWriteTagsValid = a[o+4].w == 137.25f && a[o+10].w == 4096f+i };
                Compare3(row, "fog.result", e.fog.result, a[o]); Compare(row, "fog.alpha", e.fog.alpha, a[o].w);
                Compare3(row, "skinSpec.result", e.skinSpec.result, a[o+1]); Compare(row, "skinSpec.mask", e.skinSpec.mask, a[o+1].w);
                Compare3(row, "skinSpec.specularColor", e.skinSpec.specularColor, a[o+2]); Compare(row, "skinSpec.lobe", e.skinSpec.lobe, a[o+2].w);
                Compare3(row, "hairSpec.result", e.hairSpec.result, a[o+3]); Compare(row, "hairSpec.strand", e.hairSpec.strand, a[o+3].w);
                Compare3(row, "hairSpec.specularColor", e.hairSpec.specularColor, a[o+4]);
                Compare(row, "hairSpec.rampUV.x", e.hairSpec.rampUV[0], a[o+5].z); Compare(row, "hairSpec.rampUV.y", e.hairSpec.rampUV[1], a[o+5].w);
                RimExpected[] rims = { e.bodyClothRim, e.faceRim, e.hairRim, e.hairTRim };
                string[] names = { "bodyClothRim", "faceRim", "hairRim", "hairTRim" };
                for (int r = 0; r < rims.Length; r++)
                {
                    Compare3(row, names[r]+".direction", rims[r].direction, a[o+6]);
                    // Original fixture512 has attenuation=0 and an explicit JSON
                    // null for each gate, because the CPU source extractor divided
                    // by attenuation*shadow. Never reinterpret that null as zero.
                    if (f.index != 512) Compare(row, names[r]+".gate", rims[r].gate, a[o+6+r].w);
                    else row.undefinedSourceExpectations.Add(names[r]+".gate: original expected JSON null at zero attenuation");
                    Compare3(row, names[r]+".result", rims[r].result, a[o+7+r]);
                }
                Compare(row, "hairRim.uv.x", e.hairRim.uv[0], a[o+5].x); Compare(row, "hairRim.uv.y", e.hairRim.uv[1], a[o+5].y);
                Finish(row, SpecComparisons - (f.index == 512 ? 4 : 0), report);
            }
        }

        static void CompareDiffuse(DiffuseDocument doc, Vector4[] a, Report report)
        {
            for (int i = 0; i < doc.fixtures.Length; i++)
            {
                var f = doc.fixtures[i]; FamilyExpected[] families = f.expected.InOrder();
                for (int family = 0; family < families.Length; family++)
                {
                    var e = families[family]; int o = i * DiffuseOutputVectors + family * 4;
                    var row = new Row { suite = "default-ramp", family = Families[family], sourceIndex = f.index,
                        gpuWriteTagsValid = a[o+3].w == 8192f+i*8+family };
                    Compare3(row, "adjustedLightColor", e.adjustedLightColor, a[o]); Compare(row, "autoLimitScale", e.autoLimitScale, a[o].w);
                    Compare3(row, "unmaskedSpecularColor", e.unmaskedSpecularColor, a[o+1]); Compare(row, "normalLight", e.normalLight, a[o+1].w);
                    Compare3(row, "default", e.@default, a[o+2]); Compare(row, "rampGate", e.rampGate, a[o+2].w);
                    Compare3(row, "ramp", e.ramp, a[o+3]); Finish(row, DiffuseComparisonsPerFamily, report);
                }
            }
        }

        static void CompareAttenuation(AttenuationDocument doc, Vector4[] a, Report report)
        {
            for (int i = 0; i < doc.fixtures.Length; i++)
            {
                var f = doc.fixtures[i]; var q = f.expectedQuery; var e = f.expectedLeaf; int o = i * AttenuationOutputVectors;
                var row = new Row { suite = "attenuation", sourceIndex = f.index, gpuWriteTagsValid = a[o+10].w == 16384f+i };
                Compare3(row, "query.direction", q.direction, a[o]); Compare(row, "query.volume", q.volume, a[o].w);
                Compare3(row, "query.axis", q.axis, a[o+1]); Compare(row, "query.attenuation", q.attenuation, a[o+1].w);
                Compare3(row, "leaf.axis", e.axis, a[o+2]); Compare(row, "leaf.effective", e.effective, a[o+2].w);
                Compare3(row, "leaf.delta", e.delta, a[o+3]); Compare(row, "leaf.distanceSquared", e.distanceSquared, a[o+3].w);
                Compare3(row, "leaf.pointDirection", e.pointDirection, a[o+4]); Compare(row, "leaf.tube", e.tube, a[o+4].w);
                Compare3(row, "leaf.direction", e.direction, a[o+5]); Compare(row, "leaf.distance", e.distance, a[o+5].w);
                Compare(row, "leaf.spot", e.spot, a[o+6].x); Compare(row, "leaf.spotDistance", e.spotDistance, a[o+6].y);
                Compare(row, "leaf.volume", e.volume, a[o+6].z); Compare(row, "leaf.attenuation", e.attenuation, a[o+6].w);
                Compare4(row, "supplemental.obbRow0", f.expectedObbRow0, a[o+7]);
                Compare4(row, "supplemental.obbRow1", f.expectedObbRow1, a[o+8]);
                Compare4(row, "supplemental.obbRow2", f.expectedObbRow2, a[o+9]);
                Compare(row, "supplemental.materialEligible", f.expectedMaterialEligible, a[o+10].x);
                Compare(row, "supplemental.nprTypeBits", f.expectedNprTypeBits, a[o+10].y);
                Compare(row, "supplemental.packedType", f.expectedPackedType, a[o+10].z);
                Finish(row, AttenuationComparisons, report);
            }
        }

        static void Validate(SpecDocument spec, DiffuseDocument diffuse, AttenuationDocument attenuation, bool inputQuantized)
        {
            if (spec == null || spec.schema != "endfield-punctual-gpu-expected-v1" || spec.status != "Expected CPU algebra only; GPU NOT run."
                || spec.fixtures == null || spec.fixtures.Length != SpecIndices.Length
                || spec.predeclaredFloatAbsoluteTolerance != FloatTolerance || spec.predeclaredHalfIntegrationAbsoluteTolerance != ReservedHalfTolerance)
                throw new InvalidDataException("The original eight Spec/Rim/Fog fixtures and tolerances are required.");
            for (int i = 0; i < spec.fixtures.Length; i++)
            {
                var f = spec.fixtures[i];
                if (f == null || f.index != SpecIndices[i] || f.expected?.fog == null || f.expected.skinSpec == null || f.expected.hairSpec == null)
                    throw new InvalidDataException("Missing or misidentified Spec/Rim/Fog row: " + i);
                ValidateMaterial(f.input, false); Require(f.nativeScreenParams, 4);
                if ((f.index == 512) != (f.input.light.attenuation == 0))
                    throw new InvalidDataException("The predeclared undefined Rim-gate row identity changed.");
                var e = f.expected;
                Require(e.fog.result, 3); Require(e.skinSpec.result, 3); Require(e.skinSpec.specularColor, 3);
                Require(e.hairSpec.result, 3); Require(e.hairSpec.specularColor, 3); Require(e.hairSpec.rampUV, 2);
                RequireScalars(e.fog.alpha, e.skinSpec.mask, e.skinSpec.lobe, e.hairSpec.strand);
                foreach (var rim in new[] { e.bodyClothRim, e.faceRim, e.hairRim, e.hairTRim })
                {
                    if (rim == null) throw new InvalidDataException("Missing Rim family expectation.");
                    Require(rim.direction, 3); Require(rim.result, 3); RequireScalars(rim.gate);
                }
                Require(e.hairRim.uv, 2);
            }
            if (diffuse == null || diffuse.schema != "endfield-punctual-default-ramp-gpu-expected-v1" || diffuse.status != "Expected CPU algebra only; GPU NOT run."
                || diffuse.fixtures == null || diffuse.fixtures.Length != DiffuseIndices.Length
                || diffuse.predeclaredFloatAbsoluteTolerance != FloatTolerance || diffuse.predeclaredHalfIntegrationAbsoluteTolerance != ReservedHalfTolerance)
                throw new InvalidDataException("The original seven Default/Ramp fixtures and tolerances are required.");
            for (int i = 0; i < diffuse.fixtures.Length; i++)
            {
                var f = diffuse.fixtures[i];
                if (f == null || f.index != DiffuseIndices[i] || f.expected == null) throw new InvalidDataException("Missing or misidentified Default/Ramp row: " + i);
                ValidateMaterial(f.input, true);
                foreach (var e in f.expected.InOrder())
                {
                    if (e == null) throw new InvalidDataException("Missing Default/Ramp family expectation.");
                    Require(e.adjustedLightColor, 3); Require(e.unmaskedSpecularColor, 3); Require(e.@default, 3); Require(e.ramp, 3);
                    RequireScalars(e.autoLimitScale, e.normalLight, e.rampGate);
                }
            }
            if (attenuation == null
                || attenuation.schema != (inputQuantized ? "endfield-punctual-attenuation-input-f32-gpu-expected-v1" : "endfield-punctual-attenuation-gpu-expected-v1")
                || attenuation.status != (inputQuantized ? "Recovered original source expectations from float32-quantized inputs; GPU NOT run." : "CPU expectations only; GPU NOT run.")
                || attenuation.sourceFixtureSha256 != (inputQuantized ? AttenuationHash : OriginalAttenuationHash) || string.IsNullOrEmpty(attenuation.projection)
                || attenuation.fixtures == null || attenuation.fixtures.Length != AttenuationIndices.Length
                || attenuation.floatAbsoluteTolerance != FloatTolerance || attenuation.halfIntegrationAbsoluteTolerance != ReservedHalfTolerance)
                throw new InvalidDataException("The original twenty attenuation fixtures and tolerances are required.");
            if (inputQuantized && (attenuation.precisionAuditSha256 != InputPrecisionAuditHash
                || attenuation.originalFailedGpuReportSha256 != OriginalFailedGpuReportHash
                || attenuation.originalUnprojectedSourceFixtureSha256 != OriginalAttenuationHash))
                throw new InvalidDataException("Secondary input-f32 precision audit or original failed-baseline provenance changed.");
            for (int i = 0; i < attenuation.fixtures.Length; i++)
            {
                var f = attenuation.fixtures[i];
                if (f == null || f.index != AttenuationIndices[i] || f.expectedQuery == null || f.expectedLeaf == null)
                    throw new InvalidDataException("Missing or misidentified attenuation row: " + i);
                foreach (var record in f.Records()) Require(record, 4);
                Require(f.position, 3); RequireScalars(f.characterReceiver, f.cookie);
                Require(f.expectedQuery.direction, 3); Require(f.expectedQuery.axis, 3);
                RequireScalars(f.expectedQuery.volume, f.expectedQuery.attenuation);
                var e = f.expectedLeaf;
                Require(e.axis, 3); Require(e.delta, 3); Require(e.pointDirection, 3); Require(e.direction, 3);
                RequireScalars(e.effective, e.distanceSquared, e.tube, e.distance, e.spot, e.spotDistance, e.volume, e.attenuation);
                Require(f.expectedObbRow0, 4); Require(f.expectedObbRow1, 4); Require(f.expectedObbRow2, 4);
                if (f.expectedNprTypeBits < 0 || f.expectedPackedType < 0 || (f.expectedMaterialEligible != 0 && f.expectedMaterialEligible != 1))
                    throw new InvalidDataException("Invalid supplemental packed-light identity expectation.");
            }
            var probe = attenuation.apiProbe;
            if (probe == null) throw new InvalidDataException("Missing supplemental native API probe.");
            Require(probe.forward, 3); Require(probe.visibleFinalColor, 3); Require(probe.expectedEncoded, 2); Require(probe.expectedPublishedRGB, 3);
            RequireScalars(probe.cameraDistanceFade, probe.flickerScale);
        }

        static void ValidateMaterial(MaterialInput f, bool diffuse)
        {
            if (f?.light == null) throw new InvalidDataException("Missing material/light fixture object.");
            Require(f.light.direction, 3); Require(f.light.color, 3); Require(f.light.npr, 4);
            foreach (var v in new[] { f.geom, f.normal, f.specNormal, f.view, f.specColor, f.current, f.camera, f.diffuse, f.tangent, f.rampRGB }) Require(v, 3);
            Require(f.screen, 2); Require(f.screenUV, 2); Require(f.normalViewXY, 2);
            RequireScalars(f.light.attenuation, f.light.shadow, f.light.specularMultiplier, f.NoV, f.rough, f.metal,
                f.alpha, f.cmmA, f.cameraForwardXZ, f.fragmentDepth, f.depthGap, f.reflectivity, f.edge, f.weather, f.anisotropy);
            if (diffuse) { Require(f.mainDiffuse, 3); Require(f.shadowColor, 3); Require(f.defaultNormal, 3); RequireScalars(f.cast, f.cmmG, f.sdfA); }
        }
        static void Require(float[] a, int count)
        { if (a == null || a.Length != count || a.Any(v => !Finite(v))) throw new InvalidDataException("Missing, empty or nonfinite input vector."); }
        static void Require(double[] a, int count)
        { if (a == null || a.Length != count || a.Any(v => !Finite(v))) throw new InvalidDataException("Missing, empty or nonfinite expected vector."); }
        static void RequireScalars(params double[] a)
        { if (a.Length == 0 || a.Any(v => !Finite(v))) throw new InvalidDataException("Empty or nonfinite scalar fixture."); }
        static bool Finite(double a) => !double.IsNaN(a) && !double.IsInfinity(a);
        static Vector4 V(float[] v, float w = 0) => new Vector4(v[0], v[1], v[2], v.Length == 4 ? v[3] : w);
        static void Compare3(Row row, string name, double[] expected, Vector4 actual)
        { for (int i = 0; i < 3; i++) Compare(row, name + "." + "xyz"[i], expected[i], actual[i]); }
        static void Compare4(Row row, string name, double[] expected, Vector4 actual)
        { for (int i = 0; i < 4; i++) Compare(row, name + "." + "xyzw"[i], expected[i], actual[i]); }
        static void Compare(Row row, string name, double expected, float actual)
        {
            bool finite = Finite(actual);
            double error = finite ? Math.Abs(actual - expected) : double.MaxValue;
            row.components.Add(new Component { name = name, expected = expected, actual = finite ? actual : 0,
                nonfiniteActual = finite ? null : actual.ToString("R", CultureInfo.InvariantCulture), absoluteError = error,
                absoluteTolerance = FloatTolerance, passed = finite && error <= FloatTolerance });
        }
        static void Finish(Row row, int comparisons, Report report)
        {
            row.passed = row.gpuWriteTagsValid && comparisons > 0 && row.components.Count == comparisons && row.components.All(c => c.passed);
            row.maximumAbsoluteError = row.components.Count > 0 ? row.components.Max(c => c.absoluteError) : double.MaxValue;
            report.fixtures.Add(row);
        }
        static string Hash(byte[] bytes)
        { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
    }
}
