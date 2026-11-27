#ifndef HOSHADER_CHARACTER_CAPTURE_INPUT_INCLUDED
#define HOSHADER_CHARACTER_CAPTURE_INPUT_INCLUDED

float4 HoPackCharacterCaptureInput(float4 positionCS, uint owner)
{
    return float4(positionCS.z, owner >> 8u, owner & 255u, 1.0);
}

#if defined(HOSHADER_SKIN_HO_CAPTURE)
    #include "SkinHoBuffers.hlsl"

float4 HoCharacterCaptureInputFragment(SkinVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    // Mirror SkinHoCaptureFragment's Face tag and the coverage in SkinForwardFragment.
    uint owner = SkinHoRendererOwner();
    bool capturesFace = abs(_HoCharacterCaptureMode - 1.0) < 0.5 && (SkinHoPartTags(owner) & 2u) != 0u;
    clip(capturesFace ? 1.0 : -1.0);
    SkinClipCoverage(input.uv);
    return HoPackCharacterCaptureInput(input.positionCS, owner);
}
#elif defined(HOSHADER_EYE_HO_CAPTURE)
    #include "EyeHoBuffers.hlsl"

float4 HoCharacterCaptureInputFragment(EyeVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    // Mirror EyeHoCaptureFragment's Face/Eye routing and optical coverage.
    uint owner = EyeHoOwner();
    uint tags = EyeHoPartTags(owner);
    bool capturesFace = abs(_HoCharacterCaptureMode - 1.0) < 0.5 && (tags & 2u) != 0u;
    bool capturesEye = abs(_HoCharacterCaptureMode - 2.0) < 0.5 && (tags & 8u) != 0u;
    clip(capturesFace || capturesEye ? 1.0 : -1.0);
    EyeDisplayAlpha(input.uv, false);
    return HoPackCharacterCaptureInput(input.positionCS, owner);
}
#endif

#endif
