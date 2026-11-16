# Seraph hair parity

The saved viewer restores the two Seraph hair materials from the actor-local
source DTO before every scene audit. This prevents a stale material asset from
silently returning after a scene reopen.

## Corrected source fields

- `_LineMap` uses `T_actor_common_hairline_01_M` with ST `(12, 1, 0, 0)`.
- `_AnisotropyIntensity`, `_AnisotropyRange2`, `_AnisotropyValue`, and
  `_AnisotropyValue2` are `1`, `0.21`, `0.7`, and `0.468`.
- Line controls are `_LineRange=0.7`, `_LineSaturation=2`, and
  `_LineValue=0.444`; `_Cutoff=0.643`, `_Metallic=0`, and
  `_ReceiveShadows=0`.
- `_STROKE_ON` remains disabled. The extracted scalar is retained as evidence,
  but the captured native variant has no `_STROKE_ON` keyword.
- `_AnisotropyColor2` follows the audited source-color-to-linear target
  transport; the actor-local DTO remains the authority for that value.

The 01 line map is available as an actor-local PNG inspection/source asset. The
03 BC7 payload remains preserved in `unity_texture_payloads.json` as extraction
evidence; no fabricated compressed payload is claimed for the 01 PNG.

## Verification

- `TestResults/SeraphIntegration/HairParity/hair-material-parity.json` passed
  for both hair materials.
- `SceneHairParityD3D11v4/scene-integration.json` passed after save/reopen,
  with 24 motions, 7 lights, and five render audits including the preserved
  Endministrator regression.
- `ZMD_viewer/Tools~/validate_seraph_hair_material.py` performs the offline
  source/material/texture check.

This closes the hair material rollback path. FX source-to-preview attachment,
foot corrective mapping, and native shadow identity remain separate interfaces
and are not marked complete by this audit.
