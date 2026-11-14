using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>
    /// GPU-only original304 display candidate. Render must be called outside SRP callbacks.
    /// EncodedOutput is the oracle surface: encoded sRGB + original dither in a linear float RT.
    /// </summary>
    public sealed class EndfieldNativeDisplaySession : IDisposable
    {
        public RenderTexture LinearInput { get; private set; }
        public RenderTexture NativeInput { get; private set; }
        public RenderTexture EncodedOutput { get; private set; }
        public RenderTexture PresentationOutput { get; private set; }
        public Material GuiPresentationMaterial => transportMaterial;
        public bool IsRendering { get; private set; }
        public int RenderCount { get; private set; }
        public int CandidateIndex { get; private set; } = -1;
        public string CandidateLabel { get; private set; }
        public int SourceFrame { get; private set; }
        public double SourceTime { get; private set; }
        public double LastRenderTime { get; private set; }
        public string CameraHashBefore { get; private set; }
        public string CameraHashAfter { get; private set; }
        public string AdditionalDataHashBefore { get; private set; }
        public string AdditionalDataHashAfter { get; private set; }
        public string CameraJsonBefore { get; private set; }
        public string CameraJsonAfter { get; private set; }
        public string AdditionalDataJsonBefore { get; private set; }
        public string AdditionalDataJsonAfter { get; private set; }
        public bool CameraDirtyBefore { get; private set; }
        public bool CameraDirtyAfter { get; private set; }
        public bool DataDirtyBefore { get; private set; }
        public bool DataDirtyAfter { get; private set; }
        public bool CameraDirtyCleared { get; private set; }
        public bool SceneDirtyBefore { get; private set; }
        public bool SceneDirtyAfter { get; private set; }
        public bool SourceStateRestored { get; private set; }
        public string LastDiagnostic { get; private set; } = "No frame rendered. GUI presentation is awaiting independent screen validation.";

        Material nativeMaterial, transportMaterial;
        Shader transportShader;
        bool disposed;

        public void Render(Camera source, EndfieldNativeDisplayProfile profile, int candidate, int width, int height)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeDisplaySession));
            if (IsRendering) throw new InvalidOperationException("A display render is already in progress.");
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (profile == null) throw new InvalidOperationException("Select an original display profile.");
            if (!profile.Validate(out string reason)) throw new InvalidOperationException(reason);
            EndfieldNativeDisplayImport.VerifySaved(profile);
            if (candidate < 0 || candidate >= profile.candidates.Length) throw new ArgumentOutOfRangeException(nameof(candidate));
            if (width < 16 || height < 16 || width > SystemInfo.maxTextureSize || height > SystemInfo.maxTextureSize)
                throw new ArgumentOutOfRangeException(nameof(width), "Display dimensions must fit the GPU texture limit.");
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
                throw new InvalidOperationException("This original-DXBC display route is validated for D3D11 only.");
            if (QualitySettings.activeColorSpace != ColorSpace.Linear)
                throw new InvalidOperationException("The original display input requires a Linear color-space project.");
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
                throw new InvalidOperationException("The source camera must use the Universal Render Pipeline.");
            if (!source.TryGetComponent(out UniversalAdditionalCameraData data))
                throw new InvalidOperationException("The source camera needs existing URP additional data; this session does not add scene components.");
            if (data.renderType != CameraRenderType.Base)
                throw new InvalidOperationException("Choose the base source camera, not an overlay camera.");

            EnsureResources(width, height);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = LinearInput };
            if (!RenderPipeline.SupportsRenderRequest(source, request))
                throw new InvalidOperationException("The active pipeline does not support a single-camera render request.");

            IsRendering = true;
            SourceStateRestored = false;
            CameraDirtyCleared = false;
            var originalTarget = source.targetTexture;
            var originalActive = RenderTexture.active;
            bool originalHdr = source.allowHDR, originalMsaa = source.allowMSAA;
            bool originalPost = data.renderPostProcessing, originalDither = data.dithering;
            var originalAa = data.antialiasing;
            bool cameraDirty = EditorUtility.IsDirty(source), dataDirty = EditorUtility.IsDirty(data);
            CameraDirtyBefore = cameraDirty; DataDirtyBefore = dataDirty;
            var scene = source.gameObject.scene;
            int sceneHandle = scene.handle;
            float originalAspect = source.aspect;
            Matrix4x4 originalProjection = source.projectionMatrix, originalWorldToCamera = source.worldToCameraMatrix;
            SceneDirtyBefore = scene.IsValid() && scene.isDirty;
            CameraJsonBefore = EditorJsonUtility.ToJson(source); CameraHashBefore = Hash(CameraJsonBefore);
            AdditionalDataJsonBefore = EditorJsonUtility.ToJson(data); AdditionalDataHashBefore = Hash(AdditionalDataJsonBefore);
            Exception failure = null;
            try
            {
                // The source component is restored synchronously before returning to the editor.
                // Its stack, renderer, transform, Animator state, and scene assets are untouched.
                source.allowHDR = true;
                source.allowMSAA = false;
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
                data.dithering = false;
                SourceFrame = Time.frameCount;
                SourceTime = EditorApplication.isPlaying ? Time.timeAsDouble : EditorApplication.timeSinceStartup;
                RenderPipeline.SubmitRenderRequest(source, request);

                Bind(profile, candidate, width, height);
                using (var command = new CommandBuffer { name = "Endfield original304 noBloom display candidate" })
                {
                    // Normalize the camera RT's row direction before the original LUT consumer.
                    // Integer loads reverse complete rows without sampling or modifying RGBA.
                    transportMaterial.SetTexture("_CameraInput", LinearInput);
                    transportMaterial.SetInt("_InputHeight", height);
                    command.SetRenderTarget(NativeInput);
                    command.SetViewport(new Rect(0, 0, width, height));
                    command.DrawProcedural(Matrix4x4.identity, transportMaterial, 2, MeshTopology.Triangles, 3);
                    command.SetRenderTarget(EncodedOutput);
                    command.SetViewport(new Rect(0, 0, width, height));
                    command.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN));
                    // Keep the independently validated source triangle/rounding and explicit 0/0 flips.
                    command.DrawProcedural(Matrix4x4.identity, nativeMaterial, 0, MeshTopology.Triangles, 3);
                    // Presentation storage only. This inverse transfer does not alter the oracle RT.
                    transportMaterial.SetTexture("_Encoded", EncodedOutput);
                    command.SetRenderTarget(PresentationOutput);
                    command.SetViewport(new Rect(0, 0, width, height));
                    command.DrawProcedural(Matrix4x4.identity, transportMaterial, 0, MeshTopology.Triangles, 3);
                    Graphics.ExecuteCommandBuffer(command);
                }
                CandidateIndex = candidate;
                CandidateLabel = profile.candidates[candidate].label;
                LastRenderTime = EditorApplication.timeSinceStartup;
                RenderCount++;
            }
            catch (Exception error) { failure = error; }
            finally
            {
                // URP's request also swaps targetTexture; restore it here even on its exception path.
                if (source != null)
                {
                    source.targetTexture = originalTarget;
                    source.allowHDR = originalHdr;
                    source.allowMSAA = originalMsaa;
                }
                if (data != null)
                {
                    data.renderPostProcessing = originalPost;
                    data.antialiasing = originalAa;
                    data.dithering = originalDither;
                }
                RenderTexture.active = originalActive;
                CameraJsonAfter = source != null ? EditorJsonUtility.ToJson(source) : "destroyed"; CameraHashAfter = Hash(CameraJsonAfter);
                AdditionalDataJsonAfter = data != null ? EditorJsonUtility.ToJson(data) : "destroyed"; AdditionalDataHashAfter = Hash(AdditionalDataJsonAfter);
                CameraDirtyAfter = source != null && EditorUtility.IsDirty(source); DataDirtyAfter = data != null && EditorUtility.IsDirty(data);
                SceneDirtyAfter = scene.IsValid() && scene.isDirty;
                // Camera setters leave an editor-only dirty bit even after all data is
                // restored. Clear only this session's proven no-data-change marker;
                // never clear an existing marker, AdditionalData, or a scene marker.
                if (failure == null && source != null && data != null && !EditorUtility.IsPersistent(source)
                    && source.gameObject.scene.handle == sceneHandle && !cameraDirty && CameraDirtyAfter
                    && CameraHashBefore == CameraHashAfter && AdditionalDataHashBefore == AdditionalDataHashAfter
                    && source.aspect.Equals(originalAspect) && source.projectionMatrix.Equals(originalProjection)
                    && source.worldToCameraMatrix.Equals(originalWorldToCamera) && SceneDirtyBefore == SceneDirtyAfter
                    && dataDirty == DataDirtyAfter)
                {
                    EditorUtility.ClearDirty(source);
                    CameraDirtyCleared = true;
                    CameraDirtyAfter = EditorUtility.IsDirty(source);
                }
                SourceStateRestored = source != null && data != null
                    && CameraHashBefore == CameraHashAfter && AdditionalDataHashBefore == AdditionalDataHashAfter
                    && source.aspect.Equals(originalAspect) && source.projectionMatrix.Equals(originalProjection)
                    && source.worldToCameraMatrix.Equals(originalWorldToCamera)
                    && cameraDirty == EditorUtility.IsDirty(source) && dataDirty == EditorUtility.IsDirty(data)
                    && SceneDirtyBefore == SceneDirtyAfter;
                IsRendering = false;
            }
            if (!SourceStateRestored)
            {
                LastDiagnostic = "Source-state verification failed. Camera hash " + (CameraHashBefore == CameraHashAfter)
                    + "; data hash " + (AdditionalDataHashBefore == AdditionalDataHashAfter)
                    + "; camera dirty " + CameraDirtyBefore + " -> " + CameraDirtyAfter
                    + "; data dirty " + DataDirtyBefore + " -> " + DataDirtyAfter
                    + "; scene dirty " + SceneDirtyBefore + " -> " + SceneDirtyAfter + ".";
                throw new InvalidOperationException(LastDiagnostic, failure);
            }
            if (failure != null)
            {
                LastDiagnostic = "Render failed after restoring source state: " + failure.Message;
                throw new InvalidOperationException(LastDiagnostic, failure);
            }
            LastDiagnostic = "GPU frame " + RenderCount + "; source state restored; noBloom304 / exposure1 / " + CandidateLabel
                + (CameraDirtyCleared ? "; unchanged-camera temporary setter dirty marker restored" : "")
                + ". GUI presentation and live-input orientation require the independent transport check.";
        }

        void Bind(EndfieldNativeDisplayProfile profile, int candidate, int width, int height)
        {
            nativeMaterial.SetTexture("_InputTexture", NativeInput);
            nativeMaterial.SetTexture("_LogLut2D", profile.candidates[candidate].lut);
            nativeMaterial.SetVector("_NativePostScreenSize", new Vector4(width, height, 1f / width, 1f / height));
            nativeMaterial.SetVector("_NativePostExposure", profile.exposure);
            nativeMaterial.SetVector("_NativePostLutParams", profile.lutParams);
            nativeMaterial.SetVector("_NativePostVignette1", profile.vignette1);
            nativeMaterial.SetVector("_NativePostVignette2", profile.vignette2);
            nativeMaterial.SetVector("_NativePostVignetteColor", profile.vignetteColor);
            nativeMaterial.SetVector("_NativePostSplit0", profile.split0);
            nativeMaterial.SetVector("_NativePostSplit1", profile.split1);
            nativeMaterial.SetVector("_NativePostSplit2", profile.split2);
            nativeMaterial.SetVector("_NativePostVertexFlip", Vector4.zero);
        }

        void EnsureResources(int width, int height)
        {
            if (nativeMaterial == null)
            {
                var shader = Shader.Find("Hidden/HoShader/Endfield/NativePost");
                if (shader == null || !shader.isSupported) throw new InvalidOperationException("The package native post shader is unavailable.");
                nativeMaterial = new Material(shader) { name = "Endfield original304 candidate", hideFlags = HideFlags.HideAndDontSave };
                ShaderUtil.CompilePass(nativeMaterial, 0, true);
                CheckShader(shader);
            }
            if (transportMaterial == null)
            {
                transportShader = ShaderUtil.CreateShaderAsset(TransportSource, false);
                transportShader.hideFlags = HideFlags.HideAndDontSave;
                transportMaterial = new Material(transportShader) { name = "Endfield encoded display transport", hideFlags = HideFlags.HideAndDontSave };
                ShaderUtil.CompilePass(transportMaterial, 0, true);
                ShaderUtil.CompilePass(transportMaterial, 1, true);
                ShaderUtil.CompilePass(transportMaterial, 2, true);
                CheckShader(transportShader);
            }
            if (LinearInput != null && LinearInput.width == width && LinearInput.height == height && LinearInput.IsCreated()
                && NativeInput != null && NativeInput.IsCreated() && EncodedOutput != null && EncodedOutput.IsCreated()
                && PresentationOutput != null && PresentationOutput.IsCreated()) return;
            ReleaseTargets();
            try
            {
                LinearInput = Target("Endfield linear camera input", width, height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear, FilterMode.Bilinear);
                NativeInput = Target("Endfield row-normalized native input", width, height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear, FilterMode.Bilinear);
                EncodedOutput = Target("Endfield native encoded oracle", width, height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear, FilterMode.Point);
                PresentationOutput = Target("Endfield encoded sRGB presentation storage", width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, FilterMode.Point);
                if (LinearInput.sRGB || NativeInput.sRGB || EncodedOutput.sRGB || !PresentationOutput.sRGB)
                    throw new InvalidOperationException("Unexpected native-display render target transfer format.");
            }
            catch { ReleaseTargets(); throw; }
        }

        static RenderTexture Target(string name, int width, int height, int depth, RenderTextureFormat format, RenderTextureReadWrite transfer, FilterMode filter)
        {
            var target = new RenderTexture(width, height, depth, format, transfer)
            {
                name = name, hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1,
                useMipMap = false, autoGenerateMips = false, filterMode = filter, wrapMode = TextureWrapMode.Clamp
            };
            if (!target.Create()) { Object.DestroyImmediate(target); throw new InvalidOperationException("Cannot allocate native display render target."); }
            return target;
        }

        static void CheckShader(Shader shader)
        {
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.Select(m => m.message)));
        }

        /// <summary>Repaint-only IMGUI transport: sample the non-sRGB encoded float RT without another gamma operation.</summary>
        public void DrawEncoded(Rect position)
        {
            if (Event.current.type != EventType.Repaint || EncodedOutput == null || transportMaterial == null) return;
            DrawEncodedTexture(position, EncodedOutput);
        }

        /// <summary>Allows the independent checker to use the identical GUI pass with a non-sRGB encoded marker texture.</summary>
        public void DrawEncodedTexture(Rect position, Texture encoded)
        {
            if (Event.current.type != EventType.Repaint || encoded == null || transportMaterial == null) return;
            // This explicit material intentionally has no GUI _Exposure/_ManualTex2SRGB behavior.
            Graphics.DrawTexture(position, encoded, new Rect(0, 0, 1, 1), 0, 0, 0, 0, Color.white, transportMaterial, 1);
        }

        static string Hash(string text)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "");
        }

        void ReleaseTargets()
        {
            Release(LinearInput); Release(NativeInput); Release(EncodedOutput); Release(PresentationOutput);
            LinearInput = NativeInput = EncodedOutput = PresentationOutput = null;
        }
        static void Release(RenderTexture target) { if (target != null) { target.Release(); Object.DestroyImmediate(target); } }
        public void Dispose()
        {
            if (disposed) return;
            ReleaseTargets();
            if (nativeMaterial != null) Object.DestroyImmediate(nativeMaterial);
            if (transportMaterial != null) Object.DestroyImmediate(transportMaterial);
            if (transportShader != null) Object.DestroyImmediate(transportShader);
            nativeMaterial = transportMaterial = null; transportShader = null;
            disposed = true;
        }

        const string TransportSource = @"Shader ""Hidden/EndfieldTests/NativeDisplayTransport"" {
