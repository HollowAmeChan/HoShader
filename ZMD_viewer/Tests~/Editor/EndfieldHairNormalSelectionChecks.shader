Shader "Hidden/HoShader/Endfield/Tests/HairNormalSelection"
{
    Properties
    {
        _BumpMap("Selected original normal",2D)="bump"{}
        _ProbeExpectedMap("Independent source-selected normal",2D)="bump"{}
        _BumpScale("Diffuse scale",Float)=1
        _SpecBumpScale("Specular scale",Float)=1
        _UseBumpMap("Mapped",Float)=1
        _UseSpecBumpMap("Split",Float)=0
        _ProbeUVST("Source BaseMap ST",Vector)=(1,1,0,0)
        _ProbeRawNormal("Interpolated normal",Vector)=(0,0,1,0)
        _ProbeRawTangent("Interpolated tangent",Vector)=(1,0,0,1)
        _ProbeFaceFactor("Source face factor",Float)=1
        _ProbeBias("Independent source bias",Float)=-1
        _ProbeMode("0 selected sample; 1 diffuse; 2 specular; 3 expected sample",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ActualProductionHairSetupCutpoint"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldLighting.hlsl"
            TEXTURE2D(_ProbeExpectedMap);
            float4 _ProbeUVST,_ProbeRawNormal,_ProbeRawTangent;
            float _ProbeFaceFactor,_ProbeBias,_ProbeMode;
            struct ProbeVaryings {float4 position:SV_Position;float2 uv:TEXCOORD0;};
            ProbeVaryings Vertex(uint id:SV_VertexID)
            {
                ProbeVaryings o;
                o.position=GetFullScreenTriangleVertexPosition(id);
                o.uv=GetFullScreenTriangleTexCoord(id);
                return o;
            }
            float4 Fragment(ProbeVaryings v):SV_Target
            {
                // This is the audited source VS BaseMapST transport. Neither
                // the selected ordinary nor split normal's own ST participates.
                float2 uv=mad(v.uv,_ProbeUVST.xy,_ProbeUVST.zw);
                if(_ProbeMode<.5)
                    return ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BumpMap,sampler_LinearRepeat,uv);
                if(_ProbeMode>2.5)
                    // Explicit expected texture and captured bias: do not call
                    // the production sampler-bias selector for the reference.
                    return PLATFORM_SAMPLE_TEXTURE2D_BIAS(_ProbeExpectedMap,sampler_LinearRepeat,uv,_ProbeBias);
                EndfieldVaryings input=(EndfieldVaryings)0;
                input.normalWS=_ProbeRawNormal.xyz;input.tangentWS=_ProbeRawTangent;
                EndfieldSurface surface=(EndfieldSurface)0;surface.uv=uv;
                EndfieldNativeHairSetup(input,_ProbeFaceFactor,0,surface);
                return float4(_ProbeMode<1.5?surface.diffuseNormal:surface.normal,1);
            }
            ENDHLSL
        }
    }
}
