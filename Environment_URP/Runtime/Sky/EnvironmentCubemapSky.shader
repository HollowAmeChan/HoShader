// Adapted from Unity's 6000.3.15f1 built-in Skybox/Cubemap. See Unity-Skybox-LICENSE.md.
Shader "HoShader/Environment Cubemap Sky"
{
    Properties
    {
        [Title(Environment_URP Cubemap Sky)]
        [Main(SkyCubemapSkyAppearance, _, off, off)] _GUI_SkyCubemapSkyAppearance("Appearance", Float) = 0
        [Sub(SkyCubemapSkyAppearance)] _Tint("Tint Color", Color) = (0.5, 0.5, 0.5, 0.5)
        [Sub(SkyCubemapSkyAppearance)] [Gamma] _Exposure("Exposure", Range(0, 8)) = 1
        [Sub(SkyCubemapSkyAppearance)] _Rotation("Rotation", Range(0, 360)) = 0
        [Tex(SkyCubemapSkyAppearance)] [NoScaleOffset] _Tex("Cubemap (HDR)", Cube) = "grey" {}

    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "CubemapSky"

            HLSLPROGRAM
            #pragma vertex CubemapSkyVertex
            #pragma fragment CubemapSkyFragment
            #include "EnvironmentSkybox.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _Tex_HDR;
                half _Exposure;
                float _Rotation;
            CBUFFER_END

            TEXTURECUBE(_Tex);
            SAMPLER(sampler_Tex);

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

            Varyings CubemapSkyVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetEnvironmentSkyboxPosition(input.positionOS, _Rotation);
                output.direction = input.positionOS;
                return output;
            }

            half4 CubemapSkyFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 texel = SAMPLE_TEXTURECUBE(_Tex, sampler_Tex, input.direction);
                return ShadeEnvironmentSkybox(texel, _Tex_HDR, _Tint.rgb, _Exposure);
            }
            ENDHLSL
        }
    }

    FallBack Off
    CustomEditor "HoShader.EnvironmentURP.Editor.EnvironmentSkyShaderGUI"
}
