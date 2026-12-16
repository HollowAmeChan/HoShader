Shader "Ho/Effect/URP/Stage Screen"
{
    Properties
    {
        [Header(Feed)]
        [MainTexture] _MainTex ("画面 / Feed (UV0)", 2D) = "black" {}
        [Enum(Stretch,0,Contain,1,Cover,2)] _FitMode ("画幅 / Fit", Float) = 1
        _ScreenAspect ("实体宽高比 / Screen W:H", Float) = 1.7777778
        _SourceAspect ("片源宽高比 / Source W:H (0 = Auto)", Float) = 0
        [ToggleUI] _FlipY ("上下翻转 / Flip Y", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除 / Cull", Float) = 2

        [Header(Output)]
        [MainColor] [HDR] _Tint ("染色 / HDR Tint", Color) = (1,1,1,1)
        _Brightness ("发光倍率 / Brightness", Range(0,16)) = 1
        _Contrast ("对比度 / Contrast", Range(0,2)) = 1
        _Saturation ("饱和度 / Saturation", Range(0,2)) = 1
        _BlackLevel ("黑位 / Black Level", Range(-0.1,0.1)) = 0
        _Blackout ("熄屏 / Blackout", Range(0,1)) = 0

        [Header(LED Matrix)]
        _LEDStrength ("点阵强度 / LED", Range(0,1)) = 0.24
        _Rows ("发光点行数 / Rows", Range(4,1080)) = 144
        _DotSize ("灯珠直径 / Dot Size", Range(0.55,1)) = 0.88
        _PixelSnap ("按灯珠取色 / Sample by Cell", Range(0,1)) = 0.45
        _Phosphor ("RGB 荧光条 / RGB Grille", Range(0,1)) = 0

        [Header(Light Tubes)]
        _TubeStrength ("灯管凹槽 / Tube Shading", Range(0,1)) = 0
        _TubeCount ("灯管数量 / Tube Count", Range(1,512)) = 40
        [Enum(Horizontal,0,Vertical,1)] _TubeAxis ("灯管方向 / Orientation", Float) = 0

        [Header(CRT)]
        _ScanlineStrength ("扫描线 / Scanlines", Range(0,1)) = 0
        _Scanlines ("扫描行数 / Scanlines", Range(1,1080)) = 240
        _ScanSpeed ("滚动行数每秒 / Rows Per Second", Range(-12,12)) = 0
        _Curvature ("画面桶形畸变 / Curvature", Range(-0.15,0.4)) = 0
        _Chroma ("边缘色散 / Source Pixels", Range(-8,8)) = 0
        _Vignette ("边缘压暗 / Vignette", Range(0,1)) = 0
        [ToggleUI] _UseExternalTime ("手动时钟 / External Time", Float) = 0
        _ScreenTime ("手动时间 / Seconds", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"
            "Queue"="Geometry" "UniversalMaterialType"="Unlit"
        }
        Cull [_Cull]
        ZWrite On
        ZTest LEqual

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            float4 _Tint;
            float _FitMode, _ScreenAspect, _SourceAspect, _FlipY;
            float _Cull, _Brightness, _Contrast, _Saturation;
            float _BlackLevel, _Blackout, _LEDStrength, _Rows;
            float _DotSize, _PixelSnap, _Phosphor, _TubeStrength;
            float _TubeCount, _TubeAxis, _ScanlineStrength, _Scanlines;
            float _ScanSpeed, _Curvature, _Chroma, _Vignette;
            float _UseExternalTime, _ScreenTime;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "StageScreen"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StageScreenVert
            #pragma fragment StageScreenFrag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            struct ScreenAttributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ScreenVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            ScreenVaryings StageScreenVert(ScreenAttributes v)
            {
                ScreenVaryings o = (ScreenVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                return o;
            }

            float2 FeedUV(float2 panelUV, float aspect)
            {
                float2 p = 2.0 * panelUV - 1.0;
                p *= 1.0 + dot(p, p) * _Curvature;
                float src = _SourceAspect > 0.0 ? _SourceAspect :
                    _MainTex_TexelSize.z / max(_MainTex_TexelSize.w, 1.0);
                float ratio = aspect / max(src, 0.001);
                float2 correction = float2(ratio, rcp(ratio));
                if (_FitMode > 0.5)
                    p *= (_FitMode < 1.5) ? max(correction, 1.0) : min(correction, 1.0);
                if (_FlipY > 0.5) p.y = -p.y;
                return p * 0.5 + 0.5;
            }

            // Coordinates are in physical panel cycles. Fade *before* Nyquist,
            // and converge to the spatial mean instead of a solid bright frame.
            float ResolvedPattern(float footprint)
            {
                return 1.0 - smoothstep(0.14, 0.49, footprint);
            }

            void StageScreenFrag(ScreenVaryings input, out float4 color : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            #ifdef _WRITE_RENDERING_LAYERS
                layers = EncodeMeshRenderingLayer();
            #endif
                float2 panel = input.uv;
                float aspect = max(_ScreenAspect, 0.001);
                float rows = max(round(_Rows), 1.0);
                float2 grid = float2(max(round(rows * aspect), 1.0), rows);
                float2 cell = panel * grid;
                float2 footprint = fwidth(cell);
                float cellWidth = max(footprint.x, footprint.y);
                float resolved = ResolvedPattern(cellWidth);
                float2 offset = frac(cell) - 0.5;

                // Letterbox and mip selection use the continuous, unsnapped UV.
                // Derivatives taken after floor() would sparkle as the camera pans.
                float2 baseUV = FeedUV(panel, aspect);
                float2 margin = min(baseUV, 1.0 - baseUV);
                float2 edge = saturate(0.5 + margin / max(fwidth(baseUV), 1e-6));
                float2 dx = ddx(baseUV) * _MainTex_ST.xy;
                float2 dy = ddy(baseUV) * _MainTex_ST.xy;
                float2 center = panel - offset / grid;
                float2 uv = lerp(baseUV, FeedUV(center, aspect),
                    resolved * _PixelSnap * _LEDStrength);
                uv = uv * _MainTex_ST.xy + _MainTex_ST.zw;
                float3 rgb = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_TrilinearClamp, uv, dx, dy).rgb;
                float2 radial = 2.0 * panel - 1.0;
                if (abs(_Chroma) > 0.0001)
                {
                    float2 shift = radial * _Chroma * abs(_MainTex_TexelSize.xy);
                    rgb.r = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_TrilinearClamp, uv + shift, dx, dy).r;
                    rgb.b = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_TrilinearClamp, uv - shift, dx, dy).b;
                }

                float gray = dot(rgb, float3(0.2126, 0.7152, 0.0722));
                rgb = lerp(gray.xxx, rgb, _Saturation);
                rgb = max((rgb - 0.18) * _Contrast + 0.18 + _BlackLevel, 0.0);

                float radius = clamp(_DotSize * 0.5, 0.275, 0.5);
                float aa = max(0.5 * cellWidth, 1e-4);
                float disk = 1.0 - smoothstep(radius - aa, radius + aa, length(offset));
                float mean = PI * radius * radius;
                rgb *= lerp(1.0, disk / mean, resolved * _LEDStrength);

                // RGB sub-elements need more screen pixels than the LED as a whole.
                float3 phase = (cell.x + float3(-1.0, 0.0, 1.0) / 3.0) * TWO_PI;
                rgb *= 1.0 - cos(phase) * (_Phosphor * ResolvedPattern(footprint.x * 3.0));

                float tube = (_TubeAxis > 0.5 ? panel.x : panel.y) * max(1.0, round(_TubeCount));
                // The second harmonic reaches Nyquist twice as early as the first.
                float tubeWidth = fwidth(tube);
                float wave = cos(TWO_PI * tube);
                rgb *= 1.0 - _TubeStrength * (0.75 * wave * ResolvedPattern(tubeWidth)
                    + 0.25 * (2.0 * wave * wave - 1.0) * ResolvedPattern(2.0 * tubeWidth));

                float secs = (_UseExternalTime > 0.5) ? _ScreenTime : _Time.y;
                float scanCoord = panel.y * max(1.0, round(_Scanlines));
                float scanWeight = _ScanlineStrength * ResolvedPattern(fwidth(scanCoord));
                rgb *= 1.0 - scanWeight * cos(TWO_PI * (scanCoord - frac(secs * _ScanSpeed)));

                float vignette = saturate(1.0 - 0.5 * _Vignette * dot(radial, radial));
                float gain = (1.0 - saturate(_Blackout)) * max(_Brightness, 0.0);
                // No output saturate: feed the scene's HDR glow and tone mapper.
                color = float4(rgb * _Tint.rgb * (vignette * gain * edge.x * edge.y), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitDepthNormalsPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
