# Endfield Material Parity Ledger

This ledger is the acceptance boundary for `EndfieldCharacter.shader`. A row marked **proven** is backed by an inspected HGRP property/decompiled fragment or a repeatable local texture measurement. A row marked **reconstruction** is an independently implemented approximation and must remain exposed for A/B calibration. It is not acceptable to call the package fully faithful while reconstruction rows are uncalibrated against a same-camera game reference.

## Shared contract

| MaterialType | Proven contract | Current implementation | Reconstruction / open evidence |
| --- | --- | --- | --- |
| Body (0) | Base color, custom raw RG normal, RD/P channels, shadow LUT and optional skin response are valid inputs. No metallic body default is established by the supplied endminf `.mat`. | Base + raw/Unity normal + optional P + diffuse ramp + LUT + GGX + optional SSS. | Original body RD asset and final HGRP controller values are not closed in ENDMINF; do not use default `_SkinSSS*` as a claimed original value. |
| Cloth (1) | P is `R=Metallic, G=Reflectivity/Specular, B=AO/Shadow, A=Smoothness`; roughness uses `1-A`. RD alpha is a light/dark blend and RD RGB is chromatic shade. N is raw RG XY. | P decoding, RD alpha dark/light blend, custom normal, GGX, optional 2D RS and material MatCap/iridescence hooks. | Exact RS coordinate contract, broad-vs-sharp lobe weights, clear coat/rain coat and environment MatCap values require material-specific A/B; generic GGX is not proof of parity. |
| Face (2) | SDF U mirrors by light side. HGRP/MME evidence supports front-G/back-R threshold and a separate averaged-RG continuous-angle reconstruction. `cm_M.G` controls geometric-vs-SDF mixing; RD alpha selects dark/bright branch. | `_FaceSDFChannelMode`: FrontBack, Average, GooAngle. `_FaceSDFForwardSign` makes light-vector convention explicit. RD/LUT chain and CMM geometry blend are retained. | Which SDF response is used by the shipped face material, exact angle offset/sharpness, and face RD/CMM/AO values remain to be calibrated from a game capture. Lip highlight/rim and hair shadow are separate features. |
| Hair (3) | Hair uses split HN normal data (regular RG, soft BA); P.R is a soft/regular blend in the public reconstruction. HGRP exposes Stroke R anisotropy/G specular offset, Line controls, two specular lobes, and optional MatCap. | Soft/regular diffuse normal, two analytic lobes, Stroke RG map, optional hair RS LUT, Line map, MatCap-compatible reflection. | The authoritative hair RS sampling equation and strand tangent convention are not in HGRP metadata. Current LUT UV is a stable adapter contract, not a claim that the game uses those exact coordinates. Hair shadow/depth ordering remains a Feature interface. |
| Eye (4) | Eye shader has independent iris texture, parallax/refraction, MatCap normal scale/color, highlight color and scattering color; HGRP eye specular default is zero in metadata. | Bounded tangent parallax, independent MatCap, highlight lobe and back-scattering lobe. | Exact cornea/refraction mode, iris channel use and highlight mask are not closed for endminf; set `_EyeHighlightStrength`/`_EyeScatteringStrength` to zero until calibrated. Eye reveal over hair is a capture Feature. |
| Overlay (5) | Overlay/brow has separate render ordering and alpha/cutout behavior in HGRP; it is not a physically lit body surface. | Base color path with material surface/clip state. | Brow/overlay lighting, stencil and depth ordering need a dedicated capture/overlay pass; the current unlit fallback must not be presented as original. |

## Equation evidence

### Face SDF

1. Project surface-to-light onto the animated head plane. For a left-side light, sample `U=1-u`; for a right-side light, sample `U=u`.
2. Front/back candidate: front uses `G`, back uses `R`; each uses the reversed smoothstep threshold against `1-SDF`. This is the explicit HGRP/MME candidate.
3. Continuous candidate: `SDF=(R+G)/2`, angle `abs(atan2(side,forward))/pi`, then the Goo-style logistic threshold. This is a public reconstruction candidate, not an original shader source.
4. `cm_M.G` is a geometry blend control. The basic branch uses `min(SDFMask, lerp(1, geometricNoL, CMM.G))`; the MME branch uses a linear interpolation in its diagnostic path. Both conventions are retained in the ledger until a face turntable decides the shipped behavior.

### Skin/body RD + LUT

The measured RD samples prove that RGB and A carry different information: face RD at the middle of the strip is `(183,121,94,124)`, while at the dark end it is `(0,0,0,0)`. Therefore `RD.rgb` cannot be multiplied directly into albedo. Current code uses `RD.a` as the dark/light selector, the 1024x32 BRG skin LUT for dark color, and RD chroma as an optional tint. The LUT index uses explicit BRG and Y-flip controls because both conventions occur in public references.

### Hair

The HN/P contract and Stroke channel titles are proven. The current two-lobe response adds a second shifted lobe and optional RS/Line inputs, but its exact lobe exponent and UV are calibration knobs. Do not hard-code a single generic GGX response for hair and call it complete.

### Cloth

Cloth direct response uses the proven P channels and normal decoder. RS remains a 2D color lookup; its sampled coordinate and broad/anisotropic lobe strengths are intentionally exposed because metadata does not encode the GPU expression. MatCap and iridescence are opt-in and neutral by default.

## Acceptance gates

- Every non-default texture slot is checked for import encoding, wrap/filter, ST and actual GUID closure before visual tuning.
- Face turntable covers front, left, right, back and near-vertical lights with animated head axes; compare SDF debug, RD alpha, LUT and final output separately.
- Hair turntable covers side light, back light and at least two poses; compare regular/soft normal, Stroke R/G, RS and line contributions independently.
- Eye tests keep common GGX off and vary parallax, MatCap, highlight and scattering one at a time.
- Overlay tests use the supplied brow/visor geometry with alpha clip and depth capture; no claim of parity is made from an unlit base-color screenshot.
- A successful shader compile or a single studio screenshot is insufficient evidence for completion.

