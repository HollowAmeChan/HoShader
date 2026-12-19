using HoUrpExtension.AttributeComposite;
using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    internal readonly struct HoPostRuntimeLayer
    {
        internal readonly HoPostLayer settings;
        internal readonly Material material;
        internal readonly HoACQueryDescriptor maskQuery;
        internal readonly Texture2D rampTexture;
        internal readonly HoPostInputs inputs;
        internal bool sceneInputs => Uses(HoPostInputs.Scene);
        internal bool Uses(HoPostInputs flags) => (inputs & flags) != 0;

        public HoPostRuntimeLayer(HoPostLayer settings, Material material, Texture2D ramp = null)
        {
            this.settings = settings;
            this.material = material;
            inputs = HoPostCatalog.Get(settings.effect).Inputs;
            if (settings.PreviewMask)
                inputs = HoPostInputs.Scene | HoPostInputs.Coverage | HoPostInputs.Preview;
            else if (settings.MaskEnabled)
                inputs |= HoPostInputs.Scene | HoPostInputs.Coverage;
            maskQuery = settings.NeedsMask ? settings.ResolveMaskQuery() : default;
            rampTexture = ramp;
        }
    }
}
