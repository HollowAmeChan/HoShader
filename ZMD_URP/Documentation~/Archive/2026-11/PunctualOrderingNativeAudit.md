# Native punctual ordering and CharInfo camera visibility

The current build's punctual comparator, its concrete sort-job route, both light-selection caps, and the settled CharInfo camera-mask route are recovered. This closes the **static ordering algorithm**. It does not supply a sampled original frame's candidate array, active runtime cap, tie permutation, shadow atlas, tile/Z-bin masks, camera pose or lens. A preview that enumerates every authored light remains an adapter until those upstream states are matched.

Original asset/binary/decompiled evidence and executable validation stay under `D:/ZMD_unpack/work/punctual_attenuation_validation/`, outside the UPM package. The comparator validation executes original x64 bytes in Unicorn without DLL loading. A separate bare IL2CPP metadata probe loads `GameAssembly.dll` and calls `il2cpp_init` to resolve closed generic metadata and optional-parameter defaults. It does not load UnityPlayer or invoke CameraManager, its type initializer, an engine/scene/renderer method, a sort job or GPU work. Ghidra exports use `-readOnly -noanalysis` and discard database changes.

## Source authority

| Authority | SHA-256 |
| --- | --- |
| Current `GameAssembly.dll` | `66da2b09485a86875de1165f16847cb98446c90cd6d42637496db59a20141bdd` |
| Current `UnityPlayer.dll` | `6091ae830689c83ba88fc861d78d027392796feba2e6382755f22d52fd3c2893` |
| Current `globalgamemanagers` | `5af92c8b0c4d29ee2f4f9c77ae0d366fc657acade3ae4edffefea383f50bebf0` |
| Twelve-light source identity DTO | `4bab8293e93c4667887860d48273889265093b0e17061fb88f76884f2866ad8a` |

The selected original character pixel programs consume `_LightDataBuffer_raw` sequentially by native light-buffer index. The index comes from native and managed selection below; `identityIndex` in the source DTO is a join/inspection label and must never be treated as that native index.

## Selection and ordering pipeline

1. UnityPlayer `0x183970` gathers accepted native light handles and their camera-distance squares. Its visibility path includes object/activity flags and a view-mask intersection, with per-light, device/scene, distance, frustum, OBB and optional occlusion branches. Directional lights are handled separately and count against the function's supplied total `maxCount`. Accepted non-directional handle/distance records have a 12-byte stride.
2. The native non-directional list is distance-sorted by `0xe470c0` / `0xe45880`; the small-list path `0xe3eae0` compares the float at record `+8`. Native `maxCount` then limits how many are appended after any accepted directional lights. The actual cap argument, view arrays and branch states have not been sampled.
3. UnityPlayer `0xc8f2c0` builds each `VisibleLight` in that selected native order, with a 0x94-byte struct stride.
4. GameAssembly `LightClusteringPassConstructor.SetupState`, RVA `0xc12cd58`, takes only the first `min(nativeVisibleCount,256)` entries. Point enum 2 and Spot enum 0 each create `{int visibleIndex; float distanceSquared; int priority}`; other slots and the remainder of the fixed array receive the native invalid sentinel. The valid Point/Spot count is recorded separately.
5. A concrete `NativeSortExtension.SortJob<PunctualLightSortStruct>` is scheduled with `DefaultComparer<PunctualLightSortStruct>`. Its dependency is completed before the first valid-count sorted indices and paired distances are copied out.
6. Publication count is `min(validPointSpotCount, settingParameters.punctualLightMaxCount)`. The setting's backing object is at `HGSettingParameters+0x218`; its **current runtime value is not recovered**. Array capacity 256 is not evidence that every one of the twelve authored lights is selected.
7. `PrepareCPUData`, GameAssembly `0xc12f5e0`, publishes eight records for each selected light in that sorted order.
8. The pixel loop intersects tile and Z-bin masks, then repeatedly extracts and clears `firstbitlow`. Lights that survive the per-pixel intersection are consumed in ascending published buffer index. This final filter is not reproduced merely by matching the CPU comparator.

