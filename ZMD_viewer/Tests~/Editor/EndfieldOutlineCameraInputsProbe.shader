Shader "Hidden/HoShader/Endfield/Tests/OutlineCameraInputsProbe"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ReadCurrentCameraConstants"
            Cull Off ZTest Always ZWrite Off ColorMask 0
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // One existing color attachment occupies slot zero. The temporary
            // feature explicitly binds this imported buffer as pixel UAV u1.
            RWStructuredBuffer<float4> _EndfieldOutlineCameraProbe : register(u1);
            float4 _EndfieldOutlineProbeTag; // stage, request, camera instance ID, count
            float4 _EndfieldOutlineProbeWorldPoint;
            float4 _EndfieldOutlineProbeWorldNormal;

            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(id);
                return o;
            }

            void StoreMatrix(uint first, float4x4 value)
            {
                // Explicit columns, independent of constant-buffer packing.
                [unroll] for (uint c = 0; c < 4; ++c)
                    _EndfieldOutlineCameraProbe[first + c] =
                        float4(value[0][c], value[1][c], value[2][c], value[3][c]);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                // This draw retains the actual camera color target. Only one
                // invocation writes; ColorMask 0 preserves every color pixel.
                if (all(uint2(i.positionCS.xy) == uint2(0, 0)))
                {
                    uint first = (uint)_EndfieldOutlineProbeTag.x * 40u;
                    StoreMatrix(first + 0u, UNITY_MATRIX_P);
                    StoreMatrix(first + 4u, UNITY_MATRIX_VP);
                    StoreMatrix(first + 8u, UNITY_MATRIX_V);
                    StoreMatrix(first + 12u, glstate_matrix_projection);
                    StoreMatrix(first + 16u, unity_CameraProjection);
                    // Recorded for diagnosis only. Its name does not prove it
                    // belongs to this camera or uses this target's Y flip.
                    StoreMatrix(first + 20u, _NonJitteredViewProjMatrix);
                    _EndfieldOutlineCameraProbe[first + 24u] = _ProjectionParams;
                    _EndfieldOutlineCameraProbe[first + 25u] = _ScreenParams;
                    _EndfieldOutlineCameraProbe[first + 26u] = _ScaledScreenParams;
                    _EndfieldOutlineCameraProbe[first + 27u] = _ScreenSize;
                    _EndfieldOutlineCameraProbe[first + 28u] = unity_OrthoParams;
                    _EndfieldOutlineCameraProbe[first + 29u] = _ZBufferParams;
                    _EndfieldOutlineCameraProbe[first + 30u] = float4(_WorldSpaceCameraPos, 1.0);
                    _EndfieldOutlineCameraProbe[first + 31u] = _EndfieldOutlineProbeTag;
                    _EndfieldOutlineCameraProbe[first + 32u] =
                        mul(UNITY_MATRIX_VP, _EndfieldOutlineProbeWorldPoint);
                    _EndfieldOutlineCameraProbe[first + 33u] =
                        mul(UNITY_MATRIX_P, mul(UNITY_MATRIX_V, _EndfieldOutlineProbeWorldPoint));
                    _EndfieldOutlineCameraProbe[first + 34u] =
                        float4(mul((float3x3)UNITY_MATRIX_VP, _EndfieldOutlineProbeWorldNormal.xyz), 0.0);
                    _EndfieldOutlineCameraProbe[first + 35u] = _EndfieldOutlineProbeWorldPoint;
                    _EndfieldOutlineCameraProbe[first + 36u] = _EndfieldOutlineProbeWorldNormal;
                    _EndfieldOutlineCameraProbe[first + 37u] = _Time;
                    _EndfieldOutlineCameraProbe[first + 38u] = float4(
                    #if UNITY_REVERSED_Z
                        1.0,
                    #else
                        0.0,
                    #endif
                    #if UNITY_UV_STARTS_AT_TOP
                        1.0,
                    #else
                        0.0,
                    #endif
                        UNITY_NEAR_CLIP_VALUE, 1.0);
                    _EndfieldOutlineCameraProbe[first + 39u] = _EndfieldOutlineProbeTag;
                }
                return 0.0;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
