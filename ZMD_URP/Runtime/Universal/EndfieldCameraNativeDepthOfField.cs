using UnityEngine;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Explicit current-camera adapter for the recovered 107–117 DoF
    /// arithmetic. Temporal reuse is deliberately reset on every frame until a
    /// genuine original-format motion/history producer is supplied.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    [AddComponentMenu("HoShader/Endfield/Camera Native Depth Of Field")]
    public sealed class EndfieldCameraNativeDepthOfField : MonoBehaviour
    {
        [Tooltip("Exact 160-byte original DoF profile. No generated focus values.")]
        public TextAsset capturedProfile160;
        [Tooltip("Optional provenance only; the adapter preserves all optical parameters and debug colors.")]
        [TextArea] public string sourceEvidence;
        [Tooltip("Explicit resolution adapter for cameras whose size is not a multiple of 64. Camera color and raw depth are resampled to aligned dimensions; this is not original-resolution pixel parity.")]
        public bool allowAlignedResolutionAdapter;
        [Tooltip("Optional explicit menu-camera adapter. Changes only the far transition distances; the captured radius/kernel parameters stay unchanged.")]
        public bool adaptFarRangeToSubject;
        public Transform subject;
        [Min(0)] public float subjectSharpPadding = .25f;
        [Min(.1f)] public float farTransitionLength = 11f;
        public bool visualEnabled = true;

        public int LastCameraInstanceId { get; internal set; }
        public int LastFrame { get; internal set; } = -1;
        public int LastDispatches { get; internal set; }
        public int LastWidth { get; internal set; }
        public int LastHeight { get; internal set; }
        public bool LastUsedResolutionAdapter { get; internal set; }
        public float LastFarStart { get; internal set; }
        public float LastFarEnd { get; internal set; }
        public bool TemporalReuseEnabled => false;
        public string LastStatus { get; internal set; } = "Not rendered.";
    }
}
