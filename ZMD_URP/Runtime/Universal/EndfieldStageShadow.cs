using System.Collections.Generic;
using UnityEngine;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Scene inputs for a dedicated floor-only directional shadow map.
    /// This is a movable-camera URP adapter, not the original role-shadow atlas.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    [AddComponentMenu("HoShader/Endfield/Stage Floor Cast Shadow")]
    public sealed class EndfieldStageShadow : MonoBehaviour
    {
        [Tooltip("Displayed character root. Existing formal Character ShadowCaster passes are used directly; no replacement materials.")]
        public Transform subject;
        [Tooltip("The actual floor receiving the shadow. Its original mesh determines the receiver plane.")]
        public MeshRenderer floor;
        [Tooltip("Optional original-source directional light. Its shadow setting is ignored and is never enabled here.")]
        public Light sourceSun;
        [Tooltip("Surface-to-light world direction when sourceSun is not assigned. Supply the source direction transformed by sourceToPreview.")]
        public Vector3 directionToLightWS;
        [Range(256, 4096)] public int resolution = 1024;
        [Range(0, 1)] public float strength = .55f;
        [Range(0, 4)] public float pcfRadius = 1.25f;
        [Min(0)] public float framingPadding = .2f;
        [Min(.01f)] public float depthPadding = .5f;
        [Min(0)] public float casterDepthBias = .0007f;
        [Min(0)] public float casterNormalBias = .0007f;
        [Range(0, .01f)] public float receiverDepthBias = .0002f;
        [TextArea] public string sourceEvidence;

        public int LastExecutedCameraInstanceId { get; private set; }
        public int LastExecutedFrame { get; private set; } = -1;
        public int LastExecutedDrawCount { get; private set; }
        public int LastMapResolution { get; private set; }
        public Vector3 LastDirectionToLightWS { get; private set; }
        public string LastStatus { get; private set; } = "Not rendered.";

        Transform cachedSubject;
        SkinnedMeshRenderer[] casters;

        internal struct Draw
        {
            public SkinnedMeshRenderer renderer;
            public Material material;
            public int submesh, pass;
        }

        internal sealed class Frame
        {
            public EndfieldStageShadow source;
            public Draw[] draws;
            public Matrix4x4 view, projection, worldToShadow;
            public Vector3 direction;
            public Vector4 parameters, texelSize, casterBias;
            public int resolution;
        }

        public void RefreshCasters()
        {
            cachedSubject = subject;
            casters = subject == null ? null : subject.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        }

        internal bool TryBuildFrame(Camera camera, out Frame frame, out string reason)
        {
            frame = null;
            if (!isActiveAndEnabled || camera == null || GetComponent<Camera>() != camera || subject == null || floor == null)
            { reason = "Require an enabled current-camera StageShadow component, character root and original floor renderer."; return false; }
            if (floor.sharedMaterial == null || floor.sharedMaterial.shader == null || floor.sharedMaterial.shader.name != "HoShader/Endfield/URP/MenuFloor")
            { reason = "Only the formal MenuFloor material can receive the dedicated stage shadow."; return false; }
            Vector3 direction;
            if (sourceSun != null)
            {
                if (sourceSun.type != LightType.Directional) { reason = "The stage source sun must be directional."; return false; }
                direction = -sourceSun.transform.forward;
            }
            else direction = directionToLightWS;
            if (!Finite(direction) || direction.sqrMagnitude < 1e-8f)
            { reason = "Supply the real source-sun surface-to-light world direction."; return false; }
            direction.Normalize();
            var filter = floor.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
            { reason = "The original floor mesh must expose its plane vertices."; return false; }
            var vertices = filter.sharedMesh.vertices;
            var indices = filter.sharedMesh.GetIndices(0);
            if (indices.Length < 3)
            { reason = "The floor mesh has no receiving triangle."; return false; }
            Vector3 p0 = floor.transform.TransformPoint(vertices[indices[0]]);
            Vector3 p1 = floor.transform.TransformPoint(vertices[indices[1]]);
            Vector3 p2 = floor.transform.TransformPoint(vertices[indices[2]]);
            Vector3 planeNormal = Vector3.Cross(p1 - p0, p2 - p0).normalized;
            float planeLight = Vector3.Dot(planeNormal, direction);
            if (Mathf.Abs(planeLight) < .02f)
            { reason = "The sun is parallel to the receiving floor plane."; return false; }
            if (cachedSubject != subject || casters == null) RefreshCasters();
            var draws = new List<Draw>();
            Bounds bounds = default;
            bool haveBounds = false;
            foreach (var renderer in casters)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.sharedMesh == null
                    || (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0) continue;
                var materials = renderer.sharedMaterials;
                bool hasDraw = false;
                for (int submesh = 0; submesh < renderer.sharedMesh.subMeshCount && submesh < materials.Length; submesh++)
                {
                    var material = materials[submesh];
                    if (material == null || material.shader == null || material.shader.name != "HoShader/Endfield/URP/Character"
                        || !material.GetShaderPassEnabled("ShadowCaster")) continue;
                    int pass = material.FindPass("ShadowCaster");
                    if (pass < 0) continue;
                    draws.Add(new Draw { renderer = renderer, material = material, submesh = submesh, pass = pass });
                    hasDraw = true;
                }
                if (!hasDraw) continue;
                if (!haveBounds) { bounds = renderer.bounds; haveBounds = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (!haveBounds || draws.Count == 0 || !Finite(bounds.center) || !Finite(bounds.size) || bounds.size.sqrMagnitude < 1e-8f)
            { reason = "No current formal character ShadowCaster draws are available."; return false; }

            // The same directional rays are intersected with the actual floor plane
            // only to fit the depth interval; no proxy receiver or blob is drawn.
            Vector3 up = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > .95f ? Vector3.forward : Vector3.up;
            Quaternion rotation = Quaternion.LookRotation(-direction, up);
            Matrix4x4 view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(bounds.center, rotation, Vector3.one).inverse;
            Vector3 minimum = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 maximum = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < 8; i++)
            {
                Vector3 point = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 projected = point - direction * (Vector3.Dot(planeNormal, point - p0) / planeLight);
                Encapsulate(view.MultiplyPoint3x4(point), ref minimum, ref maximum);
                Encapsulate(view.MultiplyPoint3x4(projected), ref minimum, ref maximum);
            }
            float padding = Mathf.Max(.01f, framingPadding), depthPad = Mathf.Max(.01f, depthPadding);
            int size = Mathf.Clamp(Mathf.ClosestPowerOfTwo(resolution), 256, 4096);
            float width = Mathf.Max(.1f, maximum.x - minimum.x + 2 * padding);
            float height = Mathf.Max(.1f, maximum.y - minimum.y + 2 * padding);
            float centerX = Mathf.Round((minimum.x + maximum.x) * .5f / (width / size)) * (width / size);
            float centerY = Mathf.Round((minimum.y + maximum.y) * .5f / (height / size)) * (height / size);
            float shift = maximum.z + depthPad + 1;
            Vector3 eye = bounds.center + direction * shift;
            view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(eye, rotation, Vector3.one).inverse;
            float near = 1, far = Mathf.Max(near + .1f, shift - minimum.z + depthPad);
            Matrix4x4 projection = Matrix4x4.Ortho(centerX - width * .5f, centerX + width * .5f,
                centerY - height * .5f, centerY + height * .5f, near, far);
            Matrix4x4 sampleProjection = projection;
            // Match URP ShadowUtils.GetShadowTransform, including reversed Z.
            if (SystemInfo.usesReversedZBuffer)
                for (int column = 0; column < 4; column++) sampleProjection[2, column] = -sampleProjection[2, column];
            Matrix4x4 scaleBias = Matrix4x4.identity;
            scaleBias.m00 = scaleBias.m11 = scaleBias.m22 = .5f;
            scaleBias.m03 = scaleBias.m13 = scaleBias.m23 = .5f;
            frame = new Frame { source = this, draws = draws.ToArray(), view = view, projection = projection,
                worldToShadow = scaleBias * sampleProjection * view, direction = direction, resolution = size,
                parameters = new Vector4(1, Mathf.Clamp01(strength), Mathf.Clamp(pcfRadius, 0, 4), Mathf.Clamp(receiverDepthBias, 0, .01f)),
                texelSize = new Vector4(1f / size, 1f / size, size, size),
                casterBias = new Vector4(-Mathf.Max(0, casterDepthBias), -Mathf.Max(0, casterNormalBias), (float)LightType.Directional, 0) };
            reason = null;
            return true;
        }

        internal void MarkExecuted(int cameraId, int frame, Frame data)
        {
            LastExecutedCameraInstanceId = cameraId; LastExecutedFrame = frame;
            LastExecutedDrawCount = data.draws.Length; LastMapResolution = data.resolution; LastDirectionToLightWS = data.direction;
            LastStatus = "Current-camera dedicated floor atlas recorded from live formal Character ShadowCaster draws. URP adapter; native role atlas and character self-shadowing remain separate.";
        }
        internal void Reject(string reason) { LastStatus = reason; }
        static bool Finite(Vector3 value) => !(float.IsNaN(value.x) || float.IsInfinity(value.x) || float.IsNaN(value.y) || float.IsInfinity(value.y) || float.IsNaN(value.z) || float.IsInfinity(value.z));
        static void Encapsulate(Vector3 point, ref Vector3 minimum, ref Vector3 maximum) { minimum = Vector3.Min(minimum, point); maximum = Vector3.Max(maximum, point); }
    }
}
