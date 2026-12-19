Shader "Hidden/HoUrpExtension/Tests/Reflection Receiver"
{
    Properties
    {
        _UseEnvironmentLighting ("Environment", Float) = 1
        _EnvironmentReflections ("Reflections", Float) = 1
        _EnvironmentReflectionStrength ("Strength", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "HoPlanarProbeReceiver"="1" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _HoPLRCaptureValid;
            float4 Vert(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }
            half4 Frag() : SV_Target { return half4(0, _HoPLRCaptureValid, 0, 1); }
            ENDHLSL
        }
    }
}
