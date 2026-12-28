using UnityEngine;

namespace HoUrpExtension.PlanarReflection
{
    public static class HoPlanarReflectionPreview
    {
        /// <summary>Only valid while recording the nested reflection camera.
        /// Never assumes that the last game camera owns another view's capture.</summary>
        public static Camera SourceFor(Camera captureCamera) => HoPlanarReflectionCapture.SourceFor(captureCamera);

        public static bool TryGetProbeTexture(Camera camera, HoPlanarReflectionProbe probe, out RenderTexture texture) =>
            HoPlanarReflectionProbeScheduler.TryGetTexture(camera, probe, out texture);
    }
}
