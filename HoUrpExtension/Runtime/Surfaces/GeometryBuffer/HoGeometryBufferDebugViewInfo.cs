using HoUrpExtension.Debugging;

namespace HoUrpExtension.GeometryBuffer
{
    public static class HoGeometryBufferDebugViewInfo
    {
        public static readonly HoDebugViewInfo[] Views =
        {
            new("Cover", (int)HoGeometryBufferDebugMode.Coverage),
            new("Depth", (int)HoGeometryBufferDebugMode.LinearDepth),
            new("Normal", (int)HoGeometryBufferDebugMode.WorldNormal),
            new("NValid", (int)HoGeometryBufferDebugMode.NormalValidity),
            new("OLNormal", (int)HoGeometryBufferDebugMode.OutlineNormal),
            new("OLDepth", (int)HoGeometryBufferDebugMode.OutlineLinearDepth),
            new("Sky", (int)HoGeometryBufferDebugMode.SkyRadiance),
            new("SkyA", (int)HoGeometryBufferDebugMode.SkyContribution)
        };
    }
}
