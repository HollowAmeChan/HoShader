using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoUrpExtension.RT
{
    // Keep the latest view alongside the consumer resources. Even after a scene is
    // disabled, that view knows which GPU fence must pass before disposal.
    internal sealed class HoRTCameraContexts<T> where T : class, IDisposable, new()
    {
        private readonly Dictionary<Camera, (long lifetime, HoRTView view, T state)> entries = new();
        private readonly List<Camera> destroyed = new();

        internal T Last { get; private set; }

        internal T ForCamera(Camera camera) =>
            camera != null && entries.TryGetValue(camera, out var entry) ? entry.state : null;

        internal HoRTView ViewForCamera(Camera camera) =>
            camera != null && entries.TryGetValue(camera, out var entry) ? entry.view : default;

        internal T Acquire(Camera camera, HoRTView view)
        {
            long lifetime = view.Scene.Lifetime;
            if (entries.TryGetValue(camera, out var existing) && existing.lifetime != lifetime)
            {
                Release(camera);
                existing = default;
            }
            var state = existing.state ?? new T();
            entries[camera] = (lifetime, view, state);
            Last = state;
            return state;
        }

        internal void Release(Camera camera)
        {
            if (!entries.Remove(camera, out var entry)) return;
            if (ReferenceEquals(Last, entry.state)) Last = null;
            entry.view.ReleaseAfterUse(entry.state);
        }

        internal void ReleaseDestroyedCameras()
        {
            foreach (var camera in entries.Keys)
                if (camera == null) destroyed.Add(camera);
            foreach (var camera in destroyed) Release(camera);
            destroyed.Clear();
        }

        internal void Clear()
        {
            foreach (var entry in entries.Values) entry.view.ReleaseAfterUse(entry.state);
            entries.Clear();
            Last = null;
        }
    }
}
