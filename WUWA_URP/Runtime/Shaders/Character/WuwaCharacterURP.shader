Shader "HoShader/WutheringWaves/URP/Character/ForwardRecovered"
{
    Properties
    {
        [MainTexture] _BaseMap("Base color / MainTex", 2D) = "white" {}
        _TypeMask("Type mask / FTM", 2D) = "white" {}
        _PackedNormal("Packed normal / N", 2D) = "bump" {}
        _RegionMap("Region ID / RGID", 2D) = "black" {}
        _RampTex("Toon ramp (optional)", 2D) = "white" {}
        _MatCapTex("MatCap (optional)", 2D) = "gray" {}
        _BaseColor("Base color multiplier", Color) = (1,1,1,1)
        _NormalStrength("Native normal strength", Range(0,2)) = 1
        [Toggle] _UseBodyNormal("Use Body normal contract", Float) = 0
        [Toggle] _UseRegionSelection("Use RegionID selection", Float) = 1
        _RegionInfluence("Region influence", Range(0,1)) = 0
        _LightWrap("Light wrap", Range(0,1)) = 0.15
        _RimColor("Rim color", Color) = (0.18,0.28,0.55,1)
        _RimStrength("Rim strength", Range(0,2)) = 0.08
        _RimPower("Rim power", Range(0.1,8)) = 3
        _SpecularStrength("Specular strength", Range(0,1)) = 0.08
        _Roughness("Roughness", Range(0,1)) = 0.65
        _ToonShadowThreshold("Toon shadow threshold", Range(0,1)) = 0.5
        _SolidShadowStrength("Solid shadow strength", Range(0,1)) = 0.1
        _ToonRimWidth("Toon rim width", Range(0.001,0.25)) = 0.05
        _SpecularThreshold("Specular threshold", Range(0,1)) = 0.9
        _RampStrength("Ramp strength", Range(0,1)) = 0
        _MatCapStrength("MatCap strength", Range(0,1)) = 0
        [Toggle] _WuwaEnableShadow("Enable shadow interface", Float) = 0
        [Toggle] _WuwaEnableAO("Enable AO interface", Float) = 0
        [Toggle] _WuwaEnableSSR("Enable SSR interface", Float) = 0
        [Toggle] _WuwaEnableExposure("Enable exposure interface", Float) = 0
        _AOTex("AO input (reserved)", 2D) = "white" {}
        _AOStrength("AO strength", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardRecovered"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Includes/WuwaSurfaceDecode.hlsl"
            #include "WuwaCharacterLighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_TypeMask); SAMPLER(sampler_TypeMask);
            TEXTURE2D(_PackedNormal); SAMPLER(sampler_PackedNormal);
            TEXTURE2D(_RegionMap); SAMPLER(sampler_RegionMap);
            TEXTURE2D(_RampTex); SAMPLER(sampler_RampTex);
            TEXTURE2D(_MatCapTex); SAMPLER(sampler_MatCapTex);
            TEXTURE2D(_AOTex); SAMPLER(sampler_AOTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _RampTex_ST, _MatCapTex_ST;
                half4 _BaseColor, _RimColor;
                half _NormalStrength, _UseBodyNormal, _UseRegionSelection, _RegionInfluence;
                half _LightWrap, _RimStrength, _RimPower;
                half _SpecularStrength, _Roughness, _RampStrength, _MatCapStrength;
                half _ToonShadowThreshold, _SolidShadowStrength, _ToonRimWidth, _SpecularThreshold;
                half _WuwaEnableShadow, _WuwaEnableAO, _WuwaEnableSSR, _WuwaEnableExposure;
                half _AOStrength, _Cull;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv0 : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD2;
                float3 bitangentWS : TEXCOORD3;
                float2 uv : TEXCOORD4;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = normalInputs.normalWS;
                output.tangentWS = normalInputs.tangentWS;
                output.bitangentWS = normalInputs.bitangentWS;
                output.uv = TRANSFORM_TEX(input.uv0, _BaseMap);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                float2 packedNormal = SAMPLE_TEXTURE2D(_PackedNormal, sampler_PackedNormal, input.uv).xy;
                float3 normalTS = WuwaDecodeBodyTangentNormal(packedNormal, _NormalStrength);
                if (_UseBodyNormal < 0.5)
                {
                    float2 genericXY = packedNormal * 2.0 - 1.0;
                    normalTS = float3(genericXY, sqrt(saturate(1.0 - dot(genericXY, genericXY))));
                }
                float typeSelector = SAMPLE_TEXTURE2D(_TypeMask, sampler_TypeMask, input.uv).a;
                float regionSample = SAMPLE_TEXTURE2D_LOD(_RegionMap, sampler_RegionMap, input.uv, 0).r;
                uint regionID = WuwaDecodeBodyRegionID(regionSample, typeSelector);
                float regionFactor = saturate((float)regionID / 15.0);
                base *= lerp(1.0, 0.85 + 0.3 * regionFactor, _RegionInfluence * _UseRegionSelection);
                float3 normalWS = SafeNormalize(input.tangentWS * normalTS.x + input.bitangentWS * normalTS.y + input.normalWS * normalTS.z);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light mainLight = GetMainLight();
                float shadowAttenuation = 1.0;
                if (_WuwaEnableShadow > 0.5)
                {
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    shadowAttenuation = GetMainLight(shadowCoord).shadowAttenuation;
                }
                float3 ambient = SampleSH(normalWS);
                WuwaForwardSurface surface;
                surface.baseColor = base;
                surface.normalWS = normalWS;
                surface.positionWS = input.positionWS;
                surface.viewDirWS = viewDir;
                surface.alpha = 1;
                float3 color = WuwaEvaluateForwardLighting(surface, mainLight, ambient, shadowAttenuation,
                    _WuwaEnableShadow, _LightWrap, _RimStrength, _RimPower, _SpecularStrength, _Roughness, _RimColor.rgb);
                float ndl = saturate(dot(normalWS, mainLight.direction));
                float toonBand = smoothstep(_ToonShadowThreshold - _ToonRimWidth,
                    _ToonShadowThreshold + _ToonRimWidth, ndl);
                float3 toonSurface = base * lerp(1.0 - _SolidShadowStrength, 1.0, toonBand);
                color = lerp(toonSurface * (ambient + 0.35), color, 0.65);
                float ramp = SAMPLE_TEXTURE2D(_RampTex, sampler_RampTex, float2(saturate(dot(normalWS, mainLight.direction)), .5)).r;
                color = lerp(color, color * ramp, _RampStrength);
                float3 normalVS = TransformWorldToViewDir(normalWS);
                float2 matcapUV = normalVS.xy * .5 + .5;
                color += SAMPLE_TEXTURE2D(_MatCapTex, sampler_MatCapTex, matcapUV).rgb * _MatCapStrength;
                if (_WuwaEnableAO > 0.5)
                {
                    float ao = SAMPLE_TEXTURE2D(_AOTex, sampler_AOTex, input.uv).r;
                    color *= lerp(1.0, ao, _AOStrength);
                }
                return half4(max(color, 0), 1);
            }
            ENDHLSL
        }
    }
}
