using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoLive.Audience
{
    [Serializable]
    public struct HoAudienceLayout
    {
        [Range(1, 160)] public int columns;
        [Range(1, 60)] public int rows;
        [Min(.38f)] public float spacing;
        [Min(.45f)] public float rowDepth;
        [Min(0)] public float step;
        [Tooltip("Metres to the centre of an arc facing +Z. Zero is a straight row.")]
        [Min(0)] public float radius;
        [Min(0)] public int aisleEvery;
        [Min(0)] public float aisleWidth;
        [Range(0,1)] public float occupancy;
        [Range(0,1)] public float doubleSticks;
        public int seed;
        public bool distant;
        public static HoAudienceLayout Default => new HoAudienceLayout
        {
            columns = 16, rows = 6, spacing = .6f, rowDepth = .81f, step = .26f, occupancy = .935f,
            doubleSticks = .31f, aisleEvery = 8, aisleWidth = .82f, seed = 311
        };
    }

    public enum HoCall { Still, Sway, Pump, Wave, Jump }

    [Serializable]
    public struct HoAudienceState
    {
        [ColorUsage(false, true)] public Color primary, secondary;
        public HoCall call;
        [Min(0)] public float intensity;
        [Range(0,2)] public float motion;
        [Range(0,1)] public float sync;
        [Range(0,1)] public float pulse;
        [Min(.05f)] public float beatsPerCycle;
        public float horizontalWave, rowWave, phase;
        [Range(0,1)] public float secondaryFraction;
        public static HoAudienceState Default => new HoAudienceState
        {
            primary = new Color(.035f,.52f,1), secondary = new Color(1,.63f,.17f),
            call = HoCall.Sway, intensity = 2.8f, motion = .82f, sync = .68f, pulse = .36f,
            beatsPerCycle = 2, horizontalWave = .43f, rowWave = .14f, secondaryFraction = .12f
        };
    }

    /// <summary>One batched section. Seat layout is rebuilt only on configuration changes.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("HoLive/Audience Section")]
    public sealed class HoAudienceSection : MonoBehaviour
    {
        public string address;
        public HoAudienceLayout layout = HoAudienceLayout.Default;
        public HoAudienceState initial = HoAudienceState.Default;
        public bool applyOnEnable = true;
        [Tooltip("Use an explicit shared material. The package's stock catalog supplies this material.")]
        public Material surface;
        [Tooltip("Optional mesh appearance. Leave empty for the standard audience. Call Rebuild after changing mesh data.")]
        public HoAudienceAppearance appearance;
        public int People { get; private set; }
        public int Sticks { get; private set; }
        public Mesh GeneratedMesh => generated;
        Mesh generated;
        MeshFilter filter;
        MeshRenderer target;
        MaterialPropertyBlock props;
        bool dirty, sampled, motionPending;
        int? firstMotionFrame;
        double lastTime;
        Vector4 lastPose, priorPose;
        Vector2 lastWaves, priorWaves;
        int lastSampleFrame;
        static readonly int Previous = Shader.PropertyToID("_HoPreviousPose");

        /// <summary>Break velocity continuity for an external clock discontinuity or a cut.</summary>
        public void ResetHistory() => sampled = false;

        static readonly int Primary = Shader.PropertyToID("_HoPrimary");
        static readonly int Secondary = Shader.PropertyToID("_HoSecondary");
        static readonly int Pulse = Shader.PropertyToID("_HoRhythm");
        static readonly int Shape = Shader.PropertyToID("_HoCall");
        static readonly int Waves = Shader.PropertyToID("_HoWaves");

        public static HoAudienceSection Create(Transform parent, string id, Vector3 position, Quaternion rotation,
            in HoAudienceLayout plan, Material material, int layer = 0) =>
            Create(parent, id, position, rotation, plan, material, layer, null);

        public static HoAudienceSection Create(Transform parent, string id, Vector3 position, Quaternion rotation,
            in HoAudienceLayout plan, Material material, int layer, HoAudienceAppearance appearance)
        {
            var go = new GameObject(id);
            go.SetActive(false);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            var section = go.AddComponent<HoAudienceSection>();
            section.address = id;
            section.layout = plan;
            section.surface = material;
            section.appearance = appearance;
            go.SetActive(true);
            return section;
        }

        void OnEnable()
        {
            Rebuild();
            if (applyOnEnable) Apply(initial, new HoLiveTime(0));
            RenderPipelineManager.beginContextRendering += BeforeRendering;
        }
        void OnValidate() => dirty = true;
        void Update()
        {
            if (!dirty) return;
            Rebuild();
            if (applyOnEnable) Apply(initial, new HoLiveTime(0));
        }

        /// <summary>Install a different mesh profile once, or pass null to restore the built-in body.</summary>
        public void SetAppearance(HoAudienceAppearance value)
        {
            if (appearance == value) return;
            appearance = value;
            if (isActiveAndEnabled) Rebuild();
            else dirty = true;
        }

        public void Rebuild()
        {
            dirty = false;
            sampled = false;
            motionPending = false;
            if (!target) target = GetComponent<MeshRenderer>();
            if (!filter) filter = GetComponent<MeshFilter>();
            ReleaseGenerated();
            if (!surface) return;
            if (appearance && !appearance.ResolveBody(layout.distant))
                Debug.LogWarning("HoLive: unreadable or invalid audience mesh. Using the standard audience.", this);
            generated = HoAudienceMesh.Build(layout, appearance, out int people, out int sticks);
            generated.hideFlags = HideFlags.HideAndDontSave;
            People = people; Sticks = sticks;
            filter.sharedMesh = generated;
            target.sharedMaterial = surface;
            target.receiveShadows = false;
            target.shadowCastingMode = ShadowCastingMode.Off;
            target.lightProbeUsage = LightProbeUsage.Off;
            target.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public void Apply(in HoAudienceState state, in HoLiveTime time)
        {
            if (!isActiveAndEnabled || !surface) return;
            if (dirty || !generated) Rebuild();
            props ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(props);
            props.SetColor(Primary, state.primary);
            props.SetColor(Secondary, state.secondary);
            float cycle = time.Phase(Mathf.Max(.05f, state.beatsPerCycle), state.phase);
            props.SetVector(Pulse, new Vector4(cycle, Mathf.Max(0,state.intensity), Mathf.Clamp01(state.sync), Mathf.Clamp01(state.pulse)));
            var pose = new Vector4((int)state.call, Mathf.Clamp(state.motion,0,2), Mathf.Clamp01(state.sync), cycle);
            var waves = new Vector2(state.horizontalWave, state.rowWave);
            // A complete pose is needed when a call, amplitude, sync or phase ramp changes.
            // A second evaluation of the same sample in one player frame must be idempotent.
            int frame = Time.frameCount;
            bool duplicate = sampled && (lastSampleFrame == frame || firstMotionFrame == frame) && lastTime == time.Seconds &&
                lastPose.Equals(pose) && lastWaves.Equals(waves);
            if (!duplicate)
            {
                bool adjacent = sampled && time.Seconds > lastTime && time.Seconds - lastTime <= .15;
                priorPose = adjacent ? lastPose : pose;
                priorWaves = adjacent ? lastWaves : waves;
                lastPose = pose;
                lastWaves = waves;
                lastTime = time.Seconds;
                lastSampleFrame = frame;
                sampled = true;
                motionPending = !priorPose.Equals(pose) || !priorWaves.Equals(waves);
                firstMotionFrame = null;
            }
            WritePose(Mathf.Clamp01(state.secondaryFraction));
        }

        void WritePose(float secondaryFraction)
        {
            props.SetVector(Shape, new Vector4(lastPose.x, lastPose.y, secondaryFraction, priorPose.w));
            props.SetVector(Previous, priorPose);
            props.SetVector(Waves, new Vector4(lastWaves.x, lastWaves.y, priorWaves.x, priorWaves.y));
            target.SetPropertyBlock(props);
        }

        // Pausing the director also stops Apply. Preserve motion for every camera in
        // the first rendered frame, even if an offline capture deferred its draw.
        // On a held frame clear only the pose delta, once, without advancing the clock.
        void BeforeRendering(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (!motionPending || cameras.Count == 0) return;
            int frame = Time.frameCount;
            firstMotionFrame ??= frame;
            if (firstMotionFrame == frame) return;
            motionPending = false;
            firstMotionFrame = null;
            priorPose = lastPose;
            priorWaves = lastWaves;
            if (!target || !generated) return;
            target.GetPropertyBlock(props);
            WritePose(props.GetVector(Shape).z);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginContextRendering -= BeforeRendering;
            motionPending = false;
            if (target) target.SetPropertyBlock(null);
            ReleaseGenerated();
        }

        void ReleaseGenerated()
        {
            if (generated)
            {
                if (filter && filter.sharedMesh == generated) filter.sharedMesh = null;
                if (Application.IsPlaying(gameObject)) Destroy(generated); else DestroyImmediate(generated);
            }
            generated = null; People = 0; Sticks = 0;
        }
    }
}
