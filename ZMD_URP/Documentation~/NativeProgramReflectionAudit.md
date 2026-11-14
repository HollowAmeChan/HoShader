# Exact native program and reflection linkage

The prior selected shader annotations conservatively inferred matching reflection candidates from D3D register layouts, dimensions and material keywords. The native code/pass/parameter association is now directly decoded from authored serialized Shader metadata. This removes that particular inference; it does not establish which variant a captured original game frame executed.

For each subshader/pass, `progVertex.m_PlayerSubPrograms[slot][row].m_BlobIndex` selects the native code entry and `progVertex.m_ParameterBlobIndices[slot][row]` selects its parameter entry in the **same exact slot and row**. D3D11 has `m_GpuProgramType=33`; the selected original character programs use slot3. Native keywords are additionally required to match the serialized keyword indices, but are not used to choose or guess the association.

## Selected female Endministrator programs

All ten selected programs resolve to LOD600, pass0 `ForwardLit`, `progVertex`, player slot3. The engine's native record contains both pixel and vertex DXBC. The metadata-stage label therefore does not mean these are vertex-only material programs.

| Material suffix | Native code entry | Exact parameter entry | Serialized row |
| --- | ---: | ---: | ---: |
|body_01 |156 |33 |34 |
|face_01 |180 |57 |58 |
|hair_01 |220 |46 |66 |
|hairt_01 |226 |49 |72 |
|cloth_01 |666 |113 |144 |
|cloth_02 |675 |117 |153 |
|cloth_03 |671 |113 |149 |
|cloth_04 |667 |114 |145 |
|iris_01 |30 |4 |4 |
|brow_01 |34 |8 |8 |

`cloth_02` previously had tied candidates117/120. The exact serialized link is117. Re-annotation with that unique entry yields no changed alias or resource name, because the original annotation emitted only fields on which both candidates agreed.

The independent field audit checks all742 existing constant aliases,898 reflected cbuffer fields and all selected b/t/s register names against exact variant parameters plus the selected pass common parameters. It found **zero alias, field or resource-binding contradictions and zero unresolved selected registers**. It regenerates separately labeled exact-link symbol sources under `D:/ZMD_unpack/work/secondary_specular_validation/ExactSymbolHLSL/`; original frozen selected HLSL and old fixture hashes are preserved. Historical comments saying native-to-reflection is unresolved in those frozen files are superseded by this new audit, not silently rewritten.

This closes the suspected wrong-reflection explanation for current Face/Cloth/Hair artifacts. It does not prove UPM property import, material equation ports, palette origins, normal choice, shadow/depth producers, post-processing or image parity. Those require their own consumer/resource audits.

## Full audit and honest parsing limits

The source probe is `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/`. The audit closes2,527 D3D11 native code entries with **zero unlinked entries** and1,647 distinct parameter records across the character shader assets.1,439 parameter records have exact consumed descriptor tails;208 unrelated `HGRP/CharacterNPR_VFX` records use parameter structs that the current parameter decoder does not support. Their raw bytes, hashes and parse failures are retained explicitly. Their direct serialized native↔parameter links remain valid; their fields are **not claimed decoded**. All ten selected material parameter records have fully consumed supported reflection sections.

A descriptor tail may start with `PerMaterial`/`PerObject` rather than `Global`—notably TextureStreamingFeedback programs. The durable parser now recognizes those actual names along with `DefaultSet_N`, requires the preceding serialized set count and requires exact consumption through the end of the record. A name search alone is not accepted as proof. The variable tagged engine-resource span remains opaque.

## Reproducible artifacts

Artifacts are isolated in `D:/ZMD_unpack/work/secondary_specular_validation/`:

- `audit_character_links.py`: exact serialized slot/row native linkage, strict supported descriptor-tail decoding, explicit hashed opaque records for unsupported structs. It uses the durable `D:/ZMD_unpack/scripts/audit_endfield_shader_program_links.py` and records its SHA256.
- `character-program-links.json`: all2,527 native links,1,647 parameters, parse statuses and original DXBC identity.
- `selected-character-program-links.json`: ten selected code/pass/parameter pairs, exact serialized row, old inference confirmation and parameter/DXBC hashes.
- `audit_selected_symbol_fields.py`, `selected-exact-symbol-field-audit.json`: every old selected alias/buffer field/register compared to its exact variant plus pass common metadata, with no conflicts.
- `ExactSymbolHLSL/`: newly labeled exact-association copies; raw backing arrays and original decompiled program assignments retained.

No Unity was launched by these audits. Compiled-code decompilation and exact static association are not original authoring-source recovery or runtime visual acceptance.
