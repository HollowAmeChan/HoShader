Shader "HoShader/Endfield/URP/MenuFloor"
{
    Properties
    {
        [MainTexture] _BaseTex("Original Floor Base (Linear BC7)", 2D) = "white" {}
        _BlendSDFTex("Original Floor SDF (Linear BC7)", 2D) = "white" {}
        [MainColor] _TintColor("Floor Tint (Linear Material Value)", Color) = (0.791151166,0.791151166,0.791151166,1)
        _TintColorIntensity("Tint Intensity", Float) = 1
        _TintColorAlpha("Tint Alpha", Float) = 1
        _BlendTint("SDF Blend Tint (Linear Material Value)", Color) = (1,1,1,0.0117647061)
        _SDFSwitchStart("SDF Depth Switch Start", Float) = 30.7
        _SDFSwitchEnd("SDF Depth Switch End", Float) = 14.1
        _EndfieldStageMipBias("Source Mip Bias", Float) = -1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull Off ZWrite On ZTest LEqual Blend Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "EndfieldStageShadow.hlsl"
        TEXTURE2D(_BaseTex); SAMPLER(sampler_BaseTex);
        TEXTURE2D(_BlendSDFTex); SAMPLER(sampler_BlendSDFTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseTex_ST;
            float4 _BlendSDFTex_ST;
            float4 _TintColor;
            float4 _BlendTint;
            float _TintColorIntensity;
            float _TintColorAlpha;
            float _SDFSwitchStart;
            float _SDFSwitchEnd;
            float _EndfieldStageMipBias;
        CBUFFER_END
        struct Attributes {float3 positionOS:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float viewZ:TEXCOORD1;float3 positionWS:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
        Varyings FloorVertex(Attributes input)
        {
            Varyings output=(Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 positionWS=TransformObjectToWorld(input.positionOS);
            output.positionCS=TransformWorldToHClip(positionWS);
            output.positionWS=positionWS;
            output.viewZ=TransformWorldToView(positionWS).z;
            output.uv=input.uv;
            return output;
        }
        float4 FloorColor(Varyings input):SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float4 baseValue=SAMPLE_TEXTURE2D_BIAS(_BaseTex,sampler_BaseTex,TRANSFORM_TEX(input.uv,_BaseTex),_EndfieldStageMipBias);
            float4 sdfValue=SAMPLE_TEXTURE2D_BIAS(_BlendSDFTex,sampler_BlendSDFTex,TRANSFORM_TEX(input.uv,_BlendSDFTex),_EndfieldStageMipBias);
            // Original ForwardOnly draw87 color arithmetic. The recovered interval
            // is reversed: close pixels use derivative-normalized SDF coverage.
            float distanceValue=0.5-sdfValue.r;
            float2 derivative=float2(ddx_coarse(distanceValue),ddy_coarse(distanceValue));
            float derivativeLength=max(sqrt(dot(derivative,derivative)),1e-20);
            float depthBlend=saturate((abs(input.viewZ)-_SDFSwitchStart)/(_SDFSwitchEnd-_SDFSwitchStart));
            float coverage=saturate(0.5-lerp(distanceValue,distanceValue/derivativeLength,depthBlend));
            float alpha=baseValue.a*_TintColor.a*_TintColorAlpha;
            float blendWeight=saturate((alpha+sdfValue.a)*_BlendTint.a);
            float3 rgb=baseValue.rgb*_TintColor.rgb*_TintColorIntensity
                +blendWeight*(coverage*_BlendTint.rgb)*sdfValue.a;
            rgb*=EndfieldFloorCastShadow(input.positionWS);
            return float4(rgb,alpha);
        }
        half4 FloorDepth(Varyings input):SV_Target {return 0;}
        ENDHLSL
        Pass
        {
            Name "FloorForward"
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex FloorVertex
            #pragma fragment FloorColor
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex FloorVertex
            #pragma fragment FloorDepth
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
    Fallback Off
}
