using UnityEngine;
using Kind = HoUrpExtension.PostProcessing.HoPostField.Kind;

namespace HoUrpExtension.PostProcessing
{
    internal static partial class HoPostFields
    {
        static void RegisterSceneFields()
        {
            Fields.Add(HoPostEffect.EdgeLight, new HoPostField[]
            {
                Tint,
                new("width", 0, 1, l => ref l.parameters0.x),
                new("brightness", 0, 10, l => ref l.parameters0.y),
                new("contrast", 0, 1, l => ref l.parameters0.z),
                new("opacity", 0, 1, l => ref l.parameters0.w),
                new("angle", -180, 180, l => ref l.parameters1.x, Kind.Degrees),
                new("mode", 0, 3, l => ref l.parameters1.y, Kind.Step),
                new("outerWidthPx", 0, 8, l => ref l.parameters1.z),
                new("outerAmount", 0, 1, l => ref l.parameters1.w),
                RimTuning("surfaceWeight", 2, 0),
                RimTuning("depthWeight", 2, 1),
                RimTuning("depthSensitivity", 1, 2),
                RimTuning("directionInfluence", 1, 3)
            });
            Fields.Add(HoPostEffect.Outline, new HoPostField[]
            {
                Tint,
                TintAlpha,
                new("widthPx", 0, 8, l => ref l.parameters0.x),
                new("depthWeight", 0, 10, l => ref l.parameters0.y),
                new("normalWeight", 0, 10, l => ref l.parameters0.z),
                new("threshold", 0, 1, l => ref l.parameters0.w),
                new("softness", .0001f, 1, l => ref l.parameters1.x),
                new("depthSensitivity", 0, 5, l => ref l.parameters1.y),
                new("normalSensitivity", 0, 1, l => ref l.parameters1.z),
                new("opacity", 0, 1, l => ref l.parameters1.w)
            });
            Fields.Add(HoPostEffect.SkyTyndall, new HoPostField[]
            {
                Tint,
                new("radius", 0, 1, l => ref l.parameters0.x),
                new("threshold", 0, 8, l => ref l.parameters0.y),
                new("softKnee", 0, 4, l => ref l.parameters0.z),
                new("skyExposure", 0, 8, l => ref l.parameters0.w),
                new("center", 0, 1, l => ref l.parameters1, Kind.Pair),
                new("decay", .70f, .99f, l => ref l.parameters1.z),
                new("foregroundSuppression", 0, 1, l => ref l.parameters2.x),
                new("normalInfluence", 0, 1, l => ref l.parameters2.y),
                new("skyGain", 0, 8, l => ref l.parameters2.z),
                new("occlusionPower", .001f, 8, l => ref l.parameters2.w),
                new("opacity", 0, 1, l => ref l.parameters3.x),
                new("skyAlphaPower", .001f, 8, l => ref l.parameters3.z),
                new("jitter", 0, 1, l => ref l.parameters3.w),
                new("fixedDirection", 0, 1, l => ref l.parameters4.w, Kind.Step),
                new("angle", -180, 180, Kind.Degrees,
                    l => new Vector4(l.parameters4.z, 0, 0, 0),
                    (l, v) =>
                    {
                        float radians = v.x * Mathf.Deg2Rad;
                        l.parameters4 = new Vector4(Mathf.Cos(radians), Mathf.Sin(radians), v.x, l.parameters4.w);
                    }),
                ClampedNumber("sampleWeight", .001f, .1f, l => ref l.parameters5.x),
                ClampedNumber("blurPx", 0, 1.5f, l => ref l.parameters5.y),
                new("ditherMode", 0, 2, l => ref l.parameters5.z, Kind.Step),
                WithZeroDefault("dither", l => ref l.parameters5.w, .99f)
            });
            Fields.Add(HoPostEffect.DropShadow, new HoPostField[]
            {
                Tint,
                new("distance", 0, 1, l => ref l.parameters0.x),
                new("angle", -180, 180, l => ref l.parameters0.y, Kind.Degrees),
                new("opacity", 0, 1, l => ref l.parameters0.z),
                new("softnessPx", 0, 32, l => ref l.parameters0.w),
                new("spreadPx", 0, 8, l => ref l.parameters1.x)
            });
            Fields.Add(HoPostEffect.BokehZoomBlur, new HoPostField[]
            {
                Tint,
                new("focusMode", 0, 1, l => ref l.parameters0.x, Kind.Step),
                new("focusDistance", .001f, 100000, l => ref l.parameters0.y),
                new("focusOffset", -1000, 1000, l => ref l.bokehZoomFocusOffset),
                new("focalLength", 1, 180, l => ref l.parameters0.z),
                new("aperture", 1, 32, l => ref l.parameters0.w),
                new("zoom", 0, .65f, l => ref l.parameters1.x),
                new("bokehThreshold", 0, 8, l => ref l.parameters1.y),
                new("bokehKnee", 0, 4, l => ref l.parameters1.z),
                new("bokehExposure", 0, 4, l => ref l.parameters1.w),
                new("center", -1, 1, l => ref l.parameters2, Kind.Pair),
                new("decay", 0, 4, l => ref l.parameters2.z),
                new("cocGain", 0, 8, l => ref l.parameters3.x),
                new("foregroundBoost", 0, 2, l => ref l.parameters3.y),
                new("backgroundBoost", 0, 2, l => ref l.parameters3.z),
                new("blurCurve", .25f, 4, l => ref l.parameters3.w),
                new("bladeCount", 0, 12, l => ref l.parameters4.x, Kind.Step),
                new("bladeCurvature", 0, 1, l => ref l.parameters4.y),
                new("bladeAngle", -180, 180, l => ref l.parameters4.z, Kind.Degrees),
                new("bokehDispersion", 0, .5f, l => ref l.parameters4.w),
                new("bokehGain", 0, 8, l => ref l.parameters5.x),
                new("clearRange", 0, 100000, l => ref l.parameters5.z)
            });
        }
    }
}
