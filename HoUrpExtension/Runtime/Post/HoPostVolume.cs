using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    [Serializable]
    public sealed class HoPostLayerListParameter : VolumeParameter<List<HoPostLayer>>
    {
        public HoPostLayerListParameter(List<HoPostLayer> value, bool overrideState = false)
            : base(value, overrideState)
        {
        }

        public override void Interp(List<HoPostLayer> from, List<HoPostLayer> to, float t)
        {
            value = t > 0.0f ? to : from;
        }
    }

    [VolumeComponentMenu(HoVolumeNames.Post), SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    [VolumeRequiresRendererFeatures(typeof(HoPostRendererFeature))]
    [Serializable]
    [DisplayInfo(name = HoVolumeNames.Post)]
    public sealed class HoPostVolume : VolumeComponent, IPostProcessComponent
    {

        [InspectorName("启用图层"), Tooltip("勾选覆盖并开启后执行列表中的图层。")]
        public BoolParameter Enable = new BoolParameter(false, BoolParameter.DisplayType.EnumPopup);

        [InspectorName("仅使用 Ho 后处理"), Tooltip("由 Ho 接管图像效果。此设置独立于图层启用状态，并保留抗锯齿和升采样。")]
        public BoolParameter ReplaceBuiltinPostProcessing = new BoolParameter(false, false);

        [InspectorName("沿用相机打包 HDR"), Tooltip("输入已是 R11G11B10 浮点时，主图层输出沿用此格式。只保留非负 RGB，逐层写入会有精度损失。其他输入仍使用带 Alpha 的高精度中间纹理。")]
        public BoolParameter PreservePackedHdr = new BoolParameter(false, false);

        [InspectorName("场景视图"), Tooltip("是否让 Scene View 也应用这个后处理栈。")]
        public BoolParameter ShowInSceneView = new BoolParameter(true, false);

        [Tooltip("光追混合在透明物前执行。其余图层在后处理阶段按列表顺序执行。")]
        public HoPostLayerListParameter layers = new HoPostLayerListParameter(
            new List<HoPostLayer>(),
            true);

        public bool IsActive()
        {
            if (!HoVolumeActivation.IsEnabled(this, Enable) || layers.value == null)
            {
                return false;
            }

            foreach (HoPostLayer layer in layers.value)
            {
                if (layer != null && layer.IsActive)
                {
                    return true;
                }
            }

            return false;
        }

    }
}
