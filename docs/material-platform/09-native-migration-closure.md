# 阶段四 B3a：原生输入与共享模型收口

2026-11-26。全量隔离预览覆盖 167 个旧源、173 个 anchor／家族提案，**173 个均无转换阻断**。这是可用于生产预览的新模型路径，不是已替换 BREAK_URP，也不是旧 toon 的逐像素复刻。

## 按实际消费者增加的能力

Eye 与 Skin 同包，增加独立 R 光滑度图／own raw-UV ST／倍率与 assigned flag，无图保持原 `_Smoothness`。Forward、Capture、HoSurface 与 RT 使用同一数值定义；RT 复用原有槽与签名，不扩 ray payload／LUT ABI。材质同步仍是 Eye 本地公开 API，不增加跨族 GUI 依赖。

Skin／Eye 增加 Ho 实时 AO 强度、线性 R 遮罩、center-gain contrast 与 level；Cloth 只补实际需要的实时遮罩，既有强度保留。遮罩使用 BaseMap UV，只控制 Ho 实时 AO，不改变烘焙 AO、管线 SSAO 或 RT 数值 AO。Ho 不可用时先中性回退，不拿 1 去做 level remap。实际 9 个相关提案的烘焙图均未绑定，白色烘焙 AO 的 mask 本来无影响；真实空间烘焙 AO＋mask 仍严格阻断，需要独立烘焙，未泛化支持。

Cloth／Hair 原生透明倒壳具有独立 `_OutlineCoverageMap` R／own ST、自动 assigned flag 与 `_OutlineCutoff`。未绑定图时使用表面覆盖；不透明仍为实心壳，裁切与透明使用各自明确阈值。ColorMap 只读 RGB，alpha 与独立覆盖分开。可见透明壳使用 One／OneMinusSrcAlpha、RGB×alpha 一次且不写深度；Ho 壳沿用显式 `TransparentHoCoverage` opt-in，输出有效覆盖而非光学透明度。缺省不把透明壳泛写到不透明 Ho 数据。

旧透明壳确有 RGB×alpha 后再 SrcAlpha 的 alpha² 行为，以及 0／负 cutoff 的零覆盖深度／模板贡献。新单次预乘和 `.001` 最小 floor 是逐材质明确采用的原生模型决策。自定义源 Outline RGB／alpha blend 不在该命名决策内，保持阻断；固体源的标准 alpha OneMinusSrcAlpha／Zero 两种保存形式均识别。

## 静态输入与具体新模型决策

`OutlineCoverage` 在 raw UV0 域先走旧 OutlineTex ST，再走 AlphaMask ST，按旧五种 alpha 方程烘焙；不乘 MainTex／主色 alpha。目标 coverage identity ST、OutlineColor.a=1，避免再乘一次。`OutlineColor` 只烘焙描边 HSVG RGB，保留其源 OutlineTex ST，与主图校色分开。

一处 FACE 1 发光源没有 Main／Emission 图，主色白且 HSVG 中性，MainStrength .25 对白色表面恒等。限定决策明确改用 emission mask 自己的 sampler，避免猜引擎缺 Main 的 sampler；HDR／RGBA 权重保留。默认 API 仍严格拒绝这种未明确选择的采样状态；非白／非中性／动态输入继续阻断。

Alue FACE_2p 的 F0=.48 会使漫反射剩余为 .52，即使关闭直接高光仍有效。该源明确采用 Skin F0=.04，剩余变 .96，保留原底色而不暗化底色来掩盖新的反射率。非 Skin 角色上的旧共享 SSS 通过另一项限定决策归零；Skin 自己的 SSS 保留。不能用这些 code 绕过金属、空间 F0、动态图或其它独立 blocker。

## 模型 wrapper 与事务

计划新增显式 `createModelWrappers`，要求 native owner 解析与保留模型 anchor 同时开启。Preview 冻结每个源模型的全部意图／anchor、根相对层级、组件 index／slot、mesh／rig／组件结构签名和原文件哈希。Apply 创建与源模型相连的 Prefab Variant，保存后重新验证结构和每条家族绑定；不改原模型／meta，不自动替换已有场景引用。

新增 variant、fork、派生图与父目录统一纳入原事务 journal。模型独有的非 anchor 家族也创建真实 fork。原模型默认仍是 anchor；新 wrapper 的分流完成数量单独报告。中途异常按原字节回滚，之后可在同 Editor、同路径重试；检查真正存在的资产，避免 Unity RecentlyDeleted GUID 缓存造成误拒绝。Restore 同时保护原资产、只读依赖及所有新建资产 importer 的未保存编辑。

