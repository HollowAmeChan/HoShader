Shader "Hidden/HoShader/Endfield/R10SamplingChecks"
{
 Properties{_Input("Input",2D)="white"{} _Value("Value",Vector)=(.19,.47,.83,.7) _ReadMode("Mode",Float)=0}
 SubShader{
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  Texture2D<float4> _Input;float4 _Value;float _ReadMode;
  float4 Vertex(uint id:SV_VertexID):SV_Position{return GetFullScreenTriangleVertexPosition(id);}
  float4 Write(float4 p:SV_Position):SV_Target{return _Value;}
  float4 Read(float4 p:SV_Position):SV_Target{return _ReadMode<.5?_Input.Load(int3(0,0,0)):_Input.SampleLevel(sampler_PointClamp,float2(.5,.5),0);}
  ENDHLSL
  Pass{Cull Off ZTest Always ZWrite Off Blend Off HLSLPROGRAM
   #pragma target 5.0
   #pragma only_renderers d3d11
   #pragma vertex Vertex
   #pragma fragment Write
  ENDHLSL}
  Pass{Cull Off ZTest Always ZWrite Off Blend Off HLSLPROGRAM
   #pragma target 5.0
   #pragma only_renderers d3d11
   #pragma vertex Vertex
   #pragma fragment Read
  ENDHLSL}
 }
}
