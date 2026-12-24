Shader "Ho/Effect/URP/Stage Marquee"
{
    Properties
    {
        [HDR] [MainColor] _BaseColor ("灯芯 / Emission", Color) = (1,1,1,1)
        [HideInInspector] _CellMap ("Cells / Active / Alternate / Mix", Vector) = (0,0,0,0)
        [HideInInspector] _CellMapHigh ("High bits / Active / Alternate", Vector) = (0,0,0,0)
        [HideInInspector] [HDR] _CellColor ("Alternate cell", Color) = (1,1,1,1)
        _Intensity ("增益 / Gain", Range(0,16)) = 1
        _Seconds ("手动时钟 / Seconds", Float) = 0
        [ToggleUI] _ExternalTime ("外部时钟 / External", Float) = 1
        _Tempo ("速度 / BPM", Range(1,300)) = 120
        _Sweep ("流动 / Chase", Range(0,1)) = 0
        _Pulse ("脉冲 / Pulse", Range(0,1)) = 0
        _Speed ("每拍相位 / Cycles", Float) = 0.25
        _Count ("追光段数 / Repeat", Float) = 3
        _Swing ("摆动弧度 / Swing", Range(0,1)) = 0
        _Falloff ("边缘衰减 / Soft Edge",Range(0,1)) = 0
        _OpticDetail ("灯珠反光杯 / Optic Detail", Range(0,1)) = 0
        [HDR] _EdgeColor ("轮廓 / Rim", Color) = (0,0,0,1)
        _RimPower ("轮廓幂 / Rim Power", Range(.1,16)) = 5
        _TopLight ("上缘轮廓 / Top Bias", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除 / Cull", Float) = 2
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" "UniversalMaterialType"="Unlit"}
        Cull [_Cull] ZWrite On
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor,_EdgeColor,_CellMap,_CellColor,_CellMapHigh;
                float _Intensity,_Seconds,_ExternalTime,_Tempo,_Sweep,_Pulse,_Speed,_Count,_Swing,_Falloff,_RimPower,_TopLight,_Cull,_OpticDetail;
            CBUFFER_END
            struct InData
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 timing : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct OutData
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float drive : TEXCOORD3;
                float2 split : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            OutData Vert(InData v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                OutData o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float beat=lerp(_Time.y,_Seconds,_ExternalTime)*_Tempo/60;
                // UV1.x holds the fixture's phase. UV1.y is the distance of the vertex to its grip in local units.
                float t=v.timing.x;
                float angle=_Swing*sin(beat*PI+t*2+v.pos.z*.072);
                float s,c; sincos(angle,s,c);
                v.pos.xy+=float2(s,c-1)*v.timing.y;
                float3 world=TransformObjectToWorld(v.pos);
                o.pos=TransformWorldToHClip(world);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.view=GetWorldSpaceViewDir(world);
                o.uv=v.uv;
                float wave=saturate(.5+.5*cos(TWO_PI*(t*_Count-beat*_Speed)));
                o.drive=lerp(1,.045+.955*pow(wave,3),_Sweep) * lerp(1,.12+.88*pow(.5+.5*cos(beat*TWO_PI),3),_Pulse);
                // A cell has a constant UV1.x = index / count across all of its vertices.
                // Integers through 2^24-1 fit exactly in one full precision float.
                o.split=float2(1,0);
                if(_CellMap.x>=1 && _CellMap.w>0)
                {
                    uint n=(uint)min(_CellMap.x,32);
                    uint id=(uint)clamp(round(t*n),0.0,(float)n-1.0);
                    // Keep the original low 24 bits exact. A second pair supplies bits 24..31.
                    uint2 masks=(uint2)_CellMap.yz | ((uint2)_CellMapHigh.xy<<24u);
                    uint bit=1u<<id;
                    float active=(masks.x&bit)!=0u ? 1.0 : 0.0;
                    float alt=(masks.y&bit)!=0u ? 1.0 : 0.0;
                    o.split=lerp(o.split,active*float2(1-alt,alt),saturate(_CellMap.w));
                }
                return o;
            }
        ENDHLSL
        Pass
        {
            Name "Marquee"
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(OutData i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float ndv=saturate(abs(dot(SafeNormalize(i.normal),SafeNormalize(i.view))));
                float rim=pow(1-ndv,_RimPower)*lerp(1.,smoothstep(.12,.83,SafeNormalize(i.normal).y),_TopLight);
                float core=lerp(1.,saturate(1.08-dot(i.uv-.5,i.uv-.5)*2.8),_Falloff);
                // Optional lens profile. Keep cell masks and tint authoritative, even at black.
                // Smooth bands fade as the reflector becomes smaller than a few pixels.
                if (_OpticDetail > 0)
                {
                    float2 xy = 2 * i.uv - 1;
                    float r2 = dot(xy,xy);
                    float resolve = 1 - smoothstep(.09,.44,fwidth(r2));
                    float shoulder = smoothstep(.02,.70,r2);
                    float hot = saturate(1 - r2 * 3.5);
                    float cup = .74 - .49 * shoulder + .37 * hot * hot;
                    float ring = 1 - smoothstep(.025,.135,abs(r2 - .74));
                    float reflection = ring * (.08 + .27 * saturate(.47 + xy.y - .45 * xy.x));
                    core *= lerp(1.,cup + reflection * resolve,_OpticDetail);
                }
                float3 bulb=_BaseColor.rgb*i.split.x+_CellColor.rgb*i.split.y;
                return half4((bulb*i.drive*core+_EdgeColor.rgb*rim*(i.split.x+i.split.y))*_Intensity,1);
            }
            ENDHLSL
        }
        // Reuse the displaced vertex position in depth prepasses, including swinging fan lights.
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            half Depth(OutData i):SV_Target { return i.pos.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags {"LightMode"="DepthNormalsOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            void Normals(OutData i,out half4 result:SV_Target0
                #if defined(_WRITE_RENDERING_LAYERS)
                    ,out uint layers:SV_Target1
                #endif
            )
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n=SafeNormalize(i.normal);
                #if defined(_GBUFFER_NORMALS_OCT)
                    result=half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                    result=half4(n,0);
                #endif
                #if defined(_WRITE_RENDERING_LAYERS)
                    layers=EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
