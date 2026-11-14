Shader "Hidden/HoShader/Endfield/NativePost"
{
    Properties
    {
        [NoScaleOffset] _InputTexture("Linear Input", 2D) = "black" {}
        [NoScaleOffset] _LogLut2D("Original Linear Log LUT", 2D) = "black" {}
        _NativePostScreenSize("Width Height ReciprocalWidth ReciprocalHeight", Vector) = (1,1,1,1)
        _NativePostExposure("Original Exposure With Misc Parameters", Vector) = (1,0,0,0)
        _NativePostLutParams("Original LUT Parameters", Vector) = (0.0009765625,0.03125,31,1)
        _NativePostVignette1("Original Vignette Parameters 1", Vector) = (0.5,0.5,0,0)
        _NativePostVignette2("Original Vignette Parameters 2", Vector) = (0,1,1,0)
        _NativePostVignetteColor("Original Vignette Color", Vector) = (0,0,0,1)
        _NativePostSplit0("Original Split Screen Parameters 0", Vector) = (1,0,-0.5,-1)
        _NativePostSplit1("Original Split Screen Parameters 1", Vector) = (1,1,0,0)
        _NativePostSplit2("Original Split Screen Parameters 2", Vector) = (1,1,0,0)
        [HideInInspector] _NativePostVertexFlip("Explicit Original Clip Flips", Vector) = (0,0,0,0)

        [NoScaleOffset] _BloomTexture("Original352 Prebuilt Bloom Input (t1)", 2D) = "black" {}
        _NativePostBloomParams("Original352 Bloom Parameters", Vector) = (0.3660402297973633,0,0,0)
        _NativePostBloomThreshold("Original352 Bloom Threshold", Vector) = (0.5225216150283813,0.2612507939338684,0.5225416421890259,0.9568615555763245)
        _NativePostBloomTint("Original352 Bloom Tint", Vector) = (0.9999998807907104,0.9999998807907104,0.9999998807907104,0.9999998807907104)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "EncodedOutput"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "EndfieldNativePostCore.hlsl"
            TEXTURE2D(_InputTexture);
            TEXTURE2D(_LogLut2D);
            CBUFFER_START(UnityPerMaterial)
                float4 _NativePostScreenSize,_NativePostExposure,_NativePostLutParams;
                float4 _NativePostVignette1,_NativePostVignette2,_NativePostVignetteColor;
                float4 _NativePostSplit0,_NativePostSplit1,_NativePostSplit2,_NativePostVertexFlip;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vertex(uint id : SV_VertexID)
            {
                Varyings o;
                float2 uv = float2((id << 1u) & 2u,id & 2u);
                // Preserve the source triangle and clip-position flips. A
                // top-left triangle or equivalent interpolated UV flip gives
                // different rounding at the source dither discontinuities.
                o.positionCS = float4(mad(-_NativePostVertexFlip.xy,2.0,1.0)
                    * mad(uv,2.0,-1.0),1.0,1.0);
                o.uv = float2(uv.x,1.0-uv.y);
                return o;
            }
            float4 Fragment(Varyings input) : SV_Target
            {
                float2 inputUV;
                if(!EndfieldNativePostInputUV(input.uv,_NativePostSplit0,
                    _NativePostSplit1,_NativePostSplit2,inputUV))return float4(0,0,0,1);
                float4 source = SAMPLE_TEXTURE2D_LOD(_InputTexture,sampler_LinearClamp,inputUV,0);
                return EndfieldNativePostApply(source,input.uv,_NativePostScreenSize,
                    _NativePostExposure,_NativePostLutParams,_NativePostVignette1,
                    _NativePostVignette2,_NativePostVignetteColor,
                    TEXTURE2D_ARGS(_LogLut2D,sampler_LinearClamp));
            }
            ENDHLSL
        }

        // Independent original352 consumer. Pass 0 above remains the validated
        // native304 no-Bloom control, including its different t1 LUT semantics.
        Pass
        {
            Name "EncodedOutput352BloomVignette"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex352
            #pragma fragment Fragment352
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "EndfieldNativePostCore.hlsl"
            // Original352 binding semantics: t0 HDR scene, t1 Bloom, t2 log LUT.
            // All three samples use sampler_LinearClamp at explicit LOD 0.
            TEXTURE2D(_InputTexture);
            TEXTURE2D(_BloomTexture);
            TEXTURE2D(_LogLut2D);
            CBUFFER_START(UnityPerMaterial)
                float4 _NativePostScreenSize,_NativePostExposure,_NativePostLutParams;
                float4 _NativePostVignette1,_NativePostVignette2,_NativePostVignetteColor;
                float4 _NativePostSplit0,_NativePostSplit1,_NativePostSplit2,_NativePostVertexFlip;
                float4 _NativePostBloomParams,_NativePostBloomThreshold,_NativePostBloomTint;
            CBUFFER_END
            struct Varyings352 { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings352 Vertex352(uint id : SV_VertexID)
            {
                Varyings352 o;
                float2 uv = float2((id << 1u) & 2u,id & 2u);
                o.positionCS = float4(mad(-_NativePostVertexFlip.xy,2.0,1.0)
                    * mad(uv,2.0,-1.0),1.0,1.0);
                o.uv = float2(uv.x,1.0-uv.y);
                return o;
            }
            float4 Fragment352(Varyings352 input) : SV_Target
            {
                float2 inputUV;
                if(!EndfieldNativePostInputUV(input.uv,_NativePostSplit0,
                    _NativePostSplit1,_NativePostSplit2,inputUV))return float4(0,0,0,1);
                float4 source = SAMPLE_TEXTURE2D_LOD(_InputTexture,sampler_LinearClamp,inputUV,0);
                float4 bloom = SAMPLE_TEXTURE2D_LOD(_BloomTexture,sampler_LinearClamp,inputUV,0);
                return EndfieldNativePostApply352(source,bloom,input.uv,_NativePostScreenSize,
                    _NativePostExposure,_NativePostLutParams,_NativePostVignette1,
                    _NativePostVignette2,_NativePostVignetteColor,_NativePostBloomParams,
                    _NativePostBloomThreshold,_NativePostBloomTint,
                    TEXTURE2D_ARGS(_LogLut2D,sampler_LinearClamp));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
