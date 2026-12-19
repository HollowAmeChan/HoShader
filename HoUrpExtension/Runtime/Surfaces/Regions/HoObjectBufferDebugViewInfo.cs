using HoUrpExtension.Debugging;

namespace HoUrpExtension.ObjectBuffer
{
    public static class HoObjectBufferDebugViewInfo
    {
        /// <summary>
        /// 每个通道都要有视图：没有视图的成本与错误都只能在 Frame Debugger 里猜。
        /// ID 视图按 palette 的显示色上色，所以"未注册"会直接显示成洋红的 unknown 行。
        /// </summary>
        public static readonly HoDebugViewInfo[] Views =
        {
            new("ID0", (int)HoObjectBufferDebugMode.Id0),
            new("ID1", (int)HoObjectBufferDebugMode.Id1),
            new("ID2", (int)HoObjectBufferDebugMode.Id2),
            new("ID3", (int)HoObjectBufferDebugMode.Id3),
            new("Cov", (int)HoObjectBufferDebugMode.CoverageTotal),
            new("CovL", (int)HoObjectBufferDebugMode.CoverageLayers),
            new("Sel", (int)HoObjectBufferDebugMode.Selection),
            new("Pal", (int)HoObjectBufferDebugMode.PaletteRow),
            new("Valid", (int)HoObjectBufferDebugMode.Valid),
            new("N", (int)HoObjectBufferDebugMode.SampleCount)
        };
    }
}
