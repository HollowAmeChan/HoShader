# 联合 UPM 与公共规范 v4

状态：阶段一实施合同；包级复核后记录差异。规范约束新实现及后续显式升级，不自动重写现有材质。

## 1. 包的职责

材质语义继续采用**契约级共享**，各包独立发布，不建立材质族之间的 UI 依赖。Inspector 统一使用可选的本仓 LWGUI 1.x；工程只安装一份框架，各包保留自己的轻量接入和稳定材质校验核心。

| 层 | 持有内容 | 不持有内容 |
| --- | --- | --- |
| 仓库级契约 | 术语、语义 ID、单位、相对分组顺序、交互规则、能力清单、检查工具 | 运行时代码依赖、万能 Shader、强制 GUI 基类 |
| 各材质包 / Editor | 自己的标题、折叠、贴图行、词条绑定、默认值和显式材质同步 | 以局部偏好改写同语义参数的含义或统一词条 |
| 各材质包 / Runtime | 专职表面模型、输入、光照组合及 Pass；按需调用现有 Ho 接口 | 从另一个材质包导入完整 Shader、全族统一大结构 |
| Ho 管线包 | Ho 生产者、既有材质接收协议、RendererFeature、Volume 与资源生命周期 | 服装模型选择和包内 Inspector |

相同模块按输入／输出和语义合同对齐，不以源码文件逐字相同为验收条件。接收端复制存在差异时，先判断是 bug 还是刻意的材质策略；必要修复单独验证。复用已有 Ho 公共头可以按需进行，不把所有独立材质包强制绑定到新的 SDK 包。

Shader 和 Editor 均不依赖其他材质族。既有标准 URP 独立运行边界保留；Ho 功能按声明的能力与现有接口接入。

## 2. Inspector

本轮按用户决定把 **LWGUI 1.41.0 纳入 HoShader/LWGUI 独立 UPM** 维护；暂时保持上游默认外观和交互，后续定制集中在该目录。折叠、工具栏、搜索、属性绘制和原生复制粘贴均由上游负责；之前自制的 HEX、同行 ST、齿轮双复制、固定标题和主题约束退役，待用户查看实际面板后再决定是否定制。

分组与绑定写在 ShaderLab Properties 的 Main/Sub/Tex/SubEnum/SubToggle/Tooltip 等上游声明中。需要 ST 的贴图使用原生 Sub 纹理控件，NoScaleOffset 的贴图可用 Tex 与配套颜色或强度同行。配套字段采用 LWGUI Hidden 标记，不能用 HideInInspector 使缺包时的作者输入消失。派生状态、退役源字段继续使用 HideInInspector。

LWGUI 为工程级可选 UPM 依赖，本机使用 HoShader/LWGUI，发布使用同一仓的独立 tarball 或锁定标签的 Git 子包。保留 com.jasonma.lwgui 身份和 1.41.0 SemVer；不向七个材质包各复制框架，也不向 package.json 写 Git URL。各包 Editor 常驻材质校验核心；两个子程序集通过 Version Defines 与相反的 Define Constraints 在 LWGUI 接入和原生平铺之间选择，ShaderLab CustomEditor 名保持稳定。缺包或不支持的版本只显示 Unity 原生属性列表，保留关键词、队列、Blend、Ho Pass 等必要校验。

UI 状态与材质行为分离：Main 和 SubToggle 使用明确的现有 keyword 或 `_`，纯 UI 标题不新增 Shader 变体。双模式都支持多选、Undo 和混合值，稳定后的被动重绘不能写材质。模式切换带来的 Blend／Queue 默认更新保留显式编辑边界，不在每次重绘时覆盖手工渲染状态。统一 GUI 框架不构成编译提速的实测结论。

统一相对顺序：

1. 表面模式、主色与透明覆盖。
2. PBR／该族表面输入：法线、有效纹理和标量。
3. AO 输入与局部遮挡。
4. 照明设置。
5. 环境照明，紧接照明设置。
6. 阴影响应／Ramp。
7. 该族高光；Cloth 中为基础 GGX 与丝向高光。
8. 可选涂层、MatCap、背光、边缘光、发光，按支持情况显示。
9. Tension。
10. 描边。
11. Ho 集成中的材质语义／接收控制。
12. 高级渲染。

上述是相对顺序，不要求每个包都拥有所有组。天空包维持「外观 → 高级渲染」。Effect 的图层编辑、Skin 的脸部 SDF、Hair 的发片内线等保留专用结构，不强套 PBR 表格。

所有材质模块与天空模块的折叠栏默认关闭（Main 的 defaultFoldingState 为 off）；这与组分运行时开关、强度及材质属性默认值无关。用户展开后的显示模式继续按 LWGUI 原生行为处理，仅影响编辑器状态。多选保留 mixed value，不以第一个材质覆盖其余目标。

组开关沿用上游 Main 行为，运行时开关与权重含义保持原材质定义。材质校验核心不依赖 LWGUI 是否安装。

## 3. 参数语义

同语义项必须登记语义 ID、中英名称、单位、范围、默认值、贴图通道／颜色空间、生效条件、消费者以及旧字段映射。名称相同但公式不同，使用不同语义 ID。

