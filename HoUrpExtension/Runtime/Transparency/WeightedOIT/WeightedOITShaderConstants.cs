using UnityEngine;
using UnityEngine.Rendering;

namespace HoUrpExtension.OIT
{
    internal static class WeightedOITShaderConstants
    {
        public const string AccumulationTextureName = "_HoExtOITAccumulationTexture";
        public const string RevealageTextureName = "_HoExtOITRevealageTexture";
        public const string CompositeShaderName = "Hidden/HoUrpExtension/WeightedOITComposite";
        public const string ShaderPassName = "HoOIT";

        public static readonly ShaderTagId ShaderTagId = new ShaderTagId(ShaderPassName);
        public static readonly int AccumulationTextureId = Shader.PropertyToID(AccumulationTextureName);
        public static readonly int RevealageTextureId = Shader.PropertyToID(RevealageTextureName);
    }
}
