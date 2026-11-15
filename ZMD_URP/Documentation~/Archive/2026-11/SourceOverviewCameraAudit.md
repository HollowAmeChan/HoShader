# Original Endminf CharInfo overview camera

The current source character dictionary, camera track, target, lens fitting and input-dependent gyro route are recovered as a static contract. This is stronger than matching a screenshot by eye, but is not a sampled original Cinemachine frame. Camera state remains part of material comparison: view-dependent highlights, rim, normals, light ordering and post-processing all depend on it.

The generated DTO is `D:/ZMD_unpack/work/punctual_attenuation_validation/source-overview-camera-contract.json`. The publisher and managed-reference decoder live in `D:/ZMD_unpack/scripts/`. Original bundles, raw bytes, source scene dumps, Lua and decompilation remain outside this package.

## Exact character-to-camera identity

Current `GameAssembly.dll` SHA-256 is `66da2b09485a86875de1165f16847cb98446c90cd6d42637496db59a20141bdd`.

| Source | Exact identity |
| --- | --- |
| CharacterDisplayConfig bundle | `5724751caf6bb2be486d2c6e.ab` |
| CharacterDisplayConfig CAB / MonoBehaviour | `CAB-60b4ca1b54931c75e7d0e8644d750dbe` / `1075246499258409311` |
| Raw config SHA-256 / consumed size | `a2dcab5cdd4b58341c95caeec0b9e551ea7e5f804af1f1e75780c0b55d4cb1a4` / all `35908` bytes |
| Dictionary key index / key | `0` / `chr_0003_endminf` |
| Managed reference ID / registry index | `5686721514952982542` / `20` |
| Registry byte range | `[20348,21140)` |
| Exact camera / light group fields | `CameraTracks/track_chr_0003_endmin` / `AdditionalLights/light_chr_0003_endmin` |
| Camera bundle / CAB | `d360fb174d51c474e91bdf88.ab` / `CAB-e24e47f8b0c3d0b9a509a8043323a4a7` |
| Prefab container | `assets/beyond/dynamicassets/gameplay/prefabs/charinfo/cameratracks/track_chr_0003_endmin.prefab` |
| Root GameObject / LuaReference | `5942030441084409891` / `-1234328371196536797` |
| DollyCart LuaReference | `4910581260401694755` |
| `vcam_overview` component / Transform | `-2567119705103542237` / `8095950742337280035` |

The config parser consumes its actual serialized type tree, then resolves all 37 key/rid pairs through the separate `CharacterDisplayData` reference type tree. It does not choose the camera by a loose filename or adjacent raw string. `CharInfoUtils.lua` looks up the template ID in this dictionary. `PhaseCharInfo._RefreshCharModelAddon` instantiates the specified track under `charContainer`, zeros local position/euler angles and applies UIModel recursively. The overview postfix selects `vcam_overview` through its LuaReference dictionary.

## Settled position, target and pipeline

The camera Transform is authored at `[0,0.998,3.5]` relative to the character container. Its serialized quaternion is `[-0.0015429518,0.9983191,0.04842206,0.03181109]`; this quaternion is **not** final camera orientation.

`CinemachineTrackedDolly` `-3891921759998584797` initially references SmoothPath `-8956663021007808477` (`weapon_overview`) with path position `1`, PositionUnits `2 = Normalized`, zero path offset, X/Y damping zero, Z damping one, and Default camera-up. All eight incoming `*_overview` paths end at `[0,0.998,3.5]` with roll zero. Lua sets normalized position 1 on the fast/settled route, or tweens 0 to 1 along the selected `from_to` track. This audit does not sample a transition or the AutoDolly/brain output.

The VCam LookAt PPtr is Transform `-1182822188388722653` (`LookAtGroup/lookat_overview/lookat_overview_ani`). Its zero local position is parented under `lookat_overview` Transform `4305363612368427043`, authored at `[0.022,1.225,0]`. The remaining chain is identity. The rest target is therefore `[0.022,1.225,0]` relative to CharContainer.

Composer `5333101358287935523` is enabled, with tracked offset zero, lookahead zero, horizontal/vertical damping zero, screen center `[0.5,0.5]`, dead zones zero and center-on-activate true. Composer aims the camera at the target; gyro runs later. A static `LookAt` approximation can represent a declared rest baseline, but cannot be described as a bit-exact Cinemachine replay.

The source scene config is CAB `CAB-45edfbd38d2a68534810c905ce39aff4`, MonoBehaviour `3675920490846185219`. Its `INIT_POS` is `[-200,300,-200]`. Source CharInfoChar and CharContainer transforms are identity before Lua applies this root anchor. Re-centering a preview at zero is a coordinate adapter and must also preserve source positions for light-distance evidence.

## Lens and aspect behavior

VCam authored vertical FOV is `20°`, near clip `0.1`, far clip `50`, Dutch zero, lens shift zero. `FitAspectRatioByFOV` component `-8242892451247957981` has reference aspect `1.7777778` and serialized `_maxFov=0`.

Native `Start` (`0x51ad990`) caches the authored lens FOV. `AdjustFOV` (`0x51adce0`, narrow-aspect cold path `0x7464381`) uses `Screen.width / Screen.height`:

* At or above the reference aspect, restore the reference vertical FOV.
* Below it, call `VerticalToHorizontalFieldOfView(referenceVerticalFOV, referenceAspect)`, then `HorizontalToVerticalFieldOfView(horizontalFOV,currentAspect)`.
* If maxFov is positive, clamp that narrow-aspect result to maxFov.

Lua `_RefreshCharModelAddon` supplies scene `OVERVIEW_CAM_MAX_FOV=26` when the component's effective max is nonpositive. Getter `0x72207b0` prefers a positive override; setter `0x51ac0e0` writes it and immediately adjusts. The mathematical reference is `2*atan(tan(20°/2)*referenceAspect/currentAspect)`, for narrow aspects only, capped at `26°`. This formula is not a bit-exact emulator of the Unity camera icalls. Direct PE callsite evidence resolves the two icall names and the original argument order.

## Gyro qualification

Original `CinemachineGyroscopeEffect` `-5850404082561984477` stores offsets `[0.24835543,-0.1448596]`. `UIGyroscopeEffect` `4940725715781146659` is enabled and detects mouse/controller/mobile input; its full response curves and tween parameters are retained in the DTO. The Y curve explicitly has value `0.005836278` at input zero, so a centered pointer is not proof of zero offsets.

Native tick `0x5197820` evaluates input and curves. Tween setter `0x4e53b60` swaps components: `offsetX=value.y`, `offsetY=value.x`. `CinemachineGyroscopeEffect.PostPipelineStageCallback` `0x6254550` runs at stage 3 and changes raw orientation, with an additional position correction when LookAt exists.

For reproducible material comparisons, forcing gyro offsets to zero can be a useful **declared neutral-input override**. It must not be reported as the authored serialized offsets, the exact centered-mouse output, a live source camera, or complete camera parity. Dynamic addon animation, input/tween state, current screen dimensions, brain blending and final engine camera state remain unsampled. The publisher itself performs only read-only data parsing; it starts no Unity Editor, Player, game or GPU.