| 概念 | 固定语义 |
| --- | --- |
| 金属度 | 表层的金属／非金属混合，0 非金属、1 金属；不是亮度控制 |
| 非金属 F0 | 线性绝对正入射反射率，常用默认 0.04；普通标量权重图只读取 R，不冒充 RGB F0 |
| 光滑度 | 0 粗糙、1 光滑；感知粗糙度为 `1-smoothness`，不能与微表面 alpha 混名 |
| 布料 PBR 打包图 | RGBA = 金属度 / 非金属 F0 权重 / AO / 光滑度，线性数据 |
| Hair 打包图 | RG = 发丝方向，B = 高光偏移，A = 次瓣遮罩；不等同于布料 PBR |
| AO | 1 无遮挡、0 完全遮挡；输入、阴影影响、最终暗化分别说明 |
| 直接高光强度 | 只缩放直接高光；不改变 PBR 底材，也不门控 IBL/PLR |
| 环境漫反射／环境反射 | 不合并为一个含义模糊的环境强度；按真实消费者命名 |
| 描边宽度 | 必须标明 px、世界单位或旧物体单位（原值 × 0.01）；旧值不能直接跨单位复制 |
| Tension | 材质消费 GeometryData 的拉伸／压缩，保留顶点索引和 Renderer 槽位协议 |

公共 ABI 暂时保留现有 `_HoTesion*` 拼写、`_HO_GD_TENSION`、Renderer User Value 高位槽位和低位身份。显示文案统一为 Tension／张力，不在 UI 规范阶段重命名序列化协议。

Cloth 新输入必须解决「贴图乘默认 0」的问题：无图的材质值与有图的贴图倍率分开存储，分别采用非金属默认 0、倍率默认 1；界面按有无有效输入显示相应控制，不堆两套同时可编辑参数。F0 图明确为权重图，保留绝对 F0 默认 0.04。实际贴图绑定状态使用可验证的派生状态，不能把 Unity 内置默认白图当成作者分配的贴图。

升级旧包时先保持旧结果：旧的「滑条 × 贴图」数值转成新的贴图倍率；不得为了让旧贴图生效而把旧 0 静默改成 1。新建材质和旧材质迁移遵循各自的版本规则。

按真实消费者增加的 Stencil 使用同一字段语义，不共享实现：`_StencilRef/ReadMask/WriteMask/Comp/Pass/Fail/ZFail` 默认分别为 0/255/255/Always/Keep/Keep/Keep。它只作用于相机表面、深度及对应 Ho 几何／语义 Pass，不影响 ShadowCaster／Meta。Cloth/Hair 有实际独立描边状态消费者，使用 `_OutlineStencil*`；Skin/Eye 本阶段描边保持默认不继承表面状态。检查工具核对默认值和实际 Pass 绑定，GPU 测试验证状态写入与合成；以后需要改变这个矩阵时应更新契约与迁移记录。

## 4. Ho Pass 合同

逐包登记 Name、LightMode、输出布局、关键字、可用性和透明覆盖。公共名称固定，但有同名 Pass 不等于行为等价。

- `HoGeometryBuffer`、`HoObjectBuffer`、`HoSurfaceBuffer`。
- `HoSurfaceSemantic` 与 `HoSurfaceCorrelatedV1`，按实际消费者启用。
- `HoGeometryBufferOutlineNormalDepth`，独立描边壳面附件。
- `HoCharacterCapture`，仅实际需要的材质族。
- `HoOIT`，采用现行协议，不新增 `LILTOON_OIT` 兼容实现。

Object 的整数身份／零哨兵、Surface 的七目标布局、相关 MSAA 分支均不得随材质族私改。Tension 修改后的法线／底色要进入所有相关消费者。透明前层几何覆盖、材质 alpha 和光学不透明度分别记录，不能一并缩放所有 AOV。

OIT 只在材质选择、相机能力、队列与图层均满足时接管；否则正常 Alpha Blend。SurfaceBuffer 里的 PLR 数据仅发布，Forward 的反射消费不得再在公共模块重复叠加。

## 5. 防止再次漂移

- `contract.json` 保存版本化机器可读基线；检查各包的分组顺序、共同术语、单位及交互行为，包内实现各自维护。
- 同语义模块对齐输入／输出与行为；允许各包保留独立实现。专用模型维持包内职责，不强行抽取统一分支。
- 变更公共字段／输出协议时同步增加版本和迁移说明；消费者清单必须指出哪些包真实使用。
- 只验证受变更影响的合同：公共 GUI 的有包／缺包／卸载回退／多选／Undo／被动重绘，PBR 的输入单位，Ho 的数据与覆盖。额外性能结论要求真实测量。
- 构建检查禁止专职材质包包含 `Packages/jp.lilxyzw.liltoon/` 或引用 `lilToon.Editor`。
- 契约变更先在 Cloth 实际落地，再按各包能力对齐；不先铺无消费者参数或框架。

可执行入口为 `python docs/material-platform/check_material_contracts.py`，每包在 `Documentation~/MaterialContract.json` 登记契约版本、真实 UI 源文件及顺序、字段绑定、单位与能力例外。检查包身份、发布清单、声明与源码绑定、共同顺序和跨包依赖；有固定分组数组或源码锚点时，额外比较实际顺序。它不替代 Inspector 事件、Undo 和 GPU 验证，也不会使材质包依赖检查工具或其它包的 UI 代码。
