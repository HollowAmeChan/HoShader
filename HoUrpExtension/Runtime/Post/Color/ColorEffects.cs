using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ColorEffects : System.IDisposable
    {
        private const float LogoOverlayInitMarker = -12347f;
        private const string _passName = "Ho Post";
        private static readonly ProfilingSampler _profilingSampler = new(_passName);
        private readonly Dictionary<(Camera camera, string id), ChangeFrameRateState> changeFrameRateStates = new();
        private readonly List<(Camera camera, string id)> retired = new();

        // A second camera or a repeated hold effect must never reuse the first layer's frame.
        internal void Prune(Camera camera, List<HoPostRuntimeLayer> layers)
        {
            if (changeFrameRateStates.Count == 0) return;
            retired.Clear();
            foreach (var entry in changeFrameRateStates)
            {
                var key = entry.Key;
                if (key.camera != null && (key.camera != camera || HasHistoryLayer(layers, key.id))) continue;
                entry.Value.Release();
                retired.Add(key);
            }
            foreach (var key in retired) changeFrameRateStates.Remove(key);
            retired.Clear();
        }

        private static bool HasHistoryLayer(List<HoPostRuntimeLayer> layers, string id)
        {
            if (layers == null) return false;
            foreach (var layer in layers)
                if (layer.settings.effect == HoPostEffect.ChangeFrameRate && layer.settings.Id == id) return true;
            return false;
        }

        public void Dispose()
        {
            ResetGlobalTextures();
            foreach (ChangeFrameRateState state in changeFrameRateStates.Values)
            {
                state.Release();
            }

            changeFrameRateStates.Clear();
            Shader.SetGlobalTexture(ColorShaderIDs.FrozenFrameTexId, Texture2D.blackTexture);
        }

        private static void ResetGlobalTextures()
        {
            Texture fallback = Texture2D.blackTexture;
            Shader.SetGlobalTexture(ColorShaderIDs.OriginalTexId, fallback);
            Shader.SetGlobalTexture(ColorShaderIDs.BlurredTexId, fallback);
            Shader.SetGlobalTexture(ColorShaderIDs.BloomTexId, fallback);
        }
    }
}
