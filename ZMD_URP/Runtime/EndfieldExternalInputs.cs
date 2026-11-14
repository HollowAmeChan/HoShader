using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Producer API for a future renderer adapter. Textures must belong to the current camera,
    /// use normalized screen UV, and already resolve object ownership/depth/eye identity.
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

        /// <summary>Call at the beginning/end of every camera, including cameras with no producer.</summary>
        public static void Clear(CommandBuffer command)
        {
            command.SetGlobalVector(Flags, Vector4.zero);
            command.SetGlobalFloat(NativeShadowMaskValid, 0);
        }

        /// <summary>Original RG contract: R cast shadow, G local/contact visibility. Producer owns current-camera identity.</summary>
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
