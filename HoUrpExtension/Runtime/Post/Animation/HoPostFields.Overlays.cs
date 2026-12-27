using System.Collections.Generic;
using UnityEngine;
using Kind = HoUrpExtension.PostProcessing.HoPostField.Kind;

namespace HoUrpExtension.PostProcessing
{
    internal static partial class HoPostFields
    {
        static void RegisterOverlaysFields()
        {
            Fields.Add(HoPostEffect.LogoOverlay, LogoFields());
            Fields.Add(HoPostEffect.Weather, new HoPostField[]
            {
                Tint,
                new("type", 0, 3, l => ref l.parameters0.x, Kind.Step),
                new("spawnRate", 0, 1, l => ref l.parameters0.y),
                new("opacity", 0, 1, l => ref l.parameters0.z),
                new("focusDistance", .05f, 1, l => ref l.parameters0.w),
                new("blurAmount", 0, 2, l => ref l.parameters1.x),
                new("blurSoftness", 0, 1, l => ref l.parameters1.y),
                new("blurCurve", .25f, 4, l => ref l.parameters1.z),
                new("blendMode", 0, 3, l => ref l.parameters1.w, Kind.Step),
                new("speed", 0, 3, l => ref l.parameters2.x),
                new("count", 0, 3, l => ref l.parameters2.y),
                new("size", .25f, 3, l => ref l.parameters2.z),
                new("randomness", 0, 2, l => ref l.parameters2.w),
                WeatherMotion("depthSpread", 2, 0),
                WeatherMotion("verticalVariation", 2, 1),
                WeatherMotion("shimmer", 2, 2),
                WeatherMotion("drift", 3, 3)
            });
            Fields.Add(HoPostEffect.Particle, new HoPostField[]
            {
                Tint,
                new("spawnRate", 0, 1, l => ref l.parameters0.x),
                new("opacity", 0, 1, l => ref l.parameters0.y),
                new("fadeSpeed", 0, 1, l => ref l.parameters0.z),
                new("count", 1, 32, Kind.Step,
                    l => new Vector4(Mathf.Round(l.parameters0.w), 0, 0, 0),
                    (l, v) => l.parameters0.w = v.x),
                new("directionMode", 0, 1, l => ref l.parameters1.x, Kind.Step),
                new("angle", -180, 180, l => ref l.parameters1.y, Kind.Degrees),
                new("speed", 0, 1, l => ref l.parameters1.z),
                new("directionStrength", 0, 2, l => ref l.parameters1.w),
                new("center", -.5f, 1.5f, l => ref l.parameters2, Kind.Pair),
                new("drift", 0, 2, l => ref l.parameters3.x),
                new("swayFrequency", 0, 4, l => ref l.parameters3.y),
                new("turbulence", 0, 2, l => ref l.parameters3.z),
                new("randomness", 0, 2, l => ref l.parameters3.w),
                new("size", .02f, .6f, l => ref l.parameters4.x),
                new("rotation", -180, 180, l => ref l.parameters4.y, Kind.Degrees),
                new("sizeRandom", 0, 1, l => ref l.parameters4.z),
                new("rotationRandom", 0, 1, l => ref l.parameters4.w),
                new("hueRandom", 0, 1, l => ref l.parameters5.x),
                new("saturation", 0, 2, l => ref l.parameters5.y),
                new("value", 0, 2, l => ref l.parameters5.z),
                new("brightnessRandom", 0, 1, l => ref l.parameters5.w),
                new("motionNoise", 0, 1.5f, l => ref l.parameters6.x),
                new("noiseFrequency", .1f, 8, l => ref l.parameters6.y),
                new("rotation3D", 0, 1, l => ref l.parameters6.z),
                // Older layers store fractional values (including .58). Match the shader's selector.
                new("blendMode", 0, 3, Kind.Step,
                    l => new Vector4(Mathf.Floor(l.parameters6.w + .5f), 0, 0, 0),
                    (l, v) => l.parameters6.w = v.x),
                new("depthLayers", 0, 3, l => ref l.parameters7.x),
                new("foregroundScale", .25f, 3, l => ref l.parameters7.y),
                new("foregroundBlur", 0, 2, l => ref l.parameters7.z),
                new("backgroundBlur", 0, 2, l => ref l.parameters7.w),
                new("fadeInvert", 0, 1, l => ref l.parameters8.y, Kind.Step),
                new("fadeSoftness", 0, 3, l => ref l.parameters8.z),
                new("fadeMode", 0, 1, l => ref l.parameters9.x, Kind.Step),
                new("fadeAngle", -180, 180, l => ref l.parameters9.y, Kind.Degrees),
                new("fadeStrength", 0, 1, l => ref l.parameters9.z),
                new("fadeRange", .05f, 1.5f, l => ref l.parameters9.w)
            });
            Fields.Add(HoPostEffect.SpeedLines, new HoPostField[]
            {
                Tint,
                TintAlpha,
                new("centerBlank", 0, 1, l => ref l.parameters0.z),
                new("coverage", 0, 1, l => ref l.parameters0.w),
                new("density", 8, 180, l => ref l.parameters1.x),
                new("width", 0, 1, l => ref l.parameters1.y),
                new("lengthVariation", 0, 1, l => ref l.parameters1.z),
                new("softness", 0, 1, l => ref l.parameters1.w),
                new("speed", 0, 12, l => ref l.parameters2.x),
                new("flicker", 0, 1, l => ref l.parameters2.z),
                new("seed", 0, 65535, l => ref l.parameters2.w),
                new("layerAmount", 0, 1, l => ref l.parameters3.x),
                new("backgroundDarken", 0, 1, l => ref l.parameters3.y),
                new("cadence", 1, 60, l => ref l.parameters3.z),
                new("brokenAmount", 0, 1, l => ref l.parameters3.w)
            });
            Fields.Add(HoPostEffect.SkyGodRays, new HoPostField[]
            {
                RayTint(),
                WithZeroDefault("tintAlpha", l => ref l.color.a, 1, 2),
                RayShape("center", -.25f, 1.25f, 0, Kind.Pair),
                RayShape("blurAmount", 0, 200, 2),
                RayShape("exposure", 0, 2.5f, 3),
                new("width", 40, 600, l => ref l.parameters1.x),
                new("height", 30, 420, l => ref l.parameters1.y),
                new("contrast", 50, 600, l => ref l.parameters1.z),
                new("brightness", -150, 50, l => ref l.parameters1.w),
                new("chromaticStrength", 0, 2, l => ref l.parameters2.x),
                new("falloffPx", 10, 240, l => ref l.parameters2.y),
                new("evolutionSpeed", 0, 3, l => ref l.parameters2.z),
                new("seed", 0, 65535, l => ref l.parameters2.w),
                new("maskSoftness", 0, 1, l => ref l.parameters3.y),
                new("colorDodge", 0, 1, l => ref l.parameters3.w)
            });
            Fields.Add(HoPostEffect.CinematicBars, new HoPostField[]
            {
                Tint,
                TintAlpha,
                new("aspect", 1, 4, l => ref l.parameters0.x),
                new("crop", 0, .35f, l => ref l.parameters0.y),
                new("softnessPx", 0, 64, l => ref l.parameters0.z)
            });
        }

