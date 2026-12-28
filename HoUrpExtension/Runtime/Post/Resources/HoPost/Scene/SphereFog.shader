Shader "Hidden/HoUrpExtension/Post/Scene/SphereFog"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZWrite Off
        ZTest Always
        Cull Off
        Pass
        {
            Name "Local Sphere Fog"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/SceneMask.hlsl"
            #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/ColorBlend.hlsl"

            #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/AnalyticFog.hlsl"

            float _HoExtSPCameraDepthValid;
            float _Intensity;
            float _LayerBlendMode;
            float4 _LayerColor;
            float4 _LayerParams0; // world center, radius
            float4 _LayerParams1; // extinction per meter, maximum opacity, edge softness, sky distance

            float4 _LayerParams2; // depth tint RGB, extinction per eye metre
            float4 _LayerParams3; // analytic model, depth opacity cap

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
                if (HoPostSceneShouldOutputMaskDebug())
                    return HoPostSceneMaskDebugColor(uv, false, source.a);
                float radius = _LayerParams0.w;
                bool analytic = _LayerParams3.x > .5;
                if (_HoExtSPCameraDepthValid < .5 ||
                    ((radius <= 0 || _LayerParams1.x <= 0) && (!analytic || _LayerParams2.w <= 0))) return source;
                float depth = SampleSceneDepth(uv);
                bool sky = abs(depth - UNITY_RAW_FAR_CLIP_VALUE) < (analytic ? 1e-7 : 1e-6);
                if (sky && _LayerParams1.w <= 0) return source;

                // A finite depth on the same ray avoids reconstructing a point at infinity.
                float3 surface = ComputeWorldSpacePosition(uv, sky ? .5 : depth, UNITY_MATRIX_I_VP);
                float3 origin = GetCameraPositionWS();
                float3 delta = surface - origin;
                float distanceToSurface = length(delta);
                float3 direction = delta / max(distanceToSurface, 1e-6);
                if (unity_OrthoParams.w > .5)
                {
                    direction = -UNITY_MATRIX_V[2].xyz;
                    distanceToSurface = dot(delta, direction);
                    origin = surface - direction * distanceToSurface;
                }

                if (analytic)
                {
                    float eye = unity_OrthoParams.w > .5 ? distanceToSurface : LinearEyeDepth(depth, _ZBufferParams);
                    float4 fog = HoAnalyticFog(origin, direction * distanceToSurface, eye, sky, _LayerParams1.w,
                        _LayerParams0, float4(_LayerParams2.w, _LayerParams3.y, _LayerParams1.xy),
                        _LayerParams2.rgb, _LayerColor.rgb);
                    float weight = fog.a * saturate(_Intensity) * HoPostSceneResolveLayerMask(uv);
                    float3 target = _LayerBlendMode == 0 ? fog.rgb : ApplyLayerBlendHdr(source.rgb, fog.rgb, _LayerBlendMode);
                    return float4(lerp(source.rgb, target, weight), source.a);
                }

                float3 toCenter = _LayerParams0.xyz - origin;
                float along = dot(toCenter, direction);
                float3 perpendicular = toCenter - along * direction;
                float d2 = dot(perpendicular, perpendicular);
                float chord2 = radius * radius - d2;
                if (chord2 <= 0) return source;
                float halfChord = sqrt(chord2);
                float enter = max(0, along - halfChord);
                float leave = min(sky ? _LayerParams1.w : distanceToSurface, along + halfChord);
                if (leave <= enter) return source;

                float edge = _LayerParams1.z > 0 ? smoothstep(0, _LayerParams1.z, 1 - sqrt(d2) / radius) : 1;
                float opacity = 1 - exp(-_LayerParams1.x * (leave - enter) * edge);
                float amount = min(saturate(_LayerParams1.y), opacity) * saturate(_Intensity) * HoPostSceneResolveLayerMask(uv);
                float3 fogged = ApplyLayerBlendHdr(source.rgb, _LayerColor.rgb, _LayerBlendMode);
                return float4(lerp(source.rgb, fogged, amount), source.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
