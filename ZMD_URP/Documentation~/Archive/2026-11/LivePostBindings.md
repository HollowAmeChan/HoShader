# Live post bindings observed in two EFMI captures

Audit date: 2026-11-15. This is an offline audit of the existing `FrameAnalysis-2026-11-15-014558` and `FrameAnalysis-2026-11-15-014649` captures. It closes the observations below **only for these two captured frames**. It is not a new GPU replay, a dynamic exposure implementation, a general settings profile, or full-frame visual acceptance. No game, Unity, injection or capture operation was performed by this audit.

## Observed route and constants

Both frames use main `UberPost` native352 / parameter64, `BLOOM,VIGNETTE`. Its runtime FNV-0 hash `bb033cf08aab6174` matches recovered original PS SHA256 `AB47BE6896022308B646557F6AC329DD1D6AB9750E3DDDE0A4497091EC6B7F49`. The existing dumps contain no shader payload for an independent live-byte SHA256 comparison.

| Frame | Prefilter | Downsample | Upsample | Uber352 |
| --- | ---: | --- | --- | ---: |
| `014558` | 120 | 121–128 | 129–136 | 140 |
| `014649` | 119 | 120–127 | 128–135 | 139 |

Actual bound CB bytes establish PS b0 c0 dimensions `2560×1600`, b0 c27.x global exposure `1`, VS `_HGFlipX/Y = 0/0`, and PS b1 c7 LUT parameters `(1/1024,1/32,31,1)`. The output descriptor is `2560×1600 R8G8B8A8_UNORM`. These supersede the earlier “unobserved” status for these frame-specific inputs, without changing the earlier source audit or controlled replay evidence.

PS b1 c1/c2/c4 vignette and c26–28 inactive-split parameters agree with the recovered source values. Actual Bloom parameters are c9 `(0.3660402297973633,0,0,0)`, c10 `(0.5225216150283813,0.2612507939338684,0.5225416421890259,0.9568615555763245)`, and c11 `(0.9999998807907104,0.9999998807907104,0.9999998807907104,0.9999998807907104)`. Thus c10 closes the previous unknown exact threshold value for these frames. It does not constitute a new execution test of the engine gamma API. Effective Uber inputs agree bitwise across frames; their differing global exposure.w is unread by this PS.

## Observed native Bloom graph

The actual compute hashes match these existing recovered programs and serialized kernel variants:

| Program / kernel | Variant | Runtime FNV-0 | Original DXBC SHA256 |
| --- | --- | --- | --- |
| `BloomPrefilterCS/KMain` | 11, `HIGH_QUALITY` | `4a9335ddb81beff6` | `39388F8E94375515FE28888AE11B9263B485141BD7ACBD90540265D42C70B9A7` |
| `BloomBlurCS/KDownsample` | 0, no keywords | `1b529b326cdf5b4e` | `13D9669C80934A2EA22EE30509CBEB06A3B04AF0EC947A10F6C0C343B02EBDAB` |
| `BloomUpsampleCS/KMain` | 1, `HIGH_QUALITY` | `11968e84537f1ecc` | `9FCA13C52E51E35DA8A52533228E82B78D151C2C0EE3A5C3F689EA8D2933C3E4` |

Each frame has 17 Bloom dispatches: one prefilter, eight downsample and eight upsample. The prefilter writes `1280×800`; the downsample sizes are `640×400`, `320×200`, `160×100`, `80×50`, `40×25`, `20×13`, `10×6`, `5×3`. Upsampling reverses that pyramid to `1280×800`. Intermediate textures are `R11G11B10_FLOAT`. The actual upsample CB c0.x is `0.7699999809265137`; the source scatter value `0.8` must not be substituted directly.

All 26 producer/consumer resource-pointer checks per frame pass, including the prefilter source matching Uber t0 and the final upsample output matching Uber t1. The frozen JSON records every dispatch, input/output resource and descriptor, actual CB physical file/offset/size/hash/full bytes, and sampler handle. Read-back rechecked 42 CB references / 39 unique windows and 40 physical descriptors. A sampler handle alone does not establish its creation descriptor.

## Still open

The bound inputs are t0 `2560×1600 RGBA16F` HDR, t1 `1280×800 R11G11B10_FLOAT` Bloom, and t2 `1024×32 RGBA16F` LUT. Both frames have **zero actual texture pixel payloads**. Their `.dsc` files describe resources; all actual `.buf` files were independently verified as Buffer resources. HDR, Bloom, LUT and final output pixels remain missing.

No recovered `LutBuilder2D` PS occurs at an action in either frame, including the expected ACES_MODIFIED PS FNV-0 `604ffc7d1c28ce6e`. There is no observed builder CB window for `_HueSatCon` or SMH. The active equal-priority grading winner therefore remains unknown; both source-generated LUT candidates remain explicit. An observed builder action with correctly bound parameters could identify its settings candidate, while actual t2 pixels would permit comparison with the existing original LUT outputs.

These observations provide an exact captured binding/CB contract for a subsequent native352/Bloom implementation and replay. They do not establish that such a replay, package integration or original-frame numerical/visual parity has passed. Source candidate settings remain separate from captured CB data, including unused CB lanes.

## Frozen local evidence

These links target ignored local research files; a clean package checkout does not include them. No original shader, texture or capture bytes are included in this document.

| Evidence | SHA256 |
| --- | --- |
| [Complete JSON contract](../../../../Tests~/ZMD_URP/Research/LivePostBindingAudit_20261115/live-post-bindings.json) | `848961F5D4EB9D766C241AF2F8A0AEE00D4C7EC99384B0AF3889CE38D30803CD` |
| [Readable research summary](../../../../Tests~/ZMD_URP/Research/LivePostBindingAudit_20261115/live-post-bindings.md) | `548A4752DFCB2F0BE92F4C7F4EA82C9561EEA92BBFDB9EF0CD2C0013EA172C5D` |
| [Read-only reproduction script](../../../../Tests~/ZMD_URP/Research/LivePostBindingAudit_20261115/freeze_live_post_bindings.py) | `832215E4D0670F49DD75519DE7F0059AFEAB80E62492B7B25CD42CCDF6C371D8` |

The script refuses to overwrite the frozen reports. Reproduction requires the existing local capture and unpack files and a separately preserved output directory; a fresh timestamp changes the JSON hash.
