using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.Spatial
{
    // The source owns the persistent cache. Request it only after a light matches its bake.
    internal interface IHoSpatialSource
    {
        HoSpatialBinding Binding { get; }
        Transform[] StaticRoots { get; }
        HoSpatialCache VisibilityCache { get; }
    }

    internal struct HoVisibilityView
    {
        internal TextureHandle texture;
        internal BufferHandle pages;
        internal HoSpatialGrid grid;
        internal HoSpatialLayout layout;
    }

    // Views are strictly camera-local. Persistent GPU objects belong to the active region.
    internal sealed class HoSpatialResources : ContextItem
    {
        private readonly HoVisibilityView[] views = new HoVisibilityView[HoSpatialBake.LightLimit];
        private HoSpatialBinding binding;
        private IHoSpatialSource source;
        private bool? valid;

        internal void Publish(IHoSpatialSource owner)
        {
            source = owner;
            binding = owner.Binding;
        }

        internal bool TryImport(RenderGraph graph, Light light, int resolution, out HoVisibilityView view)
        {
            view = default;
            // An interface reference alone cannot detect a destroyed Unity component.
            if (binding == null || (source is Object owner && !owner)) return false;
            valid ??= SystemInfo.supports3DTextures &&
                SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Sample) &&
                SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Linear) && binding.Matches(source.StaticRoots);
            if (!valid.Value) return false;
            var asset = binding.asset;
            for (int i = 0; i < binding.lights.Length; i++)
            {
                if (binding.lights[i] != light) continue;
                var field = asset.fields[i];
                if (field == null || !field.Matches(light, resolution) ||
                    !HoSpatialGrid.TryCreate(asset.localToWorld, asset.regionSize, asset.spacing, light, out var grid) ||
                    !field.IsComplete(grid)) return false;
                if (!views[i].texture.IsValid())
                {
                    var cache = source.VisibilityCache;
                    var handle = cache.Acquire(asset, i);
                    if (handle == null)
                    {
                        // Keep the whole camera on realtime if loading completes part-way through recording.
                        if (cache.Loading) valid = false;
                        return false;
                    }
                    var pages = cache.Pages(i);
                    views[i] = new HoVisibilityView
                    {
                        grid = grid,
                        layout = field.layout,
                        texture = graph.ImportTexture(handle),
                        pages = pages == null ? default : graph.ImportBuffer(pages)
                    };
                }
                view = views[i];
                return view.texture.IsValid() && (!field.layout.sparse || view.pages.IsValid());
            }
            return false;
        }

        public override void Reset()
        {
            binding = null;
            source = null;
            valid = null;
            System.Array.Clear(views, 0, views.Length);
        }
    }
}
