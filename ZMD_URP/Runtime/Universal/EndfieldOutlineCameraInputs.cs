using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>
    /// Current-camera Outline matrix transport using public URP RenderGraph APIs.
    /// This producer deliberately accepts only cameras without temporal jitter.
    /// It never reads legacy compatibility getters, reflection or shader history.
    /// </summary>
    public static class EndfieldOutlineCameraInputs
    {
        public const string StateName = "_EndfieldOutlineCameraState";
        public const string NoJitterVPName = "_EndfieldOutlineCameraNoJitterVP";
        public const string ProjectionName = "_EndfieldOutlineCameraProjection";
        public const string ScreenName = "_EndfieldOutlineCameraScreen";
        public const string JitterName = "_EndfieldOutlineCameraRasterJitterUV";
        public const string OwnerName = "_EndfieldOutlineCameraOwner";

        static readonly int State = Shader.PropertyToID(StateName);
        static readonly int NoJitterVP = Shader.PropertyToID(NoJitterVPName);
        static readonly int Projection = Shader.PropertyToID(ProjectionName);
        static readonly int Screen = Shader.PropertyToID(ScreenName);
        static readonly int Jitter = Shader.PropertyToID(JitterName);
        static readonly int Owner = Shader.PropertyToID(OwnerName);

        public enum SourceKind
        {
            Unavailable = 0,
            PublicUrpWithoutTemporalJitter = 1
        }

        /// <summary>Frozen values from one camera's RecordRenderGraph call.
        /// The default value is invalid. Do not reuse a Frame in another camera
        /// or frame, or retain UniversalCameraData itself in place of this copy.</summary>
        public readonly struct Frame
        {
            public bool IsValid { get; }
            public Camera Camera { get; }
            public int CameraId { get; }
            public int FrameIndex { get; }
            public int Width { get; }
            public int Height { get; }
            public float NearPlane { get; }
            public float FarPlane { get; }
            public bool Orthographic { get; }
            public Matrix4x4 ProjectionCPU { get; }
            public Matrix4x4 View { get; }
            public SourceKind Source => IsValid ? SourceKind.PublicUrpWithoutTemporalJitter : SourceKind.Unavailable;

            internal Frame(Camera camera, int width, int height, Matrix4x4 projection, Matrix4x4 view)
            {
                IsValid = true;
                Camera = camera;
                CameraId = camera.GetInstanceID();
                FrameIndex = Time.frameCount;
                Width = width;
                Height = height;
                NearPlane = camera.nearClipPlane;
                FarPlane = camera.farClipPlane;
                Orthographic = camera.orthographic;
                ProjectionCPU = projection;
                View = view;
            }
        }

        /// <summary>
        /// Call during this camera's RecordRenderGraph. Public GetProjectionMatrix
        /// includes URP camera adjustments; with non-temporal antialiasing the
        /// pipeline's private jitter matrix is identity. No off-axis terms are
        /// deleted: a legitimate lens shift must remain part of the carrier.
        /// </summary>
        public static bool TryBuild(UniversalCameraData cameraData, out Frame frame, out string reason)
        {
            frame = default;
            if (cameraData == null || cameraData.camera == null)
                return Fail("Missing current UniversalCameraData/camera.", out reason);
            Camera camera = cameraData.camera;
            if (camera.cameraType != CameraType.Game || cameraData.renderType != CameraRenderType.Base)
                return Fail("Outline camera inputs require a Game base camera.", out reason);
            if (camera.stereoEnabled || cameraData.xr != null && cameraData.xr.enabled)
                return Fail("XR/stereo requires an independently verified per-view producer.", out reason);
            if (camera.rect != new Rect(0f, 0f, 1f, 1f))
                return Fail("Only a full camera viewport is verified.", out reason);
            if (cameraData.antialiasing == AntialiasingMode.TemporalAntiAliasing)
                return Fail("TAA/STP/temporal upscalers require a real current-camera non-jittered projection API.", out reason);
            var descriptor = cameraData.cameraTargetDescriptor;
            if (camera.allowDynamicResolution || descriptor.useDynamicScale)
                return Fail("Dynamic resolution requires an independently verified raster-size producer.", out reason);
            if (descriptor.width < 1 || descriptor.height < 1 || descriptor.dimension != TextureDimension.Tex2D)
                return Fail("Require positive dimensions for a non-array 2D camera target.", out reason);
            if (!Finite(camera.nearClipPlane) || !Finite(camera.farClipPlane)
                || camera.nearClipPlane <= 0f || camera.farClipPlane <= camera.nearClipPlane)
                return Fail("Near/far planes must be finite, positive and ordered.", out reason);

            Matrix4x4 projection = cameraData.GetProjectionMatrix();
            Matrix4x4 view = cameraData.GetViewMatrix();
            if (!Finite(projection) || !Finite(view) || projection.m00 == 0f || projection.m11 == 0f)
                return Fail("Camera projection/view contains invalid coefficients.", out reason);
            // The source depth offset reconstructs view Z from clip W. General
            // oblique/nonstandard depth projections need a different contract.
            if (projection.m20 != 0f || projection.m21 != 0f || projection.m30 != 0f || projection.m31 != 0f
                || (camera.orthographic ? projection.m32 != 0f || projection.m33 != 1f
                    : projection.m32 != -1f || projection.m33 != 0f)
                || view.m30 != 0f || view.m31 != 0f || view.m32 != 0f || view.m33 != 1f)
                return Fail("Oblique/nonstandard depth or non-affine view projection is not verified.", out reason);
            frame = new Frame(camera, descriptor.width, descriptor.height, projection, view);
            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Call inside the Outline RasterGraph render function, after declaring
        /// the same active color attachment used by its draw. The pass must allow
        /// global state modification. UV orientation is resolved at execution,
        /// exactly as URP sets that target's camera matrices. This method clears
        /// validity before checking ownership, so failed binding cannot inherit
        /// another camera's globals. Reset again after the scoped Outline draw.
        /// </summary>
        /// <remarks>
        /// State=(valid,orthographic,canonicalYScale,sourceKind).
        /// Projection=(GPU Pyy,Pzz,Pzw,far), Screen=(w,h,1/w,1/h).
        /// NoJitterVP is target-convention P*V, before any canonical Y reflection.
        /// JitterUV is zero because this producer excludes temporal jitter.
        /// Owner=(cameraId,frameIndex,targetFlipped,sourceKind) is diagnostic;
        /// exact integer ownership is checked on the CPU, not decoded from float.
        /// </remarks>
        public static bool TryBind(in Frame frame, int expectedCameraId, in TextureHandle activeColor,
            in RasterGraphContext context, out string reason)
        {
            Reset(context.cmd);
            if (!frame.IsValid || frame.Source != SourceKind.PublicUrpWithoutTemporalJitter)
                return Fail("No valid current-camera Outline input frame.", out reason);
            if (frame.Camera == null || frame.Camera.GetInstanceID() != frame.CameraId
                || frame.CameraId != expectedCameraId || frame.FrameIndex != Time.frameCount)
                return Fail("Outline input camera/frame ownership does not match this draw.", out reason);
            if (!activeColor.IsValid())
                return Fail("A declared current active color attachment is required.", out reason);

            bool flipped = SystemInfo.graphicsUVStartsAtTop
                && context.GetTextureUVOrigin(in activeColor) == TextureUVOrigin.BottomLeft;
            Matrix4x4 gpuProjection = GL.GetGPUProjectionMatrix(frame.ProjectionCPU, flipped);
            Matrix4x4 gpuVP = gpuProjection * frame.View;
            if (!Finite(gpuProjection) || !Finite(gpuVP) || gpuProjection.m11 == 0f)
                return Fail("Current target GPU projection is invalid.", out reason);
            float canonicalYScale = gpuProjection.m11 < 0f ? 1f : -1f;
            var cmd = context.cmd;
            cmd.SetGlobalMatrix(NoJitterVP, gpuVP);
            cmd.SetGlobalVector(Projection, new Vector4(gpuProjection.m11, gpuProjection.m22, gpuProjection.m23, frame.FarPlane));
            cmd.SetGlobalVector(Screen, new Vector4(frame.Width, frame.Height, 1f / frame.Width, 1f / frame.Height));
            cmd.SetGlobalVector(Jitter, Vector4.zero);
            cmd.SetGlobalVector(Owner, new Vector4(frame.CameraId, frame.FrameIndex, flipped ? 1f : 0f, (float)frame.Source));
            // Publish validity last, after all matching-camera inputs exist.
            cmd.SetGlobalVector(State, new Vector4(1f, frame.Orthographic ? 1f : 0f, canonicalYScale, (float)frame.Source));
            reason = string.Empty;
            return true;
        }

        public static void Reset(in RasterGraphContext context) => Reset(context.cmd);

        /// <summary>Clear scoped producer data after drawing, including validity.</summary>
        public static void Reset(RasterCommandBuffer cmd)
        {
            if (cmd == null) throw new ArgumentNullException(nameof(cmd));
            cmd.SetGlobalVector(State, Vector4.zero);
            cmd.SetGlobalVector(Owner, Vector4.zero);
            cmd.SetGlobalVector(Projection, Vector4.zero);
            cmd.SetGlobalVector(Screen, Vector4.zero);
            cmd.SetGlobalVector(Jitter, Vector4.zero);
            cmd.SetGlobalMatrix(NoJitterVP, Matrix4x4.identity);
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Matrix4x4 matrix)
        {
            for (int i = 0; i < 16; i++) if (!Finite(matrix[i])) return false;
            return true;
        }
        static bool Fail(string message, out string reason) { reason = message; return false; }
    }
}
