# LWGUI 回归入口

[用户与接入手册](../Documentation~/index.md) · [历史验证记录](../../docs/work/LWGUI/InspectorChecks.md)

使用符合各夹具路径检查的隔离 Unity 6000.3 图形工程，保留原有保护条件。将 C# 夹具置于 `Assets/Editor`，着色器按下表放置。报告路径使用新的外部位置。写死输出名的夹具执行前应核对是否已有同名证据。

| 执行入口 | 夹具与额外设置 | 覆盖范围 |
| --- | --- | --- |
| [`ShadowRampCoreChecks.Run`](ShadowRampCoreChecks.cs) | `ShadowRampCoreFixture.shader` 放 Assets，图形设备 | HDR、端点与中心、编码、Save / Discard、外部曲线、Undo 与纹理子资源 |
| [`ShadowRampEditabilityChecks.Run`](ShadowRampEditabilityChecks.cs) | `Assets/ShadowRampEditabilityFixture.shader`，`HO_SHADOW_RAMP_EDITABILITY_REPORT` | 只读来源、取消、编辑副本、保存与还原、采样重建 |
| [`PackedVectorChecks.Run`](PackedVectorChecks.cs) | `Assets/PackedVectorFixture.shader` | 实际文本输入、多材质分量、超出滑条范围、Undo、无操作时保持原值 |
| [`LocalizationChecks.Run`](LocalizationChecks.cs) | 安装 Cloth 和 Effect，`HO_LOCALIZATION_REPORT` | 中英文切换与搜索、混合选择、展开状态、无脏写 |
| [`ClipboardStateChecks.Run`](ClipboardStateChecks.cs) | Cloth、Hair、Skin，`ClipboardStateProbe.shader` 放 `Assets/Editor`，`HO_LWGUI_CLIPBOARD_REPORT` | 跨 Shader 复制，维度与整数，ST 与仅数值，预设、派生标志、Undo / Redo |

跨包 Inspector 还需对照 [LWGUI 和原生回退](../../Tests~/MaterialInspector/README.md)。
