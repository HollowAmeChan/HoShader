Shader "Hidden/HoShader/Endfield/Research/WallSeedProductionIncludeV1c"
{
 Properties { _SeedStencil("Exact source stencil",Integer)=0 }
 SubShader { Pass {
 Cull Off ZTest Always ZWrite On Blend Off
 Stencil { Ref [_SeedStencil] ReadMask 255 WriteMask 255 Comp Always Pass Replace Fail Keep ZFail Keep }
 HLSLPROGRAM
 #pragma target 5.0
 #pragma only_renderers d3d11
 #pragma vertex SeedVertex
 #pragma fragment SeedFragment
 StructuredBuffer<uint> _SeedDepthWords;
 StructuredBuffer<uint> _SeedStencilWords;
 int _SeedWidth;
 int _SeedStencil;
 float4 SeedVertex(uint id : SV_VertexID) : SV_Position { float2 uv=float2((id<<1)&2,id&2);return float4(uv*2-1,0,1); }
 struct SeedDiagnosticOutput { uint rawDepth : SV_Target; float depth : SV_Depth; };
 SeedDiagnosticOutput SeedFragment(float4 p : SV_Position) { uint i=(uint)p.y*(uint)_SeedWidth+(uint)p.x;if(_SeedStencilWords[i]!=(uint)_SeedStencil)discard;SeedDiagnosticOutput result;result.rawDepth=_SeedDepthWords[i];result.depth=asfloat(_SeedDepthWords[i]);return result; }
 ENDHLSL
 } }
}
