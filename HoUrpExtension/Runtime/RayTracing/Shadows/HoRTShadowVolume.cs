using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.RTShadow
{
    public enum HoRTShadowDebugMode
    {
        [InspectorName("关闭")] Off,
        [InspectorName("重建可见度")] Visibility,
        [InspectorName("原始可见度")] RawVisibility,
        [InspectorName("重建与原始差值")] Difference,
        [InspectorName("最近遮挡距离")] BlockerDistance,
        [InspectorName("接收对象身份")] Receiver,
        [InspectorName("像素状态")] Status,
        [InspectorName("Ho 接收状态")] Consumption = 7,
        [InspectorName("Ho 主光强制无遮挡")] ForceLit = 8,
        [InspectorName("Ho 主光强制全遮挡")] ForceShadow = 9,
        [InspectorName("全部视图")] All = 255
    }

    [Serializable]
    public sealed class HoRTShadowReconstructionParameter : VolumeParameter<HoRTShadowReconstruction>
    {
        public HoRTShadowReconstructionParameter(HoRTShadowReconstruction value) : base(value) { }
        public override void Interp(HoRTShadowReconstruction from, HoRTShadowReconstruction to, float t) => value = t > 0 ? to : from;
    }
    [Serializable]
    public sealed class HoRTShadowDebugModeParameter : VolumeParameter<HoRTShadowDebugMode>
    {
        public HoRTShadowDebugModeParameter(HoRTShadowDebugMode value) : base(value) { }
        public override void Interp(HoRTShadowDebugMode from, HoRTShadowDebugMode to, float t) => value = t > 0 ? to : from;
    }

    [Serializable]
    public sealed class HoRTShadowLightSelectionParameter : VolumeParameter<HoRTShadowLightSelection>
    {
        public HoRTShadowLightSelectionParameter(HoRTShadowLightSelection value) : base(value) { }
        public override void Interp(HoRTShadowLightSelection from, HoRTShadowLightSelection to, float t) => value = t > 0 ? to : from;
    }

    [Serializable, HideInInspector, VolumeComponentMenu(HoVolumeNames.RTShadow)]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    [DisplayInfo(name = HoVolumeNames.RTShadow)]
    public sealed class HoRTShadowVolume : VolumeComponent, IPostProcessComponent
    {

        [InspectorName("启用"), Tooltip("勾选覆盖并开启后为当前相机生成光追阴影。默认继承 Renderer 的投射物和灯光范围，接收面在场景组件中配置。")]
        public BoolParameter enable = new(false);
        [InspectorName("请求灯范围"), Tooltip("只覆盖当前相机的光追阴影请求。场景声明灯读取 HoRTShadowLight 组件，仍遵守 Renderer 的灯光层过滤。")]
        public HoRTShadowLightSelectionParameter lightSelection = new(HoRTShadowLightSelection.Main);
        [InspectorName("投射物层"), Tooltip("只覆盖当前相机可进入光追阴影加速结构的物体层，保留材质排除和投影开关。")]
        public LayerMaskParameter geometryLayers = new(-1);

        [InspectorName("阴影重建")]
        [Tooltip("Raw 使用原始样本数，SIGMA 无历史使用同帧估计数；增加估计数会增加完整降噪成本，稳定预览按请求执行。点光/聚光当前输出 delta 硬影。")]
        public HoRTShadowReconstructionParameter reconstruction = new(HoRTShadowReconstruction.Raw);
        [InspectorName("默认角直径（度）"), Tooltip("方向灯默认使用此角直径。灯上的 Ho RT Shadow Light 设置优先。点光源和聚光灯使用硬阴影。")]
        public ClampedFloatParameter angularDiameter = new(0, 0, 8);
        [InspectorName("原始参考样本数"), Tooltip("只在原始参考模式生效。SIGMA 每次估计只接收一个真实光源样本。")]
        public ClampedIntParameter samplesPerPixel = new(1, 1, 4096);
        [InspectorName("无历史同帧估计数"), Tooltip("仅 SIGMA 无历史使用。每次完整追踪、降噪再平均，不等待后续帧；成本随次数增加。")]
        public ClampedIntParameter singleFrameEstimates = new(1, 1, 256);
        [InspectorName("采样种子")]
        public IntParameter samplingSeed = new(0);
        [InspectorName("调试模式")]
        [Tooltip("状态图：黑=未请求、绿=有效、红=无效表面、蓝=灯域外、橙=距离不足、紫=查询错误；Blocker 无命中为蓝。Raw 是最后一个真实单样本。Ho 接收状态：绿=取样成功、蓝=未登记区域表面、红=未启用光追阴影、青=身份不匹配、橙=深度不匹配、紫=像素未请求/无效、洋红=接收分支未编译。强制明暗只隔离主光 Cast，调试结束后切回关闭。")]
        public HoRTShadowDebugModeParameter debugMode = new(HoRTShadowDebugMode.Off);
        [InspectorName("调试灯槽"), Tooltip("当前请求的生产槽，从 0 开始；对应灯名与稳定 LightId 见 Feature 运行状态。不是持久灯 ID，灯集合变化时槽会变化。无产品时显示紫色。\n\n灯槽从 0 开始，映射见 Feature 运行状态；没有当前产品时显示紫色。")]
        public MinIntParameter debugLight = new(0, 0);
        [InspectorName("距离显示上限（米）"), Tooltip("只影响距离视图：0 米黑，达到上限白；没有命中 blocker 为蓝色。")]
        public MinFloatParameter debugDistance = new(1, .0001f);
        [InspectorName("Scene View 调试")]
        public BoolParameter debugInSceneView = new(true);
        [InspectorName("Game View 调试")]
        public BoolParameter debugInGameView = new(false);

        public bool IsActive() => HoVolumeActivation.IsEnabled(this, enable);

        // Never mutate serialized Feature settings or another camera's resolved values.
        internal static HoRTShadowSettings Resolve(HoRTShadowSettings defaults, HoRTShadowVolume volume, out int overrides)
        {
            var resolved = defaults.Copy();
            overrides = 0;
            resolved.enabled = HoVolumeActivation.IsEnabled(volume, volume?.enable);
            if (volume == null || !volume.active) return resolved;
            if (volume.enable.overrideState) overrides++;
            Apply(volume.lightSelection, ref resolved.lightSelection, ref overrides);
            Apply(volume.geometryLayers, ref resolved.geometryLayers, ref overrides);
            Apply(volume.reconstruction, ref resolved.reconstruction, ref overrides);
            Apply(volume.angularDiameter, ref resolved.angularDiameter, ref overrides);
            Apply(volume.samplesPerPixel, ref resolved.samplesPerPixel, ref overrides);
            Apply(volume.singleFrameEstimates, ref resolved.singleFrameEstimates, ref overrides);
            Apply(volume.samplingSeed, ref resolved.samplingSeed, ref overrides);
            Apply(volume.debugMode, ref resolved.debugMode, ref overrides);
            Apply(volume.debugLight, ref resolved.debugLight, ref overrides);
            Apply(volume.debugDistance, ref resolved.debugDistance, ref overrides);
            Apply(volume.debugInSceneView, ref resolved.debugInSceneView, ref overrides);
            Apply(volume.debugInGameView, ref resolved.debugInGameView, ref overrides);
            return resolved;
        }
        private static void Apply<T>(VolumeParameter<T> parameter, ref T value, ref int count)
        { if (parameter.overrideState) { value = parameter.value; count++; } }
    }
}
