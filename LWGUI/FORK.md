# HoShader LWGUI

本目录是 HoShader 仓库内维护的 LWGUI UPM 分支，初始基线为 Jason Ma 的 LWGUI **1.41.0**（`1.x`，commit `0acba799ec7d582ebb667ea6db0aefd32fd8c2ef`）。1.41.1 增加复用 LWGUI 窗口的原生 HDR ShadowRamp 编辑与 owner provider API，保留现有资源与 Unity GUID。后续定制集中在此目录进行。

## 安装

本机通过 Unity Package Manager 的 **Add package from disk** 选择本目录的 `package.json`；也可用 `Client.Add("file:D:/Unity_Fork/HoShader/LWGUI")`。BREAK_URP 与私有预览工程采用这一本机路径。

发布后从同一 HoShader Release 下载 `com.jasonma.lwgui-日期号.tgz`，通过 **Add package from tarball** 安装。Release 的日期号记录在 `version_info.json`，`package.json.version` 保留兼容的 SemVer。当前为 `1.41.1`；后续自定义按兼容性增加 SemVer，不用日期号替代 API 版本。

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
