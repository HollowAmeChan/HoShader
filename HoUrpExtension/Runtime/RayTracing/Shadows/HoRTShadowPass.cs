using HoUrpExtension.GeometryBuffer;
using HoUrpExtension.RT;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.RTShadow
{
    internal sealed class HoRTShadowPass : ScriptableRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-RTShadow");
        private HoRTShadowProducer.Output output; private HoRTView view; private RayTracingShader shader; private uint[] receivers;
        private ComputeShader sigmaShader;
        private Vector4 lightDirection, parameters, localPosition, localForward; private bool main, requireSourceDepth; private int slot; private int samples, seed, signature; private float strength, tanRadius;
        internal HoRTShadowPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
        }
        internal void Setup(HoRTShadowProducer.Output output, HoRTView view, RayTracingShader shader, ComputeShader sigmaShader, uint[] receivers,
            HoRTShadowSettings settings, Light light, bool main, bool requireSourceDepth, int slot)
        {
            this.output = output;
            this.view = view;
            this.shader = shader;
            this.receivers = receivers;
            this.sigmaShader = sigmaShader;
            this.main = main;
            this.requireSourceDepth = requireSourceDepth;
            this.slot = slot;
            var position = light.transform.position;
            localPosition = new Vector4(position.x, position.y, position.z, Mathf.Max(.0001f, light.range));
            var forward = light.transform.forward;
            localForward = new Vector4(forward.x, forward.y, forward.z, Mathf.Cos(Mathf.Clamp(light.spotAngle, 0, 179) * Mathf.Deg2Rad * .5f));
            var direction = -light.transform.forward;
            float angle = settings.angularDiameter;
            foreach (var declaration in HoRTShadowLight.Active)
                if (declaration != null && declaration.isActiveAndEnabled && declaration.Light == light)
                {
                    angle = declaration.angularDiameter;
                    break;
                }
            float halfSine = Mathf.Sin(Mathf.Clamp(angle, 0, 8) * Mathf.Deg2Rad * .25f);
            lightDirection = new Vector4(direction.x, direction.y, direction.z, 2 * halfSine * halfSine);
            parameters = new Vector4(output.width, output.height, Mathf.Clamp(settings.rayBias, .000001f, 1), Mathf.Clamp(settings.maxDistance, .01f, 65504));
            samples = output.sigma == null && light.type == LightType.Directional ? Mathf.Clamp(settings.samplesPerPixel, 1, 4096) : 1;
            seed = settings.samplingSeed;
            strength = light.shadowStrength;
            output.actualAngle = light.type == LightType.Directional ? Mathf.Clamp(angle, 0, 8) : 0;
            output.samples = samples;
            tanRadius = Mathf.Tan(Mathf.Clamp(angle, 0, 8) * Mathf.Deg2Rad * .5f);
            unchecked
            {
                signature = view.MaterialSignature ^ lightDirection.GetHashCode() ^ parameters.GetHashCode() ^ seed ^ localPosition.GetHashCode() ^ localForward.GetHashCode();
                foreach (uint bits in receivers)
                    signature = signature * 397 ^ (int)bits;
            }
        }
        private sealed class Data
        {
            internal HoRTShadowProducer.Output output; internal HoRTScene.Inputs scene; internal HoRTPrimarySurfaceInputs primary;
            internal RayTracingShader shader; internal TextureHandle raw; internal uint[] receivers;
            internal Vector4 direction, parameters, localPosition, localForward; internal int lightType; internal bool main; internal int samples, seed; internal float strength;
            internal ComputeShader sigmaShader; internal Matrix4x4 cameraView, projection; internal long lifetime; internal uint revision; internal int signature, lightId; internal float tanRadius; internal double time;
        }
        private void Snapshot(Data d, Camera camera, Matrix4x4 cameraView, Matrix4x4 projection)
        {
            d.output = output;
            d.shader = shader;
            d.receivers = receivers;
            d.direction = lightDirection;
            d.parameters = parameters;
            d.samples = samples;
            d.seed = seed;
            d.strength = strength;
            d.main = main;
            d.localPosition = localPosition;
            d.localForward = localForward;
            d.lightType = output.light.type == LightType.Directional ? 0 : output.light.type == LightType.Point ? 1 : 2;
            d.sigmaShader = sigmaShader;
            d.cameraView = cameraView;
            d.projection = projection;
            d.lifetime = view.Scene.Lifetime;
            d.revision = view.Scene.Revision;
            d.signature = signature;
            d.lightId = output.light.GetInstanceID();
            d.tanRadius = tanRadius;
            d.time = Time.unscaledTimeAsDouble;
#if UNITY_EDITOR
            if (!Application.isPlaying && camera.cameraType == CameraType.SceneView)
                d.time = UnityEditor.EditorApplication.timeSinceStartup;
#endif
        }
        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var sourceDepth = frame.GetOrCreate<HoGeometryMaterialRenderGraphResources>().depthTexture;
            var resources = frame.GetOrCreate<HoRTShadowRenderGraphResources>();
            if (requireSourceDepth && !sourceDepth.IsValid())
            {
                resources.Add(new HoRTShadowProduct(output.light, HoRTLightIdentity.Get(output.light), slot, output.renderSerial,
                    output.width, output.height, samples, output.sigma?.Estimates ?? 1, view.Scene.Lifetime, view.Scene.Revision,
                    output.reconstruction, TextureHandle.nullHandle, TextureHandle.nullHandle, HoRTShadowProductStatus.Unsupported,
                    "Matching SurfaceBuffer depth is unavailable"));
                return;
            }

            string passName = requireSourceDepth ? "Ho-RTShadow raw light visibility" : "Ho-RTShadow raw main-light visibility";
            using (var builder = graph.AddUnsafePass<Data>(passName, out var d))
            {
                var camera = frame.Get<UniversalCameraData>();
                Snapshot(d, camera.camera, camera.GetViewMatrix(), camera.GetProjectionMatrix());
                d.scene = view.Read(graph, builder);
                d.primary = HoRTPrimarySurfaceInputs.Read(graph, frame, builder, true);
                d.raw = graph.ImportTexture(output.raw);
                builder.UseTexture(d.raw, output.sigma == null ? AccessFlags.WriteAll : AccessFlags.ReadWrite);
                builder.UseBuffer(graph.ImportBuffer(output.receivers), AccessFlags.ReadWrite);
                if (main)
                    builder.SetGlobalTextureAfterPass(d.raw, Shader.PropertyToID("_HoRTShadowRawTexture"));
                var visibility = graph.ImportTexture(output.Visibility);
                if (output.sigma != null)
                    output.sigma.Declare(graph, builder);
                if (main)
                    builder.SetGlobalTextureAfterPass(visibility, Shader.PropertyToID("_HoRTShadowVisibilityTexture"));
                var surfaceDepth = sourceDepth.IsValid() ? sourceDepth : graph.defaultResources.blackTexture;
                builder.UseTexture(surfaceDepth);
                if (main)
                    builder.SetGlobalTextureAfterPass(surfaceDepth, Shader.PropertyToID("_HoRTShadowDepthTexture"));
                resources.Add(new HoRTShadowProduct(output.light, HoRTLightIdentity.Get(output.light), slot, output.renderSerial, output.width, output.height, samples, output.sigma?.Estimates ?? 1, view.Scene.Lifetime, view.Scene.Revision, output.reconstruction, d.raw, visibility,
                    sourceDepth: sourceDepth, lightShadowStrength: d.strength));
                builder.SetRenderFunc(static (Data d, UnsafeGraphContext context) =>
                {
                    var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                    d.primary.Bind(CommandBufferHelpers.GetRasterCommandBuffer(cmd));
                    if (d.output.sigma != null)
                        d.primary.Bind(CommandBufferHelpers.GetComputeCommandBuffer(cmd), d.sigmaShader, d.sigmaShader.FindKernel("Prepare"));
                    using (new ProfilingScope(cmd, ProfilingSampler))
                        Produce(cmd, d);
                });
            }
        }
        private static void Produce(CommandBuffer cmd, Data d)
        {
            int baseSeed = d.seed, estimates = d.output.sigma?.Estimates ?? 1;
            for (int estimate = 0; estimate < estimates; estimate++)
            {
                d.seed = unchecked(baseSeed ^ estimate * (int)0x85ebca6bu);
                Dispatch(cmd, d);
                if (d.output.sigma != null)
                    Reconstruct(cmd, d, estimate);
            }
            d.seed = baseSeed;
        }
        private static void Dispatch(CommandBuffer cmd, Data d)
        {
            if (d.output.sigma != null)
            {
                int frame = d.output.sigma.Begin(d.output.reconstruction == HoRTShadowReconstruction.SigmaPreview, d.lifetime, d.revision, d.lightId, d.signature, d.cameraView, d.projection, d.time);
                d.seed = unchecked(d.seed ^ frame * (int)0x9e3779b9u);
            }
            d.scene.BuildAndBind(cmd, d.shader);
            cmd.SetBufferData(d.output.receivers, d.receivers);
            cmd.SetRayTracingShaderPass(d.shader, "HoRTVisibility");
            cmd.SetRayTracingBufferParam(d.shader, "_HoRTShadowReceivers", d.output.receivers);
            cmd.SetRayTracingTextureParam(d.shader, "_HoRTShadowOutput", d.output.raw.nameID);
            cmd.SetRayTracingVectorParam(d.shader, "_HoRTShadowDirection", d.direction);
            cmd.SetRayTracingVectorParam(d.shader, "_HoRTShadowParameters", d.parameters);
            cmd.SetRayTracingIntParam(d.shader, "_HoRTShadowSamples", d.samples);
            cmd.SetRayTracingIntParam(d.shader, "_HoRTShadowSeed", d.seed);
            cmd.SetRayTracingVectorParam(d.shader, "_HoRTShadowLocalPosition", d.localPosition);
            cmd.SetRayTracingVectorParam(d.shader, "_HoRTShadowLocalForward", d.localForward);
            cmd.SetRayTracingIntParam(d.shader, "_HoRTShadowLightType", d.lightType);
            cmd.DispatchRays(d.shader, "Cast", (uint)d.output.width, (uint)d.output.height, 1);
            if (!d.main)
                return;
            cmd.SetGlobalVector("_HoRTShadowSize", new Vector4(d.output.width, d.output.height, 1f / d.output.width, 1f / d.output.height));
            cmd.SetGlobalFloat("_HoRTShadowMainLightStrength", d.strength);
            cmd.SetGlobalFloat("_HoRTShadowActive", 1);
        }
        private static void Reconstruct(CommandBuffer cmd, Data d, int estimate)
        {
            d.output.sigma.Record(cmd, d.sigmaShader, d.output.raw, d.direction, d.tanRadius, d.cameraView, d.projection, d.output.reconstruction == HoRTShadowReconstruction.SigmaPreview, estimate);
        }
    }
}