真实 4 个 FBX 的隔离副本与生产 native-v2 对照：**121／121 个槽身份一致，4 wrapper／41 意图／29 分流一致，10 个预览无阻断**。实际 Apply 已创建 4 个原 GUID anchor、6 个 fork、4 个 wrapper；新 Editor 进程重载验证相同结果，121 个原模型槽保持身份，80 个非目标 wrapper 槽原样保留。主 journal Restore 后原有 326 个 Assets 文件与 46 个目录完整恢复，新增 fork／wrapper／派生资产全部移除。

不霍啦有一个原生空槽，已确认属于原状态；未填造材质。复制的 179 文件约 173 MB，生产源和原模型／meta 保持不变。这个稀疏 metadata 宿主未安装旧整套管线扩展，旧 Shader GPU 编译缺 include，不用于声称实际模型渲染通过；真实旧／新 GPU 对照另在装齐依赖的宿主完成。

## 验证与边界

| 范围 | 结果 |
| --- | --- |
| Eye 光滑度 | D3D11／D3D12 各 49 项；ownST、sampler、倍率 0、无图回退、表面模式与发光独立 |
| Eye Ho 实时 AO | D3D11／D3D12 各 61 项；mask、strength、remap、不可用中性、direct／emission 不受影响 |
| Skin Ho AO | D3D11／D3D12 各 28 次真实 Forward／Forward+ 读回，包括 BaseMap UV、strength×mask、contrast／level 与不可用回退 |
| Eye RT | D3D12 实际 DXR 验证通过，新 Eye 贴图路径及既有 120 个法线 parity 样本通过 |
| Cloth／Hair 透明壳 | D3D11／D3D12 各 79175 逐像素／状态断言，普通 Stock 相机与既有物体／像素／GD／模板回归通过 |
| 材质映射 | 284 项；新 F0／非 SSS 决策作用域、Eye 贴图与实时 AO、其它 blocker 保留和源不变性 |
| 描边／发光烘焙 | D3D11 687 项；五种方程、双 ST 链、旧实际可见 HSVG witness、不可读压缩／sRGB／HDR、Production 重载及反例 |
| 混合边界 | 284 项，8 个实际旧模板与两个已退役别名的不存在状态；无伪造复活旧 Shader |
| wrapper helper | 创建 32 项，跨进程重载／移除 7 项，原 owner 49 项复跑通过 |
| wrapper 主事务 | Apply 53 项、跨进程 Restore 13 项；同路径故障重试、新 wrapper／fork importer dirty 保护与完整原始文件集恢复 |
| 真实四模型事务 | 实际创建 4 anchor／6 fork／4 wrapper，跨进程验证 41 意图／29 分流、121 原槽与 80 非目标槽，主 journal 完整恢复 |
| Inspector | Skin/Eye 双语／混合选择被动重绘及 Undo 通过；七族静态契约检查通过 |
| 全量输入 | 810 个克隆源、428 个受保护生产文件保持原哈希，生产 Git status 与阶段四 A 起始字节相同 |

全量 Production 有 65 张派生图，含 mip 的数据载荷 1219.33 MiB，相对 Float 参考 3036.00 MiB；格式为 RGBA32 14、RGBAHalf 17、R8 14、RHalf 17、RFloat 3，生产资源无 CPU Readable 副本。纹理量化和连续采样限制仍遵守前阶段公开容差。

D3D12 的旧 Eye capture fixture 仍有已在基线复现的 unmatched-tag auxiliary MRT 清理断言；不把那套完整捕获检查报告为通过。本轮专属光滑度、AO、数值／RT 与相应 D3D11 完整 EyeRender 验证结果分别记录。

证据根目录：`D:/Temp/ho-specialized-upm-stage4b3a-20261126/`，主要包括 `full-final-preview.json`／`full-final-summary.json`、`full-preview-source-integrity.json`、`parallel-user-rtgi-integrity.json`、`wrapper-transaction-validation-v2.json` 和各 GPU 日志。真实模型 metadata 证据另在 `D:/Temp/HoActualLegacyModels-20261126/actual-model-evidence.md`。用户原有三份 RTGI 改动的哈希与初始备份逐一相同。

生产阶段仍须安装新的材质包、重新在目标工程生成具体预览、分批原地应用／重载／验证 wrapper 和引用，迁移生成器与 HoURP 默认 Lit 的旧引用，最后满足退役审计再移除旧材质包。
