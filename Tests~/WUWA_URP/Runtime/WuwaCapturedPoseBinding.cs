using System;
using UnityEngine;

namespace HoShader.WUWA.Viewer
{
    /// <summary>Keeps a baked capture independent from the FBX root-bone basis.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SkinnedMeshRenderer))]
    public sealed class WuwaCapturedPoseBinding : MonoBehaviour
    {
        [SerializeField, HideInInspector] bool captured;
        [SerializeField, HideInInspector] Mesh capturedMesh, animatedMesh;
        [SerializeField, HideInInspector] Transform animatedRootBone;
        [SerializeField, HideInInspector] Transform[] animatedBones = Array.Empty<Transform>();
        [SerializeField, HideInInspector] Quaternion animatedRotation;
        [SerializeField, HideInInspector] Vector3 animatedPosition, animatedScale;
        [SerializeField, HideInInspector] Bounds animatedBounds;
        [SerializeField, HideInInspector] bool animatedUpdateWhenOffscreen;

        public bool IsCaptured => captured;

        public void Apply(Mesh mesh)
        {
            var target = GetComponent<SkinnedMeshRenderer>();
            if (!captured)
            {
                if (!target.sharedMesh || target.sharedMesh.bindposes.Length == 0 || target.bones.Length == 0)
                    throw new InvalidOperationException("Restore the animated canonical reference before saving a captured pose binding.");
                animatedMesh = target.sharedMesh;
                animatedRootBone = target.rootBone;
                animatedBones = target.bones;
                animatedRotation = target.transform.localRotation;
                animatedPosition = target.transform.localPosition;
                animatedScale = target.transform.localScale;
                animatedBounds = target.localBounds;
                animatedUpdateWhenOffscreen = target.updateWhenOffscreen;
            }
            capturedMesh = mesh;
            captured = true;
            ApplyStatic(target, mesh);
        }

        public bool Restore()
        {
            if (!captured || !animatedMesh || animatedMesh.bindposes.Length == 0 || animatedBones == null || animatedBones.Length == 0) return false;
            var target = GetComponent<SkinnedMeshRenderer>();
            target.sharedMesh = animatedMesh;
            target.bones = animatedBones;
            target.rootBone = animatedRootBone;
            target.transform.localRotation = animatedRotation;
            target.transform.localPosition = animatedPosition;
            target.transform.localScale = animatedScale;
            target.localBounds = animatedBounds;
            target.updateWhenOffscreen = animatedUpdateWhenOffscreen;
            captured = false;
            return true;
        }

        void OnEnable()
        {
            if (captured && capturedMesh) ApplyStatic(GetComponent<SkinnedMeshRenderer>(), capturedMesh);
        }

        void LateUpdate()
        {
            if (!captured || !capturedMesh) return;
            // Animator evaluates before LateUpdate. Re-assert the rigid capture
            // basis here so a stale controller cannot restore the FBX -90 degree
            // body rotation after the static pose was applied.
            var target = GetComponent<SkinnedMeshRenderer>();
            if (target.rootBone != null || target.bones.Length != 0
                || target.transform.localPosition != Vector3.zero
                || target.transform.localRotation != Quaternion.identity
                || target.transform.localScale != Vector3.one)
                ApplyStatic(target, capturedMesh);
        }

        public static void ApplyStatic(SkinnedMeshRenderer target, Mesh mesh)
        {
            if (!target || !mesh) throw new ArgumentNullException(!target ? nameof(target) : nameof(mesh));
            if (mesh.bindposes.Length != 0)
                throw new ArgumentException("Captured pose must already be baked and have no bind poses.", nameof(mesh));
            // Even without bone weights Unity applies a retained rootBone transform to
            // an SMR. The imported FBX root carries X=-90 degrees; keeping it makes an
            // already Y-up capture fall onto the floor. A null root is the rigid path.
            target.rootBone = null;
            target.bones = Array.Empty<Transform>();
            target.sharedMesh = mesh;
            target.transform.localPosition = Vector3.zero;
            target.transform.localRotation = Quaternion.identity;
            target.transform.localScale = Vector3.one;
            target.localBounds = mesh.bounds;
            target.updateWhenOffscreen = true;
        }
    }
}
