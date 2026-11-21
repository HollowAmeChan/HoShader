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
    public static class ZZZFaceLightingChecks
    {
        const string ComputePath = "Assets/ZZZPreview/Validation/ZZZFaceLightingChecks.compute";
        const string IncludeAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZFaceLighting.hlsl";
        const string IncludeDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZFaceLighting.hlsl";
        const string NativeRoot = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/";
        const string Stem = "miHoYo_Character_NapAvatarStandardFace__8174284373312262851__sub00_pass02_FaceToonDeferred_";
        const string OutputPath = "D:/ZZZ_unpack/work/material-validation/face-lighting-gpu-report.json";
        const int Count = 8192, Seed = 0xFACE31;
        const float Tolerance = .0003f;

        [StructLayout(LayoutKind.Sequential)] internal struct Input
        {
            public Vector4 entity, middle, objectX, objectY, worldToObjectX, worldToObjectY, worldToObjectZ, anglePair;
            public Vector4 diffuse, outline0, outline1, outline2, view, head0, head1, head2, material, map;
            public Vector4 normal, interpolatedNormal, light, actor, shadow, shadowOther, lightColor;
            public Vector4 palette0, palette1, palette2, palette3, palette4, palette5;
            public Vector4 ambient, additional, indirect, finalParameters, overrideColor, control;
        }
        [StructLayout(LayoutKind.Sequential)] struct GpuOutput
        {
            public Vector4 angles, noseFactor, noseAlbedo, weights0, weights1, palette, extraNose, albedo, finalColor;
            public Vector4 preparedDirection, preparedColor, resolvedShadow, palettePairing;
        }
        #pragma warning disable 0649
        [Serializable] sealed class NativeMap { public int BlobIndex; public string dxbcSha256; public Parameters subProgramParameters; }
        [Serializable] sealed class Parameters { public ConstantBuffer[] constantBuffers; }
        [Serializable] sealed class ConstantBuffer { public string name; public Binding[] vectors; }
        [Serializable] sealed class Binding { public string name; public int byteOffset; }
        #pragma warning restore 0649
        [Serializable] sealed class Error
        {
            public string name; public int scalarCount, exactMismatches, nonFinite, maxErrorSample;
            public float maxAbsoluteError; public bool passed;
        }
        [Serializable] sealed class Coverage
        {
            public int directZeroDomain, entityZeroDomain, zeroObjectBasis, zeroLocalBasis;
            public int signedAngleZero, directAngleAxes, stencilBoundary, entityBoundary, mapLightingBoundary, alphaBoundary;
            public int noseEquality, skinCases, nonSkinCases, singularExtraNoseProjection;
            public int actorMixByte28Sentinel, nonUnitLightDirections, palettePairingSentinels;
        }
        [Serializable] sealed class Source { public string program, dxbcSha256, parameterMapSha256; }
        [Serializable] sealed class Report
        {
            public string status = "running", createdAtUtc, failure, graphicsApi, productionIncludeSha256;
            public string scope = "Installed Face VS60/PS1500 pure functions with explicit actor/global/head/shadow inputs. No native external producer or capture parity. Supplied geometric normal and view are normalized; prepared light direction is the source material-alpha interpolation and may be nonunit. The angle/light preparation and extra-nose Try interfaces report valid=0 for singular domains; their diagnostic values are reconstruction contracts, not qualified native fallbacks. Raw extra-nose arithmetic is evaluated only on nonzero projected-light inputs. Source zero-normal normalization and zero-color log domains remain unqualified.";
            public string sourceOffsets = "VS b2: MiddlePointPosition0/PackedParams1.z40; actor stride128 byte16 light position. PS b3: headRows80/96/112, EntityInfo.y644; actor bytes28/32/52. PS b4: Color864, AlbedoSmoothness1764/1768/1772, NoseDisp1824/1828, ShadowFade1752; Globals tonemap304 and scenePalette48..224.";
            public int sampleCount, seed; public float maximumAllowedAbsoluteError = Tolerance;
            public Coverage coverage = new Coverage(); public List<Source> sources = new List<Source>(); public List<Error> errors = new List<Error>();
        }

        [MenuItem("HoShader/ZZZ/Validate Face Lighting Kernels on GPU")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), graphicsApi = SystemInfo.graphicsDeviceType.ToString(), seed = Seed, productionIncludeSha256 = Hash(IncludeDisk) };
            try
            {
                Require(SystemInfo.supportsComputeShaders, "Compute shaders are unavailable.");
                Verify(report, Stem + "vertex_DX11VertexSM50_00060", 60, "b5d50f9126c5ff5ac79f0a47f9eb357cdd60655c373a8950400bff761b23f0dc");
                var source = Verify(report, Stem + "fragment_DX11PixelSM50_01500", 1500, "19fb654a71207f0e464e3e24d9b10a3695962feb06f1d88b1918c9c0a0f1cbc5");
                var bindings = source.subProgramParameters.constantBuffers.SelectMany(c => c.vectors).ToArray();
                Require(bindings.Any(b => b.name == "_NoseLineHoriDisp" && b.byteOffset == 1824)
                    && bindings.Any(b => b.name == "_HeadMatrixWS2OS2" && b.byteOffset == 112), "Pinned Face parameter offsets differ.");
                string project = Directory.GetParent(Application.dataPath).FullName;
                Require(File.ReadAllText(Path.Combine(project, ComputePath)).Contains("#include \"" + IncludeAsset + "\""), "GPU check must include production HLSL.");
                AssetDatabase.ImportAsset(ComputePath, ImportAssetOptions.ForceSynchronousImport);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputePath);
                Require(compute, "Face lighting compute asset missing.");
                var samples = Samples(report.coverage); report.sampleCount = samples.Length;
                Require(Marshal.SizeOf<Input>() == 592 && Marshal.SizeOf<GpuOutput>() == 208, "Face lighting structured-buffer stride mismatch.");
                var gpu = new GpuOutput[samples.Length];
                using (var input = new ComputeBuffer(samples.Length, 592))
                using (var output = new ComputeBuffer(samples.Length, 208))
                {
                    int kernel = compute.FindKernel("ValidateFaceLighting"); input.SetData(samples);
                    compute.SetInt("_FaceLightingCount", samples.Length); compute.SetBuffer(kernel, "_FaceLightingInputs", input);
                    compute.SetBuffer(kernel, "_FaceLightingOutputs", output); compute.Dispatch(kernel, (samples.Length + 63) / 64, 1, 1); output.GetData(gpu);
                }
                var errors = new[] { NewError("Direct approximate signed angle"), NewError("Vertex light angle and validity"),
                    NewError("Nose albedo factor"), NewError("Nose albedo RGB"), NewError("Face seven palette weights"),
                    NewError("Palette lighting"), NewError("Extra nose contribution"), NewError("Albedo response"), NewError("Final color and auxiliary"),
                    NewError("Prepared light direction and falloff"), NewError("Prepared light color and validity"), NewError("Resolved shadow scalars"),
                    NewError("DXBC Front/Sss named-palette pairing sentinel") };
                for (int i = 0; i < samples.Length; i++) Compare(samples[i], gpu[i], i, errors);
                report.coverage.palettePairingSentinels = samples.Length;
                foreach (var error in errors) { error.passed = error.nonFinite == 0 && error.exactMismatches == 0 && error.maxAbsoluteError <= Tolerance; report.errors.Add(error); }
                Require(errors.All(e => e.passed), "Face lighting differs from the independent scalar instruction reference.");
                report.status = "passed-face-lighting-gpu-numeric-validation";
            }
            catch (Exception error) { report.status = "failed"; report.failure = error.ToString(); throw; }
            finally { Directory.CreateDirectory(Path.GetDirectoryName(OutputPath)); File.WriteAllText(OutputPath, JsonUtility.ToJson(report, true)); }
            Debug.Log("ZZZ_FACE_LIGHTING_GPU " + report.status + " samples=" + report.sampleCount);
        }

        static Input[] Samples(Coverage coverage)
        {
            var random = new System.Random(Seed); var samples = new List<Input>(Count);
            foreach (var pair in new[] { Vector2.zero, Vector2.right, Vector2.left, Vector2.up, Vector2.down, Vector2.one, -Vector2.one, new Vector2(1, -1), new Vector2(-1, 1) })
            {
                var a = RandomInput(random); a.anglePair.x = pair.x; a.anglePair.y = pair.y; samples.Add(a);
                if (pair == Vector2.zero) coverage.directZeroDomain++; if (pair.x == 0 || pair.y == 0) coverage.directAngleAxes++;
            }
            for (int singular = 0; singular < 4; singular++)
            {
                var a = RandomInput(random);
                if (singular == 0) { a.entity = a.middle; coverage.entityZeroDomain++; }
                if (singular == 1) { a.objectX = Vector4.zero; coverage.zeroObjectBasis++; }
                if (singular == 2) { a.objectY = Vector4.zero; coverage.zeroObjectBasis++; }
                if (singular == 3) { a.worldToObjectX = a.worldToObjectY = a.worldToObjectZ = Vector4.zero; coverage.zeroLocalBasis++; }
                samples.Add(a);
            }
            foreach (float g in new[] { Previous(.4f), .4f, Adjacent(.4f), Previous(.95f), .95f, Adjacent(.95f) })
            foreach (float stencil in new[] { Previous(.5f), .5f, Adjacent(.5f) })
            foreach (float entity in new[] { Previous(.5f), .5f, Adjacent(.5f) })
            foreach (float angle in new[] { -1f, 0f, 1f })
            {
                var a = RandomInput(random); a.map.y = g; a.shadow.z = stencil; a.shadow.x = entity; a.anglePair.w = angle;
                samples.Add(a); coverage.mapLightingBoundary++; coverage.stencilBoundary++; coverage.entityBoundary++; if (angle == 0) coverage.signedAngleZero++;
            }
            foreach (float alpha in new[] { 0f, Previous(.5f), .5f, Adjacent(.5f), 1f })
            {
                var a = RandomInput(random); a.diffuse.w = alpha; samples.Add(a); coverage.alphaBoundary++;
            }
            var equality = RandomInput(random); equality.view = new Vector4(0, 1, 0, 0); equality.head0 = Vector4.zero;
            equality.head1 = new Vector4(0, .5f, 0, 0); equality.material.y = equality.material.z = .5f; equality.diffuse.w = 0;
            samples.Add(equality); coverage.noseEquality++;
            var projected = RandomInput(random); projected.head1 = projected.head2 = Vector4.zero; samples.Add(projected); coverage.singularExtraNoseProjection++;
            var actorSentinel = RandomInput(random); actorSentinel.map = new Vector4(.5f, .7f, 1f, .5f);
            actorSentinel.anglePair.w = .55f; actorSentinel.material.x = .05f; actorSentinel.actor = new Vector4(.25f, .4f, .8f, .5f);
            actorSentinel.shadow = new Vector4(0f, 1f, 0f, .5f); actorSentinel.shadowOther.x = .5f;
            samples.Add(actorSentinel); coverage.actorMixByte28Sentinel++;
            while (samples.Count < Count) samples.Add(RandomInput(random));
            foreach (var a in samples)
            {
                if (a.control.y > .5f) coverage.skinCases++; else coverage.nonSkinCases++;
                if (Mathf.Abs(XYZ(a.light).sqrMagnitude - 1f) > .001f) coverage.nonUnitLightDirections++;
            }
            Require(samples.Count == Count && coverage.skinCases > 0 && coverage.nonSkinCases > 0 && coverage.signedAngleZero > 0, "Face coverage incomplete.");
            return samples.ToArray();
        }
        static Input RandomInput(System.Random random)
        {
            Vector4 normal = Unit(random), view = Unit(random), light = Unit(random) * Next(random, .2f, 1f);
            return new Input
            {
                entity = new Vector4(Next(random, -2, 2), Next(random, -2, 2), Next(random, -2, 2), Next(random, .2f, 3f)), middle = V(random, -1, 1), objectX = new Vector4(1.1f, .1f, .05f, 0), objectY = new Vector4(.05f, .95f, .2f, 0),
                worldToObjectX = new Vector4(.95f, .04f, -.06f, 0), worldToObjectY = new Vector4(-.05f, 1.05f, .1f, 0), worldToObjectZ = new Vector4(.08f, -.07f, .98f, 0),
                anglePair = new Vector4(Next(random, -1, 1), Next(random, -1, 1), Next(random, .25f, .95f), Next(random, -1, 1)),
                diffuse = V(random, .1f, 1.2f), outline0 = V(random, .2f, .9f), outline1 = V(random, .2f, .9f), outline2 = V(random, .2f, .9f),
                view = view, head0 = new Vector4(1, 0, 0, 0), head1 = new Vector4(0, 1, 0, 0), head2 = new Vector4(0, 0, 1, 0),
                material = new Vector4(Next(random, .02f, .25f), Next(random, .5f, 1.1f), Next(random, .3f, .8f), Next(random, 0, 1)),
                map = new Vector4(Next(random, 0, 1), Next(random, 0, 1), Next(random, 0, 1), Next(random, 0, 1)),
                normal = normal, interpolatedNormal = normal * Next(random, .7f, 1.1f), light = light,
                actor = V(random, 0, 1), shadow = V(random, 0, 1), shadowOther = new Vector4(Next(random, 0, 1), Next(random, 0, 1), Next(random, 0, 8), Next(random, 0, 1)),
                lightColor = new Vector4(Next(random, .1f, 2), Next(random, .1f, 2), Next(random, .1f, 2), Next(random, 0, 1)),
                palette0 = V(random, .1f, 1.1f), palette1 = V(random, .1f, 1.1f), palette2 = V(random, .1f, 1.1f),
                palette3 = V(random, .1f, 1.1f), palette4 = V(random, .1f, 1.1f), palette5 = V(random, .1f, 1.1f),
                ambient = V(random, 0, .3f), additional = V(random, 0, .3f), indirect = V(random, 0, .3f),
                finalParameters = new Vector4(.3f, 2f, Next(random, .2f, 1.2f), Next(random, .3f, 1.3f)),
                overrideColor = V(random, 0, 1), control = new Vector4(Next(random, 0, 1), random.Next(2), random.Next(2) == 0 ? 0f : .1f, 0)
            };
        }

        static void Compare(Input a, GpuOutput b, int index, Error[] errors)
        {
            var direct = Angle(a.anglePair.x, a.anglePair.y); var vertex = VertexAngle(a);
            Add(errors[0], b.angles.x, direct.x, index); Add(errors[0], b.angles.y, direct.y, index, true);
            Add(errors[1], b.angles.z, vertex.x, index); Add(errors[1], b.angles.w, vertex.y, index, true);
            Vector3 factor; var albedo = Nose(a, out factor); var weights = Weights(a);
            var palette = Palette(a, weights); bool extraValid; var extra = Extra(a, palette, out extraValid); var response = Response(a, albedo, factor); var final = Compose(a, extra, response);
            Add3(errors[2], b.noseFactor, factor, index); Add3(errors[3], b.noseAlbedo, albedo, index);
            for (int i = 0; i < 7; i++) Add(errors[4], i < 4 ? b.weights0[i] : b.weights1[i - 4], weights[i], index);
            Add3(errors[5], b.palette, palette, index); Add3(errors[6], b.extraNose, extra, index);
            Add(errors[6], b.extraNose.w, extraValid ? 1f : 0f, index, true); Add3(errors[7], b.albedo, response, index);
            for (int i = 0; i < 4; i++) Add(errors[8], b.finalColor[i], final[i], index);
            Vector4 direction; var color = Prepare(a, out direction);
            for (int i = 0; i < 4; i++) { Add(errors[9], b.preparedDirection[i], direction[i], index); Add(errors[10], b.preparedColor[i], color[i], index, i == 3); }
            var shadow = Shadow(a); Add(errors[11], b.resolvedShadow.x, shadow.x, index); Add(errors[11], b.resolvedShadow.y, shadow.y, index);
            var pairing = (index & 1) == 0 ? new Vector4(0, 0, 1, 1) : new Vector4(1, 0, 0, 1);
            for (int c = 0; c < 4; c++) Add(errors[12], b.palettePairing[c], pairing[c], index, true);
        }
        static Vector2 Angle(float z, float y)
        {
            float maximum = Mathf.Max(Mathf.Abs(z), Mathf.Abs(y)); if (!(maximum > 0)) return Vector2.zero;
            float ratio = Mathf.Min(Mathf.Abs(z), Mathf.Abs(y)) / maximum, square = ratio * ratio;
            float p = square * .0208350997f - .0851330012f; p = square * p + .180141002f; p = square * p - .330299497f; p = square * p + .999866009f;
            float angle = ratio * p; if (Mathf.Abs(y) < Mathf.Abs(z)) angle += angle * -2f + 1.57079637f;
            if (y < -y) angle += BitConverter.Int32BitsToSingle(unchecked((int)0xc0490fdbu));
            if (Mathf.Max(-z, y) >= -Mathf.Max(-z, y) && Mathf.Min(-z, y) < -Mathf.Min(-z, y)) angle = -angle;
            return new Vector2(angle * .318309873f, 1);
        }
        static Vector2 VertexAngle(Input a)
        {
            Vector3 d = XYZ(a.entity - a.middle), x = XYZ(a.objectX), y = XYZ(a.objectY);
            float length = Dot(d, d); if (!(length > 0) || !(Dot(x, x) > 0) || !(Dot(y, y) > 0)) return Vector2.zero;
            d *= 1f / Mathf.Sqrt(length); var side = -x * (1f / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, Dot(x, x))));
            float upScale = 1f / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, Dot(y, y)));
            float adjustment = .5f * Mathf.Abs(Dot(side, d)); d.x = adjustment * y.x * upScale + d.x; d.z = adjustment * y.z * upScale + d.z;
            length = Dot(d, d); if (!(length > 0)) return Vector2.zero; float scale = 1f / Mathf.Sqrt(length); d.x *= scale; d.z *= scale; d.y = .00001f;
            d *= 1f / Mathf.Sqrt(Dot(d, d)); var local = XYZ(a.worldToObjectY) * d.y;
            local = XYZ(a.worldToObjectX) * d.x + local; local = XYZ(a.worldToObjectZ) * d.z + local;
            length = Dot(local, local); if (!(length > 0)) return Vector2.zero; local *= 1f / Mathf.Sqrt(length);
            return Angle(local.z, local.y);
        }
        internal static Vector3 Nose(Input a, out Vector3 factor)
        {
            var rgb = XYZ(a.diffuse); float region = (float)Math.Truncate(a.anglePair.z);
            var outline = XYZ(region < .6f ? a.outline2 : region < .8f ? a.outline1 : a.outline0);
            float px, py, pz, pw;
            if (rgb.y >= rgb.z) { px = rgb.y; py = rgb.z; pz = 0; pw = .666666687f - 1f; } else { px = rgb.z; py = rgb.y; pz = -1; pw = .666666687f; }
            float qx, qy = py, qz, qw; if (rgb.x >= px) { qx = rgb.x; qz = pz; qw = px; } else { qx = px; qz = pw; qw = rgb.x; }
            float chroma = qx - Mathf.Min(qw, qy), hue = qz + (qw - qy) / (chroma * 6f + .0001f), saturation = chroma / (.0001f + qx);
            float value = ((1f + qx - saturation) * -.2f + .8f) * qx;
            var shaded = Vector3.zero; float[] offsets = { 1f, .666666687f, .333333343f };
            for (int i = 0; i < 3; i++)
            {
                float phase = Mathf.Repeat(Mathf.Abs(hue) + offsets[i], 1f); float wave = Mathf.Clamp01(Mathf.Abs(phase * 6f - 3f) - 1f);
                shaded[i] = value * (saturation * (wave - 1f) + 1f) * outline[i];
                shaded[i] = a.diffuse.w * (1f - shaded[i]) + shaded[i];
            }
            float h = Dot(XYZ(a.head0), XYZ(a.view)), v = Dot(XYZ(a.head1), XYZ(a.view));
            float threshold = Mathf.Clamp01((.850000024f + h) * 1.33333337f);
            threshold = threshold * (a.material.y - a.material.z) + a.material.z;
            float selected = Mathf.Clamp01((v - threshold) * 50f) - a.diffuse.w >= 0 ? 1 : 0;
            factor = selected * (shaded - Vector3.one) + Vector3.one; return Mul(factor, rgb);
        }
        internal static float[] Weights(Input a)
        {
            float s = Mathf.Clamp01(2.5f * (a.map.y - .5f)); s = s * (.0250000004f - a.material.x) + a.material.x;
            s *= a.map.y <= .949999988f ? 1 : 0; s *= a.map.y >= .400000006f ? 1 : 0; s = Mathf.Max(.00001f, s);
            float threshold = a.shadow.z > .5f ? 0 : a.map.x, angle = a.shadow.z > .5f ? 1 : Mathf.Abs(a.anglePair.w);
            threshold = (threshold * 1.20000005f - .600000024f) / (s * 4f + 1f);
            float e0 = .600000024f + threshold, e1 = e0 - s, e2 = -s * 2f + e0;
            float b0 = Mathf.Clamp01((angle - e0) * -1f / s), b1 = Mathf.Clamp01((angle - e1) / s), b2 = Mathf.Clamp01((angle - e1) * -1f / s), b3 = Mathf.Clamp01((angle - e2) / s);
            float[] face = { Mathf.Min(b0, b3), Mathf.Min(Mathf.Clamp01(8f * (angle - (e2 - .125f))), b2), Mathf.Clamp01(-8f * (angle - e2)) };
            float shadow = a.shadow.x * (a.shadow.w - a.shadowOther.x) + a.shadowOther.x;
            float unlit = Mathf.Clamp01(shadow * -2f + 1f) * a.actor.y, faceShadow = unlit * a.actor.z;
            float outside = -b1 * faceShadow + b1, actorMix = -unlit * a.actor.z + a.actor.z;
            if (a.shadow.x > .5f) actorMix = a.shadow.y * (actorMix - 1f) + 1f;
            float[] weighted = face.Select(x => x * actorMix).ToArray(), remaining = new float[3];
            for (int i = 0; i < 3; i++) remaining[i] = -weighted[i] * a.actor.x + face[i];
            float sum = remaining[0] + remaining[1]; sum += remaining[2]; sum = b1 * faceShadow + sum;
            float outsideReceiver = -outside * a.actor.w + outside;
            float ndotl = Dot(XYZ(a.normal), XYZ(a.light)), adjust = Mathf.Min(1, 3f * a.light.y);
            adjust = -adjust * .5f + a.normal.y; adjust = Mathf.Clamp01(1.5f + adjust);
            float q = (1f + ndotl) * adjust - 1f;
            float[] g = Ramp(q, a.material.x);
            float sx = Mathf.Clamp01(shadow * 2f), sy = Mathf.Clamp01(shadow * 2f - 1f), sz = Mathf.Clamp01(-2f * shadow + 1f), sw = Mathf.Clamp01(-2f * shadow + 2f); sx = Mathf.Min(sx, sw);
            if (a.shadow.x > .5f)
            {
                float contribution = a.shadow.y * a.actor.y, first = sx * contribution;
                float second = sy + sz * (1f - contribution) + sx * (1f - contribution);
                float firstRemainder = -first * a.actor.x + first, secondRemainder = -second * a.actor.x + second;
                sx = first * a.actor.x; sy = second * a.actor.x; sz = sz * contribution + firstRemainder + secondRemainder;
            }
            else { sx *= a.actor.y; sz *= a.actor.y; }
            float rem = 1f - g[0]; rem -= g[1]; rem -= g[2]; float shadowWeight = sz * rem + g[2];
            float front = (g[5] + g[6]) * sx + g[4] * (sx + sy), sss = g[5] * sy, white = g[6] * sy;
            float shadowFade = a.actor.w * g[0], shadowBase = -g[0] * a.actor.w + g[0] + g[1], blend = a.map.z;
            return new[] { (1f - blend) * g[3] * (sx + sy), blend * (sum - shadowWeight) + shadowWeight,
                blend * (outsideReceiver - shadowBase) + shadowBase, blend * (outside * a.actor.w - shadowFade) + shadowFade,
                blend * (weighted[0] * a.actor.x - front) + front, blend * (weighted[1] * a.actor.x - sss) + sss, blend * (weighted[2] * a.actor.x - white) + white };
        }
        static float[] Ramp(float q, float input)
        {
            float s = Mathf.Max(.00001f, input), inv = 1f / s;
            float ax = 3f * q; ax += 3f; float ay = q * 3f - 1.5f * s; ay += 1f; float az = q * 3f - 4.5f * s; az -= 1f;
            float d = -s * 3f + 2f; ax /= d; ay /= d; az /= d;
            float bx = (q + .333299994f) * inv + .5f, by = (q - .333299994f) * inv + .5f, bz = (q - .333299994f) * inv - .5f;
            return new[] { Mathf.Clamp01(1f - ax), Mathf.Clamp01(Mathf.Min(1f - bx, ax)), Mathf.Clamp01(Mathf.Min(bx, 1f - ay)),
                Mathf.Clamp01(Mathf.Min(1f - by, ay)), Mathf.Clamp01(Mathf.Min(1f - bz, by)), Mathf.Clamp01(Mathf.Min(bz, 1f - az)), Mathf.Clamp01(az) };
        }
        static Vector3 Fade(Vector3 color, Input a)
        {
            float distance = Mathf.Min(1, .437249988f * a.shadowOther.z);
            float normalized = (distance * a.lightColor.w - distance + 1f) * a.shadowOther.w;
            float original = a.shadowOther.w * (-distance * a.lightColor.w + distance - 1f) + 1f;
            color += Vector3.one * .0000610351562f; float mean = color.x + color.y; mean += color.z; mean *= .333330005f;
            return new Vector3(Mathf.Clamp01(color.x / mean), Mathf.Clamp01(color.y / mean), Mathf.Clamp01(color.z / mean)) * normalized + color * original;
        }
        internal static Vector3 Palette(Input a, float[] w)
        {
            Vector3 shallow = Fade(XYZ(a.outline0), a), shadow = Fade(XYZ(a.outline1), a), color = XYZ(a.lightColor);
            float maximum = Mathf.Max(color.x, Mathf.Max(color.y, color.z)), reciprocal = maximum == 0 ? 0 : 1f / Mathf.Max(.01f, maximum);
            float falloff = a.actor.y * (1f - a.shadowOther.y) + a.shadowOther.y; var light = color * falloff; var limited = light * (maximum > 1f ? reciprocal : 1f);
            var dark = Mul(shadow, XYZ(a.palette2)) * w[2]; dark += Mul(shadow, XYZ(a.palette3)) * w[3]; dark += Mul(shallow, XYZ(a.palette1)) * w[1]; dark += Mul(shallow, XYZ(a.palette0)) * w[0];
            var bright = XYZ(a.palette4) * w[5]; bright = XYZ(a.palette5) * w[4] + bright; bright += Vector3.one * w[6];
            return a.material.w * (Mul(limited, dark) + Mul(light, bright) - color) + color;
        }
        internal static Vector3 Extra(Input a, Vector3 lighting, out bool valid)
        {
            float x = Dot(XYZ(a.head1), XYZ(a.light)), y = Dot(XYZ(a.head2), XYZ(a.light)), length = x * x + y * y;
            valid = length > 0; if (!valid) return lighting;
            float inverse = 1f / Mathf.Sqrt(length); x *= inverse; y *= inverse;
            float strength = x > 0 ? Mathf.Min(Mathf.Clamp01((y + .8f) * 3.33333325f), Mathf.Clamp01((y - .8f) * -5.00000048f)) : 0;
            float brightness = Mathf.Clamp01(a.shadowOther.x * Mathf.Max(lighting.x, Mathf.Max(lighting.y, lighting.z)) * .399999976f + .600000024f);
            float view = Mathf.Clamp01(-.909090877f * (Mathf.Abs(Dot(XYZ(a.head2), XYZ(a.view))) - 1.20000005f));
            return lighting + strength * view * (XYZ(a.outline0) * a.map.w * brightness);
        }
        internal static Vector3 Response(Input a, Vector3 albedo, Vector3 factor)
        {
            float exponent = Dot(albedo, new Vector3(.289999992f, .600000024f, .109999999f)) * .287499994f + 1.4375f;
            float ndotl = Dot(XYZ(a.normal), XYZ(a.light)), original = Dot(XYZ(a.light), XYZ(a.interpolatedNormal));
            float blend = Mathf.Clamp01(-3f * (original - ndotl) + 1f); float twice = blend + blend; blend = Mathf.Min(1f, twice * Mathf.Sqrt(blend));
            float half = ndotl * .5f + .5f, clamped = Mathf.Clamp01(ndotl); blend = (half * blend - clamped) * .5f + clamped;
            float maximum = Mathf.Max(albedo.x, Mathf.Max(albedo.y, albedo.z)); var bounded = maximum > 1f ? albedo / maximum : albedo;
            exponent = blend * (1f - exponent) + exponent; var powered = Vector3.zero;
            for (int i = 0; i < 3; i++) powered[i] = Mathf.Pow(2f, Mathf.Log(bounded[i], 2f) * exponent);
            var average = (-Mul(XYZ(a.diffuse), factor) + powered) * .5f + albedo;
            return a.control.y > .5f ? albedo : Mathf.Clamp01(original) * (powered - average) + average;
        }
        internal static Vector4 Compose(Input a, Vector3 lighting, Vector3 albedo)
        {
            var diffuse = .959999979f * albedo; float lum = Dot(XYZ(a.ambient) + lighting + XYZ(a.additional), new Vector3(.212672904f, .715152204f, .0721750036f));
            float range = a.finalParameters.y - a.finalParameters.x, reciprocal = 1f / range;
            float mapped = -range * (1f / (lum * reciprocal + (-a.finalParameters.x * reciprocal + 1f))) + a.finalParameters.y;
            if (lum < a.finalParameters.x) mapped = lum; float scale = mapped / (.0001f + lum);
            var result = Mul(diffuse, lighting * scale) + Mul(XYZ(a.additional) * scale, diffuse); result = Mul(XYZ(a.indirect), albedo * scale) + result;
            float gray = Dot(result, new Vector3(.298999995f, .587000012f, .114f)); result = a.finalParameters.z * (result - Vector3.one * gray) + Vector3.one * gray;
            for (int i = 0; i < 3; i++) result[i] = Mathf.Max(0f, a.finalParameters.w * (result[i] - .5f) + .5f);
            float amount = a.control.x * a.overrideColor.w; result = amount * (XYZ(a.overrideColor) - result) + result;
            float auxiliary = a.finalParameters.w * Mathf.Max(0f, a.finalParameters.w * -.5f + .5f); auxiliary = Mathf.Max(0, auxiliary * (1f - amount));
            return new Vector4(result.x, result.y, result.z, Mathf.Min(1f, .200000003f * Mathf.Sqrt(auxiliary)));
        }
        internal static Vector4 Prepare(Input a, out Vector4 directionAndFalloff)
        {
            Vector3 delta = XYZ(a.entity - a.middle); float distance = Dot(delta, delta), radius = a.entity.w * a.entity.w;
            directionAndFalloff = Vector4.zero; if (!(distance > 0) || !(radius > 0)) return Vector4.zero;
            float inverse = 1f / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, distance));
            float weight = Mathf.Max(0f, 1f - distance / radius);
            var color = weight * (XYZ(a.lightColor) - XYZ(a.palette0)) + XYZ(a.palette0);
            float falloff = weight * (weight - 1f) + 1f;
            var direction = a.material.w * (delta * inverse - XYZ(a.view)) + XYZ(a.view);
            color = a.material.w * (color - Vector3.one * .800000012f) + Vector3.one * .800000012f;
            if (a.control.z != 0f)
            {
                float coordinate = Mathf.Clamp01(Dot(XYZ(a.head0), XYZ(a.middle)) - a.control.z);
                var product = Mul(XYZ(a.palette5), color); var screen = -Mul(color, XYZ(a.palette5)) + XYZ(a.palette5) + color;
                var target = a.palette5.w * screen + product; color = coordinate * (target - color) + color;
            }
            directionAndFalloff = new Vector4(direction.x, direction.y, direction.z, falloff);
            return new Vector4(color.x, color.y, color.z, 1);
        }
        internal static Vector2 Shadow(Input a)
        {
            float main = (a.shadow.x * (1f - a.actor.x) + a.actor.x) * a.shadow.w;
            float weight = Mathf.Clamp01(a.actor.y * 2f - 1f), avatar = a.shadow.y * weight;
            float perObject = Mathf.Min(1f, weight * (a.shadowOther.x - 1f) + 1f); if (!(a.shadow.z > .5f)) perObject = 1;
            float combined = perObject * main, first = combined * a.actor.z + (1f - a.actor.z);
            float second = combined * (a.actor.z * avatar) + (-avatar * a.actor.z + 1f), packed = Mathf.Clamp01(2.5f * a.lightColor.w);
            return new Vector2(first, (1f - packed) * second + packed);
        }
        static NativeMap Verify(Report report, string stem, int blob, string hash)
        {
            string path = NativeRoot + stem + ".parameters.json"; var map = JsonUtility.FromJson<NativeMap>(File.ReadAllText(path));
            Require(map.BlobIndex == blob && map.dxbcSha256 == hash && Hash(NativeRoot + stem + ".dxbc") == hash, "Pinned Face program differs: " + stem);
            report.sources.Add(new Source { program = stem, dxbcSha256 = hash, parameterMapSha256 = Hash(path) }); return map;
        }
        static Error NewError(string name) => new Error { name = name };
        static void Add3(Error error, Vector4 actual, Vector3 expected, int i) { for (int c = 0; c < 3; c++) Add(error, actual[c], expected[c], i); }
        static void Add(Error error, float actual, float expected, int i, bool exact = false)
        {
            error.scalarCount++; if (float.IsNaN(actual) || float.IsInfinity(actual) || float.IsNaN(expected) || float.IsInfinity(expected)) { error.nonFinite++; return; }
            if (exact && actual != expected) error.exactMismatches++; float distance = Mathf.Abs(actual - expected);
            if (distance > error.maxAbsoluteError) { error.maxAbsoluteError = distance; error.maxErrorSample = i; }
        }
        static Vector3 XYZ(Vector4 value) => new Vector3(value.x, value.y, value.z);
        static Vector3 Mul(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        static Vector4 V(System.Random random, float min, float max) => new Vector4(Next(random, min, max), Next(random, min, max), Next(random, min, max), Next(random, min, max));
        static Vector4 Unit(System.Random random) { var v = XYZ(V(random, -1f, 1f)); if (v.sqrMagnitude < .01f) v.z += 1f; v.Normalize(); return new Vector4(v.x, v.y, v.z, 0); }
        static float Next(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
        static float Previous(float value) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) - 1);
        static float Adjacent(float value) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) + 1);
        static void Require(bool value, string message) { if (!value) throw new InvalidDataException(message); }
        static string Hash(string path) { using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
    }
}
#endif
