Shader "Hidden/HoShader/Endfield/MenuStage"
{
    Properties
    {
        [Enum(Ground,0,Backdrop,1)] _StageMode("Mode", Float)=0
        _PatternMap("Local source ground pattern",2D)="black"{}
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull Off
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_PatternMap); SAMPLER(sampler_PatternMap);
            CBUFFER_START(UnityPerMaterial)
            half _StageMode;
            CBUFFER_END
            struct Attributes {float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
            struct Varyings {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;float2 uv:TEXCOORD1;};
            Varyings Vert(Attributes i)
            {
                Varyings o;o.positionWS=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);o.uv=i.uv;return o;
            }
            // Numerical reproduction of the local source node graph, not a generic Unity sky/floor.
            half Backdrop(float x)
            {
                if(x<0.129411787)return 0.0987579003h;
                if(x<0.150000036)return lerp(0.0987579003h,0.652164221h,saturate((x-0.129411787)/(0.150000036-0.129411787)));
                if(x<0.183823556)return lerp(0.652164221h,0.521067023h,saturate((x-0.150000036)/(0.183823556-0.150000036)));
                if(x<0.204411671)return lerp(0.521067023h,0.44002682h,saturate((x-0.183823556)/(0.204411671-0.183823556)));
                return lerp(0.44002682h,0.448659331h,saturate((x-0.204411671)/(0.3147057-0.204411671)));
            }
            half4 Frag(Varyings i):SV_Target
            {
                if(_StageMode>0.5h)
                {
                    float x=dot(i.positionWS,float3(0.0000179647324,0.0173532171,-0.0000780350792))+0.137688726;
                    return half4((Backdrop(x)*0.84h).xxx,1);
                }
                half p=SAMPLE_TEXTURE2D(_PatternMap,sampler_PatternMap,i.uv*2.0+float2(4.7,0)).r;
                half pattern=saturate((p-0.27727276h)/(0.57727277h-0.27727276h));
                half gray=lerp(0.2287448h,0.32731143h,pattern);
                gray*=lerp(0.61458176h,2.72325397h,saturate(length(i.uv-0.5)/0.9409091));
                float4 shadowCoord=TransformWorldToShadowCoord(i.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #endif
                Light light=GetMainLight(shadowCoord,i.positionWS,half4(1,1,1,1));
                half shadow=saturate((light.shadowAttenuation-0.4974359h)/(0.5153845h-0.4974359h));
                float angle=atan2(light.direction.x,-light.direction.z)+0.699999809;
                float directional=(i.uv.x-0.5)*cos(angle)-(i.uv.y-0.5)*sin(angle)+0.5;
                half mask=max(shadow,smoothstep(0.5,0.55,directional));
                gray*=lerp(1.0h,mask,0.625h)*0.84h;
                return half4(gray.xxx,1);
            }
            ENDHLSL
        }
        // Keep the existing stage visible to depth-texture prepasses (AO/DoF).
        // Its color remains entirely in the original forward pass above.
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half _StageMode;
            CBUFFER_END
            struct DepthAttributes {float3 positionOS:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct DepthVaryings {float4 positionCS:SV_POSITION;UNITY_VERTEX_OUTPUT_STEREO};
            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output=(DepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS=TransformObjectToHClip(input.positionOS);
                return output;
            }
            half4 DepthFrag(DepthVaryings input):SV_Target {return 0;}
            ENDHLSL
        }
    }
}
