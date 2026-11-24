Shader "Hidden/HoShader/Endfield/Tests/OutlineInfrastructure"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ReadScopedProductionCameraInputs"
            Cull Off ZTest Always ZWrite Off ColorMask 0
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            RWStructuredBuffer<float4> _EndfieldOutlineInfrastructure : register(u1);
            float4x4 _EndfieldOutlineCameraNoJitterVP;
            float4 _EndfieldOutlineCameraState, _EndfieldOutlineCameraProjection;
            float4 _EndfieldOutlineCameraScreen, _EndfieldOutlineCameraRasterJitterUV, _EndfieldOutlineCameraOwner;
            float4 _EndfieldOutlineInfrastructureTag; // draw ordinal, request, camera ID, values per draw
            struct Varyings { float4 positionCS:SV_POSITION; };
            Varyings Vert(uint id:SV_VertexID)
            {
                Varyings output; output.positionCS=GetFullScreenTriangleVertexPosition(id); return output;
            }
            void StoreMatrix(uint first,float4x4 value)
            {
                [unroll] for(uint column=0;column<4;column++)
                    _EndfieldOutlineInfrastructure[first+column]=float4(value[0][column],value[1][column],value[2][column],value[3][column]);
            }
            float4 Frag(Varyings input):SV_Target
            {
                // Keep the actual camera attachment, without changing any color pixel.
                if(all(uint2(input.positionCS.xy)==uint2(0,0)))
                {
                    uint first=(uint)_EndfieldOutlineInfrastructureTag.x*32u;
                    StoreMatrix(first+0u,_EndfieldOutlineCameraNoJitterVP);
                    _EndfieldOutlineInfrastructure[first+4u]=_EndfieldOutlineCameraState;
                    _EndfieldOutlineInfrastructure[first+5u]=_EndfieldOutlineCameraProjection;
                    _EndfieldOutlineInfrastructure[first+6u]=_EndfieldOutlineCameraScreen;
                    _EndfieldOutlineInfrastructure[first+7u]=_EndfieldOutlineCameraRasterJitterUV;
                    _EndfieldOutlineInfrastructure[first+8u]=_EndfieldOutlineCameraOwner;
                    StoreMatrix(first+9u,UNITY_MATRIX_P);
                    StoreMatrix(first+13u,UNITY_MATRIX_VP);
                    StoreMatrix(first+17u,UNITY_MATRIX_V);
                    StoreMatrix(first+21u,glstate_matrix_projection);
                    _EndfieldOutlineInfrastructure[first+25u]=_ProjectionParams;
                    _EndfieldOutlineInfrastructure[first+26u]=_ScaledScreenParams;
                    _EndfieldOutlineInfrastructure[first+27u]=_ScreenSize;
                    _EndfieldOutlineInfrastructure[first+28u]=_EndfieldOutlineInfrastructureTag;
                    _EndfieldOutlineInfrastructure[first+29u]=float4(_WorldSpaceCameraPos,1);
                    _EndfieldOutlineInfrastructure[first+30u]=float4(
                    #if UNITY_REVERSED_Z
                        1,
                    #else
                        0,
                    #endif
                    #if UNITY_UV_STARTS_AT_TOP
                        1,
                    #else
                        0,
                    #endif
                        UNITY_NEAR_CLIP_VALUE,1);
                    _EndfieldOutlineInfrastructure[first+31u]=_EndfieldOutlineInfrastructureTag;
                }
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
