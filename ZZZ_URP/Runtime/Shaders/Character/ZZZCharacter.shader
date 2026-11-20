Shader "HoShader/ZZZ/URP/Character"
{
    Properties
    {
        [MainTexture] _MainTex ("Diffuse", 2D) = "white" {}
        [MainColor] _Color ("Tint", Color) = (1,1,1,1)
        _SurfaceType ("Preview Surface: Opaque / Alpha Blend", Float) = 0
        _Cutoff ("Alpha Clip Cutoff", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Toggle] _ZWrite ("Depth Write", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 0

        [Header(FeatureFreeLightingCandidate)]
        _ShadowColor ("Shadow Tone", Color) = (0.7,0.7,0.75,1)
        _ShallowColor ("Transition Tone", Color) = (0.9,0.88,0.88,1)
        _FrontColor ("Lit Tone", Color) = (1,1,1,1)
        _AmbientColor ("Ambient Tint", Color) = (1,1,1,1)
        _AmbientStrength ("Ambient Strength", Range(0,2)) = 0.35
        _ShadowThreshold ("Shadow Threshold", Range(0,1)) = 0.32
        _LightThreshold ("Lit Threshold", Range(0,1)) = 0.72
        _BandSoftness ("Band Softness", Range(0.001,0.5)) = 0.08
        _ReceiveShadow ("Receive URP Main Light Shadow", Range(0,1)) = 1

        [Header(OptionalInputsSemanticsUnverified)]
        _LightTex ("Native Light Texture / Normal Candidate", 2D) = "bump" {}
        _UseNormalMap ("Apply Normal Map Candidate", Float) = 0
        _NormalScale ("Normal Scale", Range(0,2)) = 1
        _UseVertexColor ("Apply Vertex Color Candidate", Float) = 0
        _VertexColorStrength ("Vertex Color Strength", Range(0,1)) = 1
        _MatCapMap ("Selected Native MatCap Candidate", 2D) = "white" {}
        _MatCapStrength ("MatCap Candidate Strength", Range(0,1)) = 0.18
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex);
        TEXTURE2D(_MatCapMap); SAMPLER(sampler_MatCapMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _LightTex_ST;
            float4 _MatCapMap_ST;
            float4 _Color;
            float4 _ShadowColor;
            float4 _ShallowColor;
            float4 _FrontColor;
            float4 _AmbientColor;
            float _SurfaceType;
            float _Cutoff;
            float _ZWrite;
            float _ReceiveShadow;
            float _AmbientStrength;
            float _ShadowThreshold;
            float _LightThreshold;
            float _BandSoftness;
            float _UseNormalMap;
            float _NormalScale;
            float _UseVertexColor;
            float _VertexColorStrength;
            float _MatCapStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLitCandidate"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CharacterVertex
            #pragma fragment CharacterFragment
            #pragma shader_feature_local_fragment _ _MATCAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float4 color : TEXCOORD4;
                float4 shadowCoord : TEXCOORD5;
                half fogFactor : TEXCOORD6;
            };

            Varyings CharacterVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = normal.normalWS;
                output.tangentWS = float4(normal.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;
                output.shadowCoord = TransformWorldToShadowCoord(position.positionWS);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 CharacterFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                if (!IS_FRONT_VFACE(face, true, false)) normalWS = -normalWS;
                if (_UseNormalMap > 0.5)
                {
                    float3 tangentWS = normalize(input.tangentWS.xyz);
                    float3 bitangentWS = normalize(cross(normalWS, tangentWS) * input.tangentWS.w);
                    float3 tangentNormal = UnpackNormalScale(
                        SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, TRANSFORM_TEX(input.uv, _LightTex)), _NormalScale);
                    normalWS = normalize(tangentNormal.x * tangentWS + tangentNormal.y * bitangentWS + tangentNormal.z * normalWS);
                }

                float4 baseSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Color;
                float4 vertexTint = lerp(1.0.xxxx, input.color, saturate(_UseVertexColor * _VertexColorStrength));
                float3 albedo = baseSample.rgb * vertexTint.rgb;
                float alpha = baseSample.a * vertexTint.a;
                if (_SurfaceType > 0.5 && _SurfaceType < 1.5) clip(alpha - _Cutoff);

                Light mainLight = GetMainLight(input.shadowCoord);
                float ndotl = saturate(dot(normalWS, mainLight.direction));
                float shadowVisibility = lerp(1.0, mainLight.shadowAttenuation, saturate(_ReceiveShadow));
                float illumination = ndotl * shadowVisibility;
                float shadowBand = smoothstep(_ShadowThreshold - _BandSoftness, _ShadowThreshold + _BandSoftness, illumination);
                float litBand = smoothstep(_LightThreshold - _BandSoftness, _LightThreshold + _BandSoftness, illumination);
                float3 tone = lerp(_ShadowColor.rgb, _ShallowColor.rgb, shadowBand);
                tone = lerp(tone, _FrontColor.rgb, litBand);
                float3 ambient = SampleSH(normalWS) * _AmbientColor.rgb * _AmbientStrength;
                float3 color = albedo * (tone * mainLight.color * mainLight.distanceAttenuation + ambient);

                #if defined(_MATCAP_ON)
                    float3 normalVS = normalize(TransformWorldToViewDir(normalWS));
                    float2 matcapUV = normalVS.xy * 0.5 + 0.5;
                    float3 matcap = SAMPLE_TEXTURE2D(_MatCapMap, sampler_MatCapMap, matcapUV).rgb;
                    color = lerp(color, color * matcap, saturate(_MatCapStrength));
                #endif

                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            float3 ApplyShadowBiasCandidate(float3 positionWS, float3 normalWS, float3 lightDirectionWS)
            {
                float invNdotL = 1.0 - saturate(dot(lightDirectionWS, normalWS));
                positionWS += lightDirectionWS * _ShadowBias.x;
                positionWS += normalWS * (_ShadowBias.y * invNdotL);
                return positionWS;
            }
            Varyings ShadowVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 lightDirectionWS = _LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    lightDirectionWS = normalize(_LightPosition - positionWS);
                #endif
                positionWS = ApplyShadowBiasCandidate(positionWS, normalWS, lightDirectionWS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionCS = ApplyShadowClamping(output.positionCS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }
            half4 ShadowFragment(Varyings input):SV_Target
            {
                if (_SurfaceType > 0.5 && _SurfaceType < 1.5)
                {
                    half alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * _Color.a;
                    clip(alpha - _Cutoff);
                }
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings DepthVertex(Attributes input)
            {
                Varyings output; output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex); return output;
            }
            half4 DepthFragment(Varyings input):SV_Target
            {
                if (_SurfaceType > 0.5 && _SurfaceType < 1.5)
                    clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * _Color.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float2 uv:TEXCOORD1; };
            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output; output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS); output.uv = TRANSFORM_TEX(input.uv, _MainTex); return output;
            }
            half4 DepthNormalsFragment(Varyings input):SV_Target
            {
                if (_SurfaceType > 0.5 && _SurfaceType < 1.5)
                    clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * _Color.a - _Cutoff);
                float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    return half4(packedNormalWS, 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
