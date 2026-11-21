# XiaoZhao Surface Input Contract

Status date: 2026-11-21. Scope: the first ZZZ 3.3.0 static export, one ZZMI capture, and a feature-free Unity 6000.3.15f1 / URP 17.3.0 preview. This contract is a provenance map, not a recovered shader specification. The machine-readable extraction is `D:\ZZZ_unpack\work\render-prep\xiaozhao-material-summary.json`; the full export is `D:\ZZZ_unpack\extracted\3.3.0\XiaoZhao\native-run-03`.

The current local-arithmetic qualification is [Standard surface inputs](StandardSurfaceInputs.md). Its v5 selected-program parameter maps supersede earlier unknown register/property labels. Deferred producer/consumer work remains in [DeferredFeatureContract](DeferredFeatureContract.md). The installed-source and unknown-build capture layouts remain separate evidence sets.

## Evidence boundary

- The chosen model is `Avatar_Female_Size00_XiaoZhao_Model` from `1029623905.blk`, CAB `CAB-a7c907f63ee1d16240bc7e6e53c7abb5`, offset `2418896`. The visible frame label is 照; the capture build is unknown.
- The FBX imports as five skinned meshes and eight material assignments: Body 1 / Body 2 / Face / HairShadow / Weapon; Body 2 also carries a Hair_T submesh slot, Face carries Face / Eyebrows / Eye slots.
- The normalized Material JSON omits keywords, queues, and pass data. Paired raw Material `.assetbin` prefixes were parsed using the pinned Unity 2019.4.40f1 layout; valid keywords, custom queue, disabled passes and enabled-pass-mask value are direct observations. Installed D3D11 programs and resolved parameter maps are now extracted; pass-mask bit meanings remain unknown.
- All texture ST values are `(1,1)` with offset `(0,0)` in the selected materials. This is direct serialized evidence; it does not prove no shader-side UV transform.
- `D`, `N`, `M`, and `A` in texture names and corresponding property slots are useful labels, not a complete channel specification. Only the four `D` atlas matches below have independent frame content evidence.

## Serialized material mapping

| Mesh / slot | Shader | Valid source keywords | Queue / explicitly disabled passes | Non-null texture properties | Selected saved values |
|---|---|---|---|---|---|
| `XiaoZhao_Body_1` / `MAT_XiaoZhao_Body_1` | `NapAvatarStandard` | `_MATCAP_ON` | 2000 / `CharacterOutlineFXDeferred`, `CharacterHairOutlineFXDeferred`, `CharOutlineDepthOnly`, `CharacterOffscreenTransparentEye` | `_MainTex` Map1_D; `_LightTex` Map1_N; `_OtherDataTex` Map1_M; `_OtherDataTex2` Map1_A; `_MatCapTex2` Eff_MatCap_021 | `_MaterialNum=4`, `_SpecIntensity=.234`, `_Anisotropy=.5`, `_AlphaClip=0`, `_Outline=1`, `_RimGlow=1`, `_ZWrite=1`, `_Cull=2` |
| `XiaoZhao_Body_2` / `MAT_XiaoZhao_Body_2` | `NapAvatarStandard` | `_MATCAP_ON` | default (-1) / `CharacterOutlineFXDeferred` | `_MainTex` Map2_D; `_LightTex` Map2_N; `_OtherDataTex` Map2_M; `_OtherDataTex2` Map2_A; `_MatCapTex4` Eff_MatCap_021 | `_MaterialNum=4`, `_SpecIntensity=.1`, `_Anisotropy=.5`, `_AlphaClip=0`, `_Outline=1`, `_RimGlow=1`, `_ZWrite=1`, `_Cull=2` |
| `XiaoZhao_Body_2` / `MAT_XiaoZhao_Hair_T` | `NapAvatarStandard` | `_MATCAP_ON`, `_RENDERTYPE_HAIR` | 2100 / `CharacterOutlineFXDeferred` | same Map2 D/N/M/A and MatCap slot as Body 2 | same saved scalar subset as Body 2 |
| `XiaoZhao_Face` / `MAT_XiaoZhao_Face` | `NapAvatarStandardFace` | none | default (-1) / `CharacterOutlineFXDeferred` | `_MainTex` Face_D; `_LightTex` Female_XiaoZhao_Face_Lightmap | `_MaterialNum=1`, `_Outline=1`, `_RimGlow=1`, `_ZWrite=1`, `_Cull=2`, saved `_DstBlend=10` |
| `XiaoZhao_Face` / `MAT_XiaoZhao_Eyebrows` | `NapAvatarStandardFace` | none | 2050 / `CharacterOutlineFXDeferred`, `SHADOWCASTER` | `_MainTex` Face_D; `_LightTex` Female_XiaoZhao_Face_Lightmap | `_MaterialNum=0`, `_AlphaClip=0`, `_Outline=1`, `_RimGlow=1`, `_ZWrite=1`, `_Cull=2`, saved `_DstBlend=10` |
| `XiaoZhao_Face` / `MAT_XiaoZhao_Eye` | `NapAvatarStandardEye` | `_CHAR_ENABLE_ANY_HIT` | 2001 / `CharacterOutlineFXDeferred` | `_MainTex` Face_D; `_LightTex` Female_XiaoZhao_Face_Lightmap; `_EyeColorMap` Eye_E | `_MaterialNum=0`, `_AlphaClip=0`, `_Outline=1`, `_RimGlow=1`, `_ZWrite=1`, `_Cull=2`, saved `_DstBlend=10` |
| `XiaoZhao_Weapon` / `MAT_XiaoZhao_Weapon` | `NapAvatarStandard` | `_MATCAP_ON` | 2000 / `CharacterOutlineFXDeferred`, `CharacterHairOutlineFXDeferred` | `_MainTex` Weapon_D; `_LightTex` Weapon_N; `_OtherDataTex` Weapon_M; `_OtherDataTex2` Weapon_A; `_MatCapTex*` Eff_MatCap_006/021/022 | `_MaterialNum=4`, `_SpecIntensity=.1`, `_Anisotropy=.5`, `_AlphaClip=0`, `_Outline=1`, `_RimGlow=1`, `_ZWrite=1`, `_Cull=2` |
| `XiaoZhao_HairShadow` / `MAT_HairShadow` | `NapStencilShadowCaster` | none | default (-1) / `CharacterOutlineDeferred` | no non-null texture slots | `_Cutoff=.5`, `_Length=.8`, offsets `.8/-.7/.5`, `_ZWrite=1`; execution/depth/stencil remains unverified |

