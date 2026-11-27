# HoShader LWGUI

本目录是 HoShader 仓库内维护的 LWGUI UPM 分支，初始基线为 Jason Ma 的 LWGUI **1.41.0**（`1.x`，commit `0acba799ec7d582ebb667ea6db0aefd32fd8c2ef`）。1.41.1 增加复用 LWGUI 窗口的原生 HDR ShadowRamp 编辑与 owner provider API，保留现有资源与 Unity GUID。后续定制集中在此目录进行。

## 安装

本机通过 Unity Package Manager 的 **Add package from disk** 选择本目录的 `package.json`；也可用 `Client.Add("file:D:/Unity_Fork/HoShader/LWGUI")`。BREAK_URP 与私有预览工程采用这一本机路径。

发布后从同一 HoShader Release 下载 `com.jasonma.lwgui-日期号.tgz`，通过 **Add package from tarball** 安装。Release 的日期号记录在 `version_info.json`，`package.json.version` 保留兼容的 SemVer。当前为 `1.41.6`；后续自定义按兼容性增加 SemVer，不用日期号替代 API 版本。

提交并发布本分支后，也可以使用 HoShader Git 子包 URL：

```text
https://github.com/HollowAmeChan/HoShader.git?path=/LWGUI#vYYYYMMDD-HHMMSS
```

该示例的 tag 必须替换成实际已经发布的版本；本机尚未提交的修改以磁盘包为准。

## 身份与材质包

包 ID 继续为 `com.jasonma.lwgui`，程序集及命名空间沿用上游，显示名为 **HoShader LWGUI**。它是上游包的替代来源，不与另一份 LWGUI 同时导入 Assets。用 Package Manager 更换来源即可，不需要复制两份源码或重建材质资产。

Cloth、Hair、Skin/Eye、Environment/Sky、Effect、Fur 与 Commercial Skin 采用这一份可选框架。没有兼容的 LWGUI 包时显示 Unity 原生平铺属性，并保留材质状态校验。ShadowRamp 在上游 Ramp 控件上增加资源后端，沿用原编辑窗口与按钮。

## 上游与后续维护

- 原始许可证保留在 [LICENSE](LICENSE)，原作者与版权声明保留。
- [UPSTREAM.json](UPSTREAM.json) 记录基线 commit、原文件 SHA256、排除项和已修改上游文件。
- 上游使用文档保留在 [README_CN.md](README_CN.md) / [README.md](README.md)。
- 本仓不嵌套第二个 Git 仓库；排除上游 `.github`、`.trae` 与 `.gitignore` 等独立仓维护文件，保留框架源码、样例和文档图片。
- 合入新的上游版本时先逐项核对本地差异；实际自定义文件加入 `modifiedUpstreamFiles` 并记录行为与兼容性。
- 包发布接入 HoShader 既有日期发布流程，不修改上游程序集名及资源 GUID。

ShadowRamp 属性：`[ShadowRamp(group, RGB, Centers, LibraryKey)]`；R/RGB/RGBA 控制可见通道，Centers 用于直接 UV 采样，Endpoints 用于 Shader 显式中心 UV 映射。原 PNG Ramp 工作流保留。未带曲线 metadata 的旧 1D 纹理只预览/选择，Clone 后才编辑，不能覆盖原图；新资产保存 RGBAHalf 纹理子资源。自有资产 Save/Discard 保存两份曲线，外部 owner provider 的 Save/Discard 只保证当前 Editor 会话恢复基线，其 Baker 如已自动保存则编辑也已落盘。

导入的响应权重使用 `ShadowRampStorage.CreateWeighted(path, gradient, width)`，公开 `ResponseEncoding` 为 Weights，纹理名固定 `HoShadowResponse.Weights`，始终按 Endpoints 烘焙和编辑四个通道。Clone 继承该语义；普通 Create 为 Color。外部 provider 可选实现 `IShadowRampEncodingSource` 提供语义，以及 `IShadowRampUndoSource` 只重烘撤销后的数据、保留原作者数据的权威状态。选择器只搜索已注册族目录与当前纹理的 Assets 目录；Clone/Create 优先保留当前资源所在目录。

