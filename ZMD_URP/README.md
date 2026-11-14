# HoShader Endfield URP

终末地角色材质复刻 UPM 包，目标为 Unity 6000.3 / URP 17.3.0。以女管理员的真实模型、贴图和原动作进行本机验证；包内不包含游戏资产。

## 安装与材质

在 Package Manager 中选择 **Add package from disk**，选本目录的 `package.json`。Shader 为 `HoShader/Endfield/URP/Character`。材质面板沿用 HoShader 的中英切换、分组折叠、分组重置和渲染队列约定。

材质类型包括 Body / Cloth / Face / Hair / Eye / Overlay。基础路径不要求安装任何自定义 Renderer Feature，使用标准 URP 主光、附加光、级联阴影、SH 环境光及反射探针。

- P 图：**R 金属 / G 反射率 / B Shadow-AO / A 光滑度**，粗糙度取 `1-A`。原生 Hair 的 P.R 选择各向异性参考 frame，P.G 为高光系数、P.A 为第二高光强度。
- 原始纹理优先按 GPU 原格式和 authored mip 链创建 native `.asset`；法线数据保持线性与原通道。只有显式 PNG 兼容路径才选 Default + `RawRG`，不要让 Normal Map 导入器重排原始 RG/BA。
- 原生 Body Skin 按 `(R*A,G)*2-1` 解码，先重建 Z 再缩放 XY；脸部无 normal keyword/空槽由 importer 设为 BumpScale0，native 早退保持几何法线。非平坦 alpha/scale、scale0 与真实 Face fresh-import/倾斜几何回归已通过，误差分别为 `2.235e-8`、`0`、`7.45e-9`。
- 原生 HN 图使用 RG 漫反射法线、BA 高光法线；先重建 Z 再缩放 XY。旧社区法线混合模式仅作显式兼容分支。
- RD / RS 是彩色响应图，但原始 Texture2D 设置为 **Linear + Clamp**；Skin LUT/MatCap 使用 sRGB。隔离预览优先读取原始 `unity_resource_settings.json`，不要套用旧社区 `.meta`。
- `_SkinNative` 采用原始 body/face 的 shadow-dependent H/NDF、`.04` F0、`.96` 漫反射能量、独立 CMM rim 色；Face 保留真实 Emotion 2×2 图集和完整 XY/RGB Highlight，LUT 在 Emotion 后、rim 前索引，Highlight 仅进入主灯。
- 原生 Face CMM 用 shader 自己的 LinearClamp 与隐式 mip，几何混合复用同一次 G；当前接 URP 全局 mip bias 一次，原游戏 global bias 值仍未恢复。原始 BC/mip 数据已原样保留并校验；实际目标镜头的 mip 选择仍需游戏画面对照。
- Face SDF 需要 `EndfieldHeadBasis`，在绑定姿态指定头骨后执行 **Calibrate head axes from character root**。模型应朝根节点 +Z；不同模型请调整轴向。
- Eye 支持材质内视差和 MatCap。Body/Cloth 支持自发光、实时阴影和材质边缘光。

`Debug` 可检查 Base / Normal / Packed / Diffuse / Specular / FaceSDF / AO / External。

## 真实角色预览

预览源代码与所有生成工程均在仓库根的 `Tests~/ZMD_URP`，`~` 目录不会被 Unity 自动扫描。模型、贴图、动画、第三方研究归档、Library、Player 和截图均不提交。

```powershell
# 第一次复制本机资产并创建/验证场景
& .\Tools~\Preview.ps1 -Action Build
# 打开生成工程
& .\Tools~\Preview.ps1 -Action Open
# 在真实 GPU 上运行材质通道/透明/阴影/脸部 SDF 回归
& .\Tools~\Preview.ps1 -Action MaterialChecks
# 使用相同原始材质参数、模型和镜头进行本地 HGRP Fix 对照
& .\Tools~\Preview.ps1 -Action Reference
# 构建与运行 Windows 图形自检
& .\Tools~\Preview.ps1 -Action Player
& .\Tools~\Preview.ps1 -Action CheckPlayer
```

默认使用 `D:\ZMD_unpack` 恢复的当前版本女管理员模型、材质 DTO、纹理与资源设置，`-OriginalAssets` 可指定该导出目录；动作来自用户提供的 `ENDMINF` 目录，可通过 `-Source` 覆盖。只有显式传 `-OriginalAssets ''` 才使用旧社区研究输入，工程内已有原始副本不会覆盖这个选择。`-Unity` / `-Project` 可指定编辑器和隔离工程路径。不要把本机游戏资产复制到本 UPM 包。

