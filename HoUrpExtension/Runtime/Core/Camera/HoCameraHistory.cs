using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.CameraOutput
{
    /// <summary>
    /// Per-camera cut notifications. A temporal consumer remembers its last version,
    /// and invalidates once when the version changes. No retained camera registry.
    /// Call on the main thread, outside rendering, before sampling the new shot.
    /// </summary>
    public static class HoCameraHistory
    {
        sealed class Stamp { public uint Value; }
        static readonly ConditionalWeakTable<Camera, Stamp> Stamps = new();
        internal static event Action<Camera> ClearRequested;

        public static uint Version(Camera camera)
            => camera && Stamps.TryGetValue(camera, out var stamp) ? stamp.Value : 0u;

        public static void Cut(Camera camera, bool clearOutput = false)
        {
            if (!camera) return;
            var stamp = Stamps.GetValue(camera, static _ => new Stamp());
            unchecked { ++stamp.Value; }
            if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)) data.resetHistory = true;
            if (clearOutput) ClearRequested?.Invoke(camera);
        }

        internal static bool Changed(Camera camera, ref uint previous)
        {
            uint now = Version(camera);
            if (now == previous) return false;
            previous = now;
            return true;
        }
    }
}
