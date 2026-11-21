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
    public static class ZZZStandardCompositionChecks
    {
        const string ComputePath = "Assets/ZZZPreview/Validation/ZZZStandardCompositionChecks.compute";
        const string IncludePath = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZStandardComposition.hlsl";
        const string IncludeDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZStandardComposition.hlsl";
        const string Stem = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass02_CharacterToonDeferred_fragment_DX11PixelSM50_";
        const string ReportPath = "D:/ZZZ_unpack/work/material-validation/standard-composition-gpu-report.json";
        const int Count = 8192, Seed = 0x5A7715;
        [StructLayout(LayoutKind.Sequential)] internal struct Input
        {
            public Vector4 positionAndRadius, actorPositionAndAlpha, actorColorAnd7, avatarColorAnd8,
                gradientShape, gradientColor, shadowSamples, shadowSettings, rampLower, rampUpperControl,
                shallowAndSkin, shadowColor, paletteShallow, paletteShallowFade, paletteShadow,
                paletteFront, paletteSSS, paletteShadowFade, albedoAndFlag, normalAndMetallic,
                geometricNormalAndBlackCanvas, lightAndEmission, localSpecular, ambientAndRangeLow,
                additionalAndRangeHigh, actorAmbientSkin, actorAmbientOther, emissionColor,
                auxiliaryAndMask, decolorizationAndOverride, overrideColor, aggregateViewAndDistance,
                aggregateControls, aggregateAvailability;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Output
        {
            public Vector4 actorSeed, gradient, shadows, weightsRegional, weightsScene, composed,
                albedo, tone, lit, overflow, emission, finalColor, aggregateColor,
                aggregateAlbedoAndTone, aggregateLightAndMissing, aggregateOverflow;
        }
        [Serializable] sealed class Error
        {
            public string name;
            public int scalarCount, maximumErrorSample, nonFiniteGpu, nonFiniteReference;
            public float maximumAbsoluteError, absoluteErrorLimit;
            public bool passed;
            public void Add(float gpu, float expected, int sample)
            {
                scalarCount++;
                if (!Finite(gpu)) nonFiniteGpu++;
                if (!Finite(expected)) nonFiniteReference++;
                float error = Mathf.Abs(gpu - expected);
                if (error > maximumAbsoluteError) { maximumAbsoluteError = error; maximumErrorSample = sample; }
            }
            public void Finish() => passed = nonFiniteGpu == 0 && nonFiniteReference == 0 && maximumAbsoluteError <= absoluteErrorLimit;
        }
        [Serializable] sealed class Coverage
        {
            public int skin, nonSkin, blueBelowHalf, blueAtHalf, blueAboveHalf, shadowsOn, shadowsOff,
                perObjectOn, perObjectOff, entityBelowHalf, entityAtHalf, entityAboveHalf,
                gradientOff, gradientOn, blackCanvasOn, emissionBelowHalf, emissionAtHalf, emissionAboveHalf,
                matcapMaskAtHalf, zeroAlbedoChannel, hdrAlbedo, overrideExtrapolation, rampBasisBins,
                aggregateAvailable, aggregateUnavailable;
        }
        [Serializable] sealed class Evidence { public string program, dxbcSha256, parameterMapSha256; }
        [Serializable] sealed class Report
        {
            public int schemaVersion = 1, sampleCount, seed = Seed;
            public string status = "running", createdAtUtc, graphicsApi, unityVersion, productionInclude = IncludePath,
                productionIncludeSha256, failure;
            public string scope = "Installed Standard/Hair explicit-input o0 RGB composition arithmetic, including post-filter shadow mixing, palette weights, native albedo response, light tonemap, specular overflow, ambient, emission and override. External actor/shadow/palette/ambient producers, arbitrary FX variants, fog/deferred resolve and capture pixel parity remain unqualified.";
            public string finiteDomain = "Positive actor radius, finite nonnegative light/color inputs, nonnegative albedo with positive power exponents, valid tonemap range and reciprocal. Source singularities and negative-log domains are retained rather than clamped. Zero albedo channels with positive powers are included.";
            public Evidence[] evidence;
            public Coverage coverage = new Coverage();
            public List<Error> errors = new List<Error>();
        }

        [MenuItem("HoShader/ZZZ/Validate Standard Composition Kernels on GPU")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion, graphicsApi = SystemInfo.graphicsDeviceType.ToString(), productionIncludeSha256 = Hash(IncludeDisk) };
            try
            {
                report.evidence = new[]
                {
                    Pin("03665", "746cc55f9b3b2d4de72e42d12eaea862d9ba8cc7ea6c6500d1587a76c0ed5a78", "f8962395c4268c15fa2b9c46abfc21bd4142ecbd19171e7425d06a5726b84b4d"),
                    Pin("03669", "0d1eb23e4422e55bd66e52b1a2c373b383740fadde882eb69937d4550f172b82", "467c4e0365fdf059ecfe67092492aba86f72270b6edfb0ada9af773b009cbe40")
                };
                if (!SystemInfo.supportsComputeShaders) throw new NotSupportedException("Composition numeric qualification requires compute shaders.");
                string computeDisk = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ComputePath);
                if (!File.ReadAllText(computeDisk).Contains("#include \"" + IncludePath + "\"")) throw new InvalidDataException("Compute must include production composition source.");
                AssetDatabase.ImportAsset(ComputePath, ImportAssetOptions.ForceSynchronousImport);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputePath);
                if (!compute) throw new InvalidDataException("Composition validation compute is missing.");
                var samples = Samples(report.coverage);
                report.sampleCount = samples.Length;
                int inputStride = Marshal.SizeOf<Input>(), outputStride = Marshal.SizeOf<Output>();
                if (inputStride != 544 || outputStride != 256) throw new InvalidDataException("Composition GPU structure stride changed.");
                var actual = new Output[samples.Length];
                using (var inputBuffer = new ComputeBuffer(samples.Length, inputStride))
                using (var outputBuffer = new ComputeBuffer(samples.Length, outputStride))
                {
                    inputBuffer.SetData(samples);
                    int kernel = compute.FindKernel("ValidateStandardComposition");
                    compute.SetInt("_CompositionCount", samples.Length);
                    compute.SetBuffer(kernel, "_CompositionInputs", inputBuffer);
                    compute.SetBuffer(kernel, "_CompositionOutputs", outputBuffer);
                    compute.Dispatch(kernel, (samples.Length + 63) / 64, 1, 1);
                    outputBuffer.GetData(actual);
                }
                var errors = new[]
                {
                    NewError("Actor light seed and attenuation", .00005f), NewError("Ambient gradient", .00005f),
                    NewError("Post-filter shadow pair and triplet", .00005f), NewError("Seven-ramp palette coefficients", .00005f),
                    NewError("Regional palette diffuse-light assembly", .0001f), NewError("Native non-skin albedo response", .00005f),
                    NewError("Native light-tonemap ratio", .00005f), NewError("Direct/additional/actor-ambient color assembly", .0003f),
                    NewError("Extra specular overflow", .0002f), NewError("Emission mask and color", .00005f),
                    NewError("Decolorization/contrast/override final o0 RGB", .0005f),
                    NewError("Complete material entrypoint with explicit producers", .0005f),
                    NewError("Entrypoint unavailable mask and diagnostic fallback", 0f)
                };
                for (int index = 0; index < samples.Length; index++)
                {
                    Output expected = Reference(samples[index]); Output gpu = actual[index];
                    Compare(errors[0], gpu.actorSeed, expected.actorSeed, 4, index);
                    Compare(errors[1], gpu.gradient, expected.gradient, 3, index);
                    Compare(errors[2], gpu.shadows, expected.shadows, 4, index);
                    errors[2].Add(gpu.weightsScene.w, expected.weightsScene.w, index);
                    Compare(errors[3], gpu.weightsRegional, expected.weightsRegional, 4, index);
                    Compare(errors[3], gpu.weightsScene, expected.weightsScene, 3, index);
                    Compare(errors[4], gpu.composed, expected.composed, 3, index);
                    Compare(errors[5], gpu.albedo, expected.albedo, 3, index);
                    errors[6].Add(gpu.tone.x, expected.tone.x, index);
                    Compare(errors[7], gpu.lit, expected.lit, 3, index);
                    Compare(errors[8], gpu.overflow, expected.overflow, 3, index);
                    Compare(errors[9], gpu.emission, expected.emission, 3, index);
                    Compare(errors[10], gpu.finalColor, expected.finalColor, 3, index);
                    Output aggregate = AggregateReference(samples[index]);
                    Error aggregateError = samples[index].aggregateAvailability.x == 63f ? errors[11] : errors[12];
                    Compare(aggregateError, gpu.aggregateColor, aggregate.aggregateColor, 3, index);
                    Compare(aggregateError, gpu.aggregateAlbedoAndTone, aggregate.aggregateAlbedoAndTone, 4, index);
                    Compare(aggregateError, gpu.aggregateLightAndMissing, aggregate.aggregateLightAndMissing, 4, index);
                    Compare(aggregateError, gpu.aggregateOverflow, aggregate.aggregateOverflow, 3, index);
                }
                foreach (var error in errors) error.Finish();
                report.errors.AddRange(errors);
                report.status = errors.All(error => error.passed) ? "passed-standard-composition-gpu-numeric-validation" : "failed-standard-composition-numeric-comparison";
                if (report.status != "passed-standard-composition-gpu-numeric-validation") throw new InvalidDataException("Composition arithmetic differs from the independent scalar reference.");
            }
            catch (Exception error) { report.failure = error.ToString(); if (report.status == "running") report.status = "failed"; throw; }
            finally { Directory.CreateDirectory(Path.GetDirectoryName(ReportPath)); File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true)); }
            Debug.Log("ZZZ_STANDARD_COMPOSITION_GPU " + report.status + " samples=" + report.sampleCount);
        }

        static Evidence Pin(string program, string dxbc, string map)
        {
            var evidence = new Evidence { program = program, dxbcSha256 = Hash(Stem + program + ".dxbc"), parameterMapSha256 = Hash(Stem + program + ".parameters.json") };
            if (evidence.dxbcSha256 != dxbc || evidence.parameterMapSha256 != map) throw new InvalidDataException("Pinned composition source changed: " + program);
            return evidence;
        }
        static Error NewError(string name, float limit) => new Error { name = name, absoluteErrorLimit = limit };
        static void Compare(Error error, Vector4 actual, Vector4 expected, int count, int sample)
        { for (int index = 0; index < count; index++) error.Add(actual[index], expected[index], sample); }

        static Input[] Samples(Coverage coverage)
        {
            var random = new System.Random(Seed);
            var result = new Input[Count];
            float[] halfEdges = { .49999997f, .5f, .50000006f, 0f, 1f };
            float[] emissionEdges = { .49999997f, .5f, .50000006f, 0f, 1f };
            float[] maskEdges = { .19999999f, .2f, .20000002f, 0f, 1f };
            var basisBins = new HashSet<int>();
            for (int index = 0; index < result.Length; index++)
            {
                var sample = new Input
                {
                    positionAndRadius = V(random, -.5f, .5f, 1f + Next(random, 0f, 2f)),
                    actorPositionAndAlpha = V(random, -.5f, .5f, index % 3 == 0 ? 0f : index % 3 == 1 ? 1f : Next(random, 0f, 1f)),
                    actorColorAnd7 = V(random, .05f, 2f, index % 5 == 0 ? 0f : index % 5 == 1 ? 1f : Next(random, 0f, 1f)),
                    avatarColorAnd8 = V(random, .05f, 2f, index % 5 == 0 ? 0f : index % 5 == 1 ? 1f : Next(random, 0f, 1f)),
                    gradientShape = V(random, -.8f, .8f, index % 3 == 0 ? 0f : index % 3 == 1 ? -.5f : .5f),
                    gradientColor = V(random, 0f, 1f, Next(random, 0f, 1f)),
                    shadowSamples = new Vector4(Next(random, 0f, 1f), Next(random, -1f, 0f), halfEdges[index % 5], halfEdges[(index / 5) % 5]),
                    shadowSettings = new Vector4(Next(random, 0f, 1f), index % 3 == 0 ? 0f : index % 3 == 1 ? 1f : Next(random, 0f, 1f), halfEdges[(index / 25) % 5], index % 4 == 0 ? 0f : index % 4 == 1 ? .2f : index % 4 == 2 ? .4f : 1f),
                    rampLower = V(random, 0f, 1f, Next(random, 0f, 1f)),
                    rampUpperControl = V(random, 0f, 1f, index % 3 == 0 ? 0f : index % 3 == 1 ? 1f : Next(random, 0f, 1f)),
                    shallowAndSkin = V(random, .05f, 1.5f, index % 2), shadowColor = V(random, .05f, 1.5f, 0f),
                    paletteShallow = V(random, 0f, 1.2f, 0f), paletteShallowFade = V(random, 0f, 1.2f, 0f),
                    paletteShadow = V(random, 0f, 1.2f, 0f), paletteFront = V(random, 0f, 1.2f, 0f),
                    paletteSSS = V(random, 0f, 1.2f, 0f), paletteShadowFade = V(random, 0f, 1.2f, 0f),
                    albedoAndFlag = V(random, .0001f, 2f, halfEdges[(index / 125) % 5]),
                    normalAndMetallic = UnitV(random, Next(random, 0f, 1f)),
                    geometricNormalAndBlackCanvas = V(random, -.7f, .7f, halfEdges[(index / 625) % 5]),
                    lightAndEmission = UnitV(random, emissionEdges[(index / 7) % 5]),
                    localSpecular = V(random, 0f, 4f, Next(random, 0f, 1f)), ambientAndRangeLow = V(random, 0f, .5f, .1f),
                    additionalAndRangeHigh = V(random, 0f, .5f, 1.5f), actorAmbientSkin = V(random, 0f, .3f, 0f),
                    actorAmbientOther = V(random, 0f, .3f, 0f), emissionColor = V(random, 0f, 2f, 0f),
                    auxiliaryAndMask = new Vector4(Next(random, -.2f, 1.2f), Next(random, -.2f, 1.2f), maskEdges[(index / 11) % 5], halfEdges[(index / 13) % 5]),
                    decolorizationAndOverride = new Vector4(index % 3 == 0 ? 0f : index % 3 == 1 ? 1f : Next(random, -.2f, 1.2f), index % 3 == 0 ? 0f : index % 3 == 1 ? 1f : Next(random, 0f, 2f), index % 4 == 0 ? -.25f : index % 4 == 1 ? 1.25f : Next(random, 0f, 1f), 0f),
                    overrideColor = V(random, 0f, 2f, Next(random, 0f, 1f)),
                    aggregateViewAndDistance = UnitV(random, Next(random, .01f, 10f)),
                    aggregateControls = new Vector4(Next(random, -1f, 1f), index % 2 == 0 ? .05f : .1f, index % 3 == 0 ? 0f : index % 3 == 1 ? .5f : 1f, halfEdges[index % 5]),
                    aggregateAvailability = new Vector4(index % 2 == 0 ? 63f : index % 16 == 15 ? 0f : (63u & ~(1u << ((index / 2) % 6))), 0f, 0f, 0f)
                };
                if (index < 7 * 25)
                {
                    sample.rampLower = Vector4.zero; sample.rampUpperControl = new Vector4(0f, 0f, 0f, sample.rampUpperControl.w);
                    int basis = index % 7; basisBins.Add(basis);
                    if (basis < 4) sample.rampLower[basis] = 1f; else sample.rampUpperControl[basis - 4] = 1f;
                }
                else
                {
                    float sum = (sample.rampLower.x + sample.rampLower.y) + (sample.rampLower.z + sample.rampLower.w);
                    sum = sum + ((sample.rampUpperControl.x + sample.rampUpperControl.y) + sample.rampUpperControl.z);
                    sample.rampLower /= sum;
                    for (int component = 0; component < 3; component++) sample.rampUpperControl[component] /= sum;
                }
                if (index % 9 == 0) sample.albedoAndFlag[index % 3] = 0f;
                if (index % 17 == 0) { sample.albedoAndFlag.x = sample.albedoAndFlag.y = sample.albedoAndFlag.z = 0f; }
                if (index % 19 == 0) sample.actorPositionAndAlpha = new Vector4(sample.positionAndRadius.x, sample.positionAndRadius.y, sample.positionAndRadius.z, sample.actorPositionAndAlpha.w);
                if (sample.shallowAndSkin.w > .5f) coverage.skin++; else coverage.nonSkin++;
                if (sample.albedoAndFlag.w < .5f) coverage.blueBelowHalf++; else if (sample.albedoAndFlag.w == .5f) coverage.blueAtHalf++; else coverage.blueAboveHalf++;
                if (sample.shadowSamples.z > .5f) coverage.shadowsOn++; else coverage.shadowsOff++;
                if (sample.shadowSamples.w > .5f) coverage.perObjectOn++; else coverage.perObjectOff++;
                if (sample.shadowSettings.z < .5f) coverage.entityBelowHalf++; else if (sample.shadowSettings.z == .5f) coverage.entityAtHalf++; else coverage.entityAboveHalf++;
                if (sample.gradientShape.w == 0f) coverage.gradientOff++; else coverage.gradientOn++;
                if (sample.geometricNormalAndBlackCanvas.w > .5f) coverage.blackCanvasOn++;
                if (sample.lightAndEmission.w < .5f) coverage.emissionBelowHalf++; else if (sample.lightAndEmission.w == .5f) coverage.emissionAtHalf++; else coverage.emissionAboveHalf++;
                if (sample.auxiliaryAndMask.w == .5f) coverage.matcapMaskAtHalf++;
                if (sample.albedoAndFlag.x == 0f || sample.albedoAndFlag.y == 0f || sample.albedoAndFlag.z == 0f) coverage.zeroAlbedoChannel++;
                if (sample.albedoAndFlag.x > 1f || sample.albedoAndFlag.y > 1f || sample.albedoAndFlag.z > 1f) coverage.hdrAlbedo++;
                if (sample.decolorizationAndOverride.z < 0f || sample.decolorizationAndOverride.z > 1f) coverage.overrideExtrapolation++;
                if (sample.aggregateAvailability.x == 63f) coverage.aggregateAvailable++; else coverage.aggregateUnavailable++;
                result[index] = sample;
            }
            coverage.rampBasisBins = basisBins.Count;
            if (coverage.rampBasisBins != 7 || coverage.blueAtHalf == 0 || coverage.entityAtHalf == 0 || coverage.emissionAtHalf == 0 || coverage.zeroAlbedoChannel == 0)
                throw new InvalidDataException("Composition branch coverage is incomplete.");
            return result;
        }

        static Output Reference(Input input)
        {
            var output = new Output();
            Vector3 position = XYZ(input.positionAndRadius), displacement = XYZ(input.actorPositionAndAlpha) - position;
            float distance = Mathf.Max(1.17549435e-38f, Dot(displacement, displacement));
            float radiusSquared = input.positionAndRadius.w * input.positionAndRadius.w;
            float amount = Mathf.Max(0f, 1f - distance / radiusSquared);
            float attenuation = Mad(amount, amount - 1f, 1f), alpha = input.actorPositionAndAlpha.w;
            var baseLight = Vector3.zero;
            for (int c = 0; c < 3; c++)
            {
                float delta = input.actorColorAnd7[c] - input.avatarColorAnd8[c];
                float mixed = Mad(amount, delta, input.avatarColorAnd8[c]);
                baseLight[c] = Mad(alpha, mixed - .800000012f, .800000012f);
                output.actorSeed[c] = baseLight[c];
            }
            output.actorSeed.w = attenuation;
            if (input.gradientShape.w != 0f)
            {
                float weight = Sat(Dot(XYZ(input.gradientShape), position) - input.gradientShape.w);
                for (int c = 0; c < 3; c++)
                {
                    float multiply = input.gradientColor[c] * baseLight[c], sum = input.gradientColor[c] + baseLight[c];
                    float screen = Mad(-baseLight[c], input.gradientColor[c], sum);
                    float target = Mad(input.gradientColor.w, screen, multiply);
                    baseLight[c] = Mad(weight, target - baseLight[c], baseLight[c]);
                }
            }
            output.gradient = V4(baseLight);
            float actor7 = input.actorColorAnd7.w, actor8 = input.avatarColorAnd8.w;
            float entityY = input.shadowSettings.z, avatarAlpha = input.shadowSettings.x, receive = input.shadowSettings.y;
            float ordinary = 1f, modified = 1f;
            if (input.shadowSamples.z > .5f)
            {
                float main = Mad(entityY, 1f - actor7, actor7) * input.shadowSamples.x;
                float enabled = Sat(Mad(actor8, 2f, -1f)), contribution = avatarAlpha * enabled;
                float objectVisibility = Mathf.Min(1f, Mad(enabled, input.shadowSamples.y, 1f));
                if (!(input.shadowSamples.w > .5f)) objectVisibility = 1f;
                float combined = objectVisibility * main;
                ordinary = Mad(combined, receive, 1f - receive);
                modified = Mad(combined, receive * contribution, Mad(-contribution, receive, 1f));
            }
            float packed = Sat(2.5f * input.shadowSettings.w); modified = Mad(1f - packed, modified, packed);
            float coordinate = Mad(entityY, ordinary - modified, modified);
            var triplet = new Vector3(Sat(Mathf.Min(Mad(coordinate, 2f, 0f), Mad(coordinate, -2f, 2f))), Sat(Mad(coordinate, 2f, -1f)), Sat(Mad(coordinate, -2f, 1f)));
            if (entityY > .5f)
            {
                float scale = avatarAlpha * actor8, a = triplet.x * scale;
                float residualA = Mad(-triplet.z, scale, triplet.z), residualB = Mad(-triplet.x, scale, triplet.x);
                float b = triplet.y + (residualA + residualB);
                float residualA2 = Mad(-a, actor7, a), residualB2 = Mad(-b, actor7, b);
                triplet.z = Mad(triplet.z, scale, residualA2 + residualB2);
                triplet.x = a * actor7; triplet.y = b * actor7;
            }
            else { triplet.x = triplet.x * actor8; triplet.z = triplet.z * actor8; }
            output.shadows = new Vector4(ordinary, modified, triplet.x, triplet.y);
            Vector4 w = input.rampLower, upper = input.rampUpperControl;
            float residual = 1f - w.x; residual = residual - w.y; residual = residual - w.z;
            float tripletSum = triplet.x + triplet.y;
            var regional = new Vector4(w.w * tripletSum, Mad(triplet.z, residual, w.z), w.y + Mad(-w.x, upper.w, w.x), upper.w * w.x);
            var scene = new Vector3(triplet.y * upper.y, Mad(upper.y + upper.z, triplet.x, upper.x * tripletSum), triplet.y * upper.z);
            output.weightsRegional = regional; output.weightsScene = new Vector4(scene.x, scene.y, scene.z, triplet.z);
            float maximum = Mathf.Max(Mathf.Max(baseLight.x + 1.17549435e-38f, baseLight.y + 1.17549435e-38f), baseLight.z + 1.17549435e-38f);
            float normalizedScale = Mathf.Min(1f, 1f / maximum), adjustedAttenuation = Mad(actor8, 1f - attenuation, attenuation);
            var composed = Vector3.zero;
            for (int c = 0; c < 3; c++)
            {
                float shallow = input.shallowAndSkin[c] * input.paletteShallow[c], shallowFade = input.shallowAndSkin[c] * input.paletteShallowFade[c];
                float shadow = input.shadowColor[c] * input.paletteShadow[c], shadowFade = input.shadowColor[c] * input.paletteShadowFade[c];
                float scaled = baseLight[c] * adjustedAttenuation, normalized = scaled * normalizedScale;
                float sceneColor = input.paletteFront[c] * scene.x;
                sceneColor = Mad(input.paletteSSS[c], scene.y, sceneColor); sceneColor = Mad(scene.z, 1f, sceneColor);
                float regionColor = shadow * regional.z;
                regionColor = Mad(shadowFade, regional.w, regionColor); regionColor = Mad(shallowFade, regional.y, regionColor); regionColor = Mad(shallow, regional.x, regionColor);
                float combined = regionColor * normalized; combined = Mad(scaled, sceneColor, combined);
                composed[c] = Mad(alpha, combined - baseLight[c], baseLight[c]);
            }
            output.composed = V4(composed);
            bool skin = input.shallowAndSkin.w > .5f;
            Vector3 albedo = AlbedoReference(input, skin);
            output.albedo = V4(albedo);
            var totalLight = XYZ(input.ambientAndRangeLow) + composed; totalLight = XYZ(input.additionalAndRangeHigh) + totalLight;
            float luminance = Dot(totalLight, new Vector3(.212672904f, .715152204f, .0721750036f));
            float range = input.additionalAndRangeHigh.w - input.ambientAndRangeLow.w, inverseRange = 1f / range;
            float offset = Mad(-input.ambientAndRangeLow.w, inverseRange, 1f);
            float reciprocal = 1f / Mad(luminance, inverseRange, offset);
            float mapped = Mad(-range, reciprocal, input.additionalAndRangeHigh.w);
            if (luminance < input.ambientAndRangeLow.w) mapped = luminance;
            float tone = mapped / (.0000999999975f + luminance);
            output.tone = new Vector4(tone, tone, tone, tone);
            var lit = Vector3.zero; var overflow = Vector3.zero;
            float diffuseScale = -input.normalAndMetallic.w * .959999979f + .959999979f;
            for (int c = 0; c < 3; c++)
            {
                float diffuse = albedo[c] * diffuseScale, direct = composed[c] * tone;
                float specular = input.localSpecular[c] * direct;
                overflow[c] = Mathf.Max(0f, Mad(input.localSpecular[c], direct, -1f));
                float value = Mad(diffuse, direct, specular);
                float additional = input.additionalAndRangeHigh[c] * tone; value = Mad(additional, diffuse, value);
                float ambient = skin ? input.actorAmbientSkin[c] : input.actorAmbientOther[c];
                if (input.geometricNormalAndBlackCanvas.w > .5f) ambient = .0500000007f;
                float ambientAlbedo = tone * albedo[c]; value = Mad(ambient, ambientAlbedo, value);
                lit[c] = value + overflow[c];
            }
            output.lit = V4(lit); output.overflow = V4(overflow);
            float mask = Sat(input.auxiliaryAndMask.z);
            bool emissionOn = input.lightAndEmission.w > .5f, emissionAndMask = input.auxiliaryAndMask.w > .5f && emissionOn;
            float remapped = Mathf.Max(0f, (mask - .200000003f) * 1.25f);
            float factor = emissionOn ? (emissionAndMask ? remapped : mask) : 0f;
            var emission = Vector3.zero;
            for (int c = 0; c < 3; c++) { float value = input.emissionColor[c] * factor; value = value * albedo[c]; emission[c] = input.lightAndEmission.w >= .5f ? value : 0f; }
            output.emission = V4(emission);
            var final = lit + emission;
            float finalLuminance = Dot(final, new Vector3(.298999995f, .587000012f, .114f));
            float overrideWeight = input.decolorizationAndOverride.z * input.overrideColor.w;
            for (int c = 0; c < 3; c++)
            {
                float value = final[c] - finalLuminance;
                value = Mad(input.decolorizationAndOverride.x, value, finalLuminance); value = value - .5f;
                value = Mathf.Max(0f, Mad(input.decolorizationAndOverride.y, value, .5f));
                final[c] = Mad(overrideWeight, input.overrideColor[c] - value, value);
            }
            output.finalColor = V4(final);
            return output;
        }

        // Optional material values let production raster fixtures reuse this
        // independent scalar oracle; the compute fixtures keep their old defaults.
        internal static Output AggregateReference(Input input, float vertexAlphaWeight = .75f,
            bool paletteAlreadySelected = false, float specularIntensity = .1f,
            float shapeSoftness = .1f, float specularRange = 1f,
            float toonSpecular = .01f, float modelSize = 1f, float fadeByZ = 1f)
        {
            uint missing = 63u & ~(uint)input.aggregateAvailability.x;
            if (missing != 0u) return new Output { aggregateColor = V4(XYZ(input.albedoAndFlag)), aggregateLightAndMissing = new Vector4(0f, 0f, 0f, missing) };
            Input stage = input;
            var displacement = XYZ(input.actorPositionAndAlpha) - XYZ(input.positionAndRadius);
            float inverseDistance = 1f / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, Dot(displacement, displacement)));
            var view = XYZ(input.aggregateViewAndDistance); var light = Vector3.zero;
            for (int c = 0; c < 3; c++)
            {
                float difference = Mad(displacement[c], inverseDistance, -view[c]);
                light[c] = Mad(input.actorPositionAndAlpha.w, difference, view[c]);
                stage.lightAndEmission[c] = light[c];
            }
            var normal = XYZ(input.normalAndMetallic);
            float d = Dot(normal, light), vertical = Mathf.Min(1f, 3f * light.y);
            vertical = -vertical * .5f + normal.y; vertical = Sat(1.5f + vertical);
            float modified = (1f + d) * vertical - 1f;
            float corrected = vertexAlphaWeight * (modified - d) + d;
            float q = input.aggregateControls.x * 2f + corrected;
            float s = Mathf.Max(.00001f, input.aggregateControls.y), inverseS = 1f / s;
            float a = 3f * q; a = a + 3f;
            float b = Mad(q, 3f, -(1.5f * s)); b = b + 1f;
            float z = Mad(q, 3f, -(4.5f * s)); z = z - 1f;
            float denominator = Mad(-s, 3f, 2f); a /= denominator; b /= denominator; z /= denominator;
            float u = Mad(q + .333299994f, inverseS, .5f), v = Mad(q - .333299994f, inverseS, .5f), w = Mad(q - .333299994f, inverseS, -.5f);
            stage.rampLower = new Vector4(Sat(1f - a), Sat(Mathf.Min(1f - u, a)), Sat(Mathf.Min(u, 1f - b)), Sat(Mathf.Min(1f - v, b)));
            stage.rampUpperControl = new Vector4(Sat(Mathf.Min(1f - w, v)), Sat(Mathf.Min(w, 1f - z)), Sat(z), input.rampUpperControl.w);
            stage.shallowAndSkin = V4(FadeReference(XYZ(input.shallowAndSkin), input.aggregateViewAndDistance.w, input.shadowSettings.w, fadeByZ));
            stage.shallowAndSkin.w = input.shallowAndSkin.w;
            stage.shadowColor = V4(FadeReference(XYZ(input.shadowColor), input.aggregateViewAndDistance.w, input.shadowSettings.w, fadeByZ));
            bool skin = input.shallowAndSkin.w > .5f;
            if (skin && !paletteAlreadySelected)
            {
                stage.paletteShallow = input.paletteSSS; stage.paletteShallowFade = input.paletteFront;
                stage.paletteShadow = input.paletteShallow; stage.paletteFront = input.paletteShadow;
                stage.paletteSSS = input.paletteShadowFade; stage.paletteShadowFade = input.paletteShallowFade;
            }
            Vector3 albedo = AlbedoReference(stage, skin);
            Vector3 specular = SpecularReference(input, albedo, view, light, q,
                specularIntensity, shapeSoftness, specularRange, toonSpecular, modelSize);
            stage.localSpecular = V4(specular);
            Output expected = Reference(stage);
            return new Output
            {
                aggregateColor = expected.finalColor,
                aggregateAlbedoAndTone = new Vector4(expected.albedo.x, expected.albedo.y, expected.albedo.z, expected.tone.x),
                aggregateLightAndMissing = expected.composed,
                aggregateOverflow = expected.overflow
            };
        }

        static Vector3 FadeReference(Vector3 source, float distance, float packedW, float fadeByZ = 1f)
        {
            float f = Mathf.Min(1f, .437249988f * distance);
            float x = f * packedW - f, y = -f * packedW + f;
            x += 1f; y -= 1f; x *= fadeByZ; y = y * fadeByZ + 1f;
            var color = source + Vector3.one * 6.10351562e-05f;
            float average = color.x + color.y; average += color.z; average *= .333330005f;
            for (int c = 0; c < 3; c++) color[c] = Sat(color[c] / average) * x + color[c] * y;
            return color;
        }

        static Vector3 SpecularReference(Input input, Vector3 albedo, Vector3 view, Vector3 light, float q,
            float specularIntensity = .1f, float shapeSoftness = .1f, float specularRange = 1f,
            float toonSpecular = .01f, float modelSize = 1f)
        {
            Vector3 normal = XYZ(input.normalAndMetallic), half = view + light;
            half *= 1f / Mathf.Sqrt(Dot(half, half));
            float smoothness = Sat(input.auxiliaryAndMask.y), gloss = input.aggregateControls.z;
            float rough = -smoothness * gloss + 1f; rough *= rough;
            float squaredRough = rough * rough, normalization = rough * 4f + 2f;
            float mask = input.localSpecular.w;
            if (input.aggregateControls.w > .5f)
            {
                float shape = Sat(q * 1.5f - .5f), nh = Sat(Dot(normal, half));
                shape *= shape; shape = -shape * nh + 1f; shape = mask - shape;
                mask = Sat(shape / Mathf.Max(.00001f, shapeSoftness));
            }
            float nl = Sat((specularRange * Dot(normal, light)) * .75f + .25f), ndoth = Sat((Dot(normal, half) * specularRange) * .75f + .25f), lh = Sat((Dot(light, half) * specularRange) * .75f + .25f);
            ndoth *= ndoth;
            float denominator = ndoth * (squaredRough - 1f) + 1.00001001f;
            lh *= lh; denominator *= denominator; lh = Mathf.Max(.100000001f, lh);
            denominator *= lh; denominator *= normalization;
            float response = squaredRough / denominator;
            response = Sat(-smoothness * gloss + response); response *= nl;
            response /= Mathf.Max(.00001f, rough); response = (modelSize * toonSpecular) * response;
            response = Sat(10f * response); response *= 100f;
            float alternate = Mathf.Min(1f, .166663334f / lh); alternate *= nl; alternate *= 100f;
            if (!(input.aggregateControls.w < .5f)) response = alternate;
            var result = Vector3.zero;
            float intensity = specularIntensity * mask;
            for (int c = 0; c < 3; c++)
            {
                float reflectance = input.normalAndMetallic.w * (albedo[c] - .0399999991f) + .0399999991f;
                float color = intensity * input.localSpecular[c]; color *= reflectance; result[c] = response * color;
            }
            return result;
        }

        static Vector3 AlbedoReference(Input input, bool skin)
        {
            Vector3 albedo = XYZ(input.albedoAndFlag); if (skin) return albedo;
            Vector3 n = XYZ(input.normalAndMetallic), light = XYZ(input.lightAndEmission);
            Vector3 selected = input.albedoAndFlag.w > .5f ? n : XYZ(input.geometricNormalAndBlackCanvas);
            float luminance = Dot(albedo, new Vector3(.289999992f, .600000024f, .109999999f));
            float exponentA = Mad(luminance, .287499994f, 1.4375f), exponentB = Mad(luminance, .400000006f, 1f);
            float d = Dot(n, light), selectedDot = Dot(light, selected);
            float weight = Sat(Mad(-(selectedDot - d), 3f, 1f)), twice = weight + weight;
            weight = Mathf.Sqrt(weight); weight = twice * weight; weight = Mathf.Min(1f, weight);
            float halfLambert = Mad(d, .5f, .5f), clamped = Sat(d);
            weight = Mad(halfLambert, weight, -clamped); weight = Mad(weight, .5f, clamped);
            selectedDot = Sat(selectedDot);
            float maximum = Mathf.Max(Mathf.Max(albedo.y, albedo.z), albedo.x);
            float exponent = Mad(weight, 1f - exponentA, exponentA), multiplier = Mad(-luminance, .0500000007f, 1.04999995f);
            var result = Vector3.zero;
            for (int c = 0; c < 3; c++)
            {
                float normalized = maximum > 1f ? albedo[c] / maximum : albedo[c];
                float powered = Exp2(Log2(normalized) * exponent);
                float midpoint = Mad(powered - albedo[c], .5f, albedo[c]);
                float regular = Mad(selectedDot, powered - midpoint, midpoint);
                float flagged = Exp2(Log2(albedo[c]) * exponentB) * multiplier;
                result[c] = input.albedoAndFlag.w < .5f ? regular : flagged;
            }
            return result;
        }
        static Vector4 V(System.Random random, float low, float high, float w) => new Vector4(Next(random, low, high), Next(random, low, high), Next(random, low, high), w);
        static Vector4 UnitV(System.Random random, float w)
        {
            var value = new Vector3(Next(random, -.8f, .8f), Next(random, -.8f, .8f), Next(random, .3f, 1f));
            value *= 1f / Mathf.Sqrt(Dot(value, value)); return new Vector4(value.x, value.y, value.z, w);
        }
        static Vector3 XYZ(Vector4 value) => new Vector3(value.x, value.y, value.z);
        static Vector4 V4(Vector3 value) => new Vector4(value.x, value.y, value.z, 0f);
        static float Dot(Vector3 a, Vector3 b) => (a.x * b.x + a.y * b.y) + a.z * b.z;
        static float Mad(float a, float b, float c) => (float)((double)a * b + c);
        static float Sat(float value) => Mathf.Clamp01(value);
        static float Log2(float value) => (float)Math.Log(value, 2.0);
        static float Exp2(float value) => (float)Math.Pow(2.0, value);
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static float Next(System.Random random, float low, float high) => low + (float)random.NextDouble() * (high - low);
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif
