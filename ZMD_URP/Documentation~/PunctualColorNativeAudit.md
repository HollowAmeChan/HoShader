# Native punctual source color and publication contract

The current twelve authored Endministrator Overview lights now have a recovered source-color producer. This closes `Light.m_Color + intensity` through `VisibleLight.finalColor` for the current build's **configured Linear color space, linear light intensity, no per-light temperature, source steady group alpha 1**. It does not claim a sampled live frame, native light-buffer order, animated follower state, or shadow binding.

All original binary/decompiled/asset evidence stays outside the UPM package in `D:/ZMD_unpack/work/punctual_attenuation_validation/`. No Unity Editor, game, Player, Build, scene, renderer or GPU execution was used by this audit. The pure native color functions were executed in an x64 emulator over mapped PE bytes, without loading the game DLL or running a DLL entry point. Separately, the ordering/camera metadata probe loads `GameAssembly.dll` and calls bare `il2cpp_init` to resolve generic method/type and parameter-default metadata; that probe does run the DLL loader/metadata initialization, but does not load UnityPlayer, invoke a CameraManager method/type initializer, or execute a scene, renderer or sort job. These are distinct evidence routes.

## Current source settings

`E:/Arknights Endfield bilibili/games/Endfield Game/Endfield_Data/globalgamemanagers` supplies:

| Object | Field | Serialized offset | Value |
| --- | --- | --- | --- |
| PlayerSettings pathId 1 | `m_ActiveColorSpace` | 240 | 1, configured Linear |
| GraphicsSettings pathId 7 | `m_LightsUseLinearIntensity` | 740 | true |
| GraphicsSettings pathId 7 | `m_LightsUseColorTemperature` | 741 | true globally; all twelve individual lights disable temperature |

The standard Unity 2021 tree fails on this custom build. Current native serialization adds `m_PreloadedHGShaderVariants` after `m_PreloadedShaders`, before `m_PreloadShadersBatchTimeLimit`. The new vector is empty at byte offset 560. Starting from `D:/ZMD_unpack/work/upstream/TypeTree/5/1.4.4/info.json`, inserting that empty vector parses the entire GraphicsSettings object, exactly **830/830 bytes**. This does not assume the element layout of a nonempty HG variant vector. PlayerSettings was parsed only through its color-space prefix, 244 bytes of the 732-byte object.

Native UnityPlayer serialization RVAs `0x1215e44` / `0x121680c`, HG vector serializers `0x12157b0` / `0x121585c`, and string xrefs corroborate the field order. The read-side serializer calls `0x40b770` with the `m_LightsUseLinearIntensity` value; that setter stores the byte at native GraphicsSettings `+0x170`. The public getter and light-dirty producer read the same offset. Evidence and every consumed field/offset are in `native/current-graphics-settings.json`, with SHA-256 of the settings file and the object bytes.

This proves the **serialized build configuration**, not a live `QualitySettings.activeColorSpace` observation. The synthetic native tests explicitly set the quality global to Linear. Hardware fallback or runtime state must not be silently labeled sampled.

## Native chain

UnityPlayer authority SHA-256 is `6091ae830689c83ba88fc861d78d027392796feba2e6382755f22d52fd3c2893`. GameAssembly authority is `66da2b09485a86875de1165f16847cb98446c90cd6d42637496db59a20141bdd`.

| Stage | RVA | Storage / behavior |
| --- | --- | --- |
| `Light.get_color_Injected` | `0x10480bc` | Native Light `+0x50` points to LightData; serialized RGBA is LightData `+0x1c` |
| Native color setter | `0x3aee10` | Writes `+0x1c`, recomputes dirty light caches |
| Native intensity setter | `0x3b06e0` | Stores `max(intensity,0)` at LightData `+0x3c` |
| Dirty light update | `0x3b0bc0` | Supplies GraphicsSettings `+0x170` to the color producer |
| Color cache compute | `0x3b0ce0` | Publishes linear RGBA at LightData `+0x200` |
| Gamma-to-linear scalar | `0x187670` | Original Unity piecewise scalar, including HDR branch |
| Active-space color packing | `0x186940` | Copies linear RGBA in Linear space; gamma-encodes RGB only in Gamma space |
| Linear-to-gamma scalar | `0x186ed0` | Used only by the Gamma active-space branch |
| Shared light snapshot | `0x3b1b60` | LightData `+0x1e0` -> SharedLight `+0x44` |
| Shared final-color getter | `0x185bb0` | Returns SharedLight `+0x44` |
| HG VisibleLight builder | `0xc8f2c0` | Copies shared final RGBA into VisibleLight `+4` |
| HG native light culling | `0x4303f0` | Allocates `count * 0x94`, builds each VisibleLight |
| Managed punctual publication | GameAssembly `0xc12f5e0` | `(visibleFinalRGB * distanceFade) * flickerScale` |

