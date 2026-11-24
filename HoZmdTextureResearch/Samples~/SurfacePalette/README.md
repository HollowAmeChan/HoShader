# Surface Palette

Import **Surface Palette** in Package Manager and open Scenes/SurfacePalette.unity.
Use Unity 6000.3 / URP 17.3 with a URP pipeline asset assigned.

Four original analytic studies: 2/2 twill, herringbone, rib knit and satin floats.
The rows show micro-normal, directional silk and a smooth outer coating; spheres
show angular response. The rows are authored presets, not single-variable tests.
Use the GPU validation component comparisons for attribution.

All textures are clean, deterministic repeated cells with no random grain,
source-game pixels, creases or illumination baked into Base Color.

| Texture suffix | Meaning |
|---|---|
| BaseColor | sRGB dye-color example |
| Height | Linear16 authored analytic height; actual UV height scale in manifest |
| Normal | Linear tangent RGB normal; shader reads RG, reconstructs positive Z |
| Mask | Linear neutral relief mask for drawing; not an absolute physical property |
| Properties | Linear RGBA: roughness multiplier, anisotropy amount, ambient AO, silk weight |
| Direction | Linear axial double angle: RG=.5+.5*(cos(2a),sin(2a)), B=0, A=1 |

Default/data import, uncompressed, Repeat, mipmaps, trilinear, anisotropy8;
BaseColor alone uses sRGB. Preserve NPOT scale and avoid Unity NormalMap repacking.
Height is supplied for authoring; the shader uses Normal rather than displacement.

Fiber Axis Rotation turns the silk frame independently of normal relief.
Use Fiber Axis Map enables Direction. An axis and its 180-degree reversal share
the same encoding. The shader reduces anisotropy where filtered axes cancel.
For herringbone, the alternating finish axis is an artistic control, distinct
from its orthogonal warp/weft yarns; it is not a measurement of the reference game.

Coat Micro Normal Influence=0 gives a film following the geometric surface;
1 follows the full mapped weave. This is a controlled coating approximation,
not a measured multilayer textile model. Colors, structure scale, roughness,
fiber axis and coating can each be adjusted for your own garment.

Run Tools~/make_surface_palette.py to regenerate maps. The texture manifest records
origins, geometry, periods, channels, hashes and geometric checks. Source references
and their derived studies stay outside this UPM package.
