using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoUrpExtension.RT
{
    // An owned current-pose mesh for the world visibility registry. Raster data is untouched.
    // Unchanged source geometry and skin poses reuse the snapshot and BLAS.
    internal sealed class HoRTSkinnedMesh : IDisposable
    {
        internal readonly SkinnedMeshRenderer renderer;
        internal readonly Mesh mesh;
        private Mesh source;
        private Matrix4x4[] boneMatrices = Array.Empty<Matrix4x4>();
        private float[] blendWeights = Array.Empty<float>();
        private SkinQuality quality;
        private SkinWeights globalQuality;
        private Hash128 geometryHash;
        private int geometryVertexCount;
        private int geometrySubMeshCount;
        private bool hasWeightedBones;
        private bool[] usedBones = Array.Empty<bool>();
        private readonly List<Matrix4x4> bindposes = new();
        private readonly List<Vector3> positions = new();
        private readonly List<Vector3> normals = new();
        private readonly List<Vector4> tangents = new();
        private bool initialized;

        internal HoRTSkinnedMesh(SkinnedMeshRenderer renderer)
        {
            this.renderer = renderer;
            mesh = new Mesh { name = "Ho RT current pose: " + renderer.name, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
        }

        internal bool Synchronize(out bool changed)
        {
            changed = false;
            if (renderer == null) return false;
            var current = renderer.sharedMesh;
            if (current == null) return false;
            var bones = renderer.bones;
            if (bones == null) return false;

            // A live cloth mesh can change in place without a new pose or mesh ID.
            bool geometryReadable = current.isReadable;
            Hash128 currentGeometryHash = default;
            if (geometryReadable && !TryReadGeometry(current, bones.Length, out currentGeometryHash))
            {
                initialized = false;
                return false;
            }

            int shapeCount = current.blendShapeCount;
            int vertexCount = current.vertexCount;
            int subMeshCount = current.subMeshCount;
            var skinQuality = renderer.quality;
            var skinWeights = QualitySettings.skinWeights;
            bool dirty = !initialized || !ReferenceEquals(source, current) || quality != skinQuality
                || globalQuality != skinWeights || boneMatrices.Length != bones.Length
                || blendWeights.Length != shapeCount || !geometryReadable
                || geometryVertexCount != vertexCount || geometrySubMeshCount != subMeshCount
                || geometryHash != currentGeometryHash;

            // Update the palette in one traversal. A failed validation must never
            // leave a partially written palette eligible for reuse.
            initialized = false;
            if (boneMatrices.Length != bones.Length) boneMatrices = new Matrix4x4[bones.Length];
            if (blendWeights.Length != shapeCount) blendWeights = new float[shapeCount];
            var inverse = renderer.worldToLocalMatrix;
            for (int i = 0; i < bones.Length; ++i)
            {
                // Imported outfits often carry the entire rig on each piece.
                // A moving ancestor of a weighted joint is still observed via
                // that joint's world matrix. Without weights, check every slot.
                if (geometryReadable && hasWeightedBones && !usedBones[i]) continue;
                var bone = bones[i];
                Matrix4x4 matrix = default;
                if (bone == null)
                {
                    // An unused palette slot may be empty after runtime remapping.
                    if (!geometryReadable || usedBones[i]) return false;
                }
                else
                {
                    matrix = inverse * bone.localToWorldMatrix;
                    for (int j = 0; j < 16; ++j)
                        if (!Finite(matrix[j])) return false;
                }
                dirty |= !boneMatrices[i].Equals(matrix);
                boneMatrices[i] = matrix;
            }
            for (int i = 0; i < shapeCount; ++i)
            {
                float weight = renderer.GetBlendShapeWeight(i);
                if (!Finite(weight)) return false;
                dirty |= blendWeights[i] != weight;
                blendWeights[i] = weight;
            }
            if (!dirty)
            {
                initialized = true;
                return true;
            }
            // Compensate the renderer scale; the AS applies localToWorld exactly once.
            renderer.BakeMesh(mesh, true);
            mesh.GetVertices(positions);
            if (positions.Count != vertexCount) return false;
            foreach (var p in positions)
                if (!Finite(p.x) || !Finite(p.y) || !Finite(p.z)) return false;
            HoRTRayMeshIndices.CanonicalizeOwned(mesh);
            source = current;
            quality = skinQuality;
            globalQuality = skinWeights;
            geometryHash = currentGeometryHash;
            geometryVertexCount = vertexCount;
            geometrySubMeshCount = subMeshCount;
            initialized = true;
            changed = true;
            return true;
        }

        private bool TryReadGeometry(Mesh current, int boneCount, out Hash128 hash)
        {
            current.GetVertices(positions);
            current.GetNormals(normals);
            current.GetTangents(tangents);
            current.GetBindposes(bindposes);

            // Hash the populated ranges in native code. Keep reading all six
            // channels every frame, including weights and bind poses edited in place.
            hash = Hash128.Compute(positions);
            hash.Append(normals);
            hash.Append(tangents);
            hash.Append(bindposes);
            using (var counts = current.GetBonesPerVertex())
            using (var weights = current.GetAllBoneWeights())
            {
                if (counts.Length != 0) hash.Append(counts);
                if (weights.Length != 0) hash.Append(weights);
                if (initialized && ReferenceEquals(source, current) && usedBones.Length == boneCount
                    && geometryHash == hash)
                    return true;

                // Only validated geometry may re-use the weighted bone mask.
                foreach (var p in positions)
                    if (!Finite(p.x) || !Finite(p.y) || !Finite(p.z)) return false;
                if (usedBones.Length != boneCount) usedBones = new bool[boneCount];
                else Array.Clear(usedBones, 0, usedBones.Length);
                hasWeightedBones = false;
                foreach (var weight in weights)
                {
                    if (!Finite(weight.weight) || weight.weight < 0f) return false;
                    if (weight.weight == 0f) continue;
                    if (weight.boneIndex < 0 || weight.boneIndex >= boneCount
                        || weight.boneIndex >= bindposes.Count) return false;
                    usedBones[weight.boneIndex] = true;
                    hasWeightedBones = true;
                }
            }
            return true;
        }

        private static bool Finite(float value) => float.IsFinite(value);
        public void Dispose() => CoreUtils.Destroy(mesh);
    }
}
