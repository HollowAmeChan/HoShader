using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.Atmosphere
{
    public enum HoAtmosphereDebugMode
    {
        Off, Radiance, Directions, Availability,
        [InspectorName("介质密度切片")] MediumDensity,
        [InspectorName("介质激活切片")] MediumActivation,
        All = 255
    }

    [Serializable]
    public sealed class HoAtmosphereDebugModeParameter : VolumeParameter<HoAtmosphereDebugMode>
    {
        public HoAtmosphereDebugModeParameter(HoAtmosphereDebugMode value, bool state = false) : base(value, state) { }
        public override void Interp(HoAtmosphereDebugMode from, HoAtmosphereDebugMode to, float t) => value = t > 0 ? to : from;
    }

    [Serializable, VolumeComponentMenu(HoVolumeNames.Atmosphere)]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    [DisplayInfo(name = HoVolumeNames.Atmosphere)]
    public sealed class HoAtmosphereVolume : VolumeComponent, IPostProcessComponent
    {

        [InspectorName("环境输入启用"), Tooltip("在大气已开启时提供环境辐射。关闭此项保留区域介质。")]
        public BoolParameter environmentInput = new BoolParameter(true);
        [InspectorName("使用烘焙遮挡"), Tooltip("允许标记的固定背景灯读取当前区域的遮挡数据。无效或过期时逐灯回到实时。")]
        public BoolParameter bakedVisibility = new BoolParameter(false);

        [InspectorName("启用"), Tooltip("为当前相机发布体积介质和所选环境输入。")]
        public BoolParameter enable = new BoolParameter(false);
        public MinFloatParameter intensity = new MinFloatParameter(1, 0);
        public ColorParameter tint = new ColorParameter(Color.white, true, false, false);
        [Tooltip("世界空间水平旋转（度）；未覆盖时使用 feature 默认值。")]
        public FloatParameter rotationY = new FloatParameter(0);
        public HoAtmosphereDebugModeParameter debugMode = new HoAtmosphereDebugModeParameter(HoAtmosphereDebugMode.Off);
        public BoolParameter debugInSceneView = new BoolParameter(true);
        public BoolParameter debugInGameView = new BoolParameter(true);
        public bool IsActive() => HoVolumeActivation.IsEnabled(this, enable);
    }
}
