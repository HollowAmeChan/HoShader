using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    internal static class SceneShaderIDs
    {
        public const string DefaultLayerShaderName = "Hidden/HoUrpExtension/Post/Scene/LayerBlit";
        public const string EdgeLightShaderName = "Hidden/HoUrpExtension/Post/Scene/EdgeLight";
        public const string OutlineShaderName = "Hidden/HoUrpExtension/Post/Scene/Outline";
        public const string DropShadowShaderName = "Hidden/HoUrpExtension/Post/Scene/DropShadow";
        public const string DepthOfFieldShaderName = "Hidden/HoUrpExtension/Post/Scene/DepthOfField";
        public const string BokehZoomBlurShaderName = "Hidden/HoUrpExtension/Post/Scene/BokehZoomBlur";
        public const string PostLightingShaderName = "Hidden/HoUrpExtension/Post/Scene/PostLighting";
        public const string SkyTyndallShaderName = "Hidden/HoUrpExtension/Post/Scene/SkyTyndall";
        public const string DepthFogShaderName = "Hidden/HoUrpExtension/Post/Scene/DepthFog";
        public const string RTLightingShaderName = "Hidden/HoUrpExtension/Post/Scene/RTLighting";
        public const string SubjectMaskShaderName = "Hidden/HoUrpExtension/Post/Scene/SubjectMask";
        public const string SubjectMaskTextureName = "_HoPostSubjectMaskTexture";
        /// <summary>当前层的 AC 查询与范围输入是否可用；缺失时包括反选都返回零。</summary>
        public const string MaskValidName = "_HoExtSPMaskValid";
        /// <summary>遮罩纹理的 texel / 尺寸（xy = texel、zw = 尺寸）：全局纹理没有 `_TexelSize`，只能 C# 发布。</summary>
        public const string MaskTexelSizeName = "_HoExtSPMaskTexelSize";

        public static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        public static readonly int LayerBlendModeId = Shader.PropertyToID("_LayerBlendMode");
        public static readonly int LayerColorId = Shader.PropertyToID("_LayerColor");
        public static readonly int LayerTextureId = Shader.PropertyToID("_LayerTexture");
        public static readonly int LayerTextureEnabledId = Shader.PropertyToID("_LayerTextureEnabled");
        public static readonly int LayerParams0Id = Shader.PropertyToID("_LayerParams0");
        public static readonly int LayerParams1Id = Shader.PropertyToID("_LayerParams1");
        public static readonly int LayerParams2Id = Shader.PropertyToID("_LayerParams2");
        public static readonly int LayerParams3Id = Shader.PropertyToID("_LayerParams3");
        public static readonly int LayerParams4Id = Shader.PropertyToID("_LayerParams4");
        public static readonly int LayerParams5Id = Shader.PropertyToID("_LayerParams5");
        public static readonly int LayerMaskEnabledId = Shader.PropertyToID("_LayerMaskEnabled");
        public static readonly int LayerMaskInvertId = Shader.PropertyToID("_LayerMaskInvert");
        public static readonly int LayerMaskDebugOutputId = Shader.PropertyToID("_LayerMaskDebugOutput");
        public static readonly int SubjectMaskTextureId = Shader.PropertyToID(SubjectMaskTextureName);
        public static readonly int BlurSampleStrideId = Shader.PropertyToID("_HoSPBlurSampleStride");
        public static readonly int SubjectMaskValidId = Shader.PropertyToID("_SubjectMaskValid");
        public static readonly int MaskValidId = Shader.PropertyToID(MaskValidName);
        public static readonly int MaskQueryId = Shader.PropertyToID("_LayerMaskQuery");
        public static readonly int CoverageValidId = Shader.PropertyToID("_HoExtSPCoverageValid");
        public static readonly int MaskTexelSizeId = Shader.PropertyToID(MaskTexelSizeName);
        public static readonly int OutlineDepthValidId = Shader.PropertyToID("_HoExtSPOutlineDepthValid");
        public static readonly int CameraDepthValidId = Shader.PropertyToID("_HoExtSPCameraDepthValid");
        public static readonly int CameraNormalsValidId = Shader.PropertyToID("_HoExtSPCameraNormalsValid");
        public static readonly int CameraDepthTextureId = Shader.PropertyToID("_CameraDepthTexture");
        public static readonly int CameraNormalsTextureId = Shader.PropertyToID("_CameraNormalsTexture");
    }
}
