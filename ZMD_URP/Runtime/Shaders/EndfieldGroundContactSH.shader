Shader "Hidden/HoShader/Endfield/GroundContactSH"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "OriginalCapsuleIntegratorFullscreenDomain"
            Cull Off ZTest Always ZWrite Off Blend One One, One One ColorMask RGBA
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex ContactVertex
            #pragma fragment EndfieldVisibilitySpherePS
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            struct ContactVaryings { float3 unused0:TEXCOORD0; float3 unused1:TEXCOORD1; nointerpolation uint capsule:TEXCOORD2; float4 positionCS:SV_Position; };
            ContactVaryings ContactVertex(uint vertex:SV_VertexID, uint instance:SV_InstanceID)
            {
                ContactVaryings o; o.unused0=0; o.unused1=0; o.capsule=instance;
                o.positionCS=GetFullScreenTriangleVertexPosition(vertex); return o;
            }
            // Original event69 PS is unchanged. The fullscreen instance domain
            // replaces only the sphere bounding hull; its original world-distance
            // gate still limits every contribution. Only planar floor is consumed.
            #include "VisibilitySH/EndfieldVisibilitySpherePS.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "OriginalCapsuleOnlyFloorReceiver"
            Cull Off ZTest Equal ZWrite Off Blend Zero SrcColor ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex ReceiverVertex
            #pragma fragment ReceiverFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_GroundContactSH); SAMPLER(sampler_GroundContactSH);
            TEXTURE2D(_GroundContactAB); SAMPLER(sampler_GroundContactAB);
            float4 _GroundContactABParams, _GroundContactFHatParams, _GroundContactColor, _GroundContactScreenSize;
            struct RInput { float3 positionOS:POSITION; };
            struct RVaryings { float4 positionCS:SV_Position; };
            // Match MenuFloor's actual two-stage vertex path, including its float
            // intermediates, so Equal tests the exact existing floor surface.
            RVaryings ReceiverVertex(RInput i) { RVaryings o; float3 positionWS=TransformObjectToWorld(i.positionOS); o.positionCS=TransformWorldToHClip(positionWS); return o; }
            float4 ReceiverFragment(RVaryings i):SV_Target
            {
                float4 coefficients=SAMPLE_TEXTURE2D_LOD(_GroundContactSH,sampler_GroundContactSH,i.positionCS.xy*_GroundContactScreenSize.zw,0);
                float _410=coefficients.x, _411=coefficients.y, _412=coefficients.z, _413=coefficients.w;
                float _1108, _1110;
                if(any(abs(coefficients)>9.9999997473787516355514526367188e-05f))
                {
                    float _1003=sqrt(dot(float3(_411,_412,_413),float3(_411,_412,_413)));
                    uint repeats=0; float _1104=1;
                    for(float remainingLength=_1003; !(4.599999904632568359375f>=remainingLength); remainingLength*=.5f) { repeats++; _1104*=.5f; }
                    float _1198=_1104*_411, _1199=_1104*_412, _1200=_1104*_413;
                    float4 _1219=SAMPLE_TEXTURE2D_LOD(_GroundContactAB,sampler_GroundContactAB,float2(mad(mad(sqrt(dot(float3(_1198,_1199,_1200),float3(_1198,_1199,_1200))),_GroundContactFHatParams.x,_GroundContactFHatParams.y),255.0f,.5f)*.00390625f,.5f),0);
                    float _1232=mad(_1219.y,_GroundContactABParams.y,_GroundContactABParams.w);
                    float _1240=exp2((_1104*_410)*.4069767296314239501953125f);
                    precise float l0=_1240*(mad(_1219.x,_GroundContactABParams.x,_GroundContactABParams.z)*3.5449078083038330078125f);
                    float l1=_1240*(_1232*_1198), l2=_1240*(_1232*_1199), l3=_1240*(_1232*_1200);
                    for(uint iteration=0; iteration<repeats; iteration++)
                    {
                        float4 b=float4(l0,l1,l2,l3)*.282094776630401611328125f;
                        float next0=dot(b,float4(l0,l1,l2,l3));
                        float next1=dot(b.yx,float2(l0,l1)), next2=dot(b.zx,float2(l0,l2)), next3=dot(b.wx,float2(l0,l3));
                        l0=next0; l1=next1; l2=next2; l3=next3;
                    }
                    _1108=l1*(-.32573497295379638671875f); _1110=l0*.282094776630401611328125f;
                }
                else { _1108=0; _1110=1; }
                // Capsule-only branch of original event105: directional shadow
                // factor is exactly zero here, so its incoming multiplier is one.
                float occlusion=1-min(dot(max(_1108+_1110,0).xxx,float3(.21267290413379669189453125f,.715152204036712646484375f,.072175003588199615478515625f)),1);
                return float4(mad(occlusion,_GroundContactColor.rgb-1,1),1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
