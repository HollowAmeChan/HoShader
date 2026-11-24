Shader "HoShader/Research/Fabric Lab"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Color", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Tint", Color) = (0.38, 0.22, 0.14, 1)
        _NormalMap ("Tangent Normal (Linear RG)", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1
        [Toggle] _UsePropertiesMap ("Use Properties Map", Float) = 0
        _PropertiesMap ("Linear Properties (R Rough, G Aniso, B AO, A Silk)", 2D) = "white" {}

        [Header(Procedural Weave)]
        _WeaveScale ("Threads Per UV", Range(1, 256)) = 80
        _WeaveStrength ("Weave Normal Strength", Range(0, 2)) = 0.65
        _WeaveCrossing ("Weave Crossing Relief", Range(0, 1)) = 0.35

        [Header(Cloth Base Lobe)]
        _Roughness ("Base Roughness", Range(0.04, 1)) = 0.62
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Reflectivity ("Dielectric Reflectivity", Range(0, 1)) = 0.5

        [Header(Dry Silk Anisotropic Lobe)]
        [Toggle] _EnableSilk ("Enable Dry Silk Lobe", Float) = 1
        [Enum(Generic GGX,0,Source Dry Silk Study,1)] _SilkModel ("Silk Model", Float) = 0
        _SilkViewOpacity ("Source Study View Opacity", Range(0, 1)) = 1
        _SilkSpecularFalloff ("Source Study Specular Falloff", Range(0, 4)) = 1
        _SilkSpecularValue ("Source Study Half Vector Shift", Range(0, 4)) = 1.7
        _SilkColor ("Silk Specular Tint", Color) = (1, 0.88, 0.72, 1)
        _SilkViewTint ("Silk Grazing Tint", Color) = (0.68, 0.82, 1, 1)
        _SilkTintStrength ("Silk View Tint Strength", Range(0, 1)) = 0.2
        _SilkFresnelPower ("Silk View Tint Power", Range(0.5, 8)) = 2.5
        _SilkIntensity ("Silk Lobe Intensity", Range(0, 8)) = 0.8
        _Anisotropy ("Anisotropy", Range(-0.85, 0.85)) = 0.55
        _AnisotropyRotation ("Fiber Axis Rotation (Degrees)", Range(-180, 180)) = 0
        [Toggle] _UseDirectionMap ("Use Fiber Axis Map", Float) = 0
        _DirectionMap ("Linear Axis RG (cos 2a, sin 2a)", 2D) = "gray" {}

        [Header(Clear Coat)]
        [Toggle] _EnableClearCoat ("Enable Clear Coat", Float) = 0
        [Toggle] _UseCoatMask ("Use Red Channel Mask", Float) = 1
        _CoatMask ("Clear Coat Mask (Linear)", 2D) = "white" {}
        _CoatStrength ("Coat Coverage", Range(0, 1)) = 1
        _CoatRoughness ("Coat Roughness", Range(0.04, 1)) = 0.18
        _CoatF0 ("Coat F0", Range(0.02, 0.16)) = 0.04
        _CoatNormalInfluence ("Coat Micro Normal Influence", Range(0, 1)) = 1

        [Header(Research Views)]
        [Enum(Lit,0,Weave Normal,1,Anisotropy Direction,2,Coat Mask,3,Weave Height,4,Properties RGB,5,Properties Alpha,6)] _DebugView ("Debug View", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "FabricResearchForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FabricVertex
            #pragma fragment FabricFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            TEXTURE2D(_PropertiesMap);
            SAMPLER(sampler_PropertiesMap);
            TEXTURE2D(_CoatMask);
            SAMPLER(sampler_CoatMask);
            TEXTURE2D(_DirectionMap);
            SAMPLER(sampler_DirectionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _NormalMap_ST;
                float4 _PropertiesMap_ST;
                float4 _CoatMask_ST;
                float4 _DirectionMap_ST;
                float4 _BaseColor;
                float4 _SilkColor;
                float4 _SilkViewTint;
                float _NormalStrength;
                float _UsePropertiesMap;
                float _WeaveScale;
                float _WeaveStrength;
                float _WeaveCrossing;
                float _Roughness;
                float _Metallic;
                float _Reflectivity;
                float _EnableSilk;
                float _SilkModel;
                float _SilkViewOpacity;
                float _SilkSpecularFalloff;
                float _SilkSpecularValue;
                float _SilkIntensity;
                float _SilkTintStrength;
                float _SilkFresnelPower;
                float _Anisotropy;
                float _AnisotropyRotation;
                float _UseDirectionMap;
                float _EnableClearCoat;
                float _UseCoatMask;
                float _CoatStrength;
                float _CoatRoughness;
                float _CoatF0;
                float _CoatNormalInfluence;
                float _DebugView;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                float2 propertiesUV : TEXCOORD5;
                float2 normalUV : TEXCOORD6;
                float2 coatUV : TEXCOORD7;
                float4 screenShadowCoord : TEXCOORD8;
                float2 directionUV : TEXCOORD9;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings FabricVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 tangentWS = TransformObjectToWorldDir(input.tangentOS.xyz);
                output.tangentWS = float4(tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.propertiesUV = TRANSFORM_TEX(input.uv, _PropertiesMap);
                output.normalUV = TRANSFORM_TEX(input.uv, _NormalMap);
                output.coatUV = TRANSFORM_TEX(input.uv, _CoatMask);
                output.directionUV = TRANSFORM_TEX(input.uv, _DirectionMap);
                output.screenShadowCoord = ComputeScreenPos(positionInputs.positionCS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float3 FabricSafeNormalize(float3 value, float3 fallback)
            {
                float lengthSquared = dot(value, value);
                return lengthSquared > 1e-10 ? value * rsqrt(lengthSquared) : fallback;
            }

            void FabricBuildFrame(float3 normalWS, float4 tangentWS, out float3 tangent, out float3 bitangent)
            {
                float3 n = FabricSafeNormalize(normalWS, float3(0, 1, 0));
                float3 rawTangent = tangentWS.xyz - n * dot(tangentWS.xyz, n);
                if (dot(rawTangent, rawTangent) < 1e-8)
                {
                    float3 axis = abs(n.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
                    rawTangent = cross(axis, n);
                }

                tangent = FabricSafeNormalize(rawTangent, float3(1, 0, 0));
                bitangent = FabricSafeNormalize(cross(n, tangent) * (tangentWS.w < 0 ? -1.0 : 1.0),
                    float3(0, 0, 1));
            }

            float3 FabricApplyTangentNormal(float3 normalWS, float3 tangent, float3 bitangent, float2 uv)
            {
                float4 encoded = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv);
                float2 xy = (encoded.rg * 2.0 - 1.0) * _NormalStrength;
                float z = sqrt(saturate(1.0 - dot(xy, xy)));
                float3 tangentNormal = FabricSafeNormalize(float3(xy, z), float3(0, 0, 1));
                return FabricSafeNormalize(tangent * tangentNormal.x + bitangent * tangentNormal.y
                    + normalWS * tangentNormal.z, normalWS);
            }

            float FabricRotateFiberFrame(float2 uv, inout float3 tangent, inout float3 bitangent)
            {
                float angle = radians(_AnisotropyRotation);
                float coherence = 1.0;
                if (_UseDirectionMap > 0.5)
                {
                    // Anisotropy has an unoriented axis: a and a+PI are equal.
                    // Averaging doubled angles avoids antipodal vector flips.
                    float2 axial = SAMPLE_TEXTURE2D(_DirectionMap, sampler_DirectionMap, uv).rg * 2.0 - 1.0;
                    float magnitude = length(axial);
                    coherence = magnitude > 0.01 ? saturate(magnitude) : 0.0;
                    angle += coherence > 0.0 ? 0.5 * atan2(axial.y, axial.x) : 0.0;
                }
                float sine, cosine;
                sincos(angle, sine, cosine);
                float3 oldTangent = tangent;
                tangent = oldTangent * cosine + bitangent * sine;
                bitangent = bitangent * cosine - oldTangent * sine;
                // Conflicting axes average toward zero in mips: fade anisotropy
                // rather than inventing a dominant direction at a coarse level.
                return coherence;
            }

            float3 FabricApplyProceduralWeave(float3 normalWS, float3 tangent, float3 bitangent, float2 uv,
                out float weaveHeight, out float2 weaveGradient)
            {
                float2 weaveUV = uv * max(_WeaveScale, 1.0);
                float2 phase = weaveUV * (2.0 * PI);
                // Analytic sine relief has no mip chain. Fade its amplitude as its
                // conservative pixel footprint approaches the 0.5-cycle Nyquist limit.
                float2 cyclesPerPixel = fwidth(weaveUV);
                float footprint = max(cyclesPerPixel.x, cyclesPerPixel.y);
                float weaveFilterWeight = 1.0 - smoothstep(0.25, 0.5, footprint);
                float sx = sin(phase.x);
                float sy = sin(phase.y);
                float cx = cos(phase.x);
                float cy = cos(phase.y);

                // A periodic crossed relief, deliberately kept simple for channel-isolation studies.
                float crossing = saturate(_WeaveCrossing) * 0.35;
                weaveHeight = (0.5 * (cx + cy) + crossing * cx * cy) * weaveFilterWeight;
                weaveGradient = _WeaveStrength * weaveFilterWeight * float2(
                    -sx * (0.5 + crossing * cy),
                    -sy * (0.5 + crossing * cx));

                return FabricSafeNormalize(normalWS - tangent * weaveGradient.x - bitangent * weaveGradient.y,
                    normalWS);
            }

            float FabricAnisotropicDistribution(float3 h, float3 n, float3 t, float3 b,
                float alphaT, float alphaB)
            {
                float nh = max(dot(n, h), 0.0);
                float th = dot(t, h) / alphaT;
                float bh = dot(b, h) / alphaB;
                float denominator = th * th + bh * bh + nh * nh;
                return rcp(max(PI * alphaT * alphaB * denominator * denominator, 1e-6));
            }

            float FabricSmithLambda(float3 direction, float3 n, float3 t, float3 b,
                float alphaT, float alphaB)
            {
                float nd = max(dot(n, direction), 1e-4);
                float td = dot(t, direction);
                float bd = dot(b, direction);
                float slopeSquared = (alphaT * alphaT * td * td + alphaB * alphaB * bd * bd) / (nd * nd);
                return 0.5 * (sqrt(1.0 + slopeSquared) - 1.0);
            }

            float3 FabricFresnelSchlick(float3 f0, float cosine)
            {
                float f = pow(1.0 - saturate(cosine), 5.0);
                return f0 + (1.0 - f0) * f;
            }

            float3 FabricAnisotropicSpecular(float3 n, float3 t, float3 b, float3 v, float3 l,
                float roughness, float anisotropy, float3 f0)
            {
                float nv = max(dot(n, v), 1e-4);
                float nl = max(dot(n, l), 0.0);
                if (nl <= 0.0)
                    return 0.0;

                float3 h = FabricSafeNormalize(v + l, n);
                float alpha = max(roughness * roughness, 0.02);
                float aspect = sqrt(max(1.0 - 0.9 * abs(anisotropy), 0.1));
                float alphaT = alpha / aspect;
                float alphaB = alpha * aspect;
                if (anisotropy < 0.0)
                {
                    float swap = alphaT;
                    alphaT = alphaB;
                    alphaB = swap;
                }

                float distribution = FabricAnisotropicDistribution(h, n, t, b, alphaT, alphaB);
                float visibility = rcp(1.0 + FabricSmithLambda(v, n, t, b, alphaT, alphaB)
                    + FabricSmithLambda(l, n, t, b, alphaT, alphaB));
                float3 fresnel = FabricFresnelSchlick(f0, dot(v, h));
                float denominator = max(4.0 * nv * nl, 1e-4);
                float3 value = fresnel * (distribution * visibility / denominator) * nl;
                return min(value, 20.0);
            }

            // Controlled study of the source dry-silk anisotropic NDF structure.
            // This is not a whole original PS reconstruction: lighting constants, weather,
            // source opacity derivation, ramps and its camera-modified clothHalf are absent.
            // The caller deliberately uses normalize(L + V) as a standard-lighting approximation.
            float FabricSourceDrySilkStudyLobe(float3 n, float3 t, float tangentSign,
                float3 v, float3 clothHalf, float roughness, float anisotropy)
            {
                float alpha = max(roughness * roughness, 0.0078125);
                float falloff = 1.0 - saturate(saturate(_SilkViewOpacity)
                    * clamp(_SilkSpecularFalloff, 0.0, 4.0));
                float safeAnisotropy = clamp(anisotropy, -0.85, 0.85);
                float2 axes = alpha * float2(1.0 + safeAnisotropy * falloff,
                    1.0 - safeAnisotropy * falloff);
                float3 shiftedHalf = clothHalf + v * clamp(_SilkSpecularValue, 0.0, 4.0);
                float3 h = FabricSafeNormalize(shiftedHalf, n);
                float product = axes.x * axes.y;
                float3 b = cross(n, t) * tangentSign;
                float3 projected = float3(axes.x * dot(t, h), axes.y * dot(b, h),
                    product * dot(n, h));
                float squared = dot(projected, projected);
                float numerator = product * product * product;
                float denominator = squared * squared;

                // Keep the source equal-numerator/denominator branch. The tiny floor only
                // protects invalid/degenerate caller data; bounded axes avoid it for unit frames.
                return denominator != numerator
                    ? clamp(numerator / max(denominator, 1e-30), 0.0, 20.0)
                    : 1.0;
            }

            float FabricIsotropicDistribution(float nh, float roughness)
            {
                float alpha = max(roughness * roughness, 0.02);
                float alphaSquared = alpha * alpha;
                float denominator = nh * nh * (alphaSquared - 1.0) + 1.0;
                return alphaSquared / max(PI * denominator * denominator, 1e-6);
            }

            half4 FabricFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                float4 propertiesSample = SAMPLE_TEXTURE2D(_PropertiesMap, sampler_PropertiesMap, input.propertiesUV);
                float3 geometricNormal = FabricSafeNormalize(input.normalWS, float3(0, 1, 0));
                float3 tangent;
                float3 bitangent;
                FabricBuildFrame(geometricNormal, input.tangentWS, tangent, bitangent);

                float3 mappedNormal = FabricApplyTangentNormal(geometricNormal, tangent, bitangent, input.normalUV);
                float weaveHeight;
                float2 weaveGradient;
                float3 normalWS = FabricApplyProceduralWeave(mappedNormal, tangent, bitangent, input.uv,
                    weaveHeight, weaveGradient);
                float3 mappedTangent;
                float3 mappedBitangent;
                FabricBuildFrame(normalWS, float4(tangent, input.tangentWS.w),
                    mappedTangent, mappedBitangent);
                float directionCoherence = FabricRotateFiberFrame(input.directionUV, mappedTangent, mappedBitangent);

                float coatMask = _UseCoatMask > 0.5
                    ? SAMPLE_TEXTURE2D(_CoatMask, sampler_CoatMask, input.coatUV).r
                    : 1.0;
                coatMask = saturate(coatMask * _CoatStrength);
                float3 viewDirection = FabricSafeNormalize(GetWorldSpaceViewDir(input.positionWS), normalWS);

                if (_DebugView > 0.5 && _DebugView < 1.5)
                    return half4(normalWS * 0.5 + 0.5, 1);
                if (_DebugView > 1.5 && _DebugView < 2.5)
                    return half4(mappedTangent * 0.5 + 0.5, 1);
                if (_DebugView > 2.5 && _DebugView < 3.5)
                    return half4(coatMask.xxx, 1);
                if (_DebugView > 3.5 && _DebugView < 4.5)
                    return half4(saturate(0.5 + weaveHeight * 0.35).xxx, 1);
                if (_DebugView > 4.5 && _DebugView < 5.5)
                    return half4(saturate(propertiesSample.rgb), 1);
                if (_DebugView > 5.5)
                    return half4(saturate(propertiesSample.aaa), 1);

                float3 lightDirection = float3(0, 1, 0);
                float3 lightColor = 0.0;
                float shadowAttenuation = 1.0;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    // Screen-space shadows require projected screen coordinates, not atlas UVs.
                    Light mainLight = GetMainLight(input.screenShadowCoord);
                #elif defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    Light mainLight = GetMainLight(shadowCoord);
                #else
                    Light mainLight = GetMainLight();
                #endif
                lightDirection = FabricSafeNormalize(mainLight.direction, float3(0, 1, 0));
                lightColor = mainLight.color * mainLight.distanceAttenuation;
                shadowAttenuation = mainLight.shadowAttenuation;

                float3 baseColor = max(baseSample.rgb, 0.0);
                float viewSheen = pow(1.0 - saturate(dot(normalWS, viewDirection)),
                    max(_SilkFresnelPower, 0.5)) * saturate(baseSample.a) * _SilkTintStrength;
                baseColor = lerp(baseColor, _SilkViewTint.rgb, saturate(viewSheen * _EnableSilk));
                float metallic = saturate(_Metallic);
                float useProperties = step(0.5, _UsePropertiesMap);
                float roughnessMapWeight = lerp(1.0, saturate(propertiesSample.r), useProperties);
                float anisotropyMapWeight = lerp(1.0, saturate(propertiesSample.g), useProperties);
                float ambientOcclusion = lerp(1.0, saturate(propertiesSample.b), useProperties);
                float silkSheenWeight = lerp(1.0, saturate(propertiesSample.a), useProperties);
                float roughness = clamp(_Roughness, 0.04, 1.0) * roughnessMapWeight;
                roughness = clamp(roughness, 0.04, 1.0);
                float anisotropy = clamp(_Anisotropy, -0.85, 0.85) * anisotropyMapWeight;
                anisotropy = clamp(anisotropy, -0.85, 0.85) * directionCoherence;
                float silkIntensity = clamp(_SilkIntensity, 0.0, 8.0) * silkSheenWeight;
                float nl = saturate(dot(normalWS, lightDirection));
                float nv = saturate(dot(normalWS, viewDirection));
                float3 halfDirection = FabricSafeNormalize(viewDirection + lightDirection, normalWS);
                float3 f0 = lerp(0.04 * saturate(_Reflectivity), baseColor, metallic);
                float3 baseFresnel = FabricFresnelSchlick(f0, dot(viewDirection, halfDirection));
                float baseDistribution = FabricIsotropicDistribution(saturate(dot(normalWS, halfDirection)), roughness);
                float baseK = (roughness + 1.0) * (roughness + 1.0) * 0.125;
                float baseGeometryV = nv / max(nv * (1.0 - baseK) + baseK, 1e-4);
                float baseGeometryL = nl / max(nl * (1.0 - baseK) + baseK, 1e-4);
                float baseVisibility = baseGeometryV * baseGeometryL / max(4.0 * nv * nl, 1e-4);
                float3 baseSpecular = min(baseFresnel * baseDistribution * baseVisibility * nl, 20.0);
                float3 diffuse = baseColor * (1.0 - metallic) * (1.0 / PI) * nl;

                float3 silkSpecular = 0.0;
                if (_EnableSilk > 0.5)
                {
                    // The shared frame is orthonormalized against the final mapped + woven normal.
                    if (_SilkModel > 0.5)
                    {
                        // Approximate clothHalf: standard normalize(L + V), not the original
                        // CP/shadow/camera-derived clothHalf. No source lighting inputs are implied.
                        float sourceStudyLobe = FabricSourceDrySilkStudyLobe(normalWS, mappedTangent,
                            input.tangentWS.w < 0.0 ? -1.0 : 1.0, viewDirection, halfDirection,
                            roughness, anisotropy);
                        silkSpecular = sourceStudyLobe * (0.04 * saturate(_Reflectivity))
                            * _SilkColor.rgb * silkIntensity;
                    }
                    else
                    {
                        silkSpecular = FabricAnisotropicSpecular(normalWS, mappedTangent, mappedBitangent,
                            viewDirection, lightDirection, roughness, anisotropy, 0.04 * saturate(_Reflectivity))
                            * _SilkColor.rgb * silkIntensity;
                    }
                }

                float3 coatSpecular = 0.0;
                float3 coatNormal = FabricSafeNormalize(lerp(geometricNormal, normalWS,
                    saturate(_CoatNormalInfluence)), geometricNormal);
                if (_EnableClearCoat > 0.5 && coatMask > 0.0)
                {
                    float3 coatTangent, coatBitangent;
                    FabricBuildFrame(coatNormal, float4(tangent, input.tangentWS.w), coatTangent, coatBitangent);
                    float coatRoughness = clamp(_CoatRoughness, 0.04, 1.0);
                    float coatNdotV = max(dot(coatNormal, viewDirection), 1e-4);
                    float coatNdotL = max(dot(coatNormal, lightDirection), 0.0);
                    float coatNdotH = saturate(dot(coatNormal, halfDirection));
                    float coatD = FabricIsotropicDistribution(coatNdotH, coatRoughness);
                    float coatG = rcp(1.0 + FabricSmithLambda(viewDirection, coatNormal, coatTangent, coatBitangent,
                        max(coatRoughness * coatRoughness, 0.02), max(coatRoughness * coatRoughness, 0.02))
                        + FabricSmithLambda(lightDirection, coatNormal, coatTangent, coatBitangent,
                        max(coatRoughness * coatRoughness, 0.02), max(coatRoughness * coatRoughness, 0.02)));
                    float3 coatF = FabricFresnelSchlick(_CoatF0.xxx, dot(viewDirection, halfDirection));
                    coatSpecular = coatF * (coatD * coatG / max(4.0 * coatNdotV * coatNdotL, 1e-4))
                        * coatNdotL * coatMask;
                }

                float directVisibility = shadowAttenuation;
                float3 direct = (diffuse + baseSpecular * (1.0 - coatMask * _EnableClearCoat * 0.04)
                    + silkSpecular * (1.0 - coatMask * _EnableClearCoat * 0.04) + coatSpecular)
                    * lightColor * directVisibility;
                float3 ambient = SampleSH(normalWS) * baseColor * (1.0 - metallic) * ambientOcclusion;
                float3 color = direct + ambient;

                return half4(MixFog(color, input.fogFactor), baseSample.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
