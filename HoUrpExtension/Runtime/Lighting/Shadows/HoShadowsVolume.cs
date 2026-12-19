using System;
using HoUrpExtension.CharacterShadow;
using HoUrpExtension.RTShadow;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.Shadows
{
    [Serializable]
    public sealed class HoShadowsDebugModeParameter : VolumeParameter<HoShadowsDebugMode>
    {
        public HoShadowsDebugModeParameter(HoShadowsDebugMode value, bool overrideState = false)
            : base(value, overrideState) { }
    }

    [Serializable, VolumeComponentMenu(HoVolumeNames.Shadows)]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    [DisplayInfo(name = HoVolumeNames.Shadows)]
    public sealed class HoShadowsVolume : VolumeComponent, IPostProcessComponent
    {

        [InspectorName("启用 Ho Shadows"), Tooltip("逐相机控制 Ho Shadows 的解析与发布。关闭时保留 URP 自身的阴影生产及材质的烘焙阴影。")]
        public BoolParameter enable = new(false);

        [InspectorName("附加灯预算"), Tooltip("设置常规阴影最多处理的点光源和聚光灯数量。设为 0 可停用附加灯阴影解析。")]
        public NoInterpClampedIntParameter additionalLightBudget = new(4, 0, 16);

        [InspectorName("早队列透明接收")]
        public BoolParameter earlyTransparentShadows = new(true);
        [InspectorName("常规透明接收")]
        public BoolParameter transparentEyeShadows = new(true);
        [InspectorName("加权 OIT 接收")]
        public BoolParameter weightedOitShadows = new(true);

        [InspectorName("角色局部阴影"), Tooltip("按角色接收区生成图集。Ho 材质的不透明接收需要几何缓冲中的材质表面与区域遮罩。可单独开启。")]
        public BoolParameter characterShadows = new(false);
        [InspectorName("常规阴影")] public BoolParameter regularShadows = new(false);
        [InspectorName("角色直接采样软边（米）")] public ClampedFloatParameter characterSoftnessWorld = new(.005f,0,.2f);
        [InspectorName("角色预览")] public HoCharacterShadowDebugModeParameter characterDebugMode = new(HoCharacterShadowDebugMode.Off);
        [InspectorName("场景视图")] public BoolParameter characterDebugInSceneView = new(true);
        [InspectorName("游戏视图")] public BoolParameter characterDebugInGameView = new(false);
        [InspectorName("角色图块")] public ClampedIntParameter characterDebugCharacter = new(0,0,15);
        [InspectorName("单角色分辨率")]
        public HoCharacterShadowResolutionParameter characterResolution = new(HoCharacterShadowResolution.R2048);
        [InspectorName("角色阴影软边（纹素）"), Tooltip("以角色图块纹素为单位的固定 PCF 半径。适用于软阴影灯。")]
        public ClampedFloatParameter characterSoftnessRadius = new(HoShadowsCharacterSettings.DefaultPcfRadius, 1, 2);

        [InspectorName("接收光追阴影"), Tooltip("允许常规阴影使用 Ho RTShadow 或托管模式的逐灯结果。")]
        public BoolParameter rayTracedShadows = new(true);

        [InspectorName("托管光追阴影"), Tooltip("由 Ho Shadows 计算当前相机的光追阴影。开启托管时，独立光追阴影会让出当前相机，不会重复计算。")]
        public BoolParameter managedRayTracedShadows = new(false);
        [InspectorName("RT 阴影重建")]
        public HoRTShadowReconstructionParameter rayTracedReconstruction = new(HoRTShadowReconstruction.Raw);
        [InspectorName("主光角直径（度）")]
        public ClampedFloatParameter rayTracedAngularDiameter = new(0, 0, 8);
        [InspectorName("原始参考样本数")]
        public ClampedIntParameter rayTracedSamplesPerPixel = new(1, 1, 4096);
        [InspectorName("同帧估计数")]
        public ClampedIntParameter rayTracedSingleFrameEstimates = new(1, 1, 256);
        [InspectorName("采样种子")]
        public IntParameter rayTracedSamplingSeed = new(0);

        [InspectorName("调试模式")]
        public HoShadowsDebugModeParameter debugMode = new(HoShadowsDebugMode.Off);
        [InspectorName("附加灯结果槽"), Tooltip("按当前相机已解析的槽位选择，从 0 开始。灯集合变化时槽位可变。")]
        public NoInterpClampedIntParameter debugLightSlot = new(0, 0, 15);
        [InspectorName("场景视图")]
        public BoolParameter debugInSceneView = new(true);
        [InspectorName("游戏视图")]
        public BoolParameter debugInGameView = new(false);

        public bool IsActive() => HoVolumeActivation.IsEnabled(this, enable) && (regularShadows.value || characterShadows.value);

        internal static HoShadowsVolume GetActive(VolumeStack stack)
        {
            var volume = stack?.GetComponent<HoShadowsVolume>();
            return volume != null && volume.active ? volume : null;
        }

        internal static T Value<T>(VolumeParameter<T> parameter, T fallback) =>
            parameter != null && parameter.overrideState ? parameter.value : fallback;

        internal bool ShowsRegularPreview(CameraType type) =>
            regularShadows.value && debugMode.value != HoShadowsDebugMode.Off &&
            (type == CameraType.SceneView ? debugInSceneView.value : type == CameraType.Game && debugInGameView.value);

        internal bool HasDebugOverride => debugMode.overrideState;

        internal bool ProducesRayTracedShadows =>
            HoVolumeActivation.IsEnabled(this, enable)
            && regularShadows.value && HoVolumeActivation.IsEnabled(this, managedRayTracedShadows) && rayTracedShadows.value;

        internal void ApplyRayTracedSettings(HoRTShadowSettings settings, ref int overrides)
        {
            settings.enabled = ProducesRayTracedShadows;
            if (managedRayTracedShadows.overrideState || rayTracedShadows.overrideState) overrides++;
            Apply(rayTracedReconstruction, ref settings.reconstruction, ref overrides);
            Apply(rayTracedAngularDiameter, ref settings.angularDiameter, ref overrides);
            Apply(rayTracedSamplesPerPixel, ref settings.samplesPerPixel, ref overrides);
            Apply(rayTracedSingleFrameEstimates, ref settings.singleFrameEstimates, ref overrides);
            Apply(rayTracedSamplingSeed, ref settings.samplingSeed, ref overrides);
            if (HasDebugOverride) settings.debugMode = HoRTShadowDebugMode.Off;
        }

        private static void Apply<T>(VolumeParameter<T> parameter, ref T destination, ref int overrides)
        {
            if (!parameter.overrideState) return;
            destination = parameter.value;
            overrides++;
        }
    }
}
