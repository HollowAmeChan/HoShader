using HoUrpExtension.Debugging;
namespace HoUrpExtension.GTAO
{
    public static class HoGTAODebugViewInfo
    {

        public static readonly HoDebugViewInfo[] Views = HoDebugGrid.EnumViews<HoGTAODebugMode>(
            "GTAO", "Hidden/HoUrpExtension/HoGTAO/DebugView",
            "Packages/com.hoshader.urp-extension/Runtime/Lighting/AO/GTAO/Resources/HoUrpExtension/HoGTAODebug.shader");
    }
}
