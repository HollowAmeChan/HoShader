using UnityEngine;

namespace HoShader.ZMD.Tests
{
    /// <summary>Isolated authored-rest camera adapter. This does not run the original Cinemachine graph.</summary>
    public sealed class EndfieldSourceOverviewCamera : MonoBehaviour
    {
        public Camera targetCamera;
        public Matrix4x4 sourceToPreview = Matrix4x4.identity;
        public Vector3 sourcePosition, sourceLookAt;
        public float verticalFov, referenceAspect, maxVerticalFov, nearClip, farClip;
        public string sourceEvidence;
        [Tooltip("Optional captured pose. FOV still follows the original aspect policy; this does not reproduce captured TAA jitter.")]
        public bool useCapturedPose;
        public bool capturedPoseAvailable;
        public Vector3 capturedSourcePosition, capturedSourceForward, capturedSourceUp;
        public string capturedPoseEvidence;
        [Tooltip("Explicit fixed-capture preview aspect when Apply receives no positive aspect. Zero preserves the viewport-derived default. This changes camera projection only and does not resize Game View.")]
        public float fixedCapturePreviewAspectOverride;

        public float EvaluateVerticalFov(float aspect)
        {
            if (!(aspect > 0) || !(referenceAspect > 0) || !(verticalFov > 0))
                throw new System.ArgumentOutOfRangeException(nameof(aspect));
            if (aspect >= referenceAspect) return verticalFov;
            float adjusted = 2 * Mathf.Atan(Mathf.Tan(verticalFov * Mathf.Deg2Rad * .5f) * referenceAspect / aspect) * Mathf.Rad2Deg;
            return maxVerticalFov > 0 ? Mathf.Min(maxVerticalFov, adjusted) : adjusted;
        }

        public void Apply(float aspect = 0)
        {
            if (targetCamera == null) throw new System.InvalidOperationException("Source camera not bound.");
            if (aspect <= 0 && fixedCapturePreviewAspectOverride > 0) aspect = fixedCapturePreviewAspectOverride;
            if (!(aspect > 0)) aspect = (float)targetCamera.pixelWidth / Mathf.Max(1, targetCamera.pixelHeight);
            if (useCapturedPose && (!capturedPoseAvailable || string.IsNullOrEmpty(capturedPoseEvidence)))
                throw new System.InvalidOperationException("No verified captured camera pose is available.");
            Vector3 position = sourceToPreview.MultiplyPoint3x4(useCapturedPose ? capturedSourcePosition : sourcePosition);
            Vector3 target = sourceToPreview.MultiplyPoint3x4(sourceLookAt);
            targetCamera.transform.SetPositionAndRotation(position,
                useCapturedPose
                    ? Quaternion.LookRotation(sourceToPreview.MultiplyVector(capturedSourceForward), sourceToPreview.MultiplyVector(capturedSourceUp))
                    : Quaternion.LookRotation(target - position, sourceToPreview.MultiplyVector(Vector3.up).normalized));
            targetCamera.orthographic = false;
            targetCamera.usePhysicalProperties = false;
            targetCamera.lensShift = Vector2.zero;
            targetCamera.aspect = aspect;
            targetCamera.fieldOfView = EvaluateVerticalFov(aspect);
            targetCamera.nearClipPlane = nearClip;
            targetCamera.farClipPlane = farClip;
        }
    }
}
