#ifndef HOSHADER_ENDFIELD_CHARACTER_SHADOW_FILTER_INCLUDED
#define HOSHADER_ENDFIELD_CHARACTER_SHADOW_FILTER_INCLUDED
// Current-geometry adapter around the already recovered role filter. The
// Poisson pattern, GatherRed blocker arithmetic and nonlinear visibility are
// the original EFRR filter; no user strength or generic screen multiply occurs.
Texture2D<float4> _EndfieldCharacterRoleAtlas;
SamplerState sampler_EndfieldCharacterRoleAtlas;
float4x4 _EndfieldCharacterRoleWorldToShadow;
float4 _EndfieldCharacterRoleLightRay;
float4 _EndfieldCharacterRoleBias;
float4 _EndfieldCharacterRoleAtlasInfo;
float4 _EndfieldCharacterRoleTile;
float _EndfieldCharacterDirectionalStrength;
static const float2 EFCS_Rotation[16] = {
float2(-.3996559083461761,.9166651964187622),float2(.12451229989528656,-.9922180771827698),
float2(.8523542881011963,.5229647159576416),float2(-.2293124943971634,.9733529090881348),
float2(-.7724061012268066,.6351289749145508),float2(.7927525043487549,-.6095436811447144),
float2(-.5780497193336487,.8160015940666199),float2(-.8311296105384827,-.5560787916183472),
float2(.8077948093414307,.5894637703895569),float2(.4714154005050659,.8819112777709961),
float2(-.3139738142490387,-.9494317173957825),float2(-.9450067281723022,-.3270510137081146),
float2(-.18503740429878235,-.9827315211296082),float2(-.9337558746337891,.35791051387786865),
float2(-.9976140856742859,.06903629750013351),float2(.30612778663635254,.9519904255867004)};
static const float2 EFCS_Disk[16] = {
float2(-.9420162439346313,-.3990621566772461),float2(.945586085319519,-.7689072489738464),
float2(-.09418410062789917,-.929388701915741),float2(.3449593782424927,.29387760162353516),
float2(-.9158858060836792,.457714319229126),float2(-.8154423236846924,-.879124641418457),
float2(-.3827754259109497,.27676844596862793),float2(.9748439788818359,.756483793258667),
float2(.4432332515716553,-.9751155376434326),float2(.5374298095703125,-.47373420000076294),
float2(-.2649691104888916,-.4189302325248718),float2(.7919751405715942,.19090187549591064),
float2(-.2418884038925171,.9970650672912598),float2(-.8140995502471924,.914375901222229),
float2(.19984126091003418,.7864136695861816),float2(.14383161067962646,-.1410079002380371)};

precise float EndfieldCurrentRoleVisibility(float3 positionWS,float3 normalWS,uint2 pixel)
{
    precise float3 light=_EndfieldCharacterRoleLightRay.xyz;
    precise float grazing=1.0-min(max(dot(normalWS,light),0.0),.8999999761581421);
    precise float2 bias=grazing*_EndfieldCharacterRoleBias.xy;
    precise float3 world=mad(normalWS,bias.y,mad(-light,bias.x,positionWS));
    precise float3 shadow=mul(_EndfieldCharacterRoleWorldToShadow,float4(world,1)).xyz;
    shadow.z=max(shadow.z,.009999999776482582);
    if(shadow.z>=1.0||any(shadow.xy<=0)||any(shadow.xy>=1))return 1;
    precise float2 uv=mad(shadow.xy,_EndfieldCharacterRoleTile.zw,_EndfieldCharacterRoleTile.xy);
    uint phase=((pixel.x&3u)<<2u)|(pixel.y&3u);
    precise float2 rotation=EFCS_Rotation[phase];
    precise float2 radius=(4.0*_EndfieldCharacterRoleAtlasInfo.x).xx;
    precise float gapSum=0,count=0;
    [loop]for(uint tap=0;tap<16;tap++)
    {
        precise float2 disk=EFCS_Disk[tap];
        precise float2 offset=float2(dot(disk,float2(rotation.x,-rotation.y)),dot(disk.yx,rotation));
        precise float4 delta=_EndfieldCharacterRoleAtlas.GatherRed(sampler_EndfieldCharacterRoleAtlas,mad(offset,radius,uv))-shadow.z;
        precise float4 blockers=step(0.0,delta);
        gapSum+=dot(delta,blockers);count+=dot(blockers,1.0.xxxx);
    }
    precise float centered=mad(count,.03125,-1.0),side=sign(centered);
    precise float t=mad(-side,centered,1.0),t2=t*t;
    precise float normalizedGap=count>0?saturate((gapSum/count)/shadow.z):0;
    precise float shape=mad(normalizedGap,mad(-t2,t,t),t*t2);
    return min(mad(-side*(1.0-shape),.5,.5),1.0);
}
#endif
