Shader "Hidden/HoUrpExtension/Post/Scene/RegionOutline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZWrite Off
        ZTest Always
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/SceneMask.hlsl"
        #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/ColorBlend.hlsl"

        float _Intensity;
        float _LayerBlendMode;
        float4 _LayerColor;
        float4 _LayerParams0; // main width and signed center, secondary width and signed center
        float4 _LayerParams1; // secondary RGBA
        TEXTURE2D_X(_HoPostContourRows);

        int SearchRadius()
        {
            float2 width = clamp(_LayerParams0.xz, 0, 16);
            float2 reach = abs(clamp(_LayerParams0.yw, -8, 8)) + width * .5;
            // Include the last partially covered pixel. Width zero disables a stroke.
            return (int)ceil(max(width.x > 0 ? reach.x : 0, width.y > 0 ? reach.y : 0)) + 1;
        }

        float4 Mask(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float coverage = HoPostSceneResolveLayerMask(input.texcoord);
            if (HoPostSceneShouldOutputMaskDebug())
                return float4(coverage.xxx, SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord, 0).a);
            return float4(coverage.xxx, 1);
        }

        float CoverageAt(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).r;
        }

        // Sign encodes the side. Fully covered or empty texels store the distance to
        // the nearest opposite center. A fractional texel is already on the edge.
        float Rows(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float center = CoverageAt(uv);
            if (center > 0 && center < 1) return .5 - center;
            float side = center > .5 ? -1 : 1;
            int limit = SearchRadius();
            [loop] for (int i = 1; i <= limit; i++)
            {
                float2 stepUV = float2(i * _BlitTexture_TexelSize.x, 0);
                float a = CoverageAt(uv - stepUV);
                float b = CoverageAt(uv + stepUV);
                float delta = max(abs(a - center), abs(b - center));
                if (delta > 0) return side * (i + 1 - delta);
            }
            return side * 32;
        }

        float RowAt(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_HoPostContourRows, sampler_PointClamp, uv, 0).r;
        }

        float DistanceSquared(float row, float side, float y)
        {
            if (abs(row) < .5)
            {
                float d = y + .5 + side * row;
                return d * d;
            }
            float x = max(0, side * row);
            return x * x + y * y;
        }

        float SignedDistance(float2 uv)
        {
            float row = RowAt(uv);
            if (abs(row) < .5) return row;
            float side = row < 0 ? -1 : 1;
            float nearest = row * row;
            int limit = SearchRadius();
            [loop] for (int i = 1; i <= limit; i++)
            {
                if (i * i >= nearest) break;
                float2 stepUV = float2(0, i * _BlitTexture_TexelSize.y);
                float a = DistanceSquared(RowAt(uv - stepUV), side, i);
                float b = DistanceSquared(RowAt(uv + stepUV), side, i);
                nearest = min(nearest, min(a, b));
            }
            return side * (sqrt(nearest) - .5);
        }

        float3 Stroke(float3 rgb, float distancePx, float2 band, float4 paint)
        {
            float width = clamp(band.x, 0, 16);
            float delta = abs(distancePx - clamp(band.y, -8, 8));
            float amount = saturate(min(width, .5 * (width + 1) - delta)) * saturate(paint.a);
            if (amount <= 0) return rgb;
            return lerp(rgb, ApplyLayerBlendHdr(rgb, paint.rgb, _LayerBlendMode), amount);
        }

        float4 Composite(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord, 0);
            float distancePx = SignedDistance(input.texcoord);
            float3 result = Stroke(source.rgb, distancePx, _LayerParams0.zw, _LayerParams1);
            result = Stroke(result, distancePx, _LayerParams0.xy, _LayerColor);
            return float4(lerp(source.rgb, clamp(result, -65504, 65504), saturate(_Intensity)), source.a);
        }
        ENDHLSL
        Pass
        {
            Name "Region Mask"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Mask
            ENDHLSL
        }
        Pass
        {
            Name "Contour Rows"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Rows
            ENDHLSL
        }
        Pass
        {
            Name "Contour Composite"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Composite
            ENDHLSL
        }
    }
    Fallback Off
}
