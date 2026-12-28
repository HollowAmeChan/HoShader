using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    // Names are the script contract. Component offsets remain private to the effect.
    internal sealed class HoPostField
    {
        internal enum Kind { Number, Degrees, Step, LinearRgb, Pair, Position, Coefficients, Srgb }
        internal delegate ref float Scalar(HoPostLayer layer);
        internal delegate ref Vector4 Vector(HoPostLayer layer);

        internal readonly string name;
        internal readonly float min, max;
        internal readonly Kind kind;
        internal int Size => kind is Kind.LinearRgb or Kind.Srgb or Kind.Position or Kind.Coefficients ? 3 : kind == Kind.Pair ? 2 : 1;
        readonly Scalar scalar;
        readonly Vector vector;
        readonly int offset;
        readonly Func<HoPostLayer, Vector4> read;
        readonly Action<HoPostLayer, Vector4> write;

        // A channel with an external baseline only needs validation and interpolation metadata.
        internal HoPostField(string name, float min, float max, Kind kind)
        {
            this.name = name;
            this.min = min;
            this.max = max;
            this.kind = kind;
        }

        internal HoPostField(string name, float min, float max, Kind kind,
            Func<HoPostLayer, Vector4> read, Action<HoPostLayer, Vector4> write) : this(name, min, max, kind)
        {
            this.read = read;
            this.write = write;
        }

        internal HoPostField(string name, float min, float max, Scalar slot, Kind kind = Kind.Number)
            : this(name, min, max, kind) => scalar = slot;

        internal HoPostField(string name, float min, float max, Vector slot, Kind kind, int offset = 0)
            : this(name, min, max, kind)
        {
            vector = slot;
            this.offset = offset;
        }

        internal Vector4 Read(HoPostLayer layer)
        {
            if (scalar != null) return new Vector4(scalar(layer), 0, 0, 0);
            if (read != null) return read(layer);
            Vector4 result = default;
            for (int i = 0; i < Size; i++) result[i] = vector(layer)[i + offset];
            return result;
        }

        internal void Write(HoPostLayer layer, Vector4 value)
        {
            if (scalar != null) scalar(layer) = value.x;
            else if (write != null) write(layer, value);
            else
                for (int i = 0; i < Size; i++) vector(layer)[i + offset] = value[i];
        }

        internal Vector4 Validate(float[] data, string path, bool relative = false)
        {
            if (data == null || data.Length != Size)
                throw new FormatException($"{path} expects {Size} number(s) for {name}.");
            Vector4 value = default;
            for (int i = 0; i < data.Length; i++)
            {
                float x = data[i];
                if (!float.IsFinite(x))
                    throw new FormatException($"{path}[{i}] must be finite.");
                if (!relative && (x < min || x > max || kind == Kind.Step && x != Mathf.Round(x)))
                    throw new FormatException($"{path}[{i}] outside {name} range [{min}, {max}] ({kind}).");
                value[i] = x;
            }
            return value;
        }
    }

    internal static partial class HoPostFields
    {
        static readonly HoPostField Intensity = new("intensity", 0, 1, l => ref l.intensity);
        // _LayerColor is a float4 uniform. The shader receives these working-space
        // values verbatim, including HDR values above 1. Preserve the authored alpha.
        static readonly HoPostField Tint = new("tintLinear", 0, 64, HoPostField.Kind.LinearRgb,
            l => new Vector4(l.color.r, l.color.g, l.color.b, 0),
            (l, v) => l.color = new Color(v.x, v.y, v.z, l.color.a));
        static readonly HoPostField TintAlpha = new("tintAlpha", 0, 1, l => ref l.color.a);
        static readonly Dictionary<HoPostEffect, HoPostField[]> Fields = new()
        {
            [HoPostEffect.PostLighting] = new HoPostField[]
            {
                new("brightness", 0, 8, l => ref l.parameters0.y),
                new("opacity", 0, 1, l => ref l.parameters0.w),
                new("angle", -180, 180, l => ref l.parameters1.x, HoPostField.Kind.Degrees),
                new("gradientWidth", .02f, 2, l => ref l.parameters1.y),
                new("gradientOffset", -1, 1, l => ref l.parameters1.z),
                new("normalInfluence", 0, 1, l => ref l.parameters1.w),
                new("center", 0, 1, l => ref l.parameters2, HoPostField.Kind.Pair),
                new("radius", .01f, 1.5f, l => ref l.parameters2.z),
                new("softness", 0, 1, l => ref l.parameters2.w),
                new("litColor", 0, 16, l => ref l.parameters3, HoPostField.Kind.LinearRgb),
                new("unlitColor", 0, 16, l => ref l.parameters4, HoPostField.Kind.LinearRgb),
                new("shadowAmount", 0, 1, l => ref l.parameters5.y),
                new("invertMatcap", 0, 1, l => ref l.parameters5.z, HoPostField.Kind.Step),
                new("matcapFocus", 0, 4, l => ref l.parameters5.w)
            },
            [HoPostEffect.StageGrade] = new HoPostField[]
            {
                new("exposureEV", -10, 10, l => ref l.parameters0.x),
                new("contrast", 0, 3, l => ref l.parameters0.y),
                new("saturation", 0, 3, l => ref l.parameters0.z),
                new("edgeEV", -4, 4, l => ref l.parameters0.w),
                new("filter", 0, 16, l => ref l.parameters12, HoPostField.Kind.LinearRgb),
                new("shadows", 0, 16, l => ref l.parameters1, HoPostField.Kind.LinearRgb),
                new("midtones", 0, 16, l => ref l.parameters2, HoPostField.Kind.LinearRgb),
                new("highlights", 0, 16, l => ref l.parameters3, HoPostField.Kind.LinearRgb),
                new("shadowRange", 0, 16, l => ref l.parameters11, HoPostField.Kind.Pair),
                new("highlightRange", 0, 16, l => ref l.parameters11, HoPostField.Kind.Pair, 2),
                new("peakProtection", 0, 1, l => ref l.parameters10.z),
                new("lightACenter", -2, 3, l => ref l.parameters4, HoPostField.Kind.Pair),
                new("lightARadius", .001f, 4, l => ref l.parameters4, HoPostField.Kind.Pair, 2),
                new("lightAAngle", -360, 360, l => ref l.parameters10.x, HoPostField.Kind.Degrees),
                new("lightAFalloff", .01f, 16, l => ref l.parameters1.w),
                new("lightAInner", 0, 16, l => ref l.parameters6, HoPostField.Kind.LinearRgb),
                new("lightAOuter", 0, 16, l => ref l.parameters7, HoPostField.Kind.LinearRgb),
                new("lightAInnerGain", 0, 8, l => ref l.parameters6.w),
                new("lightAOuterGain", 0, 8, l => ref l.parameters7.w),
                new("lightBCenter", -2, 3, l => ref l.parameters5, HoPostField.Kind.Pair),
                new("lightBRadius", .001f, 4, l => ref l.parameters5, HoPostField.Kind.Pair, 2),
                new("lightBAngle", -360, 360, l => ref l.parameters10.y, HoPostField.Kind.Degrees),
                new("lightBFalloff", .01f, 16, l => ref l.parameters2.w),
                new("lightBInner", 0, 16, l => ref l.parameters8, HoPostField.Kind.LinearRgb),
                new("lightBOuter", 0, 16, l => ref l.parameters9, HoPostField.Kind.LinearRgb),
                new("lightBInnerGain", 0, 8, l => ref l.parameters8.w),
                new("lightBOuterGain", 0, 8, l => ref l.parameters9.w)
            },
            [HoPostEffect.ChangeFrameRate] = new HoPostField[]
            {
                new("fps", 1, 60, l => ref l.parameters0.x, HoPostField.Kind.Step)
            },
            [HoPostEffect.ColorGradingCustom] = new HoPostField[]
            {
                new("lift", 0, 1, l => ref l.parameters0, HoPostField.Kind.LinearRgb),
                new("liftLevel", -1, 1, l => ref l.parameters0.w),
                new("gamma", 0, 1, l => ref l.parameters1, HoPostField.Kind.LinearRgb),
                new("gammaLevel", -1, 1, l => ref l.parameters1.w),
                new("gain", 0, 1, l => ref l.parameters2, HoPostField.Kind.LinearRgb),
                new("gainLevel", -1, 1, l => ref l.parameters2.w),
                new("shadows", 0, 1, l => ref l.parameters3, HoPostField.Kind.LinearRgb),
                new("shadowsLevel", -1, 1, l => ref l.parameters3.w),
                new("midtones", 0, 1, l => ref l.parameters4, HoPostField.Kind.LinearRgb),
                new("midtonesLevel", -1, 1, l => ref l.parameters4.w),
                new("highlights", 0, 1, l => ref l.parameters5, HoPostField.Kind.LinearRgb),
                new("highlightsLevel", -1, 1, l => ref l.parameters5.w),
                new("shadowLimit", 0, 1, l => ref l.parameters6.x),
                new("highlightLimit", 0, 1, l => ref l.parameters6.y)
            },
            [HoPostEffect.Glow] = new HoPostField[]
            {
                Tint,
                new("threshold", 0, 16, l => ref l.parameters0.x),
                new("softKnee", 0, 1, l => ref l.parameters0.y),
                new("radius", 0, 12, l => ref l.parameters0.z),
                new("diffusionEV", -3, 2, l => ref l.parameters2.z),
                new("starLengthPx", 0, 128, l => ref l.parameters3.y),
                new("starAttenuation", 0, 12, l => ref l.parameters3.z),
                new("starDispersion", 0, 1, l => ref l.parameters3.w),
                new("gain", 0, 12, l => ref l.parameters1.x),
                new("saturation", -1, 1, l => ref l.parameters1.y),
                new("opacity", 0, 1, l => ref l.parameters1.w),
                new("starCount", 1, 6, l => ref l.parameters2.x, HoPostField.Kind.Step),
                new("starAngle", 0, 360, l => ref l.parameters2.y, HoPostField.Kind.Degrees)
            },
            [HoPostEffect.VignetteCustom] = new HoPostField[]
            {
                new("center", 0, 1, HoPostField.Kind.Pair,
                    l => l.parameters1.w < .5f && Mathf.Abs(l.parameters0.x) + Mathf.Abs(l.parameters0.y) < .0001f
                        ? new Vector4(.5f, .5f, 0, 0) : new Vector4(l.parameters0.x, l.parameters0.y, 0, 0),
                    (l, v) => { l.parameters0.x = v.x; l.parameters0.y = v.y; l.parameters1.w = 1; }),
                new("stretch", 0, 1, l => ref l.parameters1.z, HoPostField.Kind.Step),
                new("dispersionEnabled", 0, 1, l => ref l.parameters1.x, HoPostField.Kind.Step),
                new("radius", 0.001f, 2, l => ref l.parameters0.z),
                new("softness", 0.001f, 1, l => ref l.parameters0.w),
                new("dispersion", 0, 1, l => ref l.parameters1.y)
            },
            [HoPostEffect.MotionBlur] = new HoPostField[]
            {
                // Exposure duration, not an orientation. A 0 -> 360 ramp must not wrap.
                new("shutterAngle", 0, 360, l => ref l.parameters0.x),
                new("sampleCount", 2, 32, l => ref l.parameters0.y, HoPostField.Kind.Step),
                new("maxLengthPx", 0, 64, l => ref l.parameters0.z),
                new("faceProtection", 0, 1, l => ref l.parameters0.w),
                new("minMotionPx", 0, 4, l => ref l.parameters1.x),
                new("depthTolerance", .001f, .2f, l => ref l.parameters1.y)
            },
            [HoPostEffect.DepthOfField] = new HoPostField[]
            {
                Tint,
                new("gaussianStart", 0, 100000, l => ref l.parameters1.x),
                new("gaussianEnd", .001f, 100000, l => ref l.parameters1.y),
                new("focusDistance", .001f, 100000, l => ref l.parameters0.y),
                new("focusOffset", -1000, 1000, l => ref l.depthOfFieldFocusOffset),
                new("focalLength", 1, 180, l => ref l.parameters0.z),
                new("aperture", 1, 24, l => ref l.parameters0.w),
                new("maxRadius", 0, 48, l => ref l.parameters1.z),
                new("cocGain", .01f, 12, l => ref l.parameters3.x),
                new("foregroundBoost", .1f, 2, l => ref l.parameters3.y),
                new("backgroundBoost", .1f, 2, l => ref l.parameters3.z),
                new("bladeCount", 3, 9, l => ref l.parameters2.x, HoPostField.Kind.Step),
                new("bladeCurvature", 0, 1, l => ref l.parameters2.y),
                new("bokehThreshold", 0, 8, l => ref l.parameters4.y),
                new("bokehKnee", 0, 4, l => ref l.parameters4.z),
                new("bokehGain", 0, 8, l => ref l.parameters4.w),
                new("bokehExposure", 0, 4, l => ref l.parameters5.x),
                new("bokehHardness", 0, 1, l => ref l.parameters5.y),
                new("bokehDispersion", 0, 1, l => ref l.parameters5.z),
                new("bladeAngle", -180, 180, l => ref l.parameters2.z, HoPostField.Kind.Degrees),
                new("blurCurve", .25f, 4, l => ref l.parameters3.w),
                new("nearClear", 0, 100000, l => ref l.parameters6.y),
                new("farClear", 0, 100000, l => ref l.parameters6.z),
                new("nearFalloff", 0, 100000, l => ref l.parameters7.x),
                new("farFalloff", 0, 100000, l => ref l.parameters7.y),
                new("nearLimit", 0, 1, l => ref l.parameters7.z),
                new("farLimit", 0, 1, l => ref l.parameters7.w),
                new("foregroundSpreadPx", 0, 4, l => ref l.parameters6.w)
            },
            [HoPostEffect.RegionOutline] = new HoPostField[]
            {
                Tint,
                new("mainWidthPx", 0, 16, l => ref l.parameters0.x),
                new("mainOffsetPx", -8, 8, l => ref l.parameters0.y),
                new("secondaryWidthPx", 0, 16, l => ref l.parameters0.z),
                new("secondaryOffsetPx", -8, 8, l => ref l.parameters0.w),
                new("secondaryColor", 0, 64, l => ref l.parameters1, HoPostField.Kind.LinearRgb),
                new("secondaryOpacity", 0, 1, l => ref l.parameters1.w)
            },
            [HoPostEffect.SphereFog] = new HoPostField[]
            {
                Tint,
                new("centerWS", -100000, 100000, l => ref l.parameters0, HoPostField.Kind.Position),
                new("radius", 0, 100000, l => ref l.parameters0.w),
                new("density", 0, 10, l => ref l.parameters1.x),
                new("maxAmount", 0, 1, l => ref l.parameters1.y),
                new("edgeSoftness", 0, 1, l => ref l.parameters1.z),
                new("skyDistance", 0, 100000, l => ref l.parameters1.w),
                new("depthTint", 0, 16, l => ref l.parameters2, HoPostField.Kind.LinearRgb),
                new("depthDensity", 0, 10, l => ref l.parameters2.w),
                new("depthLimit", 0, 1, l => ref l.parameters3.y)
            },
            [HoPostEffect.DepthFog] = new HoPostField[]
            {
                Tint,
                new("density", 0, .2f, l => ref l.parameters1.x),
                new("maxAmount", 0, 1, l => ref l.parameters1.y),
                new("startDistance", 0, 500, l => ref l.parameters0.z),
                new("endDistance", 1, 2000, l => ref l.parameters0.w),
                new("distanceMetric", 0, 2, l => ref l.parameters6.x, HoPostField.Kind.Step),
                new("farColor", 0, 16, l => ref l.parameters2, HoPostField.Kind.LinearRgb),
                new("farMix", 0, 1, l => ref l.parameters1.z),
                new("desaturation", 0, 1, l => ref l.parameters1.w),
                new("heightBase", -50, 200, l => ref l.parameters3.z),
                new("heightHardness", .1f, 8, l => ref l.parameters4.x),
                new("heightAmount", 0, 1, l => ref l.parameters4.y),
                new("heightColor", 0, 16, HoPostField.Kind.LinearRgb,
                    l => new Vector4(l.parameters4.z, l.parameters4.w, l.parameters5.x, 0),
                    (l, v) => { l.parameters4.z = v.x; l.parameters4.w = v.y; l.parameters5.x = v.z; }),
                new("skyAmount", 0, 1, l => ref l.parameters5.z),
                new("dither", 0, 4, l => ref l.parameters5.w)
            },
            [HoPostEffect.AutoWhiteBalance] = new HoPostField[]
            {
                Tint,
                new("temperature", -100, 100, l => ref l.parameters0.x),
                new("tint", -100, 100, l => ref l.parameters0.y)
            },
            [HoPostEffect.SoftDiffusion] = new HoPostField[]
            {
                new("radiusPx", 0, 12, l => ref l.parameters0.x),
                new("contrastLimit", 0, 1, l => ref l.parameters0.y),
                new("power", .25f, 8, l => ref l.parameters0.z),
                new("mix", 0, 1, l => ref l.parameters0.w),
                new("shadowProtection", 0, 1, l => ref l.parameters1.x)
            },
            [HoPostEffect.RGBChannelSeparator] = new HoPostField[]
            {
                new("redRow", -4, 4, l => ref l.parameters1, HoPostField.Kind.Coefficients),
                new("greenRow", -4, 4, l => ref l.parameters2, HoPostField.Kind.Coefficients),
                new("blueRow", -4, 4, l => ref l.parameters3, HoPostField.Kind.Coefficients)
            },
            [HoPostEffect.Fisheye] = new HoPostField[]
            {
                new("amount", 0, 1, l => ref l.parameters0.x),
                new("radialCenter", 0, 1, l => ref l.parameters2, HoPostField.Kind.Pair),
                new("radialAmount", -.75f, 1, l => ref l.parameters2.z),
                new("radialZoom", .5f, 2, l => ref l.parameters2.w)
            },
            [HoPostEffect.ToonMap] = new HoPostField[]
            {
                new("black", 0, .5f, l => ref l.parameters1.x),
                new("toeEnd", 0, .5f, l => ref l.parameters1.y),
                new("shoulderStart", .1f, .95f, l => ref l.parameters1.z),
                new("toePower", 1, 4, l => ref l.parameters1.w),
                new("shoulderPower", .25f, 4, l => ref l.parameters2.x)
            },
            [HoPostEffect.VHS] = new HoPostField[]
            {
                new("noise", 0, 1, l => ref l.parameters0.y),
                new("sharpen", 0, 1, l => ref l.parameters0.z),
                new("scanlineSize", .01f, 1, l => ref l.parameters1.x),
                Tint,
                new("pitchPx", 2, 128, l => ref l.parameters2.x),
                new("lineWidth", 0, 1, l => ref l.parameters2.y),
                new("speed", -60, 60, l => ref l.parameters2.z),
                new("emission", 0, 16, l => ref l.parameters2.w),
                new("verticalRange", 0, 1, l => ref l.parameters3, HoPostField.Kind.Pair),
                new("edgeFade", 0, .5f, l => ref l.parameters3.z)
            },
            [HoPostEffect.GlitchArt] = new HoPostField[]
            {
                new("shake", 0, 1, l => ref l.parameters0.x),
                new("tear", 0, 1, l => ref l.parameters0.y),
                new("blockShift", 0, 1, l => ref l.parameters0.z),
                new("flicker", 0, 1, l => ref l.parameters0.w),
                new("dispersion", 0, 1, l => ref l.parameters1.x),
                new("speed", 0, 8, l => ref l.parameters1.y),
                new("noise", 0, 1, l => ref l.parameters1.z),
                new("stripeDensity", 1, 32, l => ref l.parameters1.w),
                new("cadence", .1f, 60, l => ref l.parameters2.y),
                new("duty", 0, 1, l => ref l.parameters2.z),
                new("seed", 0, 65535, l => ref l.parameters2.w, HoPostField.Kind.Step),
                new("waveAmplitudePx", 0, 128, l => ref l.parameters3.x),
                new("waveCycles", 0, 64, l => ref l.parameters3.y),
                new("waveSpeed", -8, 8, l => ref l.parameters3.z),
                new("bandHeightPx", 1, 256, l => ref l.parameters3.w),
                new("blockSizePx", 1, 1024, l => ref l.parameters4, HoPostField.Kind.Pair),
                new("blockOffsetPx", -128, 128, l => ref l.parameters4, HoPostField.Kind.Pair, 2),
                new("decay", 0, 8, l => ref l.parameters5.x),
                new("saturation", 0, 3, l => ref l.parameters5.y),
                new("channelOffset", 0, 1, l => ref l.parameters5.z)
            },
            [HoPostEffect.RGBSplit] = new HoPostField[]
            {
                new("amount", 0, 1, l => ref l.parameters0.y),
                new("angle", 0, 360, l => ref l.parameters0.z, HoPostField.Kind.Degrees),
                new("redAngle", 0, 360, l => ref l.parameters1.x, HoPostField.Kind.Degrees),
                new("greenAngle", 0, 360, l => ref l.parameters1.y, HoPostField.Kind.Degrees),
                new("blueAngle", 0, 360, l => ref l.parameters1.z, HoPostField.Kind.Degrees),
                new("cadence", .1f, 60, l => ref l.parameters1.w),
                new("seed", 0, 65535, l => ref l.parameters2.x, HoPostField.Kind.Step),
                new("duty", 0, 1, l => ref l.parameters2.y),
                new("angleJitter", 0, 180, l => ref l.parameters2.z),
                new("distancePx", 0, 128, l => ref l.parameters2.w)
            }
        };

        static HoPostFields()
        {
            RegisterSceneFields();
            RegisterColorFields();
            RegisterOverlaysFields();
            RegisterOpticsFields();
        }

        // This describes switches on the authored layer, not whether a pixel is affected.
        // It stays off the per-frame path. Another track can animate a dependent switch.
        internal static bool ActiveInMode(HoPostLayer layer, string field)
        {
            if (layer.effect == HoPostEffect.RegionOutline) return layer.MaskEnabled;
            if (field == "intensity") return true;
            var p0 = layer.parameters0;
            int mode = Mathf.RoundToInt(p0.x);
            switch (layer.effect)
            {
                case HoPostEffect.PostLighting:
                    return field switch
                    {
                        "angle" => mode != 1,
                        "gradientWidth" or "gradientOffset" => mode == 0,
                        "center" or "radius" or "softness" => mode == 1,
                        "invertMatcap" or "matcapFocus" => mode == 2,
                        _ => true
                    };
                case HoPostEffect.Glow:
                    bool star = Mathf.RoundToInt(p0.w) == 2;
                    return field switch
                    {
                        "starCount" or "starAngle" => star,
                        "starLengthPx" or "starAttenuation" or "starDispersion" => star && layer.parameters3.x > .5f,
                        _ => true
                    };
                case HoPostEffect.DepthOfField:
                    bool lens = mode > 0, band = lens && layer.parameters6.x > .5f;
                    bool split = lens && layer.parameters8.x > .5f && layer.parameters4.x <= .5f;
                    bool calibrated = band && split && layer.parameters8.y > 0;
                    return field switch
                    {
                        "gaussianStart" or "gaussianEnd" => !lens,
                        "focusDistance" or "bladeCount" or "bladeCurvature" or "bladeAngle" => lens,
                        "focusOffset" => mode == 2,
                        "cocGain" => !band,
                        "blurCurve" => !calibrated,
                        "focalLength" or "aperture" or "foregroundBoost" or "backgroundBoost" => lens && !band,
                        "nearClear" or "farClear" or "nearFalloff" or "farFalloff" or "nearLimit" or "farLimit"
                            => band && !calibrated,
                        "foregroundSpreadPx" => band && !split,
                        "tintLinear" or "bokehThreshold" or "bokehKnee" or "bokehGain" or "bokehExposure"
                            or "bokehHardness" or "bokehDispersion" => lens && layer.parameters4.x > .5f,
                        _ => true
                    };
                case HoPostEffect.SphereFog:
                    return field switch
                    {
                        "edgeSoftness" => layer.parameters3.x <= .5f,
                        "depthTint" or "depthDensity" or "depthLimit" => layer.parameters3.x > .5f,
                        _ => true
                    };
                case HoPostEffect.DepthFog:
                    bool depth = p0.x > .5f, height = layer.parameters2.w > .5f;
                    return field switch
                    {
                        "heightBase" or "heightHardness" or "heightAmount" or "heightColor" => height,
                        "skyAmount" => depth && Mathf.RoundToInt(layer.parameters5.y) == 2,
                        "endDistance" => depth && Mathf.RoundToInt(p0.y) == 0,
                        "density" => depth && Mathf.RoundToInt(p0.y) != 0,
                        "dither" => depth || height,
                        _ => depth
                    };
                case HoPostEffect.VignetteCustom: return field != "dispersion" || layer.parameters1.x > .5f;
                case HoPostEffect.RGBChannelSeparator: return mode == 5;
                case HoPostEffect.ToonMap: return mode == 3;
                case HoPostEffect.Fisheye: return (field != "amount") == (layer.parameters1.z > .5f);
                case HoPostEffect.RGBSplit: return field == "amount" || (field == "angle" ? mode == 0 : mode == 2);
                case HoPostEffect.VHS:
                    if (field == "scanlineSize") return mode != 3 && p0.w > .5f;
                    return field is "noise" or "sharpen" ? mode != 3 : mode == 3;
                case HoPostEffect.GlitchArt:
                    int variant = Mathf.RoundToInt(layer.parameters2.x);
                    return field switch
                    {
                        "cadence" or "seed" or "duty" => variant != 0,
                        "waveAmplitudePx" or "waveCycles" or "waveSpeed" or "bandHeightPx" => variant == 1,
                        "blockSizePx" or "blockOffsetPx" or "decay" or "saturation" or "channelOffset" => variant == 2,
                        _ => variant == 0
                    };
                case HoPostEffect.SkyTyndall:
                    return field switch
                    {
                        "angle" => layer.parameters4.w > .5f,
                        "center" => layer.parameters4.w <= .5f,
                        "dither" or "jitter" => Mathf.RoundToInt(layer.parameters5.z) != 2,
                        _ => true
                    };
                case HoPostEffect.BokehZoomBlur:
                    return field switch
                    {
                        "focusOffset" => mode == 1,
                        "bladeAngle" or "bladeCurvature" => Mathf.RoundToInt(layer.parameters4.x) >= 3,
                        _ => true
                    };
                case HoPostEffect.LogoOverlay:
                    return field.Length < 5 || !field.StartsWith("logo", StringComparison.Ordinal) || LogoAssigned(layer, field[4]);
                case HoPostEffect.LevelAdjustment:
                    if (field == "channel") return true;
                    bool singleChannel = Mathf.RoundToInt(layer.parameters1.y) != 0;
                    return field.StartsWith("channel", StringComparison.Ordinal) == singleChannel;
                case HoPostEffect.Gradient:
                    bool inverted = layer.parameters1.w > .5f;
                    return field switch
                    {
                        "startColor" or "startAlpha" => mode != 0 || inverted,
                        "endColor" or "endAlpha" => mode != 0 || !inverted,
                        "offset" or "resolutionScale" or "linearInterpolation" => mode != 0,
                        "radius" or "softness" => mode is >= 1 and <= 3,
                        "angle" or "aspectCorrection" => mode == 1,
                        "scale" => mode == 3,
                        "endOffset" or "curve" or "mirror" => mode >= 4,
                        "ellipseAspect" => mode == 6,
                        _ => true
                    };
                case HoPostEffect.Particle:
                    return field switch
                    {
                        "angle" => layer.parameters1.x <= .5f,
                        "center" => layer.parameters1.x > .5f,
                        "fadeAngle" => layer.parameters9.x <= .5f,
                        _ => true
                    };
                case HoPostEffect.DitheringCustom:
                    return field switch
                    {
                        "shadowColor" or "midtoneColor" or "highlightColor" or "brightnessSteps" => mode == 0,
                        "redSteps" or "greenSteps" or "blueSteps" or "mix" => mode == 1,
                        _ => true
                    };
                case HoPostEffect.BlueNoise:
                    return field != "posterSteps" || mode == 3;
                case HoPostEffect.Glass:
                    int shape = Mathf.RoundToInt(layer.parameters1.y);
                    return field switch
                    {
                        "cornerRadius" => shape == 1,
                        "polygonSides" => shape == 2,
                        "displacementPx" => layer.parameters3.x > .5f,
                        _ => true
                    };
                case HoPostEffect.Halftone:
                    int composite = Mathf.RoundToInt(layer.parameters2.w);
                    return field switch
                    {
                        "bayerSizeIndex" => mode == 0,
                        "jitter" => mode != 0,
                        "diamondAspect" => mode == 3,
                        "paperColor" => composite != 0,
                        "tintLinear" => composite != 3,
                        _ => true
                    };
                default: return true;
            }
        }

        internal static bool Supported(HoPostLayer layer) =>
            layer != null && HoPostCatalog.TryGet(layer.effect, out var info) && info.InBrowser &&
            info.Stage == HoPostStage.Filters && layer.materialOverride == null && layer.shaderOverride == null &&
            (layer.passIndex == 0 || layer.effect == HoPostEffect.VignetteCustom && layer.passIndex == 1) &&
            layer.effect is not (HoPostEffect.CustomMaterial or HoPostEffect.SurfaceMaterial);

        internal static IEnumerable<HoPostField> For(HoPostLayer layer)
        {
            if (!Supported(layer)) yield break;
            yield return Intensity;
            if (layer.effect == HoPostEffect.VignetteCustom && layer.passIndex == 1) yield return Tint;
            if (Fields.TryGetValue(layer.effect, out var list))
                foreach (var field in list) yield return field;
        }

        internal static HoPostField Find(HoPostLayer layer, string name)
        {
            foreach (var field in For(layer))
                if (field.name == name) return field;
            return null;
        }
    }
}
