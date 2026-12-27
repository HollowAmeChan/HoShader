using UnityEngine;

namespace HoLive.Audience
{
    /// <summary>A reusable body for batched audience sections. Mesh space is Y-up, facing +Z.</summary>
    [CreateAssetMenu(menuName = "HoLive/Audience Appearance", fileName = "Audience Appearance")]
    public sealed class HoAudienceAppearance : ScriptableObject
    {
        [Tooltip("One readable triangle submesh. The origin is the rocking pivot. Vertex RGB is a linear multiplier and alpha selects the seat tint.")]
        public Mesh body;
        [Tooltip("Optional lower-detail mesh for sections with layout.distant.")]
        public Mesh distantBody;
        [Tooltip("Relative to the seat floor, measured in metres.")]
        public Vector3 pivot = new Vector3(0, 1.45f, 0);
        [Min(.0001f)] public float scale = 1;
        [Tooltip("Right rod socket in seat space. The left one mirrors X.")]
        public Vector3 stickSocket = new Vector3(.21f, 1.4f, .04f);
        [Min(0)] public float gripLength = .19f;
        [Range(0, 1)] public float rocking = .75f;
        [ColorUsage(false, true)] public Color primary = Color.white;
        [ColorUsage(false, true)] public Color secondary = Color.white;
        [Range(0, 1)] public float secondaryFraction = .5f;
        [Min(0)] public float brightness = 1;

        public Mesh ResolveBody(bool distant)
        {
            var candidate = distant && distantBody ? distantBody : body;
            if (Usable(candidate)) return candidate;
            return candidate != body && Usable(body) ? body : null;
        }

        static bool Usable(Mesh mesh) => mesh && mesh.isReadable && mesh.vertexCount > 0 &&
            mesh.subMeshCount == 1 && mesh.GetTopology(0) == MeshTopology.Triangles && mesh.GetIndexCount(0) > 0 &&
            mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal);
    }
}
