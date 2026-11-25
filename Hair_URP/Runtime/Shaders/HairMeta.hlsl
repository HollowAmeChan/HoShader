#include "HairInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"

half4 HairMetaFragment(Varyings input) : SV_Target
{
    clip(1.5h - _SurfaceMode);
    half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    ClipHairAlpha(baseSample.a);
    MetaInput material = (MetaInput)0;
    material.Albedo = baseSample.rgb * _BaseColor.rgb;
    return UniversalFragmentMeta(input, material);
}
