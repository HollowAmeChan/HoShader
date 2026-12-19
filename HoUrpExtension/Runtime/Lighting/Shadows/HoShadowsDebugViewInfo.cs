using HoUrpExtension.Debugging;
using UnityEngine;

namespace HoUrpExtension.Shadows
{
    public enum HoShadowsDebugMode
    {
        [InspectorName("关闭")] Off = 0,
        [InspectorName("主光实时可见度")] MainVisibility = 1,
        [InspectorName("主光阴影来源")] MainSource = 2,
        [InspectorName("主光实时可见度（含 RT）")] FullMainVisibility = 3,
        [InspectorName("主光阴影来源（含 RT）")] FullMainSource = 4,
        [InspectorName("附加光实时可见度")] AdditionalVisibility = 5,
        [InspectorName("附加光阴影来源")] AdditionalSource = 6
    }

    public static class HoShadowsDebugViewInfo
    {
        internal const string ShaderResource = "HoShadowsDebug";
        internal const string PassName = "Ho-Shadows Debug";

        public static readonly HoDebugViewInfo[] Views = HoDebugGrid.EnumViews<HoShadowsDebugMode>(
            "Shadows", "Hidden/HoShadows/Debug",
            "Packages/com.hoshader.urp-extension/Runtime/Lighting/Shadows/Resources/HoShadowsDebug.shader", "主光可见度", "主光来源", "Full 主光可见度", "Full 主光来源", "附加灯可见度", "附加灯来源");
    }
}
