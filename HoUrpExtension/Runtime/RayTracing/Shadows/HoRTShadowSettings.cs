using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoUrpExtension.RTShadow
{
    public enum HoRTShadowReconstruction
    {
        [InspectorName("原始参考")] Raw,
        [InspectorName("SIGMA 无历史")] SigmaSingleFrame,
        [InspectorName("SIGMA 稳定预览")] SigmaPreview
    }
    public enum HoRTShadowLightSelection
    {
        [InspectorName("主方向灯")] Main,
        [InspectorName("场景声明灯")] Declared,
        [InspectorName("全部支持灯")] AllSupported
    }
    [Serializable]
    public sealed class HoRTShadowSettings
    {
        [System.NonSerialized] internal bool enabled;
        [InspectorName("Scene View")] public bool inSceneView = true;
        [InspectorName("请求灯范围")] public HoRTShadowLightSelection lightSelection = HoRTShadowLightSelection.Main;
        [InspectorName("灯所在层")] public LayerMask lightLayers = -1;
        [InspectorName("投射物层")] public LayerMask geometryLayers = -1;
        [InspectorName("排除投射材质")] public List<Material> excludedRayMaterials = new();
        [InspectorName("射线偏移（米）"), Min(0.000001f), Tooltip("沿出射侧网格法线移动起点，并作为沿射线的最小距离，减少掠射角自遮挡。过大会丢失紧贴表面的真实细影。")]
        public float rayBias = .0001f;
        [InspectorName("射线距离上限（米）"), Range(.01f, 65504)] public float maxDistance = 10000;
        [InspectorName("光源角直径（度）"), Range(0, 8)] public float angularDiameter;
        [InspectorName("原始参考样本数"), Range(1, 4096), Tooltip("只用于原始参考。SIGMA 按官方统计契约每像素输入一个真实光源样本。")]
        public int samplesPerPixel = 1;
        [InspectorName("采样种子")] public int samplingSeed;
        [InspectorName("阴影重建")] public HoRTShadowReconstruction reconstruction = HoRTShadowReconstruction.Raw;
        [InspectorName("无历史同帧估计数"), Range(1, 256), Tooltip("只用于 SIGMA 无历史模式。每次追单个灯样本并独立降噪，再平均线性可见度；原始遮挡统计约束薄影丢失，成本随次数增加，不等待后续帧。")]
        public int singleFrameEstimates = 1;
        [InspectorName("调试模式")] public HoRTShadowDebugMode debugMode;
        [InspectorName("调试灯槽"), Min(0)] public int debugLight;
        [InspectorName("距离显示上限（米）"), Min(.0001f)] public float debugDistance = 1;
        [InspectorName("Scene View 调试")] public bool debugInSceneView = true;
        [InspectorName("Game View 调试")] public bool debugInGameView;
        internal HoRTShadowSettings Copy()
        {
            var copy = (HoRTShadowSettings)MemberwiseClone();
            copy.excludedRayMaterials = excludedRayMaterials != null ? new List<Material>(excludedRayMaterials) : new List<Material>();
            return copy;
        }
    }
}
