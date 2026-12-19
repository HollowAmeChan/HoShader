using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace HoUrpExtension.VolumeLight
{
    /// <summary>Last recorded local-volume work for one camera, not a GPU timing or a surface-shadow budget.</summary>
    public struct HoVolumeLightCameraStats
    {
        public int Frame { get; internal set; }
        public int VisibleLights { get; internal set; }
        public int ActiveSources { get; internal set; }
        public int Draws { get; internal set; }
        public int Skipped => ActiveSources - Draws;
        public int SD { get; internal set; }
        public int HD { get; internal set; }
        public int Spot { get; internal set; }
        public int Point { get; internal set; }
        /// <summary>Draws requesting a URP spot cookie. Final atlas residency is resolved by URP on the GPU.</summary>
        public int Cookies { get; internal set; }
        public int ShadowFaces { get; internal set; }
        public long ShadowTexels { get; internal set; }
        /// <summary>Approximate raster coverage, before ray rejection, MSAA or depth tests.</summary>
        public long RasterPixels { get; internal set; }
        public long FullscreenPixels { get; internal set; }
        public string Status { get; internal set; }
    }

    /// <summary>Camera-local snapshots of the local volume pass. Query after the camera has rendered.</summary>
    public static class HoVolumeLightDiagnostics
    {
        // No camera, lamp or graph resource is retained by these values.
        private static readonly ConditionalWeakTable<Camera, Snapshot> Snapshots = new();

        public static bool TryGet(Camera camera, out HoVolumeLightCameraStats stats)
        {
            if (camera && Snapshots.TryGetValue(camera, out var entry))
            {
                stats = entry.stats;
                return true;
            }
            stats = default;
            return false;
        }

        internal static bool TryGetStatus(Camera camera, HoVolumeLightSource source, out string status)
        {
            status = null;
            if (!camera || !source || !source.isActiveAndEnabled || !Snapshots.TryGetValue(camera, out var entry))
                return false;
            return entry.sources.TryGetValue(source.GetInstanceID(), out status);
        }

        internal sealed class Snapshot
        {
            internal HoVolumeLightCameraStats stats;
            internal readonly Dictionary<int, string> sources = new();

            internal void Set(HoVolumeLightSource source, string message)
            {
                source.Status = message;
                sources[source.GetInstanceID()] = message;
            }

            internal void SkipAll(string reason)
            {
                stats.Status = reason;
                foreach (var source in HoVolumeLightSource.Active)
                    if (source && source.isActiveAndEnabled) Set(source, reason);
            }
        }

        internal static Snapshot Begin(Camera camera, int visible)
        {
            var snapshot = Snapshots.GetOrCreateValue(camera);
            snapshot.sources.Clear();
            snapshot.stats = new HoVolumeLightCameraStats
            {
                Frame = Time.frameCount, VisibleLights = visible,
                ActiveSources = HoVolumeLightSource.Active.Count, Status = "已记录"
            };
            return snapshot;
        }

        internal static void Remove(Camera camera)
        {
            if (camera) Snapshots.Remove(camera);
        }
    }
}
