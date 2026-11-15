# Current-camera role shadows and punctual Rim occlusion

The formal preview uses one `HoShader/Endfield/URP/Character` material family.
`EndfieldCharacterShadowRendererFeature` supplies real current-geometry cast
resources to its existing consumers. It does not modify source lamp colors,
priority/order, stable identities, `requiresShadow` metadata, CMM or material CPs.
The displayed actor and camera are configured explicitly by
`EndfieldCharacterShadow`; the shared `EndfieldCharacterReceiverRendererFeature`
supplies this camera's owner, geometric oct normal, raw depth and stencil.

## Source contracts and coordinate mapping

`SetCapturedRoleContract` imports the captured role0 ShadowData window. Its
world-to-shadow matrix, receiver bias, light ray, 4096×2048 atlas and 1024² tile
are retained. The live receiver registry contains one displayed actor packed as
uint 256; it is not the capture's historical five-actor registry.

The capture 061736 matrices address **absolute** source world coordinates around
`(-300,300,-300)`. The overview camera's `sourceToPreview` maps the exported
actor's local source frame. The local setup therefore passes this full map:

```csharp
var sourceWorldToPreview = overview.sourceToPreview
    * Matrix4x4.Translate(new Vector3(300f, -300f, 300f));
component.SetCapturedRoleContract(originalB3Bytes, sourceWorldToPreview, evidence);
component.SetCapturedPunctualContract(3, originalRecord944Bytes, evidence944);
component.SetCapturedPunctualContract(11, originalRecord945Bytes, evidence945);
```

Each punctual input is the exact 96-byte captured receiver record. Slice 3 belongs
to source light `797695907945884619`, capture shadow record 944; slice 11 belongs
to `-2483292658131555381`, record 945. Both still use the existing publisher's
resolved geometry and source identity. The local setup records the source file
and record identity; original capture payloads remain outside the distributed UPM.

This anchor distinction is functional: the unadapted role matrix projects local
origin to approximately `(351.735,-187.354,-7.863)`, outside its domain. The
captured absolute anchor projects to `(.45714,.05992,.24110)`, inside role0.
The inverse GPU camera matrix uses the actual supported projection/view APIs and
explicitly accounts for the original integer-pixel reconstruction convention.

## Actual production and filtering

Current `SkinnedMeshRenderer` draws generate physical D16 atlases using the
formal original-alpha path. The dedicated caster pass uses the source caster's
authored `Cull Off`; normal Forward material culling is unchanged. Unity clear1
is used because the measured D3D11 reversed-Z physical clear is zero.

Role0 retains its original Gather16 blocker/nonlinear filter through the existing
unchanged native role resolver. Opaque output R remains one for this captured
forced-scene contract; G is raw role visibility. Existing CMM and directional
strength/CP consumers retain their separate operations. HairT independently
resolves current geometry into strengthened role G; it does not alias opaque raw
G. Material slots beyond the mesh's submesh count reuse the final submesh, as
Unity does, so the additional HairT slot participates without enabling its
source-disabled ShadowCaster or DepthOnly passes.

Punctual shadows use the original 6144×4096 atlas layout and the two captured
1024² tiles. They use each record's source matrix, bias, tile, fade and strength,
including the source normal-bias multiplier 5, followed by nine hardware depth
comparisons with the recovered 5×5 tent weights. This is separate from role
Gather16. The original captured caster set is role 9 / punctual 8 per light; the
local setup explicitly excludes the source cloth02 renderer from punctual
casting. Visor exclusion remains an off-by-default diagnostic option.

Turning `enablePunctualShadows` off selects an explicit empty occluder set. It
still publishes valid white visibility for all 32 stable slices and the actual
current-camera depth. It does not silently disable the two source Rim lamps.
The older `EndfieldPunctualVisibilityRendererFeature`, if retained, must have
`occlusion=Disabled` so its no-cast output cannot overwrite the actual producer.
The new feature independently requests depth and clears its resource validity
and camera-dependent constants at each camera boundary.

## Measured integration evidence

The original isolated preview project ran on Unity 6000.3.15f1, D3D11,
RenderGraph, at 1280×896 and 1024×768. The completed local report is
`Tests~/ZMD_URP/UnityProject/TestResults/FormalCapabilities-20261116-v8/capability-preview.json`.
It reports no runtime errors, 9 actual role caster draws, 16 punctual caster draws,
one independent HairT receiver draw and two resolved shadowed lamps. Disabling
punctual casting reports zero punctual caster draws while keeping visibility
valid. The source main material files remain byte-identical through installation.

The graph's one-shot `RequestDebugReadbacks(cameraId, callback)` exposes actual
GPU resources, not stand-in captures. The current enabled configuration returns
ten callbacks, each with its own `expectedReadbacks`, dimensions, format and raw
bytes: role atlas, opaque role RG, HairT RG, punctual atlas, comparison probe,
slice 3, slice 11, receiver depth, owner and normal. Rows are returned as GPU data
without an assumed CPU image flip.

The v8 two-pixel comparison probe is exactly float `[0,1]`: a physical depth Load
from guaranteed-empty punctual atlas space is zero, and a hardware comparison
against reference 0.5 returns visibility one. This measures the current
`sampler_LinearClampCompare` direction instead of inferring it from its name.
HairT's independently resolved RG differs from opaque RG at 33 measured pixels.

The fixed-pose final-image A/B changes 28,701 head pixels for role shadowing and
1,575 full-body pixels for punctual occlusion. Their RGB sums are respectively
lower by 1,753,304 and 88,691 encoded-channel units. The root also visually
inspected the full-body, head, no-visor and feature-disabled pairs. These are
evidence that the live capabilities contribute with the expected overall
occlusion direction, not a claim of original-game whole-frame equivalence.

## Explicit remaining boundaries

The source projections are the captured **static native matrices**, mapped into
preview space. Caster geometry, alpha, receiver geometry and camera inputs are
current-frame products. The existing publisher can still update followed lamp
geometry; large changes to a followed lamp's frame would need the original
projection-update rules. This implementation does not silently replace those
matrices with a generic spot camera to hide that boundary.

Unity FBX skinning/geometry and the shared receiver writer remain explicit
adapters. Native source-palette vertex deformation, all runtime caster filtering,
the complete original scene CSM/ASM/cloud chain, and original live punctual atlas
pixel identity are not established by these image pairs. The controlled capture
state is not every animation/light state. Reopening and Player execution are
separate integration checks; the v8 Editor result alone does not assert them.

## Standalone Player regression

`PlayerValidation-20261116-v11-capabilities` passed on Unity6000.3.15f1/D3D11.
During the natural 4.212225-second original motion, role9 and punctual16 caster
draws remained valid on the current camera/current frame. End-pose role and
Rim A/B changed 16,133 and 768 actual Player pixels. The five original MC1 groups
initialized and runtimeErrors was empty. The build succeeded with zero errors
and four inherited warnings; this is a local integration result, not original
game image parity or a test of arbitrary moving-light projections.
