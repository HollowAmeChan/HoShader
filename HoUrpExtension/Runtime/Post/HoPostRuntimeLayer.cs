using HoUrpExtension.AttributeComposite;
using UnityEngine;
using UnityEngine.Rendering;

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

        readonly HoPostSample sample;
        internal readonly HoPostClock clock;

        internal HoPostRuntimeLayer ForGraph(ContextContainer frame) => !sample.Bound ? this :
            new HoPostRuntimeLayer(frame.GetOrCreate<HoPostSampleFrame>().Capture(settings, sample), material, rampTexture,
                clock: clock, motion: inputs);

        public HoPostRuntimeLayer(HoPostLayer settings, Material material, Texture2D ramp = null, HoPostSample sample = default,
            HoPostClock clock = default, HoPostInputs? motion = null)
        {
            this.sample = sample;
            this.clock = clock;
            this.settings = settings;
            this.material = material;
            if (settings.effect == HoPostEffect.MotionBlur)
            {
                // Reuse the exact resource decision made before enqueuing the graph.
                inputs = motion ?? HoPostMotion.Inputs(settings, sample);
                maskQuery = default;
                rampTexture = null;
                return;
            }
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
