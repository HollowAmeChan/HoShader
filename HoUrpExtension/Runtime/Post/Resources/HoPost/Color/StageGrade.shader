Shader "Hidden/HoUrpExtension/Post/Color/StageGrade"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "Stage Grade and Soft Lights"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ HO_POST_REGION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #if defined(HO_POST_REGION)
            #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/SceneMask.hlsl"
            #endif

            float _Intensity;
            float4 _LayerParams0; // exposure in stops, contrast, saturation, off-axis attenuation
            float4 _LayerParams1, _LayerParams2, _LayerParams3; // tonal gains, falloff A and B in w
            float4 _LayerParams4, _LayerParams5; // center in blit UV, radii in image heights
            float4 _LayerParams6, _LayerParams7, _LayerParams8, _LayerParams9; // linear RGB and gain
            float4 _LayerParams10; // rotation A and B, peak protection, mask entire layer
            float4 _LayerParams11; // shadow and highlight transition ranges
            float4 _LayerParams12; // global linear filter, strict mask

            float3 SoftLight(float2 uv, float4 ellipse, float degrees, float falloff, float4 inner, float4 outer)
            {
                UNITY_BRANCH if (max(inner.a, outer.a) <= 0) return 0;
                float2 d = uv - ellipse.xy;
                d.x *= _BlitTexture_TexelSize.z / max(1.0, _BlitTexture_TexelSize.w);
                float s, c;
                sincos(radians(degrees), s, c);
                float2 q = float2(dot(d, float2(c, s)), dot(d, float2(-s, c))) / max(ellipse.zw, .001);
                float r2 = dot(q, q);
                float3 emission = lerp(inner.rgb * inner.a, outer.rgb * outer.a, smoothstep(0, 1, r2));
                return emission * exp2(-r2 * max(.01, falloff));
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float4 original = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float amount = saturate(_Intensity), lightAmount = 1;
                #if defined(HO_POST_REGION)
                    float receive = HoPostSceneResolveLayerMask(uv);
                    if (_LayerParams12.w > .5) receive = step(1, receive);
                    if (HoPostSceneShouldOutputMaskDebug()) return float4(receive.xxx, original.a);
                    if (_LayerParams10.w > .5) amount *= receive;
                    else lightAmount = receive;
                #endif
                if (amount <= 0) return original;

                float2 axis = uv - .5;
                float3 rgb = original.rgb * exp2(_LayerParams0.x - dot(axis, axis) * _LayerParams0.w) * _LayerParams12.rgb;
                const float3 weights = float3(.2126, .7152, .0722);
                float luminance = max(0, dot(rgb, weights));
                // Enforce ordered edges even while two independently animated ranges cross.
                float4 edges = max(0, _LayerParams11);
                edges.y = max(edges.x + .0001, edges.y);
                edges.z = max(edges.y, edges.z);
                edges.w = max(edges.z + .0001, edges.w);
                float3 gain = lerp(_LayerParams1.rgb, _LayerParams2.rgb, smoothstep(edges.x, edges.y, luminance));
                rgb *= lerp(gain, _LayerParams3.rgb, smoothstep(edges.z, edges.w, luminance));
                luminance = max(0, dot(rgb, weights));
                rgb += (rgb - luminance) * (_LayerParams0.z - 1);
                rgb *= pow(max(luminance / .18, .002), _LayerParams0.y - 1);
                // With a reference aspect, resizing extends/crops the sides around the center.
                float2 lightUv = uv;
                if (_LayerParams3.w > .001)
                    lightUv.x = .5 + axis.x * _BlitTexture_TexelSize.z / (max(1, _BlitTexture_TexelSize.w) * _LayerParams3.w);
                float3 light = SoftLight(lightUv, _LayerParams4, _LayerParams10.x, _LayerParams1.w, _LayerParams6, _LayerParams7)
                             + SoftLight(lightUv, _LayerParams5, _LayerParams10.y, _LayerParams2.w, _LayerParams8, _LayerParams9);
                // Protect existing highlights by reducing only the extra light. No output tone mapping here.
                rgb += light * (lightAmount * (1 - saturate(luminance) * saturate(_LayerParams10.z)));
                return float4(lerp(original.rgb, clamp(rgb, -65504.0, 65504.0), amount), original.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