原始导入按真实关键词启用材质功能，保留贴图 ST、颜色空间、采样设置和队列，并输出 `TestResults/Endfield/original-material-import.json` / `.md`；其中逐项区分 mapped、partial、unmapped 与 missing，数据成功导入不等于材质已经等价。`Reference` 仅在本机隔离工程内复制显式指定的参考 Shader；参考的默认 CharacterParams 尚非游戏运行时原值，截图不能用作原游戏逐像素评分。

当前已接入可选的原生 CP 光照链、女管 Overview 分层参数、原生主光转换及 Cloth 专用 BC6H 反射立方体。`EndfieldIlluminationProfile` / `EndfieldIlluminationPublisher` 按渲染相机发布数据；真实角色数值只由隔离 importer 创建，不随 UPM 分发。源静态参数、构造回退、显式适配器及未恢复项见 [IlluminationIntegration](Documentation~/IlluminationIntegration.md)。Skin 使用明确标注的解剖朝向适配，不能当成原始 palette 已恢复；面罩阴影条纹、原生特殊灯、预深度和同帧游戏视觉仍未验收。

当前本机纹理闭包已恢复全部 39 张原始 GPU payload、324 mips、56,188,400 bytes，并验证 native `.asset` 保存后由独立第二 Unity 进程重载的 raw SHA、格式、sRGB 和 mip 数不变。原来缺 PNG 的眼影已恢复 native BC7；38 张 PNG 仅作检查副本。材质实例化/别名/禁用状态仍按场景导入审计，不能用纹理库存代替。Face 的 Highlight keyword `partial` 是运行时适配边界，不表示近似唇部红通道公式尚未补完。

菜单舞台导出位于测试目录的 `StageExport`，同样不进入 UPM。若在另一台机器重新建立隔离工程，先用 `Tests~/ZMD_URP/Tools/export_xiyang_stage_blend.py` 从用户提供的 Blender 工程生成它，或用 `-StageExport` 指向已有导出目录；脚本会在缺失时明确报错，不会静默退回 Unity 默认地面。

三个预览动作取自提供的 FBX：overview loop、relax special、team idle。制备工具根据真实 FBX take 范围修复原 meta 的片段尾帧，匹配骨路径并验证实际蒙皮顶点运动。预览支持动画切换、暂停、进度拖动、速度、轨道相机及灯光旋转。

## 独立渲染效果

基础包为外部自阴影、屏幕 Rim、发影和线性间接光预留显式关闭的采样接口及 `EndfieldExternalInputs` 生产者 API。它不把其他 Shader 的 Ho 数据纹理直接当成兼容输入。

[FeatureIntegration.md](Documentation~/FeatureIntegration.md) 汇总 HoURP 与 Ho 扩展包已有功能、真实源码入口、OB/GB/SB/AC/capture 契约及需要新增/适配的内容。

## 证据与边界

[Research.md](Documentation~/Research.md) 固定公开参考提交、许可证与贴图语义证据。用户提供的 `.mat` 属于前人复刻配置，存在其他角色残留引用，不能视为原始 HGRP 参数。

已恢复当前女管理员实际材质变体的原始像素程序，部分材质内核已依其校正，但尚无同一帧原游戏捕获与逐像素匹配基准，不能称为彻底等价。实时角色预览使用 URP 光照适配；运行时 CharacterParams/IBL、预深度排序、表情、Lightmap/APV、MotionVectors、Ho 语义 pass 和完整游戏后处理仍须按 [MaterialParityLedger.md](Documentation~/MaterialParityLedger.md) 逐项验证。IK、LookAt 与布料动力学也没有被虚构成已经恢复的原运行时效果。

本轮受控 GPU 回归在 Unity 6000.3.15f1 / D3D11 / RTX 4060 / Linear、零自定义 Feature 下通过：131 张采样各只有一次 draw request。514 项断言含 262 项关键字/属性状态、131 项 finite 和其余 121 项功能/数值/渲染状态/编译检查，不是514项独立材质公式。Skin 保持43张采样、41项功能/数值/导入检查；新增六族CP绝对数值与Packed.R/A等测试。独立环境 compute 另通过7组/98个标量比较（最大绝对误差4.014e-7），尚不代表cube采样/half集成。源静态CP光照已接入；真实palette、完整特殊灯/屏幕阶段、运行态与同帧原游戏视觉仍未闭合。详见 [SkinNativeAudit.md](Documentation~/SkinNativeAudit.md) 与 [IlluminationIntegration.md](Documentation~/IlluminationIntegration.md)。
