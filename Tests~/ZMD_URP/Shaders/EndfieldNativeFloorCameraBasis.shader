Shader "Hidden/EndfieldTests/NativeFloorCameraBasis"
{
    Properties
    {
        [NoScaleOffset] _EndfieldFloorSDF("Original linear BC7 SDF",2D)="white"{}
        [NoScaleOffset] _EndfieldFloorBase("Original linear BC7 floor",2D)="white"{}
        [NoScaleOffset] _EndfieldFloorScattering("External inactive captured scattering",3D)="black"{}
        _EFTransportCamera("Deliberate negative-control reflection only",Float)=0
        _EFTransportRestoreNativeY("Negative-control fragment restoration only",Float)=0
        _EFBasisCameraRoute("Observe camera projection sign independently",Float)=0
        _EFTransportTarget("Original MRT selection",Float)=0
        _EFTransportDiagnostic("Explicit diagnostic selection",Float)=0
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Background+1"}
        Pass
        {
            Name "FloorNativeCameraBasis"
            Tags {"LightMode"="SRPDefaultUnlit"}
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFFT_Vertex
            #pragma fragment EFFT_Fragment
            #pragma shader_feature_local _ EFFT_HGBUFFER
            #pragma shader_feature_local _ EFFT_REPEAT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(EFFT_HGBUFFER)
                #define EFFC_HGBUFFER 1
            #endif
            #if defined(EFFT_REPEAT)
                #define EFFC_REPEAT 1
            #endif
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeMenuFloorCapturedProgram.hlsl"
            float _EFTransportCamera;
            float _EFBasisCameraRoute;
            float _EFTransportRestoreNativeY;
            float _EFTransportTarget;
            float _EFTransportDiagnostic;
            #if defined(SHADER_STAGE_VERTEX)
                EFFC_Varyings EFFT_Vertex(EFFC_Attributes mesh)
                {
                    EFFC_Varyings output = EFFC_Vertex(mesh);
                    // Formal route is zero: captured clip already uses the native offscreen basis.
                    // Nonzero is reserved for the explicitly rejected reflection control.
                    if (_EFTransportCamera > 0.5) output.position.y *= _ProjectionParams.x;
                    return output;
                }
            #else
                #if defined(EFFT_HGBUFFER)
                    #define EFFT_View EFF54_CB0
                    #define EFFT_Global EFF54_CB1
                    #define EFFT_Material EFF54_CB2
                #else
                    #define EFFT_View EFF87_CB0
                    #define EFFT_Global EFF87_CB1
                    #define EFFT_Material EFF87_CB2
                #endif
                float4 EFFT_Fragment(EFFC_Varyings varying) : SV_Target0
                {
                    bool camera = _EFTransportCamera > 0.5;
                    if (camera && _EFTransportRestoreNativeY > 0.5 && _ProjectionParams.x < 0)
                        varying.position.y = EFFT_Global[0u].y - varying.position.y;

                    // Diagnostic paths are explicit studies, never original shader outputs.
                    if (_EFTransportDiagnostic > 0.5 && _EFTransportDiagnostic < 1.5)
                        return float4(varying.position.xyz, _EFBasisCameraRoute > 0.5 ? _ProjectionParams.x : 1);
                    if (_EFTransportDiagnostic > 1.5 && _EFTransportDiagnostic < 2.5)
                    {
                        float x = mad(varying.position.x * EFFT_Global[0u].z, 2.0f, -1.0f);
                        float y = -mad(varying.position.y * EFFT_Global[0u].w, 2.0f, -1.0f);
                        float w = mad(EFFT_View[26u].w, varying.position.z, mad(EFFT_View[24u].w, x, y * EFFT_View[25u].w)) + EFFT_View[27u].w;
                        return float4((mad(EFFT_View[26u].x, varying.position.z, mad(EFFT_View[24u].x, x, y * EFFT_View[25u].x)) + EFFT_View[27u].x) / w,
                            (mad(EFFT_View[26u].y, varying.position.z, mad(EFFT_View[24u].y, x, y * EFFT_View[25u].y)) + EFFT_View[27u].y) / w,
                            (mad(EFFT_View[26u].z, varying.position.z, mad(EFFT_View[24u].z, x, y * EFFT_View[25u].z)) + EFFT_View[27u].z) / w, w);
                    }
                    float2 baseUV = float2(mad(varying.uv.x, EFFT_Material[6u].x, EFFT_Material[6u].z), mad(varying.uv.y, EFFT_Material[6u].y, EFFT_Material[6u].w));
                    float2 sdfUV = float2(mad(varying.uv.x, EFFT_Material[5u].x, EFFT_Material[5u].z), mad(varying.uv.y, EFFT_Material[5u].y, EFFT_Material[5u].w));
                    if (_EFTransportDiagnostic > 2.5 && _EFTransportDiagnostic < 3.5)
                        return float4(ddx_coarse(baseUV), ddy_coarse(baseUV));
                    if (_EFTransportDiagnostic > 3.5 && _EFTransportDiagnostic < 4.5)
                    {
                        float distance = 0.5f - _EndfieldFloorSDF.SampleBias(EFF_SDFSampler, sdfUV, EFFT_Global[26u].x).x;
                        float dx = ddx_coarse(distance), dy = ddy_coarse(distance);
                        return float4(distance, dx, dy, sqrt(dot(float2(dx,dy),float2(dx,dy))));
                    }
                    if (_EFTransportDiagnostic > 4.5 && _EFTransportDiagnostic < 5.5)
                        return _EndfieldFloorBase.SampleBias(EFF_BaseSampler, baseUV, EFFT_Global[26u].x);
                    if (_EFTransportDiagnostic > 5.5 && _EFTransportDiagnostic < 6.5)
                        return _EndfieldFloorSDF.SampleBias(EFF_SDFSampler, sdfUV, EFFT_Global[26u].x);
                    #if defined(EFFT_HGBUFFER)
                        EFF54_Output output = EFFC_Fragment(varying);
                        if (_EFTransportTarget < 0.5) return output.EFF54_SV_Target;
                        if (_EFTransportTarget < 1.5) return output.EFF54_SV_Target_1;
                        if (_EFTransportTarget < 2.5) return output.EFF54_SV_Target_2;
                        if (_EFTransportTarget < 3.5) return output.EFF54_SV_Target_3;
                        return output.EFF54_SV_Target_4;
                    #else
                        EFF87_Output output = EFFC_Fragment(varying);
                        return _EFTransportTarget < 0.5 ? output.EFF87_SV_Target : output.EFF87_SV_Target_1;
                    #endif
                }
            #endif
            ENDHLSL
        }
    }
}