The fixed 256 capacities for sort records, indices and paired distances are explicit constructor arguments in GameAssembly `0x5b74f00`. Do not conflate native visibility's `maxCount`, the managed first-256 limit, the runtime punctual count setting, and a pixel's mask intersection; each is a separate gate.

The cull evidence is `native/HG_CullVisibleHandles.c`, `HGNativePunctualSort.player.asm.txt`, `HGNativePunctualSortImpl.player.asm.txt`, `HGNativePunctualInsertionSort.player.asm.txt`, `HG_VisibleLightBuild.c` and `HG_CullLightsNative.c`. The setup evidence is `cp_palette_recovery/environment_decompiled/LightClustering_SetupState.c` and `native/PunctualLightClustering_Setup.capstone.txt`. The latter preserves original scalar instruction order rather than relying on a decompiler's expression arrangement.

## Comparator and coordinate contract

The unboxed `PunctualLightSortStruct` has index at `+0`, squared distance at `+4`, and priority at `+8`. Its comparator, GameAssembly `0xc132078`, is:

```csharp
int Compare(SourceSortRecord self, SourceSortRecord other)
{
    if (self.priority != other.priority)
        return other.priority.CompareTo(self.priority); // Descending.
    return self.distanceSquared.CompareTo(other.distanceSquared); // Ascending.
}
```

There is **no identity/index tie-break**. Exact priority/distance ties compare equal, so a stable prefab order is not guaranteed. The native `Single.CompareTo` behavior orders NaN before finite values within equal priority; signed zeros compare equal. Adding a deterministic identity tie-break is an explicit adapter choice, not original comparator parity. Runtime hotpatch delegates can override these managed routes; validation supplies a null hotpatch context and makes no claim to a sampled live delegate table.

Setup reads priority from `VisibleLight.m_LightPriority`, unboxed `+0x70`, and the sorting position from the independent `VisibleLight.m_WorldPosition` at `+0x74/+0x78/+0x7c`. Camera position is the `Transform.position` of the actual Camera component at `hgCamera+0x60`. Component `get_transform` is GameAssembly `0x509ed00`; Transform `get_position` is `0x5027dc0`. Both are original world-space positions. The source instruction sequence computes separate float32 subtractions and products, then `(dy*dy + dx*dx) + dz*dz`, without FMA.

The published light position has a distinct producer: `VisibleLightExtensionMethods.GetPosition`, GameAssembly `0xc14bdcc`, reads the `localToWorldMatrix` column 3 at unboxed `+0x54`; the matrix begins at `+0x24`. Ordinary source lights should derive both values from the same world transform, but their byte equality has not been proved for every native route. The sorting-position field and published-position matrix column must remain distinguishable in evidence/DTOs.

All twelve original Overview light priorities are 0. Their main sort key is therefore current camera distance. Five source lamps follow bones (three Head_Local, two Bip001); seven are static. Compute order after source-space follower updates for each camera/frame. Camera movement and animation can change a Fog lamp's position relative to additive lamps. Fog4 interpolates the already accumulated total RGB, so a wrong relative order changes shading even when every individual lamp's parameters are correct. See `PunctualColorNativeAudit.md` for the independent final-color producer and typed raw-buffer conversion contract.

## Closed generic and machine-code validation

`native/current-light-order-generics.json` resolves the actual callsite metadata rather than inferring comparer semantics from an unrelated generic method:

| Evidence | Resolved route |
| --- | --- |
| Callsite global RVA `0x106be368` | `NativeSortExtension.SortJob<PunctualLightSortStruct>` returns `SortJob<PunctualLightSortStruct,DefaultComparer<PunctualLightSortStruct>>` |
| Callsite global RVA `0x106be358` | That closed sort job's `Schedule` method |
| Closed comparer native candidate `0xbd96158` | Its call at `0xbd961c5` reaches source `PunctualLightSortStruct.CompareTo`, `0xc132078` |

