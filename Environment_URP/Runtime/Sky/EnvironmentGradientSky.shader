Shader "HoShader/Environment Gradient Sky"
{
    Properties
    {
        [Title(Environment_URP Gradient Sky)]
        [Main(SkyGradientSkyAppearance, _, off, off)] _GUI_SkyGradientSkyAppearance("Appearance", Float) = 0
        [Sub(SkyGradientSkyAppearance)] _Top("Sky Top", Color) = (0.015, 0.02, 0.06, 1)
        [Sub(SkyGradientSkyAppearance)] _Bottom("Sky Bottom", Color) = (0.07, 0.08, 0.16, 1)
        [Sub(SkyGradientSkyAppearance)] _Exposure("Exposure", Float) = 1

    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "GradientSky"

            HLSLPROGRAM
            #pragma vertex GradientSkyVertex
            #pragma fragment GradientSkyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Top;
                float4 _Bottom;
                float _Exposure;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings GradientSkyVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.direction = input.positionOS;
                return output;
            }

            float4 GradientSkyFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float blend = smoothstep(-0.5, 0.75, normalize(input.direction).y);
                return float4(lerp(_Bottom.rgb, _Top.rgb, blend) * _Exposure, 1);
            }
            ENDHLSL
        }
    }

    CustomEditor "HoShader.EnvironmentURP.Editor.EnvironmentSkyShaderGUI"
}