The scalar values come from `m_SavedProperties`; the keyword, queue, disabled pass and mask values come from the raw object and are recorded in the machine-readable report. `_MATCAP_ON` is source-observed on Body 1/2, Hair_T and Weapon, with bound MatCap textures. This proves the selected Material keyword variant, not its projection/blend equation or visual contribution. Saved `_Outline=1` and `_RimGlow=1` do not establish activity; the raw Materials disable `CharacterOutlineFXDeferred`. The enabled-pass-mask field is 1 for all eight; its bit meanings are unknown. Treat `_DstBlend=10` as a serialized enum value, not an assumed blend equation.

## Texture formats and semantics

The exporter sidecar omits sampler and color-space details. These were independently decoded from each original Texture2D `.assetbin` using the pinned Unity 2019.4.40f1 serialization layout. Raw values and SHA-256 are recorded in `D:\ZZZ_unpack\work\render-prep\xiaozhao-material-summary.json`; dimensions, mip counts and stream sizes crosscheck against the exporter sidecars. The raw GPU payload is not a self-contained DDS file. PNGs are decodes and do not preserve native compression or mip data.

| Texture family | Unity source format / size / mips | Serialized slot | Meaning status |
|---|---|---|---|
| Body Map1/Map2, Weapon, Face `*_D` | BC7, 2048², 12 mips, color code 1 / sRGB | `_MainTex` | Four frame matches validate image content; sRGB source field observed |
| Body Map1/Map2, Weapon `*_N` | RGB24, 1024², 11 mips, color code 0 / linear | `_LightTex` | Installed Standard: RG normal with the qualified -1.00399995 decode, B diffuse bias; source TBN and scale mapped |
| Body Map1/Map2, Weapon `*_M` | BC6H, 2048², 12 mips, color code 0 / linear | `_OtherDataTex` | Installed Standard: R five-region ID, G metallic input, B specular mask; captured Body payload correspondence remains unresolved |
| Body Map1/Map2, Weapon `*_A` | BC6H, 2048², 12 mips, color code 0 / linear | `_OtherDataTex2` | Installed Standard: R transparency, G smoothness, B emission mask; decoding alone does not activate blending or emission |
| Face lightmap | RGBAHalf, 256², 9 mips, color code 0 / linear | `_LightTex` on Face / Eyebrows / Eye | Separate sampled R threshold / G lighting / A blend decoder; Face UV0.B nose mask. Selected U depends on an unqualified signed light angle. |
| Eye_E | RGBA32, 16², 1 mip, color code 0 / linear | `_EyeColorMap` | Eye VS integer lookup from COLOR.r; RGB doubled in VS, then interpolated and multiplied in PS. |
| Eff_MatCap_006/021/022 | BC7, 256², 9 mips, color code 1 / sRGB | body/weapon `_MatCapTex*` slots | `_MATCAP_ON` variant observed; equation remains unknown |

