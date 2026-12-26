# 前发与刘海描边

> 研发档案，保留当时的条件、结论与参考路径。当前功能见 [Hair_URP 使用手册](../../../Hair_URP/Documentation~/index.md)。

## 终末地证据

- **秋栗透明前发。** 原抓帧 `031607` 的 HairT99 与 Outline100 连续使用同一组 41,901 索引、同一深度模板附件与相同的透明混合状态。Outline100 用 `Cull Front`、`ZTest Less`，在眼眉模板 bit 16 已置位的位置跳过描边。Eye PreGB 的 Draw Over Hair 将模板从 36 改为 52，眉眼 Overlay 另读掩码 20。HairT99 保持模板，透明描边根据底图与材质透明度参与混合。当前 Viewer 将早期卡片、HairT 与描边、后续卡片及深度回写有序接入。调度审计（`HoShaderResearch/ZMD_URP/Documentation~/TechnicalAudit/03-RenderFeatures.md#原生描边接线与边界`） · 源模板状态审计（`HoShaderResearch/ZMD_viewer/Tests~/outline_stencil_state_audit.py`）
- **艾尔黛拉不透明前发。** 原抓帧 `025956` 的 Hair01 Outline94 同样绘制扩张后的背面并读取眼眉模板。片元另按 `HairBrowMask.R < threshold` 裁剪，并从未扩边位置读取当前相机的材质法线和已解析角色阴影。描边的可见性由该次绘制的入场深度与模板决定。当前实例的眉眼遮罩活跃资源指向默认白图候选，抓帧未导出其像素。此例的局部宽度来源是几何与 `OutlineMask`。表面审计（`HoShaderResearch/ZMD_URP/Documentation~/TechnicalAudit/01-SurfaceMaterials.md#原生描边秋栗透明变体与艾尔黛拉-hair01`） · 片元实现（`HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldOutlineOpaqueNative.hlsl`）
- **作者控制。** 两条原抓帧路径复用平滑法线扩边的 VS。共用主色 UV，在顶点阶段对 `OutlineMask` 取 LOD0，R 控制宽度，G 控制深度偏移。所查秋栗与艾尔黛拉 Hair01 样本的深度偏移为零。两件本地 512×512 导出 mask 的 R 值分别有 7.0%／9.6% 为零、33.7%／52.9% 为满值。这个统计包含整张 UV 纹理，不能换算为刘海的屏幕覆盖。纹理契约（`HoShaderResearch/ZMD_URP/Documentation~/TextureRegistry.md`） · 扩边取样（`HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldOutlineNativeVertex.hlsl`）
- **近景验证。** 本地 Viewer 中，秋栗 `view2-native` 与 `view2-outline-off`、艾尔黛拉 `saved-closeup-source-entry` 与 `saved-closeup-native94-off` 在同机位对照。开关改变了额前发束侧边、尖端和层叠交界，部分变化落在整个头部剪影内部。关闭秋栗的宽度遮罩后，更多发束边缘和尖端出现变化。许多细暗线在关闭描边后仍可见，A/B 只能把实际变化处归因于该次描边。图像来自使用原抓帧证据接线的 Unity Viewer。秋栗验证入口（`HoShaderResearch/ZMD_viewer/Tests~/Editor/EndfieldAkekuriNativeOutlineChecks.cs`） · 艾尔黛拉验证入口（`HoShaderResearch/ZMD_viewer/Tests~/Editor/EndfieldArdeliaOutlineEntrySceneChecks.cs`）

## Hair URP 方案

- **立体发束**使用可选的背面扩张轮廓。前发有实体厚度、独立网格边或彼此遮挡的几何时，轮廓可以出现在脸前或整头剪影之内。对额头、眼眉和尖端相邻区域，由连续的平滑扩边法线、可绘制的逐资产宽度遮罩和实际深度控制。深度偏移默认零。
- **单面发卡**默认关闭扩张轮廓。若发丝尖端或孔隙完全由 Alpha 在三角形内部切出，扩张顶点只改变卡片位置，找不到那条纹理边界。正面卡片没有可用的背面轮廓时还会被 `Cull Front` 剔掉。双面绘制仍可能把卡片边框、重叠带或眉眼上方涂黑。需要描线时，单材质优先评估作者轮廓遮罩或距离场。需要跨发卡的遮挡线时，再单独验证发束 ID 与深度组合。这里是 Hair URP 的设计候选。
- **验收**用同一镜头布置实体前发、Alpha 裁切卡片与眼眉遮挡三个样本。保存正面、侧面和近景，再分别切换描边、宽度遮罩与卡片覆盖。实体发束要保留眼眉前的局部发束边且没有整圈越界，宽度遮罩为零处没有额外扩张。卡片默认应保留尖端、孔隙和透明叠层，眉眼区无整片黑边。新增纹理边缘方案要另外检查斜视角、不同渲染尺寸和多卡重叠。
