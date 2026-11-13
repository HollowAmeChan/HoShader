using UnityEngine;

namespace HoShader.ZMDURP
{
    /// <summary>Feeds an animated head coordinate frame to face SDF materials.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class EndfieldHeadBasis : MonoBehaviour
    {
        public Transform head;
        public Vector3 localForward = Vector3.forward;
        public Vector3 localUp = Vector3.up;
        public Renderer[] targetRenderers;
        private MaterialPropertyBlock block;
        private static readonly int Forward = Shader.PropertyToID("_HeadForward");
        private static readonly int Right = Shader.PropertyToID("_HeadRight");
        private static readonly int Up = Shader.PropertyToID("_HeadUp");

        private void OnEnable() { RefreshRenderers(); Apply(); }
        private void OnValidate() { Apply(); }
        private void LateUpdate() { Apply(); }
        /// <summary>Call in the bind pose, before sampling animation. Assumes the character faces its root's +Z.</summary>
        [ContextMenu("Calibrate head axes from character root")]
        public void CalibrateFromRoot()
        {
            if (head == null) return;
            localForward = head.InverseTransformDirection(transform.forward).normalized;
            localUp = head.InverseTransformDirection(transform.up).normalized;
            Apply();
        }
        public void RefreshRenderers() { targetRenderers = GetComponentsInChildren<Renderer>(true); }
        public void Apply()
        {
            Transform basis = head != null ? head : transform;
            Vector3 f = basis.TransformDirection(localForward).normalized;
            Vector3 u = basis.TransformDirection(localUp).normalized;
            if (f.sqrMagnitude < 0.5f || Vector3.Cross(u, f).sqrMagnitude < 0.0001f) return;
            Vector3 r = Vector3.Cross(u, f).normalized;
            u = Vector3.Cross(f, r).normalized;
            if (targetRenderers == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            foreach (Renderer target in targetRenderers)
            {
                if (target == null) continue;
                target.GetPropertyBlock(block);
                block.SetVector(Forward, f); block.SetVector(Right, r); block.SetVector(Up, u);
                target.SetPropertyBlock(block);
            }
        }
    }
}
