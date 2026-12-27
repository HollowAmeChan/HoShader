using UnityEngine;
using HoUrpExtension.VolumeLight;

namespace HoLive.Fixtures
{
    /// <summary>Bit zero is cell zero. A zero mix retains the unmodified lamp color.</summary>
    [System.Serializable]
    public struct HoLensCells
    {
        public const int MaxCount = 25;
        public const int MaxMask = (1 << MaxCount) - 1;
        public int onMask, alternateMask;
        [ColorUsage(false,true)] public Color alternate;
        [Range(0,1)] public float mix;

        public HoLensCells(int onMask, int alternateMask, Color alternate, float mix=1)
        {
            this.onMask=onMask;
            this.alternateMask=alternateMask;
            this.alternate=alternate;
            this.mix=Mathf.Clamp01(mix);
        }

        /// <summary>Rotate both bitmaps by an integral number of cells, including negative offsets.</summary>
        public HoLensCells Shift(int count,int steps)
        {
            if(count<1||count>MaxCount) throw new System.ArgumentOutOfRangeException(nameof(count));
            int mask=(1<<count)-1, k=(steps%count+count)%count;
            int Rotate(int v)
            {
                v&=mask;
                return ((v<<k)|(v>>(count-k)))&mask;
            }
            return new HoLensCells(Rotate(onMask),Rotate(alternateMask),alternate,mix);
        }

        internal Vector4 Data(int count)
        {
            if(mix<=0)return Vector4.zero;
            int mask=(1<<Mathf.Min(count,24))-1;
            return new Vector4(count,onMask&mask,alternateMask&mask,Mathf.Clamp01(mix));
        }

        internal Vector4 HighBits => mix > 0
            ? new Vector4((onMask & MaxMask) >> 24, (alternateMask & MaxMask) >> 24, 0, 0)
            : Vector4.zero;
    }

    /// <summary>One addressable fixture. Intensity units are Unity Light, Ho source gain and HDR emission respectively.</summary>
    [System.Serializable]
    public struct HoFixtureState
    {
        [ColorUsage(false,true)] public Color color;
        [Min(0)] public float lightPower, beamPower, lensPower;
        [Range(1, 170)] public float angle;
        [Range(0, 1)] public float core;
        [Range(0, 170)] public float airAngle;
        public bool stabilize;
        public HoLensCells cells;
        public Texture cookie;
        public float roll;
        public static HoFixtureState Default => new HoFixtureState
        {
            color = Color.white, lightPower = 38, beamPower = 340, lensPower = 4,
            angle = 9, core = .67f, stabilize = true
        };
    }

    [DisallowMultipleComponent, AddComponentMenu("HoLive/Fixture")]
    public sealed class HoFixture : MonoBehaviour
    {
        [Tooltip("Stable show address. A group can contain more than one address.")]
        public string address;
        public HoFixtureModel model;
        public Transform pan, tilt, emitter;
        public Renderer lens;
        [Tooltip("Optional. A lens-only instance has no Unity Light or volume source.")]
        public Light lamp;
        public HoVolumeLightSource volume;
        [System.NonSerialized] internal HoFixtureAperture aperture;
        public bool applyOnEnable = true;
        public HoFixtureState initial = HoFixtureState.Default;
        public Vector2 initialPanTilt;
        public int CellCount => model switch {
            HoFixtureModel.Wash=>19, HoFixtureModel.Strip=>12, HoFixtureModel.Blinder=>4,
            HoFixtureModel.Par7=>7, HoFixtureModel.Duo=>2, HoFixtureModel.Mini9=>9,
            HoFixtureModel.Matrix25=>25, HoFixtureModel.TwinBar=>24, HoFixtureModel.Strobe=>8,
            HoFixtureModel.Foot5=>5, HoFixtureModel.PixelTube=>16,
            HoFixtureModel.Bank8 or HoFixtureModel.Marquee8=>8,
            HoFixtureModel.Halo12=>12, HoFixtureModel.Petal7=>7, _=>1
        };
        public HoFixtureState LastState { get; private set; }
        public Vector2 PanTilt { get; private set; }

        MaterialPropertyBlock block;
        static readonly int CellMap = Shader.PropertyToID("_CellMap");
        static readonly int CellMapHigh = Shader.PropertyToID("_CellMapHigh");
        static readonly int CellColor = Shader.PropertyToID("_CellColor");
        static readonly int Gain = Shader.PropertyToID("_Intensity");
        static readonly int Tint = Shader.PropertyToID("_BaseColor");
        static readonly int Seconds = Shader.PropertyToID("_Seconds");
        static readonly int Tempo = Shader.PropertyToID("_Tempo");
        static readonly int External = Shader.PropertyToID("_ExternalTime");

