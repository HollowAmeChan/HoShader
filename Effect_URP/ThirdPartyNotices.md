# Third-party notices

## lilToon

MatCap and Rim Light code in `Runtime/Shaders/effect_surface_effects.hlsl` is adapted from lilToon's `lil_common_functions.hlsl`, `lil_common_frag.hlsl` and `lil_common_macro.hlsl`. The HDR Hex normalization in `Editor/HoEffectURPColorDrawer.cs` follows `lilHDRDrawer` from `lilToonPropertyDrawer.cs`.
Source: https://github.com/lilxyzw/lilToon

Outline vertex-colour decoding is compatible with lilToon's `lilGetOutlineVertexColorVector` and HoUnityTools' TBN/RGBA encoder, including the default black/white fallback.

These portions retain the following MIT licence; they are not relicensed under the package's custom distribution licence.
MIT License

Copyright (c) 2020-2024 lilxyzw

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
