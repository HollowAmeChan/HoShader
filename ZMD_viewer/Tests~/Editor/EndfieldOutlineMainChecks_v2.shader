Shader "Hidden/HoShader/Endfield/Tests/OutlineMainCutpointsV2"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "EndfieldOutlineMainCutpoints_v2.hlsl"
            float4 _CP0, _CP1, _CP2, _CP3, _CP4, _CP5, _CP6, _CP7, _CP8;
            float4 _CP9, _CP10, _CP11, _CP12, _CP13, _CP14, _CP15, _CP16;
            float4 _DirectionalDirection, _DirectionalColor, _Custom1, _Custom2, _Environment0, _Exposure;
            float4 _Radial, _CameraBackward, _Prelight, _DecodedRD, _DecodedLUT;
            float _ShadowStrength, _RawRole, _RawScene, _AlphaFlag, _ProbeMode, _NegativeMode;
            float4 Vertex(uint vertex : SV_VertexID) : SV_Position
            { return GetFullScreenTriangleVertexPosition(vertex); }
            float4 Fragment(float4 position : SV_Position) : SV_Target
            {
                EndfieldCharacterParams cp;
                cp.cp0=_CP0; cp.cp1=_CP1; cp.cp2=_CP2; cp.cp3=_CP3; cp.cp4=_CP4;
                cp.cp5=_CP5; cp.cp6=_CP6; cp.cp7=_CP7; cp.cp8=_CP8; cp.cp9=_CP9;
                cp.cp10=_CP10; cp.cp11=_CP11; cp.cp12=_CP12; cp.cp13=_CP13;
                cp.cp14=_CP14; cp.cp15=_CP15; cp.cp16=_CP16;
                EndfieldIlluminationScene scene;
                scene.directionalDirection=_DirectionalDirection.xyz;
                scene.directionalColor=_DirectionalColor;
                scene.directionalCustomData1=_Custom1; scene.directionalCustomData2=_Custom2;
                scene.environmentGlobalParams0=_Environment0; scene.exposureWithMiscParams=_Exposure;
                scene.directionalShadowStrength=_ShadowStrength;
                if (_NegativeMode > 1.5) cp.cp8.x=0.1;
                else if (_NegativeMode > 0.5) cp.cp1.y=0;
                EndfieldOutlineMainCutpointsV2 value;
                bool ready=EndfieldOutlineMainCutpointsEvaluateV2(cp,scene,_Radial.xyz,_CameraBackward.xyz,
                    _Prelight,_DecodedRD,_DecodedLUT.xyz,_RawRole,_RawScene,_AlphaFlag,value);
                if (_ProbeMode<0.5) return float4(value.nativeDiffuse,value.roleG);
                if (_ProbeMode<1.5) return float4(value.nativeShadow,value.castShadow);
                if (_ProbeMode<2.5) return float4(value.selectedDirection,value.selectedIntensity);
                if (_ProbeMode<3.5) return float4(value.selectedColor,value.environmentIntensity);
                if (_ProbeMode<4.5) return float4(value.shadowTint,value.viewGate);
                if (_ProbeMode<5.5) return float4(value.gates,value.rampU);
                if (_ProbeMode<6.5) return float4(value.diffuseColor,value.alphaFactor);
                if (_ProbeMode<7.5) return float4(value.radiance,0.5);
                if (_ProbeMode<8.5) return float4(value.diffuse,value.luminance);
                if (_ProbeMode<9.5) return float4(value.premultiplied,value.excess);
                return float4(value.composed,ready?1.0:0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
