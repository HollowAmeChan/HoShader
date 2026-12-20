using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace HoUrpExtension.GTAO
{
    // The six slice rotations and four radial offsets (held for three frames)
    // repeat every twelve frames. Keep only the raw R8 result of each phase.
    // Temporal accumulation, rejection, spatial filtering and lighting stay live.
    internal sealed class HoGTAOPhaseHistory : System.IDisposable
    {
        internal const int Period = 12;
        private const int MaxPixels = 2048 * 2048;
        private const int SettleFrames = 3;
        private const GraphicsFormat PhaseFormat = GraphicsFormat.R8_UNorm;

        internal GraphicsBuffer Geometry { get; private set; }
        internal RTHandle Phases { get; private set; }
        internal bool ResetTiles => stationaryFrames == SettleFrames;

        private int lastFrame = -1;
        private int stationaryFrames;
        private int lastUse;
        private (Matrix4x4 view, Matrix4x4 projection, Vector4 depthToView, Vector4 lens,
            Vector4 trace, int slices, int steps, bool linear, bool attenuated) key;

        internal bool Prepare(int frame, int width, int height, int tiles, Camera camera,
            Matrix4x4 view, Matrix4x4 projection, Vector4 depthToView, HoGTAOSettings settings)
        {
            // Only cache aligned full-resolution pyramids. The frame index in the
            // shader is a float. Beyond 2^24 it can no longer address every phase.
            if (settings.resolution != HoGTAOResolution.Full || settings.debugMode != HoGTAODebugMode.Off
                || ((width | height) & 7) != 0 || (long)width * height > MaxPixels || (uint)frame >= 1u << 24
                || !SystemInfo.supports2DArrayTextures
                || !SystemInfo.IsFormatSupported(PhaseFormat, GraphicsFormatUsage.LoadStore)
                || !SystemInfo.IsFormatSupported(PhaseFormat, GraphicsFormatUsage.Render)
                || !SystemInfo.IsFormatSupported(PhaseFormat, GraphicsFormatUsage.Sample))
            {
                Dispose();
                return false;
            }

            var lens = new Vector4(camera.nearClipPlane, camera.farClipPlane, width, height);
            var trace = new Vector4(settings.worldSpaceRadius, settings.screenSpaceRadius,
                settings.thickness, camera.orthographic ? 1 : 0);
            var next = (view, projection, depthToView, lens, trace, settings.sliceCount, settings.stepCount,
                settings.useLinearThickness, settings.useAttenuation);
            // ValueTuple.Equals uses exact component equality, not approximate matrix ==.
            bool same = frame == lastFrame + 1 && key.Equals(next);
            key = next;
            lastFrame = frame;
            stationaryFrames = same ? Mathf.Min(stationaryFrames + 1, SettleFrames + 1) : 0;
            if (stationaryFrames < SettleFrames)
            {
                ReleaseIfIdle(frame);
                return false;
            }

            lastUse = frame;
            if (Phases != null && (Phases.rt == null || !Phases.rt.IsCreated() || !Geometry.IsValid()
                || Phases.rt.width != width || Phases.rt.height != height))
                Release();
            if (Phases == null)
            {
                stationaryFrames = SettleFrames;
                // One exact depth and three half normals per pixel. The final
                // entries hold tile ages. No CPU readback or probabilistic hash.
                Geometry = new GraphicsBuffer(GraphicsBuffer.Target.Structured, width * height + tiles, 12)
                    { name = "Ho GTAO previous geometry" };
                Phases = RTHandles.Alloc(width, height, slices: Period, dimension: TextureDimension.Tex2DArray,
                    colorFormat: PhaseFormat, enableRandomWrite: true, autoGenerateMips: false, name: "Ho GTAO phases");
            }
            return true;
        }

        // Other cameras can keep rendering while this view is disabled.
        internal void ReleaseIfIdle(int frame)
        {
            if (Phases != null && frame - lastUse >= Period) Release();
        }

        private void Release()
        {
            Geometry?.Dispose();
            Geometry = null;
            Phases?.Release();
            Phases = null;
        }

        public void Dispose()
        {
            Release();
            lastFrame = -1;
            stationaryFrames = 0;
            lastUse = 0;
        }
    }
}
