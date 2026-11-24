# Fabric Lab

Import this sample from Package Manager, then open Scenes/FabricLab.unity
in a Unity 6000.3 / URP 17.3 project with a URP pipeline asset assigned.

The four columns show Base Color, Normal + analytic weave, Generic dry-silk
anisotropy, and masked Clear Coat on the same generated swatch mesh and sphere.
Select a material in Materials and adjust it in the Inspector. Debug View
exposes the final normal, tangent direction, coat mask, analytic height and
properties channels. On the silk material, Silk Model can switch between
Generic GGX and the Source Dry Silk NDF Study.

The latter is a controlled NDF experiment, not the original game shader:
it uses standard normalize(L+V) rather than the source camera/CP-modified
half vector, has no source ramps or weather input, and is not a visual parity claim.
To see its anisotropic response, set Source Study View Opacity below 1
(for example 0.5); opacity=1 and falloff=1 produces an isotropic study lobe.

Textures/Woven_Properties.png is a NEW linear packing:

| Channel | Meaning |
|---|---|
| R | Roughness multiplier; multiplies Base Roughness |
| G | Scalar anisotropy weight |
| B | Ambient-only AO |
| A | Silk-lobe intensity weight |

This packing is different from Endfield's source P map. Base Color is sRGB;
Normal, Properties and Coat Mask must stay linear Default textures. The shader
decodes Normal RG directly, reconstructs positive Z, and does not use Unity's
normal-map channel repacking. Each texture has its own scale/offset.

All assets here are original procedural studies or Unity built-ins. The small
32-yarn-per-UV weave is deliberately readable at preview scale; set texture scale
and relief strength for the physical size of your own garment. The atlas crops,
their source payloads and private derivatives are kept outside this UPM package.

Generator 2.0 uses clean, identical two-yarn cells, with no random grain or
fiber-noise modulation. Woven_WeaveMask.png is a neutral linear RGB drawing mask
(white yarn, dark valley), separate from lighting and material properties. It is
not assigned by the sample materials. All study maps use uncompressed import to
avoid block-compression artifacts; production compression can be chosen later.

The shader is an opaque Forward study. Additional-light parity, weather, original
environment reflections, source transparency and full game rendering are outside
this sample. It has no custom renderer features or dependency on the ZMD packages.
