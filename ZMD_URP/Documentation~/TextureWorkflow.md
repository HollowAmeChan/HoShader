# ZMD 纹理：压缩、解压、导入与使用流程

更新：2026-11-16。与 [固定槽注册表](TextureRegistry.md) 一起维护。原始资源来源于用户本地资源工作区，不属于 UPM 可分发内容。本文中的“保真”分别限定为字节、格式、mip、采样或特定材质消费者；任何一层通过都不自动构成最终游戏画面一致。

## 四层数据不要混用

| 层 | 输入 → 输出 | 应保留的依据 | 不应进行的替代 |
|---|---|---|---|
| 容器解包 | 已验证的本地 VFS / Bundle 闭包 → serialized Texture 对象及 streaming payload | build、CAB / PathID、Bundle 闭包、类型/header、stream offset/size | 按文件名猜纹理身份；把容器压缩当图像压缩 |
| GPU 纹理块导出 | Texture header + payload → `RawTextures/*.bytes` / `unity_texture_payloads.json` | Unity TextureFormat 数值、颜色空间、宽高、mipCount、整块与各级 SHA256 | 先转 PNG 再认为“压回 BC7 就还是原资源” |
| 检查图解码 | BC / 原格式 → PNG / 浮点检查图 | 原 payload 的独立保留；显式解码器与通道说明 | 把解码 PNG 当成原 BC 块、完整 authored mip 链或 HDR 数据 |
| 引擎使用 | 原块 Texture2D / 明确 PNG 降级 → 固定材质槽 + 当前帧 Feature 资源 | GUID、原槽映射、ST、keyword、pass/render state、实际 shader consumer | 因“有图”强开分支；把相机 RT 当静态材质贴图 |

## 1. 确认原资源与完整依赖

先在 `D:\ZMD_unpack` 使用已有工作区导航与经过验证的 Bundle 闭包流程。当前女管理员基线位于：

```text
output/endfield/builds/20261016_66da2b09/
  endminf_uimodel_closure/
  models/endminf_uimodel_original/
    unity_material_inputs.json
    unity_resource_settings.json
    unity_texture_payloads.json
    RawTextures/*.bytes
```

`unity_material_inputs.json` 保留原材质槽、纹理名、ST、标量、颜色和 keyword；`unity_resource_settings.json` 保留纹理 header 与 sampler 以及材质渲染状态。它们与 shader variant/program 身份是三类互补证据。相同名字出现不同 CAB / PathID / 内容时必须显式处理冲突，不能任取第一个对象。

新增角色优先复用现有导出器和闭包清单，不重新设计容器解密/图像格式。来源 build 不同就单独登记；不要把旧社区 FBX、当前贴图、另一版材质默认值混成“原生数据”。

## 2. 优先导出原 GPU payload 与每级 authored mip

已验证工具：`D:\ZMD_unpack\tools\EndfieldTexturePayloadExporter`。从解包工作区执行：

```powershell
dotnet run --project tools/EndfieldTexturePayloadExporter -c Release -- `
  output/endfield/builds/20261016_66da2b09/endminf_uimodel_closure `
  output/endfield/builds/20261016_66da2b09/models/endminf_uimodel_original/unity_resource_settings.json `
  output/endfield/builds/20261016_66da2b09/models/endminf_uimodel_original
