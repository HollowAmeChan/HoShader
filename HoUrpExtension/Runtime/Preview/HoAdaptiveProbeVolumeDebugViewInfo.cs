namespace HoUrpExtension.Debugging
{
    public static class HoAdaptiveProbeVolumeDebugViewInfo
    {
        private const string FeatureName = "AdaptiveProbeVolume";
        private const string ShaderName = "Hidden/HoUrpExtension/Debug/DebugTile";
        private const string ShaderAssetPath = "Packages/com.hoshader.urp-extension/Runtime/Preview/Shaders/HoDebugTile.shader";
        private const string MissingFallback = "APV debug view is skipped when the GeometryBuffer input is unavailable.";

        public static readonly HoDebugViewInfo[] Views =
        {
            View("apv.validity", "APV Valid", HoAdaptiveProbeVolumeDebugMode.Validity),
            View("apv.irradiance", "APV GI", HoAdaptiveProbeVolumeDebugMode.Irradiance),
            View("apv.toon-indirect", "APV Toon", HoAdaptiveProbeVolumeDebugMode.ToonIndirect)
        };

        private static HoDebugViewInfo View(string viewId, string shortName, HoAdaptiveProbeVolumeDebugMode mode)
        {
            return new HoDebugViewInfo(
                FeatureName,
                viewId,
                shortName,
                (int)mode,
                ShaderName,
                ShaderAssetPath,
                true,
                MissingFallback);
        }
    }

    public enum HoAdaptiveProbeVolumeDebugMode
    {
        Validity = 1,
        Irradiance = 2,
        ToonIndirect = 3
    }
}
