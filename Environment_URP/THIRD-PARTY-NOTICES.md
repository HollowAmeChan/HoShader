# Third-party notices

The [Unity skybox notice](Runtime/Sky/Unity-Skybox-LICENSE.md) covers the Cubemap and 6-Sided sky shaders.

## Historical Ho ShadowCast receiver

`ShaderLibrary/Shadow/Receiver/HoShadowCastSampling.hlsl` and
`ShaderLibrary/Shadow/Receiver/HoShadowCastShaderContract.hlsl` in HoShader
`a6a1699` were sourced from
lilToon URP Extensions commit `995742bbb347f71cde07374ce8e190fb0116cb2d`.
The environment copy selected a fixed upper bound for the published arrays and
allowed the caller to set the minimum per-light visibility. Both receiver copies
checked coverage in slice-local UV before atlas packing.

MIT License

Copyright (c) 2026 lilToon URP Extensions contributors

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

