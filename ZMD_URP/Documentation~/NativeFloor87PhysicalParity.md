# Floor87 原始采样器 ABI 与物理格式对照

2026-11-15。固定捕获姿态及显式受控状态下，实际 Unity 的完整 Floor87 已逐存储字等于原始 VS/PS 的原生 D3D11 输出。随后重新启动隐藏 Unity 的独立回归也通过。此次没有修改材质公式、源贴图、shader 或误差门槛。

## 差异根因

原始 PS 的 Base 采样为 **t1+s2**，SDF 为 t0+s1，fog 为 s0。先前原生参考只绑定了 s0/s1，漏绑 Base 实际使用的 s2；诊断 shader 重新编译时又把相同 Clamp 声明合并为 s0，不能沿用其采样器编号解释未改写的原程序。

将原始 Base 的 s2 明确绑定为 `MinMagLinearMipPointClamp`（D3D11 filter 20）后，原始 VS/PS 字节保持不变，已有实际 Unity 输出中的 34,058 个 R11 HDR 像素差异及 635,160 个 R32 RGBA 存储字差异均清零。旧 V10 只改 s0/s1 的过滤控制不足以排除 Base 过滤问题；这一旧结论由完整 ABI 证据纠正。

## 已执行结果

| 检查 | 结果与边界 |
| --- | --- |
| 完整原程序 R32 RGBA | 16,384,000 个 HDR 存储字零差；同次 motion、D32、S8 亦零差。 |
| 完整原程序 R11 | HDR、R10 motion、D32、S8 各 4,096,000 个存储字零差。 |
| 新启动的实际 Unity V17 | 退出 0，四项最终产品共 16,384,000 个存储字零差。 |
| V17 上游保持 | 配置只有 `floor87.expectedPhysicalOutputs` 子树改变；81 个输入 pins、40 项保存输出及 21 项上游 raw 重新核对。58 深度拷贝、68 的 CPU min2×2、半尺寸 DS 与三路 SH 检查保持。 |
| 当前动画帧的额外控制 | 使用 V1d2 实际 `afterWall` HDR/DS 和当前 Floor87 常量，正确绑定 s2 后，原程序对实际 `after87` 的 R11/D32/S8 均零差。motion 初值明确不同，不声明该控制中的 motion 相等。 |

这些结果接受对应输入与明确状态下的 Floor87 实现，不接受完整 live-game 状态描述、墙体、缺失 outline/source53、连续后期或最终整景画面。旧失败报告及旧错误参考全部保留，不重写历史结果。

## 本机证据

以下路径相对 `Tests~/ZMD_URP/`，原资产和大体积 raw 不随 UPM 分发。

| 文件 | SHA256 |
| --- | --- |
| `Research/NativeFloor87PhysicalOracleV1_20261115/OriginalPsBaseSamplerAbiV16/independent-original-ps-base-sampler-abi-audit-v16.json` | `23E93F90B4507EB8B13C031C2A78AD42A9E2AC578544F2D739B319C3A657CF9B` |
| `Research/NativeFloor87PhysicalOracleV1_20261115/OriginalPsBaseSamplerAbiV16/correct-original-ps-floor87-reference-v16.json` | `DC0D2460B2ED3C7161FF0D5DB00B92F012A2728DB55CC0DA31D3471E4B9AC8DB` |
| `UnityProject/TestResults/Floor87CorrectBaseSampler-20261115-v17/actual-floor87-physical-report-v5.json` | `AF014DC48BF10B9EDF196CDEDFB666E9525C6EDB4F2EB4CABAC1059AAE7153AF` |
| `Research/NativeFloor87PhysicalOracleV1_20261115/OriginalPsBaseSamplerAbiV16/independent-fresh-actual-v17-audit.json` | `EF7F5F08CB8B178B96A1AA34E3AF977590283D4E2C614583B0AD02A369D81876` |
| `Research/NativeStageBoundaryDepthAuditV1_20261115/ActualV1d2/NativeFloor87SameInputCorrectS2-v2/native-original-floor87-same-input-exact-audit-v2.json` | `858058601DD5E1B030EB2195098B74356B730347D210E9B519C192D4196E9947` |
