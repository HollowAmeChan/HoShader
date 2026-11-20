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
        [Enum(Disabled,0,InstalledStandard,1)] _ZZZStandardInputs ("Recovered Standard Surface Inputs", Float) = 0
        _BumpScale ("Native Standard Normal Scale", Range(-5,5)) = 1
        _Metallic ("Native Standard Metallic Scale", Range(0,1)) = 0
        _OtherDataTex ("Native R Material ID / G Metallic / B Specular Mask", 2D) = "white" {}
        _OtherDataTex2 ("Native R Transparency / G Smoothness / B Emission", 2D) = "white" {}
        [Toggle] _DoubleSided ("Native Backface UV3 Selection", Float) = 0
        [Toggle] _SymmetryUV ("Native Encoded Diffuse UV3 Selection", Float) = 0
        _ZZZGlobalMipBias ("Native Sampling Mip Bias", Float) = 0
        [IntRange] _ZZZDebugView ("Surface Debug: 0 Lit 1 Diffuse 2 NTS 3 NWS 4 Bias 5 ID 6 Region 7 Metal 8 Spec 9 Alpha 10 Smooth 11 Emission", Range(0,11)) = 0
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
        TEXTURE2D(_OtherDataTex); SAMPLER(sampler_OtherDataTex);
        TEXTURE2D(_OtherDataTex2); SAMPLER(sampler_OtherDataTex2);
        #include "Includes/ZZZStandardSurface.hlsl"
        #include "Includes/ZZZExternalLightingInputs.hlsl"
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
            float _ZZZStandardInputs;
            float _BumpScale;
            float _Metallic;
            float _DoubleSided;
            float _SymmetryUV;
            float _ZZZGlobalMipBias;
            float _ZZZDebugView;
        CBUFFER_END

        // Shared preview surface policy, not a claim of native pass/blend-state parity.
        // Non-Standard callers prepare the ST-transformed UV in their vertex stage.
        float4 ZZZSampleDiffuseCandidate(float2 uv, float2 uv3, bool frontFace)
        {
            if (_ZZZStandardInputs > 0.5)
            {
                ZZZStandardUVs selected = ZZZSelectStandardUVs(uv, uv3, frontFace, _DoubleSided, _SymmetryUV);
                return SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, selected.diffuse, _ZZZGlobalMipBias) * _Color;
            }
            return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * _Color;
        }

        float4 ZZZVertexTintCandidate(float4 color)
        {
            return lerp(1.0.xxxx, color, saturate(_UseVertexColor * _VertexColorStrength));
        }

        void ZZZClipSurfaceCandidate(float2 uv, float2 uv3, bool frontFace, float4 color)
        {
            if (_SurfaceType > 0.5 && _SurfaceType < 1.5)
                clip(ZZZSampleDiffuseCandidate(uv, uv3, frontFace).a * ZZZVertexTintCandidate(color).a - _Cutoff);
        }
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
                float2 uv3 : TEXCOORD3;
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
                float2 uv3 : TEXCOORD7;
                float3 bitangentWS : TEXCOORD8;
            };

            Varyings CharacterVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = normalize(normal.normalWS);
                output.tangentWS = float4(normalize(normal.tangentWS), input.tangentOS.w * GetOddNegativeScale());
                output.bitangentWS = cross(output.normalWS, output.tangentWS.xyz) * output.tangentWS.w;
                output.uv = _ZZZStandardInputs > 0.5 ? input.uv : TRANSFORM_TEX(input.uv, _MainTex);
                output.uv3 = input.uv3;
                output.color = input.color;
                output.shadowCoord = TransformWorldToShadowCoord(position.positionWS);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            float4 CharacterFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                if (!IS_FRONT_VFACE(face, true, false)) normalWS = -normalWS;
                bool frontFace = IS_FRONT_VFACE(face, true, false);
                ZZZStandardUVs nativeUVs = ZZZSelectStandardUVs(input.uv, input.uv3, frontFace,
                    _DoubleSided, _SymmetryUV);
                float3 nativeLight = 0.5;
                float3 nativeNormalTS = float3(0, 0, 1);
                ZZZStandardPackedData nativePacked = (ZZZStandardPackedData)0;
                if (_ZZZStandardInputs > 0.5)
                {
                    nativeLight = SAMPLE_TEXTURE2D_BIAS(_LightTex, sampler_MainTex, nativeUVs.data, _ZZZGlobalMipBias).rgb;
                    nativeNormalTS = ZZZDecodeStandardNormalTS(nativeLight, _BumpScale, frontFace);
                    normalWS = ZZZStandardNormalToWorld(nativeNormalTS, input.normalWS, input.tangentWS.xyz, input.bitangentWS);
                    nativePacked = ZZZDecodeStandardPackedData(
                        SAMPLE_TEXTURE2D_BIAS(_OtherDataTex, sampler_MainTex, nativeUVs.data, _ZZZGlobalMipBias).rgb,
                        SAMPLE_TEXTURE2D_BIAS(_OtherDataTex2, sampler_MainTex, nativeUVs.data, _ZZZGlobalMipBias).rgb,
                        _Metallic);
                }
                else if (_UseNormalMap > 0.5)
                {
                    float3 tangentWS = normalize(input.tangentWS.xyz);
                    float3 bitangentWS = normalize(cross(normalWS, tangentWS) * input.tangentWS.w);
                    float3 tangentNormal = UnpackNormalScale(
                        SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, TRANSFORM_TEX(input.uv, _LightTex)), _NormalScale);
                    normalWS = normalize(tangentNormal.x * tangentWS + tangentNormal.y * bitangentWS + tangentNormal.z * normalWS);
                }

                float4 baseSample = ZZZSampleDiffuseCandidate(input.uv, input.uv3, frontFace);
                float4 vertexTint = ZZZVertexTintCandidate(input.color);
                float3 albedo = baseSample.rgb * vertexTint.rgb;
                float alpha = baseSample.a * vertexTint.a;
                if (_SurfaceType > 0.5 && _SurfaceType < 1.5) clip(alpha - _Cutoff);

                if (_ZZZStandardInputs > 0.5 && _ZZZDebugView > 0.5)
                {
                    if (_ZZZDebugView < 1.5) return float4(albedo, 1);
                    if (_ZZZDebugView < 2.5) return float4(nativeNormalTS * 0.5 + 0.5, 1);
                    if (_ZZZDebugView < 3.5) return float4(normalWS * 0.5 + 0.5, 1);
                    float value = _ZZZDebugView < 4.5 ? ZZZStandardDiffuseBias(nativeLight) * 0.5 + 0.5
                        : _ZZZDebugView < 5.5 ? nativePacked.materialID
                        : _ZZZDebugView < 6.5 ? (float)nativePacked.region / 4.0
                        : _ZZZDebugView < 7.5 ? nativePacked.metallic
                        : _ZZZDebugView < 8.5 ? nativePacked.specularMask
                        : _ZZZDebugView < 9.5 ? nativePacked.transparency
                        : _ZZZDebugView < 10.5 ? nativePacked.smoothness : nativePacked.emissionMask;
                    return float4(value, value, value, 1);
                }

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
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float2 uv3:TEXCOORD3; float4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float2 uv3:TEXCOORD1; float4 color:COLOR; };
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
                output.uv = _ZZZStandardInputs > 0.5 ? input.uv : TRANSFORM_TEX(input.uv, _MainTex);
                output.uv3 = input.uv3;
                output.color = input.color;
                return output;
            }
            half4 ShadowFragment(Varyings input, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                ZZZClipSurfaceCandidate(input.uv, input.uv3, IS_FRONT_VFACE(face, true, false), input.color);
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
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float2 uv3:TEXCOORD3; float4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float2 uv3:TEXCOORD1; float4 color:COLOR; };
            Varyings DepthVertex(Attributes input)
            {
                Varyings output; output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = _ZZZStandardInputs > 0.5 ? input.uv : TRANSFORM_TEX(input.uv, _MainTex);
                output.uv3 = input.uv3;
                output.color = input.color;
                return output;
            }
            half4 DepthFragment(Varyings input, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                ZZZClipSurfaceCandidate(input.uv, input.uv3, IS_FRONT_VFACE(face, true, false), input.color);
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
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; float2 uv3:TEXCOORD3; float4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float2 uv:TEXCOORD1; float2 uv3:TEXCOORD2; float3 tangentWS:TEXCOORD3; float3 bitangentWS:TEXCOORD4; float4 color:COLOR; };
            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output; output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                output.tangentWS = normalize(TransformObjectToWorldDir(input.tangentOS.xyz));
                output.bitangentWS = cross(output.normalWS, output.tangentWS) * (input.tangentOS.w * GetOddNegativeScale());
                output.uv = _ZZZStandardInputs > 0.5 ? input.uv : TRANSFORM_TEX(input.uv, _MainTex);
                output.uv3 = input.uv3;
                output.color = input.color;
                return output;
            }
            float4 DepthNormalsFragment(Varyings input, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                bool frontFace = IS_FRONT_VFACE(face, true, false);
                ZZZClipSurfaceCandidate(input.uv, input.uv3, frontFace, input.color);
                float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                if (_ZZZStandardInputs > 0.5)
                {
                    ZZZStandardUVs nativeUVs = ZZZSelectStandardUVs(input.uv, input.uv3, frontFace,
                        _DoubleSided, _SymmetryUV);
                    float3 normalTS = ZZZDecodeStandardNormalTS(
                        SAMPLE_TEXTURE2D_BIAS(_LightTex, sampler_MainTex, nativeUVs.data, _ZZZGlobalMipBias).rgb,
                        _BumpScale, frontFace);
                    normalWS = ZZZStandardNormalToWorld(normalTS, input.normalWS, input.tangentWS, input.bitangentWS);
                }
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    return half4(packedNormalWS, 0.0);
                #else
                    return float4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
