# Asset-local base color consumers — batch 10

The complete Eye and Face consumers can now select their real imported diffuse
asset instead of requiring a replacement complete-color texture. This closes
the selected local input branch while keeping actor/head/global/shadow and other
unresolved producer contracts independent. No Renderer Feature or Viewer
interaction is added.

## Source branch and exact ordering

Installed Standard PS3665/Hair3669, Face PS1500 and Eye PS480 use the same base
expression: sample MainTex with source bias, multiply its sRGB-decoded RGB by
the already uploaded `_Color.rgb`, then optionally calculate
`max(tintedRGB + overlayRGB - .5, 0)` when `_UseOverlayTex > .5`. The exact `.5`
value selects the off branch. All use their ordinary s0-equivalent sampler for
both MainTex and Overlay with the same bias.

Overlay samples raw UV0 times `_OverlayTexScale`. Standard diffuse may choose
UV3 under its independently verified routing; Overlay does not follow that UV3
selection. Eye/Face diffuse uses raw UV0, ignoring candidate texture-ST and
Standard symmetry/backface controls. The original diffuse alpha remains raw and
is not multiplied by material Color alpha.

The selected Eye/Face/Eyebrows materials save Overlay off and reference the
original `XiaoZhao_Face_D` asset. Their complete pre-LUT/pre-nose base RGB therefore
needs no Overlay texture producer. Eye still applies its decoded/interpolated
vertex lookup exactly once inside the aggregate. Face still applies its nose
operations exactly once. Their other source groups remain explicit.

All four selected Standard/Hair materials save Overlay on, and no actual global
Overlay binding is serialized in their selected material set. They continue to
report missing Overlay. A default gray texture, arbitrary neutral input or
changing the saved switch to off cannot complete that native input.

## Compatible source selection

`_ZZZBaseColorSourceMode=0` preserves the previous complete-input route, including
the optional explicit MatCap stage. New nonzero selections are family-aware:

| Source mode | Eye / Face | Standard / Hair |
| --- | --- | --- |
| 1 asset-local base | Actual MainTex/tint and the selected Overlay branch feed the complete consumer | Complete only with explicit MatCap control state proving the block off |
| 2 asset-local then MatCap | Unsupported for these selected source programs | Asset-local base feeds the real MatCap stage |

For Standard/Hair, mode1 supplies a complete base only with an explicitly
provided MatCap control state proving the variant/global block off. A default
zero enable with no supplied control bit is not such evidence. Mode2 feeds the
actual asset-local result to the existing MatCap Prepare/array/Finish chain;
it needs neither a complete post-color map nor a supplied pre-MatCap map.
Its stage controls and all conditional groups still have to be supplied. Merely
selecting mode2 does not set stage provided bit1 or family base bit32.
Standard mode1 also intersects base qualification with the explicit MatCap
control group's qualified bit. A stale broad complete-map qualification cannot
qualify the newly selected asset/off-gate route by itself.

Unsupported nonzero source modes report incomplete input. Detected missing
asset, requested Overlay, unsupported route or unresolved MatCap stage cannot
be concealed by broad family masks. No source selection promotes native
qualification automatically.

`_ZZZBaseColorAssetAvailable` describes the actual imported MainTex/sampling
input, not a non-null default white texture. It defaults0. The scene builder
sets it only after assigning the real source diffuse asset, and selects mode1
only for the three selected Eye/Face/Eyebrows materials. Complete lighting modes
and all native producer qualification masks stay0. Standard/Hair keep mode0 and
their original Overlay request.

## Diagnostics and native texture evidence

The existing base formula is reused without a mathematical rewrite. Local
missing-reason bits are requested Overlay1, asset2, unsupported source4 and
MatCap stage required8. These are reconstruction diagnostics, distinct from
Eye/Face base group1 and Standard base group32.

`_ZZZBaseColorValueDebug` exposes the actual source path:

| Debug | Output |
| --- | --- |
| 0 | Existing final material output |
| 1 | Source mode, local missing reasons, consumer-base missing, asset available |
| 2 | Asset-local post-overlay/pre-MatCap RGB and raw MainTex alpha |
| 3 | Selected consumer base RGB and raw MainTex alpha |

Native diffuse assets retain their original BC7, sRGB, 2048-square dimensions,
twelve mips and source sampler settings; no PNG or uncompressed rewrite is used
to simplify validation. Ordinary Color RGB upload conversion occurs once through
Unity's Linear material upload. Texture alpha is not color-converted. Runtime
sampler/property-block overrides and unknown-build capture identity remain
separate from this installed-asset contract.

Actual-pass fixtures compare the new route with independent texture/tint/Overlay
sampling and already qualified complete-input consumer paths. They keep supplied
lighting values separate from native producer evidence. Default-white rejection,
strict Overlay boundaries, raw UV0 versus Standard UV3, once-only LUT/nose/tint,
and unresolved requested Overlay remain explicit acceptance conditions.

## Qualification

The combined D3D11 run exited0 with no shader warnings. All previous 69,632 GPU
samples passed, along with 107 material integration checks and 17 Editor input
checks. Zero Renderer Features remain installed. The new source routing has
120 actual-pass result records / 538,680 compared pixels, maximum absolute
difference `2.980232239e-8` and normalized error `0.0000589` (limit1) under the
unchanged `0.0005 + 0.00003 * abs(reference)` tolerance.

The original Face_D's 5,592,432-byte BC7 payload matches its imported raw data.
Its source and observed anisotropy are both5. Three fixed-UV/mip0 cases compare
13,467 tinted RGBA pixels against an independent original Texture2D readback and
CPU tint multiplication, plus 13,467 final-color pixels against the established
complete-input Face route; both scopes are exact. This preserves source
compression/mips/settings rather than changing the asset for a convenient test.

Cases also cover all three families' once-only composition, strict Overlay
switch values, raw UV0 Overlay versus selected Standard UV3 diffuse, incomplete
default textures, unavailable stages, unsupported source routes, unchanged
legacy behavior and all four installed Standard Overlay-on materials. Normal
fixtures keep native qualification0. Three explicitly labelled synthetic
qualification-propagation checks test stale broad masks and the upstream
intersection; they are not native producer evidence and restore0 afterward.
