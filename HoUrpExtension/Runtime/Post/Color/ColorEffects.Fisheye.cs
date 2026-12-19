using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ColorEffects
    {

        private static void ApplyFisheyePropertyDefaults(ref LayerPropertyBlock properties)
        {
            properties.Color = Color.black;
        }
    }
}
