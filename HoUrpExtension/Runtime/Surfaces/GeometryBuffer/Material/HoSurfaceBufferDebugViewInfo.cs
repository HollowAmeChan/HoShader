using HoUrpExtension.Debugging;
using HoUrpExtension.GeometryBuffer;

namespace HoUrpExtension.SurfaceBuffer
{
    public static class HoSurfaceBufferDebugViewInfo
    {
        /// <summary>
        /// SB 的视图登记：六张数值图、owner 对齐及 surface semantic lane。
        /// mode 值与 `HoSurfaceBufferDebugMode` 一一对应，模块内 All 平铺视图与 Volume 的整屏调试**共用同一套 mode**。
        /// </summary>
        public static readonly HoDebugViewInfo[] Views =
        {
            new("Color", (int)HoSurfaceBufferDebugMode.Color),
            new("Nrm", (int)HoSurfaceBufferDebugMode.Normal),
            new("Mat", (int)HoSurfaceBufferDebugMode.Material),
            new("Refl", (int)HoSurfaceBufferDebugMode.Reflection),
            new("Class", (int)HoSurfaceBufferDebugMode.Classification),
            new("Owner", (int)HoSurfaceBufferDebugMode.Owner),
            new("ClassId", (int)HoSurfaceBufferDebugMode.ClassId),
            new("SemOwner", (int)HoSurfaceBufferDebugMode.SemanticOwner),
            new("SemLanes", (int)HoSurfaceBufferDebugMode.SemanticLanes),
            new("Emit", (int)HoSurfaceBufferDebugMode.Emission),
            new("Depth", (int)HoSurfaceBufferDebugMode.Depth),
            new("GeomMatch", (int)HoSurfaceBufferDebugMode.GeometryAssociation),
            new("GeoNrm", (int)HoSurfaceBufferDebugMode.GeometryNormal)
        };
    }
}
