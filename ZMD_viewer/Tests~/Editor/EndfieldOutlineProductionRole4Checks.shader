Shader "Hidden/HoShader/Endfield/Tests/OutlineRole4Production"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 Vertex(uint id:SV_VertexID):SV_Position{return GetFullScreenTriangleVertexPosition(id);}
        ENDHLSL
        Pass
        {
            Name "FillPhysicalD16"
            Cull Off ZWrite On ZTest Always ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fill
            float _ProbePattern;
            float Fill(float4 position:SV_Position):SV_Depth
            {
                if(_ProbePattern<.5)return 0;
                if(_ProbePattern<1.5)return 1;
                uint2 p=uint2(position.xy);
                return ((p.x*13u+p.y*7u)%5u+1u)*.125;
            }
            ENDHLSL
        }
        Pass
        {
            Name "CandidateAgainstOriginalFourTaps"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Check
            // Actual Runtime Role4 module and current TileOffsetSize/ShadowState ABI.
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineRole4.hlsl"
            float4 _ProbePosition,_ProbeNormal,_ProbeOriginalTaps[4];
            float _ProbeMode,_ProbeDomainValid;
            float4 Check(float4 position:SV_Position):SV_Target
            {
                if(_ProbeMode>2.5)return EndfieldOutlineRole4Coordinates(_ProbePosition.xyz,_ProbeNormal.xyz);
                if(_ProbeMode>1.5)
                    return float4(_EndfieldOutlineRoleDepthAtlas.Load(int3(2,2,0)),EndfieldOutlineRole4Compare(float2(.5,.5),.5),0,1);
                float raw;
                if(_ProbeMode<.5)raw=EndfieldOutlineRole4Raw(_ProbePosition.xyz,_ProbeNormal.xyz);
                else if(_ProbeDomainValid<.5)raw=1;
                else
                {
                    // UV/depth are evaluated by exact original DXBC offline.
                    // Same-device hardware comparisons are not approximated
                    // by CPU bilinear PCF or Fur/Gather helper reuse.
                    raw=EndfieldOutlineRole4Compare(_ProbeOriginalTaps[0].xy,_ProbeOriginalTaps[0].w)
                        +EndfieldOutlineRole4Compare(_ProbeOriginalTaps[1].xy,_ProbeOriginalTaps[1].w);
                    raw+=EndfieldOutlineRole4Compare(_ProbeOriginalTaps[2].xy,_ProbeOriginalTaps[2].w);
                    raw+=EndfieldOutlineRole4Compare(_ProbeOriginalTaps[3].xy,_ProbeOriginalTaps[3].w);
                    raw*=.25;
                }
                float strengthened;
                if(_ProbeMode<.5)strengthened=EndfieldOutlineRole4Strengthened(raw);
                else
                {
                    // Independent verbatim source613/614, not a call back
                    // through the candidate strength helper under test.
                    precise float delta=raw+asfloat(0xbf800000u);
                    strengthened=mad(_EndfieldOutlineRoleStrength,delta,asfloat(0x3f800000u));
                }
                return float4(raw,strengthened,abs(raw-round(raw*255.0)/255.0),1);
            }
            ENDHLSL
        }
    }
}
