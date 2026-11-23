Shader "Hidden/HoShader/Endfield/Tests/FurRole9"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 Vertex(uint vertex : SV_VertexID) : SV_Position { return GetFullScreenTriangleVertexPosition(vertex); }
        ENDHLSL
        Pass
        {
            Name "FillPhysicalD16"
            Cull Off ZWrite On ZTest Always ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fill
            float _ProbePattern;
            float Fill(float4 p : SV_Position) : SV_Depth
            {
                if (_ProbePattern < .5) return 0;
                if (_ProbePattern < 1.5) return 1;
                uint2 pixel = uint2(p.xy);
                return ((pixel.x*13u + pixel.y*7u) % 5u + 1u) * .125;
            }
            ENDHLSL
        }
        Pass
        {
            Name "CompareProductionWithOriginalTaps"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Check
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldCharacterFurRoleShadow.hlsl"
            float4 _ProbePosition, _ProbeNormal, _ProbeOriginalTaps[9];
            float _ProbeMode, _ProbeDomainValid;
            float4 Check(float4 p : SV_Position) : SV_Target
            {
                if (_ProbeMode > 1.5)
                    return float4(_EndfieldFurRoleDepthAtlas.Load(int3(2,2,0)), EndfieldFurRoleCompare(float2(.5,.5),.5),0,1);
                float raw;
                if (_ProbeMode < .5)
                    raw = EndfieldCurrentFurRoleVisibility(_ProbePosition.xyz, _ProbeNormal.xyz);
                else if (_ProbeDomainValid < .5) raw = 1;
                else
                {
                    // Original sample order: s10*w10 first, then MAD s00,
                    // then the remaining seven samples in source order.
                    raw = EndfieldFurRoleCompare(_ProbeOriginalTaps[1].xy,_ProbeOriginalTaps[1].w) * _ProbeOriginalTaps[1].z;
                    raw = mad(_ProbeOriginalTaps[0].z,EndfieldFurRoleCompare(_ProbeOriginalTaps[0].xy,_ProbeOriginalTaps[0].w),raw);
                    [unroll] for (uint i=2;i<9;i++)
                        raw=mad(_ProbeOriginalTaps[i].z,EndfieldFurRoleCompare(_ProbeOriginalTaps[i].xy,_ProbeOriginalTaps[i].w),raw);
                    raw=min(raw,1.0);
                }
                float strengthened = _ProbeMode < .5
                    ? EndfieldFurRoleStrengthened(_ProbePosition.xyz,_ProbeNormal.xyz,uint2(0,0))
                    : mad(_EndfieldFurRoleStrength,raw-1,1);
                return float4(raw,strengthened,abs(raw-round(raw*255.0)/255.0),1);
            }
            ENDHLSL
        }
    }
}