Properties { _MainTex(""Encoded image"",2D)=""black""{} }
SubShader { Cull Off ZWrite Off ZTest Always Blend Off
HLSLINCLUDE
#include ""UnityCG.cginc""
Texture2D<float4> _Encoded;
Texture2D<float4> _CameraInput;
int _InputHeight;
sampler2D _MainTex;
struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
V fullscreen(uint id:SV_VertexID) { V o; float2 uv=float2((id<<1u)&2u,id&2u); o.positionCS=float4(uv*float2(2,-2)+float2(-1,1),0,1); o.uv=uv; return o; }
float4 toPresentation(V i):SV_Target {
    float4 c=_Encoded.Load(int3(int2(i.positionCS.xy),0));
    // Inverse transfer followed by the destination's hardware sRGB write.
    // Clamp belongs only to the display storage; EncodedOutput keeps the dither overshoots.
    float3 e=saturate(c.rgb);
    float3 decoded=lerp(e/12.92,pow((e+0.055)/1.055,2.4),step(0.04045,e));
    return float4(decoded,1);
}
struct A { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
V gui(A i) { V o; o.positionCS=mul(UNITY_MATRIX_VP,i.vertex); o.uv=i.uv; return o; }
float4 encodedGui(V i):SV_Target { return float4(tex2D(_MainTex,i.uv).rgb,1); }
float4 normalizeCameraRows(V i):SV_Target {
    int2 pixel=int2(i.positionCS.xy);
    return _CameraInput.Load(int3(pixel.x,_InputHeight-1-pixel.y,0));
}
ENDHLSL
Pass { HLSLPROGRAM
#pragma target 4.5
#pragma vertex fullscreen
#pragma fragment toPresentation
ENDHLSL }
Pass { HLSLPROGRAM
#pragma target 4.5
#pragma vertex gui
#pragma fragment encodedGui
ENDHLSL }
Pass { HLSLPROGRAM
#pragma target 4.5
#pragma vertex fullscreen
#pragma fragment normalizeCameraRows
ENDHLSL }
} FallBack Off }";
    }
}
