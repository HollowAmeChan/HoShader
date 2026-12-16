Shader "Ho/Fur/URP/Fuzz"
{
    Properties
    {
        [Main(Surface, _, off, off)] _GUI_Surface ("表面 / Surface", Float) = 1
        [Sub(Surface)] [MainTexture] _BaseMap ("颜色贴图", 2D) = "white" {}
        [Sub(Surface)] [MainColor] _BaseColor ("颜色", Color) = (0.72, 0.60, 0.45, 1)
        [Tex(Surface, _NormalScale)] [NoScaleOffset] [Normal] _NormalMap ("基底法线", 2D) = "bump" {}
        [Hidden] [Sub(Surface)] _NormalScale ("法线强度", Float) = 1
        [Sub(Surface)] _TipColor ("毛尖颜色", Color) = (1, 1, 1, 1)
        [Sub(Surface)] _TipColorStrength ("根尖变化", Range(0, 1)) = 0.35

        [Main(Shape, _, off, on)] _EnableFuzz ("绒毛形态 / Fuzz Shape", Float) = 1
        [Tex(Shape, _FurDensity)] [NoScaleOffset] _DensityMap ("疏密贴图", 2D) = "white" {}
        [Hidden] [Sub(Shape)] _FurDensity ("疏密", Float) = 0.8
        [Tex(Shape, _FurLength)] [NoScaleOffset] _LengthMap ("长度贴图", 2D) = "white" {}
        [Hidden] [Sub(Shape)] _FurLength ("毛长（米）", Float) = 0.004
        [Sub(Shape)] _FurTiling ("毛根频率", Float) = 180
        [Sub(Shape)] _FurWidth ("毛丝粗细", Float) = 0.32
        [Sub(Shape)] _LengthVariation ("长度随机", Range(0, 1)) = 0.35
        [Sub(Shape)] _TipTaper ("毛尖收细", Float) = 0.65
        [Sub(Shape)] _Seed ("随机种子", Float) = 0

        [Main(Flow, _, off, off)] _GUI_Flow ("毛流 / Flow", Float) = 1
        [Tex(Flow, _DirectionStrength)] [NoScaleOffset] [Normal] _DirectionMap ("方向贴图", 2D) = "bump" {}
        [Hidden] [Sub(Flow)] _DirectionStrength ("方向图强度", Float) = 1
        [Sub(Flow)] _FurDirection ("切线空间方向", Vector) = (0, 0, 1, 0)
        [Sub(Flow)] _DirectionRandom ("朝向随机", Float) = 0.35
        [Sub(Flow)] _Bend ("弯曲", Float) = 0.35
        [Sub(Flow)] _Gravity ("下垂", Float) = 0.15

        [Main(Lighting, _, off, on)] _EnableFuzzLighting ("光照 / Lighting", Float) = 1
        [Tex(Lighting, _Roughness)] [NoScaleOffset] _RoughnessMap ("粗糙度贴图", 2D) = "white" {}
        [Hidden] [Sub(Lighting)] _Roughness ("粗糙度", Range(0.08, 1)) = 0.7
        [Sub(Lighting)] _SpecularStrength ("高光强度", Float) = 0.7
        [Sub(Lighting)] _SheenStrength ("柔和绒光", Float) = 0.3
        [Tex(Lighting, _Transmission)] [NoScaleOffset] _TransmissionMap ("透光度贴图", 2D) = "white" {}
        [Hidden] [Sub(Lighting)] _Transmission ("透光度", Range(0, 1)) = 0.3
        [Sub(Lighting)] _RootOcclusion ("根部遮蔽", Range(0, 1)) = 0.3
        [Sub(Lighting)] _ReceiveShadows ("接收阴影", Range(0, 1)) = 1

        [Main(Additional, _, off, off)] _GUI_FuzzAdditional ("Additional Lighting", Float) = 0
        [Sub(Additional)] _AdditionalLightStrength ("Additional Lights", Range(0, 2)) = 1
        [Sub(Additional)] _AdditionalLightSaturation ("Additional Light Saturation", Range(0, 1)) = 1
        [Sub(Additional)] _AdditionalLightSpecular ("Additional Light Specular", Range(0, 2)) = 1
        [Sub(Additional)] _AdditionalLightLimit ("Additional Light Peak (0 = Off)", Float) = 0

        [Main(Shadow, _, off, on)] _UseShadow ("Shadow", Int) = 0
        [Sub(Shadow)] _ShadowStrength ("Strength", Range(0, 1)) = 1
        [Sub(Shadow)] _ShadowAOInfluence ("AO Influence", Range(0, 1)) = 1
        [Sub(Shadow)] [NoScaleOffset] _ShadowStrengthMask ("Strength Mask (R)", 2D) = "white" {}
        [Sub(Shadow)] [NoScaleOffset] _ShadowReceiveMask ("Receive Mask (R)", 2D) = "white" {}
        [Advanced(First Band)] [Sub(Shadow)] _ShadowColor ("Color", Color) = (0.82,0.76,0.85,1.0)
        [Advanced(First Band)] [Sub(Shadow)] [NoScaleOffset] _ShadowColorTex ("Color Map", 2D) = "black" {}
        [Advanced(First Band)] [Sub(Shadow)] _ShadowBorder ("Border", Range(0, 1)) = 0.5
        [Advanced(First Band)] [Sub(Shadow)] _ShadowBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(First Band)] [Sub(Shadow)] _ShadowNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(First Band)] [Sub(Shadow)] _ShadowReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Second Band)] [Sub(Shadow)] _Shadow2ndColor ("Color", Color) = (0.68,0.66,0.79,1)
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(Shadow)] [NoScaleOffset] _Shadow2ndColorTex ("Color Map", 2D) = "black" {}
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(Shadow)] _Shadow2ndBorder ("Border", Range(0, 1)) = 0.15
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(Shadow)] _Shadow2ndBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(Shadow)] _Shadow2ndNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(Shadow)] _Shadow2ndReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Third Band)] [Sub(Shadow)] _Shadow3rdColor ("Color", Color) = (0,0,0,0)
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(Shadow)] [NoScaleOffset] _Shadow3rdColorTex ("Color Map", 2D) = "black" {}
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(Shadow)] _Shadow3rdBorder ("Border", Range(0, 1)) = 0.25
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(Shadow)] _Shadow3rdBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(Shadow)] _Shadow3rdNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(Shadow)] _Shadow3rdReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Transition)] [Sub(Shadow)] _ShadowBorderColor ("Border Color", Color) = (1,0.1,0,1)
        [Advanced(Transition)] [Sub(Shadow)] _ShadowBorderRange ("Border Range", Range(0, 1)) = 0.08
        [Advanced(Advanced)] [Sub(Shadow)] _ShadowMainStrength ("Shadow Albedo Multiply", Range(0, 1)) = 0
        [Advanced(Advanced)] [Sub(Shadow)] _ShadowEnvStrength ("Environment Influence on Shadow", Range(0, 1)) = 0
        [Advanced(Advanced)] [Sub(Shadow)] _BackfaceForceShadow ("Force Backface Shadow", Range(0,1)) = 0

        [Main(Rendering, _, off, off)] _GUI_Rendering ("Rendering", Float) = 1
        [Sub(Rendering)] _LayerCount ("Shell Layers", Float) = 20
        [Sub(Rendering)] _CoverageCutoff ("覆盖裁剪", Range(0.01, 0.9)) = 0.1
        [SubToggle(Rendering, _)] _AlphaToCoverage ("Alpha To Coverage", Float) = 1
        [SubEnum(Rendering, UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [SubEnum(Rendering, HoShader.FurURP.Editor.FuzzDebugView)] _DebugMode ("调试", Float) = 0
        [Button(Rendering)] _GUI_PadBounds ("Expand Selected Bounds@C#:HoShader.FurURP.Editor.FurUrpShaderGUI.PadBounds()", Float) = 0

    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest" "HoShaderFurProfile"="Fuzz" }
        Cull [_Cull]
        ZWrite On
        ZTest LEqual
        HLSLINCLUDE
        #pragma target 5.0
        #pragma multi_compile_instancing
        #pragma shader_feature_local _FUZZ_SHELLS_OFF
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            AlphaToMask [_AlphaToCoverage]
            HLSLPROGRAM
            #pragma vertex FuzzVertex
            #pragma geometry FuzzGeometry
            #pragma fragment FuzzFragment
            #pragma shader_feature_local _FUZZ_LIGHTING_OFF
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fog
            #include "fuzz_urp_lighting.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex FuzzVertex
            #pragma geometry FuzzGeometry
            #pragma fragment FuzzShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define FUZZ_SHADOW_PASS
            #include "fuzz_urp_geometry.hlsl"
            half4 FuzzShadowFragment(FuzzVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                FuzzClip(input.uv, input.height);
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            AlphaToMask [_AlphaToCoverage]
            HLSLPROGRAM
            #pragma vertex FuzzVertex
            #pragma geometry FuzzGeometry
            #pragma fragment FuzzDepthFragment
            #include "fuzz_urp_geometry.hlsl"
            half4 FuzzDepthFragment(FuzzVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return half4(0, 0, 0, FuzzClip(input.uv, input.height));
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            AlphaToMask [_AlphaToCoverage]
            HLSLPROGRAM
            #pragma vertex FuzzVertex
            #pragma geometry FuzzGeometry
            #pragma fragment FuzzNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "fuzz_urp_geometry.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            half4 FuzzNormalsFragment(FuzzVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half coverage = FuzzClip(input.uv, input.height);
                half3 n = NormalizeNormalPerPixel(input.normalWS);
                half3 tangent = SafeNormalize(input.tangentWS.xyz);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv), _NormalScale);
                n = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS,
                    half3x3(tangent, cross(n, tangent) * input.tangentWS.w, n)));
                #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n);
                return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), coverage);
                #else
                return half4(n, coverage);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ColorMask RG
            AlphaToMask [_AlphaToCoverage]
            HLSLPROGRAM
            #pragma vertex FuzzVertex
            #pragma geometry FuzzGeometry
            #pragma fragment FuzzMotionFragment
            #define FUZZ_MOTION_PASS 1
            #include "fuzz_urp_geometry.hlsl"
            float4 FuzzMotionFragment(FuzzVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half coverage = FuzzClip(input.uv, input.height);
                return float4(CalcNdcMotionVectorFromCsPositions(input.positionNow, input.positionPrevious), 0.0, coverage);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex FuzzMetaVertex
            #pragma fragment FuzzMetaFragment
            #include "fuzz_urp_input.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MetaAttributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; };
            struct MetaVaryings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            MetaVaryings FuzzMetaVertex(MetaAttributes input)
            {
                MetaVaryings output;
                output.positionCS = MetaVertexPosition(input.positionOS, input.uv1, input.uv2, unity_LightmapST, unity_DynamicLightmapST);
                output.uv = FuzzUV(input.uv);
                return output;
            }
            half4 FuzzMetaFragment(MetaVaryings input) : SV_Target
            {
                MetaInput meta = (MetaInput)0;
                meta.Albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                return MetaFragment(meta);
            }
            ENDHLSL
        }
    }
    CustomEditor "HoShader.FurURP.Editor.FurUrpShaderGUI"
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
