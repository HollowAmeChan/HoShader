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
            Texture2D<float> _EndfieldSpotDepthAtlas;
            SamplerComparisonState sampler_LinearClampCompare;
            // Original punctual 5x5 tent reconstruction: nine bilinear hardware
            // comparisons. This is deliberately separate from role Gather16.
            float SpotCompare(float2 uv,float depth)
            {return _EndfieldSpotDepthAtlas.SampleCmpLevelZero(sampler_LinearClampCompare,uv,depth);}
            float SpotPS(float4 position:SV_Position):SV_Target
            {
                uint2 pixel=uint2(position.xy);
                precise float3 world=EFRR_WorldPosition(pixel);
                precise float3 normal=EFRR_DecodeNormal(_EFRR_Normal.Load(int3(pixel,0)).xy);
                precise float3 delta=world-_EndfieldSpotPositionBias.xyz;
                precise float inverseDistance=rsqrt(max(dot(delta,delta),1.1754943508222875e-38));
                world=mad(normal,_EndfieldSpotBiasFade.y*5.0,mad(-delta*inverseDistance,_EndfieldSpotBiasFade.x,world));
                precise float4 projected=mul(_EndfieldSpotWorldToShadow,float4(world,1));
                precise float3 shadow=projected.xyz/projected.w;
                if(any(shadow<=0)||any(shadow>=1)||isnan(shadow.z))return 1;
                precise float2 atlasUV=mad(shadow.xy,_EndfieldSpotTile.zw-_EndfieldSpotTile.xy,_EndfieldSpotTile.xy);
                precise float2 center=floor(mad(atlasUV,_EndfieldSpotAtlasInfo.zw,.5));
                precise float2 f=mad(atlasUV,_EndfieldSpotAtlasInfo.zw,-center);
                precise float2 a=f+.5,b=f+1,inv=1-f,neg=min(f,0),pos=max(f,0);
                precise float2 A=inv*.1599999964237213;
                precise float2 B=(mad(-pos,pos,b)+1)*.1599999964237213;
                precise float2 C=(a*a)*.07999999821186066;
                precise float2 D=(mad(-neg,neg,inv)+1)*.1599999964237213;
                precise float2 w2=C+b*.1599999964237213;
                precise float2 w0=A+mad(a*a,.5,-f)*.1599999964237213;
                precise float2 w1=B+D;
                precise float2 o0=(A/w0-2.5)*_EndfieldSpotAtlasInfo.xy;
                precise float2 o1=(B/w1-.5)*_EndfieldSpotAtlasInfo.xy;
                precise float2 o2=(C/w2+1.5)*_EndfieldSpotAtlasInfo.xy;
                precise float2 baseUV=center*_EndfieldSpotAtlasInfo.xy;
                precise float s00=SpotCompare(baseUV+float2(o0.x,o0.y),shadow.z);
                precise float s10=SpotCompare(baseUV+float2(o1.x,o0.y),shadow.z);
                precise float s20=SpotCompare(baseUV+float2(o2.x,o0.y),shadow.z);
                precise float s01=SpotCompare(baseUV+float2(o0.x,o1.y),shadow.z);
                precise float s11=SpotCompare(baseUV+float2(o1.x,o1.y),shadow.z);
                precise float s21=SpotCompare(baseUV+float2(o2.x,o1.y),shadow.z);
                precise float s02=SpotCompare(baseUV+float2(o0.x,o2.y),shadow.z);
                precise float s12=SpotCompare(baseUV+float2(o1.x,o2.y),shadow.z);
                precise float s22=SpotCompare(baseUV+float2(o2.x,o2.y),shadow.z);
                precise float firstSix=mad(w2.x*w1.y,s21,mad(w1.x*w1.y,s11,mad(w0.x*w1.y,s01,
                    mad(w2.x*w0.y,s20,mad(w0.x*w0.y,s00,s10*(w1.x*w0.y))))));
                precise float filtered=mad(w2.x*w2.y,s22,mad(w1.x*w2.y,s12,mad(w0.x*w2.y,s02,firstSix)));
                precise float edge=min(min(shadow.y,1-shadow.y),min(shadow.x,1-shadow.x));
                precise float fade=saturate(min((_EndfieldSpotBiasFade.z-projected.w)*.25,edge)*20);
                precise float strength=min((fade*fade)*mad(fade,-2,3),_EndfieldSpotBiasFade.w);
                return mad(strength,filtered-1,1);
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
