# Editor

`HoShader.ZZZURP.Editor` 保留包内独立的原生材质控件。`ZzzPackedChannelsDrawer` 将共存在 Vector 中的饱和度与对比度显示为两个独立滑条；材质属性名、Vector 存储、默认值与采样不变，不依赖 LWGUI。

- `MaterialUI`：后续参数分组、通道说明、来源与未知项提示。
- `Importers`：显式映射静态导出元数据、贴图颜色空间和材质参数，并检查缺失项。

导入器不得在未知槽位或版本上静默猜测，不在包内搜索或分发游戏资源。输入合同见
[EvidenceContract](../Documentation~/EvidenceContract.md)。
