Shader "Hidden/HoShader/Endfield/Research/WallPackedUploadProductionIncludeV1c"
{
 SubShader { Pass {
 Cull Off ZWrite Off ZTest Always Blend Off
 HLSLPROGRAM
 #pragma target 5.0
 #pragma only_renderers d3d11
 #pragma vertex PackedVertex
 #pragma fragment PackedFragment
 StructuredBuffer<uint> _PackedWords;
 int _PackedKind;
 float4 PackedVertex(uint id:SV_VertexID):SV_Position { return float4(float2((id<<1)&2,id&2)*2.0-1.0,0.0,1.0); }
 float4 PackedFragment(float4 position:SV_Position):SV_Target0 {
 uint2 pixel=(uint2)position.xy;uint packed=_PackedWords[pixel.y*2560u+pixel.x];
 if(_PackedKind==0)return float4(f16tof32((packed&2047u)<<4),f16tof32(((packed>>11)&2047u)<<4),f16tof32((packed>>22)<<5),1.0);
 return float4(float(packed&1023u)/1023.0,float((packed>>10)&1023u)/1023.0,float((packed>>20)&1023u)/1023.0,float(packed>>30)/3.0);
 }
 ENDHLSL
 } }
 Fallback Off
}
