#ifndef HO_CHARACTER_BLUR_TILES
#define HO_CHARACTER_BLUR_TILES
TEXTURE2D_FLOAT(_HoCharacterBlurTiles);

// The producer reads the unblurred image once. Include the complete footprint
// of every preceding blur, with a guard for bilinear taps and UV rounding.
bool HoCharacterBlurEmpty(float2 uv, float2 size, float reach)
{
    if (reach <= 0 || any(size < 128)) return false;
    uint2 tile = (uint2)min(uv * size, size - 1) >> 6;
    return LOAD_TEXTURE2D(_HoCharacterBlurTiles, tile).r >= reach;
}
#endif
