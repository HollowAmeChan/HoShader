// ABI oracle: Legacy* bodies preserve the pre-extraction source expressions.
Shader "Hidden/Ho/Tests/HoPassEncoding"
{
    Properties
    {
        _ProbeMode ("Mode", Float) = 0
        _OwnerA ("Owner A", Float) = 0
        _OwnerB ("Owner B", Float) = 0
        _Tags ("Part Tags", Float) = 0
        _Values ("Values", Vector) = (0,0,0,0)
        _Masks ("Masks", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment Probe
            #include "UnityCG.cginc"
            #include "Packages/jp.lilxyzw.liltoon.urp.extensions/Runtime/GeometryBuffer/Material/Shaders/HoSurfaceBufferCommon.hlsl"
            float _ProbeMode, _OwnerA, _OwnerB, _Tags;
            float4 _Values, _Masks;

            float2 LegacyOwnerEncode(uint identityId)
            {
                uint id = identityId & 0xFFFFu;
                return float2((float)((id >> 8) & 0xFFu) / 255.0, (float)(id & 0xFFu) / 255.0);
            }
            uint LegacyOwnerDecode(float2 encoded)
            {
                uint high = (uint)round(saturate(encoded.x) * 255.0);
                uint low = (uint)round(saturate(encoded.y) * 255.0);
                return (high << 8) | low;
            }
            float2 LegacySurfaceOctEncode(float3 n)
            {
                n /= max(1e-6, abs(n.x) + abs(n.y) + abs(n.z));
                float2 res = n.xy;
                if (n.z < 0.0)
                    res = (1.0 - abs(n.yx)) * float2(n.x >= 0.0 ? 1.0 : -1.0, n.y >= 0.0 ? 1.0 : -1.0);
                return res * 0.5 + 0.5;
            }
            float2 LegacyUnityOctEncode(float3 n)
            {
                n *= rcp(max(dot(abs(n), 1.0), 1e-6));
                float t = saturate(-n.z);
                return (n.xy + float2(n.x >= 0.0 ? t : -t, n.y >= 0.0 ? t : -t)) * 0.5 + 0.5;
            }
            float3 LegacySurfaceOctDecode(float2 encoded)
            {
                float2 f = encoded * 2.0 - 1.0;
                float3 n = float3(f.x, f.y, 1.0 - abs(f.x) - abs(f.y));
                float t = saturate(-n.z);
                n.xy += n.xy >= 0.0 ? -t.xx : t.xx;
                return normalize(n);
            }
            float LegacyByte(float value) { return round(clamp(value,0.0,255.0))/255.0; }
            float2 LegacyLane(float id,float tagMask,uint tags,float weight)
            {
                uint mask=(uint)round(max(tagMask,0.0));
                if((tags & mask)==0u) return 0.0;
                return float2(round(clamp(id,0.0,255.0))/255.0,weight);
            }
            float4 Probe(v2f_img input) : SV_Target
            {
                bool legacy=_ProbeMode>=100.0;
                int mode=(int)_ProbeMode-(legacy?100:0);
                uint ownerA=(uint)_OwnerA, ownerB=(uint)_OwnerB, tags=(uint)_Tags;
                if(mode==0)
                {
                    float2 encoded=legacy?LegacyOwnerEncode(ownerA):HoSurfaceOwnerEncode(ownerA);
                    uint decoded=legacy?LegacyOwnerDecode(encoded):HoSurfaceOwnerDecode(encoded);
                    float sampleId=legacy?(float)(ownerA & 0xFFFFu)/65535.0:HoBufferOwnerSampleEncode(ownerA);
                    return float4(encoded,(float)decoded,sampleId);
                }
                if(mode==1)
                {
                    if(legacy) return float4((float)((ownerA>>8u)&255u)/255.0,(float)(ownerA&255u)/255.0,
                        (float)((ownerB>>8u)&255u)/255.0,(float)(ownerB&255u)/255.0);
                    return HoBufferOwnerPairEncode(ownerA,ownerB);
                }
                if(mode==2)
                {
                    float encoded=legacy?LegacyByte(_Values.x):HoBufferByteEncode(_Values.x);
                    float2 lane=legacy?LegacyLane(_Values.y,_Masks.x,tags,_Values.w):HoBufferSemanticLaneEncode(_Values.y,_Masks.x,tags,_Values.w);
                    return float4(encoded,lane,0.0);
                }
                if(mode==3)
                {
                    if(legacy) return float4(LegacyLane(_Values.x,_Masks.x,tags,_Values.w),LegacyLane(_Values.y,_Masks.y,tags,_Values.w));
                    return HoBufferSemanticPairEncode(_Values.xy,_Masks.xy,tags,_Values.w);
                }
                if(mode==4)
                {
                    if(legacy) return float4(LegacySurfaceOctEncode(_Values.xyz),LegacyUnityOctEncode(_Values.xyz));
                    return float4(HoSurfaceOctEncode(_Values.xyz),HoBufferNormalOctEncode(_Values.xyz));
                }
                if(mode==5) return float4(legacy?LegacySurfaceOctDecode(_Values.xy):HoSurfaceOctDecode(_Values.xy),1.0);
                if(mode==6) return float4(legacy?_Values.xyz*0.5+0.5:HoBufferNormalRGBEncode(_Values.xyz),_Values.w);
                if(mode==7)
                {
                    if(legacy) return float4((float)(ownerA&255u)/255.0,saturate(_Values.x),(float)(ownerB&255u)/255.0,saturate(_Values.y));
                    return HoBufferSelectionRowEncode(ownerA,_Values.x,ownerB,_Values.y);
                }
                if(mode==8)
                {
                    uint idA,idB;float coverageA,coverageB;
                    if(legacy)
                    {
                        idA=(uint)round(saturate(_Values.r)*255.0);coverageA=_Values.g;
                        idB=(uint)round(saturate(_Values.b)*255.0);coverageB=_Values.a;
                    }
                    else HoBufferSelectionRowDecode(_Values,idA,coverageA,idB,coverageB);
                    return float4((float)idA,coverageA,(float)idB,coverageB);
                }
                return float4(-1000,-1000,-1000,-1000);
            }
            ENDCG
        }
    }
}
