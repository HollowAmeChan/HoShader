Shader "Hidden/HoShader/Endfield/Tests/OutlineSpotProduction"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 Vertex(uint id:SV_VertexID):SV_Position{return GetFullScreenTriangleVertexPosition(id);}
        float4 _EndfieldOutlineShadowState;
        float4 _ProbePosition,_ProbeNormal,_ProbeLightPosition,_ProbeBiasFade,_ProbeTile,_ProbeAtlasInfo,_ProbeBiasedWorld;
        float4x4 _ProbeReceiver;
        float4 _ProbeOriginalTaps[9],_ProbeOriginalShadow,_ProbeOriginalClip;
        float _ProbeMode,_ProbeDomainValid,_ProbePattern,_ProbeStableSlice,_ProbeNprType,_ProbePackedType;
        ENDHLSL
        Pass
        {
            Name "FillPhysicalD16"
            Cull Off ZWrite On ZTest Always ColorMask 0
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fill
            float Fill(float4 position:SV_Position):SV_Depth
            {
                if(_ProbePattern<.5)return 0;
                if(_ProbePattern<1.5)return 1;
                uint2 p=uint2(position.xy);
                return ((p.x*13u+p.y*7u)%5u+1u)*.125;
            }
            ENDHLSL
        }
        Pass
        {
            Name "UnmodifiedRuntimeAndOriginalReference"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Check
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineSpot.hlsl"
            float4 Check(float4 position:SV_Position):SV_Target
            {
                if(_ProbeMode>4.5)
                {
                    float visibility;
                    bool resolved=EndfieldOutlineTryRequestedSpot(false,(uint)_ProbeStableSlice,
                        _ProbePosition.xyz,true,_ProbeNormal.xyz,true,visibility);
                    return float4(resolved?1:0,visibility,0,1);
                }
                if(_ProbeMode>3.5)
                {
                    float visibility;
                    bool resolved=EndfieldOutlineSpotVisibility(_ProbeStableSlice,(uint)_ProbeNprType,_ProbePackedType,
                        _ProbePosition.xyz,_ProbeNormal.xyz,visibility);
                    return float4(resolved?1:0,visibility,0,1);
                }
                if(_ProbeMode>2.5)
                    return float4(_EndfieldOutlineSpotDepthAtlas.Load(int3(2,2,0)),EndfieldOutlineSpotCompare(float2(.5,.5),.5),0,1);
                // A real public Runtime projection function, not a duplicated formula.
                if(_ProbeMode>1.5)return EndfieldOutlineSpotProject(_ProbeBiasedWorld.xyz,_ProbeReceiver);
                if(_ProbeMode<.5)
                    return float4(EndfieldOutlineSpotKernel(_ProbePosition.xyz,_ProbeNormal.xyz,_ProbeReceiver,
                        _ProbeLightPosition,_ProbeAtlasInfo,_ProbeBiasFade,_ProbeTile),0,0,1);
                if(_ProbeDomainValid<.5)return float4(1,0,0,1);
                // Exact source-tap UV/depth/weights are independently interpreted
                // offline. The SAME physical D16 is sampled by the real GPU.
                precise float raw=EndfieldOutlineSpotCompare(_ProbeOriginalTaps[1].xy,_ProbeOriginalTaps[1].w)*_ProbeOriginalTaps[1].z;
                raw=mad(_ProbeOriginalTaps[0].z,EndfieldOutlineSpotCompare(_ProbeOriginalTaps[0].xy,_ProbeOriginalTaps[0].w),raw);
                [unroll]for(uint tap=2u;tap<9u;tap++)
                    raw=mad(_ProbeOriginalTaps[tap].z,EndfieldOutlineSpotCompare(_ProbeOriginalTaps[tap].xy,_ProbeOriginalTaps[tap].w),raw);
                // Independent original fade/strength instructions, not a call to
                // the Runtime helper under test. Spot predicate is source-proven true.
                precise float2 edge=min(_ProbeOriginalShadow.xy,1-_ProbeOriginalShadow.xy);
                precise float fade=(_ProbeBiasFade.z-_ProbeOriginalClip.w)*.25;
                fade=min(fade,min(edge.x,edge.y));fade=saturate(fade*20);
                precise float polynomial=mad(fade,-2,3);
                precise float strength=min((fade*fade)*polynomial,_ProbeBiasFade.w);
                return float4(mad(strength,raw-1,1),raw,strength,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ObserveRuntimeTapAndScalarCutpoints"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Observe
            RWStructuredBuffer<float4> _ProbeSpotTaps:register(u1);
            static uint _ProbeSpotCursor;
            static float _ProbeSpotFiltered,_ProbeSpotStrength;
            // Mechanically generated from this SAME Runtime source. Only tap
            // stores and scalar observations are inserted. C# reverses every
            // insertion and requires exact source-text and original SHA identity.
            #include "EndfieldOutlineSpotInstrumented.hlsl"
            float4 Observe(float4 position:SV_Position):SV_Target
            {
                _ProbeSpotCursor=0;_ProbeSpotFiltered=0;_ProbeSpotStrength=0;
                float visibility=EndfieldOutlineSpotKernel(_ProbePosition.xyz,_ProbeNormal.xyz,_ProbeReceiver,
                    _ProbeLightPosition,_ProbeAtlasInfo,_ProbeBiasFade,_ProbeTile);
                _ProbeSpotTaps[9]=float4(_ProbeSpotCursor,visibility,_ProbeSpotFiltered,_ProbeSpotStrength);
                return float4(visibility,_ProbeSpotFiltered,_ProbeSpotStrength,_ProbeSpotCursor);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
