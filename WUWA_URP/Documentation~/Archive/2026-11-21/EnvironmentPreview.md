# 角色预览环境

`BP_UIShowRoom` in `Client/Content/Aki/Map/UISceneLevel/UI_Scene/UL_UIMap_Character`
provides the original menu stage used by the captured character frame. The local Viewer
rebuilds its three static meshes in standard URP:

| Stage object | Source | Verified geometry | Viewer transform |
| --- | --- | ---: | --- |
| SkySphere | `SM_SkySphere` | 8064 vertices / 3968 triangles | scale 10 |
| MilkyWay | `SM_MilkyWay` | 252 vertices / 440 triangles | position `(0,15,0)`, scale `(30,60,30)`, converted UE rotation |
| Floor | `Engine/Content/BasicShapes/Plane` | 4 vertices / 2 triangles | position `(0,-0.06,0)`, scale 20 |

The source PSK points are `(UE.x,-UE.y,UE.z)`. The import bridge maps them to
`(-PSK.x,PSK.z,-PSK.y)*0.01`; UVs are `(u,1-v)`. The environment index order swaps
the first two wedges per triangle to match the captured D3D11 index stream. No vertex
colors are invented, and normals, UV channels and source bytes are retained.

The exact map and material evidence stays outside the package in
`D:\WUWA_unpack\work\environment-research`. Five top-mip payloads are byte-matched to
the capture (`T_Wenli_40012`, `T_Wenli_40023`, `T_Trail_15001`, `T_MilkyWay`, and
`T_FloorMap`). The PNGs in the ignored Unity project are convenient editable imports;
the original payload metadata and raw packages remain available for later half-float
and sampler parity work.

The package shaders are deliberately readable URP reconstructions. They use the
original sky, nebula, star and floor textures plus the extracted material-instance
values, while the original UE shader bytecode and disassembly remain in the evidence
workspace. They provide a real geometric environment and a useful material tuning
surface; they do not claim final UE exposure, volumetric fog, reflection, or post
processing parity.
