using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ColorEffects
    {

        private static void ApplySharpenPropertyDefaults(ref LayerPropertyBlock properties)
        {
            if (properties.Sharpness <= 0.0f)
            {
                properties.Sharpness = 0.2f;
            }
        }
    }
}
