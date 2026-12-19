using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ImageProcessPass : ScriptableRenderPass
    {
        private const float LogoOverlayInitMarker = -12347.0f;

        private readonly List<ImageProcessRuntimeLayer> runtimeLayers = new List<ImageProcessRuntimeLayer>();
        private readonly ProfilingSampler _profilingSampler;
        private readonly string _passName;
        private bool warnedBackBuffer;
        private readonly Dictionary<int, ChangeFrameRateState> changeFrameRateStates = new Dictionary<int, ChangeFrameRateState>();

        public ImageProcessPass(string passName)
        {
            _passName = passName;
            _profilingSampler = new UnityEngine.Rendering.ProfilingSampler(passName);
        }

        public void SetupRenderGraph(
            List<ImageProcessRuntimeLayer> layers,
            RenderPassEvent passEvent)
        {
            CopyLayers(layers);
            ConfigurePass(passEvent);
            requiresIntermediateTexture = true;
        }

        public void Dispose()
        {
            ReleaseRuntimeResources();
            runtimeLayers.Clear();
        }

        public void ClearRuntimeLayers()
        {
            runtimeLayers.Clear();
        }

        public void ReleaseRuntimeResources()
        {
            ResetGlobalTextures();
            foreach (ChangeFrameRateState state in changeFrameRateStates.Values)
            {
                state.Release();
            }

            changeFrameRateStates.Clear();
            Shader.SetGlobalTexture(ImageProcessShaderConstants.FrozenFrameTexId, Texture2D.blackTexture);
        }

        private static void ResetGlobalTextures()
        {
            Texture fallback = Texture2D.blackTexture;
            Shader.SetGlobalTexture(ImageProcessShaderConstants.OriginalTexId, fallback);
            Shader.SetGlobalTexture(ImageProcessShaderConstants.BlurredTexId, fallback);
            Shader.SetGlobalTexture(ImageProcessShaderConstants.BloomTexId, fallback);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            if (runtimeLayers.Count == 0)
            {
                ImageProcessRuntimeDiagnostics.PublishSkipped(
                    cameraData.camera,
                    "RenderGraph",
                    "没有可运行的 ImageProcess layer。");
                return;
            }

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer)
            {
                if (!warnedBackBuffer)
                {
                    Debug.LogWarning($"{_passName} skipped because the active color target is the backbuffer. The ImageProcess post process stack requires an intermediate color texture.");
                    warnedBackBuffer = true;
                }
                ImageProcessRuntimeDiagnostics.PublishInputs(
                    cameraData.camera,
                    "Stack",
                    runtimeLayers.Count,
                    0,
                    true,
                    false);
                return;
            }

            TextureHandle source = resourceData.activeColorTexture;
            if (!source.IsValid())
            {
                ImageProcessRuntimeDiagnostics.PublishInputs(
                    cameraData.camera,
                    "Stack",
                    runtimeLayers.Count,
                    0,
                    false,
                    false);
                return;
            }

            var imageChain = new ImageProcessChain();
            imageChain.Begin(renderGraph, source);
            for (int i = 0; i < runtimeLayers.Count; i++)
            {
                ImageProcessRuntimeLayer runtimeLayer = runtimeLayers[i];
                ImageProcessPassContext passContext = imageChain.NextPass(renderGraph, i);
                TextureHandle effectResult = RecordEffectLayer(
                    passContext.RenderGraph,
                    passContext.Read,
                    passContext.Write,
                    runtimeLayer,
                    passContext.LayerIndex,
                    frameData);
                imageChain.Commit(effectResult);
            }

            resourceData.cameraColor = imageChain.Current;
            ImageProcessRuntimeDiagnostics.PublishInputs(
                cameraData.camera,
                "Stack",
                runtimeLayers.Count,
                runtimeLayers.Count,
                false,
                true);
        }

        private void CopyLayers(List<ImageProcessRuntimeLayer> layers)
        {
            runtimeLayers.Clear();
            if (layers == null)
            {
                return;
            }

            runtimeLayers.AddRange(layers);
        }

        private void ConfigurePass(RenderPassEvent passEvent)
        {
            renderPassEvent = passEvent;
            ConfigureInput(ScriptableRenderPassInput.Color);
        }

    }
}
