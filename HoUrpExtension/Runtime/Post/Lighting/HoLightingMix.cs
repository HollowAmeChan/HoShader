using HoUrpExtension.AttributeComposite;
using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    internal readonly struct HoLightingMix
    {
        private static bool IsLightingLayer(HoPostLayer layer) =>
            layer != null && layer.IsActive && !layer.PreviewMask && HoPostCatalog.IsRTLightingEffect(layer.effect);

        // Resolve the current camera's stack before RT scene declaration. Do not rely on
        // renderer feature order or carry demand over to a different camera or frame.
        internal static bool Requested(HoPostVolume post, CameraType view, HoPostEffect effect)
        {
            if (post == null || !HoVolumeActivation.IsEnabled(post, post.Enable) || post.layers.value == null)
                return false;
            if (view != CameraType.Game && (view != CameraType.SceneView || !post.ShowInSceneView.value))
                return false;
            foreach (var layer in post.layers.value)
                if (layer != null && layer.effect == effect && IsLightingLayer(layer))
                    return true;
            return false;
        }

        // Value snapshots: Volume edits and subsequent cameras cannot mutate recorded passes.
        internal static bool TryCreate(HoPostLayer layer, out HoLightingMix mix)
        {
            if (!IsLightingLayer(layer))
            {
                mix = default;
                return false;
            }
            mix = new HoLightingMix(layer);
            return true;
        }

        internal readonly bool indirect;
        internal readonly bool useMask;
        internal readonly HoACQueryDescriptor maskQuery;
        internal readonly Vector4 blend, components, tint, depthRange;
        private HoLightingMix(HoPostLayer layer)
        {
            indirect = layer.effect == HoPostEffect.RTGI;
            var mode = indirect ? layer.rtIndirectMode : layer.rtLightingMode;
            if (!System.Enum.IsDefined(typeof(HoLightingBlendMode), mode))
                mode = indirect ? HoLightingBlendMode.Additive : HoLightingBlendMode.Replace;
            float gain = Mathf.Min(Safe(layer.rtGain), 65536) * Mathf.Pow(2, Mathf.Clamp(Finite(layer.rtExposure), -16, 16));
            blend = new Vector4((int)mode, Mathf.Clamp01(Safe(layer.intensity)), gain, indirect ? 1 : 0);
            components = new Vector4(Safe(layer.rtDiffuseWeight), Safe(layer.rtSpecularWeight),
                Safe(layer.rtEmissionWeight), System.Enum.IsDefined(typeof(HoLightingReceiver), layer.rtReceiver) ? (int)layer.rtReceiver : 0);
            // Color fields use Unity's usual authored sRGB convention.
            Color color = layer.rtTint.linear;
            tint = new Vector4(Safe(color.r), Safe(color.g), Safe(color.b), 1);
            useMask = layer.useMask;
            maskQuery = useMask ? layer.ResolveMaskQuery() : default;
            depthRange = new Vector4(Safe(layer.rtDepthRange.x), Safe(layer.rtDepthRange.y),
                useMask ? 1 : 0, useMask ? layer.MaskInversion : 0);
        }
        private static float Finite(float value) => float.IsFinite(value) ? value : 0;
        private static float Safe(float value) => Mathf.Max(0, Finite(value));
    }
}
