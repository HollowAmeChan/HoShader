using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ImageProcessPass
    {

        private TextureHandle RecordSharpenBeforeLayer(
            RenderGraph renderGraph,
            TextureHandle source,
            TextureHandle destination,
            ImageProcessRuntimeLayer runtimeLayer,
            int layerIndex)
        {
            return RecordSinglePassLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
        }

        private static void ApplySharpenPropertyDefaults(ref LayerPropertyBlock properties)
        {
            if (properties.Sharpness <= 0.0f)
            {
                properties.Sharpness = 0.2f;
            }
        }
    }
}
