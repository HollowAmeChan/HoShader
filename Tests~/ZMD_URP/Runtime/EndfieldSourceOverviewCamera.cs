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
            if (!(aspect > 0)) aspect = (float)targetCamera.pixelWidth / Mathf.Max(1, targetCamera.pixelHeight);
            Vector3 position = sourceToPreview.MultiplyPoint3x4(sourcePosition);
            Vector3 target = sourceToPreview.MultiplyPoint3x4(sourceLookAt);
            targetCamera.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(target - position, sourceToPreview.MultiplyVector(Vector3.up).normalized));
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
