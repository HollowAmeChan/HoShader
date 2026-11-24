# HoZmdTextureResearch 研究入口

本研究把服装的纹理信号、材质参数和光照响应分别拆解，帮助把织物/丝光的制作方法迁移到自有模型与渲染体系。安装入口见包根 [README](../README.md)。

## 当前阶段

2026-11-24：用户已授权持续目标，骨架提交为 e1e928e。独立 Shader、程序化 swatch、场景 Builder、GPU 检查入口和原图裁片管线已写入。首批四块加女管理员补样两块，共六块私有裁片的绑定与像素链校验通过；静态 Sample 已完成原生 Package Manager 导入，独立宿主 21 项 GPU 检查通过。

同日干净纹样更新：原创平纹移除随机噪波，网格与蜂窝另出规则重建母版；新素材通过 23 项 GPU 检查。当前素材入口见 [08](08-CleanPatternMasters.md)，原 21 项报告保留为更新前记录。

## 文档导航

- [研究计划与阶段门](01-ResearchPlan.md)：各阶段已有结果、尚待验证内容与包结构。
- [布料材质叠层与通道语义](02-MaterialStack.md)：原角色机制与独立研究 Shader 的区别。
- [样本选择与贴图提取协议](03-SampleExtractionProtocol.md)：从来源、UV、payload 到同坐标裁片的操作流程。
- [当前证据台账](04-EvidenceLedger.md)：已证实结论、具体来源和保留边界。
- [首批服装裁片发现](05-ReferenceFindings.md)：四块真实裁片的颜色/法线/光滑度/涂层分工与统计。
- [Fabric Lab 使用、素材与验证](06-FabricLabGuideAndValidation.md)：实际安装、三套私有绘制图、原创素材配方和 21 项 GPU 结果。

- [女管理员细织纹法线补样](07-EndministratorWovenNormal.md)：场景 override 绑定证据、两块常规衣料与法线绘制参考。
- [干净纹样母版](08-CleanPatternMasters.md)：去掉随机颗粒、压缩残差和拼接明暗后，用于绘制的周期纹样与输出格式。
- [新表面来源普查](09-SurfaceSourceSurvey.md)：弯曲光滑度条带、细胞状分区、斜交纹与平滑对照。
- [法线驱动织纹](10-NormalDrivenWeave.md)：女管理员微法线的频率、坡度可积性与干净人字/斜纹母版。
- [Surface Palette](11-SurfacePaletteAndControls.md)：四类原创结构、纤维轴图、涂层微法线控制和独立预览。
- [实际贴图数值](12-PracticalMaterialValues.md)：指定区域的原始金属度、反射率、shadow/AO、光滑度与参数记录。
- [原始数值语义](13-SourceValueSemantics.md)：原程序的通道消费者及材质分支，不做目标 Shader 适配。

## 两个宿主的职责

独立预览与 GPU 复验使用 HoShader/Tests~/HoZmdTextureResearch/UnityProject。该最小工程不含游戏模型、游戏纹理、ZMD_URP 或 ZMD_viewer；它检验研究包能否在 URP 中独立工作。

已有 HoShader/Tests~/ZMD_viewer/UnityProject 只用于读取原角色材质、Prefab、mesh UV 和纹理对象元数据。它不是独立研究 Shader 的运行时依赖，也不会被克隆为第二份角色工程。

## 包内外边界

- Runtime/Shaders：独立研究 Shader。
- Editor：场景 Builder、GPU 检查与显式调用的只读来源导出器。
- Tools~：程序化生成、静态 Sample 导出、私有参考裁切和分析脚本。
- Samples~/FabricLab：只放自制/程序化素材、测试网格、材质和静态场景。
- Tests~/HoZmdTextureResearch/ReferenceCrops 与 LocalReports：包外私有裁片、分析和验证输出。

Unity 会扫描本地包中的普通目录；仅写 .gitignore 不足以阻止原游戏裁片进入包的资产视图。因此脚本拒绝向包内 derived_assets 或 local_reports 输出私有研究资源，私有数据统一保存在上述仓库外层 Tests~ 目录。

## 证据标记

- 已证实：固定来源的资源绑定、像素或现有 Shader 消费者支持该结论。
- 已实现待复验：代码/资产已写入，但最终安装、编译、渲染或保存重开证据仍需对应运行报告。
- 工作假设：需要受控材质 A/B 才能确认的解释。
- 未覆盖：当前样本/天气/视角没有证明实际执行的能力。

原游戏资源与派生参考裁片不属于包的再分发资产，来源边界见 [ZMD Viewer License](../../ZMD_viewer/LICENSE.md) 和 [原纹理工作流](../../ZMD_URP/Documentation~/TextureWorkflow.md)。
