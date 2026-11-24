Shader "Hidden/HoShader/Endfield/Tests/EyePreGBStencil"
{
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline"}
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  float4 Vertex(uint id:SV_VertexID):SV_Position{return GetFullScreenTriangleVertexPosition(id);}
  float4 Fragment(float4 position:SV_Position):SV_Target{return 1;}
  ENDHLSL
  Pass
  {
   Cull Off ZWrite Off ZTest Always Blend Off
   Stencil {Ref 20 ReadMask 20 WriteMask 0 Comp Equal Pass Keep}
   HLSLPROGRAM
   #pragma vertex Vertex
   #pragma fragment Fragment
   ENDHLSL
  }
  Pass
  {
   Cull Off ZWrite Off ZTest Always Blend Off
   Stencil {Ref 16 ReadMask 16 WriteMask 0 Comp Equal Pass Keep}
   HLSLPROGRAM
   #pragma vertex Vertex
   #pragma fragment Fragment
   ENDHLSL
  }
  Pass
  {
   Cull Off ZWrite Off ZTest Always Blend Off
   Stencil {Ref 4 ReadMask 4 WriteMask 0 Comp Equal Pass Keep}
   HLSLPROGRAM
   #pragma vertex Vertex
   #pragma fragment Fragment
   ENDHLSL
  }
 }
 Fallback Off
}
