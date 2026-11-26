Shader "HoProbe/Shadow Ramp Core" {
 Properties {
 [Main(GShadow, _, on, off)] _GUI_Shadow("Shadow",Float)=1
 [ShadowRamp(GShadow, RGBA, Endpoints, Test)] [NoScaleOffset] _Shadow("Shadow",2D)="white"{}
 [ShadowRamp(GShadow, RGBA, Centers, Test)] [NoScaleOffset] _Legacy("Legacy",2D)="white"{}
 [Ramp(GShadow)] [NoScaleOffset] _Png("Original PNG",2D)="white"{}
 [HideInInspector] _CurveValue("Provider Curve",Float)=.25
 [HideInInspector] _CurveAuthority("Provider Authority",Float)=0
 }
 SubShader { Pass { CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float4 vert(float4 v:POSITION):SV_POSITION{return UnityObjectToClipPos(v);}
 float4 frag():SV_Target{return 1;}
 ENDCG } }
 CustomEditor "LWGUI.LWGUI"
}
