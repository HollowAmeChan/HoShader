using HoUrpExtension.Debugging;
namespace HoUrpExtension.GeometryData
{
    public static class HoGeometryDataDebugViewInfo
    {

        public static readonly HoDebugViewInfo[] Views = HoDebugGrid.EnumViews<HoGeometryDataDebugMode>(
            "GeometryData", "Hidden/Ho-GeometryData/Debug",
            "Packages/com.hoshader.urp-extension/Runtime/Surfaces/GeometryData/Resources/HoGeometryDataDebug.shader");
    }
}
