using HoUrpExtension.AttributeComposite;
using HoUrpExtension.GeometryBuffer;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.CharacterSpecialization
{
    internal sealed class HoCharacterLightingPass : ScriptableRenderPass
    {
        private static readonly int BlitTextureId = Shader.PropertyToID("_BlitTexture");
        private static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
        private static readonly int SourcesId = Shader.PropertyToID("_HoCharacterLights");
        private Material material;
        private bool collectKeys;
        internal string Issue { get; private set; }

        private sealed class Upload
        {
            public Vector4[] table;
            public int count;
            public BufferHandle buffer;
        }

        private sealed class Draw
        {
            public Material material;
            public TextureHandle normals;
            public BufferHandle buffer;
            public HoAttributeCompositeRenderGraphResources regions;
        }

        internal bool Setup(Camera camera, HoCharacterSpecializationSettings settings, bool enabled)
        {
            Issue = null;
            if (!enabled || settings == null || !HoCharacterLighting.HasSources(camera)) return false;
            if (!material)
            {
                Shader shader = Resources.Load<Shader>("HoUrpExtension/HoCharacterLighting");
                if (!shader || !shader.isSupported)
                {
                    Issue = "找不到可用的角色受光 Shader。";
                    return false;
                }
                material = CoreUtils.CreateEngineMaterial(shader);
            }
            renderPassEvent = settings.passEvent;
            collectKeys = settings.hairDropShadowEnabled ||
                settings.debugMode == HoCharacterSpecializationDebugMode.HairShadowDirection ||
                settings.debugMode == HoCharacterSpecializationDebugMode.All;
            return true;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            var regions = frameData.GetOrCreate<HoAttributeCompositeRenderGraphResources>();
            var normals = frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>().normalDepthTexture;
            if (!resources.activeColorTexture.IsValid() || !regions.published || !regions.HasIdentityPool ||
                !regions.regionMembership.IsValid() || !normals.IsValid())
            {
                Issue = "角色受光需要当前相机的颜色、表面身份和法线。请先启用 Ho Geometry Buffer 和 Ho Region Mask。";
                return;
            }

            Camera camera = frameData.Get<UniversalCameraData>().camera;
            var frame = frameData.GetOrCreate<HoCharacterLightingFrame>();
            if (!frame.Capture(camera, collectKeys)) return;

            var lights = graph.CreateBuffer(new BufferDesc(frame.count, 4 * sizeof(float))
                { name = "Ho Character Light Ranges and Ramps" });
            using (var builder = graph.AddComputePass<Upload>("Ho-CharacterLighting Upload", out var data))
            {
                data.buffer = lights;
                data.table = frame.table;
                data.count = frame.count;
                builder.UseBuffer(lights, AccessFlags.Write);
                builder.SetRenderFunc(static (Upload d, ComputeGraphContext ctx) =>
                    ctx.cmd.SetBufferData((GraphicsBuffer)d.buffer, d.table, 0, 0, d.count));
            }

            using (var builder = graph.AddRasterRenderPass<Draw>("Ho-CharacterLighting Add", out var data))
            {
                data.material = material;
                data.normals = normals;
                data.buffer = lights;
                data.regions = regions;
                builder.UseBuffer(lights, AccessFlags.Read);
                builder.UseTexture(normals, AccessFlags.Read);
                HoAttributeCompositeBindings.ReadIdentityPool(builder, regions);
                HoAttributeCompositeBindings.ReadNamedSelections(builder, regions);
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (Draw d, RasterGraphContext ctx) =>
                {
                    var properties = ctx.renderGraphPool.GetTempMaterialPropertyBlock();
                    HoAttributeCompositeBindings.BindIdentityPool(properties, d.regions);
                    properties.SetBuffer(SourcesId, (GraphicsBuffer)d.buffer);
                    properties.SetTexture(BlitTextureId, (Texture)d.normals);
                    properties.SetVector(BlitScaleBiasId, new Vector4(1, 1, 0, 0));
                    CoreUtils.DrawFullScreen(ctx.cmd, d.material, properties);
                });
            }
        }

        internal void Dispose()
        {
            CoreUtils.Destroy(material);
            material = null;
        }
    }
}
