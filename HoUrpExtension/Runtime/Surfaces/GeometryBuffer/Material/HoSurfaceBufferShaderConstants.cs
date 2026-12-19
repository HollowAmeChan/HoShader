using UnityEngine;

namespace HoUrpExtension.SurfaceBuffer
{
    internal static class HoSurfaceBufferShaderConstants
    {
        public const string DebugShaderName = "Hidden/HoUrpExtension/GeometryBuffer/MaterialDebug";

        public const string ActiveName = "_HoSurfaceBufferActive";
        public const string ColorTextureName = "_HoSurfaceBufferColorTexture";
        public const string EmissionTextureName = "_HoSurfaceBufferEmissionTexture";
        public const string DepthTextureName = "_HoSurfaceBufferDepthTexture";
        public const string NormalTextureName = "_HoSurfaceBufferNormalTexture";
        public const string MaterialTextureName = "_HoSurfaceBufferMaterialTexture";
        public const string ReflectionTextureName = "_HoSurfaceBufferReflectionTexture";
        public const string ClassificationTextureName = "_HoSurfaceBufferClassificationTexture";
        /// <summary>internal：前表面的 OB IdentityId；0 = 无有效身份，独立 writer 见 Emission.a。</summary>
        public const string OwnerTextureName = "_HoSurfaceBufferOwnerTexture";
        public const string DebugModeName = "_HoSurfaceBufferDebugMode";

        public static readonly int ActiveId = Shader.PropertyToID(ActiveName);
        public static readonly int ColorTextureId = Shader.PropertyToID(ColorTextureName);
        public static readonly int EmissionTextureId = Shader.PropertyToID(EmissionTextureName);
        public static readonly int DepthTextureId = Shader.PropertyToID(DepthTextureName);
        public static readonly int NormalTextureId = Shader.PropertyToID(NormalTextureName);
        public static readonly int MaterialTextureId = Shader.PropertyToID(MaterialTextureName);
        public static readonly int ReflectionTextureId = Shader.PropertyToID(ReflectionTextureName);
        public static readonly int ClassificationTextureId = Shader.PropertyToID(ClassificationTextureName);
        public static readonly int OwnerTextureId = Shader.PropertyToID(OwnerTextureName);
        public static readonly int DebugModeId = Shader.PropertyToID(DebugModeName);

    }
}
