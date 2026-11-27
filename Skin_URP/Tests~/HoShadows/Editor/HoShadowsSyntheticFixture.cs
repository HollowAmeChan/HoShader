using lilToon.URP.Extensions.Shadows;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public sealed class HoShadowsSyntheticFixture : ScriptableRendererFeature
{
    internal HoShadowsRendererFeature Producer;
    internal RTHandle MainOverride;
    internal RTHandle DepthOverride;
    internal RTHandle Character;
    internal RTHandle RayTraced;
    Publish pass;

    public override void Create() => pass = new Publish(this);

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
    {
        if (MainOverride != null || DepthOverride != null || Character != null || RayTraced != null)
            renderer.EnqueuePass(pass);
    }

    sealed class Publish : ScriptableRenderPass
    {
        static readonly int MainVisibility = Shader.PropertyToID("_HoShadowsMainVisibility");
        static readonly int SurfaceDepth = Shader.PropertyToID("_HoShadowsSurfaceDepth");
        static readonly int CharacterVisibility = Shader.PropertyToID("_HoShadowsCharacterVisibility");
        static readonly int MainActive = Shader.PropertyToID("_HoShadowsMainActive");
        static readonly int CharacterActive = Shader.PropertyToID("_HoShadowsCharacterActive");
        static readonly int RayTracedVisibility = Shader.PropertyToID("_HoShadowsRayTracedVisibility");
        static readonly int RayTracedActive = Shader.PropertyToID("_HoShadowsRayTracedActive");
        static readonly int RayTracedMainSlot = Shader.PropertyToID("_HoShadowsRayTracedMainSlot");
        readonly HoShadowsSyntheticFixture owner;

        sealed class Data
        {
            public int main;
            public int character;
            public int rayTraced;
        }

        public Publish(HoShadowsSyntheticFixture owner)
        {
            this.owner = owner;
            renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            var main = owner.MainOverride != null ? graph.ImportTexture(owner.MainOverride) : TextureHandle.nullHandle;
            var depth = owner.DepthOverride != null ? graph.ImportTexture(owner.DepthOverride) : resources.cameraDepthTexture;
            var character = owner.Character != null ? graph.ImportTexture(owner.Character) : TextureHandle.nullHandle;
            var rayTraced = owner.RayTraced != null ? graph.ImportTexture(owner.RayTraced) : TextureHandle.nullHandle;

            using var builder = graph.AddRasterRenderPass<Data>("Synthetic Ho shadow ABI", out var data);
            data.main = main.IsValid() && depth.IsValid() ? 1 : 0;
            data.character = character.IsValid() && depth.IsValid() ? 1 : 0;
            data.rayTraced = rayTraced.IsValid() && depth.IsValid() ? 1 : 0;
            builder.AllowPassCulling(false);
            builder.AllowGlobalStateModification(true);
            builder.SetGlobalTextureAfterPass(main.IsValid() ? main : graph.defaultResources.whiteTextureXR, MainVisibility);
            builder.SetGlobalTextureAfterPass(depth.IsValid() ? depth : graph.defaultResources.blackTextureXR, SurfaceDepth);
            builder.SetGlobalTextureAfterPass(character.IsValid() ? character : graph.defaultResources.blackTextureXR, CharacterVisibility);
            if (rayTraced.IsValid()) builder.SetGlobalTextureAfterPass(rayTraced, RayTracedVisibility);
            builder.SetRenderFunc(static (Data pass, RasterGraphContext context) =>
            {
                context.cmd.SetGlobalInt(MainActive, pass.main);
                context.cmd.SetGlobalInt(CharacterActive, pass.character);
                context.cmd.SetGlobalInt(RayTracedActive, pass.rayTraced);
                context.cmd.SetGlobalInt(RayTracedMainSlot, pass.rayTraced);
            });
        }
    }
}
