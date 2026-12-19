using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.GeometryData
{
    [DisallowMultipleRendererFeature(HoVolumeNames.GeometryData, volumeControlsActivation = true)]
    [Tooltip("发布描边和 Tension 所需的对象数据。")]
    public sealed class HoGeometryDataRendererFeature : ScriptableRendererFeature
    {
        private PublishPass pass;
        private HoGeometryTensionPass tensionPass;
        private HoGeometryDataDebugPass debugPass;
        private Material debugMaterial;
        private bool registered;
        private readonly HoGeometryDataDebugSettings cameraDebug = new HoGeometryDataDebugSettings();
        public override void Create()
        {
            tensionPass?.ReleaseBorrowed();
            debugPass?.Dispose();
            pass = new PublishPass();
            tensionPass = new HoGeometryTensionPass();
            debugPass = new HoGeometryDataDebugPass();
            if (!registered)
            {
                RenderPipelineManager.endCameraRendering += EndCamera;
                registered = true;
            }
        }
        private void EndCamera(ScriptableRenderContext context, Camera camera) => tensionPass?.ReleaseBorrowed();
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!ResolveCameraSettings())
                return;
            // Allocate Tension slots before building the outline table, so both tables cover the shared addressing range.
            HoTensionDataRegistry.Capture(out _, out _);
            renderer.EnqueuePass(pass);
            renderer.EnqueuePass(tensionPass);
            if (!ShouldDebug(renderingData.cameraData.camera))
                return;
            if (debugMaterial == null)
            {
                var shader = Resources.Load<Shader>("HoGeometryDataDebug");
                if (shader == null || !shader.isSupported)
                    return;
                debugMaterial = CoreUtils.CreateEngineMaterial(shader);
            }
            debugPass.Setup(cameraDebug, debugMaterial);
            debugPass.Enqueue(renderer, renderingData.cameraData.camera);
        }
        private bool ResolveCameraSettings()
        {
            cameraDebug.debugMode = HoGeometryDataDebugMode.Off;
            var volume = VolumeManager.instance?.stack?.GetComponent<HoGeometryDataVolume>();
            if (volume == null || !volume.IsActive())
                return false;
            cameraDebug.debugMode = volume.debugMode.value;
            cameraDebug.debugInSceneView = volume.debugInSceneView.value;
            cameraDebug.debugInGameView = volume.debugInGameView.value;
            cameraDebug.debugLayerMask = volume.debugLayerMask.value;
            cameraDebug.debugMaxValue = volume.debugMaxValue.value;
            return true;
        }
        private bool ShouldDebug(Camera camera) => cameraDebug.debugMode != HoGeometryDataDebugMode.Off && camera != null
            && (camera.cameraType == CameraType.SceneView ? cameraDebug.debugInSceneView
                : camera.cameraType == CameraType.Game && cameraDebug.debugInGameView);
        protected override void Dispose(bool disposing)
        {
            if (registered)
            {
                RenderPipelineManager.endCameraRendering -= EndCamera;
                registered = false;
            }
            tensionPass?.ReleaseBorrowed();
            debugPass?.Dispose();
            CoreUtils.Destroy(debugMaterial);
            debugMaterial = null;
            HoGeometryDataShaderState.ResetBindings();
        }

        private sealed class PublishPass : ScriptableRenderPass
        {
            private static readonly ProfilingSampler ProfilingSampler = new("Ho-GD Outline Publish");
            private sealed class Data
            {
                public BufferHandle entries, values; public int count;
            }
            public PublishPass()
            {
                renderPassEvent = RenderPassEvent.BeforeRendering;
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                HoOutlineDataRegistry.Capture(out var entries, out var values);
                using (var builder = graph.AddRasterRenderPass<Data>("Ho-GD Outline Publish", out var data))
                {
                    data.entries = graph.ImportBuffer(entries);
                    data.values = graph.ImportBuffer(values);
                    data.count = HoOutlineDataRegistry.EntryCount;
                    builder.UseBuffer(data.entries, AccessFlags.Read);
                    builder.UseBuffer(data.values, AccessFlags.Read);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                    {
                        using (new ProfilingScope(context.cmd, ProfilingSampler))
                        {
                            context.cmd.SetGlobalBuffer(HoOutlineDataRegistry.EntriesId, d.entries);
                            context.cmd.SetGlobalBuffer(HoOutlineDataRegistry.ValuesId, d.values);
                            context.cmd.SetGlobalInt(HoOutlineDataRegistry.CountId, d.count);
                            context.cmd.SetGlobalFloat(HoOutlineDataRegistry.AvailableId, 1);
                        }
                    });
                }
            }
        }
    }
}
