Shader "HoShader/Endfield/URP/GridFar"
{
    Properties
    {
        [MainTexture] _MainTex("Grid Line (sRGB Red = Alpha)", 2D) = "white" {}
        [MainColor] _TintColor("Tint (Linear Material Value)", Color) = (0.2228772342,0.2228772342,0.2228772342,0.6)
        _TintColorIntensity("Tint Intensity", Float) = 1
        _TintColorAlpha("Tint Alpha", Range(0,1)) = 1
        _GridLineWidth("Grid Line Width", Float) = 1.5
        _AlphaClipThreshold("Alpha Clip Threshold", Range(0,1)) = 0.049
        [ToggleUI] _UseMainTexAsAlpha("Use Texture Red As Alpha", Float) = 1
        [ToggleUI] _DisableVertColor("Disable Vertex Color", Float) = 0
        [ToggleUI] _UseNearCameraFade("Camera Distance Fade", Float) = 1
        _NearCameraFadeDistanceStart("Near Fade Start", Float) = 2
        _NearCameraFadeDistanceEnd("Near Fade End", Float) = 3
        _NearCameraFadeDistanceStart2("Far Fade Start", Float) = 120
        _NearCameraFadeDistanceEnd2("Far Fade End", Float) = 100
        _ExpThreshold("Highlight Threshold", Float) = 1
        _ExpIntensity("Highlight Intensity", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-50" }
        Pass
        {
            Name "GridFarForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZTest LEqual
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex GridFarVertex
            #pragma fragment GridFarFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _TintColor;
                float _TintColorIntensity;
                float _TintColorAlpha;
                float _GridLineWidth;
                float _AlphaClipThreshold;
                float _UseMainTexAsAlpha;
                float _DisableVertColor;
                float _UseNearCameraFade;
                float _NearCameraFadeDistanceStart;
                float _NearCameraFadeDistanceEnd;
                float _NearCameraFadeDistanceStart2;
                float _NearCameraFadeDistanceEnd2;
                float _ExpThreshold;
                float _ExpIntensity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                // The recovered mesh stores a line center, not a second 2D UV set.
                float3 lineCenterOS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float viewZ : TEXCOORD1;
                float4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings GridFarVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 centerWS = TransformObjectToWorld(input.lineCenterOS);
                float3 viewDirectionWS = GetCameraPositionWS() - centerWS;
                viewDirectionWS *= rsqrt(max(dot(viewDirectionWS, viewDirectionWS), 1e-20));
                float3 expansionWS = cross(normalWS, viewDirectionWS);
                expansionWS *= rsqrt(max(dot(expansionWS, expansionWS), 1e-20));
                float2 projected = mul(UNITY_MATRIX_VP, float4(expansionWS, 0)).xy;
                projected *= rsqrt(max(dot(projected, projected), 1e-20));
                float2 screenSize = max(GetScaledScreenParams().xy, 1);
                float2 direction = projected * float2(screenSize.y / screenSize.x, 1) * _GridLineWidth;
                float4 positionCS = TransformWorldToHClip(positionWS);
                float2 nominalOffset = direction * 0.01;
                float minimumOffset = (0.75 / min(screenSize.x, screenSize.y)) * positionCS.w;
                float2 offset;
                offset.x = abs(nominalOffset.x) < minimumOffset ? sign(direction.x) * minimumOffset : nominalOffset.x;
                offset.y = abs(nominalOffset.y) < minimumOffset ? sign(direction.y) * minimumOffset : nominalOffset.y;
                positionCS.xy += offset;
                output.positionCS = positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.viewZ = TransformWorldToView(positionWS).z;
                output.color = lerp(input.color, float4(1,1,1,1), _DisableVertColor);
                return output;
            }

            float CameraFade(float viewZ)
            {
                float nearSpan = _NearCameraFadeDistanceEnd - _NearCameraFadeDistanceStart;
                float farSpan = _NearCameraFadeDistanceEnd2 - _NearCameraFadeDistanceStart2;
                // The recovered far interval is deliberately reversed (120 -> 100).
                nearSpan = abs(nearSpan) < 1e-5 ? 1e-5 : nearSpan;
                farSpan = abs(farSpan) < 1e-5 ? -1e-5 : farSpan;
                float depth = abs(viewZ);
                return saturate((depth - _NearCameraFadeDistanceStart) / nearSpan)
                     * saturate((depth - _NearCameraFadeDistanceStart2) / farSpan);
            }

            float4 GridFarFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 sampleValue = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float3 textureRGB = lerp(sampleValue.rgb, float3(1,1,1), _UseMainTexAsAlpha);
                float textureAlpha = lerp(sampleValue.a, sampleValue.r, _UseMainTexAsAlpha);
                float3 rgb = input.color.rgb * _TintColor.rgb * _TintColorIntensity * textureRGB;
                float fade = lerp(1, CameraFade(input.viewZ), _UseNearCameraFade);
                float alpha = saturate(fade * input.color.a * _TintColor.a * _TintColorAlpha * textureAlpha);
                clip(alpha - _AlphaClipThreshold);
                rgb = clamp(max(rgb - _ExpThreshold, 0) * _ExpIntensity + rgb, 0, 1000);
                return float4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
