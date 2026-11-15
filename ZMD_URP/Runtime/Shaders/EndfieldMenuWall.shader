Shader "HoShader/Endfield/URP/MenuWall"
{
    Properties
    {
        [MainTexture] _MainTex("Original Wall (sRGB BC7)", 2D) = "white" {}
        [MainColor] _TintColor("Wall Tint (Linear Material Value)", Color) = (0.821434498,0.821434498,0.821434498,1)
        _TintColorIntensity("Tint Intensity", Float) = 1
        _TintColorAlpha("Tint Alpha", Float) = 1
        [ToggleUI] _UseMainTexAsAlpha("Use Texture Red As Alpha", Float) = 1
        _MainTexMipmapBias("Texture Mip Bias", Float) = 0
        _EndfieldStageMipBias("Source Mip Bias", Float) = -1
        _ExpThreshold("Highlight Threshold", Float) = 1
        _ExpIntensity("Highlight Intensity", Float) = 0
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-1"}
        Cull Off ZWrite On ZTest LEqual Blend Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _TintColor;
            float _TintColorIntensity;
            float _TintColorAlpha;
            float _UseMainTexAsAlpha;
            float _MainTexMipmapBias;
            float _EndfieldStageMipBias;
            float _ExpThreshold;
            float _ExpIntensity;
        CBUFFER_END
        struct Attributes {float3 positionOS:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
        Varyings WallVertex(Attributes input)
        {
            Varyings output=(Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionCS=TransformObjectToHClip(input.positionOS);
            output.uv=TRANSFORM_TEX(input.uv,_MainTex);
            return output;
        }
        float4 WallColor(Varyings input):SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float4 sampleValue=SAMPLE_TEXTURE2D_BIAS(_MainTex,sampler_MainTex,input.uv,trunc(_MainTexMipmapBias)+_EndfieldStageMipBias);
            float3 textureRGB=lerp(sampleValue.rgb,float3(1,1,1),_UseMainTexAsAlpha);
            float alpha=saturate(_TintColor.a*_TintColorAlpha*lerp(sampleValue.a,sampleValue.r,_UseMainTexAsAlpha));
            float3 rgb=_TintColor.rgb*_TintColorIntensity*textureRGB;
            rgb=clamp(max(rgb-_ExpThreshold,0)*_ExpIntensity+rgb,0,1000);
            // Original draw86 outputs alpha-premultiplied RGB even for its opaque
            // source surface. With UseMainTexAsAlpha=1 the wall is tint * tex.red.
            return float4(alpha*rgb,alpha);
        }
        half4 WallDepth(Varyings input):SV_Target {return 0;}
        ENDHLSL
        Pass
        {
            Name "WallForward"
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WallVertex
            #pragma fragment WallColor
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WallVertex
            #pragma fragment WallDepth
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
    Fallback Off
}
