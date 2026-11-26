Shader "Hidden/HoShader/Endfield/Tests/SilkMaterial"
{
    HLSLINCLUDE
    #pragma target 5.0
    #pragma only_renderers d3d11
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    // Raw source-CB controls. SetVector avoids an additional Color transfer.
    float4 _BaseSample, _SourceBaseColor, _ShadowAlbedo, _SourceNormal, _SourceView;
    float4 _SilkStockingsDryColor, _SilkStockingsWetColor, _SilkStockingsColor;
    float _SilkStockingsMinAffect, _SilkStockingsMaxAffect, _SilkStockingsAnisoDirection;
    float _SilkStockingsSpecularInt, _SilkStockingsSpecularFalloff;
    float _SilkStockingsSpecularMinAtMinWetness, _SilkStockingsSpecularValue, _SilkStockingsAdvance;
    #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldSilk.hlsl"

    float4 Vertex(uint id : SV_VertexID) : SV_Position
    {
        return GetFullScreenTriangleVertexPosition(id);
    }
    EndfieldSilkMaterial EvaluateProduction()
    {
        // Normal/view dot is performed on GPU as in the real caller. They
        // remain raw controlled vectors: no CPU dot or extra normalization.
        // Roughness and mask do not affect the selected dry Advance0 tints.
        return EndfieldNativeSilkMaterial(_BaseSample, _SourceBaseColor,
            _ShadowAlbedo.xyz, 0.5, dot(_SourceNormal.xyz, _SourceView.xyz), 0.0, 1.0);
    }
    float4 Albedo(float4 position : SV_Position) : SV_Target
    {
        EndfieldSilkMaterial silk = EvaluateProduction();
        return float4(silk.albedo, silk.viewOpacity);
    }
    float4 Shadow(float4 position : SV_Position) : SV_Target
    {
        EndfieldSilkMaterial silk = EvaluateProduction();
        return float4(silk.shadowAlbedo, silk.viewOpacity);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            Name "Albedo"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Albedo
            ENDHLSL
        }
        Pass
        {
            Name "Shadow"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Shadow
            ENDHLSL
        }
    }
    Fallback Off
}
