Shader "Hidden/HoShader/Endfield/Tests/ClothVfx"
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
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldClothVfxBinding.hlsl"
            float4 _ProbeCB22,_ProbeCB23,_ProbeCB24,_ProbeCB25,_ProbeCB26;
            float4 _ProbeCB27,_ProbeCB28,_ProbeCB29,_ProbeCB30,_ProbeCB31;
            float4 _ProbeUV,_ProbeMain,_ProbeBlend,_ProbeNormal,_ProbeMapped,_ProbeView;
            float _ProbeTime,_ProbeMode,_ProbeUVSelector;
            Texture2D<float4> _ProbeMainTex,_ProbeBlendTex;
            float4 Vertex(uint id:SV_VertexID):SV_Position{return GetFullScreenTriangleVertexPosition(id);}
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                if(_ProbeMode>3.5&&_ProbeMode<4.5)return float4(EndfieldClothVfxTime(123.0),0,0,1);
                EndfieldClothVfxParameters p;
                p.fresnel=_ProbeCB22;p.mainMode=_ProbeCB23;p.blendMode=_ProbeCB24;p.dissolve=_ProbeCB25;
                p.specialParam=_ProbeCB26;p.blendTint=_ProbeCB27;p.fresnelColor=_ProbeCB28;p.vfxColor=_ProbeCB29;
                p.mainST=_ProbeCB30;p.blendST=_ProbeCB31;
                if(_ProbeMode>4.5)
                {
                    // Independent material/UV/time transport reference. The
                    // core below was checked against original VM fixtures;
                    // never call the production parameter packer/sampler here.
                    float2 selected,blendUV,mainUV;
                    EndfieldClothVfxTryMainBaseUv(_ProbeUV.xy,_ProbeUV.zw,p,selected);
                    EndfieldClothVfxTryBlendSampleUv(_ProbeUV.xy,_ProbeUV.zw,selected,_ProbeTime,p,blendUV);
                    float4 blend=_ProbeBlendTex.SampleLevel(sampler_LinearRepeat,blendUV,0);
                    EndfieldClothVfxTryMainSampleUv(selected,blend.r,_ProbeTime,p,mainUV);
                    float4 main=_ProbeMainTex.SampleLevel(sampler_LinearRepeat,mainUV,0);
                    float alpha;float4 tint=EndfieldClothVfxMainTint(main,p,alpha);
                    float threshold=EndfieldClothVfxDissolveThreshold(p);
                    float coverage=EndfieldClothVfxRawCoverage(blend.r,threshold,tint.a);
                    float3 additive;float opacity;
                    float3 color=EndfieldClothVfxAddToPrior(tint,blend,alpha,EndfieldClothVfxDissolveEdge(blend.r,threshold),coverage,1,1,0,p,additive,opacity);
                    return float4(color,EndfieldClothVfxTotalMaterialAlphaFactor(coverage,p));
                }
                if(_ProbeMode>2.5)
                {
                    float2 selected;
                    bool supported=EndfieldClothVfxTrySelectMeshUv(_ProbeUV.xy,_ProbeUV.zw,_ProbeUVSelector,selected);
                    return float4(supported?1:0,selected,1);
                }
                float2 baseUv,blendUv,mainUv;
                bool supported=EndfieldClothVfxTryMainBaseUv(_ProbeUV.xy,_ProbeUV.zw,p,baseUv);
                supported=EndfieldClothVfxTryBlendSampleUv(_ProbeUV.xy,_ProbeUV.zw,baseUv,_ProbeTime,p,blendUv)&&supported;
                EndfieldClothVfxTryMainSampleUv(baseUv,_ProbeBlend.r,_ProbeTime,p,mainUv);
                if(!supported)return 0;
                if(_ProbeMode<.5)return float4(mainUv,blendUv);
                float selectedAlpha;
                float4 mainTint=EndfieldClothVfxMainTint(_ProbeMain,p,selectedAlpha);
                float threshold=EndfieldClothVfxDissolveThreshold(p);
                float coverage=EndfieldClothVfxRawCoverage(_ProbeBlend.r,threshold,mainTint.a);
                float fresnel=EndfieldClothVfxFresnel(_ProbeNormal.xyz,_ProbeMapped.xyz,_ProbeView.xyz,p);
                if(_ProbeMode<1.5)
                    return float4(coverage,_ProbeBlend.r-threshold,.8*EndfieldClothVfxTotalMaterialAlphaFactor(coverage,p),fresnel);
                float3 tint;float opacity;
                float3 color=EndfieldClothVfxAddToPrior(mainTint,_ProbeBlend,selectedAlpha,
                    EndfieldClothVfxDissolveEdge(_ProbeBlend.r,threshold),coverage,fresnel,1,0,p,tint,opacity);
                return float4(color,1);
            }
            ENDHLSL
        }
    }
}
