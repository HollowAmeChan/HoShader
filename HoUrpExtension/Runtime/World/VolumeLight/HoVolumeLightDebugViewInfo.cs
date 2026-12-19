using HoUrpExtension.Debugging;
namespace HoUrpExtension.VolumeLight
{
    public static class HoVolumeLightDebugViewInfo
    {

        public static readonly HoDebugViewInfo[] Views = HoDebugGrid.EnumViews<HoVolumeLightDebugMode>(
            "Ho-VolumeLight", "Hidden/HoUrpExtension/VolumeLight/SolarHD",
            "Packages/com.hoshader.urp-extension/Runtime/World/VolumeLight/Resources/HoVolumeLightSolarHD.shader");
    }
}
