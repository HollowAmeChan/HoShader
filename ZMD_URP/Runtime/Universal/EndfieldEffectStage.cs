using UnityEngine;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Explicit camera opt-in for source-backed effect color.
    /// Material/particle/attachment validation belongs to the local importer;
    /// this component does not enable or manufacture effect objects.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class EndfieldEffectStage : MonoBehaviour
    {
        public bool visualEnabled;
        [Tooltip("Opt in to source-qualified Refract materials. Viewer order is VFXBase -> private HDR snapshot -> Refract; original cross-family ordering is unverified.")]
        public bool refractionEnabled;
        [Tooltip("Draw source materials with _RenderTransparentAfterDOF=0 after ordinary transparency and before native DoF.")]
        public bool beforeDoFEnabled = true;
        [Tooltip("Draw source materials with _RenderTransparentAfterDOF=1 after native DoF and before display.")]
        public bool afterDoFEnabled = true;
        public LayerMask layerMask = -1;
        [TextArea] public string stageEvidence;
        public int LastExecutedFrame { get; internal set; } = -1;
        public int LastExecutedCameraInstanceId { get; internal set; }
        public int ExecutedRenderCount { get; internal set; }
        public string LastStatus { get; internal set; } = "Not rendered.";
        public int BeforeDoFLastExecutedFrame { get; internal set; } = -1;
        public int BeforeDoFLastExecutedCameraInstanceId { get; internal set; }
        public int BeforeDoFExecutedRenderCount { get; internal set; }
        public string BeforeDoFLastStatus { get; internal set; } = "Not rendered.";
        public int AfterDoFLastExecutedFrame { get; internal set; } = -1;
        public int AfterDoFLastExecutedCameraInstanceId { get; internal set; }
        public int AfterDoFExecutedRenderCount { get; internal set; }
        public string AfterDoFLastStatus { get; internal set; } = "Not rendered.";
        public int RefractionLastExecutedFrame { get; internal set; } = -1;
        public int RefractionLastExecutedCameraInstanceId { get; internal set; }
        public int RefractionExecutedRenderCount { get; internal set; }
        public int RefractionSnapshotExecutedRenderCount { get; internal set; }
        public int RefractionSnapshotWidth { get; internal set; }
        public int RefractionSnapshotHeight { get; internal set; }
        public string RefractionSnapshotFormat { get; internal set; } = "None";
        public string RefractionLastStatus { get; internal set; } = "Refraction disabled.";
        public int RefractionBeforeDoFLastExecutedFrame { get; internal set; } = -1;
        public int RefractionBeforeDoFLastExecutedCameraInstanceId { get; internal set; }
        public int RefractionBeforeDoFExecutedRenderCount { get; internal set; }
        public string RefractionBeforeDoFLastStatus { get; internal set; } = "Refraction disabled.";
        public int RefractionAfterDoFLastExecutedFrame { get; internal set; } = -1;
        public int RefractionAfterDoFLastExecutedCameraInstanceId { get; internal set; }
        public int RefractionAfterDoFExecutedRenderCount { get; internal set; }
        public string RefractionAfterDoFLastStatus { get; internal set; } = "Refraction disabled.";

        internal bool IsStageEnabled(bool afterDoF) => isActiveAndEnabled && visualEnabled
            && !string.IsNullOrWhiteSpace(stageEvidence) && (afterDoF ? afterDoFEnabled : beforeDoFEnabled);

        internal bool IsRefractionStageEnabled(bool afterDoF) => refractionEnabled && IsStageEnabled(afterDoF);

        internal void SetRefractionStageStatus(bool afterDoF, string status)
        {
            RefractionLastStatus = status;
            if (afterDoF) RefractionAfterDoFLastStatus = status;
            else RefractionBeforeDoFLastStatus = status;
        }

        // Counts completed snapshot-consuming stage passes, not renderer draws.
        // Existing VFXBase execution counters deliberately retain their meaning.
        internal void RecordRefractionExecution(bool afterDoF, int frame, int camera,
            int width, int height, string format)
        {
            RefractionLastExecutedFrame = frame;
            RefractionLastExecutedCameraInstanceId = camera;
            RefractionExecutedRenderCount++;
            RefractionSnapshotExecutedRenderCount++;
            RefractionSnapshotWidth = width;
            RefractionSnapshotHeight = height;
            RefractionSnapshotFormat = format;
            if (afterDoF)
            {
                RefractionAfterDoFLastExecutedFrame = frame;
                RefractionAfterDoFLastExecutedCameraInstanceId = camera;
                RefractionAfterDoFExecutedRenderCount++;
            }
            else
            {
                RefractionBeforeDoFLastExecutedFrame = frame;
                RefractionBeforeDoFLastExecutedCameraInstanceId = camera;
                RefractionBeforeDoFExecutedRenderCount++;
            }
        }

        internal void SetStageStatus(bool afterDoF, string status)
        {
            LastStatus = status;
            if (afterDoF) AfterDoFLastStatus = status;
            else BeforeDoFLastStatus = status;
        }

        internal void RecordExecution(bool afterDoF, int frame, int camera)
        {
            LastExecutedFrame = frame; LastExecutedCameraInstanceId = camera; ExecutedRenderCount++;
            if (afterDoF)
            {
                AfterDoFLastExecutedFrame = frame; AfterDoFLastExecutedCameraInstanceId = camera; AfterDoFExecutedRenderCount++;
            }
            else
            {
                BeforeDoFLastExecutedFrame = frame; BeforeDoFLastExecutedCameraInstanceId = camera; BeforeDoFExecutedRenderCount++;
            }
        }
    }
}
