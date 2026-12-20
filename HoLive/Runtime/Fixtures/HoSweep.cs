using System;
using UnityEngine;

namespace HoLive.Fixtures
{
    public enum HoAim { Fixed, Crossing, Fan, Parallel, Orbit, Audience, Follow }

    [Serializable]
    public struct HoSweep
    {
        public HoAim aim;
        public Vector3 center;
        public Vector3 radius;
        [Min(.01f)] public float period;
        public float phase;
        public float spread;

        /// <summary>Absolute beat evaluation in the stage coordinate system. Across is -1..1, left to right.</summary>
        public Vector3 Evaluate(in HoLiveTime time, float across, float phaseOffset = 0)
        {
            float angle = time.Phase(period, phase + phaseOffset) * Mathf.PI * 2;
            float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            var target = center;
            switch (aim)
            {
                case HoAim.Crossing:
                    target.x += across * (spread + radius.x * sin);
                    target.y += radius.y * cos;
                    target.z += radius.z * sin;
                    break;
                case HoAim.Fan:
                    target.x += across * (spread + radius.x * cos);
                    target.y += radius.y * sin;
                    target.z += radius.z;
                    break;
                case HoAim.Parallel:
                    target += new Vector3(across * spread + radius.x * sin, radius.y, radius.z);
                    break;
                case HoAim.Orbit:
                    target += new Vector3(across * spread + radius.x * cos, radius.y, radius.z * sin);
                    break;
                case HoAim.Audience:
                    target += new Vector3(across * (spread + radius.x * sin), radius.y * cos, radius.z);
                    break;
            }
            return target;
        }
    }
}
