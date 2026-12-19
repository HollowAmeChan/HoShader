using UnityEngine;

namespace HoUrpExtension.GeometryData
{
    public enum HoGeometryDataDebugMode
    {
        [InspectorName("关闭")] Off,
        [InspectorName("GD 绑定槽")] RendererSlot,
        [InspectorName("描边方向")] OutlineDirection,
        [InspectorName("描边厚度")] OutlineThickness,
        [InspectorName("Tension 拉伸")] TensionStretch,
        [InspectorName("Tension 挤压")] TensionCompression,
        [InspectorName("Tension 角变化")] TensionAngular,
        [InspectorName("Tension 有效性")] TensionValidity,
        [InspectorName("All")] All = 255
    }
}
