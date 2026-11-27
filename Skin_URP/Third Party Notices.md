# Third-party notices

The MIT-licensed `HollowAmeChan/lilToon-URP-Extensions` repository supplies the Ho renderer identity layout. The table also records the source of the historical atlas receivers through HoShader `a6a1699`.
The upstream revision for these files is `4c854829f32bd5c25752f763f2ea4a3d969859c1`. The historical Cast sampling copy includes the slice-local bounds fix from `76a4c63d40293439780d757a60fd39c00f883d7b`.

| Upstream file | SHA-256 of upstream Git blob contents |
| --- | --- |
| `Runtime/ShadowCast/Shaders/HoShadowCastSampling.hlsl` (patched revision) | `a69b83154343e4e95654cd14f86781c64d1cd06892a666fe0b461239b0c31a5a` |
| `Runtime/ShadowCast/Shaders/HoShadowCastShaderContract.hlsl` | `811a21b68606d103f9e5a13c7d8a91294253e0a0b74c64c34083b53e81cb89b1` |
| `Runtime/CharacterShadow/Shaders/HoCharacterShadowSampling.hlsl` | `b1e75060ccb97ca7c8f0b012d28a0ec0b69754779059472f9f2a842f10a126f7` |
| `Runtime/RTShadow/Shaders/HoRTShadowSampling.hlsl` | `c8e1bebef3da445482fa6400924bf3e57c843bbbb7cc4237ea7be14fa11bb8ae` |
| `Runtime/ObjectBuffer/Shaders/HoRendererIdentity.hlsl` | `96874a549ea0cd4282f72bd1e4db615310ec3b2fb0479b383620237bfa4eaf2a` |

The historical copies rebase two includes to the bundled files. The Cast receiver used the highest compile-time capacity with the actual light count published by Ho. The Ho producer limited the lights collected for the configured camera tier.

The optional GeometryData outline reader in `Runtime/Shaders/SkinOutline.hlsl` follows `Runtime/GeometryData/Shaders/HoGeometryOutline.hlsl` from the same repository.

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
