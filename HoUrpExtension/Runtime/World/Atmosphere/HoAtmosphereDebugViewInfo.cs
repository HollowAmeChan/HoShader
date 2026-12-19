using HoUrpExtension.Debugging;
namespace HoUrpExtension.Atmosphere
{
    public static class HoAtmosphereDebugViewInfo
    {

        public static readonly HoDebugViewInfo[] Views = HoDebugGrid.EnumViews<HoAtmosphereDebugMode>(
            "HoAtmosphere", "Hidden/HoUrpExtension/Atmosphere/Debug",
            "Packages/com.hoshader.urp-extension/Runtime/World/Atmosphere/Resources/HoUrpExtension/HoAtmosphereDebug.shader");
    }
}
