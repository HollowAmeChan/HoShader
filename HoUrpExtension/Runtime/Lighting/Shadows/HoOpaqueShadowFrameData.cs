using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.Shadows
{
    /// <summary>Independent opaque shadow products for one camera and one Render Graph.</summary>
    public sealed class HoOpaqueShadowFrameData : ContextItem
    {
        public TextureHandle MainVisibility { get; internal set; }
        public TextureHandle CharacterVisibility { get; internal set; }
        public TextureHandle SurfaceDepth { get; private set; }
        public int CameraInstanceId { get; private set; }

        public bool Matches(int cameraId) => CameraInstanceId == cameraId && SurfaceDepth.IsValid();

        internal static HoOpaqueShadowFrameData ForCamera(ContextContainer frame, TextureHandle depth)
        {
            var data = frame.GetOrCreate<HoOpaqueShadowFrameData>();
            data.CameraInstanceId = frame.Get<UniversalCameraData>().camera.GetInstanceID();
            data.SurfaceDepth = depth;
            return data;
        }

        internal static TextureHandle CreateVisibility(RenderGraph graph, TextureHandle depth, GraphicsFormat format,
            string name)
        {
            var desc = depth.GetDescriptor(graph);
            desc.name = name;
            desc.depthBufferBits = DepthBits.None;
            desc.colorFormat = format;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.filterMode = FilterMode.Point;
            desc.wrapMode = TextureWrapMode.Clamp;
            desc.clearBuffer = false;
            return graph.CreateTexture(desc);
        }

        public override void Reset()
        {
            MainVisibility = CharacterVisibility = SurfaceDepth = TextureHandle.nullHandle;
            CameraInstanceId = 0;
        }
    }
}
