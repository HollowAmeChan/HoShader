using System;
using UnityEngine;

namespace HoLive
{
    /// <summary>Random-access concert clock. No accumulated delta or global time dependency.</summary>
    public readonly struct HoLiveTime
    {
        public readonly double Seconds;
        public readonly double Beat;
        public readonly float Bpm;
        public readonly int Frame;

        public HoLiveTime(double seconds, float bpm = 120f, double beatZero = 0, float fps = 30f)
        {
            if (!double.IsFinite(seconds) || !double.IsFinite(beatZero) || !float.IsFinite(bpm) ||
                !float.IsFinite(fps) || bpm <= 0 || fps <= 0)
                throw new ArgumentOutOfRangeException(nameof(seconds), "Clock needs finite, positive rates and finite times.");
            Seconds = seconds;
            Bpm = bpm;
            Beat = (seconds - beatZero) * bpm / 60.0;
            double frame = Math.Floor(seconds * fps + .0005);
            if (!double.IsFinite(Beat) || frame < int.MinValue || frame > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(seconds), "Time exceeds the supported beat or frame range.");
            Frame = (int)frame;
        }

        public float Phase(float beats = 1, float offset = 0)
        {
            double p = Beat / Math.Max(.001f, beats) + offset;
            return (float)(p - Math.Floor(p));
        }

        public float Pulse(float amount, float sharpness = 5, float offset = 0)
        {
            float wave = Mathf.Clamp01(.5f + .5f * Mathf.Cos(Phase(1, offset) * (2 * Mathf.PI)));
            return Mathf.Lerp(1, Mathf.Pow(wave, Mathf.Max(.01f, sharpness)), amount);
        }
    }
}
