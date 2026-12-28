// Split-disc filtering for artist-defined near and far focus bands.
// All radii in the intermediates are measured in image heights.
TEXTURE2D(_HoDofNearDisc);
TEXTURE2D(_HoDofFarDisc);
struct HoDiscPair
{
    float4 farLayer : SV_Target0;
    float4 nearLayer : SV_Target1;
};

static const float HoDiscPixel = 2.0 / 1080.0;
float HoMaxDisc() { return max(1e-6, _LayerParams1.z / max(1.0, _ScreenParams.y)); }
float2 HoUnitDisc(int index, int count)
{
    float a = TWO_PI * (float)index / count;
    float s, c;
    sincos(a - radians(_LayerParams2.z), s, c);
    float blades = clamp(round(_LayerParams2.x), 3, 9);
    float halfSector = PI / blades;
    float phi = frac(a / (2 * halfSector)) * (2 * halfSector) - halfSector;
    float edge = lerp(cos(halfSector) / cos(phi), 1, saturate(_LayerParams2.y));
    return float2(c * _ScreenParams.y / _ScreenParams.x, s) * edge;
}

HoDiscPair HoDiscPrepare(Varyings input)
{
    float2 uv = input.texcoord;
    float4 f = 0, n = 0;
    float w = 0;
    [unroll] for (int i = 0; i < 4; i++)
    {
        float2 p = uv + _BlitTexture_TexelSize.xy * (float2(i & 1, i >> 1) - .5);
        float r = SAMPLE_TEXTURE2D_LOD(_HoPostDofRadius, sampler_PointClamp, p, 0).r * HoMaxDisc();
        float3 c = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, p, 0).rgb;
        float k = smoothstep(0, HoDiscPixel, r);
        f.rgb += k * c;
        f.a = max(f.a, r);
        w += k;
        n.rgb += .25 * c;
        n.a = max(n.a, -r);
    }
    f.rgb /= w > .004 ? w : 1;
    HoDiscPair o;
    o.farLayer = f;
    o.nearLayer = n;
    return o;
}

float4 HoFarTap(float2 uv)
{
    return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
}

float4 HoNearTap(float2 uv)
{
    return SAMPLE_TEXTURE2D_LOD(_HoDofNearDisc, sampler_LinearClamp, uv, 0);
}

HoDiscPair HoDiscGather(Varyings input)
{
    float2 uv = input.texcoord;
    float4 f = HoFarTap(uv);
    float4 n = HoNearTap(uv);
    HoDiscPair o;
    o.farLayer = f;
    o.nearLayer = 0;
    float maxDisc = HoMaxDisc();
    float4 foreground = float4(n.rgb, 1);
    float4 background = float4(f.rgb, 1);
    float radius = f.a * (7.0 / 6.0);
    float nearRadius = maxDisc * (7.0 / 12.0);
    float stepWidth = 2 * HoDiscPixel;
    int rings = _LayerParams1.w > .5 ? 3 : 2;
    int samples = 1;
    // The two layers require opposite support tests. Far hits need mutual
    // coverage, while a nearby silhouette can cover either side of an edge.
    float nearSupport = n.a;
    [loop] for (int ring = 1; ring <= rings; ring++)
    {
        int count = 7 * ring;
        samples += count;
        float ringRadius = (7.0 * ring + 1.0) / 22.0;
        [loop] for (int j = 0; j < count; ++j)
        {
            float2 v = HoUnitDisc(j, count) * ringRadius;
            float d = length(float2(v.x * _ScreenParams.x / _ScreenParams.y, v.y));
            [branch] if (radius > 0)
            {
                float4 tap = HoFarTap(uv + v * radius);
                float k = saturate(1 + (min(f.a, tap.a) - radius * d) / stepWidth);
                background += float4(tap.rgb, 1) * k;
            }
            float4 q = HoNearTap(uv + v * nearRadius);
            nearSupport = max(nearSupport, q.a);
            float alpha = saturate(1 + (max(n.a, q.a) - nearRadius * d) / stepWidth);
            foreground += float4(q.rgb, 1) * alpha;
        }
    }
    o.farLayer.rgb = background.rgb / background.a;
    float coverage = saturate(foreground.a / samples * (1 - saturate(_LayerParams8.w)));
    if (nearSupport > 0)
        o.nearLayer = float4(foreground.rgb / foreground.a, 1) * coverage;
    return o;
}

// Preserve bright pinpoints inside the blur disc. Reject samples on the
// in-focus side of an edge instead of spreading a sharp foreground highlight.
float4 HoDiscHighlights(Varyings input) : SV_Target
{
    float2 uv = input.texcoord;
    float4 f = HoFarTap(uv);
    if (f.a < .001) return f;
    [unroll] for (int i = 0; i < 7; ++i)
    {
        float4 q = HoFarTap(uv + HoUnitDisc(i, 7) * (f.a * (2.0/11)));
        if (q.a + HoMaxDisc() * .1 >= f.a) f.rgb = max(f.rgb, q.rgb);
    }
    return f;
}
HoDiscPair HoDiscPolish(Varyings input)
{
    float2 uv = input.texcoord;
    float4 f = HoFarTap(uv);
    float4 n = 0;
    [unroll] for (int i = 0; i < 4; ++i)
    {
        float2 p = uv + _BlitTexture_TexelSize.xy * (float2(i & 1, i >> 1) - .5);
        float4 q = HoFarTap(p);
        if (f.a > 0 && q.a + HoMaxDisc() * .1 >= f.a) f.rgb = max(f.rgb, q.rgb);
        n += HoNearTap(p);
    }
    HoDiscPair o;
    o.farLayer = f;
    o.nearLayer = .25 * n;
    return o;
}

float4 HoDiscComposite(Varyings input) : SV_Target
{
    float2 uv = input.texcoord;
    float4 src = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
    float r = SAMPLE_TEXTURE2D_LOD(_HoPostDofRadius, sampler_PointClamp, uv, 0).r * HoMaxDisc();
    float4 f = SAMPLE_TEXTURE2D_LOD(_HoDofFarDisc, sampler_LinearClamp, uv, 0);
    // When a full-resolution pixel straddles a sharp edge, retain the far
    // sample with least missing coverage. A larger disc is safe on the far side.
    if (r > 0 && f.a < .25 * r)
    {
        [unroll] for (int i = 0; i < 4; ++i)
        {
            float2 p = uv + _BlitTexture_TexelSize.xy * (float2(i & 1, i >> 1) * 2 - 1);
            float4 q = SAMPLE_TEXTURE2D_LOD(_HoDofFarDisc, sampler_PointClamp, p, 0);
            if (q.a > f.a) f = q;
        }
    }
    float4 n = HoNearTap(uv);
    float3 result = lerp(src.rgb, f.rgb, smoothstep(HoDiscPixel, 2*HoDiscPixel, r));
    result = n.rgb + result * (1 - saturate(n.a));
    return float4(lerp(src.rgb, result, saturate(_Intensity) * HoPostSceneResolveLayerMask(uv)), src.a);
}
