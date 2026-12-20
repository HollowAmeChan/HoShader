using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.GTAO
{
    internal sealed class HoGTAOHistory : System.IDisposable
    {
        internal uint cutVersion;
        internal readonly HoGTAOPhaseHistory PhaseHistory = new();
        private RTHandle previous;
        private RTHandle next;
        private RTHandle previousDepth;
        private RTHandle nextDepth;
        private RTHandle previousNormal;
        private RTHandle nextNormal;
        private bool valid;
        private Matrix4x4 previousView = Matrix4x4.identity;
        private Vector4 previousDepthToViewParams;
        private Vector4 previousZBufferParams;
        private bool previousOrthographic;
        private bool cameraStateValid;
        private int allocatedWidth;
        private int allocatedHeight;
        private HoGTAOResolution allocatedResolution = (HoGTAOResolution)(-1);

        public RTHandle Previous => previous;
        public RTHandle Next => next;
        public RTHandle PreviousDepth => previousDepth;
        public RTHandle NextDepth => nextDepth;
        public RTHandle PreviousNormal => previousNormal;
        public RTHandle NextNormal => nextNormal;
        public bool Valid => valid;
        public bool CameraStateValid => cameraStateValid;
        public Matrix4x4 PreviousView => previousView;
        public Vector4 PreviousDepthToViewParams => previousDepthToViewParams;
        public Vector4 PreviousZBufferParams => previousZBufferParams;
        public bool PreviousOrthographic => previousOrthographic;

        public bool NeedsEnsure(int width, int height, HoGTAOResolution resolution)
        {
            return previous == null
                || previousDepth == null
                || previousNormal == null
                || allocatedWidth != width
                || allocatedHeight != height
                || allocatedResolution != resolution;
        }

        public void Ensure(int width, int height, HoGTAOResolution resolution)
        {
            RenderTextureDescriptor descriptor = new RenderTextureDescriptor(width, height)
            {
                // HTrace keeps AO and hit velocity in a floating-point history
                // buffer. The sample count is normalized into B; normals are
                // carried by the separate normal history below.
                graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat,
                depthBufferBits = 0,
                // Single sample on purpose: history is reprojected and filtered
                // bilinearly every frame, and multisampled resources support
                // neither.
                msaaSamples = 1,
                useMipMap = false,
                autoGenerateMips = false,
                sRGB = false
            };

            RenderingUtils.ReAllocateHandleIfNeeded(ref previous, descriptor, FilterMode.Point, TextureWrapMode.Clamp, name: "_HoGTAOHistoryPrevTex");
            RenderingUtils.ReAllocateHandleIfNeeded(ref next, descriptor, FilterMode.Point, TextureWrapMode.Clamp, name: "_HoGTAOHistoryNextTex");
            RenderTextureDescriptor depthDescriptor = descriptor;
            // Keep the same raw device-depth representation as HTrace.  The
            // geometry buffer alpha is fp16 linear eye depth, which loses
            // precision at the far end of the frustum when converted back to
            // raw depth for temporal rejection.
            depthDescriptor.graphicsFormat = GraphicsFormat.R32_SFloat;
            RenderingUtils.ReAllocateHandleIfNeeded(ref previousDepth, depthDescriptor, FilterMode.Point, TextureWrapMode.Clamp, name: "_HoGTAOHistoryPrevDepthTex");
            RenderingUtils.ReAllocateHandleIfNeeded(ref nextDepth, depthDescriptor, FilterMode.Point, TextureWrapMode.Clamp, name: "_HoGTAOHistoryNextDepthTex");
            RenderTextureDescriptor normalDescriptor = descriptor;
            normalDescriptor.graphicsFormat = GraphicsFormat.R8G8B8A8_UNorm;
            RenderingUtils.ReAllocateHandleIfNeeded(ref previousNormal, normalDescriptor, FilterMode.Point, TextureWrapMode.Clamp, name: "_HoGTAOHistoryPrevNormalTex");
            RenderingUtils.ReAllocateHandleIfNeeded(ref nextNormal, normalDescriptor, FilterMode.Point, TextureWrapMode.Clamp, name: "_HoGTAOHistoryNextNormalTex");
            PhaseHistory.Dispose();
            allocatedWidth = width;
            allocatedHeight = height;
            allocatedResolution = resolution;
            valid = false;
            cameraStateValid = false;
        }

        public void MarkValid() => valid = true;

        public void Invalidate()
        {
            PhaseHistory.Dispose();
            valid = false;
            cameraStateValid = false;
        }

        public void SetCameraState(
            Matrix4x4 view,
            Vector4 depthToViewParams,
            Vector4 zBufferParams,
            bool orthographic)
        {
            previousView = view;
            previousDepthToViewParams = depthToViewParams;
            previousZBufferParams = zBufferParams;
            previousOrthographic = orthographic;
            cameraStateValid = true;
        }

        public void Swap()
        {
            RTHandle temp = previous;
            previous = next;
            next = temp;
            temp = previousDepth;
            previousDepth = nextDepth;
            nextDepth = temp;
            temp = previousNormal;
            previousNormal = nextNormal;
            nextNormal = temp;
        }

        public void Dispose()
        {
            PhaseHistory.Dispose();
            previous?.Release();
            next?.Release();
            previousDepth?.Release();
            nextDepth?.Release();
            previousNormal?.Release();
            nextNormal?.Release();
            previous = null;
            next = null;
            previousDepth = null;
            nextDepth = null;
            previousNormal = null;
            nextNormal = null;
            valid = false;
            previousView = Matrix4x4.identity;
            previousDepthToViewParams = Vector4.zero;
            previousZBufferParams = Vector4.zero;
            previousOrthographic = false;
            cameraStateValid = false;
            allocatedWidth = 0;
            allocatedHeight = 0;
            allocatedResolution = (HoGTAOResolution)(-1);
        }
    }
}
