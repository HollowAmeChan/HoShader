// Opaque raw-role visibility port of the actually validated original PS branch.
// No atlas production, owner synthesis, geometry-normal fallback, CMM or HairT.
// Original PS: 1F30E122A6D9C3257FDC2CC3BDC2B72EF60F7D1926138F89DBD6962C7FA24C52.
#ifndef ENDFIELD_NATIVE_ROLE_SHADOW_RESOLVE_INCLUDED
#define ENDFIELD_NATIVE_ROLE_SHADOW_RESOLVE_INCLUDED
cbuffer EndfieldRoleTransformVariables : register(b0) { float4 EFRR_Transform[45]; };
cbuffer EndfieldRoleShaderVariablesGlobal : register(b1) { float4 EFRR_Global[106]; };
cbuffer EndfieldRoleShadowData : register(b3) { float4 EFRR_Shadow[395]; };
Texture2D<float4> _EFRR_Depth : register(t0);
Texture2D<float4> _EFRR_Atlas : register(t2);
Texture2D<float4> _EFRR_Owner : register(t5);
Texture2D<float4> _EFRR_Normal : register(t6);
SamplerState sampler_EFRR_Depth : register(s0);
SamplerState sampler_EFRR_Atlas : register(s1);

static const float EFRR_Poisson[64] = {
 -0.3996559083461761474609375, 0.91666519641876220703125, -0.94201624393463134765625, -0.39906215667724609375,
 0.12451229989528656005859375, -0.992218077182769775390625, 0.94558608531951904296875, -0.768907248973846435546875,
 0.8523542881011962890625, 0.5229647159576416015625, -0.094184100627899169921875, -0.929388701915740966796875,
 -0.22931249439716339111328125, 0.973352909088134765625, 0.34495937824249267578125, 0.29387760162353515625,
 -0.772406101226806640625, 0.63512897491455078125, -0.91588580608367919921875, 0.4577143192291259765625,
 0.7927525043487548828125, -0.60954368114471435546875, -0.8154423236846923828125, -0.87912464141845703125,
 -0.578049719333648681640625, 0.816001594066619873046875, -0.38277542591094970703125, 0.2767684459686279296875,
 -0.831129610538482666015625, -0.55607879161834716796875, 0.9748439788818359375, 0.7564837932586669921875,
 0.8077948093414306640625, 0.589463770389556884765625, 0.4432332515716552734375, -0.9751155376434326171875,
 0.47141540050506591796875, 0.88191127777099609375, 0.5374298095703125, -0.473734200000762939453125,
 -0.3139738142490386962890625, -0.949431717395782470703125, -0.2649691104888916015625, -0.418930232524871826171875,
 -0.94500672817230224609375, -0.3270510137081146240234375, 0.79197514057159423828125, 0.19090187549591064453125,
 -0.1850374042987823486328125, -0.982731521129608154296875, -0.24188840389251708984375, 0.997065067291259765625,
 -0.9337558746337890625, 0.35791051387786865234375, -0.8140995502471923828125, 0.91437590122222900390625,
 -0.997614085674285888671875, 0.069036297500133514404296875, 0.1998412609100341796875, 0.786413669586181640625,
 0.3061277866363525390625, 0.951990425586700439453125, 0.14383161067962646484375, -0.141007900238037109375
};

precise float3 EFRR_DecodeNormal(float2 encoded)
{
    precise float2 xz = mad(encoded, 2.0, -1.0);
    precise float y = 1.0 - dot(abs(xz), 1.0.xx);
    if (y < 0.0)
        xz = float2(xz.x >= 0.0 ? 1.0 : -1.0, xz.y >= 0.0 ? 1.0 : -1.0) * (1.0 - abs(xz.yx));
    return float3(xz.x, y, xz.y) * rsqrt(dot(float3(xz.x,y,xz.y),float3(xz.x,y,xz.y)));
}

precise float3 EFRR_WorldPosition(uint2 pixel)
{
    precise float2 invSize = EFRR_Global[0].zw;
    precise float rawDepth = _EFRR_Depth.SampleLevel(sampler_EFRR_Depth, (float2(pixel)+0.5)*invSize, 0).x;
    precise float x = mad(float(pixel.x)*invSize.x, 2.0, -1.0);
    precise float y = -mad(float(pixel.y)*invSize.y, 2.0, -1.0);
    precise float4 world = mad(EFRR_Transform[26],rawDepth,
        mad(EFRR_Transform[24],x,EFRR_Transform[25]*y)) + EFRR_Transform[27];
    return world.xyz/world.w;
}

