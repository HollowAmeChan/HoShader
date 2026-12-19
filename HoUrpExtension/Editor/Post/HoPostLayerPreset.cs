using HoUrpExtension.PostProcessing;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    // Editor-only data. Applying a preset copies the settings into the Volume.
    public sealed class HoPostLayerPreset : ScriptableObject
    {
        [SerializeField, HideInInspector] private HoPostLayer layer;
        public HoPostEffect Effect => layer.effect;
        internal bool IsValid => layer != null && HoPostCatalog.TryGet(layer.effect, out _);

        internal void Capture(HoPostLayer source)
        {
            layer = source.Duplicate();
            layer.depthOfFieldFocusTarget = null;
            layer.bokehZoomFocusTarget = null;
        }

        internal HoPostLayer InstantiateLayer() => layer.Duplicate();
    }
}
