# LWGUI 1.x 接入记录

当前版本更新：HoShader fork 1.41.1 提供 ShadowRamp 后端。七个 URP 材质包及 Effect_BIRP 的 Inspector 以 `[1.41.1,2.0.0)` 选择框架；缺包或旧版走原生平铺，材质校验始终可用。下文 1.41.0 测试属于接入基线，不再表示当前最低版本。

日期：2026-11-26。已按用户后续决定把 LWGUI 1.41.0 纳入本仓 `LWGUI/` 作为独立 UPM 维护，默认界面暂时保持上游行为。此前手写扁平主题、HEX、同行 ST 弹窗、齿轮双复制等仍不作为本次交付要求。

## 依赖与包边界

- 上游包：`com.jasonma.lwgui`，版本 `1.41.0`，tag `1.41.0`，commit `0acba799ec7d582ebb667ea6db0aefd32fd8c2ef`。
- 本机通过 `Client.Add("file:D:/Unity_Fork/HoShader/LWGUI")` 安装；发布后使用同一 HoShader Release 的独立 tarball 或锁定标签的 `?path=/LWGUI` Git 子包。
- 框架仅放在 `LWGUI/` 一份，保留上游 C#、资源、GUID、许可证及原始使用文档；排除上游独立仓 CI/IDE 文件，并在 UPSTREAM.json 登记原始文件哈希与包装差异。不向七个材质包复制源码，也不在各 UPM package.json 写 Git URL。
- 各包常驻 Editor assembly 持有稳定的材质校验 Utility；`Editor/LWGUI` 和 `Editor/Fallback` 使用相同 CustomEditor 全名、不同程序集名，由 `com.jasonma.lwgui` 的 Version Defines `[1.41.0,2.0.0)` 与正负 `HO_HAS_LWGUI` 约束互斥选择。
- 有包时真实继承 `LWGUI.LWGUI`。不能用普通 ShaderGUI 反射转调 OnGUI，因为上游 Drawers 从 `MaterialEditor.customShaderGUI` 读取 LWGUI metadata。
- 缺包或版本不支持时，只使用 Unity `DefaultShaderProperty` 平铺；绕过已安装但不兼容的第三方 Drawers。仅隐藏原生 HideInInspector 的派生／退役字段及 `_GUI_` 布局占位。

## 第一版行为

七族 Cloth、Hair、Skin/Eye、Environment/四种天空、Effect、Fur、Commercial Skin，以及 Effect BIRP 的对应界面，均采用 Main/Sub/Tex/SubEnum/SubToggle/Hidden/Tooltip 等原版属性声明。旧手写语言栏、折叠排版、颜色 Drawer 和复制实现移除。

需要 ST 的贴图采用上游 Sub 的原生纹理区域；NoScaleOffset 贴图可采用 Tex 与颜色或强度同行。配套值只加上游 Hidden，缺包时仍可编辑。上游 SubEnum 的显式值对最多七项，Effect 的 24 种混合与 Fur 的九种调试使用常驻 C# enum 构造。分组名不得互为前缀，避免上游 StartsWith 分组匹配将 PBR 等误归为条件组。

原关键词、Blend、Queue、RenderType、贴图派生标志、Ho／深度／描边 Pass 的同步保留。Environment 和 Effect 的模式默认更新只发生于显式模式切换；不会在被动重绘时重置手工渲染状态。迁移工具及 PMX 入口改为绑定常驻 Utility，装卸 GUI 不影响同步 API。

阴影作者数据与 GUI 框架分离：现有 RGBAHalf LUT 子资源继续作为普通纹理输入，不自动转成上游默认 PNG Ramp；Commercial Skin 的原生曲线资产编辑器仍保留，可从标准 LWGUI Button 或 Material context menu 打开。Fur 的 bounds 操作和 Effect Stencil 预设使用上游标准 Button。未增加自定义 Drawer，也未 fork 框架。

此框架接入没有执行暂停中的 Effect 阴影生产迁移。已有迁移预览在源码变化后必须重新生成审核，不能继续应用旧哈希快照。

## 验证

