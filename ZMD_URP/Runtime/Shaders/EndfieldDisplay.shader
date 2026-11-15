Shader "Hidden/HoShader/Endfield/Display"
{
    Properties
    {
        [NoScaleOffset] _LogLut2D("Original linear log LUT", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "CameraDisplay"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "EndfieldNativePostCore.hlsl"
            TEXTURE2D(_LogLut2D);
            float4 _NativePostExposure, _NativePostLutParams;
            float4 _NativePostVignette1, _NativePostVignette2, _NativePostVignetteColor;

            float4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0);
                float2 size = _BlitTexture_TexelSize.zw;
                float4 encoded = EndfieldNativePostApply(source, input.texcoord,
                    float4(size, rcp(size)), _NativePostExposure, _NativePostLutParams,
                    _NativePostVignette1, _NativePostVignette2, _NativePostVignetteColor,
                    TEXTURE2D_ARGS(_LogLut2D, sampler_LinearClamp));
                // The recovered consumer already returns encoded sRGB with dither.
                // Decode for URP's linear camera target, avoiding a second encoding.
                float3 e = saturate(encoded.rgb);
                float3 decoded = lerp(e / 12.92, pow((e + .055) / 1.055, 2.4), step(.04045, e));
                return float4(decoded, encoded.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
