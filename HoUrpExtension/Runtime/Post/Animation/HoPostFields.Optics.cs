using UnityEngine;
using Kind = HoUrpExtension.PostProcessing.HoPostField.Kind;

namespace HoUrpExtension.PostProcessing
{
    internal static partial class HoPostFields
    {
        static void RegisterOpticsFields()
        {
            Fields.Add(HoPostEffect.PrismFracture, new HoPostField[]
            {
                new("center", 0, 1, l => ref l.parameters0, Kind.Pair),
                new("radius", 0, 1.5f, l => ref l.parameters0.z),
                new("softness", 0, .75f, l => ref l.parameters0.w),
                new("fracture", 0, 1, l => ref l.parameters1.x),
                new("dispersion", 0, 1, l => ref l.parameters1.y),
                new("shardCount", 3, 40, l => ref l.parameters1.z),
                new("rotation", -180, 180, l => ref l.parameters1.w, Kind.Degrees),
                new("highlight", 0, 1, l => ref l.parameters2.x),
                new("seed", 0, 99, l => ref l.parameters2.y)
            });
            Fields.Add(HoPostEffect.FilmBreathGateWeave, new HoPostField[]
            {
                new("lutStrength", 0, 1, l => ref l.parameters0.z),
                new("sharpen", 0, 1, l => ref l.parameters0.w),
                new("grain", 0, 1, l => ref l.parameters1.x),
                new("grainSize", .3f, 3, l => ref l.parameters1.y),
                new("weave", 0, 2, l => ref l.parameters1.z)
            });
            Fields.Add(HoPostEffect.Tube, new HoPostField[]
            {
                new("sharpen", 0, 1, l => ref l.parameters0.y),
                new("weave", 0, 2, l => ref l.parameters0.z),
                new("motionTrail", 0, 1, l => ref l.parameters0.w, Kind.Step)
            });
            Fields.Add(HoPostEffect.CRTEffects, new HoPostField[]
            {
                new("resolutionScale", .01f, 1, l => ref l.parameters0.y)
            });
            Fields.Add(HoPostEffect.IrisBlur, new HoPostField[]
            {
                new("radius", 0, 10, Kind.Number,
                    l => new Vector4(l.IrisRadius, 0, 0, 0),
                    (l, v) => { l.parameters1.x = v.x; l.explicitValues.x = 1; }),
                new("center", -1, 1, Kind.Pair,
                    l =>
                    {
                        Vector2 uv = l.IrisCenter;
                        return new Vector4(uv.x * 2 - 1, uv.y * 2 - 1, 0, 0);
                    },
                    (l, v) =>
                    {
                        l.parameters2.x = (v.x + 1) * .5f;
                        l.parameters2.y = (v.y + 1) * .5f;
                        l.explicitValues.y = 1;
                    }),
                new("centerSize", 0, 1, Kind.Number,
                    l => new Vector4(l.IrisCenterSize, 0, 0, 0),
                    (l, v) => { l.parameters2.z = v.x; l.explicitValues.z = 1; }),
                new("softness", 0, 1, Kind.Number,
                    l => new Vector4(l.IrisSoftness, 0, 0, 0),
                    (l, v) => { l.parameters2.w = v.x; l.explicitValues.w = 1; })
            });
            Fields.Add(HoPostEffect.RGBBlurV2, new HoPostField[]
            {
                new("redBlur", 0, 1, l => ref l.parameters0.x),
                new("greenBlur", 0, 1, l => ref l.parameters0.y),
                new("blueBlur", 0, 1, l => ref l.parameters0.z)
            });
            Fields.Add(HoPostEffect.LensFlare, new HoPostField[]
            {
                Tint,
                new("center", -1, 1, l => ref l.parameters0, Kind.Pair),
                new("angle", -180, 180, l => ref l.parameters0.z, Kind.Degrees),
                new("axisLength", 0, 2, l => ref l.parameters0.w),
                new("coreSize", 0, .25f, l => ref l.parameters1.x),
                new("haloSize", 0, 1, l => ref l.parameters1.y),
                new("starLength", 0, 1.5f, l => ref l.parameters1.z),
                new("starCount", 2, 8, l => ref l.parameters1.w, Kind.Step),
                new("ghostIntensity", 0, 2, l => ref l.parameters2.x),
                new("ghostSpacing", 0, 1.6f, l => ref l.parameters2.y),
                new("ringIntensity", 0, 2, l => ref l.parameters2.z),
                new("dispersion", 0, 1, l => ref l.parameters2.w),
                new("streak", 0, 2, l => ref l.parameters3.x),
                new("exposure", 0, 6, l => ref l.parameters3.y),
                new("blendMode", 0, 2, l => ref l.parameters3.z, Kind.Step)
            });
            Fields.Add(HoPostEffect.GrainCustom, new HoPostField[]
            {
                new("amount", 0, 1, l => ref l.parameters0.x),
                new("grainSize", .3f, 3, l => ref l.parameters0.y),
                WithZeroDefault("luminanceContribution", l => ref l.parameters0.z, .9f),
                new("colored", 0, 1, l => ref l.parameters0.w, Kind.Step)
            });
            Fields.Add(HoPostEffect.Pixelize, new HoPostField[]
            {
                new("resolutionScale", 0, 1, l => ref l.parameters0.w)
            });
            Fields.Add(HoPostEffect.Distortion, new HoPostField[]
            {
                new("edgeFade", 0, 10, l => ref l.parameters0.x),
                new("axisInfluence", 0, 1, l => ref l.parameters0, Kind.Pair, 1),
                new("flowStrength", 0, 1, l => ref l.parameters0.w),
                new("tiling", .01f, 10, l => ref l.parameters1, Kind.Pair),
                new("velocity", -2, 2, l => ref l.parameters1, Kind.Pair, 2)
            });
            Fields.Add(HoPostEffect.Glass, new HoPostField[]
            {
                Tint,
                TintAlpha,
                new("center", 0, 1, l => ref l.parameters0, Kind.Pair),
                new("size", .02f, 2, l => ref l.parameters0, Kind.Pair, 2),
                new("rotation", -180, 180, l => ref l.parameters1.x, Kind.Degrees),
                new("shape", 0, 2, l => ref l.parameters1.y, Kind.Step),
                new("cornerRadius", 0, .5f, l => ref l.parameters1.z),
                new("polygonSides", 3, 12, l => ref l.parameters1.w, Kind.Step),
                new("blurRadiusPx", 0, 32, l => ref l.parameters2.x),
                new("edgeWidthPx", 0, 128, l => ref l.parameters2.z),
                new("softnessPx", 0, 64, l => ref l.parameters2.w),
                new("displacementEnabled", 0, 1, l => ref l.parameters3.x, Kind.Step),
                new("displacementPx", 0, 32, l => ref l.parameters3.y),
                new("edgeMultiply", 0, 1, l => ref l.parameters3.z),
                new("opacity", 0, 1, l => ref l.parameters3.w)
            });
        }
    }
}
