using System.Collections.Generic;

namespace HoUrpExtension.PostProcessing
{
    public enum HoPostStage { Filters, BeforeTransparents }
    public enum HoPostMask { None, Coverage, Dedicated }

    public readonly struct HoPostEffectInfo
    {
        public readonly HoPostEffect Effect;
        public readonly string Label;
        public readonly string Icon;
        public readonly string ShaderName;
        public readonly HoPostStage Stage;
        public readonly HoPostMask Mask;
        internal readonly HoPostInputs Inputs;
        public bool UsesSceneInputs => (Inputs & HoPostInputs.Scene) != 0;
        public bool InBrowser => Icon != null;

        internal HoPostEffectInfo(HoPostEffect effect, string label, string icon, string shaderName,
            HoPostInputs inputs = HoPostInputs.None, HoPostMask mask = HoPostMask.None, HoPostStage stage = HoPostStage.Filters)
        {
            Effect = effect;
            Label = label;
            Icon = icon;
            ShaderName = shaderName;
            Inputs = inputs;
            Stage = stage;
            Mask = mask;
        }
    }

    public static class HoPostCatalog
    {
        private const HoPostInputs FocusInputs = HoPostInputs.Scene | HoPostInputs.Geometry |
            HoPostInputs.Outline | HoPostInputs.OutlineDepth | HoPostInputs.CameraDepth;
        private const string ColorShader = "Hidden/HoUrpExtension/Post/Color/";
        private const string SceneShader = "Hidden/HoUrpExtension/Post/Scene/";

