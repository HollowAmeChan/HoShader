# 原墙体顶点精度与生产 include 回归

2026-11-15。原墙体 86 已完成严格同输入的原生顶点输出、原生光栅、Unity 光栅及真实生产 include 四层对照。本次只给 `EndfieldNativeMenuWallVertex.hlsl` 的 99 个浮点声明增加 `precise`；运算表达式、常量、网格、贴图、片元程序和已有材质状态均未改。

## 精度问题与验证

旧实现与原 VS 在同一个实际动画 packet 下有 1,293 个顶点输出字不同；完整 IA 与 Mesh wrapper 彼此一致，因此差异不能归因于缺失输入流。补齐局部与静态浮点的精度约束后，1,028 个顶点 ×23 个 uint32 全部相同。移除新加的 99 个 `precise` 可以逐字节恢复原源码。

新的 VS 与未修改的原 PS 在相同资源、相同初始原格式附件上重放，R11 HDR、D32、S8 各 4,096,000 字全部相同。隐藏 Unity V1e 也实际执行一次墙体绘制，并以相同严格门槛通过。

生产提升后另跑 `NativeWallProductionInclude-20261115-v1c`，实际 shader 只含一个 `Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeMenuWallCapturedProgram.hlsl` include，没有内联研究副本。四个真实生产文件在绘制前后重新 hash；强制同步导入测试 shader，其展开文本与已通过的 V1e 完全一致。

实际退出 0，独立审计重新比较八组共 **32,768,000 个 uint32**：初始 R11、R10、D32、S8 和种子整数调试附件，以及最终 HDR、D32、S8，全部零差异。实际墙体 draw 为 1，shader compiler messages 为空。

## 保留的失败与种子校准

早期 Unity 严格测试在墙体 draw 之前失败。独立诊断证明源 GPU buffer、同步/异步读回及附件解绑均一致；仅绑定深度附件的种子形式写出了错误值。改用独立 `R32_UInt` 校验颜色附件，同时写出原 uint32 和对应 `SV_Depth` 后，完整 D32/S8 与调试颜色逐位通过，再执行原墙体绘制。没有反转源深度、加 epsilon 或改变期望。

另一次生产 include 检查错误地要求 `AssetDatabase.GetDependencies` 返回 HLSL。该 host 实际只返回 shader 自身，测试在任何种子/墙体绘制前停止。后续版本保留实际 API 返回作为诊断，使用严格静态 include 闭包、源 hash、同步导入和原程序输出检查。旧失败全部保留，未把元数据 API 限制当作材质错误。

## 证据

下列路径相对本机 `Tests~/ZMD_URP/`；游戏资产和大体积 raw 不随 UPM 分发。

| 证据 | SHA256 |
| --- | --- |
| `Research/NativeWallStrictVertexSO_20261115/CurrentPacket-v1b/independent-strict-so-audit-v1.json` | `78ECBA6554410EF0012B5F215E46FACC960D25F166A12B33338EC4775D5B2DBA` |
| `Research/NativeWallStrictVertexRaster_20261115/PreciseVsOriginalPs-v1b/independent-precise-vs-original-ps-raster-audit-v1.json` | `D0A818B5329F5FE08A7364722DCDBF81A91D1599962D356E94E1B0D001C123F5` |
| `Research/NativeWallStrictUnity_20261115/CurrentPacket-v1e/independent-precise-unity-same-input-audit-v1.json` | `99358AF95DE094C8CD92E932674E068DC374D52DE98970F24D0EA6389500F141` |
| `Research/NativeWallStrictUnity_20261115/ProductionInclude-v1c/independent-production-include-actual-audit-v1.json` | `F06237682A0E6B85CD55E2714AFD19A490C1816D5F0D90861589616DBA064BB4` |
| 生产 `Runtime/Shaders/EndfieldNativeMenuWallVertex.hlsl` | `3703776C897424B517EBCD55CE554B98BA4DE5ED2D0D880E1B51A14F18126EBA` |

可提交的夹具、原格式种子/读回 shader 和独立 CPU 审计器保存在 `Tests~/ZMD_URP/Tools/NativeWallValidation`，输入由外置冻结配置提供。

以上限定于明确当前输入及受控状态。它不声称恢复游戏 live sampler/raster GetDesc、捕获中未保存的纹理像素身份、所有动态姿态或最终整景。已有连续预览的历史配置仍保持原 pin，新的动态整链必须创建新配置并重新运行。
