Shader "Hidden/HoShader/ShadowRampEditabilityFixture"
{
    Properties
    {
        [Main(GRamp, _, off, off)] _Group ("Ramp", Float) = 1
        [EditableCopyFixture(GRamp)] _Ramp ("Shadow Ramp", 2D) = "white" {}
    }
    SubShader { Pass { HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        float4 vert(float4 p:POSITION):SV_POSITION { return p; }
        float4 frag():SV_Target { return 1; }
        ENDHLSL
    } }
    CustomEditor "LWGUI.LWGUI"
}
