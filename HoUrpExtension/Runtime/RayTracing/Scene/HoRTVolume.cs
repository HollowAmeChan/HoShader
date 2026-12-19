using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.RT
{
    [Serializable, VolumeComponentMenu(HoVolumeNames.RT)]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    [DisplayInfo(name = HoVolumeNames.RT)]
    public sealed class HoRTVolume : VolumeComponent, IPostProcessComponent
    {

        [InspectorName("启用")]
        [Tooltip("勾选覆盖并开启后准备光追场景。RTDI、RTGI 和光追阴影各自需要单独开启。")]
        public BoolParameter enable = new(false);

        public bool IsActive() => enable.value;
        public bool IsTileCompatible() => false;
    }
}