`native/LightColorCompute.c`, `LightColorPacking.c`, `LightSharedSnapshot.c`, `HG_CullLightsNative.c`, `HG_VisibleLightBuild.c` and the direct PE listings preserve the detailed evidence. Direct native function listings include hot and cold fragments where `.pdata` splits a function. No managed decompiler omission of scalar SSE arguments was used as an argument-value authority.

## Color formulas and CPU/HLSL boundary

Let `C` be serialized source RGBA and `I=max(sourceIntensity * groupAlpha,0)` be the actual native Light intensity after the recovered page-group route. Let `T` be the original temperature RGB multiplier, or 1 when the individual light disables temperature.

When `lightsUseLinearIntensity=true`, the linear cache RGB is `(GammaToLinear(C.rgb) * T.rgb) * I`. Its alpha is `(T.a * C.a) * I`. When false, RGB is `GammaToLinear(I * C.rgb)` and alpha is `I * C.a`; that branch does not apply temperature. Active Linear space copies that cache. Active Gamma space applies `LinearToGamma` to RGB and copies alpha.

The exact scalar gamma-to-linear branches recovered from the current binary are:

```csharp
// Contract for finite values. MathF.Pow is a portable formula reference;
// its last-bit result is not promised identical to the original DLL powf.
static float NativeGammaToLinearReference(float x)
{
    if (x <= 0.040449999272823334f) return x / 12.920000076293945f;
    if (x < 1.0f)
        return MathF.Pow((x + 0.054999999701976776f) / 1.0549999475479126f,
                         2.4000000953674316f);
    if (x == 1.0f) return 1.0f;
    return MathF.Pow(x, 2.200000047683716f);
}
```

For the twelve source lamps, use their **original serialized colors** for this conversion. Do not convert an already final `VisibleLight.finalColor` again, divide intensity by pi, or multiply page-group alpha again in the material. The original Fog x and Light intensity receive separate alpha scaling from the page controller; the source route is recorded in `endmin_overview_lights_dto.json`.

C# publisher input should distinguish `serializedRGBA`, `effectiveIntensity`, `visibleFinalRGBA`, and `publishedRGB`. The geometry/material HLSL receives only the final `publishedRGB`. It uses existing `EndfieldPunctualPublishRGB(visibleFinalRGB, distanceFade, flickerScale)` once. A material-side `SRGBToLinear` call on that final RGB is a double conversion.

For every original lamp, raw Light fields were checked to confirm `m_UseColorTemperature=false`, `m_UseCullingDistance=false`, `m_UseFarDistanceShow=false`, `enableLightAnimation=false`, `enableFlicker=false`, and `enableSpin=false`. The native shared flicker getter returns 1 for absent/disabled animated data. Thus the **unchanged serialized source configuration** has distance fade 1 and flicker scale 1; this is not a statement that arbitrary runtime scripts cannot change those values.

## DTOs and typed component contract

`D:/ZMD_unpack/work/punctual_attenuation_validation/source-light-native-colors.json` contains all twelve identities, serialized float32 RGBA/intensity, original-machine-code linear cache/final RGBA, published RGB, exact hexadecimal float words, and disabled modifiers. `sourceIdentity` points to the authoritative original source DTO. `lightPathId` is the join key. `identityIndex` is **prefab identity order**, never a native buffer index.

`source-static-packed8-partial.json` lays those values into twelve eight-record DTOs. It intentionally reports `PARTIAL_NOT_PUBLISHABLE`. Each `recordsFloat4` is eight four-component arrays, and `recordUInt32Hex` supplies known bit patterns. Missing runtime values are JSON null, with a per-component `unresolvedComponents` mask. No shadow, point-face, cookie-atlas or follower value is fabricated. It is an integration worksheet with enforced holes, not a full native GPU dump.

