using UnityEngine;
using UnityEngine.Rendering;

namespace HoUrpExtension.OIT
{
    internal static class WeightedOITShaderConstants
    {
        public const string AccumulationTextureName = "_HoExtOITAccumulationTexture";
        public const string RevealageTextureName = "_HoExtOITRevealageTexture";
        public const string CompositeSourceTextureName = "_HoExtOITCompositeSourceTexture";
        public const string CompositeShaderName = "Hidden/HoUrpExtension/WeightedOITComposite";
        public const string ShaderPassName = "HoOIT";

        public static readonly ShaderTagId ShaderTagId = new ShaderTagId(ShaderPassName);
        public static readonly int AccumulationTextureId = Shader.PropertyToID(AccumulationTextureName);
        public static readonly int RevealageTextureId = Shader.PropertyToID(RevealageTextureName);

        private static readonly int ActiveId = Shader.PropertyToID("_HoOITActive");
        private static readonly int WeightId = Shader.PropertyToID("_HoOITWeight");
        private static readonly int AlphaClipThresholdId = Shader.PropertyToID("_HoOITAlphaClipThreshold");
        private static readonly int QueueRangeId = Shader.PropertyToID("_HoOITQueueRange");

        public static void ResetGlobals()
        {
            Shader.SetGlobalFloat(ActiveId, 0.0f);
            Shader.SetGlobalFloat(WeightId, 0.0f);
            Shader.SetGlobalFloat(AlphaClipThresholdId, 0.0f);
            Shader.SetGlobalVector(QueueRangeId, Vector4.zero);
        }

        public static void ResetGlobals(RasterCommandBuffer cmd)
        {
            cmd.SetGlobalFloat(ActiveId, 0.0f);
            cmd.SetGlobalFloat(WeightId, 0.0f);
            cmd.SetGlobalFloat(AlphaClipThresholdId, 0.0f);
            cmd.SetGlobalVector(QueueRangeId, Vector4.zero);
        }

        public static void SetAccumulationGlobals(RasterCommandBuffer cmd, bool canonicalActive,
            float weight, float alphaClipThreshold, Vector4 queueRange)
        {
            cmd.SetGlobalFloat(ActiveId, canonicalActive ? 1.0f : 0.0f);
            cmd.SetGlobalFloat(WeightId, weight);
            cmd.SetGlobalFloat(AlphaClipThresholdId, alphaClipThreshold);
            cmd.SetGlobalVector(QueueRangeId, queueRange);
        }
    }
}
