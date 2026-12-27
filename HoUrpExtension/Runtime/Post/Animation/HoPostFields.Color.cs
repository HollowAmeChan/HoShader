using UnityEngine;
using Kind = HoUrpExtension.PostProcessing.HoPostField.Kind;

namespace HoUrpExtension.PostProcessing
{
    internal static partial class HoPostFields
    {
        static void RegisterColorFields()
        {
            Fields.Add(HoPostEffect.SharpenBefore, new HoPostField[]
            {
                new("sharpen", 0, 1, l => ref l.parameters0.x)
            });
            Fields.Add(HoPostEffect.LevelAdjustment, new HoPostField[]
            {
                new("channel", 0, 3, l => ref l.parameters1.y, Kind.Step),
                new("inputBlack", 0, 1, l => ref l.parameters0.x),
                new("inputWhite", 0, 1, l => ref l.parameters0.y),
                new("gamma", .01f, 10, l => ref l.parameters0.z),
                new("outputBlack", 0, 1, l => ref l.parameters0.w),
                new("outputWhite", 0, 1, l => ref l.parameters1.x),
                new("channelInputBlack", 0, 1, l => ref l.parameters2.x),
                new("channelInputWhite", 0, 1, l => ref l.parameters2.y),
                new("channelGamma", .01f, 10, l => ref l.parameters2.z),
                new("channelOutputBlack", 0, 1, l => ref l.parameters2.w),
                new("channelOutputWhite", 0, 1, l => ref l.parameters3.x)
            });
            Fields.Add(HoPostEffect.Gradient, new HoPostField[]
            {
                new("mode", 0, 7, l => ref l.parameters0.x, Kind.Step),
                new("radius", 0, 3, l => ref l.parameters0.y),
                new("softness", 0, 10, l => ref l.parameters0.z),
                new("opacity", 0, 1, l => ref l.parameters0.w),
                new("offset", -3, 3, l => ref l.parameters1, Kind.Pair),
                new("angle", -180, 180, l => ref l.parameters1.z, Kind.Degrees),
                new("invert", 0, 1, l => ref l.parameters1.w, Kind.Step),
                new("scale", .0001f, 3, Kind.Pair,
                    l => new Vector4(Mathf.Max(l.parameters2.x, .0001f), Mathf.Max(l.parameters2.y, .0001f), 0, 0),
                    (l, v) => { l.parameters2.x = v.x; l.parameters2.y = v.y; }),
                ClampedNumber("resolutionScale", .01f, 1, l => ref l.parameters2.z),
                new("dither", 0, 4, l => ref l.parameters2.w),
                new("startColor", 0, 1, l => ref l.parameters3, Kind.Srgb),
                new("startAlpha", 0, 1, l => ref l.parameters3.w),
                new("endColor", 0, 1, Kind.Srgb,
                    l => new Vector4(l.color.r, l.color.g, l.color.b, 0),
                    (l, v) => l.color = new Color(v.x, v.y, v.z, l.color.a)),
                new("endAlpha", 0, 1, l => ref l.color.a),
                new("endOffset", -2, 2, l => ref l.parameters4, Kind.Pair),
                new("curve", 0, 4, l => ref l.parameters4.z, Kind.Step),
                new("mirror", 0, 1, l => ref l.parameters4.w, Kind.Step),
                ClampedNumber("ellipseAspect", .05f, 8, l => ref l.parameters5.x),
                new("linearInterpolation", 0, 1, l => ref l.parameters5.y, Kind.Step),
                new("aspectCorrection", 0, 1, l => ref l.parameters5.z, Kind.Step)
            });
            Fields.Add(HoPostEffect.CenterColorCorrection, new HoPostField[]
            {
                new("saturation", -1, 1, l => ref l.parameters0.x),
                new("brightness", -1, 1, l => ref l.parameters0.y),
                new("contrast", -1, 1, l => ref l.parameters0.z),
                new("invert", 0, 1, l => ref l.parameters0.w, Kind.Step),
                new("radius", 0, 1, l => ref l.parameters1.x),
                new("softness", 0, 1, l => ref l.parameters1.y),
                new("center", -1, 1, l => ref l.parameters1, Kind.Pair, 2),
                new("opacity", 0, 1, l => ref l.parameters2.x),
                new("hue", -180, 180, l => ref l.parameters2.y, Kind.Degrees)
            });
            Fields.Add(HoPostEffect.Kuwahara, new HoPostField[]
            {
                Tint,
                new("radius", 1, 10, l => ref l.parameters0.x, Kind.Step),
                new("posterSteps", 0, 32, l => ref l.parameters0.z, Kind.Step),
                new("edgeThreshold", 0, 1, l => ref l.parameters0.w),
                new("edgeStrength", 0, 1, l => ref l.parameters1.x),
                new("noise", 0, .5f, l => ref l.parameters1.y)
            });
            Fields.Add(HoPostEffect.DitheringCustom, new HoPostField[]
            {
                new("mode", 0, 1, l => ref l.parameters0.x, Kind.Step),
                new("resolutionScale", .01f, 1, l => ref l.parameters0.y),
                new("grid", 0, 1, l => ref l.parameters0.w, Kind.Step),
                new("brightnessSteps", 2, 16, l => ref l.parameters1.x, Kind.Step),
                new("shadowColor", 0, 1, l => ref l.parameters3, Kind.LinearRgb),
                new("midtoneColor", 0, 1, l => ref l.parameters4, Kind.LinearRgb),
                new("highlightColor", 0, 1, l => ref l.parameters5, Kind.LinearRgb),
                new("redSteps", 2, 32, l => ref l.parameters1.y, Kind.Step),
                new("greenSteps", 2, 32, l => ref l.parameters1.z, Kind.Step),
                new("blueSteps", 2, 32, l => ref l.parameters1.w, Kind.Step),
                new("mix", 0, 1, l => ref l.parameters2.x)
            });
            Fields.Add(HoPostEffect.BlueNoise, new HoPostField[]
            {
                Tint,
                new("mode", 0, 3, l => ref l.parameters0.x, Kind.Step),
                new("mix", 0, 1, l => ref l.parameters0.y),
                new("cellSizePx", 4, 96, l => ref l.parameters0.z),
                new("jitter", 0, 1, l => ref l.parameters0.w),
                new("averaging", 0, 2, l => ref l.parameters1.x),
                new("edgeWidthPx", 0, 6, l => ref l.parameters1.y),
                new("edgeOpacity", 0, 1, l => ref l.parameters1.z),
                new("posterSteps", 2, 32, Kind.Step,
                    l => new Vector4(Mathf.Max(2, Mathf.Round(l.parameters1.w)), 0, 0, 0),
                    (l, v) => l.parameters1.w = v.x)
            });
            Fields.Add(HoPostEffect.GradientMap, new HoPostField[]
            {
                new("inputSource", 0, 6, l => ref l.parameters0.x, Kind.Step),
                new("blackPoint", 0, 1, l => ref l.parameters0.y),
                new("whitePoint", 0, 1, l => ref l.parameters0.z),
                new("dither", 0, 4, l => ref l.parameters0.w),
                new("invert", 0, 1, l => ref l.parameters6.y, Kind.Step),
                new("bands", 0, 16, l => ref l.parameters6.z, Kind.Step)
            });
            Fields.Add(HoPostEffect.Halftone, new HoPostField[]
            {
                Tint,
                new("mode", 0, 4, l => ref l.parameters0.x, Kind.Step),
                new("inputSource", 0, 6, l => ref l.parameters0.y, Kind.Step),
                new("blackPoint", 0, 1, l => ref l.parameters0.z),
                new("whitePoint", 0, 1, l => ref l.parameters0.w),
                new("cellSizePx", 1, 48, l => ref l.parameters1.x),
                new("angle", 0, 180, l => ref l.parameters1.y),
                new("darkInk", 0, 1, l => ref l.parameters1.z, Kind.Step),
                new("softness", 0, .5f, l => ref l.parameters1.w),
                new("paperColor", 0, 1, l => ref l.parameters2, Kind.LinearRgb),
                new("composite", 0, 3, l => ref l.parameters2.w, Kind.Step),
                new("inkLimit", 0, 1, l => ref l.parameters3.x),
                new("jitter", 0, 1, l => ref l.parameters3.y),
                new("bayerSizeIndex", 0, 3, l => ref l.parameters3.z, Kind.Step),
                new("diamondAspect", .2f, 3, l => ref l.parameters4.x),
                new("dither", 0, 4, l => ref l.parameters4.y)
            });
        }
    }
}
