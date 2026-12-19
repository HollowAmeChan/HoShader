using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.PostProcessing
{
    /// <summary>
    /// Frame-local publication contract between RT lighting producers and the
    /// early post-processing pass. Products remain owned by their producer;
    /// this item only borrows their RenderGraph handles.
    /// </summary>
    internal sealed class HoLightingProducts : ContextItem
    {
        internal TextureHandle directDiffuse = TextureHandle.nullHandle;
        internal TextureHandle directSpecular = TextureHandle.nullHandle;
        internal TextureHandle indirectDiffuse = TextureHandle.nullHandle;
        internal bool directEnabled;
        internal bool indirectEnabled;

        internal void PublishDirectProduct(TextureHandle diffuse, TextureHandle specular)
        {
            directDiffuse = diffuse;
            directSpecular = specular;
            directEnabled = directDiffuse.IsValid() && directSpecular.IsValid();
        }

        internal void PublishIndirectProduct(TextureHandle diffuse)
        {
            indirectDiffuse = diffuse;
            indirectEnabled = indirectDiffuse.IsValid();
        }

        internal bool HasAnyProduct =>
            (directEnabled && directDiffuse.IsValid() && directSpecular.IsValid()) ||
            (indirectEnabled && indirectDiffuse.IsValid());

        public override void Reset()
        {
            directDiffuse = TextureHandle.nullHandle;
            directSpecular = TextureHandle.nullHandle;
            indirectDiffuse = TextureHandle.nullHandle;
            directEnabled = false;
            indirectEnabled = false;
        }
    }

}
