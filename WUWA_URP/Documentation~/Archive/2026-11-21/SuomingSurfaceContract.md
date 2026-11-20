# 锁暝表面输入与首段移植

更新日期：2026-11-20。数据身份：`3.8.0-resource3.8.12` / `R2T1SuomingMd10011`。
当前是原生表面处理的局部移植；游戏最终光照、阴影、描边和合成仍待还原。

## 已确认的输入

主模型为 77,701 顶点、98,596 三角、343 骨、4 UV、161 morph、7 个主表面分区。
其位置、三角索引、四组 UV、顶点色已在明确 ActorX 坐标/通道转换后与 WWMI 原始流逐值吻合。
分区顺序为 Bangs / Hair / Face / Up / Down / Cloth / Eye。

静态提取得到 82 个叶材质与父材质默认纹理。BC7Prep Mode7 解码的整数移位截断已修复；
五张底色的原始压缩块与 GPU 抓帧精确一致。两帧共有 30 个同名静态资产压缩资源精确匹配。
原始包、准确版纹理、shader bytecode、CB 和截图保留在 `D:\WUWA_unpack`，不进入 UPM。

七个主表面使用的 12 个 VS/PS 已按零种子 FNV-1 与抓帧 shader hash 精确匹配。
主表面 PS 均写入七个 MRT，属于 GBuffer 表面写入阶段。
六材质的 Material CB 是 b4；Eye 为 b5，不能按固定槽位统一解释。
可求值的 2,141 个 preshader 输出与对应实帧 Material CB 在 `1e-5` 内全部匹配。
仍有 60 项资源相关/未支持的输出，保留为未求值。

全身帧存在两轮角色绘制，最终主视图使用后面的 epoch；其 Material CB 与首轮逐字节一致。
相机、屏幕资源和光照参数不能据此认定相同。

## UPM 当前实现

`WuwaSurfaceInputs.shader` 只用于显式检查已绑定输入：

| ViewMode | 内容 |
| --- | --- |
| 0 | BaseMap 原始底色 |
| 1 | TypeMask RGB |
| 2 | PackedNormal RGB |
| 3 | RegionMap R |
| 4 | 顶点色 RGB |
| 5–8 | UV0–UV3 |
| 9 | 下述 Body 切线法线解码 |
| 10 | 下述 Body 区域 ID 选择，红通道 / 15 |

`Includes/WuwaSurfaceDecode.hlsl` 的来源为精确匹配的 Up PS `9e859bf355d88069`：

| 函数 | 原生行为与边界 |
| --- | --- |
| `WuwaDecodeBodyTangentNormal` | t0.xy × 2−1，Z 为 `sqrt(clamp(1-dot(xy,xy),0.00784299988,0.992156982))`；由 `cb4[91].z` 调制。preshader 确认该参数为 NormalStrength，捕获值 1。本函数止于 TBN 变换之前，不额外 normalize |
| `WuwaDecodeBodyRegionID` | `uint(RegionIDTex.r*255.5)` 的低/高 nibble；高 nibble 非零且 TypeMask.a≥0.5 时选择高值。ID 不自动等同金属/皮肤类别 |
| `WuwaEncodeBodyGBufferColor` | `sqrt(saturate(surfaceColor))`，对应 MRT2 RGB；不是 sRGB 编码，输入也不是直接 MainTex |
| `WuwaEncodeGBufferNormal` | 原生八面体法线编码，包括 z≤0 的折叠分支；调用方须提供正确空间与归一化后的法线 |

Body 图槽不能套用于 Hair/Face 的不同布局。区域索引纹理是线性数值图，原采样为最近点；
Unity 预览中的 PNG/mip 链尚未证明与全部原始 mip 逐位一致。

## 本机证据入口

- `work/suoming-capture-analysis/static-capture-mesh-proof.json`
- `work/bc7prep-audit/mode7-after-patch.json`
- `work/bc7prep-audit/fixed-frame1-blocks.json` / `fixed-frame2-blocks.json`
- `work/material-research/shaders/capture-shader-matches.json`
- `work/material-research/shaders/matched/`：原 DXBC、ASM 与辅助反编译 HLSL
- `work/material-research/preshaders/`：每项原 opcode、参数表达式、捕获值与误差
- `work/suoming-capture-analysis/main-epoch-material-buffers.json`

工具源码、版本与 patch 位于 `D:\WUWA_unpack\scripts`、`patches`；
所有路径均以该本地工作区为根。完整抓帧和独立检查文档见工作区的 `docs`。
