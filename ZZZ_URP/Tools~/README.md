# Package Development Tools

`compare_zzz_texture_payloads.py` compares complete DDS compressed payloads from a local ZZMI `FrameAnalysis` against native exporter `.tex` payloads. It does not decode, flip, convert, or recompress pixels, and it reports JPEG/PNG inputs as unavailable for exact compressed identity.

From the HoShader repository root:

```powershell
py -3 .\ZZZ_URP\Tools~\compare_zzz_texture_payloads.py `
  --frame 'D:\ZMD_unpack\work\live_capture_20261114\xxmi-launcher-staging\portable\ZZMI\FrameAnalysis-2026-11-20-143516-照' `
  --textures 'D:\ZZZ_unpack\extracted\3.3.0\XiaoZhao\native-run-03\textures' `
  --draws 39,40,41,42,43 `
  --output 'D:\ZZZ_unpack\work\render-prep\texture-payload-comparison.json'
```

The checked report has nine exact DDS payload matches among 34 captured PS texture resources. The Body 1/2 `t5` resources have no exact match among the extracted native payloads; the report preserves that unknown. Source FrameAnalysis and native `.tex` data remain local to `D:\ZZZ_unpack`.

Package structure is described in [Architecture](../Documentation~/Architecture.md); rendering and source-mapping limits are in the [XiaoZhao contract](../Documentation~/XiaoZhaoSurfaceContract.md).
