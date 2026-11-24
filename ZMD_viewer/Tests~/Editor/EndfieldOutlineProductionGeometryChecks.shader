Shader "Hidden/HoShader/Endfield/Tests/OutlineGeometryProduction"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "OriginalPostSkinGeometryCutpoints"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // Real Runtime arithmetic module; source producer and real mask
            // sampler/raster integration are outside this cutpoint fixture.
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineGeometry.hlsl"

            float4 _ProbeClip, _ProbePrevious, _ProbeCarrier, _ProbeNormal;
            float4 _ProbeTangent, _ProbeSmooth, _ProbeMask, _ProbeScreen;
            float4 _ProbeProjection, _ProbeControls, _ProbeJitter;
            float4 _ProbeVPColumn0, _ProbeVPColumn1, _ProbeVPColumn2;

            struct Varyings
            {
                float4 position : SV_Position;
                nointerpolation float4 candidatePosition : TEXCOORD0;
                nointerpolation float3 currentXYW : TEXCOORD1;
                nointerpolation float3 previousXYW : TEXCOORD2;
                nointerpolation float3 carrier : TEXCOORD3;
                nointerpolation float3 geometricNormal : TEXCOORD4;
            };

            Varyings Vertex(uint vertex : SV_VertexID)
            {
                Varyings output;
                float3 rasterNormal = EndfieldOutlineNativeRasterNormal(
                    _ProbeNormal.xyz, _ProbeTangent, _ProbeSmooth.xy, _ProbeControls.x);
                float3x3 clipLinear = float3x3(
                    _ProbeVPColumn0.x, _ProbeVPColumn1.x, _ProbeVPColumn2.x,
                    _ProbeVPColumn0.y, _ProbeVPColumn1.y, _ProbeVPColumn2.y,
                    _ProbeVPColumn0.z, _ProbeVPColumn1.z, _ProbeVPColumn2.z);
                EndfieldOutlineGeometryResult result = EndfieldOutlineNativeGeometry(
                    _ProbeClip, _ProbePrevious.xyz, rasterNormal, clipLinear,
                    _ProbeProjection.x, _ProbeProjection.yz, _ProbeScreen,
                    _ProbeProjection.w, _ProbeControls.y, _ProbeJitter.xy,
                    _ProbeMask.rg, _ProbeControls.z, _ProbeControls.w);
                // Rasterize a diagnostic triangle, not the displaced clip
                // position; even near-plane and signed projection fixtures
                // must be readable. The arithmetic still runs in the VS.
                output.position = GetFullScreenTriangleVertexPosition(vertex);
                output.candidatePosition = result.positionCS;
                output.currentXYW = result.currentExpandedXYW;
                output.previousXYW = result.previousExpandedXYW;
                output.carrier = _ProbeCarrier.xyz;
                output.geometricNormal = _ProbeNormal.xyz;
                return output;
            }

            float4 Fragment(Varyings input) : SV_Target
            {
                uint index = (uint)input.position.x;
                if (index == 0) return input.candidatePosition;
                if (index == 1) return float4(input.currentXYW, 1);
                if (index == 2) return float4(input.previousXYW, 1);
                if (index == 3) return float4(input.carrier, 1);
                return float4(input.geometricNormal, 1);
            }
            ENDHLSL
        }
    }
}
