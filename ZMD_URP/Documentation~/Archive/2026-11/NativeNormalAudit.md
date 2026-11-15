# Native Body / Cloth / Face normal construction

`Runtime/Shaders/EndfieldNativeNormalCore.hlsl` preserves the selected original Body, Cloth01/03/04 and Face normal operations. `EndfieldInput.hlsl` calls it only for native material paths. The integrating forward and depth-normal passes must supply the actual source front/back factor; the helper deliberately does not infer facing from a flipped normal.

## Original contracts

The authority is the release selected-program output in the ignored `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/SymbolHLSL/` directory. Exact program/reflection links are audited separately in `NativeProgramReflectionAudit.md`.

| Selected program | Packed normal sample | Mapped world normal | Geometric world normal | Source SHA256 |
|---|---|---|---|---|
| Body01 | `_335` | `_468/_469/_470` | `_496/_497/_498` | `DD0817BC3F4CB61BBE0CCF07CA162CD1150784D2B1BF0AF9A799733DE98B2092` |
| Cloth01 | `_319` | `_447/_448/_449` | `_475/_476/_477` | `CBCF97C248A2DAB46904914B810E528FC1D2B886825E74787BD4A3597F3CAD19` |
| Cloth03 | `_319` | `_447/_448/_449` | `_475/_476/_477` | `E642F65E21C0542EDD0E6C4BAEEDC712A8297F8005BC5C0D4E105B0153834F10` |
| Cloth04 | `_321` | `_462/_463/_464` | `_490/_491/_492` | `FFA50A5A7ECBC3D43EDF9D340F92A7EA4CAD8FD2E729BDEF2EDB2B23B4F716E7` |
| Face01 | no `_BumpMap` consumer | `_557/_558/_559` | same | `DDAC8BF1506AFAD260CA0AE8F924F96EB1AD4B3F949D161AB6B05B913CA1903B` |

Body and Cloth decode XY as `2 * float2(packed.r * packed.a, packed.g) - 1`. Alpha multiplication is material content, not an optional normal importer convention. Reconstruct `z=max(sqrt(1-min(dot(xy,xy),1)),1.0000000168623835e-16)` **before** multiplying XY by `_BumpScale`.

The original mapped normal combines directly with the raster-interpolated vertex values:

```hlsl
b = cross(rawN, rawT.xyz) * rawT.w;
combined = z * rawN + x * rawT.xyz + y * b;
mapped = combined * rsqrt(max(dot(combined, combined), FLT_MIN));
mapped *= front ? 1 : (2 * _BackFaceNormalFlip - 1);
```

Production retains the original nested `mad` ordering. Neither N nor T may be independently normalized before this combination. Three individually orthonormal vertex frames generally interpolate to a frame whose vectors have unequal non-unit lengths and non-zero dot product. Premature normalization changes the source function even on an otherwise valid mesh.

Face01 has no selected-program bump-map consumer. Its geometric normal is `rawN * rsqrt(dot(rawN,rawN))`, followed by the same front/back factor; there is no `FLT_MIN` floor in that operation. The current original-material importer represents this no-map Face path with `_BumpScale=0`. The native Face caller therefore uses `EndfieldNativeNormalCoreGeometric` directly for that configuration. It does not send Face through a fabricated tangent-normal decoder.

The factor is applied **after** normalization. A fractional `_BackFaceNormalFlip` intentionally changes the returned backface-normal length; normalizing again after the factor would erase that behavior.

## Scope and compatibility

The raw-TBN mapped branch requires original normal encoding (`_NormalEncoding>0.5`) and either native Body/Face (`_SkinNative>0.5` with the corresponding material type) or native Cloth (`_NativeIllumination>0.5`, Cloth type). The native no-map Face path is identified independently by its zero bump scale. Generic imported materials retain their existing Unity normal decoding and normalized tangent-frame behavior.

Hair/HairT use their separate `EndfieldHairCore.hlsl` production path and are documented in `HairCoreNativeAudit.md`. This change does not reinterpret their diffuse/specular channels.

## Independent original-source expectations

The ignored derivation workspace is `D:/ZMD_unpack/work/native_normal_validation/`. `prepare_native_normal.py` resolves the actual original PS assignment dependencies at the explicit sample/frame cutpoints above. It binds the packed sample, raw interpolated N/T, bump scale, facing and backface property to the original expression interpreter. Expected values are not obtained by calling or retyping the production helper.

The predeclared CPU check passes 2,160 fixtures and 25,920 scalar comparisons, maximum absolute error 0 at tolerance `2e-10`. Inputs and source literals are float32; CPU intermediate algebra is double. Coverage is 240 unit-frame controls, 960 nearby interpolated frames and 960 broad interpolated frames, across all five selected programs. The interpolated fixtures are barycentric combinations of three unit orthogonal vertex frames.

