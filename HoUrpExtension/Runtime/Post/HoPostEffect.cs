using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    // Serialized effect keys. Do not derive these from the browser or list position.
    public enum HoPostEffect
    {
        CustomMaterial = 100,
        AutoWhiteBalance = 101,
        ChangeFrameRate = 102,
        ColorGradingCustom = 103,
        CRTEffects = 104,
        Distortion = 105,
        DitheringCustom = 106,
        DownScaleResolution = 107,
        FilmBreathGateWeave = 108,
        Fisheye = 109,
        GateWeave = 110,
        GrainCustom = 111,
        IrisBlur = 112,
        LensDistortionCustom = 113,
        LevelAdjustment = 114,
        MotionTrail = 115,
        Pixelize = 116,
        RGBBlur = 117,
        RGBBlurV2 = 118,
        RGBChannelSeparator = 119,
        RGBSplit = 120,
        SharpenBefore = 121,
        SharpenAfter = 122,
        Tube = 123,
        VignetteCustom = 124,
        RetroLookProBleedCustom = 125,
        RetroLookProNoise2Custom = 126,
        RetroLookProOldFilm2Custom = 127,
        RetroLookProTVEffectCustom = 128,
        Gradient = 129,
        Glow = 130,
        CenterColorCorrection = 131,
        LED = 132,
        Weather = 133,
        Particle = 134,
        CameraSwitcher = 135,
        TransparentBackground = 136,
        VHS = 137,
        ToonMap = 138,
        Kuwahara = 139,
        LensFlare = 140,
        CinematicBars = 141,
        GlitchArt = 142,
        PrismFracture = 143,
        SpeedLines = 144,
        SkyGodRays = 145,
        LogoOverlay = 146,
        BlueNoise = 147,
        Glass = 148,
        GradientMap = 149,
        Halftone = 150,
        StageGrade = 151,
        SoftDiffusion = 152,

        SurfaceMaterial = 200,
        EdgeLight = 201,
        Outline = 202,
        DropShadow = 203,
        DepthOfField = 204,
        PostLighting = 205,
        SkyTyndall = 206,
        DepthFog = 207,
        BokehZoomBlur = 208,
        RTDI = 209,
        RTGI = 210,
        SphereFog = 211,
        RegionOutline = 212,
        MotionBlur = 213,
    }

    public enum HoLightingBlendMode
    {
        [InspectorName("参考 PBR 替换")]
        Replace,
        [InspectorName("加法")]
        Additive,
        [InspectorName("变亮（HDR 最大值）")]
        Lighten,
        [InspectorName("正片叠底（线性光照倍率）")]
        Multiply,
        [InspectorName("柔和加法（压缩新增光）")]
        SoftAdd
    }

    public enum HoLightingReceiver
    {
        [InspectorName("全部有效接收面")] All,
        [InspectorName("非金属（按 1−metallic）")] NonMetallic,
        [InspectorName("金属（按 metallic）")] Metallic
    }

    // Shared numeric values match the HLSL blend functions.
    public enum HoPostBlendMode
    {
        [InspectorName("正常")]
        Normal = 0,
        [InspectorName("相加")]
        Add = 1,
        [InspectorName("正片叠底")]
        Multiply = 2,
        [InspectorName("滤色")]
        Screen = 3,
        [InspectorName("变暗")]
        Darken = 4,
        [InspectorName("颜色加深")]
        ColorBurn = 5,
        [InspectorName("线性加深")]
        LinearBurn = 6,
        [InspectorName("变亮")]
        Lighten = 7,
        [InspectorName("颜色减淡")]
        ColorDodge = 8,
        [InspectorName("叠加")]
        Overlay = 9,
        [InspectorName("柔光")]
        SoftLight = 10,
        [InspectorName("强光")]
        HardLight = 11,
        [InspectorName("亮光")]
        VividLight = 12,
        [InspectorName("线性光")]
        LinearLight = 13,
        [InspectorName("点光")]
        PinLight = 14,
        [InspectorName("实色混合")]
        HardMix = 15,
        [InspectorName("差值")]
        Difference = 16,
        [InspectorName("排除")]
        Exclusion = 17,
        [InspectorName("减去")]
        Subtract = 18,
        [InspectorName("划分")]
        Divide = 19,
        [InspectorName("色相")]
        Hue = 20,
        [InspectorName("饱和度")]
        Saturation = 21,
        [InspectorName("颜色")]
        Color = 22,
        [InspectorName("明度")]
        Luminosity = 23
    }
}
