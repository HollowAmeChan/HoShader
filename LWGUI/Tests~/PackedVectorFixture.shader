Shader "HoProbe/Packed Vector" {
 Properties {
 [Main(GPacked, _, on, off)] _GUI_Packed("Packed",Float)=0
 [PackedVector(GPacked, Hue, Neg1, 1, Saturation, 0, 2, Value, 0, 2, Gamma, 0.01, 3)] _Four("HSVG",Vector)=(0,1,1,1)
 [PackedVector(GPacked, Start, 0, 1, Full, 0, 1)] _Two("Response",Vector)=(.02,.2,123,456)
 [PackedVector(GPacked, _, 0, 0, _, 0, 0, Rotation, Neg180, 180)] _Sparse("Sparse",Vector)=(9,8,7,6)
 }
 SubShader {Pass {CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float4 vert(float4 v:POSITION):SV_POSITION{return UnityObjectToClipPos(v);}
 float4 frag():SV_Target{return 1;}
 ENDCG}}
 CustomEditor "LWGUI.LWGUI"
}