```

该工具直接保留原块，不翻转、不重采样、不解码重压、不重建 mip。其 manifest 记录 source CAB/PathID、TextureFormat/formatId、sRGB、尺寸、完整 bytes SHA256，以及各 mip 的 level、width、height、offset、bytes、SHA256。未知布局、header 冲突、不完整 mip 与尾部额外字节都拒绝，不能静默降级。

2026-11-14 女管理员本地基线导出 **39 个对象、324 级 mip、56,188,400 字节，0 个必需失败**；对象格式为 4×BC5、28×BC7、7×RGBA32。这个数字是该 build 闭包的数据清点，不是所有角色/场景的格式全集，也不等于 Forward 采样槽数量。

当前导出器明确实现的布局（以实际工具源码为准）：

| 格式 | 每级 payload 大小 | 当前验证范围 |
|---|---|---|
| BC5 / BC7 / DXT5 | `max(1,ceil(w/4)) × max(1,ceil(h/4)) × 16` | 女管理员对象实际包含 BC5/BC7；DXT5 只有导出器布局支持，不借此宣称该角色使用 |
| DXT1 / BC4 | 同上块数量 ×8 | 导出器布局支持；新增资源仍需独立 header/平台验证 |
| RGBA32 / ARGB32 / BGRA32 | `w × h × 4` | 女管理员包含 RGBA32；通道顺序保持具体 formatId |
| 其他 | 由工具显式支持，否则停止 | 不按相似格式猜大小；HDR cubemap / 后处理资源走其独立导出器与审核 |

容器压缩与 BC 图像块不是同一种压缩；这里只计算 header 已确认的 GPU payload。各级必须连续、无重叠、无漏级，所有尺寸与总长必须闭合。

## 3. 解码检查只产生派生图

需要通道查看或外部图片对照时，使用解包工作区现有的 Texture2D 解码工具输出派生 PNG。原始 `RawTextures` 与 manifest 保持不可变。派生图应记录源 payload SHA、解码工具版本、输出类型和是否只导出 mip0。

- BC5 原图 RG 用作 XY；NormalMap 导入器的自动重排不是本材质所需的“解码”。
- 头发 HN 为四通道：RG 漫反射法线、BA 高光法线。不能转 BC5、灰度或 RGB 丢 A。
- Iris MatCap 的 A 是独立混合输入，不能因“看起来不透明”移除。
- Base.A 随家族分别是 AO、scattering 或透明/乘法输入，不能统一按 alpha transparency 处理。
- PNG 保存出来的颜色值不能证明 sRGB/Linear 标记正确；以原 header 和具体消费者为准。
- 后处理 RGBA16F LUT / BC6H cubemap 的 HDR 范围不能由 8bit PNG 代表。不要沿用角色普通色图的解码/导入预设。

压回 BC7 会产生新的有损编码；即便肉眼相似，字节与 mip 已不同。这个派生资源必须拥有新身份与不同的验证记录，不能继承原始保真结果。原始贴图已是 GPU 格式时无需再压一次。

## 4. Unity 原块导入（正式基线）

当前验证工程使用既有 `EndfieldOriginalTexturePayloads` / `EndfieldOriginalMaterials` 导入器：

1. 从同一份 `unity_texture_payloads.json` 与 resource sidecar 交叉检查格式、formatId、宽高、mipCount、sRGB。
2. 验证路径不能逃出本地原资源目录，并核对 bytes 总长、整块 SHA、每一级 offset/size/SHA。
3. 用原 TextureFormat、原 mipCount、原 sRGB 构造 Texture2D；`LoadRawTextureData` 后 `Apply(false, false)`，**不重建 mip**。
4. 恢复原 wrap/filter/aniso/resource mipBias；保存到本地 `Assets/EndfieldLocal/Original/NativeTextures/*.asset`。更新同名资产时保留已有 asset/GUID。
5. 读回 raw bytes、graphicsFormat、mipmapCount、宽高和每级 SHA；另一个全新 Unity 进程重开验证落盘后的同一资产。

`.asset` 原块 Texture2D 没有 PNG `TextureImporter`，这属于正常情况。Inspector 中控仍显示实际 graphicsFormat 和 mip 数；它提供导入提示，不替代完整 payload/hash 检查。

唯一预览工程位于仓库根 `Tests~/ZMD_viewer/UnityProject`；不要为了重跑导入建立第二个预览工程。原资源和生成资产继续 Git 忽略，UPM 中只发布代码、注册表和文档。操作入口见 [Viewer 指南](../../ZMD_viewer/Documentation~/Guide.md)，不要在同一工程已打开时启动第二个 Unity。

## 5. PNG 降级导入（明确记录）

只有原块缺失或明确做派生检查时使用。现有 importer 的降级配置包括：`Default`、原 sRGB、FromInput alpha、关闭 alpha transparency 扩边、Uncompressed、关闭 Crunch、NPOT None、原尺寸上限、原 sampler 和原 mip 开关。

这会由 Unity 从 mip0 重建 mip 像素，因此**不保留原 BC 编码或 authored mip 像素**。必须在报告写明 `decoded-PNG fallback`，不能与 `.asset` 路径同级验收。若原资源要求 mip 而派生图只有一级，该限制必须可见。

## 6. 固定槽、ST、keyword 与实际消费

在 Shader Inspector 的“贴图中控”页，每个固定槽默认只占一行：ID、用途名称、当前绑定。悬浮槽名查看通道/用法，展开左侧箭头查看采样与导入详情。直接拖入贴图即可修改绑定；需要统一确认时开启“批量替换”，暂存后应用或撤回。筛选保留当前家族、全部槽位、已绑定和文本检索。支持多选与 Undo，不猜测资源名称或跨角色绑定。中控只改 texture 引用，保留 ST、导入、开关、keyword、queue、深度与 Pass 状态。

真正的原材质导入仍由 DTO 精确映射，包括：

| 原槽 | 当前稳定槽 | 注意 |
|---|---|---|
| `_MetallicGlossMap` | `_PackedMap` | Hair 与 Cloth 的 R/A 语义不同 |
| `_SplitNormalMap` | `_BumpMap` | 头发四通道 HN，不与 generic Bump 混绑 |
| `_ShadowLutTex` | `_SkinShadowLUT` | **该 skin LUT 是 BC7 sRGB**；与 post linear log LUT 不同 |
| `_SDFMask` | `_SDFMask` | 唯一原生 CMM 槽；历史副本槽已删除 |
| `_HighlightMap` | `_FaceLipMap` | 面板显示“面部高光 RGB”；消费完整 RGB 与 XY view offset |
| `_LineMap` / `_StrokeMap` | `_HairLineMap` / `_HairStrokeMap` | 相互独立；Line 有独立 ST 和无 mip bias 采样 |
| `_MatcapTex` | `_EyeMatcap` | 保留 RGBA，非通用 `_MatcapMap` |

已选原程序的 surface SampleBias 为 **-1**，由 actor profile / camera API 发布的独立 `_EndfieldNativeSurfaceSampling` / `_EndfieldNativeMipBias` 合同消费。不要把 -1 写回 URP 全局或所有 Texture 的 resource mipBias。Base/Normal/Packed/Emission/Emotion/Highlight/CMM/MatCap 用原 bias；Line 为无 bias Sample；SDF/RD/RS/SkinLUT 固定 LOD0。具体边界见 [NativeSurfaceMipBiasContract.md](Archive/2026-11/NativeSurfaceMipBiasContract.md)。

原 Emotion Blend=0、StrokeOff、无 EMISSION keyword 等是有效的原始状态，不为“把所有贴图都用上”强制开启。实时 AO、深度、角色阴影、Rim 遮挡、Overlay receiver/metadata/stencil 由当前帧 Feature 发布，不能用固定静态贴图代替。

## 7. 长期验收与扩展

每次新增角色/环境，至少分别记录：原对象库存 → 槽映射/GUID/ST → variant/keyword/pass → payload/格式/颜色空间/全 mip → shader 通道消费 → 当前帧 Feature → 实际动画预览。保留原始数据、派生物和报告之间的 build / source hash 关联。

注册表静态校验：

```powershell
python ZMD_URP/Tools~/texture_registry.py --write
python ZMD_URP/Tools~/texture_registry.py --check
```

更新某个 build 的完整原资源库存时，显式提供已有导出目录：

```powershell
python ZMD_URP/Tools~/texture_registry.py --refresh-source `
  D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/models/endminf_uimodel_original `
  --write --check
```

该命令只读取三份 metadata JSON 并更新注册表的 `sourceResources` / `sourceInventoryManifests`，保留其他 build 库存；核对 build、header 与 payload manifest 相符，记录原材质引用和 payload SHA。它不复制/解码原图、不验证 raw bytes，也不自动给新资源添加材质消费者。新槽/通道/证据仍由审核后人工登记。

它检查固定槽覆盖、重复键、源码消费者、证据链接和表格同步，**不声称** GPU 分支执行、全 mip 导入或最终图像一致。真实预览仍需 Unity 6000.3.15f1 在唯一工程的普通默认启动与 Player 中确认，保护现有 AO/DoF/Overlay/阴影/Rim/MC1。

参考本地 HoLilToon 的贴图总览，以及相邻 HoShader 包的紧凑属性行与 T/ST 按钮。本包独立实现固定槽列表，没有复制自动文件名匹配算法。15 个有效槽的来源、通道和用途统一由注册表维护；T16–T22 的历史近似槽已退役，不重复分配。
