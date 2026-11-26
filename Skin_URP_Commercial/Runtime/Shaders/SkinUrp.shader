Shader "Ho/Skin/URP/Commercial"
{
    Properties
    {
        [Main(Surface, _, off, off)] _GUI_Surface ("表面 / Surface", Float) = 1
        [Sub(Surface)] [MainTexture] _BaseMap ("基础贴图", 2D) = "white" {}
        [Sub(Surface)] [MainColor] _BaseColor ("基础颜色", Color) = (1, 1, 1, 1)
        [Tex(Surface, _NormalScale)] [NoScaleOffset] _NormalMap ("法线贴图", 2D) = "bump" {}
        [Hidden] [Sub(Surface)] _NormalScale ("法线强度", Range(0.0, 2.0)) = 1.0
        [SubToggle(Surface, _)] _AlphaClip ("启用 Alpha 裁剪", Float) = 0.0
        [Sub(Surface)] _Cutoff ("Alpha 裁剪阈值", Range(0.0, 1.0)) = 0.5

        [Main(AO, _, off, off)] _GUI_AO ("AO", Float) = 1
        [Sub(AO)] [NoScaleOffset] _OcclusionMap ("Baked AO (R)", 2D) = "white" {}
        [Sub(AO)] _OcclusionStrength ("Baked AO Strength", Range(0,1)) = 1

        [Main(Shadow, _, off, off)] _GUI_Shadow ("阴影响应 / Shadow Response", Float) = 1
        [SubEnum(Shadow, Native,0,ThreeBand,1)] _ShadowMode ("Shadow Mode", Float) = 0
        [ShowIf(_ShadowMode, Less, 0.5)] [ShadowRamp(Shadow, R, Endpoints, SkinCurve)] [NoScaleOffset] _ShadowCurveLUT ("阴影曲线 LUT", 2D) = "white" {}
        [ShowIf(_ShadowMode, Less, 0.5)] [SkinPalette(Shadow)] [NoScaleOffset] _SkinResponseLUT ("皮肤响应 LUT", 2D) = "white" {}
        [Hidden] [SubToggle(Shadow, _)] _ShadowPaletteCustom ("Custom Palette", Float) = 0
        [ShowIf(_ShadowMode, Less, 0.5)] [Sub(Shadow)] _SkinResponseWeight ("冷暖配色", Range(0, 1)) = 0.75
        [ShowIf(_ShadowMode, Less, 0.5)] [Sub(Shadow)] _AOToShadowStrength ("AO 推动阴影", Range(0, 1)) = 1
        [Sub(Shadow)] _ReceiveShadows ("接收阴影", Range(0, 1)) = 1
        [Sub(Shadow)] _DiffuseNormalStrength ("漫反射法线强度", Range(0, 1)) = 0.65
        [ShowIf(_ShadowMode, Less, 0.5)] [Sub(Shadow)] _SSAOToShadowStrength ("SSAO 推动阴影", Range(0, 1)) = 0
        [ShowIf(_ShadowMode, Less, 0.5)] [Button(Shadow)] _GUI_EditCurve ("Edit Shadow Curve@C#:HoShader.SkinURP.Editor.SkinUrpShaderGUI.EditCurve()", Float) = 0

        [ShowIf(_ShadowMode, Greater, 0.5)] [SubToggle(Shadow, _)] _UseShadow ("Shadow Response", Int) = 0
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowStrength ("Shadow Strength", Range(0, 1)) = 1
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowAOInfluence ("AO Shadow Influence", Range(0, 1)) = 1
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] [NoScaleOffset] _ShadowStrengthMask ("Shadow Strength Mask (R)", 2D) = "white" {}
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] [NoScaleOffset] _ShadowReceiveMask ("Shadow Receive Mask (R)", 2D) = "white" {}
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowColor ("1 Color", Color) = (0.82,0.76,0.85,1.0)
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] [NoScaleOffset] _ShadowColorTex ("1 Color Map", 2D) = "black" {}
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowBorder ("1 Border", Range(0, 1)) = 0.5
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowBlur ("1 Blur", Range(0, 1)) = 0.1
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowNormalStrength ("1 Normal Influence", Range(0, 1)) = 1.0
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowReceive ("1 Shadow Reception", Range(0, 1)) = 0
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _Shadow2ndColor ("2 Color", Color) = (0.68,0.66,0.79,1)
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] [NoScaleOffset] _Shadow2ndColorTex ("2 Color Map", 2D) = "black" {}
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _Shadow2ndBorder ("2 Border", Range(0, 1)) = 0.15
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _Shadow2ndBlur ("2 Blur", Range(0, 1)) = 0.1
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _Shadow2ndNormalStrength ("2 Normal Influence", Range(0, 1)) = 1.0
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _Shadow2ndReceive ("2 Shadow Reception", Range(0, 1)) = 0
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _Shadow3rdColor ("3 Color", Color) = (0,0,0,0)
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] [NoScaleOffset] _Shadow3rdColorTex ("3 Color Map", 2D) = "black" {}
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _Shadow3rdBorder ("3 Border", Range(0, 1)) = 0.25
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _Shadow3rdBlur ("3 Blur", Range(0, 1)) = 0.1
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _Shadow3rdNormalStrength ("3 Normal Influence", Range(0, 1)) = 1.0
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _Shadow3rdReceive ("3 Shadow Reception", Range(0, 1)) = 0
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowBorderColor ("Border Color", Color) = (1,0.1,0,1)
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowBorderRange ("Border Range", Range(0, 1)) = 0.08
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowMainStrength ("Shadow Albedo Multiply", Range(0, 1)) = 0
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _ShadowEnvStrength ("Environment Influence on Shadow", Range(0, 1)) = 0
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(Shadow)] _BackfaceForceShadow ("Force Backface Shadow", Range(0,1)) = 0

        [Tooltip(Direct highlights only dielectric F0 and environment reflection are independent)] [Main(Specular, _, off, on)] _UseSpecular ("高光 / Specular", Float) = 1
        [Tex(Specular, _Smoothness)] [NoScaleOffset] _SmoothnessMap ("皮肤光滑度贴图", 2D) = "white" {}
        [Hidden] [Sub(Specular)] _Smoothness ("皮肤光滑度", Range(0.0, 1.0)) = 0.5
        [Tex(Specular, _OilWeight)] [NoScaleOffset] _OilMap ("油脂遮罩", 2D) = "white" {}
        [Hidden] [Sub(Specular)] _OilWeight ("油脂量", Range(0, 1)) = 0.2
        [Sub(Specular)] _OilSharpness ("油脂锐度", Range(0, 1)) = 0.45
        [Sub(Specular)] _SpecularStrength ("高光强度", Range(0, 2)) = 1
        [Sub(Specular)] _SpecularAA ("高光抗锯齿", Range(0, 1)) = 0.5

        [Main(Rim, _, off, on)] _EnableRim ("边缘光 / Rim", Float) = 0.0
        [Sub(Rim)] [HDR] _RimColor ("边缘光颜色", Color) = (1.0, 0.85, 0.8, 1.0)
        [Sub(Rim)] _RimPower ("边缘光聚集", Range(0.5, 16.0)) = 4.0
        [Hidden] [Sub(Rim)] _RimIntensity ("边缘光强度", Range(0.0, 8.0)) = 1.0
        [Tex(Rim, _RimIntensity)] [NoScaleOffset] _RimMask ("边缘光遮罩", 2D) = "white" {}
        [Sub(Rim)] _RimBorder ("边缘光范围", Range(0, 1)) = 0.5
        [Sub(Rim)] _RimBlur ("边缘光柔化", Range(0, 1)) = 0.35
        [Sub(Rim)] _RimNormalStrength ("边缘光法线", Range(0, 1)) = 1
        [Sub(Rim)] _RimLighting ("边缘光受光", Range(0, 1)) = 1
        [Sub(Rim)] _RimDirectionStrength ("光向影响", Range(0, 1)) = 0.8
        [Sub(Rim)] _RimDirectionRange ("受光侧范围", Range(-0.99, 1)) = 0
        [Sub(Rim)] _RimShadowInfluence ("边缘光阴影", Range(0, 1)) = 1
        [Sub(Rim)] _RimAlbedoMix ("边缘光肤色混合", Range(0, 1)) = 0.2
        [Sub(Rim)] [HDR] _RimBackColor ("背光颜色", Color) = (1, 0.3, 0.15, 1)
        [Sub(Rim)] _RimBackIntensity ("背光强度", Range(0, 2)) = 0
        [Sub(Rim)] _RimBackBorder ("背光范围", Range(0, 1)) = 0.4
        [Sub(Rim)] _RimBackBlur ("背光柔化", Range(0, 1)) = 0.5
        [Sub(Rim)] _RimBackRange ("背光方向范围", Range(-0.99, 1)) = 0
        [Sub(Rim)] _RimThicknessInfluence ("薄度影响", Range(0, 1)) = 0

        [Main(EdgeShade, _, off, on)] _EnableRimShade ("暗边 / Rim Shade", Float) = 0
        [Sub(EdgeShade)] _RimShadeColor ("暗边颜色", Color) = (0.5, 0.4, 0.45, 1)
        [Tex(EdgeShade, _RimShadeIntensity)] [NoScaleOffset] _RimShadeMask ("暗边遮罩", 2D) = "white" {}
        [Hidden] [Sub(EdgeShade)] _RimShadeIntensity ("暗边强度", Range(0, 1)) = 1
        [Sub(EdgeShade)] _RimShadePower ("暗边聚集", Range(0.01, 16)) = 1
        [Sub(EdgeShade)] _RimShadeBorder ("暗边范围", Range(0, 1)) = 0.5
        [Sub(EdgeShade)] _RimShadeBlur ("暗边柔化", Range(0, 1)) = 0.65
        [Sub(EdgeShade)] _RimShadeNormalStrength ("暗边法线", Range(0, 1)) = 1
        [Sub(EdgeShade)] _RimShadeThicknessInfluence ("暗边薄度影响", Range(0, 1)) = 0

        [Main(Rendering, _, off, off)] _GUI_Rendering ("Rendering", Float) = 1
        [SubEnum(Rendering, HoShader.SkinURP.SkinDebugView)] _SkinDebugMode ("分项调试", Float) = 0

        [HideInInspector] _ShadowCurveLutSize ("Curve Lookup Size", Vector) = (0.0039215686, 1, 255, 1)
        [HideInInspector] _SkinResponseLutSize ("Response Lookup Size", Vector) = (0.00390625, 0.015625, 256, 64)
        [HideInInspector] _HasShadowCurveLUT ("Has Curve LUT", Float) = 0
        [HideInInspector] _HasSkinResponseLUT ("Has Skin LUT", Float) = 0
        [HideInInspector] _SkinResponseManualSRGB ("Decode Palette sRGB", Float) = 1
    }
    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
            "Queue" = "Geometry"
        }
        LOD 300

        // ------------------------------------------------------------------
        // 前向光照
        // ------------------------------------------------------------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex SkinPassVertex
            #pragma fragment SkinPassFragment

            // 材质关键字
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _SKIN_RIM
            #pragma shader_feature_local_fragment _SKIN_RIMSHADE

            // URP 关键字
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            // Unity 关键字
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            // GPU Instancing
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "skin_urp_core.hlsl"
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // 阴影投射
        // ------------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex SkinShadowVertex
            #pragma fragment SkinShadowFragment

            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "skin_urp_input.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            // 由 UnityEngine.Rendering.Universal.ShadowUtils 设置：
            // 平行光用 _LightDirection 施加法线偏移，点/聚光需要逐顶点的实际光方向。
            float3 _LightDirection;
            float3 _LightPosition;

            struct SkinShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct SkinShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            SkinShadowVaryings SkinShadowVertex(SkinShadowAttributes input)
            {
                SkinShadowVaryings output = (SkinShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif

                float4 positionCS = TransformWorldToHClip(
                    ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 SkinShadowFragment(SkinShadowVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                ApplyAlphaClip(SampleAlbedoAlpha(input.uv).a);

            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(input.positionCS);
            #endif

                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // 深度
        // ------------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ZTest LEqual
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex SkinDepthVertex
            #pragma fragment SkinDepthFragment

            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "skin_urp_input.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct SkinDepthAttributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct SkinDepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            SkinDepthVaryings SkinDepthVertex(SkinDepthAttributes input)
            {
                SkinDepthVaryings output = (SkinDepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 SkinDepthFragment(SkinDepthVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                ApplyAlphaClip(SampleAlbedoAlpha(input.uv).a);

            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(input.positionCS);
            #endif

                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // 深度 + 法线（SSAO / 深度法线预渲染）
        // ------------------------------------------------------------------
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex SkinDepthNormalsVertex
            #pragma fragment SkinDepthNormalsFragment

            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "skin_urp_input.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct SkinDepthNormalsAttributes
            {
                float4 positionOS : POSITION;
                float4 tangentOS  : TANGENT;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct SkinDepthNormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4 tangentWS   : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            SkinDepthNormalsVaryings SkinDepthNormalsVertex(SkinDepthNormalsAttributes input)
            {
                SkinDepthNormalsVaryings output = (SkinDepthNormalsVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);

                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.normalWS = NormalizeNormalPerVertex(normalInputs.normalWS);
                output.tangentWS = half4(normalInputs.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                return output;
            }

            // Write the same base normal map as Forward; no micro-detail normals yet.
            half4 SkinDepthNormalsFragment(SkinDepthNormalsVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                ApplyAlphaClip(SampleAlbedoAlpha(input.uv).a);

            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(input.positionCS);
            #endif

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv), _NormalScale);
                half3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS,
                    half3x3(input.tangentWS.xyz, bitangent, input.normalWS)));
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                return half4(PackFloat2To888(remappedOctNormalWS), 0.0);
            #else
                return half4(normalWS, 0.0);
            #endif
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // 光照贴图烘焙
        // ------------------------------------------------------------------
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ZWrite On
            ZTest LEqual
            Cull Back
            ColorMask RG
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SkinMotionVertex
            #pragma fragment SkinMotionFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "skin_urp_motion.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }

            Cull Off

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex UniversalVertexMeta
            #pragma fragment SkinMetaFragment

            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature EDITOR_VISUALIZATION

            #include "skin_urp_input.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"

            half4 SkinMetaFragment(Varyings input) : SV_Target
            {
                half4 albedoAlpha = SampleAlbedoAlpha(input.uv);
                ApplyAlphaClip(albedoAlpha.a);

                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = albedoAlpha.rgb;
                metaInput.Emission = half3(0.0h, 0.0h, 0.0h);
                return UniversalFragmentMeta(input, metaInput);
            }
            ENDHLSL
        }
    }

    CustomEditor "HoShader.SkinURP.Editor.SkinUrpShaderGUI"

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
