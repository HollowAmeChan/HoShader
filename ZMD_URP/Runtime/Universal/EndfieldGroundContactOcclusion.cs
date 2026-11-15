using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Live skeletal inputs for the original capsule SH integrator and
    /// the capsule-only branch of the original floor receiver. This component
    /// deliberately identifies one planar floor; walls/characters are not AO receivers.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    [AddComponentMenu("HoShader/Endfield/Ground Contact Occlusion")]
    public sealed class EndfieldGroundContactOcclusion : MonoBehaviour
    {
        public Transform subject;
        public MeshRenderer floor;
        [Tooltip("Recovered endfield-original-capsule-source-local-bindings-v1 JSON; ten exact authored capsule records.")]
        public TextAsset sourceLocalCapsules;
        public Texture2D originalLogShLut, originalAbLut;
        [Tooltip("Exact original receiver material64 window; CapsuleAoColor is read at byte48. No guessed tint.")]
        public TextAsset receiverMaterial64;
        [Tooltip("Source local bone vectors to the exported FBX basis. Current verified rig uses Y180 = diag(-1,1,-1).")]
        public Matrix4x4 sourceLocalToImportedBone = Matrix4x4.Scale(new Vector3(-1, 1, -1));
        public bool visualEnabled = true;
        [TextArea] public string sourceEvidence;
        public int LastCameraInstanceId { get; internal set; }
        public int LastFrame { get; internal set; } = -1;
        public int LastCapsuleCount { get; internal set; }
        public int LastReceiverDraws { get; internal set; }
        public string LastStatus { get; internal set; } = "Not rendered.";

        [Serializable] sealed class Binding
        {
            public int index;
            public string sourceIdentity, sourceBonePath, sourceRootName;
            public float[] sourceOffset, sourceEulerDegrees;
            public float sourceRadius, sourceHeight, sourceIntensity;
            public bool sourceEnabled;
        }
        [Serializable] sealed class Contract { public string schema; public Binding[] records; }
        TextAsset cachedJson;
        Transform cachedSubject;
        Contract contract;
        Transform[] bones;
        internal byte[] BuildCapsules()
        {
            if (subject == null || sourceLocalCapsules == null) throw new ArgumentException("Assign the real animated subject and recovered local capsule contract.");
            if (contract == null || cachedJson != sourceLocalCapsules || cachedSubject != subject)
            {
                var candidate = JsonUtility.FromJson<Contract>(sourceLocalCapsules.text);
                if (candidate == null || candidate.schema != "endfield-original-capsule-source-local-bindings-v1" || candidate.records == null || candidate.records.Length != 10)
                    throw new ArgumentException("Require the complete ten-capsule original source contract.");
                var byName = new Dictionary<string, Transform>();
                foreach (var bone in subject.GetComponentsInChildren<Transform>(true))
                { if (byName.ContainsKey(bone.name)) byName[bone.name] = null; else byName.Add(bone.name, bone); }
                var resolved = new Transform[10];
                for (int i = 0; i < 10; i++)
                {
                    var b = candidate.records[i];
                    if (b == null || b.index != i || !b.sourceEnabled || b.sourceOffset?.Length != 3 || b.sourceEulerDegrees?.Length != 3
                        || !float.IsFinite(b.sourceRadius) || b.sourceRadius <= 0 || !float.IsFinite(b.sourceHeight) || b.sourceHeight <= 0
                        || !float.IsFinite(b.sourceIntensity) || !byName.TryGetValue(b.sourceRootName, out resolved[i]) || resolved[i] == null)
                        throw new ArgumentException("Missing/ambiguous current bone or invalid source capsule at " + i);
                }
                cachedJson = sourceLocalCapsules; cachedSubject = subject; contract = candidate; bones = resolved;
            }
            var result = new byte[6400]; Put(result, 0, 10);
            for (int i = 0; i < 10; i++)
            {
                Binding b = contract.records[i];
                var local = Matrix4x4.TRS(new Vector3(b.sourceOffset[0], b.sourceOffset[1], b.sourceOffset[2]),
                    Quaternion.Euler(b.sourceEulerDegrees[0], b.sourceEulerDegrees[1], b.sourceEulerDegrees[2]), Vector3.one);
                Matrix4x4 world = bones[i].localToWorldMatrix * sourceLocalToImportedBone * local;
                Vector3 center = world.MultiplyPoint3x4(Vector3.zero), direction = world.MultiplyVector(Vector3.up).normalized;
                if (!Finite(center) || !Finite(direction) || direction.sqrMagnitude < .99f) throw new ArgumentException("Nonfinite/degenerate current capsule pose.");
                float radius = b.sourceRadius, height = Mathf.Max(2 * radius, b.sourceHeight);
                Vector3 extent = direction * (height * .5f - radius), pa = center - extent, pb = center + extent;
                int at = 16 + 48 * i;
                Put(result, at, pa.x); Put(result, at + 4, pa.y); Put(result, at + 8, pa.z); Put(result, at + 12, radius);
                Put(result, at + 16, pb.x); Put(result, at + 20, pb.y); Put(result, at + 24, pb.z); Put(result, at + 28, height);
                Put(result, at + 32, direction.x); Put(result, at + 36, direction.y); Put(result, at + 40, direction.z); Put(result, at + 44, Mathf.Clamp(b.sourceIntensity, .01f, 2));
            }
            return result;
        }
        internal void GetFloor(out Mesh mesh, out Vector3 normal)
        {
            var filter = floor != null ? floor.GetComponent<MeshFilter>() : null;
            mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null || !mesh.isReadable || !floor.enabled || !floor.gameObject.activeInHierarchy) throw new ArgumentException("An active readable original floor mesh is required.");
            var vertices = mesh.vertices; var indices = mesh.GetIndices(0);
            if (indices.Length < 3) throw new ArgumentException("Floor receiver has no triangle.");
            Vector3 p = floor.transform.TransformPoint(vertices[indices[0]]);
            Vector3 a = floor.transform.TransformPoint(vertices[indices[1]]) - p, b = floor.transform.TransformPoint(vertices[indices[2]]) - p;
            normal = Vector3.Cross(a, b).normalized;
            if (Vector3.Dot(GetComponent<Camera>().transform.position - p, normal) < 0) normal = -normal;
            if (normal.sqrMagnitude < .99f) throw new ArgumentException("Degenerate floor plane.");
            foreach (Vector3 v in vertices) if (Mathf.Abs(Vector3.Dot(floor.transform.TransformPoint(v) - p, normal)) > .0001f)
                throw new ArgumentException("Contact AO's planar-normal domain requires a planar floor; do not apply it to arbitrary geometry.");
        }
        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        internal static void Put(byte[] bytes, int at, float value) { var data = BitConverter.GetBytes(value); Buffer.BlockCopy(data, 0, bytes, at, 4); }
    }
}
