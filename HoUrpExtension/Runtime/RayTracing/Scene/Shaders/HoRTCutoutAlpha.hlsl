#ifndef HO_RT_CUTOUT_ALPHA_INCLUDED
#define HO_RT_CUTOUT_ALPHA_INCLUDED
// HoRTCutoutSupport defines this bounded domain. The including hit material
// declares the uniforms. 1 = base, 2 = cloth, 3 = coverage map.
float HoRTEvaluateCutoutAlpha(float2 uv)
{
    float2 baseUV=uv*_MainTex_ST.xy+_MainTex_ST.zw;
    if(_HoRTAlphaDomain>2.5)
        return saturate(_AlphaMask.SampleLevel(sampler_AlphaMask,baseUV,0).r*_Color.a);
    float alpha=_MainTex.SampleLevel(sampler_MainTex,baseUV,0).a;
    bool cloth=_HoRTAlphaDomain>1.5;
    if(!cloth)alpha*=_Color.a;
    if(cloth && _AlphaMaskMode>0)
    {
        float mask=saturate(_AlphaMask.SampleLevel(sampler_MainTex,uv*_AlphaMask_ST.xy+_AlphaMask_ST.zw,0).r*_AlphaMaskScale+_AlphaMaskValue);
        if(_AlphaMaskMode==1)alpha=mask;
        if(_AlphaMaskMode==2)alpha*=mask;
        if(_AlphaMaskMode==3)alpha=saturate(alpha+mask);
        if(_AlphaMaskMode==4)alpha=saturate(alpha-mask);
    }
    return cloth?saturate(alpha)*saturate(_Color.a):alpha;
}
#endif
