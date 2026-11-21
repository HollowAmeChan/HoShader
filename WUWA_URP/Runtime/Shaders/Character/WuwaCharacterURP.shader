Shader "HoShader/WutheringWaves/URP/Character/ForwardRecovered"
{
    Properties
    {
        [MainTexture] _BaseMap("MainTex", 2D) = "white" {}
        _TypeMask("Type mask / FTM", 2D) = "white" {}
        _PackedNormal("Body packed normal / N", 2D) = "bump" {}
        _RegionMap("Region ID / RGID", 2D) = "black" {}
        _RampTex("Native five-row ramp", 2D) = "white" {}
        _MatCapTex("Native MatCap", 2D) = "gray" {}
        _HairRampTex("Hair four-row ramp", 2D) = "white" {}
        _HairNoiseTex("Hair noise", 2D) = "gray" {}
        _HairUVTex("Hair direction / HN", 2D) = "gray" {}
        _VariantMaskTex("Hair HM / face SDF", 2D) = "white" {}
        _EyeSecondLightTex("Eye second light", 2D) = "black" {}
        _EyeHeightLightMap("Eye height light", 2D) = "black" {}
        _MainTex("Eye native t2", 2D) = "white" {}
        [Enum(Hair,0,Face,1,Body,2,Eye,3)] _MaterialType("Native material variant", Float) = 2
        [Enum(Up,0,Down,1,Cloth,2)] _BodyVariant("Body compiled variant", Float) = 0
        [HideInInspector] _WuwaNativeReady("Native payload loaded", Float) = 0
        [Enum(Combined,0,MaterialColor,1,SubsurfaceRamp,2,MaterialShadow,3,NativeNormal,4,MetalRoughRegion,5,RampUV,6)] _RecoveredDebug("Recovered intermediate", Float) = 0
        [Toggle] _WuwaEnableShadow("Enable shadow interface", Float) = 0
        [Toggle] _WuwaEnableAO("Enable AO interface", Float) = 0
        [Toggle] _WuwaEnableSSR("Enable SSR interface (reserved)", Float) = 0
        [Toggle] _WuwaEnableExposure("Enable exposure interface (reserved)", Float) = 0
        _AOTex("AO input (reserved)", 2D) = "white" {}
        _AOStrength("AO weight", Range(0,1)) = 0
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
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_TypeMask); SAMPLER(sampler_TypeMask);
            TEXTURE2D(_PackedNormal); SAMPLER(sampler_PackedNormal);
            TEXTURE2D(_RegionMap); SAMPLER(sampler_RegionMap);
            TEXTURE2D(_RampTex); SAMPLER(sampler_RampTex);
            TEXTURE2D(_MatCapTex); SAMPLER(sampler_MatCapTex);
            TEXTURE2D(_HairRampTex); SAMPLER(sampler_HairRampTex);
            TEXTURE2D(_HairNoiseTex); SAMPLER(sampler_HairNoiseTex);
            TEXTURE2D(_HairUVTex); SAMPLER(sampler_HairUVTex);
            TEXTURE2D(_VariantMaskTex); SAMPLER(sampler_VariantMaskTex);
            TEXTURE2D(_EyeSecondLightTex); SAMPLER(sampler_EyeSecondLightTex);
            TEXTURE2D(_EyeHeightLightMap); SAMPLER(sampler_EyeHeightLightMap);
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_AOTex); SAMPLER(sampler_AOTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _WuwaNativeMaterial[192];
                float4 _WuwaNativePrimitive[64];
                float4 _WuwaNativeLighting[64];
                float _MaterialType, _BodyVariant, _WuwaNativeReady, _RecoveredDebug;
                float _WuwaEnableShadow, _WuwaEnableAO, _WuwaEnableSSR, _WuwaEnableExposure, _AOStrength;
            CBUFFER_END
            #include "Includes/WuwaBodyRecovered.hlsl"
            #include "Includes/WuwaHairFaceRecovered.hlsl"
            #include "Includes/WuwaNativeLighting.hlsl"
            #include "Includes/WuwaEyeRecovered.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float4 uv : TEXCOORD3;
                float4 color : TEXCOORD4;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = p.positionCS; output.positionWS = p.positionWS;
                output.normalWS = n.normalWS;
                output.tangentWS = float4(n.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = float4(input.uv, input.uv1); output.color = input.color;
                return output;
            }
            float3 NativeView(float3 unityView) { return unityView * float3(1,1,-1); }
            // Native MRT1 stores octahedral UE normal in xy; z is material
            // shadow. Keep this encoding in the debug view so report channels
            // compare the same packed contract instead of ordinary RGB normal.
            float2 NativeOctaNormal(float3 normalUE)
            {
                float3 n = normalize(normalUE);
                float inv = rcp(max(dot(abs(n), 1.0), 1e-20));
                float2 encoded = n.xy * inv;
                if (n.z <= 0.0)
                {
                    float2 signs = step(0.0, encoded) * 2.0 - 1.0;
                    float2 folded = (1.0 - abs(encoded.yx)) * signs;
                    encoded = folded;
                }
                return encoded * 0.5 + 0.5;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                // An absent payload must be visible; never silently render a generic fallback.
                if (_WuwaNativeReady < .5) return half4(1,0,1,1);
                float2 uv = input.uv.xy;
                float2 nativeUV = float2(uv.x, 1.0 - uv.y);
                float4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                float4 typeMask = SAMPLE_TEXTURE2D_LOD(_TypeMask, sampler_TypeMask, uv, 0);
                float3 nWS = normalize(input.normalWS);
                float3 tWS = normalize(input.tangentWS.xyz);
                // Native PS uses cross(N,T)*rawSign. Import negates rawSign for
                // conventional Unity UVs; undo it for native material equations.
                float3 bWS = -cross(nWS, tWS) * input.tangentWS.w;
                float3 n = WuwaUnityToNativeDirection(nWS);
                // MRT1.o1.xy is written from the interpolated vertex normal
                // before Body's packed tangent normal modifies the material
                // shading normal. Keep this source separate for the debug
                // contract; Body's s.normal remains the lighting normal.
                float3 o1Normal = n;
                float3 t = WuwaUnityToNativeDirection(tWS);
                float3 b = WuwaUnityToNativeDirection(bWS);
                float3 vWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 v = WuwaUnityToNativeDirection(vWS);
                float3 l;
                float lightEnable = _WuwaNativeLighting[1].w;
                WuwaRecoveredToonData data = (WuwaRecoveredToonData)0;
                float3 pbrDiagnostic = 0;
                if (_MaterialType < .5)
                {
                    l = WuwaNativeMaterialLight(_WuwaNativeMaterial, _WuwaNativeLighting, 126);
                    float3 normalVS = NativeView(TransformWorldToViewDir(nWS));
                    float3 viewVS = NativeView(TransformWorldToViewDir(vWS));
                    float3 cameraForward = WuwaUnityToNativeDirection(-UNITY_MATRIX_V[2].xyz);
                    float3 headUp = float3(_WuwaNativePrimitive[27].z, _WuwaNativePrimitive[28].y, _WuwaNativePrimitive[29].x);
                    data = WuwaRecoverHairSurface(nativeUV, base, typeMask, n, v,
                        normalVS.xz, viewVS.xz, dot(-cameraForward, headUp), l, lightEnable, _WuwaNativeMaterial);
                }
                else if (_MaterialType < 1.5)
                {
                    l = WuwaNativeMaterialLight(_WuwaNativeMaterial, _WuwaNativeLighting, 103);
                    float packedRegion = SAMPLE_TEXTURE2D_LOD(_RegionMap, sampler_RegionMap, uv, 0).r;
                    uint region = WuwaDecodeBodyRegionID(packedRegion, typeMask.a);
                    data = WuwaRecoverFaceSurface(nativeUV, base, typeMask, (float)region, v, l,
                        lightEnable, _WuwaNativePrimitive, _WuwaNativeMaterial);
                }
                else if (_MaterialType < 2.5)
                {
                    WuwaBodyNativeParameters p = WuwaReadBodyNativeParameters((uint)_BodyVariant);
                    float4 normal = SAMPLE_TEXTURE2D(_PackedNormal, sampler_PackedNormal, uv);
                    float packedRegion = SAMPLE_TEXTURE2D_LOD(_RegionMap, sampler_RegionMap, uv, 0).r;
                    WuwaBodySurface s = WuwaEvaluateBodySurface(p, base, normal, typeMask, packedRegion, n, t, b, 1.0);
                    l = WuwaBodyBaseLightDirection(p, _WuwaNativeLighting[42].xyz, _WuwaNativeLighting[23].xyz);
                    WuwaBodyToon toon = WuwaEvaluateBodyToon(p, s, n, l, v);
                    float3 matcapN = lerp(n, s.normal, p.matcap.x);
                    float3 matcapNormalVS = NativeView(TransformWorldToViewDir(WuwaNativeToUnityDirection(matcapN), false));
                    float3 positionVS = NativeView(TransformWorldToView(input.positionWS));
                    float2 mcUV = WuwaBodyMatcapUV(positionVS, matcapNormalVS);
                    float4 mc = SAMPLE_TEXTURE2D_LOD(_MatCapTex, sampler_MatCapTex,
                        WuwaHairFaceTextureUV(mcUV), WuwaBodyMatcapLod(p, s));
                    float3 mcResponse = WuwaBodyMatcapResponse(p, s, toon, mc);
                    float3 dry = WuwaBodyComposeDryMaterial(p, s, toon, mcResponse,
                        dot(toon.shadingNormal, v), WuwaBodyFresnelRangeMask(p, s));
                    data.rampUV = WuwaBodyRampUV(p, s, toon);
                    float3 ramp = SAMPLE_TEXTURE2D(_RampTex, sampler_RampTex, WuwaHairFaceTextureUV(data.rampUV)).rgb;
                    data.baseColor = WuwaBodyApplyRamp(p, s, dry, ramp, step(.05, lightEnable));
                    data.subsurfaceColor = WuwaBodySubsurfaceColor(p, s, ramp, step(.05, lightEnable));
                    data.materialShadow = WuwaBodyMaterialShadow(p, s, toon, l, v);
                    data.emission = WuwaBodyDryEmission(p, s, toon, mcResponse);
                    pbrDiagnostic = float3(s.metallicNormalized, s.roughnessNormalized, s.region.selected * .25);
                    n = s.normal;
                }
                else
                {
                    l = WuwaNativeEyeMaterialLight(_WuwaNativeMaterial, _WuwaNativeLighting);
                    float2 sdfUV = float2(input.uv.z, 1.0 - input.uv.w);
                    data = WuwaRecoverEyeSurface(nativeUV, sdfUV,
                        float3(dot(t,v), dot(b,v), dot(n,v)), input.color.g, l,
                        _WuwaNativePrimitive, _WuwaNativeMaterial);
                }
                float ao = _WuwaEnableAO > .5 ? SAMPLE_TEXTURE2D(_AOTex, sampler_AOTex, uv).r : 1.0;
                // Shadow atlas, screen-depth rim, SSR and exposure are independent reserved inputs.
                float shadowMask = 1.0;
                if (_WuwaEnableShadow > .5)
                    shadowMask = GetMainLight(TransformWorldToShadowCoord(input.positionWS)).shadowAttenuation;
                // The material helpers return the writer's pre-sqrt color. Native
                // MRT2 stores sqrt(B), then draw197 squares that sampled encoding;
                // Forward can pass B directly instead of decoding it a second time.
                float3 color = WuwaEvaluateNativeToonLighting(data.baseColor, data.subsurfaceColor,
                    data.materialShadow, ao, _AOStrength, shadowMask, float3(0,0,0)) + data.emission;
                if (_RecoveredDebug > 6.5) discard;
                if (_RecoveredDebug == 1) color = data.baseColor;
                if (_RecoveredDebug == 2) color = sqrt(saturate(data.subsurfaceColor));
                if (_RecoveredDebug == 3) color = data.materialShadow.xxx;
                if (_RecoveredDebug == 4)
                    color = float3(NativeOctaNormal(o1Normal), data.materialShadow);
                if (_RecoveredDebug == 5) color = pbrDiagnostic;
                if (_RecoveredDebug == 6)
                    // Captured dry path writes o6.rgb=(ToonRimWidth,240/255,0);
                    // the eye variant has no o6 metadata in this branch.
                    color = _MaterialType > 2.5 ? 0.0 : float3(.05, .941176474, 0.0);
                return half4(max(color, 0), 1);
            }
            ENDHLSL
        }
    }
}
