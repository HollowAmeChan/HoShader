// Adapted from Unity's 6000.3.15f1 built-in Skybox/6 Sided. See Unity-Skybox-LICENSE.md.
Shader "HoShader/Environment 6 Sided Sky"
{
    Properties
    {
        [Title(Environment_URP Six Sided Sky)]
        [Main(SkySixSidedSkyAppearance, _, off, off)] _GUI_SkySixSidedSkyAppearance("Appearance", Float) = 0
        [Sub(SkySixSidedSkyAppearance)] _Tint("Tint Color", Color) = (0.5, 0.5, 0.5, 0.5)
        [Sub(SkySixSidedSkyAppearance)] [Gamma] _Exposure("Exposure", Range(0, 8)) = 1
        [Sub(SkySixSidedSkyAppearance)] _Rotation("Rotation", Range(0, 360)) = 0
        [Tex(SkySixSidedSkyAppearance)] [NoScaleOffset] _FrontTex("Front (HDR)", 2D) = "grey" {}
        [Tex(SkySixSidedSkyAppearance)] [NoScaleOffset] _BackTex("Back (HDR)", 2D) = "grey" {}
        [Tex(SkySixSidedSkyAppearance)] [NoScaleOffset] _LeftTex("Left (HDR)", 2D) = "grey" {}
        [Tex(SkySixSidedSkyAppearance)] [NoScaleOffset] _RightTex("Right (HDR)", 2D) = "grey" {}
        [Tex(SkySixSidedSkyAppearance)] [NoScaleOffset] _UpTex("Up (HDR)", 2D) = "grey" {}
        [Tex(SkySixSidedSkyAppearance)] [NoScaleOffset] _DownTex("Down (HDR)", 2D) = "grey" {}

    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "EnvironmentSkybox.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half4 _FrontTex_HDR;
            half4 _BackTex_HDR;
            half4 _LeftTex_HDR;
            half4 _RightTex_HDR;
            half4 _UpTex_HDR;
            half4 _DownTex_HDR;
            half _Exposure;
            float _Rotation;
        CBUFFER_END

        TEXTURE2D(_FrontTex); SAMPLER(sampler_FrontTex);
        TEXTURE2D(_BackTex); SAMPLER(sampler_BackTex);
        TEXTURE2D(_LeftTex); SAMPLER(sampler_LeftTex);
        TEXTURE2D(_RightTex); SAMPLER(sampler_RightTex);
        TEXTURE2D(_UpTex); SAMPLER(sampler_UpTex);
        TEXTURE2D(_DownTex); SAMPLER(sampler_DownTex);

        struct SkyFaceAttributes
        {
            float3 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct SkyFaceVaryings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        SkyFaceVaryings SkyFaceVertex(SkyFaceAttributes input)
        {
            SkyFaceVaryings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionCS = GetEnvironmentSkyboxPosition(input.positionOS, _Rotation);
            output.uv = input.uv;
            return output;
        }

        half4 ShadeSkyFace(SkyFaceVaryings input, TEXTURE2D_PARAM(face, faceSampler), half4 hdr)
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half4 texel = SAMPLE_TEXTURE2D(face, faceSampler, input.uv);
            return ShadeEnvironmentSkybox(texel, hdr, _Tint.rgb, _Exposure);
        }
        ENDHLSL

        // Unity DrawSkybox assigns its six faces to these passes in this order.
        Pass
        {
            Name "Front"
            HLSLPROGRAM
            #pragma vertex SkyFaceVertex
            #pragma fragment SkyFaceFragment
            half4 SkyFaceFragment(SkyFaceVaryings input) : SV_Target
            {
                return ShadeSkyFace(input, TEXTURE2D_ARGS(_FrontTex, sampler_FrontTex), _FrontTex_HDR);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Back"
            HLSLPROGRAM
            #pragma vertex SkyFaceVertex
            #pragma fragment SkyFaceFragment
            half4 SkyFaceFragment(SkyFaceVaryings input) : SV_Target
            {
                return ShadeSkyFace(input, TEXTURE2D_ARGS(_BackTex, sampler_BackTex), _BackTex_HDR);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Left"
            HLSLPROGRAM
            #pragma vertex SkyFaceVertex
            #pragma fragment SkyFaceFragment
            half4 SkyFaceFragment(SkyFaceVaryings input) : SV_Target
            {
                return ShadeSkyFace(input, TEXTURE2D_ARGS(_LeftTex, sampler_LeftTex), _LeftTex_HDR);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Right"
            HLSLPROGRAM
            #pragma vertex SkyFaceVertex
            #pragma fragment SkyFaceFragment
            half4 SkyFaceFragment(SkyFaceVaryings input) : SV_Target
            {
                return ShadeSkyFace(input, TEXTURE2D_ARGS(_RightTex, sampler_RightTex), _RightTex_HDR);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Up"
            HLSLPROGRAM
            #pragma vertex SkyFaceVertex
            #pragma fragment SkyFaceFragment
            half4 SkyFaceFragment(SkyFaceVaryings input) : SV_Target
            {
                return ShadeSkyFace(input, TEXTURE2D_ARGS(_UpTex, sampler_UpTex), _UpTex_HDR);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Down"
            HLSLPROGRAM
            #pragma vertex SkyFaceVertex
            #pragma fragment SkyFaceFragment
            half4 SkyFaceFragment(SkyFaceVaryings input) : SV_Target
            {
                return ShadeSkyFace(input, TEXTURE2D_ARGS(_DownTex, sampler_DownTex), _DownTex_HDR);
            }
            ENDHLSL
        }
    }

    CustomEditor "HoShader.EnvironmentURP.Editor.EnvironmentSkyShaderGUI"
}
