using System.Collections.Generic;
using UnityEngine;

namespace HoShader.FurURP
{
    /// <summary>Optional culling padding for geometry displaced in world-space meters.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Renderer))]
    [AddComponentMenu("HoShader/Fur/Fuzz Bounds")]
    public sealed class FuzzBounds : MonoBehaviour
    {
        private Renderer targetRenderer;
        private Bounds originalBounds;
        private bool captured;
        private readonly List<Material> materials = new List<Material>();

        private void OnEnable()
        {
            targetRenderer = GetComponent<Renderer>();
            originalBounds = targetRenderer.localBounds;
            captured = true;
            UpdateBounds();
        }

        private void LateUpdate() => UpdateBounds();

        private void UpdateBounds()
        {
            if (!captured || !targetRenderer) return;
            targetRenderer.GetSharedMaterials(materials);
            float padding = 0f;
            foreach (Material material in materials)
            {
                if (!material || material.GetTag("HoShaderFurProfile", false) != "Fuzz"
                    || material.GetFloat("_EnableFuzz") < 0.5f) continue;
                float length = Mathf.Max(0f, material.GetFloat("_FurLength"));
                padding = Mathf.Max(padding, length * (1f + Mathf.Abs(material.GetFloat("_Bend"))
                    + Mathf.Abs(material.GetFloat("_Gravity"))));
            }
            Vector3 scale = transform.lossyScale;
            Vector3 localPadding = new Vector3(padding / Mathf.Max(Mathf.Abs(scale.x), 0.0001f),
                padding / Mathf.Max(Mathf.Abs(scale.y), 0.0001f), padding / Mathf.Max(Mathf.Abs(scale.z), 0.0001f));
            Bounds expanded = originalBounds;
            expanded.extents += localPadding;
            targetRenderer.localBounds = expanded;
        }

        private void OnDisable()
        {
            if (captured && targetRenderer) targetRenderer.localBounds = originalBounds;
            captured = false;
        }
    }
}
