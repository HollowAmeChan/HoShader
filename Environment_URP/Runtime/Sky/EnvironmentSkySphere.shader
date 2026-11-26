Shader "HoShader/Environment Sky Sphere"
{
    Properties
    {
        [Title(Environment_URP Sky Sphere)]
        [Main(SkySkySphereAppearance, _, off, off)] _GUI_SkySkySphereAppearance("Appearance", Float) = 0
        [Sub(SkySkySphereAppearance)] _Top("Zenith", Color) = (0.02, 0.03, 0.08, 1)
        [Sub(SkySkySphereAppearance)] _Horizon("Horizon", Color) = (0.1, 0.12, 0.2, 1)
        [Sub(SkySkySphereAppearance)] [HDR] _SunColor("Sun or Moon Color", Color) = (1, 1, 1, 1)
        [Sub(SkySkySphereAppearance)] _SunDirection("Sun or Moon Direction", Vector) = (0, 1, 0, 0)
        [Sub(SkySkySphereAppearance)] _SunSize("Disc Radius", Float) = 0.01
        [Sub(SkySkySphereAppearance)] _Stars("Stars", Range(0, 1)) = 1
        [Sub(SkySkySphereAppearance)] _HdrTex("HDR Sky", Cube) = "" {}
        [SubToggle(SkySkySphereAppearance, _)] _UseHdr("Use HDR Sky", Float) = 0
        [Sub(SkySkySphereAppearance)] _HdrExposure("HDR Exposure", Float) = 1
        [Sub(SkySkySphereAppearance)] _HdrRotation("HDR Rotation", Float) = 0

    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Cull Front
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "SkySphere"

            HLSLPROGRAM
            #pragma vertex SkySphereVertex
            #pragma fragment SkySphereFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Top;
                float4 _Horizon;
                float4 _SunColor;
                float4 _SunDirection;
                float _Stars;
                float _SunSize;
                float _UseHdr;
                float _HdrExposure;
                float _HdrRotation;
                float4 _HdrTex_HDR;
            CBUFFER_END

            TEXTURECUBE(_HdrTex);
            SAMPLER(sampler_HdrTex);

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

            Varyings SkySphereVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.direction = input.positionOS;
                return output;
            }

            float SkySphereStarHash(float3 coordinate)
            {
                coordinate = frac(coordinate * 0.1031);
                coordinate += dot(coordinate, coordinate.yzx + 33.33);
                return frac((coordinate.x + coordinate.y) * coordinate.z);
            }

            half4 SkySphereFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 direction = normalize(input.direction);

                if (_UseHdr > 0.5)
                {
                    float angle = radians(_HdrRotation);
                    float sine, cosine;
                    sincos(angle, sine, cosine);
                    float3 rotated = float3(cosine * direction.x - sine * direction.z,
                        direction.y, sine * direction.x + cosine * direction.z);
                    half4 texel = SAMPLE_TEXTURECUBE(_HdrTex, sampler_HdrTex, rotated);
                    return half4(DecodeHDREnvironment(texel, _HdrTex_HDR) * _HdrExposure, 1);
                }

                float3 color = lerp(_Horizon.rgb, _Top.rgb, smoothstep(-0.12, 0.8, direction.y));
                float2 uv = float2(atan2(direction.x, direction.z) * 0.15915494 + 0.5,
                    asin(direction.y) * 0.31830989 + 0.5);
                float2 cell = uv * float2(1800, 900);
                float hash = SkySphereStarHash(float3(floor(cell), 17));
                float starDistance = length(frac(cell) - 0.5);
                float antialias = max(length(fwidth(cell)), 0.1);
                float star = (1 - smoothstep(0.05, 0.05 + antialias * 0.5, starDistance)) * step(0.998, hash);
                color += star * _Stars * smoothstep(-0.03, 0.2, direction.y) * 0.9;

                float sunAngle = acos(clamp(dot(direction, normalize(_SunDirection.xyz)), -1, 1));
                float disc = 1 - smoothstep(_SunSize, _SunSize + max(fwidth(sunAngle), 0.0003), sunAngle);
                color += _SunColor.rgb * (disc + exp(-sunAngle * 24) * 0.04);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }

    CustomEditor "HoShader.EnvironmentURP.Editor.EnvironmentSkyShaderGUI"
}
