using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoUrpExtension.Spatial
{
    [Serializable]
    internal sealed class HoSpatialBinding
    {
        [Serializable]
        internal sealed class Caster
        {
            public MeshRenderer renderer;
            public MeshFilter filter;
            public Mesh mesh, streams;
            public Matrix4x4 matrix;
            public int layer;
            public uint renderingLayers;
            public ShadowCastingMode casting;
            public Material[] materials;

            internal Caster(MeshRenderer source)
            {
                renderer = source;
                filter = source.GetComponent<MeshFilter>();
                mesh = filter.sharedMesh;
                streams = source.additionalVertexStreams;
                matrix = source.localToWorldMatrix;
                layer = source.gameObject.layer;
                renderingLayers = source.renderingLayerMask;
                casting = source.shadowCastingMode;
                materials = source.sharedMaterials;
            }

            internal bool Matches(List<Material> scratch)
            {
                if (!renderer || !filter || !mesh || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer.forceRenderingOff || !matrix.Equals(renderer.localToWorldMatrix) ||
                    mesh != filter.sharedMesh || streams != renderer.additionalVertexStreams ||
                    layer != renderer.gameObject.layer || renderingLayers != renderer.renderingLayerMask ||
                    casting != renderer.shadowCastingMode || materials == null)
                    return false;
                renderer.GetSharedMaterials(scratch);
                if (scratch.Count != materials.Length) return false;
                for (int i = 0; i < materials.Length; i++)
                    if (!materials[i] || scratch[i] != materials[i]) return false;
                return true;
            }
        }

        [SerializeField] internal HoSpatialBake asset;
        [SerializeField] internal Light[] lights;
        [SerializeField] internal Transform[] roots;
        [SerializeField] internal Caster[] casters;
        [NonSerialized] private List<Material> materials;
        [NonSerialized] private bool invalidated;
        [NonSerialized] internal bool stale;

        [NonSerialized] private bool propertyOverrides;

        // Camera features temporarily bind per-material values (e.g. mirror captures).
        // Inspect the authored renderer state before any camera-local overrides are installed.
        internal void InspectOverrides()
        {
            propertyOverrides = false;
            if (!asset || casters == null) return;
            foreach (var caster in casters)
                if (caster?.renderer && caster.renderer.HasPropertyBlock())
                {
                    propertyOverrides = true;
                    break;
                }
        }

        internal void Invalidate() => invalidated = true;

        internal bool Matches(Transform[] selected)
        {
            if (invalidated || stale || propertyOverrides || !asset || roots == null || selected == null || roots.Length == 0 ||
                roots.Length != selected.Length || lights == null || asset.fields == null ||
                lights.Length != asset.fields.Length || casters == null || casters.Length == 0)
                return false;
            for (int i = 0; i < roots.Length; i++)
                if (!roots[i] || roots[i] != selected[i]) return false;
            materials ??= new List<Material>();
            foreach (var caster in casters)
                if (caster == null || !caster.Matches(materials)) return false;
            return true;
        }
    }
}
