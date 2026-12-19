using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoUrpExtension.GTAO
{
    // A standalone camera has no matching screen-space AO unless it runs its own producer.
    internal readonly struct HoAOStandaloneCameraScope : IDisposable
    {
        private readonly ScriptableRenderContext context;
        private readonly Texture texture;
        private readonly float available;

        internal HoAOStandaloneCameraScope(ScriptableRenderContext context)
        {
            this.context = context;
            texture = Shader.GetGlobalTexture(HoGTAOShaderConstants.AOTextureId);
            available = Shader.GetGlobalFloat(HoGTAOShaderConstants.AOAvailableId);
            HoAOGlobalState.Bind(context, Texture2D.whiteTexture, 0f);
        }

        public void Dispose()
        {
            HoAOGlobalState.Bind(context, texture != null ? texture : Texture2D.whiteTexture, available);
        }
    }
}
