using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.OIT
{
    [Serializable, VolumeComponentMenu(HoVolumeNames.WeightedOIT)]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    [DisplayInfo(name = HoVolumeNames.WeightedOIT)]
    public sealed class HoWeightedOITVolume : VolumeComponent, IPostProcessComponent
    {

        [InspectorName("启用"), Tooltip("为当前相机合成声明加权透明的材质。")]
        public BoolParameter enable = new(false);

        public bool IsActive() => HoVolumeActivation.IsEnabled(this, enable);
        public bool IsTileCompatible() => false;
    }
}