- Unity 6000.3.15f1 最小私有 host：初始无包、Client.Add 原版 1.41.0、Client.Remove 后再次回退均通过，确认缺包程序集引用不会阻断编译。
- 全包检查入口：`python docs/material-platform/check_material_contracts.py`，检查真实分组锚点、组名前缀、可选程序集约束、常驻 core 不依赖 LWGUI、原材质语义与 Ho Stencil 绑定。
- 真实 Inspector fixture：`Tests~/MaterialInspector/LwguiInspectorContracts.cs`，覆盖 13 个 Shader 入口的单选／多选 Layout、Repaint、字段可达、派生校验及 Undo。原版 LWGUI 模式已通过 13 个入口、10,589 项断言；卸载后原生平铺用同一完整 fixture 的 13 个入口、2,849 项断言复测通过，两个 Unity 进程均 exit 0。
- 原参数名称、类型和默认值保留；本次 Properties 重排和 GUI 切换不修改 Shader Pass/HLSL。此前待完成的 Effect LUT HLSL 改动仍属于暂停的阴影任务。

不以换框架推断 C# 编译、域重载或 Shader 编译性能提升；本轮没有做性能基准。

上游源码：[LWGUI 1.41.0](https://github.com/JasonMa0012/LWGUI/tree/1.41.0)。Unity 限制：[Git dependencies](https://docs.unity3d.com/6000.3/Documentation/Manual/upm-git.html)。条件程序集：[Version Defines 与 Define Constraints](https://docs.unity.cn/6000.3/Documentation/Manual/assembly-definition-includes.html)。

生产 BREAK_URP 已通过 Client.Add 安装固定的上游 Git tag，锁文件 SHA 与上述 commit 一致；新进程编译及 12 个现役 Shader 的 MaterialEditor.customShaderGUI 检查通过。1,421 个独立 .mat 的 SHA256 与安装前逐项相同；生产 git status 增量仅 Packages/manifest.json 与 Packages/packages-lock.json。临时 bootstrap / verify 脚本及 meta 已删除。

本次外部验证目录：`D:/Temp/ho-lwgui-adoption-20261126/`，含生产安装日志、production-verification.json、production-material-preservation.json 与 production-status-delta.json。13 入口 LWGUI 证据：`D:/Temp/ho-lwgui-contracts-installed-v2-20261126.json/.log`。早期无展开 MaterialEditor 的报告不作为最终真实绘制证明。上述原版测试是纳入 fork 前的基线；本仓 fork 的安装与发布验证记录另附。

最终缺包真实绘制证据：`D:/Temp/ho-lwgui-contracts-fallback-v7-20261126.json/.log`；私有预览 host 已恢复安装原版 LWGUI 1.41.0，所有验证 Editor 已退出。

## 本仓 fork

源码与安装入口：[LWGUI/FORK.md](../../LWGUI/FORK.md)。保持包 ID `com.jasonma.lwgui`、SemVer 1.41.0、程序集与 Unity GUID，替换原依赖来源；以后定制集中在本目录。HoShader 发布清单新增独立 LWGUI 包，日期发布号仍独立记录，不替代 SemVer。


Fork 最终验证：

- 本仓磁盘包：13 个 Shader 入口、10,589 项断言、Unity exit 0；`D:/Temp/ho-lwgui-fork-installed-20261126.json/.log`。包路径实测为 `D:/Unity_Fork/HoShader/LWGUI`。
- 发布流水线：11 项 release tests 通过，全库 14 个包实际打包成功。LWGUI tarball 包含 349 个文件和 38 张文档图片，LICENSE、来源记录与资源 metadata 完整。验证：`D:/Temp/ho-lwgui-fork-release-20261126-053600/lwgui-archive-validation.json`。
- tarball 实际安装：`PackageInfo.source=LocalTarball`，Cloth Inspector 真正展开绘制并构建 LWGUI metadata；`D:/Temp/ho-lwgui-fork-tarball-smoke-20261126.json/.log`。随后私有 host 恢复磁盘 fork。
- BREAK_URP：新进程编译及 12 个现役入口的 GUI 类型验证通过，实际 source 为 Local、resolvedPath 为本仓 LWGUI。1,421 个独立材质 SHA256 不变。证据目录：`D:/Temp/ho-lwgui-fork-20261126/`。
- 框架 C# 和原资源／GUID 保持上游基线；初始 vendor 的上游文件只修改 package.json、README.md 与 README_CN.md 的包装和维护信息。未来行为改动另行登记。
