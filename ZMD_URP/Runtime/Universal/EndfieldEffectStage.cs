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

        internal bool IsStageEnabled(bool afterDoF) => isActiveAndEnabled && visualEnabled
            && !string.IsNullOrWhiteSpace(stageEvidence) && (afterDoF ? afterDoFEnabled : beforeDoFEnabled);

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
