Shader "Hidden/HoShader/Tests/ClipboardState"
{
 Properties {
  _IntA("Integer A", Integer) = 0
  _IntB("Integer B", Integer) = 0
  _Scalar("Scalar", Float) = 0
  _TintA("Tint A", Color) = (1,1,1,1)
  _TintB("Tint B", Color) = (1,1,1,1)
  _Map2D("Map 2D", 2D) = "white" {}
  _MapCube("Map Cube", Cube) = "" {}
 }
 SubShader { Pass { HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 float4 Vert(float4 position:POSITION):SV_POSITION { return position; }
 float4 Frag():SV_Target { return 1; }
 ENDHLSL } }
 CustomEditor "LWGUI.LWGUI"
}
