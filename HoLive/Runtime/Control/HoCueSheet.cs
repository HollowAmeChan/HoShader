using System;
using System.Collections.Generic;
using UnityEngine;
using HoLive.Audience;
using HoLive.Fixtures;

namespace HoLive.Control
{
    /// <summary>JSON input at the boundary. All strings are resolved once on load, never in the render loop.</summary>
    [Serializable]
    public sealed class HoCueSheet
    {
        public int version = 1;
        public float fps = 30, bpm = 120;
        public float beatZero;
        public HoChannel[] channels = Array.Empty<HoChannel>();

        public static HoCueSheet Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("Empty HoLive cue sheet.");
            var data = JsonUtility.FromJson<HoCueSheet>(json) ?? throw new FormatException("No cue sheet.");
            data.Validate();
            return data;
        }

        public void Validate()
        {
            if (version != 1 || !float.IsFinite(fps) || !float.IsFinite(bpm) || !float.IsFinite(beatZero)
                || fps <= 0 || bpm <= 0 || channels == null || channels.Length == 0)
                throw new FormatException("HoLive expects version 1, positive fps/bpm, beatZero and at least one channel.");
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var track in channels)
            {
                if (track == null || string.IsNullOrWhiteSpace(track.group) || !used.Add(track.group))
                    throw new FormatException("Missing or duplicate channel " + track?.group);
                if (track.keys == null || track.keys.Length == 0 || track.keys[0] == null || track.keys[0].frame != 0)
                    throw new FormatException("Frame zero is required for " + track.group);
                for (int i = 0; i < track.keys.Length; i++)
                {
                    var cue = track.keys[i] ?? throw new FormatException("Null key in " + track.group);
                    if (i > 0 && (cue.frame <= track.keys[i-1].frame || cue.frame - track.keys[i-1].frame < track.keys[i-1].fade))
                        throw new FormatException("Out of order or overlapping fade in " + track.group + " at frame " + cue.frame);
                    cue.Resolve(track.group);
                }
            }
        }
    }

    [Serializable]
    public sealed class HoChannel
    {
        public string group;
        // Optional ordered addresses. A sheet either addresses all channels or uses authored groups.
        public string[] fixtures = Array.Empty<string>();
        public string[] audience = Array.Empty<string>();
        public HoKey[] keys;

        internal bool Addressed => fixtures?.Length > 0 || audience?.Length > 0;

        internal void Span(double position, out HoKey a, out HoKey b, out float fraction)
        {
            int lo=0, hi=keys.Length;
            while (lo+1 < hi)
            {
                int m=(lo+hi)>>1;
                if (keys[m].frame <= position + 1e-5) lo=m; else hi=m;
            }
            b=keys[lo];
            a=keys[Math.Max(0,lo-1)];
            fraction = lo==0 || b.fade == 0 ? 1 : Mathf.SmoothStep(0,1,(float)((position-b.frame)/b.fade));
            // A completed key must no longer depend on its predecessor's target or assets.
            if (fraction >= 1) a=b;
        }
    }

    [Serializable]
    public sealed class HoKey
    {
        public int frame;
        public int fade;
        public string aim="Fixed", call="Sway";
        public string primary="#38DAFF", secondary="#FFC05B";
        public Vector3 center, radius;
        public float period=4, phase, spread, stagger;
        public float intensity=1, surface=38, air=350, lens=3, angle=10, inner=.66f, airAngle;
        public float pulse, chase, roll, spin;
        public int gobo=-1;
        public int cellMask=-1,cellAlt;
        public string cellColor="#FFFFFF";
        public float cellStep,cellMix=1;
        [NonSerialized] internal Color cellTint;
        public bool stabilize=true;
        public float audience=2, motion=1, sync=.7f, alternate=.18f, seatWave=.6f, rowWave=.15f;

        [NonSerialized] internal HoAim aimType;
        [NonSerialized] internal HoCall callType;
        [NonSerialized] internal Color tintA, tintB;

        internal void Resolve(string group)
        {
            if (frame < 0 || fade < 0 || (frame==0 && fade!=0) || gobo < -1 ||
                !Enum.TryParse(aim,true,out aimType) || !Enum.IsDefined(typeof(HoAim),aimType) ||
                !Enum.TryParse(call,true,out callType) || !Enum.IsDefined(typeof(HoCall),callType) ||
                !ColorUtility.TryParseHtmlString(cellColor, out cellTint) ||
                !ColorUtility.TryParseHtmlString(primary, out tintA) || !ColorUtility.TryParseHtmlString(secondary, out tintB))
                throw new FormatException("Bad time, mode, gobo or color for " + group + " at " + frame);
            if (cellMask< -1 || cellMask>HoLensCells.MaxMask || cellAlt<0 || cellAlt>HoLensCells.MaxMask ||
                !(cellMix>=0 && cellMix<=1) || !float.IsFinite(cellStep) ||
                !(angle>=1 && angle<=170) || !(airAngle>=0 && airAngle<=170) || period < .05f ||
                surface<0 || air<0 || lens<0 || audience<0 || intensity<0 ||
                inner<0 || inner>1 || alternate<0 || alternate>1 || pulse<0 || pulse>1 || chase<0 || chase>1 ||
                sync<0 || sync>1 || motion<0 || motion>2)
                throw new FormatException("Out of range parameter for " + group + " at " + frame);
            foreach(float v in new[] {center.x,center.y,center.z,radius.x,radius.y,radius.z,period,phase,spread,stagger,
                intensity,surface,air,lens,angle,inner,airAngle,pulse,chase,roll,spin,audience,motion,sync,alternate,seatWave,rowWave})
                if (!float.IsFinite(v)) throw new FormatException("Non-finite control in " + group + " at " + frame);
            cellTint=cellTint.linear;
            tintA = tintA.linear;
            tintB = tintB.linear;
        }

        internal Vector3 Target(in HoLiveTime clock, Transform basis, Transform follow, float across, float t)
        {
            if (aimType == HoAim.Follow) return follow.position + basis.rotation * center;
            var sweep = new HoSweep { aim=aimType, center=center, radius=radius, period=period, spread=spread, phase=phase };
            return basis.TransformPoint(sweep.Evaluate(clock,across,stagger*t));
        }

        internal Color ColorAt(float t) => Color.Lerp(tintA,tintB,t);

        internal float Gain(in HoLiveTime clock, float t)
        {
            float cycle = clock.Phase(period,phase - t);
            float gate = Mathf.Pow(Mathf.Clamp01(.5f+.5f*Mathf.Cos(cycle * 2 * Mathf.PI)), 4);
            return intensity * clock.Pulse(pulse, 5, phase) * Mathf.Lerp(1, gate, chase);
        }

        internal float Spin(in HoLiveTime time) => roll + (float)(time.Beat * spin % 360.0);
    }
}
