# Feature Research Backlog

Updated: 2026-11-21. The implementation gate is the selected `XiaoZhao` static input and the existing `FrameAnalysis-2026-11-20-143516-照`. Keep the first implementation in ordinary URP material passes where the inputs are proven. A Renderer Feature is a separate integration that requires evidence of a screen/depth/stencil producer, ordering, or shared cross-material consumer.

## Feature-free implementation status and next checks

Implemented and accepted in the isolated stock URP project:

- `_MainTex` sampling, source material-slot mapping, thresholded main-light bands, ambient SH, and standard URP main-light shadow reception.
- Ordinary `ShadowCaster`, `DepthOnly`, and `DepthNormals` passes. The renderer contains zero Renderer Features.
- Native Body 2 and Face material partitions restored from the source index ranges after exact one-to-one position-plus-UV triangle identity checks.
- Editor rendering at the UI clip start, midpoint, and late sample; standalone Windows Player animation at 0%, 25%, 50%, and 75%. The editor and player reports are stored in `D:\ZZZ_unpack\work\render-validation`.

Next feature-free checks before increasing fidelity:

1. Recover `_LightTex` channel, tangent basis, orientation and strength before enabling normal sampling. The `_N` suffix is not proof.
2. Recover Face lightmap and Eye lookup UV/channel use before adding their formulas.
3. Resolve the source MatCap array layer, projection, transforms and blend equation. A fragment term remains feature-free, but the current candidate is not parity.
4. Resolve Hair_T's native blend/depth state. The current straight-alpha blend is a preview adaptation.
5. Decode `_OtherDataTex` / `_OtherDataTex2` channels and compare the Body `t5` capture resources. The local capture payload has no exact match for those Body slots.
6. After Viewer interaction acceptance, match the UI animation and source frame, then inspect whether the weapon has independent animation tracks, attachment state or visibility logic. Preserve the source hierarchy and initial Renderer state in the meantime; do not infer a universal hidden/underground placement from another animation. This is an animation/source-binding question, with no demonstrated Renderer Feature requirement.

## Research before enabling candidate effects

| Candidate | Evidence now | Gate before implementation |
|---|---|---|
| MatCap | Raw Materials have `_MATCAP_ON` on Body 1/2, Hair_T and Weapon; bound Eff_MatCap textures | Recover projection/UV transform, sampler and blend equation and compare pixels. A MatCap sample can be an ordinary fragment function; these bindings do not imply a Feature. |
| Outline / contour | `_Outline=1` is only a saved value; all selected raw Materials disable `CharacterOutlineFXDeferred`; draws 47-50/57 remain a probe hypothesis | Inspect those draw states and compare edge pixels. Prefer a regular mesh-local material pass if supported; if it consumes scene depth/normal or requires camera-global ordering, document a Feature. |
| Rim glow | `_RimGlow=1` saved, but no active keyword or exact draw contribution is identified | Establish whether it is ordinary view-normal Fresnel, per-light, or scene-space. Only the first is a plausible feature-free fragment term. |
| HairShadow / stencil caster | `MAT_HairShadow` points to `NapStencilShadowCaster`; one mesh and no bound texture; live pass/depth/stencil state is not recovered | Inspect matching draws, stencil ref/read/write masks, depth prepass and silhouette source. Standard ShadowCaster is feature-free; custom stencil composition may require coordinated passes or a Feature. |
| Face lightmap / eye lookup | `_LightTex` and `_EyeColorMap` bindings are present; source shader semantics absent | Probe UVs, channel ranges and per-draw inputs. Keep out of baseline shading until correspondence and response are known. |
| M/A packed maps | `_OtherDataTex` and `_OtherDataTex2` are non-null. Unity format is BC6H, so these are not ordinary LDR mask PNGs | Inspect raw decoded values/mips and slot reads. Determine channels and precision before mapping to Metallic/AO/opacity. |
| Screen/refractive inputs | Related slots appear in saved property tables but are null for the selected materials | No selected-input evidence currently establishes a screen consumer. Keep disabled; if a future variant binds them, identify opaque texture/depth timing and document the required feature. |
| Per-object / punctual / custom shadow data | Saved names such as `_PerObjectShadowData` and `_ReceiveAddShadows` are present; no source producer or matched binding is available | Find the corresponding frame bindings and producer order. Standard main-light shadows can be tested now; custom atlases, receiver masks or per-object data need a documented producer and may need a Feature. |

## Renderer Feature decision rule

Do not add a Renderer Feature just because a property is named `Screen`, `Shadow`, `Rim`, or `Outline`. Require a matched draw/pass and a demonstrated resource dependency. Record the resource, writer draw, reader draw, stage, format, resolution, depth/stencil state, event ordering and a controlled A/B result. If an effect is expressible as an ordinary material pass with only per-object inputs, keep it in the shader. If it needs camera-wide texture production, scene-depth/normal scheduling, or coordinated cross-material state, keep the effect in this backlog until its producer contract and isolated test are complete.

Potential Feature-only candidates stay outside the first acceptance gate: screen-space outlines, scene-color refraction, custom character shadow atlases, stencil/overlay composites, and custom camera-depth consumers. This list is a set of research hypotheses, not a statement that the selected XiaoZhao variant uses each effect.

## Current shader candidate and limits

`Runtime/Shaders/Character/ZZZCharacter.shader` is a feature-free prototype. Its ordinary URP forward,
ShadowCaster, DepthOnly and DepthNormals passes provide controllable input/render validation. The light
response uses user-visible thresholded N·L bands; it is an explicit preview formula, not a recovered
NapAvatarStandard equation. The optional `_MATCAP_ON` term projects the view-space normal to a 2D sphere
and multiplies the shaded color. Source keywords establish the selected material branch, while the exact
projection, material-region selection and blend still await shader/frame evidence.

Native vertex colors contain packed values and mostly zero alpha (Face alpha is entirely zero).
They must not be multiplied into diffuse/opacity by default. `_UseVertexColor` and `_UseNormalMap`
remain off until the corresponding consumers and tangent basis are demonstrated. Hair_T's straight-alpha
blend is a named preview adaptation: its D atlas has 516,166 partially transparent pixels but no zero-alpha
pixels; the native source queue and `_RENDERTYPE_HAIR` keyword alone do not establish the blend equation.
The source HairShadow mesh remains preserved even when its color rendering is deferred pending the
stencil contract; a regular diffuse pass cannot impersonate a stencil-only writer.
