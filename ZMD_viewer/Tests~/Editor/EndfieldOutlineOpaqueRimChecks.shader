Shader "Hidden/HoShader/Endfield/Tests/OutlineOpaqueRim"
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
            #pragma multi_compile_local_fragment _ ENDFIELD_OUTLINE_OPAQUE_RIM_PRODUCTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(ENDFIELD_OUTLINE_OPAQUE_RIM_PRODUCTION)
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineOpaqueRim.hlsl"
            #define EndfieldOutlineOpaqueRimCandidate EndfieldOutlineOpaqueRim
            #define EndfieldOutlineOpaqueRimEvaluateCandidate EndfieldOutlineOpaqueRimEvaluate
            #else
            #include "EndfieldOutlineOpaqueRimCandidate.hlsl"
            #endif
            float4 _Raster,_ScreenReciprocal,_NativeScreen,_Normal,_View0,_View1,_View2;
            float4 _ZParams,_DepthOperand,_Backward,_LightDirection,_LightColor,_Npr,_Prelight,_AlphaMode,_Incoming;
            float4 Vertex(uint id:SV_VertexID):SV_Position{return GetFullScreenTriangleVertexPosition(id);}
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                EndfieldOutlineOpaqueRimCandidate r;
                bool valid=EndfieldOutlineOpaqueRimEvaluateCandidate(_Raster.xy,_ScreenReciprocal.xy,_NativeScreen,
                    _Normal.xyz,_View0,_View1,_View2,_ZParams,_DepthOperand.x,_DepthOperand.y,
                    _Backward.xyz,_LightDirection.xyz,_LightColor.xyz,_Npr.x,_Npr.y,_Npr.z,_Npr.w,
                    _Prelight.xyz,_AlphaMode.x,_Incoming.xyz,r);
                uint mode=(uint)_AlphaMode.y;
                if(mode==0u)return float4(r.rawNormalViewXY,r.aspectDirection);
                if(mode==1u)return float4(r.rasterUV,r.depthUV);
                if(mode==2u)return float4(r.sampledLinearDepth,r.depthGapGate,r.weightedAttenuation,r.normalLight);
                if(mode==3u)return float4(r.projectedLightDirection,valid?1:0);
                if(mode==4u)return float4(r.tint,1);
                if(mode==5u)return float4(r.rawContribution,1);
                return float4(r.accumulatedColor,1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
