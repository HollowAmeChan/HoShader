Shader "Hidden/HoShader/Endfield/Tests/OutlinePunctualContribution"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_local_fragment _ ENDFIELD_OUTLINE_PUNCTUAL_PRODUCTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "EndfieldOutlinePunctualContributionCandidate.hlsl"
            #if defined(ENDFIELD_OUTLINE_PUNCTUAL_PRODUCTION)
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineLighting.hlsl"
            #endif
            float4 _LightColor,_Npr,_MainDiffuse,_NativeDiffuse,_NativeShadow,_Prior,_OriginalRawContribution;
            float _NprType,_Attenuation,_Visibility,_CastShadow,_NoL,_AlphaFactor,_Mode;
            float4 Vertex(uint vertex:SV_VertexID):SV_Position
            {return GetFullScreenTriangleVertexPosition(vertex);}
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                EndfieldPunctualLight light;
                light.direction=float3(1,0,0);light.color=_LightColor.xyz;light.attenuation=_Attenuation;
                light.shadow=_Visibility;light.specularMultiplier=0;light.npr=_Npr;
                EndfieldOutlinePunctualContributionCandidate value=EndfieldOutlinePunctualContributionEvaluateCandidate(
                    light,(uint)_NprType,_NoL,_CastShadow,_MainDiffuse.xyz,_NativeDiffuse.xyz,_NativeShadow.xyz,_AlphaFactor,_Prior.xyz);
                if(_Mode<.5)return float4(value.contribution,value.gate);
                if(_Mode<1.5)
                {
                    #if defined(ENDFIELD_OUTLINE_PUNCTUAL_PRODUCTION)
                    // Explicit arithmetic API cutpoints, not a scene frame:
                    // two unit vectors give exactly the supplied original NoL.
                    EndfieldOutlineAkeFrame frame=(EndfieldOutlineAkeFrame)0;
                    frame.paletteRadialWS=float3(0,0,1);
                    frame.hasSourceCarrier=true;frame.hasSourcePaletteRadial=true;
                    frame.hasSourceRawInterpolatedVSNormal=true;frame.hasSourceNormalizedBiasNormal=true;frame.hasSourceView=true;
                    light.direction=float3(sqrt(max(0.0,1.0-_NoL*_NoL)),0,_NoL);
                    EndfieldOutlineAkeMain main=(EndfieldOutlineAkeMain)0;
                    main.nativeDiffuseColor=_NativeDiffuse.xyz;main.nativeShadowColor=_NativeShadow.xyz;
                    main.illumination.diffuseColor=_MainDiffuse.xyz;
                    main.castShadow=_CastShadow;main.alphaPremultiply=_AlphaFactor;
                    float3 accumulated=_Prior.xyz;
                    bool applied=EndfieldOutlineAkeApplyPunctual(light,(uint)_NprType,
                        frame,main,_Visibility,true,accumulated);
                    return float4(accumulated,applied?1.0:0.0);
                    #else
                    return float4(value.accumulated,1);
                    #endif
                }
                if(_Mode<2.5)return float4(value.adjustedColor,0);
                if(_Mode<3.5)return float4(mad(_OriginalRawContribution.xyz,_AlphaFactor,_Prior.xyz),1);
                // Diagnostic counterfactual: forbid contraction of the
                // intermediate product. It is not the proposed patch path.
                precise float3 roundedProduct=_OriginalRawContribution.xyz*_AlphaFactor;
                precise float3 separatelyRounded=roundedProduct+_Prior.xyz;
                return float4(separatelyRounded,1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
