using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>
    /// Runs the recovered display consumer on the actual camera color, after URP DoF.
    /// The original LUT remains a local asset. URP tone mapping must be disabled.
    /// The shader returns display-linear RGB so the final sRGB write encodes once.
    /// </summary>
    public sealed class EndfieldDisplayRendererFeature : ScriptableRendererFeature
    {
        [Serializable]
        public sealed class Settings
        {
            public Shader shader;
            public Texture2D logLut;
            public Vector4 exposure = new Vector4(1, 0, 0, 0);
            public Vector4 lutParameters = new Vector4(1f / 1024, 1f / 32, 31, 1);
            public Vector4 vignette1 = new Vector4(.5f, .5f, 0, 0);
            public Vector4 vignette2 = new Vector4(.9f, 2.05f, 1.3f, 0);
            public Vector4 vignetteColor = new Vector4(.06666667f, .067174576f, .07450981f, 1);
            [TextArea] public string inputEvidence;
        }

        public Settings settings = new Settings();
        public int RecordedFrames => pass?.recordedFrames ?? 0;
        Material material;
        DisplayPass pass;

        public override void Create()
        {
            CoreUtils.Destroy(material);
            material = settings.shader != null ? CoreUtils.CreateEngineMaterial(settings.shader) : null;
            pass = new DisplayPass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null || settings.logLut == null || !renderingData.cameraData.postProcessEnabled
                || renderingData.cameraData.cameraType != CameraType.Game
                || renderingData.cameraData.renderType != CameraRenderType.Base) return;
            material.SetTexture("_LogLut2D", settings.logLut);
            material.SetVector("_NativePostExposure", settings.exposure);
            material.SetVector("_NativePostLutParams", settings.lutParameters);
            material.SetVector("_NativePostVignette1", settings.vignette1);
            material.SetVector("_NativePostVignette2", settings.vignette2);
            material.SetVector("_NativePostVignetteColor", settings.vignetteColor);
            pass.material = material;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }

        sealed class DisplayPass : ScriptableRenderPass
        {
            public Material material;
            public int recordedFrames;
            public DisplayPass() { requiresIntermediateTexture = true; }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || !resources.activeColorTexture.IsValid()) return;
                var source = resources.activeColorTexture;
                var descriptor = renderGraph.GetTextureDesc(source);
                descriptor.name = "Endfield display-linear camera color";
                descriptor.clearBuffer = false;
                descriptor.colorFormat = GraphicsFormat.R16G16B16A16_SFloat;
                descriptor.msaaSamples = MSAASamples.None;
                descriptor.depthBufferBits = DepthBits.None;
                var output = renderGraph.CreateTexture(descriptor);
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, output, material, 0),
                    passName: "Endfield original LUT and vignette");
                resources.cameraColor = output;
                recordedFrames++;
            }
        }
    }
}