precise float EFRR_RawRole(uint2 pixel)
{
    precise float4 owner = _EFRR_Owner.Load(int3(pixel,0));
    uint packed = uint(mad(owner.x,1023.0,0.5))
        | (uint(mad(owner.y,1023.0,0.5)) << 10)
        | (uint(mad(owner.z,1023.0,0.5)) << 20)
        | (uint(mad(owner.w,3.0,0.5)) << 30);
    precise float role = log2(float(packed))-8.0;
    if (!(role >= 0.0 && role < EFRR_Shadow[234].z)) return 1.0;
    uint index = uint(int(role));
    precise float3 normal = EFRR_DecodeNormal(_EFRR_Normal.Load(int3(pixel,0)).xy);
    precise float3 light = EFRR_Shadow[index+203].xyz;
    precise float grazing = 1.0 - min(max(dot(normal,light),0.0),0.89999997615814208984375);
    precise float2 bias = grazing*EFRR_Shadow[index+188].xy;
    precise float3 world = mad(normal,bias.y,mad(-light,bias.x,EFRR_WorldPosition(pixel)));
    uint matrixBase = index*4+128;
    precise float3 shadow = mad(EFRR_Shadow[matrixBase+2].xyz,world.z,
        mad(EFRR_Shadow[matrixBase].xyz,world.x,EFRR_Shadow[matrixBase+1].xyz*world.y)) + EFRR_Shadow[matrixBase+3].xyz;
    shadow.z = max(shadow.z,0.00999999977648258209228515625);
    if (shadow.z >= 1.0 || any(shadow.xy <= 0.0) || any(shadow.xy >= 1.0)) return 1.0;
    precise float4 tile = EFRR_Shadow[index+218];
    precise float2 atlasUV = mad(shadow.xy,tile.zw,tile.xy);
    uint phase = ((pixel.x&3u)<<2u) | (pixel.y&3u);
    precise float2 rotation = float2(EFRR_Poisson[phase*4],EFRR_Poisson[phase*4+1]);
    precise float2 radius = (4.0*EFRR_Shadow[233].x).xx;
    precise float gapSum=0.0, count=0.0;
    [loop] for (uint tap=0;tap<16;tap++)
    {
        precise float a=EFRR_Poisson[tap*4+2], b=EFRR_Poisson[tap*4+3];
        precise float2 offset=float2(dot(float2(a,b),float2(rotation.x,-rotation.y)),dot(float2(b,a),rotation));
        precise float4 delta=_EFRR_Atlas.GatherRed(sampler_EFRR_Atlas,mad(offset,radius,atlasUV))-shadow.z;
        precise float4 blockers=step(0.0,delta);
        gapSum+=dot(delta,blockers);
        count+=dot(blockers,1.0.xxxx);
    }
    precise float centered=mad(count,0.03125,-1.0);
    precise float side=sign(centered);
    precise float t=mad(-side,centered,1.0), t2=t*t;
    // The source's zero-count reciprocal reaches saturate(NaN)=0; the guarded
    // endpoint below has the same final result without an undefined intermediate.
    precise float normalizedGap=count>0.0?saturate((gapSum/count)/shadow.z):0.0;
    precise float shape=mad(normalizedGap,mad(-t2,t,t),t*t2);
    precise float visibility=min(mad(-side*(1.0-shape),0.5,0.5),1.0);
    return visibility;
}

precise float4 EndfieldRoleResolveVS(uint id : SV_VertexID) : SV_Position
{
    precise float2 uv = float2((id << 1u) & 2u, id & 2u);
    return float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
}

precise float2 EndfieldRoleResolvePS(float4 position : SV_Position) : SV_Target0
{
    uint2 pixel = uint2(position.xy);
    // The producer validates original forced-scene row35=(...,1,w>=.99).
    precise float scene = mad(EFRR_Shadow[34].x, min(EFRR_Shadow[35].z, 1.0) - 1.0, 1.0);
    return float2(scene, EFRR_RawRole(pixel));
}
#endif
