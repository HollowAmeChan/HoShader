Shader "Hidden/HoShader/Endfield/Tests/FurMaterialProbe"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #define _CHARACTER_FUR 1
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldFur.hlsl"
            float4 _ProbeBaseUVLayer, _ProbeNormal, _ProbeView, _ProbePosition, _ProbeAlbedo;
            float _ProbeMode;
            float4 Vertex(uint vertex : SV_VertexID) : SV_Position
            {
                return GetFullScreenTriangleVertexPosition(vertex);
            }
            float4 Fragment(float4 position : SV_Position) : SV_Target
            {
                float layer = _ProbeBaseUVLayer.z;
                if (_ProbeMode < .5)
                    return float4(EndfieldFurCoverage(_ProbeBaseUVLayer.xy, layer, _ProbeNormal.xyz, _ProbeView.xyz),
                        EndfieldFurCutoff(layer), 0, 1);
                if (_ProbeMode < 1.5)
                    return EndfieldFurColor(float4(_ProbeAlbedo.rgb,1), layer, _ProbeBaseUVLayer.xy);
                return float4(EndfieldFurExpand(_ProbePosition.xyz, _ProbeNormal.xyz, _ProbeBaseUVLayer.xy, layer), 1);
            }
            ENDHLSL
        }
    }
}
