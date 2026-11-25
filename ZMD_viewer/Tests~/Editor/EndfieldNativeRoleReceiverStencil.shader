Shader "Hidden/HoShader/Endfield/ControlledRoleStencil"
{
 SubShader { Pass {
  Cull Off ZWrite Off ZTest Always ColorMask 0
  Stencil { Ref 4 ReadMask 255 WriteMask 7 Comp Always Pass Replace Fail Keep ZFail Keep }
  HLSLPROGRAM
  #pragma target 4.5
  #pragma only_renderers d3d11
  #pragma vertex VS
  #pragma fragment PS
  float4 VS(uint id:SV_VertexID):SV_Position {float2 uv=float2((id<<1u)&2u,id&2u);return float4(uv*float2(2,-2)+float2(-1,1),0,1);}
  float2 PS(float4 position:SV_Position):SV_Target0 {uint2 p=uint2(position.xy);clip((p.x+3u*p.y)%5u==0u?1.0:-1.0);return 0;}
  ENDHLSL
 } }
 Fallback Off
}
