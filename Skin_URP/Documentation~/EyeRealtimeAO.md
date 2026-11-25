# Ho realtime AO for Eye

This is the Ho screen-space visibility input for native environment lighting, separate from Eye's existing baked AO source and from its coverage alpha. `_RealtimeAOMask` uses R and the already transformed BaseMap UV, with its own sampler and no independent ST. Defaults are a white mask, strength1, contrast1, level0.

Only while `_HoAOAvailable > .5`, sample HoAO at screen UV and evaluate:

```
contrast = _RealtimeAOContrast > 0 ? _RealtimeAOContrast : 1
visibility = saturate((HoAO - .5) * contrast + .5 - _RealtimeAOLevel)
weight = saturate(_RealtimeAOStrength) * maskR
environmentAO = min(bakedAO, lerp(1, visibility, weight))
```

When HoAO is unavailable, the entire sample/remap is skipped. These controls do not drive Unity SSAO, alter direct light/shadow bands, or attenuate emission. Eye Ho character capture follows the native display-lighting response. Numeric HoSurface material data and RT material evaluation do not include this screen-space input.

Migration is an explicit native indirect-AO model change: old toon shadow-ramp/AODark placement is not reproduced. No nonwhite baked visibility is folded into this realtime mask. The package's mixed-material schema and common contract are maintained separately by the repository integration owner.

`EyeRealtimeAOChecks.Run` uses the actual Eye camera/white-SH fixture from EyeRenderChecks. It covers mask channels/BaseUV, remap, unavailable input, strength, min with baked AO, direct-light independence and emission on D3D11/D3D12.