`verify_native_light_sort.py` maps five original GameAssembly code/global pages and executes the original comparator, original Int32/Single comparison helpers, and NaN cold path. **712 fixtures / 1,424 scalar assertions pass**, including reversed operands, extreme priorities, NaN/infinity, signed zero and identity ties. Mutants reversing priority, reversing distance, and adding an identity tie-break are rejected. `native-light-order-contract.json` records the result. This test validates the comparator, not the complete NativeSort job, native culler, job scheduler, or a live-frame output permutation.

## Settled CharInfo camera-mask route

The source Lua `PhaseCharInfo.lua` calls `CameraManager:EnableUIModelCullingMask(true, "charInfo")` at current extracted lines 229, 304 and 348. The native optional third argument `extraMask` defaults to **-1**, confirmed by the bare IL2CPP `System.Reflection` parameter-default query in `native/current-camera-mask-optional-default.json`.

For `extraMask < 1`, the original mask helper at `0x6383c20` ORs four LayerDef layer masks. `LayerDef.GetMask4` is `0x6383cc0`; its one-layer helper `0x63847b0` returns 0 for layer -1 and otherwise `1 << layer`.

| LayerDef source field | Current TagManager layer | Bit |
| --- | --- | --- |
| `UI_MODEL_LAYER` | `UIModel`, 13 | `0x00002000` |
| `FOG_LAYER` | `Fog`, 3 | `0x00000008` |
| `WORLD_UI_LAYER` | `WorldUI`, 16 | `0x00010000` |
| `ULTIMATE_SHOW_LAYER` | `UltimateShow`, 24 | `0x01000000` |
| Combined default CharInfo mask | 16,850,952 | **`0x01012008`** |

The current `globalgamemanagers` TagManager is pathId 3, 1,324 bytes. Its tags/layers prefix parses exactly through byte **936**, including all 32 layer names. The custom sorting-layer suffix is not decoded; no whole-object TagManager parse is claimed. Evidence is `native/current-tagmanager-prefix.json`, generated by `build_source_camera_mask.py`.

`EnableUIModelCullingMask` at `0x63834c0` pushes/maintains the named main-camera mask config. `UpdateMainCamCullingMask`, `0x63855c0`, uses the last config in its linked list, or the default when empty. `SetMainMask` at `0x63856a0` forwards through `0x6385780`; that bridge resolves `UnityEngine.Camera::set_cullingMask(System.Int32)`. Thus `0x01012008` is authoritative for the **settled CharInfo route while its config is last**. Another overlay/config can change the live stack, and no live stack sample was taken. The extraMask-positive overload takes an additional layer-mask argument; that branch is not used by the default source Lua calls.

`source-camera-mask-contract.json` records the Lua hashes/calls, TagManager prefix hash, optional default, source field names, exact mask and route RVAs. It does **not** establish the original Camera transform, Cinemachine state, FOV, clipping, aspect, viewport, per-light culling result or per-pixel bins. The CharInfo prefab's virtual cameras are not a substitute for the output Camera's live state.

## Remaining conditions for frame parity

| Producer/state | Current evidence | Required next check |
| --- | --- | --- |
| Source light identities, parameters and zero priorities | Serialized source recovered | Preserve source paths and join by Light pathId |
| Comparator and distance inputs | Native algorithm and comparator bytes recovered | Compare per-frame camera/follower inputs and resulting array |
| Native candidate visibility and total native cap | Static gates/order recovered | Capture actual view mask/flags, accepted handles and cap |
| Managed first-256 capacity | Native construction/setup recovered | Preserve it separately from publication cap |
| Runtime `punctualLightMaxCount` | Field name/offset recovered | Resolve current source setting value and any overrides |
| Tie permutation | Comparator returns 0 | Observe complete native job for an actual tie if relevant |
| CharInfo main-camera layer mask | Default settled route recovered | Match live config-stack top and layer assignment |
| Source output camera pose/lens | Unresolved by this audit | Recover endmin camera-group selection, transforms and lens/blend state |
| Tile/Z-bin light membership | Consumer traversal recovered | Match native membership or retain an explicit full-enumeration adapter label |

These open conditions are not satisfied by a successful Unity compilation, a plausible screenshot, or isolated material algebra tests. They remain part of original-scene validation.
