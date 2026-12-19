using UnityEngine;

namespace HoUrpExtension.PlanarReflection
{
    public static class HoPlanarReflectionPreview
    {
        public static bool TryGetProbeTexture(Camera camera, HoPlanarReflectionProbe probe, out RenderTexture texture) =>
            HoPlanarReflectionProbeScheduler.TryGetTexture(camera, probe, out texture);
    }
}
