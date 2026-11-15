#ifndef HOSHADER_ENDFIELD_OVERLAY_FOG_INCLUDED
#define HOSHADER_ENDFIELD_OVERLAY_FOG_INCLUDED
// Original Overlay native10 DXBC 9E1BD3475192742442220517D800817623BE3280DA01DDC38FACC1D52C5AB626.
// Complete original fog-alpha block. Only symbols and texture syntax adapted;
// arithmetic/order/branch thresholds are retained, including volumetric input.
float EndfieldOverlayFogAlpha(float _245,float3 TEXCOORD_1,float4 gl_FragCoord)
{
    uint _126 = uint(gl_FragCoord.x), _127 = uint(gl_FragCoord.y);
    float _170 = float(_126), _171 = float(_127);
    float _419;
    if (_EndfieldCharacterParams12.w < 0.5f)
    {
        bool _268 = 0.0f == _EndfieldOverlayFrame.y;
        uint _290 = asuint(_EndfieldOverlaySourceCameraBackward.x);
        uint _295 = asuint(_EndfieldOverlaySourceCameraBackward.y);
        uint _300 = asuint(_EndfieldOverlaySourceCameraBackward.z);
        float _306 = asfloat(_268 ? asuint(((-0.0f) - TEXCOORD_1.x) + _EndfieldOverlaySourceCamera.x) : _290);
        float _308 = asfloat(_268 ? asuint(((-0.0f) - TEXCOORD_1.y) + _EndfieldOverlaySourceCamera.y) : _295);
        float _310 = asfloat(_268 ? asuint(((-0.0f) - TEXCOORD_1.z) + _EndfieldOverlaySourceCamera.z) : _300);
        float _317 = dot(float3((-0.0f) - _306, (-0.0f) - _308, (-0.0f) - _310), float3((-0.0f) - _306, (-0.0f) - _308, (-0.0f) - _310));
        float _322 = rsqrt(max(_317, 9.9999999392252902907785028219223e-09f));
        float _323 = _317 * _322;
        float _327 = _322 * ((-0.0f) - _306);
        float _328 = _322 * ((-0.0f) - _308);
        float _329 = _322 * ((-0.0f) - _310);
        float _351 = max(mad(TEXCOORD_1.y, _EndfieldOverlayFog[3].w, _EndfieldOverlayFog[4].w), 0.00999999977648258209228515625f);
        float _375 = (((((-0.0f) - exp2(_351 * (-1.44269502162933349609375f))) + 1.0f) / _351) * exp2(mad(TEXCOORD_1.y, _EndfieldOverlayFog[3].w, _EndfieldOverlayFog[5].w) * 1.44269502162933349609375f)) * ((-0.0f) - max(mad(_323, _EndfieldOverlayFog[1].w, (-0.0f) - _EndfieldOverlayFog[0].w), 0.0f));
        float _388 = exp2((_375 * _EndfieldOverlayFog[2].x) * 1.44269502162933349609375f);
        float _389 = exp2((_375 * _EndfieldOverlayFog[2].y) * 1.44269502162933349609375f);
        float _390 = exp2((_375 * _EndfieldOverlayFog[2].z) * 1.44269502162933349609375f);
        float _396 = dot(float3(_327, _328, _329), float3(_EndfieldOverlayFog[1].xyz));
        float _413 = mad(_EndfieldOverlayFog[2].w, _EndfieldOverlayFog[2].w, 1.0f) + ((-0.0f) - dot(_396.xx, _EndfieldOverlayFog[2].w.xx));
        float _970;
        float _971;
        float _972;
        float _973;
        if (0.0f < _EndfieldOverlayFog[12].z)
        {
            uint _493 = (_127 * 1664525u) + 1013904223u;
            uint _495 = ((7u & uint(_EndfieldOverlayFrame.x)) * 1664525u) + 1013904223u;
            uint _497 = (_493 * _495) + ((_126 * 1664525u) + 1013904223u);
            uint _499 = (_495 * _497) + _493;
            uint _501 = (_497 * _499) + _495;
            uint _503 = (_499 * _501) + _497;
            float _507 = dot(float3(_327, _328, _329), float3((-0.0f) - asfloat(_290), (-0.0f) - asfloat(_295), (-0.0f) - asfloat(_300)));
            float _516 = TEXCOORD_1.y + ((-0.0f) - _EndfieldOverlaySourceCamera.y);
            float _527 = asfloat(asuint(1.0f / _507) & ((5.9604644775390625e-08f < _507) ? 4294967295u : 0u)) * _EndfieldOverlayFog[12].w;
            float _528 = 1.0f / _323;
            float _529 = _527 * _528;
            float _533 = mad(_529, _516, _EndfieldOverlaySourceCamera.y);
            float _535 = mad((-0.0f) - _529, _516, _516);
            float _537 = mad((-0.0f) - _527, _528, 1.0f);
            float _549 = max(_535 * _EndfieldOverlayFog[9].x, -127.0f);
            float _560 = max(_535 * _EndfieldOverlayFog[6].z, -127.0f);
            float _613 = mad(exp2((-0.0f) - max((_533 + ((-0.0f) - _EndfieldOverlayFog[6].x)) * _EndfieldOverlayFog[6].z, -127.0f)) * _EndfieldOverlayFog[6].y, asfloat((5.9604644775390625e-08f < abs(_560)) ? asuint((((-0.0f) - exp2((-0.0f) - _560)) + 1.0f) / _560) : asuint(mad((-0.0f) - _560, 0.2402265071868896484375f, 0.693147182464599609375f))), asfloat((5.9604644775390625e-08f < abs(_549)) ? asuint((((-0.0f) - exp2((-0.0f) - _549)) + 1.0f) / _549) : asuint(mad((-0.0f) - _549, 0.2402265071868896484375f, 0.693147182464599609375f))) * (exp2((-0.0f) - max((_533 + ((-0.0f) - _EndfieldOverlayFog[9].z)) * _EndfieldOverlayFog[9].x, -127.0f)) * _EndfieldOverlayFog[9].y));
            float _625 = clamp(mad(_323, _EndfieldOverlayFog[7].w, _EndfieldOverlayFog[7].z), 0.0f, 1.0f);
            float _638 = min(_625 + (clamp(mad(_323, _EndfieldOverlayFog[7].y, _EndfieldOverlayFog[7].x), 0.0f, 1.0f) + max(min(exp2((-0.0f) - ((_323 * _537) * _613)), 1.0f), _EndfieldOverlayFog[8].w)), 1.0f);
            float4 _684 = SAMPLE_TEXTURE3D_LOD(_EndfieldOverlayScattering,sampler_LinearClamp, float3(mad(mad(float(_503 >> 16u), 3.05180437862873077392578125e-05f, -1.0f), _EndfieldOverlayFog[16].w, _170) * _EndfieldOverlayFog[14].x, mad(mad(float(((_501 * _503) + _499) >> 16u), 3.05180437862873077392578125e-05f, -1.0f), _EndfieldOverlayFog[16].w, _171) * _EndfieldOverlayFog[14].y, (log2(mad(1.0f / gl_FragCoord.w, _EndfieldOverlayFog[13].x, _EndfieldOverlayFog[13].y)) * _EndfieldOverlayFog[13].z) / _EndfieldOverlayFog[12].z), 0.0f);
            float _701 = clamp(((1.0f / gl_FragCoord.w) + ((-0.0f) - _EndfieldOverlayFog[15].z)) * 1000000.0f, 0.0f, 1.0f);
            float _709 = mad(_701, _684.w + (-1.0f), 1.0f);
            float _711 = ((-0.0f) - _638) + 1.0f;
            float _731 = exp2(log2(clamp(dot(float3((-0.0f) - _327, (-0.0f) - _328, (-0.0f) - _329), float3(_EndfieldOverlayFog[10].xyz)), 0.0f, 1.0f)) * _EndfieldOverlayFog[11].w);
            float _751 = ((-0.0f) - min(exp2((-0.0f) - (max(mad(_537, _323, (-0.0f) - _EndfieldOverlayFog[10].w), 0.0f) * _613)), 1.0f)) + 1.0f;
            float _756 = ((-0.0f) - _625) + 1.0f;
            _970 = _638 * _709;
            _971 = mad(mad(_EndfieldOverlayFog[8].y, _711, _756 * (_751 * (_731 * _EndfieldOverlayFog[11].y))), _709, mad(_701, _684.y + (-0.0f), 0.0f));
            _972 = mad(mad(_EndfieldOverlayFog[8].x, _711, _756 * (_751 * (_731 * _EndfieldOverlayFog[11].x))), _709, mad(_701, _684.x + (-0.0f), 0.0f));
            _973 = mad(mad(_EndfieldOverlayFog[8].z, _711, _756 * (_751 * (_731 * _EndfieldOverlayFog[11].z))), _709, mad(_701, _684.z + (-0.0f), 0.0f));
        }
        else
        {
            float _778 = TEXCOORD_1.y + ((-0.0f) - _EndfieldOverlaySourceCamera.y);
            float _783 = max(_778 * _EndfieldOverlayFog[6].z, -127.0f);
            float _788 = max(_778 * _EndfieldOverlayFog[9].x, -127.0f);
            float _854 = mad(exp2((-0.0f) - max((_EndfieldOverlaySourceCamera.y + ((-0.0f) - _EndfieldOverlayFog[6].x)) * _EndfieldOverlayFog[6].z, -127.0f)) * _EndfieldOverlayFog[6].y, asfloat((5.9604644775390625e-08f < abs(_783)) ? asuint((((-0.0f) - exp2((-0.0f) - _783)) + 1.0f) / _783) : asuint(mad((-0.0f) - _783, 0.2402265071868896484375f, 0.693147182464599609375f))), asfloat((5.9604644775390625e-08f < abs(_788)) ? asuint((((-0.0f) - exp2((-0.0f) - _788)) + 1.0f) / _788) : asuint(mad((-0.0f) - _788, 0.2402265071868896484375f, 0.693147182464599609375f))) * (exp2((-0.0f) - max((_EndfieldOverlaySourceCamera.y + ((-0.0f) - _EndfieldOverlayFog[9].z)) * _EndfieldOverlayFog[9].x, -127.0f)) * _EndfieldOverlayFog[9].y));
            float _865 = clamp(mad(_323, _EndfieldOverlayFog[7].w, _EndfieldOverlayFog[7].z), 0.0f, 1.0f);
            float _877 = min(_865 + (clamp(mad(_323, _EndfieldOverlayFog[7].y, _EndfieldOverlayFog[7].x), 0.0f, 1.0f) + max(min(exp2((-0.0f) - (_323 * _854)), 1.0f), _EndfieldOverlayFog[8].w)), 1.0f);
            float _879 = ((-0.0f) - _877) + 1.0f;
            float _897 = exp2(log2(clamp(dot(float3((-0.0f) - _327, (-0.0f) - _328, (-0.0f) - _329), float3(_EndfieldOverlayFog[10].xyz)), 0.0f, 1.0f)) * _EndfieldOverlayFog[11].w);
            float _917 = ((-0.0f) - min(exp2((-0.0f) - (max(mad(_317, _322, (-0.0f) - _EndfieldOverlayFog[10].w), 0.0f) * _854)), 1.0f)) + 1.0f;
            float _922 = ((-0.0f) - _865) + 1.0f;
            _970 = _877;
            _971 = mad(_EndfieldOverlayFog[8].y, _879, _922 * (_917 * (_897 * _EndfieldOverlayFog[11].y)));
            _972 = mad(_EndfieldOverlayFog[8].x, _879, _922 * (_917 * (_897 * _EndfieldOverlayFog[11].x)));
            _973 = mad(_EndfieldOverlayFog[8].z, _879, _922 * (_917 * (_897 * _EndfieldOverlayFog[11].z)));
        }
        float _982 = mad(_396, _396, 1.0f) * 0.0596831031143665313720703125f;
        float _1011 = mad((-0.0f) - _EndfieldOverlayFog[2].w, _EndfieldOverlayFog[2].w, 1.0f) / max((_413 * 12.56637096405029296875f) * sqrt(_413), 0.001000000047497451305389404296875f);
        _419 = ((((-0.0f) - clamp(dot(float3(mad((clamp(mad(_EndfieldOverlayFog[4].x, _1011, mad(_EndfieldOverlayFog[3].x, _982, _EndfieldOverlayFog[5].x)), 0.0f, 1.0f) * 255.0f) * (((-0.0f) - _388) + 1.0f), _970, _972), mad((clamp(mad(_EndfieldOverlayFog[4].y, _1011, mad(_EndfieldOverlayFog[3].y, _982, _EndfieldOverlayFog[5].y)), 0.0f, 1.0f) * 255.0f) * (((-0.0f) - _389) + 1.0f), _970, _971), mad((clamp(mad(_EndfieldOverlayFog[4].z, _1011, mad(_EndfieldOverlayFog[3].z, _982, _EndfieldOverlayFog[5].z)), 0.0f, 1.0f) * 255.0f) * (((-0.0f) - _390) + 1.0f), _970, _973)), 0.3333333432674407958984375f.xxx), 0.0f, 1.0f)) + 1.0f) * dot(float3(_970 * _388, _970 * _389, _970 * _390), 0.3333333432674407958984375f.xxx)) * _245;
    }
    else
    {
        _419 = _245;
    }
    return _419;
}
#endif
