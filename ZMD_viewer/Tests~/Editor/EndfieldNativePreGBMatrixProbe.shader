Shader "Hidden/HoShader/Endfield/Tests/NativePreGBMatrixProbe"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZTest Always ZWrite Off Blend Off ColorMask 0
            Stencil {Ref 0 ReadMask 0 WriteMask 0 Comp Always Pass Keep}
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineMaterialNormal.hlsl"
            // Producer has3 MRT slots; D3D11 pixel UAV begins at u3.
            RWStructuredBuffer<float4> _EndfieldNativePreGBMatrixProbe : register(u3);
            float4 _EndfieldNativePreGBProbeCarrier,_EndfieldNativePreGBProbePixel;
            float4 Vertex(uint id:SV_VertexID):SV_Position{return GetFullScreenTriangleVertexPosition(id);}
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                if(any((uint2)position.xy!=(uint2)_EndfieldNativePreGBProbePixel.xy))return 0;
                _EndfieldNativePreGBMatrixProbe[0]=_EndfieldOutlineMaterialNormalState;
                _EndfieldNativePreGBMatrixProbe[1]=_EndfieldOutlineMaterialNormalScreen;
                _EndfieldNativePreGBMatrixProbe[2]=_EndfieldOutlineMaterialNormalJitterUV;
                _EndfieldNativePreGBMatrixProbe[3]=_EndfieldOutlineMaterialNormalOwner;
                [unroll]for(uint i=0;i<4;i++)
                {
                    _EndfieldNativePreGBMatrixProbe[4+i]=_EndfieldOutlineMaterialNormalRasterVP[i];
                    _EndfieldNativePreGBMatrixProbe[8+i]=UNITY_MATRIX_P[i];
                    _EndfieldNativePreGBMatrixProbe[12+i]=UNITY_MATRIX_VP[i];
                    _EndfieldNativePreGBMatrixProbe[16+i]=UNITY_MATRIX_V[i];
                }
                float3 carrier=_EndfieldNativePreGBProbeCarrier.xyz;
                float3 clip=EndfieldOutlineMaterialNormalClipXYW(carrier,_EndfieldOutlineMaterialNormalRasterVP);
                float2 uv;uint2 pixel;
                bool valid=EndfieldOutlineMaterialNormalCoordinates(carrier,_EndfieldOutlineMaterialNormalRasterVP,
                    _EndfieldOutlineMaterialNormalScreen,_EndfieldOutlineMaterialNormalJitterUV.xy,uv,pixel);
                float4 actualOwnedClip;bool owned=EndfieldNativePreGBOwnedRasterPosition(carrier,actualOwnedClip);
                _EndfieldNativePreGBMatrixProbe[20]=float4(clip,0);
                _EndfieldNativePreGBMatrixProbe[21]=float4(uv,pixel);
                _EndfieldNativePreGBMatrixProbe[22]=actualOwnedClip;
                _EndfieldNativePreGBMatrixProbe[23]=float4(valid?1:0,owned?1:0,position.xy);
                return 0;
            }
            ENDHLSL
        }
    }
}