        private static readonly HoPostEffectInfo[] Definitions =
        {
            new(HoPostEffect.EdgeLight, "边缘光", "icon_RimLight_v1", SceneShader + "EdgeLight",
                HoPostInputs.Scene | HoPostInputs.Geometry | HoPostInputs.Coverage, HoPostMask.Dedicated),
            new(HoPostEffect.Outline, "轮廓", "icon_OutLine_v1", SceneShader + "Outline",
                HoPostInputs.Scene | HoPostInputs.Geometry | HoPostInputs.Outline | HoPostInputs.CameraDepth | HoPostInputs.CameraNormals, HoPostMask.Dedicated),
            new(HoPostEffect.RegionOutline, "选区双层轮廓", "icon_OutLine_v1", SceneShader + "RegionOutline",
                HoPostInputs.Scene, HoPostMask.Dedicated),
            new(HoPostEffect.RTDI, "RTDI 直接光", "icon_RimLight_v1", SceneShader + "RTLighting",
                HoPostInputs.Scene, HoPostMask.Dedicated, HoPostStage.BeforeTransparents),
            new(HoPostEffect.RTGI, "RTGI 间接光", "icon_Effects_v1", SceneShader + "RTLighting",
                HoPostInputs.Scene, HoPostMask.Dedicated, HoPostStage.BeforeTransparents),
            new(HoPostEffect.PostLighting, "后期打光", "icon_RimLight_v1", SceneShader + "PostLighting",
                HoPostInputs.Scene | HoPostInputs.Geometry | HoPostInputs.Coverage, HoPostMask.Dedicated),
            new(HoPostEffect.SkyTyndall, "天光丁达尔", "icon_Flare_Ray_v1", SceneShader + "SkyTyndall",
                HoPostInputs.Scene | HoPostInputs.Geometry | HoPostInputs.Sky, HoPostMask.Dedicated),
            new(HoPostEffect.DropShadow, "投影", "icon_DropShadow_v1", SceneShader + "DropShadow",
                HoPostInputs.Scene | HoPostInputs.Geometry | HoPostInputs.Coverage | HoPostInputs.CameraDepth | HoPostInputs.Subject, HoPostMask.Dedicated),
            new(HoPostEffect.MotionBlur, "速度模糊", "icon_Effects_v1", SceneShader + "MotionBlur",
                HoPostInputs.Scene | HoPostInputs.Motion | HoPostInputs.CameraDepth),
            new(HoPostEffect.DepthOfField, "景深", "icon_Effects_v1", SceneShader + "DepthOfField",
                FocusInputs, HoPostMask.Dedicated),
            new(HoPostEffect.BokehZoomBlur, "光斑变焦", "icon_Flare_Ray_v1", SceneShader + "BokehZoomBlur",
                FocusInputs, HoPostMask.Dedicated),
            new(HoPostEffect.DepthFog, "深度雾", "icon_Weather_v1", SceneShader + "DepthFog",
                HoPostInputs.Scene | HoPostInputs.Geometry | HoPostInputs.CameraDepth, HoPostMask.Dedicated),
            new(HoPostEffect.SphereFog, "局部球雾", "icon_Weather_v1", SceneShader + "SphereFog",
                HoPostInputs.Scene | HoPostInputs.CameraDepth, HoPostMask.Dedicated),
            new(HoPostEffect.SurfaceMaterial, "屏幕材质", "icon_Effects_v1", SceneShader + "LayerBlit",
                HoPostInputs.Scene, HoPostMask.Dedicated),
            new(HoPostEffect.SharpenBefore, "锐化", "icon_Sharpen_v1", ColorShader + "Sharpen"),
            new(HoPostEffect.AutoWhiteBalance, "自动白平衡", "icon_WhiteBalance_v1", ColorShader + "AutoWhiteBalance"),
            new(HoPostEffect.LogoOverlay, "图标显示", "icon_Picture_v1", ColorShader + "LogoOverlay"),
            new(HoPostEffect.LevelAdjustment, "色阶", "icon_LevelsAdjustment_v1", ColorShader + "LevelAdjustment", mask: HoPostMask.Coverage),
            new(HoPostEffect.StageGrade, "舞台调色与双软光", "icon_ColorGrading_v1", ColorShader + "StageGrade", mask: HoPostMask.Coverage),
            new(HoPostEffect.ColorGradingCustom, "调色", "icon_ColorGrading_v1", ColorShader + "ColorGradingCustom"),
            new(HoPostEffect.Gradient, "渐变", "icon_Gradient_v1", ColorShader + "Gradient"),
            new(HoPostEffect.Glow, "发光", "icon_Glow_v1", ColorShader + "Glow"),
            new(HoPostEffect.ToonMap, "色调映射", "icon_ScreenEffects_v1", ColorShader + "ToonMap"),
            new(HoPostEffect.CenterColorCorrection, "中心色彩校正", "icon_CenterColorCorrection", ColorShader + "CenterColorCorrection"),
            new(HoPostEffect.Kuwahara, "桑原", "filter_v2", ColorShader + "Kuwahara"),
            new(HoPostEffect.Weather, "天气", "icon_Weather_v1", ColorShader + "Weather"),
            new(HoPostEffect.Particle, "粒子", "icon_Particle_v1", ColorShader + "Particle"),
            new(HoPostEffect.GlitchArt, "故障艺术", "icon_Distortion_v1", ColorShader + "GlitchArt"),
            new(HoPostEffect.PrismFracture, "棱镜破碎", "icon_RGBSplit_v1", ColorShader + "PrismFracture"),
            new(HoPostEffect.SpeedLines, "集中线", "icon_Flare_Ray_v1", ColorShader + "SpeedLines"),
            new(HoPostEffect.SkyGodRays, "天空神光", "icon_Flare_Ray_v1", ColorShader + "SkyGodRays"),
            new(HoPostEffect.CinematicBars, "电影黑边", "icon_ScreenEffects_v1", ColorShader + "CinematicBars"),
            new(HoPostEffect.FilmBreathGateWeave, "胶片", "icon_Film_v3", ColorShader + "FilmBreathGateWeave"),
            new(HoPostEffect.Tube, "电视", "icon_TV_v1", ColorShader + "Tube"),
            new(HoPostEffect.VHS, "VHS", "icon_VHS_v1", ColorShader + "VHS"),
            new(HoPostEffect.CRTEffects, "显示器", "icon_Monitor_v1", ColorShader + "CRTEffects"),
            new(HoPostEffect.DitheringCustom, "视频游戏", "icon_GameBoy_v1", ColorShader + "DitheringCustom"),
            new(HoPostEffect.BlueNoise, "蓝噪色块", "icon_Grain_v1", ColorShader + "BlueNoise"),
            new(HoPostEffect.SoftDiffusion, "柔焦扩散", "icon_IrisBlur_v1", ColorShader + "SoftDiffusion"),
            new(HoPostEffect.IrisBlur, "光圈模糊", "icon_IrisBlur_v1", ColorShader + "IrisBlur"),
            new(HoPostEffect.RGBBlurV2, "通道模糊", "icon_RGBBlur_v2", ColorShader + "RGBBlurV2"),
            new(HoPostEffect.RGBSplit, "RGB 分离", "icon_RGBSplit_v1", ColorShader + "RGBSplit"),
            new(HoPostEffect.RGBChannelSeparator, "RGB 通道分离", "icon_RGBChannel_RGB", ColorShader + "RGBChannelSeparator"),
            new(HoPostEffect.LensFlare, "镜头光晕", "icon_Flare_Ray_v1", ColorShader + "LensFlare"),
            new(HoPostEffect.GrainCustom, "颗粒", "icon_Grain_v1", ColorShader + "GrainCustom"),
            new(HoPostEffect.VignetteCustom, "暗角", "icon_Vignette_v1", ColorShader + "VignetteCustom"),
            new(HoPostEffect.Pixelize, "像素化", "icon_Pixel_v1", ColorShader + "Pixelize"),
            new(HoPostEffect.ChangeFrameRate, "变更帧率", "icon_FPS_v1", ColorShader + "ChangeFrameRate"),
            new(HoPostEffect.Distortion, "湍流置换", "icon_Distortion_v1", ColorShader + "Distortion"),
            new(HoPostEffect.Fisheye, "镜头畸变", "icon_FishEye_v1", ColorShader + "Fisheye"),
            new(HoPostEffect.Glass, "玻璃", "icon_Distortion_v1", ColorShader + "Glass"),
            new(HoPostEffect.GradientMap, "渐变映射", "icon_Filter_v1", ColorShader + "GradientMap"),
            new(HoPostEffect.Halftone, "网点", "icon_ScreenEffects_v1", ColorShader + "Halftone"),
            new(HoPostEffect.CustomMaterial, "自定义材质", "icon_Effects_v1", ColorShader + "LayerBlit"),
            new(HoPostEffect.DownScaleResolution, "降分辨率", null, ColorShader + "DownScaleResolution"),
            new(HoPostEffect.GateWeave, "画幅抖动", null, ColorShader + "GateWeave"),
            new(HoPostEffect.LensDistortionCustom, "镜头畸变（自定义）", null, ColorShader + "LensDistortionCustom"),
            new(HoPostEffect.MotionTrail, "运动拖影", null, ColorShader + "MotionTrail"),
            new(HoPostEffect.RGBBlur, "RGB 模糊", null, ColorShader + "RGBBlur"),
            new(HoPostEffect.SharpenAfter, "锐化（后）", null, ColorShader + "Sharpen"),
            new(HoPostEffect.RetroLookProBleedCustom, "RetroLookPro Bleed", null, ColorShader + "RetroLookProBleedCustom"),
            new(HoPostEffect.RetroLookProNoise2Custom, "RetroLookPro Noise2", null, ColorShader + "RetroLookProNoise2Custom"),
            new(HoPostEffect.RetroLookProOldFilm2Custom, "RetroLookPro Old Film 2", null, ColorShader + "RetroLookProOldFilm2Custom"),
            new(HoPostEffect.RetroLookProTVEffectCustom, "RetroLookPro TV Effect", null, ColorShader + "RetroLookProTVEffectCustom"),
            new(HoPostEffect.LED, "LED", null, ColorShader + "LED"),
            new(HoPostEffect.CameraSwitcher, "摄像头切换器", null, ColorShader + "CameraSwitcher"),
            new(HoPostEffect.TransparentBackground, "透明背景", null, ColorShader + "TransparentBackground"),
        };

        private static readonly Dictionary<HoPostEffect, HoPostEffectInfo> ByEffect = BuildIndex();
        public static IReadOnlyList<HoPostEffectInfo> All { get; } = System.Array.AsReadOnly(Definitions);

        private static Dictionary<HoPostEffect, HoPostEffectInfo> BuildIndex()
        {
            var index = new Dictionary<HoPostEffect, HoPostEffectInfo>(Definitions.Length);
            foreach (var item in Definitions) index.Add(item.Effect, item);
            return index;
        }

        public static bool TryGet(HoPostEffect effect, out HoPostEffectInfo info) => ByEffect.TryGetValue(effect, out info);
        public static HoPostEffectInfo Get(HoPostEffect effect) => ByEffect[effect];
        public static bool IsRTLightingEffect(HoPostEffect effect) =>
            TryGet(effect, out var info) && info.Stage == HoPostStage.BeforeTransparents;
    }
}
