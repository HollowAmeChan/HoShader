using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoLive
{
    /// <summary>Temporary show override of a Volume. Restores the exact previous
    /// instance on release and never clears a replacement installed by another owner.</summary>
    public sealed class HoLiveVolumeLease : IDisposable
    {
        readonly System.Collections.Generic.List<VolumeComponent> copies = new();
        Volume target;
        VolumeProfile previous, shared, live;
        public VolumeProfile Profile => live;
        public bool Attached => target && target.HasInstantiatedProfile() && live && target.profile == live;

        public VolumeProfile Bind(Volume volume)
        {
            if (volume && volume == target && shared == volume.sharedProfile && Attached)
                return live;
            Dispose();
            if (!volume)
                return null;
            previous = volume.HasInstantiatedProfile() ? volume.profile : null;
            shared = volume.sharedProfile;
            var source = previous ? previous : shared;
            if (!source)
                return null;
            target = volume;
            live = ScriptableObject.CreateInstance<VolumeProfile>();
            live.hideFlags = HideFlags.HideAndDontSave;
            live.name = source.name + " (HoLive)";
            foreach (var original in source.components)
            {
                if (!original)
                    continue;
                var component = UnityEngine.Object.Instantiate(original);
                component.hideFlags = HideFlags.HideAndDontSave;
                copies.Add(component);
                live.components.Add(component);
            }
            volume.profile = live;
            return live;
        }

        public void Dispose()
        {
            if (Attached)
                target.profile = previous;
            if (live)
            {
                live.components.Clear();
                CoreUtils.Destroy(live);
            }
            foreach (var component in copies)
                if (component)
                    CoreUtils.Destroy(component);
            copies.Clear();
            previous = shared = live = null;
            target = null;
        }
    }
}
