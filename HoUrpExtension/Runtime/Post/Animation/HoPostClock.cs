using System;
using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    // Frozen with the draw. Only the small epoch token survives in the held-frame cache.
    internal readonly struct HoPostClock
    {
        internal readonly object epoch;
        internal readonly double seconds, frameDuration;
        internal bool Bound => epoch != null;

        internal HoPostClock(object epoch, double seconds, double frameDuration = 0)
        {
            this.epoch = epoch;
            this.seconds = seconds;
            this.frameDuration = frameDuration;
        }

        internal static double Snap(double value)
        {
            double nearest = Math.Round(value);
            return Math.Abs(nearest - value) <= Math.Abs(value) * 1e-15 ? nearest : value;
        }

        internal double Bucket(int fps) => Math.Floor(Snap(seconds * fps));

        // Supply common noise frame indices from the double-precision clock. A zero
        // vector (including a fresh material) always means Unity's own shader time.
        internal Vector4 ShaderValue => Bound
            ? new Vector4((float)seconds, (float)Bucket(24), (float)Bucket(30), (float)Bucket(60) + 1)
            : default;

        internal static bool UsesShaderTime(HoPostEffect effect) => effect is
            HoPostEffect.Distortion or HoPostEffect.DitheringCustom or HoPostEffect.FilmBreathGateWeave or
            HoPostEffect.GlitchArt or HoPostEffect.GrainCustom or HoPostEffect.Particle or HoPostEffect.SkyGodRays or
            HoPostEffect.RGBSplit or HoPostEffect.SpeedLines or HoPostEffect.Tube or HoPostEffect.VHS or HoPostEffect.Weather;
    }
}
