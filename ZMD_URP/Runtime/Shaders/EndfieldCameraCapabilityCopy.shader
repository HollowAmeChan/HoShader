Shader "Hidden/HoShader/Endfield/CameraCapabilityCopy"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #define USE_FULL_PRECISION_BLIT_TEXTURE 1
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        float4 CopyColor(Varyings i):SV_Target
        { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord, 0); }
        float4 CopyRawDepth(Varyings i):SV_Target
        { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, i.texcoord, 0).rrrr; }
        ENDHLSL
        Pass
        {
            Name "CopyCurrentLinearHdr"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment CopyColor
            ENDHLSL
        }
        Pass
        {
            Name "CopyCurrentRawDepth"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment CopyRawDepth
            ENDHLSL
        }
    }
    Fallback Off
}
