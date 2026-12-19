using HoUrpExtension.Debugging;

namespace HoUrpExtension.SubsurfaceScattering
{
    public static class HoSubsurfaceScatteringDebugViewInfo
    {
        public static readonly HoDebugViewInfo[] Views =
        {
            new("Mask", (int)HoSubsurfaceScatteringDebugMode.Mask),
            new("Input", (int)HoSubsurfaceScatteringDebugMode.Source),
            new("Diff", (int)HoSubsurfaceScatteringDebugMode.Diffusion),
            new("Trans", (int)HoSubsurfaceScatteringDebugMode.Transmission),
            new("Gate", (int)HoSubsurfaceScatteringDebugMode.TransmissionGate),
            new("Comp", (int)HoSubsurfaceScatteringDebugMode.CompositeWeight),
            new("Profile", (int)HoSubsurfaceScatteringDebugMode.ProfileId),
            new("Thick", (int)HoSubsurfaceScatteringDebugMode.Thickness),
            new("Radius", (int)HoSubsurfaceScatteringDebugMode.ProfileRadius),
            new("Dir", (int)HoSubsurfaceScatteringDebugMode.TransmissionDirection),
            new("Rim", (int)HoSubsurfaceScatteringDebugMode.TransmissionRim)
        };
    }
}
