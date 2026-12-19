using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using HoUrpExtension.AttributeComposite;

namespace HoUrpExtension.ObjectBuffer
{
    // Ranked identities and per-sample input for the current camera.
    internal sealed class HoObjectBufferRenderGraphResources : ContextItem
    {
        public TextureHandle id0Texture = TextureHandle.nullHandle;
        public TextureHandle id1Texture = TextureHandle.nullHandle;
        public TextureHandle coverageTexture = TextureHandle.nullHandle;
        // Only the producer-side association reducer reads this; screen consumers keep ranked single-sample inputs.
        public TextureHandle identitySampleTexture = TextureHandle.nullHandle;
        public HoSemanticSampleDomain sampleDomain;

        public bool HasRequiredTextures =>
            id0Texture.IsValid() && id1Texture.IsValid() && coverageTexture.IsValid();

        public override void Reset()
        {
            id0Texture = TextureHandle.nullHandle;
            id1Texture = TextureHandle.nullHandle;
            coverageTexture = TextureHandle.nullHandle;
            identitySampleTexture = TextureHandle.nullHandle;
            sampleDomain = default;
        }
    }
}
