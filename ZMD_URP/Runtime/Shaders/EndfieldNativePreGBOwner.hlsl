#ifndef HOSHADER_ENDFIELD_NATIVE_PREGB_OWNER_INCLUDED
#define HOSHADER_ENDFIELD_NATIVE_PREGB_OWNER_INCLUDED

// Original PreGB PS o2: preserve all32 source bits across R10G10B10A2.
// This is a typed UNorm render target encoder, not float bit reinterpretation.
float4 EndfieldNativePreGBOwnerEncode(uint packed)
{
    uint4 channels=uint4(packed&1023u,(packed>>10u)&1023u,
        (packed>>20u)&1023u,packed>>30u);
    return float4(channels)*float4(asfloat(0x3a802008u).xxx,asfloat(0x3eaaaaabu));
}
#endif
