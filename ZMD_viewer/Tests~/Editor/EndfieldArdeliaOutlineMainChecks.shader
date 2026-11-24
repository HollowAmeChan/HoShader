Shader "Hidden/HoShader/Endfield/Tests/ArdeliaOutlineMain"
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
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineArdeliaLighting.hlsl"
            float4 _CP0,_CP1,_CP2,_CP3,_CP4,_CP5,_CP6,_CP7,_CP8;
            float4 _CP9,_CP10,_CP11,_CP12,_CP13,_CP14,_CP15,_CP16;
            float4 _DirectionalDirection,_DirectionalColor,_Custom1,_Custom2,_Environment0,_Exposure;
            float4 _MaterialNormal,_Radial,_RawVSNormal,_BiasNormal,_View,_CameraBackward,_Prelight,_DecodedRD;
            float _ShadowBrightness,_ShadowSaturation,_ShadowStrength,_OpaqueRoleG,_OpaqueSceneR,_AlphaFlag;
            float _ProbeMode,_NegativeMode;
            float4 Vertex(uint id:SV_VertexID):SV_Position
            { return GetFullScreenTriangleVertexPosition(id); }
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                EndfieldCharacterParams cp;
                cp.cp0=_CP0;cp.cp1=_CP1;cp.cp2=_CP2;cp.cp3=_CP3;cp.cp4=_CP4;
                cp.cp5=_CP5;cp.cp6=_CP6;cp.cp7=_CP7;cp.cp8=_CP8;cp.cp9=_CP9;
                cp.cp10=_CP10;cp.cp11=_CP11;cp.cp12=_CP12;cp.cp13=_CP13;
                cp.cp14=_CP14;cp.cp15=_CP15;cp.cp16=_CP16;
                EndfieldIlluminationScene scene;
                scene.directionalDirection=_DirectionalDirection.xyz;scene.directionalColor=_DirectionalColor;
                scene.directionalCustomData1=_Custom1;scene.directionalCustomData2=_Custom2;
                scene.environmentGlobalParams0=_Environment0;scene.exposureWithMiscParams=_Exposure;
                scene.directionalShadowStrength=_ShadowStrength;

                // These flags represent injected arithmetic API cutpoints.
                // This micro-test never claims a produced normal/RG/geometry.
                EndfieldOutlineArdeliaFrame frame=(EndfieldOutlineArdeliaFrame)0;
                frame.sourceMaterialNormalWS=_MaterialNormal.xyz;
                frame.paletteRadialWS=_Radial.xyz;frame.rawInterpolatedVSNormalWS=_RawVSNormal.xyz;
                frame.sourceNormalizedBiasNormalWS=_BiasNormal.xyz;
                frame.viewWS=_View.xyz;frame.cameraBackwardWS=_CameraBackward.xyz;
                frame.hasSourceCarrier=true;frame.hasSourceMaterialNormal=true;frame.hasSourceView=true;
                frame.hasSourcePaletteRadial=true;frame.hasSourceRawInterpolatedVSNormal=true;
                frame.hasSourceNormalizedBiasNormal=true;
                EndfieldOutlineArdeliaVisibility visibility;
                visibility.opaqueScreenRoleG=_OpaqueRoleG;visibility.opaqueScreenSceneR=_OpaqueSceneR;
                visibility.hasSourceOpaqueRoleG=true;visibility.hasSourceSceneR=true;
                if(_NegativeMode>.5&&_NegativeMode<1.5)frame.hasSourceCarrier=false;
                if(_NegativeMode>1.5&&_NegativeMode<2.5)frame.hasSourceMaterialNormal=false;
                if(_NegativeMode>2.5&&_NegativeMode<3.5)frame.hasSourceView=false;
                if(_NegativeMode>3.5&&_NegativeMode<4.5)visibility.hasSourceOpaqueRoleG=false;
                if(_NegativeMode>4.5&&_NegativeMode<5.5)visibility.hasSourceSceneR=false;
                if(_NegativeMode>5.5&&_NegativeMode<6.5)cp.cp1.y=0;
                if(_NegativeMode>6.5)cp.cp8.rgb=float3(1,0,0);
                EndfieldOutlineArdeliaMain main;
                bool ready=EndfieldOutlineArdeliaEvaluateMain(frame,cp,scene,visibility,
                    _Prelight,_DecodedRD,_ShadowBrightness,_ShadowSaturation,_AlphaFlag,main);
                if(_ProbeMode<.5)return float4(main.nativeDiffuseColor,main.roleG);
                if(_ProbeMode<1.5)return float4(main.nativeShadowColor,main.castShadow);
                if(_ProbeMode<2.5)return float4(main.light.direction,main.light.intensity);
                if(_ProbeMode<3.5)return float4(main.light.color,main.environment.intensity);
                if(_ProbeMode<4.5)return float4(main.environment.shadowTint,main.viewGate);
                if(_ProbeMode<5.5)return float4(main.gates.direct,main.gates.fallback,main.gates.lift,main.rampU);
                if(_ProbeMode<6.5)return float4(main.illumination.diffuseColor,main.alphaPremultiply);
                if(_ProbeMode<7.5)return float4(main.illumination.radiance,.5);
                if(_ProbeMode<8.5)return float4(main.illumination.diffuse,main.luminance);
                if(_ProbeMode<9.5)return float4(main.premultiplied,main.excess);
                return float4(main.composedMain,ready?1.:0.);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
