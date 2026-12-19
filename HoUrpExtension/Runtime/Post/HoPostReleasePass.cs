using System.Collections.Generic;

using HoUrpExtension.GeometryBuffer;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.Debugging;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    internal sealed class HoPostReleasePass : ScriptableRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho Post Release Semantic Buffers");

        private sealed class PassData
        {
            public TextureHandle blackTexture;
        }

        internal HoPostReleasePass()
        {
            renderPassEvent = HoPostEvents.Filters;
            ConfigureInput(ScriptableRenderPassInput.None);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            TextureHandle blackTexture = renderGraph.defaultResources.blackTexture;
            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Ho Post Release Semantic Buffers", out PassData passData, ProfilingSampler))
            {
                passData.blackTexture = blackTexture;
                builder.UseTexture(blackTexture,AccessFlags.Read);
                builder.SetGlobalTextureAfterPass(blackTexture, HoGeometryBufferShaderConstants.NormalDepthTextureId);
                builder.SetGlobalTextureAfterPass(blackTexture, HoGeometryBufferShaderConstants.DepthTextureId);
                builder.SetGlobalTextureAfterPass(blackTexture, HoGeometryBufferShaderConstants.OutlineNormalDepthTextureId);
                builder.SetGlobalTextureAfterPass(blackTexture, HoGeometryBufferShaderConstants.SkyTextureId);
                builder.SetGlobalTextureAfterPass(blackTexture, SceneShaderIDs.SubjectMaskTextureId);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.NormalDepthTextureId, data.blackTexture);
                    context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.DepthTextureId, data.blackTexture);
                    context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.OutlineNormalDepthTextureId, data.blackTexture);
                    context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.SkyTextureId, data.blackTexture);
                    context.cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.ValidId, 0.0f);
                    context.cmd.SetGlobalTexture(SceneShaderIDs.SubjectMaskTextureId, data.blackTexture);
                    context.cmd.SetGlobalFloat(SceneShaderIDs.SubjectMaskValidId, 0.0f);
                    ResetSemanticBufferFlags(context.cmd);
                });
            }
        }

        private static void ResetSemanticBufferFlags(RasterCommandBuffer cmd)
        {
            cmd.SetGlobalFloat(SceneShaderIDs.OutlineDepthValidId, 0);
            cmd.SetGlobalFloat(SceneShaderIDs.CameraDepthValidId, 0);
            cmd.SetGlobalFloat(SceneShaderIDs.CameraNormalsValidId, 0);
            cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.OutlineCoverageTextureValidId, 0);
            cmd.SetGlobalFloat(SceneShaderIDs.MaskValidId, 0.0f);
            cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.SkyTextureValidId, 0.0f);
            cmd.SetGlobalFloat(SceneShaderIDs.SubjectMaskValidId, 0.0f);
        }
    }

}
