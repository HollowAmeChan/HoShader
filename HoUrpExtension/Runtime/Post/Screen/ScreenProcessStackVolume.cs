using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    [Serializable]
    public sealed class ScreenProcessLayerListParameter : VolumeParameter<List<ScreenProcessLayer>>
    {
        public ScreenProcessLayerListParameter(List<ScreenProcessLayer> value, bool overrideState = false)
            : base(value, overrideState)
        {
        }

        public override void Interp(List<ScreenProcessLayer> from, List<ScreenProcessLayer> to, float t)
        {
            value = t > 0.0f ? to : from;
        }
    }

    [VolumeComponentMenu(HoVolumeNames.ScreenProcess), SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    [VolumeRequiresRendererFeatures(typeof(ScreenProcessRendererFeature))]
    [Serializable]
    [DisplayInfo(name = HoVolumeNames.ScreenProcess)]
    public sealed class ScreenProcessStackVolume : VolumeComponent, IPostProcessComponent
    {

        [InspectorName("启用"), Tooltip("启用屏幕处理图层栈。")]
        public BoolParameter Enable = new BoolParameter(false, BoolParameter.DisplayType.EnumPopup);

        [InspectorName("场景视图"), Tooltip("将屏幕处理图层应用到场景视图。")]
        public BoolParameter ShowInSceneView = new BoolParameter(true, false);

        [Tooltip("Ordered ScreenProcess layers. Unlike ImageProcess, these layers can consume semantic buffers.")]
        public ScreenProcessLayerListParameter layers = new ScreenProcessLayerListParameter(
            new List<ScreenProcessLayer>(),
            true);

        public bool IsActive()
        {
            if (!active || !Enable.value || layers.value == null)
            {
                return false;
            }

            foreach (ScreenProcessLayer layer in layers.value)
            {
                if (layer != null && layer.IsActive)
                {
                    return true;
                }
            }

            return false;
        }

        public bool IsTileCompatible()
        {
            return false;
        }
    }
}
