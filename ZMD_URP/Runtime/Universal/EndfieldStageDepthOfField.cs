using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>
    /// Keeps the complete displayed character inside the sharp range of URP's
    /// far-only Gaussian depth of field as the menu camera moves. This is the
    /// scene's URP display adapter, not a claim of native107-117 equivalence.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    [AddComponentMenu("HoShader/Endfield/Stage Depth of Field")]
    public sealed class EndfieldStageDepthOfField : MonoBehaviour
    {
        [Tooltip("Only this volume is changed. Its profile must contain Depth Of Field.")]
        public Volume stageVolume;
        [Tooltip("The displayed character root, excluding the menu stage.")]
        public Transform subject;
        [Min(0f)] public float sharpPadding = 0.25f;
        [Min(0.1f)] public float backgroundTransition = 4f;
        [Range(0.5f, 1.5f)] public float maximumRadius = 0.65f;

        public float LastSharpEnd { get; private set; }
        public float LastBlurEnd { get; private set; }

        Camera targetCamera;
        Transform cachedSubject;
        Renderer[] subjectRenderers;

        void OnEnable()
        {
            targetCamera = GetComponent<Camera>();
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            Apply();
        }

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        void LateUpdate() => Apply();
        void OnValidate() => Apply();

        void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == targetCamera) Apply();
        }

        /// <summary>Also callable before an explicit offscreen render request.</summary>
        public void Apply()
        {
            if (targetCamera == null) targetCamera = GetComponent<Camera>();
            if (targetCamera == null || stageVolume == null || subject == null) return;
            var profile = Application.isPlaying ? stageVolume.profile : stageVolume.sharedProfile;
            if (profile == null || !profile.TryGet<DepthOfField>(out var depthOfField)) return;
            if (cachedSubject != subject || subjectRenderers == null)
            {
                cachedSubject = subject;
                subjectRenderers = subject.GetComponentsInChildren<Renderer>(true);
            }

            Vector3 forward = targetCamera.transform.forward;
            Vector3 origin = targetCamera.transform.position;
            float farthest = Vector3.Dot(subject.position - origin, forward);
            foreach (var renderer in subjectRenderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                Bounds bounds = renderer.bounds;
                Vector3 e = bounds.extents;
                float radius = Mathf.Abs(forward.x) * e.x + Mathf.Abs(forward.y) * e.y + Mathf.Abs(forward.z) * e.z;
                farthest = Mathf.Max(farthest, Vector3.Dot(bounds.center - origin, forward) + radius);
            }
            if (float.IsNaN(farthest) || float.IsInfinity(farthest)) return;
            LastSharpEnd = Mathf.Max(targetCamera.nearClipPlane + 0.1f, farthest + Mathf.Max(0f, sharpPadding));
            LastBlurEnd = LastSharpEnd + Mathf.Max(0.1f, backgroundTransition);
            depthOfField.mode.Override(DepthOfFieldMode.Gaussian);
            depthOfField.gaussianStart.Override(LastSharpEnd);
            depthOfField.gaussianEnd.Override(LastBlurEnd);
            depthOfField.gaussianMaxRadius.Override(maximumRadius);
            depthOfField.highQualitySampling.Override(true);
        }
    }
}
