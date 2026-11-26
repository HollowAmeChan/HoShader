Shader "Hidden/HoShader/Tests/LegacyEmissionNoFlag"
{
 Properties {
  _BaseMap("Base",2D)="white"{}
  _BaseColor("Tint",Color)=(1,1,1,1)
  _EmissionMap("Emission",2D)="white"{}
  [HDR] _EmissionColor("Emission Tint",Color)=(1,1,1,1)
 }
 SubShader {Pass {HLSLPROGRAM
 #pragma shader_feature_local _EMISSION
 #pragma vertex Vert
 #pragma fragment Frag
 float4 Vert(float4 position:POSITION):SV_POSITION{return position;}
 float4 Frag():SV_Target{return 1;}
 ENDHLSL}}
}