| DTO component | C# / HLSL conversion contract |
| --- | --- |
| `record0.rgb` | Copy final published float32 RGB. No further color conversion. |
| `record0.w` | Numeric Spot 0 / Point 1 / shadow-only Spot 2 / Point 3. Unity's native enum Point=2 must be remapped. |
| `record1.xyz` | Current source-space world position, including follower update and consistent scene origin. Five follower positions remain null. |
| `record1.w` | Numeric float32 `1 / sourceRange`. |
| `record2.xy` | Encode original light `localToWorld` column 2 using `EndfieldEncodePunctualAxis`; input is forward, with no negate. |
| Spot `record2.zw` | `cos((outerDegrees/360f)*pi)` and `1/(cos((innerDegrees/360f)*pi)-cosOuter)`, retaining float32 producer order. DTO cosine is a host math reference pending exact native publisher verification. |
| Point `record2.z` | Source tube length, -1 for all twelve. |
| Point `record2.w` / `record3.x` | Runtime packed shadow face-slot payloads; preserve raw transport bits and do not invent face indices. |
| Spot `record3.x` | Runtime numeric shadow cache index. |
| `record3.yz` | Numeric volumetric intensity and character-only 0/1. |
| `record3.w` | Bitcast NPR enum: C# `BitConverter.Int32BitsToSingle((int)type)`, HLSL `asfloat(type)`. Never `(float)type`. |
| `record4` | Copy current source NPR float4; source steady group alpha 1 in this DTO. |
| `record5.xyz` / `record6.xyz` | Half-paired OBB rows; all source OBB flags are false, so native publisher writes zero rows. |
| `record5.w` | Numeric flags: bit0 OBB, bit1 override shadow. All twelve source flags are zero. |
| `record6.w` | Numeric source falloff exponent, not Fog's derived effective exponent. |
| `record7.xyz` | Original OBB threshold, soft radius, specular intensity. |
| `record7.w` | Numeric signed cookie atlas index. Source cookies are null, so the material's resolved sample is exactly 1. Native atlas-index representation is left null in the DTO. |

The partial geometry is float32 source algebra, not original transform/publisher machine-code parity. For publication, provide real animated transforms, actual native-equivalent matrix columns, exact shadow bindings, a declared cookie sentinel, and a declared runtime order. This distinction is material because Fog is ordered interpolation over the current accumulated RGB.

Follower/source routing evidence is in `D:/ZMD_unpack/work/cp_palette_recovery/endmin_overview_lights_dto.json`, each light's `follow`, `sourceTransform`, and `producerEvidence`, together with `route.luaEvidence`. The current decrypted Lua is under `D:/ZMD_unpack/work/cp_palette_recovery/charinfo_lua_plain/`: `Data/LuaScripts/Phase/CharInfo/PhaseCharInfo.lua` lines 740–742 initialize followers, 806–818 construct/parent/light-layer the prefab, 1632–1672 switch Overview/page light groups, and 525–527 provide the scene translation. Three lights follow `Head_Local`; two use fixed offsets from `Bip001`; seven are static. Do not freeze the five follower positions to authored transforms.

## Validation and remaining boundary

`verify_native_light_colors.py` maps the original UnityPlayer PE into Unicorn, supplies synthetic LightData and the explicitly configured quality global, then invokes native `0x3b0ce0`. The original gamma functions, SSE operations, active-space packer and original `powf` machine code execute without host math stubs. The original baseline PE `powf` dispatch selector is 0; CPU-feature initialization was not run, and no live-frame dispatch mode is claimed.

| Check | Result |
| --- | --- |
| Source lamps | 12 original colors/intensities, with float words |
| Formula comparison | 279 fixtures × both linear-intensity values × both active color-space values |
| Scalar assertions | **8,928 PASS** |
| Max absolute error | `1.1920928955078125e-7` |
| Comparison tolerance | `abs(error)/max(1,abs(native)) <= 3e-6` |
| Native compute calls | 1,128, including the twelve published source colors |
| Native `powf` entry calls | 4,865 |
| Mutants rejected | Intensity inside gamma; no gamma decode; second gamma decode; extra pi divisor |
| Game/Unity/Player/GPU | **NOT RUN** |

The independent comparison uses explicit float32 basic operations plus host `math.pow`; output DTO colors come from original native instructions, not that comparison. Source settings and all original raw modifier flags are SHA-recorded. A live active-space sample, runtime shadow bindings, animated followers, native cull/index ordering, GPU fixture execution and rendered image comparison remain separate tasks. The production integration must keep those provenance boundaries visible.
