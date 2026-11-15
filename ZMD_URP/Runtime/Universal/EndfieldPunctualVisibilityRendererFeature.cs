using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Current-camera resources used by the existing punctual material
    /// consumers. A graph consumer must declare reads of these handles.</summary>
    public sealed class EndfieldPunctualVisibilityProduct : ContextItem
    {
        public TextureHandle Visibility { get; internal set; }
        public TextureHandle CameraDepth { get; internal set; }
        public int CameraInstanceId { get; internal set; }
        public int SliceCount { get; internal set; }
        public bool HasCastOcclusion { get; internal set; }
        public bool IsValid => Visibility.IsValid();
        public override void Reset()
        {
            Visibility = CameraDepth = TextureHandle.nullHandle;
            CameraInstanceId = SliceCount = 0;
            HasCastOcclusion = false;
        }
    }

    /// <summary>
    /// URP17 RenderGraph adapter for a deliberately empty punctual occluder set.
    /// Every stable source-light slice is explicitly rendered as visibility=1;
    /// the material still evaluates the original range, cone and NPR geometry.
    /// This is a supported no-cast rendering policy, not a missing-input fallback
    /// or a replacement for the original game's punctual shadow atlases.
    /// </summary>
    public sealed class EndfieldPunctualVisibilityRendererFeature : ScriptableRendererFeature
    {
        public enum OcclusionMode { Disabled, NoCastOcclusion }

        [Serializable]
        public sealed class Settings
        {
            [Tooltip("NoCastOcclusion publishes an empty occluder set for every stable light slice. It does not alter light values, publisher metadata, or directional shadows.")]
            public OcclusionMode occlusion = OcclusionMode.NoCastOcclusion;
            [Tooltip("Publish the real current-camera URP prepass depth for opaque Hair Rim and secondary-specular depth queries.")]
            public bool publishCameraDepth = true;
            public bool includeSceneView = true;
        }

        public Settings settings = new Settings();
        public int LastExecutedCameraInstanceId { get; private set; }
        public int LastExecutedFrame { get; private set; } = -1;
        public int LastExecutedSliceCount { get; private set; }
        public bool LastExecutedDepthValid { get; private set; }
        public string LastPublicationStatus { get; private set; } = "Not executed.";

        static readonly int DepthParamsId = Shader.PropertyToID("_EndfieldPunctualDepthZBufferParams");
        static readonly int ScreenParamsId = Shader.PropertyToID("_EndfieldPunctualScreenParams");
        ResetPass beginPass, endPass;
        VisibilityPass visibilityPass;

        sealed class ResetPass : ScriptableRenderPass
        {
            readonly string label;
            sealed class PassData { }
            public ResetPass(RenderPassEvent when, string label)
            {
                renderPassEvent = when;
                this.label = label;
            }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                using (var builder = renderGraph.AddRasterRenderPass<PassData>(label, out _))
                {
                    builder.AllowPassCulling(false);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                    {
                        context.cmd.SetGlobalVector(EndfieldExternalInputs.PunctualResources, Vector4.zero);
                        context.cmd.SetGlobalVector(DepthParamsId, Vector4.zero);
                        context.cmd.SetGlobalVector(ScreenParamsId, Vector4.zero);
                    });
                }
            }
        }

        sealed class VisibilityPass : ScriptableRenderPass
        {
            readonly EndfieldPunctualVisibilityRendererFeature owner;
            sealed class PassData
            {
                public EndfieldPunctualVisibilityRendererFeature owner;
                public TextureHandle visibility;
                public Vector4 depthParams, screenParams;
                public int cameraId, frame;
                public bool depthValid;
            }

            public VisibilityPass(EndfieldPunctualVisibilityRendererFeature owner)
            {
                this.owner = owner;
                renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var product = frameData.GetOrCreate<EndfieldPunctualVisibilityProduct>();
                product.Reset();
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                Camera camera = cameraData.camera;
                if (!owner.Supports(cameraData, out string reason))
                {
                    owner.LastPublicationStatus = reason;
                    return;
                }

                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                TextureHandle depth = resources.cameraDepthTexture;
                bool depthValid = owner.settings.publishCameraDepth && depth.IsValid();
                int width = cameraData.cameraTargetDescriptor.width;
                int height = cameraData.cameraTargetDescriptor.height;

                // Empty occluder geometry gives a spatially constant result.
                // One texel per stable slice is therefore exact for this policy.
                // Keep all 32 slices so publisher sorting never changes identities.
                var descriptor = new TextureDesc(1, 1)
                {
                    name = "Endfield punctual no-cast visibility",
                    dimension = TextureDimension.Tex2DArray,
                    slices = EndfieldPunctualPublisher.MaximumLights,
                    colorFormat = GraphicsFormat.R8G8B8A8_UNorm,
                    depthBufferBits = DepthBits.None,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    msaaSamples = MSAASamples.None,
                    useMipMap = false,
                    clearBuffer = false
                };
                TextureHandle visibility = renderGraph.CreateTexture(descriptor);
                using (var builder = renderGraph.AddUnsafePass<PassData>("Endfield punctual visibility: empty occluder set", out var pass))
                {
                    pass.owner = owner;
                    pass.visibility = visibility;
                    pass.cameraId = camera.GetInstanceID();
                    pass.frame = Time.frameCount;
                    pass.depthValid = depthValid;
                    pass.depthParams = depthValid ? DepthParameters(camera.nearClipPlane, camera.farClipPlane, SystemInfo.usesReversedZBuffer) : Vector4.zero;
                    pass.screenParams = depthValid ? new Vector4(width, height, 1f + 1f / width, 1f + 1f / height) : Vector4.zero;
                    builder.UseTexture(visibility, AccessFlags.WriteAll);
                    builder.SetGlobalTextureAfterPass(visibility, EndfieldExternalInputs.PunctualShadowVisibility);
                    if (depthValid)
                    {
                        builder.UseTexture(depth, AccessFlags.Read);
                        builder.SetGlobalTextureAfterPass(depth, EndfieldExternalInputs.PunctualCameraDepth);
                    }
                    builder.AllowPassCulling(false);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((PassData data, UnsafeGraphContext context) =>
                    {
                        // Clear each array layer explicitly; no layered-draw or
                        // geometry-shader support is assumed by this producer.
                        for (int slice = 0; slice < EndfieldPunctualPublisher.MaximumLights; slice++)
                        {
                            context.cmd.SetRenderTarget(data.visibility, 0, CubemapFace.Unknown, slice);
                            context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.white, 1, 0);
                        }
                        context.cmd.SetGlobalVector(DepthParamsId, data.depthParams);
                        context.cmd.SetGlobalVector(ScreenParamsId, data.screenParams);
                        context.cmd.SetGlobalVector(EndfieldExternalInputs.PunctualResources,
                            new Vector4(1, data.depthValid ? 1 : 0, EndfieldPunctualPublisher.MaximumLights, 0));
                        data.owner.LastExecutedCameraInstanceId = data.cameraId;
                        data.owner.LastExecutedFrame = data.frame;
                        data.owner.LastExecutedSliceCount = EndfieldPunctualPublisher.MaximumLights;
                        data.owner.LastExecutedDepthValid = data.depthValid;
                        data.owner.LastPublicationStatus = data.depthValid
                            ? "Published 32 no-cast visibility slices and current-camera URP depth. Original punctual atlas occlusion is deferred."
                            : "Published 32 no-cast visibility slices. Camera depth is unavailable; opaque Hair depth-query contributions remain disabled.";
                    });
                }
                product.Visibility = visibility;
                product.CameraDepth = depthValid ? depth : TextureHandle.nullHandle;
                product.CameraInstanceId = camera.GetInstanceID();
                product.SliceCount = EndfieldPunctualPublisher.MaximumLights;
                product.HasCastOcclusion = false;
            }
        }

        /// <summary>Same perspective raw-depth coefficients as URP's per-camera
        /// globals; uses the actual camera near/far planes and platform Z order.</summary>
        public static Vector4 DepthParameters(float near, float far, bool reversedZ)
        {
            if (near <= 0 || far <= near || float.IsNaN(near) || float.IsInfinity(near)
                || float.IsNaN(far) || float.IsInfinity(far))
                throw new ArgumentOutOfRangeException(nameof(near), "Require finite positive perspective near/far planes.");
            float ratio = far / near;
            var value = new Vector4(1f - ratio, ratio, (1f - ratio) / far, ratio / far);
            if (reversedZ)
            {
                value.y += value.x;
                value.x = -value.x;
                value.w += value.z;
                value.z = -value.z;
            }
            return value;
        }

        bool Supports(UniversalCameraData data, out string reason)
        {
            Camera camera = data.camera;
            if (settings.occlusion != OcclusionMode.NoCastOcclusion)
                reason = "Punctual visibility publication is disabled.";
            else if (camera == null || data.renderType != CameraRenderType.Base
                || camera.cameraType != CameraType.Game && !(settings.includeSceneView && camera.cameraType == CameraType.SceneView))
                reason = "Punctual visibility requires a Game or enabled SceneView base camera.";
            else if (data.xr != null && data.xr.enabled || camera.orthographic || camera.rect != new Rect(0, 0, 1, 1)
                || data.cameraTargetDescriptor.useDynamicScale || data.cameraTargetDescriptor.width <= 0 || data.cameraTargetDescriptor.height <= 0)
                reason = "Punctual visibility requires a perspective, non-XR, fixed-resolution camera with a full viewport.";
            else if (!SystemInfo.supports2DArrayTextures)
                reason = "This device does not support the punctual visibility texture array.";
            else { reason = null; return true; }
            return false;
        }

        public override void Create()
        {
            beginPass = new ResetPass(RenderPassEvent.BeforeRendering, "Endfield clear punctual camera inputs");
            endPass = new ResetPass(RenderPassEvent.AfterRendering, "Endfield release punctual camera inputs");
            visibilityPass = new VisibilityPass(this);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (settings == null) settings = new Settings();
            // Clear even unsupported cameras. The final pass also prevents a
            // subsequent renderer without this feature from inheriting validity.
            renderer.EnqueuePass(beginPass);
            visibilityPass.ConfigureInput(settings.publishCameraDepth ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None);
            renderer.EnqueuePass(visibilityPass);
            renderer.EnqueuePass(endPass);
        }
    }
}
