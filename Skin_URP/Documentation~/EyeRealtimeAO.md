# Eye · 实时 AO 与分阶

[Skin 和 Eye](index.md) · [光照采样](../Runtime/Shaders/EyeForward.hlsl) · [AO 合并](../ShaderLibrary/AO/HoAmbientOcclusion.hlsl)

`_AOSource` 可选 Off、Baked、Realtime、Mixed，默认 Mixed。烘焙图 `_OcclusionMap` 和实时权重图 `_RealtimeAOMask` 都读线性 R，沿用主色 UV0 的平铺与偏移。底图 A 留给覆盖。

## 计算

选择 Realtime 或 Mixed 且 `_HoAOAvailable > 0.5` 时，从屏幕 UV 采样 Ho AO。默认遮罩为白，强度与对比度为 1，Level 为 0。

```text
contrast   = _RealtimeAOContrast > 0 ? _RealtimeAOContrast : 1
visibility = saturate((HoAO - 0.5) × contrast + 0.5 - _RealtimeAOLevel)
weight     = saturate(_RealtimeAOStrength) × maskR
realtimeAO = lerp(1, visibility, weight)
environmentAO = min(bakedAO, realtimeAO)
```

未选中的来源取 1。实时输入不可用时跳过采样。Mixed 取遮蔽更重的一路，黑色实时遮罩保留烘焙 AO。

**Native** 中此输入衰减环境照明。**ThreeBand** 还把合并的可见度交给逐灯阴影，受 `_ShadowAOInfluence` 控制。两种模式均不衰减发光，也不会改写覆盖。Ho 角色捕获复用 Eye 的着色路径，屏幕 AO 不写入底层 Ho Surface 材质参数。

## 对照

固定曝光与主色，分别检查黑白遮罩、Ho AO 不可用、强度为 0、Mixed 与 Baked。在 Native 下单独关闭环境光应看不到该项变化。检查 ThreeBand 时再把 AO Influence 从 0 调到 1，观察分界。

[`EyeRealtimeAOChecks.Run` 测试源码](https://github.com/HollowAmeChan/HoShader/blob/main/Skin_URP/Tests~/EyeRealtimeAOChecks.cs)
