using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoShader.SkinStylizedURP
{
    /// <summary>Publishes an explicitly assigned animated head frame to the face renderers.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    [AddComponentMenu("Rendering/Ho Skin Face Frame")]
    public sealed class SkinFaceFrame : MonoBehaviour
    {
        private static readonly int HeadRightId = Shader.PropertyToID("_SkinFaceHeadRight");
        private static readonly int HeadUpId = Shader.PropertyToID("_SkinFaceHeadUp");
        private static readonly int HeadForwardId = Shader.PropertyToID("_SkinFaceHeadForward");

        [SerializeField] private Transform head;
        [SerializeField] private Vector3 localForward = Vector3.forward;
        [SerializeField] private Vector3 localUp = Vector3.up;
        [SerializeField] private Renderer[] targetRenderers = Array.Empty<Renderer>();

        private HashSet<Renderer> boundRenderers = new();
        private HashSet<Renderer> currentRenderers = new();
        private readonly List<Material> sharedMaterials = new();
        private MaterialPropertyBlock block;

        public void Configure(Transform headTransform, params Renderer[] renderers)
        {
            head = headTransform;
            targetRenderers = renderers ?? Array.Empty<Renderer>();
            Refresh();
        }

        private void OnEnable() => Refresh();
        private void LateUpdate() => Refresh();
        private void OnDisable() => ClearBoundRenderers();

        public void Refresh()
        {
            if (!isActiveAndEnabled || !TryGetBasis(out Vector3 right, out Vector3 up, out Vector3 forward))
            {
                ClearBoundRenderers();
                return;
            }

            Vector4 validForward = new Vector4(forward.x, forward.y, forward.z, 1.0f);
            foreach (Renderer target in targetRenderers)
            {
                if (target != null && currentRenderers.Add(target))
                    Publish(target, right, up, validForward);
            }

            foreach (Renderer target in boundRenderers)
            {
                if (target != null && !currentRenderers.Contains(target))
                    Publish(target, Vector4.zero, Vector4.zero, Vector4.zero);
            }

            (boundRenderers, currentRenderers) = (currentRenderers, boundRenderers);
            currentRenderers.Clear();
        }

        private bool TryGetBasis(out Vector3 right, out Vector3 up, out Vector3 forward)
        {
            right = up = forward = Vector3.zero;
            if (head == null)
                return false;

            forward = head.TransformDirection(localForward).normalized;
            Vector3 candidateUp = head.TransformDirection(localUp).normalized;
            right = Vector3.Cross(candidateUp, forward);
            if (!(forward.sqrMagnitude > 0.5f && right.sqrMagnitude > 1e-6f))
                return false;

            right.Normalize();
            up = Vector3.Cross(forward, right);
            return true;
        }

        private void ClearBoundRenderers()
        {
            foreach (Renderer target in boundRenderers)
            {
                if (target != null)
                    Publish(target, Vector4.zero, Vector4.zero, Vector4.zero);
            }

            boundRenderers.Clear();
        }

        private void Publish(Renderer target, Vector4 right, Vector4 up, Vector4 forward)
        {
            block ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            if (forward.w > 0.0f || block.HasVector(HeadForwardId))
            {
                SetFrame(right, up, forward);
                target.SetPropertyBlock(block);
            }

            // An existing per-material block takes precedence over the renderer block.
            target.GetSharedMaterials(sharedMaterials);
            for (int index = 0; index < sharedMaterials.Count; ++index)
            {
                target.GetPropertyBlock(block, index);
                if (block.isEmpty || (forward.w == 0.0f && !block.HasVector(HeadForwardId)))
                    continue;

                SetFrame(right, up, forward);
                target.SetPropertyBlock(block, index);
            }
        }

        private void SetFrame(Vector4 right, Vector4 up, Vector4 forward)
        {
            block.SetVector(HeadRightId, right);
            block.SetVector(HeadUpId, up);
            block.SetVector(HeadForwardId, forward);
        }
    }
}
