Shader "Hidden/HoShader/Endfield/Tests/OutlineLightingKernels"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "EndfieldOutlineLightingCandidate.hlsl"
            float4 _ProbeNormal, _ProbeView, _ProbeCameraBackward, _ProbeLightDirection;
            float4 _ProbeLightColor, _ProbePrelightRGB, _ProbePrior, _ProbeNpr;
            float _ProbeMode, _ProbeAttenuation, _ProbeEligibility, _ProbeAlpha;
            float4 Vertex(uint vertex : SV_VertexID) : SV_Position
            { return GetFullScreenTriangleVertexPosition(vertex); }
            float4 Fragment(float4 position : SV_Position) : SV_Target
            {
                if (_ProbeMode < .5)
                    return float4(EndfieldOutlineAkeViewGateCandidate(_ProbeNormal.xyz, _ProbeCameraBackward.xyz), 0, 0, 1);
                if (_ProbeMode < 1.5)
                {
                    // Explicit arithmetic cutpoints only. No source frame,
                    // carrier, palette, geometry or lighting producer is made.
                    EndfieldOutlineAkeFrameCandidate frame = (EndfieldOutlineAkeFrameCandidate)0;
                    frame.paletteRadialWS = _ProbeNormal.xyz;
                    frame.viewWS = _ProbeView.xyz;
                    frame.cameraBackwardWS = _ProbeCameraBackward.xyz;
                    EndfieldPunctualLight light;
                    light.direction = _ProbeLightDirection.xyz;
                    light.color = _ProbeLightColor.xyz;
                    light.attenuation = _ProbeAttenuation;
                    light.shadow = _ProbeEligibility;
                    light.specularMultiplier = 0;
                    light.npr = _ProbeNpr;
                    float edge = 1.0 - abs(dot(frame.viewWS, frame.paletteRadialWS));
                    float gate = EndfieldOutlineAkeRimWidthGateCandidate(edge, light.npr.x);
                    float3 contribution = EndfieldOutlineAkeNpr3Candidate(light, frame, _ProbePrelightRGB.xyz);
                    return float4(mad(contribution, _ProbeAlpha, _ProbePrior.xyz), gate);
                }
                if (_ProbeMode < 2.5)
                    return float4(EndfieldOutlineAkeNpr4Candidate(_ProbePrior.xyz,
                        _ProbeLightColor.xyz, _ProbeAttenuation, _ProbeNpr.x), 1);

                if (_ProbeMode > 3.5)
                {
                    EndfieldOutlineAkeFrameCandidate frame = (EndfieldOutlineAkeFrameCandidate)0;
                    frame.rawInterpolatedVSNormalWS = _ProbeNormal.xyz;
                    frame.hasSourceRawInterpolatedVSNormal = true;
                    bool valid = EndfieldOutlineAkeNormalizeBiasNormalCandidate(frame);
                    return float4(frame.sourceNormalizedBiasNormalWS, valid ? 1.0 : 0.0);
                }
                // Readiness negative control: missing source geometry and fog
                // never become a fabricated white normal/visibility/3D sample.
                EndfieldOutlineAkeFrameCandidate missingFrame = (EndfieldOutlineAkeFrameCandidate)0;
                EndfieldCharacterParams cp = (EndfieldCharacterParams)0;
                cp.cp1.y = 1.0;
                EndfieldIlluminationScene scene = (EndfieldIlluminationScene)0;
                EndfieldIlluminationEnvironment missingIV = (EndfieldIlluminationEnvironment)0;
                EndfieldOutlineAkeVisibilityCandidate missingVisibility = (EndfieldOutlineAkeVisibilityCandidate)0;
                EndfieldOutlineAkeMainCandidate main;
                bool mainReady = EndfieldOutlineAkeEvaluateMainCandidate(missingFrame, cp, scene,
                    missingIV, false, missingVisibility, 0, 0, 0, 0, main);
                EndfieldOutlineAkeGlobalFogCandidate missingFog = (EndfieldOutlineAkeGlobalFogCandidate)0;
                float4 finalColor;
                bool fogReady = EndfieldOutlineAkeFinalizeCandidate(0, 0, 1, cp, scene, missingFog, finalColor);
                return float4(mainReady ? 1.0 : 0.0, fogReady ? 1.0 : 0.0, 0, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
