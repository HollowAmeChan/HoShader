# LWGUI 安装与回退

使用本仓 `LWGUI/` 独立 UPM，包 ID 保持 `com.jasonma.lwgui`，框架只在工程中安装一份。来源、许可证、fork 变更与上游基准见 [FORK.md](../../LWGUI/FORK.md) 和 [UPSTREAM.json](../../LWGUI/UPSTREAM.json)。

本机可以从 `LWGUI/package.json` 安装本地包；发布使用该模块的 tarball，或锁定 HoShader Git 标签的子包。日期发布号与 package SemVer 分开记录。不要同时安装相同 ID 的上游包和本仓 fork。

各材质包的常驻 Editor Utility 与 Inspector 无关。LWGUI/Fallback 子程序集通过版本定义和相反约束互斥选择；缺少兼容框架时只使用 Unity 原生属性列表。包的可选 GUI 约束必须与共同契约同步，不能出现 UI 编译到一半才缺少 drawer 的状态。

本仓扩展包括：半精度 ShadowRamp 资产、外部曲线提供器、受限目录的 Ramp 选择器、按材质逐通道写入的 packed Vector 滑条、默认中文的中英切换。原有插件样例与资源保留其上游语义。

长期回归覆盖真实 Inspector Layout/Repaint、多选、Undo、被动数据稳定、缺包/恢复与持久 LUT 身份。一次性安装 bootstrap、转换计划和生产恢复命令不保留为插件入口。

中英切换使用现有 `HoShader.GUI.Language.English` 偏好。框架控件文字与八个材质包的独立 JSON 文字表覆盖折叠标题、参数、Tooltip、下拉项、分通道标签、菜单及 Ramp/曲线编辑。仓库-Shader 标题与 Stencil/Cull/ZTest/Blend 等渲染术语保留英文。语言切换不改 ShaderLab 源定义，也不改材质和曲线资产。缺少框架时继续使用约定的 Unity 原生平铺回退。