Eight mutations are rejected: discarded normal alpha, prematurely normalized N, prematurely normalized T, XY scaling before Z reconstruction, scaling reconstructed Z, discarded tangent handedness, discarded front/back factor and geometric backface scaling before normalization. Synthetic fixture differences establish algebraic non-equivalence, not the current model's image-error magnitude.

DXC strict compilation (`-WX -Ges -O3`) passes the compute, actual raster vertex and actual raster fragment entry points. The Unity 6000.3.15f1 reference-assembly C# compilation also passes with warnings treated as errors. These are static checks; they are not GPU execution evidence.

## Frozen compute and real raster checks

Entry: `HoShader.ZMD.Tests.EndfieldNativeNormalGpuChecks.Run` in `Tests~/ZMD_URP/Editor/EndfieldNativeNormalGpuChecks.cs`.

The runner freezes the source fixture, numerical transport, production helper, production Input caller, compute wrapper, raster wrapper and independent raster oracle hashes before dispatch. The production helper SHA256 is `495F631AF4F75C0A4EE1B6BA99ADE5F846DDD99F89E8766F26B4D91819834BFA`; the original assignment-derived raster oracle SHA256 is `0D2C2EA63AF0AECF61737E6749EC609066B1007EE2C0712D94EFE2A5788D1AAC`.

Compute transports four input float4s (raw N/front flag; raw T/handedness; packed normal; scale/backface flip/family) and writes mapped normal, geometric normal, tangent normal and four exact write tags. It checks all 25,920 numerical components at a fixed `1e-4` absolute GPU tolerance, four tags per row, two untouched NaN guard vectors and rejection of NaN/wrong-tag comparator mutations.

The raster test draws actual three-vertex triangles into a 16×16 linear ARGBFloat target. Clip W values are 1, 2 and 3. Vertex N/T are individually unit and orthogonal; interpolants use the same `half3` N and `half4` T declarations as production. Real `SV_IsFrontFace` supplies the front/back state. Five original programs × two windings × four backface-flip values × two tangent signs yield 80 cases. It compares the production helper output with an independently generated original-assignment oracle at every covered pixel, separately reads raw interpolated N/T, and compares ordinary perspective barycentrics against `noperspective` barycentrics. A passing case requires actual non-unit/non-orthogonal interpolants and a measurable perspective/affine difference.

The raster path also actually draws eight incorrect GPU implementations and requires a numerical witness for each: N normalization, T normalization, dropped alpha, Z scaling, dropped factor, Face factor before normalization, dropped tangent sign and Z reconstruction after XY scaling. Both front and back faces must be observed. Ten representative family/winding pairs save original and production float EXR readbacks.

Original game assignment code is kept only in the ignored unpack workspace, not the UPM or Git. At test time the oracle is loaded from `ENDFIELD_NATIVE_NORMAL_ORACLE`, or the documented local derivation path when unset, and copied into the isolated test project's temporary Assets folder. Its exact bytes are checked before use; temporary assets are removed after the run. Numeric fixtures and a resource-free wrapper can be versioned without redistributing the original shader.

The serialized real GPU run passed on 2026-11-14 at `07:13:06Z`, Unity `6000.3.15f1`, Direct3D11, NVIDIA GeForce RTX 4060, Linear color space. The timestamped report is the isolated project's `TestResults/NativeNormalGpuChecks/20261114T071306241Z/native-normal-gpu-checks.json`, SHA256 `9B34C720801A2D7CB2A088C97E64EE0E908A5C10F040A12518B66A6CEB1C793D`.

The compute run passes 2,160 fixtures, 25,920 numerical comparisons and 8,640 write-tag comparisons. Maximum absolute error is `1.496040180654079e-6`, below the predeclared `1e-4` tolerance. Both NaN guard vectors remain untouched, and the comparator rejects the explicit NaN and wrong-tag mutations.

All 80 raster cases pass: 97 actually covered pixels each, 7,760 covered pixel-cases and 23,280 scalar original/production comparisons, maximum absolute error 0. Both real front and back faces were observed. The measured interpolated N length deviation reaches `0.1636544466`, T length deviation `0.2779034376`, absolute N·T `0.2689802647`, and perspective/affine barycentric difference `0.2621956170`. Thus this evidence contains actual interpolated, non-unit, non-orthogonal raster frames and an observed perspective effect. All eight incorrect GPU implementations have rejecting witnesses. Twenty float EXR original/production readbacks were retained.

Timestamped results, including failures, remain beneath the isolated project's `TestResults/NativeNormalGpuChecks/`. This successful compute/raster run proves these selected normal operations and their actual raster-interpolated input contract. It does not prove original texture content or sampling, vertex/skinning construction, the entire production material caller, scene shadow/GI producers, post-processing or final image parity.
