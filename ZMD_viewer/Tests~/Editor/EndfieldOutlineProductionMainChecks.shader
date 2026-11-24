Shader "Hidden/HoShader/Endfield/Tests/OutlineMainProduction"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineLighting.hlsl"
            float4 _CP0,_CP1,_CP2,_CP3,_CP4,_CP5,_CP6,_CP7,_CP8;
            float4 _CP9,_CP10,_CP11,_CP12,_CP13,_CP14,_CP15,_CP16;
            float4 _DirectionalDirection,_DirectionalColor,_Custom1,_Custom2,_Environment0,_Exposure;
            float4 _Radial,_CameraBackward,_Prelight,_DecodedRD,_DecodedLUT;
            float _ShadowStrength,_RawRole,_RawScene,_AlphaFlag,_ProbeMode,_NegativeMode;
            float4 Vertex(uint id:SV_VertexID):SV_Position
            {return GetFullScreenTriangleVertexPosition(id);}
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

                // Explicit synthetic API cutpoints. The Main arithmetic
                // consumes radial/view; flags below test the Runtime guard
                // and do not claim a source carrier/skinning/normal producer.
                EndfieldOutlineAkeFrame frame=(EndfieldOutlineAkeFrame)0;
                frame.paletteRadialWS=_Radial.xyz;frame.cameraBackwardWS=_CameraBackward.xyz;
                frame.hasSourceCarrier=true;frame.hasSourcePaletteRadial=true;
                frame.hasSourceRawInterpolatedVSNormal=true;frame.hasSourceNormalizedBiasNormal=true;frame.hasSourceView=true;
                EndfieldOutlineAkeVisibility visibility;
                visibility.rawGeometryRole4=_RawRole;visibility.rawSceneVisibility=_RawScene;
                visibility.hasGeometryRole4=true;visibility.hasSourceSceneVisibility=true;
                if(_NegativeMode>.5&&_NegativeMode<1.5)frame.hasSourceCarrier=false;
                if(_NegativeMode>1.5&&_NegativeMode<2.5)frame.hasSourcePaletteRadial=false;
                if(_NegativeMode>2.5&&_NegativeMode<3.5)frame.hasSourceRawInterpolatedVSNormal=false;
                if(_NegativeMode>3.5&&_NegativeMode<4.5)frame.hasSourceNormalizedBiasNormal=false;
                if(_NegativeMode>4.5&&_NegativeMode<5.5)frame.hasSourceView=false;
                if(_NegativeMode>5.5&&_NegativeMode<6.5)visibility.hasGeometryRole4=false;
                if(_NegativeMode>6.5&&_NegativeMode<7.5)visibility.hasSourceSceneVisibility=false;
                if(_NegativeMode>7.5)cp.cp1.y=0;
                EndfieldIlluminationEnvironment missingAutoIV=(EndfieldIlluminationEnvironment)0;
                EndfieldOutlineAkeMain main;
                bool ready=EndfieldOutlineAkeEvaluateMain(frame,cp,scene,missingAutoIV,false,
                    visibility,_Prelight,_DecodedRD,_DecodedLUT.xyz,_AlphaFlag,main);

                // Main's stored result members are compared directly. Extra
                // diagnostic selectors/gates are the same real Runtime lower
                // APIs; they are not an independent expected-value oracle.
                EndfieldIlluminationMainLight light=EndfieldResolveIlluminationMainLight(cp,scene,false);
                EndfieldIlluminationEnvironment environment=EndfieldResolveIlluminationEnvironment(cp,scene,missingAutoIV,false);
                float viewGate=EndfieldOutlineAkeViewGate(frame.paletteRadialWS,frame.cameraBackwardWS);
                EndfieldIlluminationGates gates=EndfieldIlluminationClothHairGates(1.0,main.roleG,_DecodedRD.a,viewGate);
                float2 query=EndfieldOutlineAkeRampQuery(frame,cp,scene);
                float3 premultiplied=main.illumination.diffuse*main.alphaPremultiply;
                float luminance=EndfieldIlluminationLuminance(premultiplied);
                float excess=clamp(luminance-.5,0.,.5);
                if(_ProbeMode<.5)return float4(main.nativeDiffuseColor,main.roleG);
                if(_ProbeMode<1.5)return float4(main.nativeShadowColor,main.castShadow);
                if(_ProbeMode<2.5)return float4(light.direction,light.intensity);
                if(_ProbeMode<3.5)return float4(light.color,environment.intensity);
                if(_ProbeMode<4.5)return float4(environment.shadowTint,viewGate);
                if(_ProbeMode<5.5)return float4(gates.direct,gates.fallback,gates.lift,query.x);
                if(_ProbeMode<6.5)return float4(main.illumination.diffuseColor,main.alphaPremultiply);
                if(_ProbeMode<7.5)return float4(main.illumination.radiance,query.y);
                if(_ProbeMode<8.5)return float4(main.illumination.diffuse,luminance);
                if(_ProbeMode<9.5)return float4(premultiplied,excess);
                return float4(main.composedMain,ready?1.0:0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