        void OnEnable()
        {
            if (applyOnEnable)
            {
                Aim(initialPanTilt.x, initialPanTilt.y);
                Apply(initial, new HoLiveTime(0));
            }
        }

        void OnDisable()
        {
            // Reloads, Play Mode teardown and deactivating a parent also invoke OnDisable.
            // Only an explicit component toggle leaves its children running in the scene.
            if (!enabled && Application.IsPlaying(gameObject) && gameObject.activeInHierarchy)
                Blackout();
        }

        /// <summary>Positive tilt is up relative to the base, even when hung upside down.</summary>
        public void Aim(float panDegrees, float tiltDegrees)
        {
            if (!pan || !tilt) return;
            PanTilt = new Vector2(panDegrees, Mathf.Clamp(tiltDegrees, -90f, 90f));
            pan.localRotation = Quaternion.AngleAxis(PanTilt.x, Vector3.up);
            tilt.localRotation = Quaternion.AngleAxis(-PanTilt.y, Vector3.right);
            aperture?.Sync();
        }

        public void AimAt(Vector3 worldTarget)
        {
            if (!tilt) return;
            Vector3 local = Quaternion.Inverse(transform.rotation) * (worldTarget - tilt.position);
            if (local.sqrMagnitude < 1e-10f) return;
            float horizontal = new Vector2(local.x, local.z).magnitude;
            float yaw = horizontal < 1e-5f ? 0f : Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            Aim(yaw, Mathf.Atan2(local.y, horizontal) * Mathf.Rad2Deg);
        }

        /// <summary>Call after aiming. Rotating a gobo does not roll the physical yoke or head.</summary>
        public void Apply(in HoFixtureState state, in HoLiveTime time)
        {
            if (!enabled) { Blackout(); return; }
            LastState = state;
            if (emitter) emitter.localRotation = Quaternion.AngleAxis(state.roll, Vector3.forward);
            bool active = lamp && state.lightPower > .0001f;
            if (lamp)
            {
                lamp.enabled = active;
                lamp.color = state.color;
                lamp.intensity = Mathf.Max(0, state.lightPower);
                lamp.spotAngle = Mathf.Clamp(state.angle, 2.6f, 170);
                lamp.innerSpotAngle = lamp.spotAngle * Mathf.Clamp01(state.core);
                if (lamp.cookie != state.cookie) lamp.cookie = state.cookie;
            }
            if (volume)
            {
                aperture?.Sync();
                volume.enabled = active && state.beamPower > .0001f;
                volume.stabilizeBeam = state.stabilize;
                volume.beamAngle = Mathf.Clamp(state.airAngle, 0, 170);
                volume.intensity = Mathf.Max(0, state.beamPower);
            }
            PaintLens(state.color,state.lensPower,time,state.cells);
        }

        /// <summary>Write just the optical face. Does not add, move or turn on an underlying Light.</summary>
        public void PaintLens(Color color,float gain,in HoLiveTime time,HoLensCells cells=default)
        {
            if(!enabled){Blackout();return;}
            if(!lens)return;
            block ??= new MaterialPropertyBlock();
            lens.GetPropertyBlock(block);
            block.SetVector(CellMap,cells.Data(CellCount));
            if(CellCount>24)block.SetVector(CellMapHigh,cells.HighBits);
            if(cells.mix>0)block.SetColor(CellColor,cells.alternate);
            Write(block,color,gain,time);
            lens.SetPropertyBlock(block);
        }

        public static void Paint(Renderer surface, ref MaterialPropertyBlock props, Color color, float gain, in HoLiveTime time)
        {
            if (!surface) return;
            props ??= new MaterialPropertyBlock();
            surface.GetPropertyBlock(props);
            Write(props,color,gain,time);
            surface.SetPropertyBlock(props);
        }

        static void Write(MaterialPropertyBlock props,Color color,float gain,in HoLiveTime time)
        {
            props.SetColor(Tint, color);
            props.SetFloat(Gain, Mathf.Max(0, gain));
            props.SetFloat(Seconds, (float)(time.Beat * 60.0 / time.Bpm));
            props.SetFloat(Tempo, time.Bpm);
            props.SetFloat(External, 1);
        }

        public void Blackout()
        {
            var s = LastState;
            s.lightPower = s.beamPower = s.lensPower = 0;
            LastState = s;
            if (lamp)
            {
                if (lamp.enabled) lamp.enabled = false;
                if (lamp.intensity != 0) lamp.intensity = 0;
            }
            if (volume)
            {
                if (volume.enabled) volume.enabled = false;
                volume.intensity = 0;
            }
            if (!lens) return;
            block ??= new MaterialPropertyBlock();
            lens.GetPropertyBlock(block);
            if (block.HasFloat(Gain) && block.GetFloat(Gain) == 0) return;
            block.SetFloat(Gain, 0);
            lens.SetPropertyBlock(block);
        }
    }
}
