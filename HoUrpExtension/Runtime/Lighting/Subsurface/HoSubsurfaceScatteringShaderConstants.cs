using UnityEngine;

namespace HoUrpExtension.SubsurfaceScattering
{
    internal static class HoSubsurfaceScatteringShaderConstants
    {
        public const string ShaderName = "Hidden/HoUrpExtension/HoSubsurfaceScattering";
        public const string DebugShaderName = "Hidden/HoUrpExtension/HoSubsurfaceScattering/DebugView";
        public const string SourceTextureName = "_HoExtSSSSourceTexture";
        public const string DiffusionTextureName = "_HoExtSSSDiffusedTexture";
        public const string TransmissionTextureName = "_HoExtSSSTransmissionTexture";
        public const string TransmissionTempTextureName = "_HoExtSSSTransmissionTempTexture";
        public const string CompositeSourceTextureName = "_HoExtSSSCompositeSourceTexture";

        public static readonly int SourceTextureId = Shader.PropertyToID(SourceTextureName);
        public static readonly int DiffusionTextureId = Shader.PropertyToID(DiffusionTextureName);
        public static readonly int TransmissionTextureId = Shader.PropertyToID(TransmissionTextureName);
        public static readonly int TransmissionTempTextureId = Shader.PropertyToID(TransmissionTempTextureName);
        public static readonly int CompositeSourceTextureId = Shader.PropertyToID(CompositeSourceTextureName);
        public static readonly int ParamsId = Shader.PropertyToID("_HoExtSSSParams");
        public static readonly int GateParamsId = Shader.PropertyToID("_HoExtSSSGateParams");
        public static readonly int ColorId = Shader.PropertyToID("_HoExtSSSColor");
        public static readonly int TransmissionParamsId = Shader.PropertyToID("_HoExtSSSTransmissionParams");
        public static readonly int TransmissionColorId = Shader.PropertyToID("_HoExtSSSTransmissionColor");
        public static readonly int TransmissionShapeParamsId = Shader.PropertyToID("_HoExtSSSTransmissionShapeParams");
        public static readonly int CompositeParamsId = Shader.PropertyToID("_HoExtSSSCompositeParams");
        public static readonly int DebugParamsId = Shader.PropertyToID("_HoExtSSSDebugParams");
        public static readonly int ProfileIdsId = Shader.PropertyToID("_HoExtSSSProfileIds");
        public static readonly int ProfileDiffusionParamsId = Shader.PropertyToID("_HoExtSSSProfileDiffusionParams");
        public static readonly int ProfileTransmissionParamsId = Shader.PropertyToID("_HoExtSSSProfileTransmissionParams");
        public static readonly int ProfileShapeParamsId = Shader.PropertyToID("_HoExtSSSProfileShapeParams");
        public static readonly int DirectionId = Shader.PropertyToID("_HoExtSSSDirection");
        public static readonly int SourceTexelSizeId = Shader.PropertyToID("_HoExtSSSSourceTexelSize");
    }
}
