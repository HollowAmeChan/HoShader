Shader "Hidden/HoShader/Endfield/Tests/DepthOnlyOutlineGeometryProduction"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "OriginalDepthOnlyOutlinePostSkinCutpoints"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineGeometry.hlsl"

            float4 _ProbeClip, _ProbePrevious, _ProbeNormal, _ProbeTangent;
            float4 _ProbeSmooth, _ProbeMask, _ProbeScreen, _ProbeProjection;
            float4 _ProbeControls, _ProbeJitter, _ProbeVariant, _ProbePhase;
            float4 _ProbeVPColumn0, _ProbeVPColumn1, _ProbeVPColumn2;
            float4 _ProbeRawUV, _ProbeBaseST;

            struct Varyings
            {
                float4 position : SV_Position;
                nointerpolation float4 sourcePosition : TEXCOORD0;
                nointerpolation float3 currentXYW : TEXCOORD1;
                nointerpolation float3 previousXYW : TEXCOORD2;
                nointerpolation float2 sharedUV : TEXCOORD3;
            };

            Varyings Vertex(uint vertex : SV_VertexID)
            {
                float3 rasterNormal = EndfieldOutlineNativeRasterNormal(
                    _ProbeNormal.xyz, _ProbeTangent, _ProbeSmooth.xy, _ProbeControls.x);
                float3x3 clipLinear = float3x3(
                    _ProbeVPColumn0.x, _ProbeVPColumn1.x, _ProbeVPColumn2.x,
                    _ProbeVPColumn0.y, _ProbeVPColumn1.y, _ProbeVPColumn2.y,
                    _ProbeVPColumn0.z, _ProbeVPColumn1.z, _ProbeVPColumn2.z);
                // Exact no-mask variant52 has no vertex texture read. The
                // scalar factors are literal1, even if a stale sample exists.
                float2 mask = _ProbeVariant.x == 0.0 ? float2(1, 1) : _ProbeMask.rg;
                EndfieldOutlineGeometryResult result = EndfieldOutlineNativeGeometry(
                    _ProbeClip, _ProbePrevious.xyz, rasterNormal, clipLinear,
                    _ProbeProjection.x, _ProbeProjection.yz, _ProbeScreen,
                    _ProbeProjection.w, _ProbeControls.y, _ProbeJitter.xy,
                    mask, _ProbeControls.z, _ProbeControls.w);
                Varyings output;
                // Diagnostic rasterization is independent of source geometry:
                // signedPyy/near-plane controls must remain readable. Only the
                // Runtime arithmetic executes, not a source expanded raster.
                output.position = GetFullScreenTriangleVertexPosition(vertex);
                output.sourcePosition = result.positionCS;
                output.currentXYW = result.currentExpandedXYW;
                output.previousXYW = result.previousExpandedXYW;
                output.sharedUV = mad(_ProbeRawUV.xy, _ProbeBaseST.xy, _ProbeBaseST.zw);
                return output;
            }

            float4 Fragment(Varyings input) : SV_Target
            {
                if (_ProbePhase.x == 0) return input.sourcePosition;
                if (_ProbePhase.x == 1) return float4(input.currentXYW, 1);
                if (_ProbePhase.x == 2) return float4(input.previousXYW, 1);
                return float4(input.sharedUV, 0, 1);
            }
            ENDHLSL
        }
    }
}