        static bool LogoAssigned(HoPostLayer layer, char slot) => slot switch
        {
            '1' => layer.logoTexture0 != null,
            '2' => layer.logoTexture1 != null,
            '3' => layer.logoTexture2 != null,
            '4' => layer.logoTexture3 != null,
            '5' => layer.logoTexture4 != null,
            '6' => layer.logoTexture5 != null,
            '7' => layer.logoTexture6 != null,
            '8' => layer.logoTexture7 != null,
            _ => false
        };

        // Public slot numbers follow the inspector (1..8). Order is the shader rank (0..7).
        static HoPostField[] LogoFields()
        {
            HoPostField.Vector[] transform =
            {
                l => ref l.parameters0, l => ref l.parameters1, l => ref l.parameters2, l => ref l.parameters3,
                l => ref l.parameters4, l => ref l.parameters5, l => ref l.parameters6, l => ref l.parameters7
            };
            HoPostField.Vector[] ranks = { l => ref l.parameters8, l => ref l.parameters9 };
            var list = new List<HoPostField> { Tint, TintAlpha };
            for (int i = 0; i < transform.Length; i++)
            {
                string slot = $"logo{i + 1}";
                var placement = transform[i];
                list.Add(new(slot + "Center", -1, 2, placement, Kind.Pair));
                list.Add(ClampedNumber(slot + "Size", .0001f, 2, l => ref placement(l).z));
                list.Add(new(slot + "Opacity", 0, 1, placement, Kind.Number, 3));
                list.Add(new(slot + "Order", 0, 7, ranks[i / 4], Kind.Step, i % 4));
            }
            return list.ToArray();
        }
    }
}
