Shader "HoShader/Fur/URP/Fuzz"
{
    Properties
    {
        [MainTexture] _BaseMap("颜色贴图", 2D) = "white" {}
        [MainColor] _BaseColor("颜色", Color) = (0.72, 0.60, 0.45, 1)
        [NoScaleOffset][Normal] _NormalMap("基底法线", 2D) = "bump" {}
        _NormalScale("法线强度", Float) = 1
        [ToggleOff(_FUZZ_SHELLS_OFF)] _EnableFuzz("绒毛", Float) = 1
        [NoScaleOffset] _DensityMap("疏密贴图", 2D) = "white" {}
        _FurDensity("疏密", Float) = 0.8
        [NoScaleOffset] _LengthMap("长度贴图", 2D) = "white" {}
        _FurLength("毛长（米）", Float) = 0.004
        _LayerCount("Shell 层数", Float) = 20
        _FurTiling("毛根频率", Float) = 180
        _FurWidth("毛丝粗细", Float) = 0.32
        _LengthVariation("长度随机", Range(0, 1)) = 0.35
        _TipTaper("毛尖收细", Float) = 0.65
        _Seed("随机种子", Float) = 0
        [NoScaleOffset][Normal] _DirectionMap("方向贴图", 2D) = "bump" {}
        _DirectionStrength("方向图强度", Float) = 1
        _DirectionRandom("朝向随机", Float) = 0.35
        _FurDirection("切线空间方向", Vector) = (0, 0, 1, 0)
        _Bend("弯曲", Float) = 0.35
        _Gravity("下垂", Float) = 0.15
        _TipColor("毛尖颜色", Color) = (1, 1, 1, 1)
        _TipColorStrength("根尖变化", Range(0, 1)) = 0.35
        [ToggleOff(_FUZZ_LIGHTING_OFF)] _EnableFuzzLighting("绒毛光照", Float) = 1
        [NoScaleOffset] _RoughnessMap("粗糙度贴图", 2D) = "white" {}
        _Roughness("粗糙度", Range(0.08, 1)) = 0.7
        _SpecularStrength("高光强度", Float) = 0.7
        _SheenStrength("柔和绒光", Float) = 0.3
        [NoScaleOffset] _TransmissionMap("透光度贴图", 2D) = "white" {}
        _Transmission("透光度", Range(0, 1)) = 0.3
        _RootOcclusion("根部遮蔽", Range(0, 1)) = 0.3
        _ReceiveShadows("接收阴影", Range(0, 1)) = 1
        _CoverageCutoff("覆盖裁剪", Range(0.01, 0.9)) = 0.1
        [ToggleUI] _AlphaToCoverage("多采样覆盖", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("剔除", Float) = 2
        [Enum(Off,0,Density,1,Length,2,Flow,3,LayerHeight,4,Roughness,5,Transmission,6,Direct,7,Indirect,8)] _DebugMode("调试", Float) = 0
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
