Shader "Hidden/HoShader/Tests/Specialized Motion Probes"
{
    Properties
    {
        _BaseMap("Base",2D)="white"{}
        _CoverageMap("Coverage",2D)="white"{}
        _BaseColor("Tint",Color)=(1,1,1,1)
        _Cutoff("Cutoff",Float)=0.5
        _SurfaceMode("Surface",Float)=0
        _AlphaClip("Clip",Float)=0
        _DirectionMap("Direction",2D)="bump"{}
        _LengthMap("Length",2D)="white"{}
        _DensityMap("Density",2D)="white"{}
        _FurLength("Length",Float)=0.5
        _LayerCount("Layers",Float)=1
        _EnableFuzz("Enable",Float)=1
        _FurDirection("Direction",Vector)=(0,0,1,0)
        _DirectionStrength("Direction Strength",Float)=0
        _Bend("Bend",Float)=0
        _Gravity("Gravity",Float)=0
        _FurDensity("Density",Float)=4
        _FurWidth("Width",Float)=10
        _FurTiling("Tiling",Float)=4
        _LengthVariation("Variation",Float)=0
        _TipTaper("Taper",Float)=0
        _CoverageCutoff("Coverage Cutoff",Float)=0.1
    }
    SubShader
    {
        Cull Off
        ZWrite On
        ZTest LEqual
        Pass
        {
            Name "Skin"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SkinMotionVertex
            #pragma fragment SkinMotionFragment
            #pragma multi_compile_fragment _ _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _ReviewCurrent, _ReviewPrevious;
            float4 _ReviewParams;
            float4x4 _ReviewModel, _ReviewPreviousModel, _ReviewPreviousInverse;
            #undef UNITY_MATRIX_M
            #undef UNITY_PREV_MATRIX_M
            #undef UNITY_PREV_MATRIX_I_M
            #define UNITY_MATRIX_M _ReviewModel
            #define UNITY_PREV_MATRIX_M _ReviewPreviousModel
            #define UNITY_PREV_MATRIX_I_M _ReviewPreviousInverse
            #define _NonJitteredViewProjMatrix _ReviewCurrent
            #define _PrevViewProjMatrix _ReviewPrevious
            #define unity_MotionVectorsParams _ReviewParams
                        #include "Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/SkinMotion.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Eye"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SkinMotionVertex
            #pragma fragment SkinMotionFragment
            #pragma multi_compile_fragment _ _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _ReviewCurrent, _ReviewPrevious;
            float4 _ReviewParams;
            float4x4 _ReviewModel, _ReviewPreviousModel, _ReviewPreviousInverse;
            #undef UNITY_MATRIX_M
            #undef UNITY_PREV_MATRIX_M
            #undef UNITY_PREV_MATRIX_I_M
            #define UNITY_MATRIX_M _ReviewModel
            #define UNITY_PREV_MATRIX_M _ReviewPreviousModel
            #define UNITY_PREV_MATRIX_I_M _ReviewPreviousInverse
            #define _NonJitteredViewProjMatrix _ReviewCurrent
            #define _PrevViewProjMatrix _ReviewPrevious
            #define unity_MotionVectorsParams _ReviewParams
            #define HOSHADER_EYE_MOTION 1
            #include "Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/SkinMotion.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Commercial"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SkinMotionVertex
            #pragma fragment SkinMotionFragment
            #pragma multi_compile_fragment _ _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _ReviewCurrent, _ReviewPrevious;
            float4 _ReviewParams;
            float4x4 _ReviewModel, _ReviewPreviousModel, _ReviewPreviousInverse;
            #undef UNITY_MATRIX_M
            #undef UNITY_PREV_MATRIX_M
            #undef UNITY_PREV_MATRIX_I_M
            #define UNITY_MATRIX_M _ReviewModel
            #define UNITY_PREV_MATRIX_M _ReviewPreviousModel
            #define UNITY_PREV_MATRIX_I_M _ReviewPreviousInverse
            #define _NonJitteredViewProjMatrix _ReviewCurrent
            #define _PrevViewProjMatrix _ReviewPrevious
            #define unity_MotionVectorsParams _ReviewParams
                        #include "Packages/com.hoshader.skin-urp/Runtime/Shaders/skin_urp_motion.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Fur"
            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex FuzzVertex
            #pragma geometry FuzzGeometry
            #pragma fragment ProbeFurFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _ReviewCurrent, _ReviewPrevious;
            float4 _ReviewParams;
            float4x4 _ReviewModel, _ReviewPreviousModel, _ReviewPreviousInverse;
            #undef UNITY_MATRIX_M
            #undef UNITY_PREV_MATRIX_M
            #undef UNITY_PREV_MATRIX_I_M
            #define UNITY_MATRIX_M _ReviewModel
            #define UNITY_PREV_MATRIX_M _ReviewPreviousModel
            #define UNITY_PREV_MATRIX_I_M _ReviewPreviousInverse
            #define _NonJitteredViewProjMatrix _ReviewCurrent
            #define _PrevViewProjMatrix _ReviewPrevious
            #define unity_MotionVectorsParams _ReviewParams
            #define FUZZ_MOTION_PASS 1
            #include "Packages/com.hoshader.fur-urp/Runtime/Shaders/fuzz_urp_geometry.hlsl"
            float4 ProbeFurFragment(FuzzVaryings input) : SV_Target
            {
                // Isolate the real generated shell so an unexpanded root cannot
                // hide a previous-frame shell error behind a valid root velocity.
                clip(input.height - 0.1);
                half coverage = FuzzClip(input.uv,input.height);
                return float4(CalcNdcMotionVectorFromCsPositions(input.positionNow,input.positionPrevious),input.height,coverage);
            }
            ENDHLSL
        }
    }
}
