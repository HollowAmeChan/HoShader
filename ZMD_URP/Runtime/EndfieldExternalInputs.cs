using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Producer API for a future renderer adapter. Textures must belong to the current camera
    /// and already resolve object ownership/depth/eye identity. Each binding declares its own
    /// normalized-UV or integer-pixel contract; these resource stages are not interchangeable.
    /// This API does not install any renderer feature or generate screen-space effects.
    /// </summary>
    public static class EndfieldExternalInputs
    {
        public static readonly int Flags = Shader.PropertyToID("_EndfieldExternalFlags");
        public static readonly int SelfShadow = Shader.PropertyToID("_EndfieldSelfShadowTexture");
        public static readonly int ScreenRim = Shader.PropertyToID("_EndfieldScreenRimTexture");
        public static readonly int HairShadow = Shader.PropertyToID("_EndfieldHairShadowTexture");
        public static readonly int IndirectLight = Shader.PropertyToID("_EndfieldGITexture");
        public static readonly int NativeShadowMask = Shader.PropertyToID("_EndfieldIlluminationScreenShadowMask");
        public static readonly int NativeShadowMaskValid = Shader.PropertyToID("_EndfieldIlluminationScreenMaskValid");
        public static readonly int HairTShadowInputs = Shader.PropertyToID("_EndfieldHairTShadowInputs");
        public static readonly int HairTShadowInputsValid = Shader.PropertyToID("_EndfieldHairTShadowInputsValid");
        public static readonly int PunctualResources = Shader.PropertyToID("_EndfieldPunctualResources");
        public static readonly int PunctualShadowVisibility = Shader.PropertyToID("_EndfieldPunctualShadowVisibility");
        public static readonly int PunctualCameraDepth = Shader.PropertyToID("_EndfieldPunctualCameraDepth");
        public static readonly int SecondaryCharacterShadow = Shader.PropertyToID("_EndfieldSecondaryCharacterShadow");
        public static readonly int SecondaryCharacterShadowValid = Shader.PropertyToID("_EndfieldSecondaryCharacterShadowValid");
        public static readonly int NativeMipBias = Shader.PropertyToID("_EndfieldNativeMipBias");
        public static readonly int NativeSurfaceSampling = Shader.PropertyToID("_EndfieldNativeSurfaceSampling");
        public static readonly int ActorSurfaceSampling = Shader.PropertyToID("_EndfieldActorSurfaceSampling");
        public static readonly int NativeVfxTime = Shader.PropertyToID("_EndfieldNativeVfxTime");
        public static readonly int ActorVfxTime = Shader.PropertyToID("_EndfieldActorVfxTime");

        /// <summary>Call at the beginning/end of every camera, including cameras with no producer.</summary>
        public static void Clear(CommandBuffer command)
        {
            command.SetGlobalVector(Flags, Vector4.zero);
            command.SetGlobalFloat(NativeShadowMaskValid, 0);
            command.SetGlobalFloat(HairTShadowInputsValid, 0);
            command.SetGlobalVector(PunctualResources, Vector4.zero);
            command.SetGlobalFloat(SecondaryCharacterShadowValid, 0);
            ClearNativeSurfaceMipBias(command);
            ClearNativeVfxTime(command);
        }

        /// <summary>Original _VFXParams0.w. Bind after Clear for the current camera.</summary>
        public static void BindNativeVfxTime(CommandBuffer command, float sourceTime)
        {
            if (!EndfieldPropertyBlocks.Finite(sourceTime)) throw new System.ArgumentOutOfRangeException(nameof(sourceTime));
            command.SetGlobalVector(NativeVfxTime, new Vector4(1, sourceTime, 0, 0));
        }

        /// <summary>Renderer/index MPB override, independent of any lighting profile.</summary>
        public static void BindNativeVfxTime(MaterialPropertyBlock destination, float sourceTime)
        {
            if (!EndfieldPropertyBlocks.Finite(sourceTime)) throw new System.ArgumentOutOfRangeException(nameof(sourceTime));
            destination.SetVector(ActorVfxTime, new Vector4(1, sourceTime, 0, 0));
        }

        public static void ClearNativeVfxTime(CommandBuffer command) => command.SetGlobalVector(NativeVfxTime, Vector4.zero);
        public static void ClearNativeVfxTime(MaterialPropertyBlock destination) => destination.SetVector(ActorVfxTime, Vector4.zero);

        /// <summary>
        /// Explicit source-global bias for native surface SampleBias consumers.
        /// Does not change URP _GlobalMipBias, texture mipMapBias or fixed-LOD
        /// lookup/screen queries. Hair/HairT LineMap remains unbiased Sample.
        /// Bind after Clear for each camera. An explicit per-renderer captured
        /// profile takes precedence; absent one, Clear restores the URP fallback.
        /// </summary>
        public static void BindNativeSurfaceMipBias(CommandBuffer command, float mipBias)
        {
            if (!EndfieldPropertyBlocks.Finite(mipBias))
                throw new System.ArgumentOutOfRangeException(nameof(mipBias), "Native mip bias must be finite.");
            command.SetGlobalVector(NativeMipBias, new Vector4(1, mipBias, 0, 0));
        }

        /// <summary>Disable only the native bias override, preserving URP's own global.</summary>
        public static void ClearNativeSurfaceMipBias(CommandBuffer command)
            => command.SetGlobalVector(NativeMipBias, Vector4.zero);

        /// <summary>
        /// Explicit renderer/index surface override, independent of the illumination profile.
        /// Precedence is this actor override, captured profile, camera, then URP.
        /// The caller must preserve foreign MPB properties and update existing index blocks.
        /// </summary>
        public static void BindNativeSurfaceMipBias(MaterialPropertyBlock destination, float mipBias)
        {
            if (!EndfieldPropertyBlocks.Finite(mipBias))
                throw new System.ArgumentOutOfRangeException(nameof(mipBias), "Native mip bias must be finite.");
            destination.SetVector(ActorSurfaceSampling, new Vector4(1, mipBias, 0, 0));
        }

        /// <summary>Release only the independent actor override, preserving profile/camera/URP inputs.</summary>
        public static void ClearNativeSurfaceMipBias(MaterialPropertyBlock destination)
            => destination.SetVector(ActorSurfaceSampling, Vector4.zero);

        /// <summary>
        /// HairT AutoRim consumes the original character-atlas visibility after directional
        /// shadow strength, before CP1.z. This is distinct from main CSM R and raw screen G.
        /// Supply the resolved current-camera/receiver result; no producer is synthesized.
        /// </summary>
        public static void BindNativeSecondarySpecularInputs(CommandBuffer command, Texture characterShadowVisibility = null)
        {
            if (characterShadowVisibility != null) command.SetGlobalTexture(SecondaryCharacterShadow, characterShadowVisibility);
            command.SetGlobalFloat(SecondaryCharacterShadowValid, characterShadowVisibility != null ? 1 : 0);
        }

        /// <summary>
        /// HairT has no opaque ScreenSpaceShadowMask consumer. Supply a current-camera,
        /// full-resolution, integer-pixel-aligned RG resolve: R is original CSM/ASM scene
        /// visibility AFTER directional strength and BEFORE CP1.z; G is original character
        /// atlas visibility AFTER directional strength, with NO CP1.z. These are source
        /// HairT _3707 and _3703, not opaque screen R/raw G. This method only binds an
        /// explicitly resolved producer result; it does not render the native atlases.
        /// </summary>
        public static void BindNativeHairTShadowInputs(CommandBuffer command, Texture resolvedVisibility = null)
        {
            if (resolvedVisibility != null) command.SetGlobalTexture(HairTShadowInputs, resolvedVisibility);
            command.SetGlobalFloat(HairTShadowInputsValid, resolvedVisibility != null ? 1 : 0);
        }

        /// <summary>
        /// Final native-contract visibility per stable source-light slice, and optional original
        /// current-camera depth. The caller owns camera/receiver identity, slices, source shadow
        /// strength/atlas filtering and projection. No neutral shadow or depth is synthesized.
        /// Call Clear for every camera with no producer. Depth is sampled point-clamp, LOD zero.
        /// </summary>
        public static void BindNativePunctualInputs(CommandBuffer command, Texture visibilityArray = null,
            Texture cameraDepth = null, Vector4 depthZBufferParams = default, Vector4 nativeScreenParams = default)
        {
            bool shadowValid = visibilityArray != null && visibilityArray.dimension == TextureDimension.Tex2DArray;
            int slices = visibilityArray is Texture2DArray array ? array.depth
                : visibilityArray is RenderTexture renderTexture ? renderTexture.volumeDepth : 0;
            shadowValid &= slices > 0;
            bool depthValid = cameraDepth != null && EndfieldPropertyBlocks.Finite(depthZBufferParams.x)
                && EndfieldPropertyBlocks.Finite(depthZBufferParams.y) && EndfieldPropertyBlocks.Finite(depthZBufferParams.z)
                && EndfieldPropertyBlocks.Finite(depthZBufferParams.w) && nativeScreenParams.x > 0 && nativeScreenParams.y > 0
                && EndfieldPropertyBlocks.Finite(nativeScreenParams.x) && EndfieldPropertyBlocks.Finite(nativeScreenParams.y)
                && EndfieldPropertyBlocks.Finite(nativeScreenParams.z) && EndfieldPropertyBlocks.Finite(nativeScreenParams.w)
                && Mathf.Abs(depthZBufferParams.z) + Mathf.Abs(depthZBufferParams.w) > 0
                && Mathf.Abs(nativeScreenParams.z - (1 + 1 / nativeScreenParams.x)) < 1e-6f
                && Mathf.Abs(nativeScreenParams.w - (1 + 1 / nativeScreenParams.y)) < 1e-6f;
            if (shadowValid) command.SetGlobalTexture(PunctualShadowVisibility, visibilityArray);
            if (depthValid)
            {
                command.SetGlobalTexture(PunctualCameraDepth, cameraDepth);
                command.SetGlobalVector("_EndfieldPunctualDepthZBufferParams", depthZBufferParams);
                command.SetGlobalVector("_EndfieldPunctualScreenParams", nativeScreenParams);
            }
            command.SetGlobalVector(PunctualResources, new Vector4(shadowValid ? 1 : 0, depthValid ? 1 : 0, shadowValid ? slices : 0, 0));
        }

        /// <summary>
        /// Original RG contract: R producer-resolved scene shadow; G raw character-atlas
        /// visibility on classified character receivers (1 elsewhere). Opaque Forward applies
        /// directional shadow strength to R again before CP1.z. Producer owns current-camera,
        /// full-resolution pixel and receiver identity. See SourceShadowProducerAudit.md.
        /// </summary>
        public static void BindNativeShadowMask(CommandBuffer command, Texture mask)
        {
            if (mask != null) command.SetGlobalTexture(NativeShadowMask, mask);
            command.SetGlobalFloat(NativeShadowMaskValid, mask != null ? 1 : 0);
        }

        /// <summary>Bindings: R visibility (1 neutral), RGB additive rim, R visibility, RGB linear diffuse irradiance.</summary>
        public static void Bind(CommandBuffer command, Texture selfShadow = null, Texture screenRim = null,
            Texture hairShadow = null, Texture indirectLight = null)
        {
            if (selfShadow != null) command.SetGlobalTexture(SelfShadow, selfShadow);
            if (screenRim != null) command.SetGlobalTexture(ScreenRim, screenRim);
            if (hairShadow != null) command.SetGlobalTexture(HairShadow, hairShadow);
            if (indirectLight != null) command.SetGlobalTexture(IndirectLight, indirectLight);
            command.SetGlobalVector(Flags, new Vector4(selfShadow != null ? 1 : 0, screenRim != null ? 1 : 0,
                hairShadow != null ? 1 : 0, indirectLight != null ? 1 : 0));
        }
    }
}
