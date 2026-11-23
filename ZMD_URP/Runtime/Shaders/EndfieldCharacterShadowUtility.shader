Shader "Hidden/HoShader/Endfield/CharacterShadowUtility"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "DepthAtlasBridge"
            Cull Off ZWrite Off ZTest Always Blend Off ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VS
            #pragma fragment PS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            Texture2D<float> _EndfieldShadowAtlasDepth;
            float4 VS(uint id:SV_VertexID):SV_Position
            {float2 uv=float2((id<<1)&2,id&2);return float4(uv*float2(2,-2)+float2(-1,1),0,1);}
            float PS(float4 position:SV_Position):SV_Target
            {return _EndfieldShadowAtlasDepth.Load(int3(uint2(position.xy),0));}
            ENDHLSL
        }
        Pass
        {
            Name "CurrentSpotVisibility"
            Cull Off ZWrite Off ZTest Always Blend Off ColorMask R
            Stencil { Ref 4 ReadMask 7 Comp Equal Pass Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldRoleResolveVS
            #pragma fragment SpotPS
            #include "EndfieldNativeRoleShadowResolve.hlsl"
            float4x4 _EndfieldSpotWorldToShadow;
            float4 _EndfieldSpotPositionBias, _EndfieldSpotAtlasInfo;
            float4 _EndfieldSpotBiasFade, _EndfieldSpotTile;
            #include "EndfieldCharacterSpotShadowFilter.hlsl"
            float SpotPS(float4 position:SV_Position):SV_Target
            {
                uint2 pixel=uint2(position.xy);
                precise float3 world=EFRR_WorldPosition(pixel);
                precise float3 normal=EFRR_DecodeNormal(_EFRR_Normal.Load(int3(pixel,0)).xy);
                return EndfieldCurrentSpotVisibility(world,normal,_EndfieldSpotWorldToShadow,
                    _EndfieldSpotPositionBias,_EndfieldSpotAtlasInfo,_EndfieldSpotBiasFade,_EndfieldSpotTile);
            }
            ENDHLSL
        }
        Pass
        {
            Name "HairTStrengthenedRoleBackground"
            Cull Off ZWrite Off ZTest Always Blend Off ColorMask RG
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VS
            #pragma fragment PS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            Texture2D<float2> _EndfieldOpaqueRoleMask;
            float _EndfieldCharacterDirectionalStrength;
            float4 VS(uint id:SV_VertexID):SV_Position
            {float2 uv=float2((id<<1)&2,id&2);return float4(uv*float2(2,-2)+float2(-1,1),0,1);}
            float2 PS(float4 position:SV_Position):SV_Target
            {float2 raw=_EndfieldOpaqueRoleMask.Load(int3(uint2(position.xy),0));return float2(raw.x,mad(_EndfieldCharacterDirectionalStrength,raw.y-1,1));}
            ENDHLSL
        }
        Pass
        {
            Name "PunctualComparisonDirectionProbe"
            Cull Off ZWrite Off ZTest Always Blend Off ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex VS
            #pragma fragment PS
            Texture2D<float> _EndfieldSpotDepthAtlas;
            SamplerComparisonState sampler_LinearClampCompare;
            float4 VS(uint id:SV_VertexID):SV_Position
            {float2 uv=float2((id<<1)&2,id&2);return float4(uv*float2(2,-2)+float2(-1,1),0,1);}
            float PS(float4 position:SV_Position):SV_Target
            {
                // Both source tiles are in atlas column0; this coordinate is
                // guaranteed clear. Expected actual physical [depth,cmp]=[0,1].
                if(position.x<1)return _EndfieldSpotDepthAtlas.Load(int3(5529,3686,0));
                return _EndfieldSpotDepthAtlas.SampleCmpLevelZero(sampler_LinearClampCompare,float2(.9,.9),.5);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
