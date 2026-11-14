using System.Collections.Generic;
using UnityEngine;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Publishes an explicitly identified native Hair reference frame.
    /// It never infers a bone from a name, rootBone, or the first skin influence.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(10000)]
    public sealed class EndfieldHairReferenceFrame : MonoBehaviour
    {
        [Tooltip("Assign only after identifying the matrix used at the original GPU skinning-palette base. Null keeps the override disabled.")]
        public Transform referenceFrame;
        [Tooltip("Optional verified matrix mapping native frame coordinates into the assigned Transform's local coordinates. No calibration is inferred.")]
        public Matrix4x4 nativeToReference = Matrix4x4.identity;
        [Tooltip("Record the descriptor/capture evidence identifying this matrix. This field does not select a bone.")]
        public string sourceEvidence;
        public Renderer[] targetRenderers;

        public static readonly int EnabledId = Shader.PropertyToID("_HairNativeReferenceFrameEnabled");
        public static readonly int XId = Shader.PropertyToID("_HairNativeReferenceFrameX");
        public static readonly int YId = Shader.PropertyToID("_HairNativeReferenceFrameY");
        public static readonly int ZId = Shader.PropertyToID("_HairNativeReferenceFrameZ");
        private MaterialPropertyBlock block;
        private readonly HashSet<Renderer> previousTargets = new HashSet<Renderer>();
        private readonly HashSet<Renderer> currentTargets = new HashSet<Renderer>();

        private void OnEnable() { Apply(); }
        private void OnValidate() { if (isActiveAndEnabled) Apply(); }
        private void LateUpdate() { Apply(); }
        private void OnDisable() { ClearPublishedFrames(); }
        private void OnDestroy() { ClearPublishedFrames(); }

        public void Apply()
        {
            if (block == null) block = new MaterialPropertyBlock();
            if (!isActiveAndEnabled) { ClearPublishedFrames(); return; }
            currentTargets.Clear();
            if (targetRenderers != null)
                foreach (Renderer target in targetRenderers)
                    if (target != null) currentTargets.Add(target);
            foreach (Renderer target in previousTargets)
                if (target != null && !currentTargets.Contains(target)) ClearFrame(target, block);

            Matrix4x4 matrix = referenceFrame != null
                ? referenceFrame.localToWorldMatrix * nativeToReference : Matrix4x4.identity;
            bool publish = referenceFrame != null && IsValidFrame(matrix);
            foreach (Renderer target in currentTargets)
            {
                if (publish) PublishWorldFrame(target, matrix, block);
                else ClearFrame(target, block);
            }
            previousTargets.Clear();
            foreach (Renderer target in currentTargets) previousTargets.Add(target);
        }

        /// <summary>Explicit API for a producer that has recovered the actual native palette matrix.</summary>
        public static bool PublishWorldFrame(Renderer target, Matrix4x4 nativeToWorld,
            MaterialPropertyBlock scratch = null)
        {
            if (target == null) return false;
            if (!IsValidFrame(nativeToWorld))
            {
                ClearFrame(target, scratch);
                return false;
            }
            if (scratch == null) scratch = new MaterialPropertyBlock();
            Vector4 x = nativeToWorld.GetColumn(0), y = nativeToWorld.GetColumn(1), z = nativeToWorld.GetColumn(2);
            x.w = y.w = z.w = 0;
            // Preserve column lengths/handedness: native material math uses the
            // original matrix columns, not an orthonormalized guessed head frame.
            EndfieldPropertyBlocks.Modify(target, scratch, destination => {
                destination.SetVector(XId, x); destination.SetVector(YId, y); destination.SetVector(ZId, z);
                destination.SetFloat(EnabledId, 1);
            });
            return true;
        }

        public static void ClearFrame(Renderer target, MaterialPropertyBlock scratch = null)
        {
            if (target == null) return;
            if (scratch == null) scratch = new MaterialPropertyBlock();
            EndfieldPropertyBlocks.Modify(target, scratch, destination => destination.SetFloat(EnabledId, 0));
        }

        public static bool IsValidFrame(Matrix4x4 matrix)
        {
            Vector3 x = matrix.GetColumn(0), y = matrix.GetColumn(1), z = matrix.GetColumn(2);
            float determinant = Vector3.Dot(x, Vector3.Cross(y, z));
            return IsFinite(x) && IsFinite(y) && IsFinite(z)
                && !float.IsNaN(determinant) && !float.IsInfinity(determinant)
                && Mathf.Abs(determinant) > 1e-8f;
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x)
                && !float.IsNaN(value.y) && !float.IsInfinity(value.y)
                && !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }

        private void ClearPublishedFrames()
        {
            if (block == null) block = new MaterialPropertyBlock();
            foreach (Renderer target in previousTargets) ClearFrame(target, block);
            previousTargets.Clear();
        }
    }
}
