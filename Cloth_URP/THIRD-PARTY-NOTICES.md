# Sources and notices

Hollow's own material and editor implementation follows the package's LICENSE.md.

- Unity URP/Core shader libraries are dependencies and remain under Unity's applicable license. They are included through their installed package paths, not redistributed here as a second URP.
- The base GGX and source-inspired silk response were developed in the Ho-modified lilToon work and are adapted into this package as bounded functions. The original lilToon MIT notice is retained in `ThirdParty/lilToon-LICENSE.txt` for applicable portions. No lilToon runtime/editor package dependency is required.
- Ho renderer receiver layouts and selected material building blocks follow Hollow's existing Environment_URP, Hair_URP, Skin_URP and Ho pipeline work. Their contracts are documented separately from family-specific shading policies.
- This package does not include game model assets, textures, captured binaries or extracted game shaders.
