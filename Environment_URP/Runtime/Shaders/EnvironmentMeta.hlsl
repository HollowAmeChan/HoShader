#include "EnvironmentBRDF.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"

Varyings EnvironmentMetaVertex(Attributes input)
{
    Varyings output = UniversalVertexMeta(input);
    output.uv = input.uv0;
    return output;
}

half4 EnvironmentMetaFragment(Varyings input) : SV_Target
{
    EnvironmentSurface surface = SampleEnvironmentSurface(input.uv, false);
    BRDFData brdf = InitializeEnvironmentBRDF(surface);
    MetaInput meta = (MetaInput)0;
    meta.Albedo = brdf.diffuse + brdf.specular * brdf.roughness * 0.5h;
    meta.Emission = surface.material.emission;
    return UniversalFragmentMeta(input, meta);
}
