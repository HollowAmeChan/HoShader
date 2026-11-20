using UnityEngine;

namespace HoShader.WUWA.Viewer
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class WuwaNativeCaptureBinder : MonoBehaviour
    {
        public SkinnedMeshRenderer targetRenderer;
        public WuwaNativeCapture capture;
        public Transform head;
        public Quaternion referenceHeadRotation = Quaternion.identity;
        Material[] bound;
        Vector4[][] primitives;
        Vector4[][] referencePrimitives;

        static Vector3 Native(Vector3 v) => new Vector3(-v.x, v.z, v.y);
        static Vector3 UnityDirection(Vector3 v) => new Vector3(-v.x, v.z, v.y);

        void OnEnable() { bound = null; }

        public void ApplyNow()
        {
            if (!capture || !targetRenderer) return;
            var materials = targetRenderer.sharedMaterials;
            bool changed = bound == null || bound.Length != materials.Length;
            if (!changed) for (int i = 0; i < materials.Length; i++) changed |= bound[i] != materials[i];
            if (changed)
            {
                bound = materials;
                primitives = new Vector4[materials.Length][];
                referencePrimitives = new Vector4[materials.Length][];
                for (int i = 0; i < materials.Length; i++)
                {
                    capture.Apply(materials[i], i);
                    referencePrimitives[i] = capture.LocalPrimitive(i);
                    primitives[i] = (Vector4[])referencePrimitives[i].Clone();
                }
            }
            var delta = head ? head.rotation * Quaternion.Inverse(referenceHeadRotation) : Quaternion.identity;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (!material || material.shader.name != "HoShader/WutheringWaves/URP/Character/ForwardRecovered") continue;
                var source = referencePrimitives[i];
                var p = primitives[i];
                Vector3 Rotate(float x, float y, float z) => Native(delta * UnityDirection(new Vector3(x, y, z)));
                var up = Rotate(source[27].z, source[28].y, source[29].x);
                var forward = Rotate(source[27].w, source[28].z, source[29].y);
                var right = Rotate(source[28].x, source[28].w, source[29].z);
                p[27].z = up.x; p[28].y = up.y; p[29].x = up.z;
                p[27].w = forward.x; p[28].z = forward.y; p[29].y = forward.z;
                p[28].x = right.x; p[28].w = right.y; p[29].z = right.z;
                material.SetVectorArray("_WuwaNativePrimitive", p);
            }
        }

        void LateUpdate() => ApplyNow();
    }
}
