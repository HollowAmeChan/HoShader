Shader "HoShader/Gem/BIRP/Gemstone"
{
    Properties
    {
        [MainColor] _BaseColor ("基础颜色", Color) = (0.12, 0.55, 0.85, 1)
        _FacetColor ("切面颜色", Color) = (0.35, 0.8, 1, 1)
        _FacetStrength ("切面强度", Range(0, 1)) = 0.35
        _Metallic ("金属度", Range(0, 1)) = 0.15
        _Smoothness ("光滑度", Range(0, 1)) = 0.82
        _FresnelColor ("菲涅耳颜色", Color) = (0.2, 0.75, 1, 1)
        _FresnelPower ("菲涅耳强度", Range(0.5, 8)) = 4
        _FresnelStrength ("边缘光强度", Range(0, 3)) = 0.8
        _Cube ("环境反射", Cube) = "" { }
        _ReflectionStrength ("反射强度", Range(0, 2)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _BaseColor;
        fixed4 _FacetColor;
        half _FacetStrength;
        half _Metallic;
        half _Smoothness;
        fixed4 _FresnelColor;
        half _FresnelPower;
        half _FresnelStrength;
        samplerCUBE _Cube;
        half _ReflectionStrength;

        struct Input
        {
            float3 viewDir;
            float3 worldNormal;
            float3 worldRefl;
            INTERNAL_DATA
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half3 normal = normalize(WorldNormalVector(IN, o.Normal));
            half facet = saturate(pow(abs(normal.y), 4.0h));
            fixed3 albedo = lerp(_BaseColor.rgb, _FacetColor.rgb, facet * _FacetStrength);

            half facing = saturate(dot(normalize(IN.viewDir), normal));
            half fresnel = pow(1.0h - facing, _FresnelPower) * _FresnelStrength;
            half3 reflectionDirection = WorldReflectionVector(IN, o.Normal);
            fixed3 reflection = texCUBE(_Cube, reflectionDirection).rgb;

            o.Albedo = albedo;
            o.Metallic = _Metallic;
            o.Smoothness = _Smoothness;
            o.Emission = _FresnelColor.rgb * fresnel + reflection * _ReflectionStrength;
            o.Alpha = 1.0h;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
