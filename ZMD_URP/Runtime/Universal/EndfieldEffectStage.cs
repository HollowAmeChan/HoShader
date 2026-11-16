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
        public LayerMask layerMask = -1;
        [TextArea] public string stageEvidence;
        public int LastExecutedFrame { get; internal set; } = -1;
        public int LastExecutedCameraInstanceId { get; internal set; }
        public string LastStatus { get; internal set; } = "Not rendered.";
    }
}