1.41.2 增加 `PackedVector`，为同一 Vector 中含义独立的分量提供具名滑条与数值输入，例如 `[PackedVector(GSurface, Hue, Neg1, 1, Saturation, 0, 2, Value, 0, 2, Gamma, 0.01, 3)]`。参数依次为组名及一至四组标签／建议最小／建议最大；标签下划线显示为空格。ShaderLab 属性不接受负数字面量，因此负边界写成 `Neg1` 或 `Neg0_5`。相同上下界仅显示数值框；标签 `_` 跳过该分量。数值输入允许超过滑条区间，绘制不修改原值；多选编辑只更新各自目标的一个分量，保留其他分量并支持 Undo。原 Vector 属性、默认值、CBUFFER 与资产无需迁移；缺少框架时使用原生 Vector 控件。

1.41.6 增加材质 Inspector 的「中 / EN」即时切换，默认中文，沿用 `HoShader.GUI.Language.English` 偏好，与既有 Gem / ZMD Inspector 同步。材质包在 `Editor/Localization/HoShader.zh-CN.json` 自持词表，格式为 `{"entries":[{"source":"Base Map","translation":"主贴图"}]}`；原始显示名为中文时附加 `english` 字段。框架按 Shader 所属目录加载最近的词表并缓存，项目导入变化时清理缓存，不在每次绘制扫描或读取文件。未知文本回退到原文。UI 在解析既有 ShaderLab 显示名、提示与按钮命令之后翻译，属性名、选项数值、Keywords 和曲线数据保持原样。中英文均可搜索；切换不重建材质 metadata，不改变组分展开状态，不触发材质 ChangeCheck。顶层仓库—Shader 标题保持原文；UnityEngine.Rendering 的原生枚举符号以及 Unity 自带 RenderQueue / GPU Instancing / GI 控件保持原生行为。

1.41.6 为只读预设及普通一维贴图提供明确的「编辑副本」入口：仅在显式点击并选定新 Assets 路径后创建可写曲线资产、赋给当前材质并打开编辑器。取消不改变绑定；源资源始终保留。Save/Discard 只作用于有可写曲线 owner 的资产。旧版响应权重明确标注为旧权重；通用 Clone 保留编码，不把三段权重误当最终 RGB。裸纹理重建曲线仅移除严格共线的采样点，保留非线性及各通道、中心/端点采样。
只读曲线资产的独立 Inspector 也禁用曲线及 Save/Discard，并提供显式创建副本入口；编码名称区分颜色渐变和旧版响应权重。包内曲线在导入及全局 Undo 时不执行 Bake。

组分复制按共同属性 ID 和兼容类型匹配，可在包含专属字段、隐藏字段及不同排列的 Shader 之间传递公共参数；单行参数仍支持向不同名字的同类参数粘贴。贴图引用、平铺与偏移作为一个贴图值复制／还原，并参与修改检测；“仅数值”粘贴保留目标贴图及 ST。菜单粘贴后调用目标 ShaderGUI 校验派生贴图标志、Keyword 和 Pass，并支持 Undo。新捕获的材质参数预设包含可选 ST；旧预设没有 ST 标记时保留目标 UV。

1.41.5 增加组分齿轮菜单、仅数值复制、颜色／向量通道条件、物理单位显示和三种表面模式控件，并修复 BitMask 构造时机。使用这些控件的材质包要求最低 1.41.6；旧版本按兼容策略使用原生平铺回退。

描边毫米存储：`OutlineWidth(group, mode, 1)` 直接编辑局部毫米；两参数形式为旧版包保留原来的显示换算。新材质包的米值迁移到实际毫米值，像素参数保持像素。
