Shader "Hidden/HoUrpExtension/Tests/PreGlow"
{
    Properties { [HideInInspector] _HoPreGlowTexture("Image before glow", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment ProbeFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D_X(_HoPreGlowTexture);
            float4 ProbeFragment(Varyings input) : SV_Target
            {
                float4 curr = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0);
                float4 pre = SAMPLE_TEXTURE2D_X_LOD(_HoPreGlowTexture, sampler_LinearClamp, input.texcoord, 0);
                return float4(curr.r,pre.r,abs(curr.r-pre.r),curr.a);
            }
            ENDHLSL
        }
    }
}
