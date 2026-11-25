Shader "Hidden/HoShader/Endfield/Tests/OutlineWallGeometry"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ProductionWallVertexCutpoints"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineWallGeometry.hlsl"

            StructuredBuffer<float3> _ProbePositions;
            float4x4 _ProbeObjectToSource, _ProbeProjection;
            float3 _ProbeSourceCamera;
            float _ProbeVertexCameraOffset, _ProbeInstanceCameraGate, _ProbeCount;
            struct Varyings
            {
                float4 positionCS : SV_Position;
                nointerpolation float3 relative : TEXCOORD0;
                nointerpolation float3 radialOffset : TEXCOORD1;
                nointerpolation float4 preJitterClip : TEXCOORD2;
            };
            Varyings Vertex(uint id : SV_VertexID)
            {
                Varyings o;
                // Each point writes one independent pixel. The production
                // clip is a payload, so behind-camera source vertices survive.
                o.positionCS = float4(((float(id) + .5) / _ProbeCount) * 2.0 - 1.0, 0, 0, 1);
                EndfieldOutlineWallResult wall = EndfieldOutlineWallPosition(_ProbePositions[id],
                    _ProbeObjectToSource, _ProbeSourceCamera, _ProbeVertexCameraOffset, _ProbeInstanceCameraGate);
                o.relative = wall.relativePosition;
                o.radialOffset = wall.radialOffset;
                o.preJitterClip = EndfieldOutlineWallProject(wall.relativePosition, _ProbeProjection);
                return o;
            }
            struct Output
            {
                float4 relative : SV_Target0;
                float4 radialOffset : SV_Target1;
                float4 preJitterClip : SV_Target2;
            };
            Output Fragment(Varyings input)
            {
                Output o;
                o.relative = float4(input.relative, 0);
                o.radialOffset = float4(input.radialOffset, 0);
                o.preJitterClip = input.preJitterClip;
                return o;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