Source sampler metadata is uniform bilinear, repeat U/V/W and zero mip bias except Eye_E (point, clamp) and Face_D (aniso 5). All other maps use aniso 1. Do not infer settings solely from suffix or Blender display. The four matched diffuse DDS headers report DXGI format code 99 (BC7 sRGB), independently consistent with serialized color code 1. Packed BC6H maps must not be reduced to PNG and treated as equivalent runtime data.

## Frame correspondence

The existing frame is `FrameAnalysis-2026-11-20-143516-照`. It provides 359 draws/dispatches; selected character geometry candidates are draws 39-57. The four diffuse image comparisons decode the full 2048² RGBA image after undoing the exporter PNG's vertical flip:

| Texture | Candidate draw | PS t3 resource hash | Maximum channel difference |
|---|---:|---|---:|
| Weapon_D | 39 | `fa03bb15` | 0 |
| Body_Map2_D | 40 | `3400d1fc` | 0 |
| Body_Map1_D | 41 | `77dc1746` | 0 |
| Face_D | 42 | `6f06cdfa` | 0 |

This validates the content of those four maps against this capture. It does not prove capture-build identity, shader semantics, normal/mask meaning, or that the exported base model is a one-to-one runtime draw mesh. The intermediate render target is vertically inverted while the composed UI image is upright; make the preview camera/output orientation explicit and compare against the final composed frame.

## Feature-free implementation boundary

`Runtime/Shaders/Character/ZZZCharacter.shader` provides an ordinary URP forward surface path, `ShadowCaster`, `DepthOnly`, and `DepthNormals` passes. The Standard input module now uses installed-source UV selection, exact RG normal reconstruction/TBN, B bias and M/A decoders with channel diagnostics. Its final controlled-light threshold bands, ambient SH and ordinary URP shadow reception remain candidates, rather than the recovered deferred light response. The old optional 2D MatCap preview term is disabled by the staged material builder pending the native array/table contract. Hair_T still uses a named straight-alpha preview adaptation; its native blend state remains unknown.

The preview maps all eight source material slots across Body 1, Body 2, Face, Hair_T, Eyebrows, Eye, HairShadow, and Weapon. The native Face and Body 2 meshes each have multiple source index ranges that Unity's FBX import collapsed into one submesh. The reproducible builder restores both from source triangle positions and UV0/UV1/UV2 keys after a unique 0.01 FBX unit-scale transform, then requires identical sorted native/imported triangle-key SHA-256 sets. Body 2 restores 9,559 / 1,927 triangles; Face restores 3,242 / 894 / 378. Duplicate and unmatched triangles are zero. Imported vertex splitting is retained and reported rather than forced to the native vertex count.

Standard `_LightTex` is consumed by the recovered normal path in color and DepthNormals; packed M/A channels are decoded and exposed in material diagnostics. Face lightmap and Eye lookup stay outside that Standard decoder. The Eye lookup now has its own native vertex consumer, with recovered color-code inputs and pass-specific blend/ZWrite, as documented in [LocalMaterialKernels](LocalMaterialKernels.md). `_UseNormalMap` (the generic UnpackNormal candidate) and `_UseVertexColor` remain off. Source `_MATCAP_ON` is preserved in provenance while actual candidate evaluation stays disabled. Captured Standard PS hashes do not match the installed selected variant, and the array-layer contract is unresolved. The capture comparison validates nine exact DDS payload pairs; Body 1/2 `t5` do not match any of 30 local same-size `.tex` candidates. See `D:\ZZZ_unpack\work\render-prep\texture-payload-comparison.json` and the package-local comparator in `Tools~`.

## Unity input baseline and historical animation acceptance

The isolated project is `Tests~/ZZZ_URP/UnityProject`, using Unity `6000.3.15f1` and official URP `17.3.0`. Input FBX SHA-256 remains `606ed5da7d365466e382bbd325f646b7df1a1952f6381acd3bdbbc79f1ca547f`; source and staged FBX hashes agree. The current Editor report at `D:\ZZZ_unpack\work\render-validation\unity-editor-report.json` passes 17 checks, eight mapped material slots, 18 native texture payloads, and zero Renderer Features. The staging manifest changes as the material contract advances; use the hash recorded by that run, not an older screenshot's manifest hash.

Earlier Editor/Player animation acceptance established that `Avatar_Female_Size00_XiaoZhao_Ani_UI_MainPage_01` deforms both mesh and bones at multiple sampled times. That acceptance predates this material batch. Its Player screenshot and metrics are historical evidence, not a freshly built material-parity result. Current material numeric/raster evidence is described in [StandardSurfaceInputs.md](StandardSurfaceInputs.md) and stored under `D:\ZZZ_unpack\work\material-validation`; screenshot hashes belong to the corresponding machine report.

Animation playback and a visible render do not establish original-game pixel or material-equation parity. Correct game-side weapon attachment/composition remains open, and the capture build is unknown relative to installed 3.3.0 assets. Viewer interaction work is paused while material reconstruction proceeds.
