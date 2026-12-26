# 前发、刘海与发片内部线

[Hair 材质](index.md) · [描边与模板](OutlineCompatibility.md) · [发片着色](../Runtime/Shaders/HairEffects.hlsl)

| 线条位置 | 入口 | 数据 |
| --- | --- | --- |
| 有厚度发束的外轮廓 | Hair Outline | 倒壳沿顶点方向扩张。Pixels 用 `_OutlineMask` 的 RG 分别控制宽度与深度偏移，需提高 `_OutlineMaskStrength` |
| 裁切尖端、卡片内部分缝 | Hair Card Line | `_CardLineMap` 的 R 指定暗线，UV0 和独立平铺偏移。强度默认 0 |
| 壳的局部隐藏 | Coverage Map | `_OutlineCoverageMap` 的 R 替换壳覆盖，可独立于主色 Alpha |
| 眼眉上方遮挡关系 | Outline Stencil | 与较早绘制的写模板对象约定 Ref、Read Mask、Comp，表面模板另设 |

## 发片线的颜色

仅 Cutout、Transparent 参与。结果为 `lerp(原色, 原色 × _CardLineColor.rgb, saturate(R × _CardLineStrength))`。白色线图在强度为 1 时对整块已覆盖发片乘色。希望只在 Alpha 内沿出现暗线时，在线性 R 图中画出内沿，其余区域置黑。

Card Line 不扩张几何、不填补透明孔洞，也不向 Ho 写一条新的轮廓。单面平片只靠剔除正面的几何壳，无法沿每条内部 Alpha 边界生成实体背面。

## 覆盖检查

- **主发片已透明，边仍很实**　核对壳覆盖图是否绑定。绑定后底图 A 和 Opacity 不再限制这条边，`_OutlineColor.a` 仍参与计算。
- **颜色可见，Ho 轮廓附件为空**　透明材质要启用 Write Ho Front Coverage 并同步状态。另查前层与描边各自的裁切阈值。
- **只在特定角度压住眼眉**　对照同一帧眼眉、前发和倒壳的真实绘制次序，检查深度、模板位与附件是否沿用。面板不会自动建立眼眉模板协议。
