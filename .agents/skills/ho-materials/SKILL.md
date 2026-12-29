---
name: ho-materials
description: 处理 HoShader 的 Cloth、Hair、Skin、Eye、Fuzz、Layered Toon、Environment、舞台显示及 LWGUI 材质任务。用于按材质槽选型、排查导入与贴图通道、描边和透明错位、共面闪烁与重叠网格、三阶阴影、GeometryData、平面反射、批量赋值、Inspector 同步与着色验证。
---

# HoShader 材质任务

从[材质选型与渲染接入](../../../Documentation~/materials.md)确认实际 Shader 名称与包。按任务选读一页，随后核对同包的 `Documentation~/MaterialContract.json`、`Runtime/Shaders` 下对应的 ShaderLab、HLSL 和 `Editor/*MaterialUtility.cs`。遇到文档和执行路径不一致，先查当前项目实际解析到的包版本。

## 定位输入与输出

| 现象 | 先查 | 交叉检查 |
| --- | --- | --- |
| 布料变金属、反光或褶皱丢失 | [Cloth](../../../Cloth_URP/Documentation~/MaterialContract.md) | 分图或 Packed、绑定标志、独立倍率、切线、`_HoTesionEnabled` 与张力数据 |
| 发流翻向、刘海边线压眼、半透明交叠 | [Hair](../../../Hair_URP/Documentation~/index.md) | UV 轴、主次瓣遮罩、Card Line 与倒壳、透明前层及 OIT 队列 |
| 脸部明暗、眉眼覆盖与散射异常 | [Skin / Eye](../../../Skin_URP/Documentation~/TextureAuthoring.md) | SkinFaceFrame、原始 UV0、Native / ThreeBand、眼部捕获标签、光滑度 ST 和 Profile |
| 绒毛缺失、剔除或拖影 | [Fuzz](../../../Fur_URP/Documentation~/Fuzz_URP.md) | 几何阶段支持、层数、方向、世界米、localBounds、旧位置流 |
| 图层不动、遮罩与投影错位 | [Layered Toon](../../../Effect_URP/Documentation~/LayeredToon.md) | 第 2–5 层关键字、Mapping、Alpha Mode、Stencil、队列和 Depth Priming |
| 大屏黑场、灯格或时钟不同步 | [Stage Screen](../../../Effect_URP/Documentation~/StageScreen.md)与[舞台灯带](../../../Effect_URP/Documentation~/StageLighting.md) | 材质槽、层、画源拥有者、相机提交时序、UV1、位图与属性块 |
| 地台无反射、彩灯无贡献 | [Environment](../../../Environment_URP/Documentation~/index.md) | 探针绑定、真实队列、透明标签、金属度倍率和直接高光 |
| 面板缺项、跨材质复制或 Ramp 改写 | [LWGUI](../../../LWGUI/Documentation~/index.md) | 包来源、版本条件、Fallback、字段类型、ST、曲线拥有者、采样与 Undo |

记录项目解析的管线与包版本、当前相机 Renderer、材质槽和子网格、模型属性、材质值与 MaterialPropertyBlock 覆盖。无工程时从请求和可读源码确认条件，明确尚未观察到的运行状态。

## 追踪和改动

1. 从输入资产追到实际消费该字段的 Pass。对照 UV 编号与 ST、纹理导入色彩空间、Alpha、顶点色及切线手性。PMX 区分槽位覆盖、自动分流和外部材质复用。FBX 重烘描边会覆盖原颜色，保留用户已有数据来源。
2. 对照 Inspector 与运行时。查 `Properties`、条件 Drawer、同步方法、关键字和 Pass 启用状态，再读最终颜色、覆盖、深度、运动与 Ho 输出。脚本批量赋值后用对应材质族同步，检查哪些方法会重置队列、深度或混合。编辑器改动保留 Undo、材质原引用与多选差异。
3. 发现材质正常但附件缺失时，查 [HoUrpExtension](../../../HoUrpExtension/Documentation~/index.md) 的相机、Feature、Renderer 身份和缓冲发布。舞台节目源和器材控制查 [HoLive](../../../HoLive/Documentation~/index.md)。区分材质是否提供 Pass、相机是否调度、是否写出有效像素。
4. 改动公共数学或编码时从 `ShaderLibrary~/` 和 [同步清单](../../../Tools~/ShaderLibrary/manifest.json) 核对源和消费包。只在任务确需更新镜像时使用同步工具，检查受影响文件。改材质接口时同步属性默认值、Inspector / 原生回退、编辑器校验、HLSL、契约清单和用户手册。保留现有 GUID 和已保存材质语义。

## 舞台材质跨工程复用

- 为每个子网格和槽位记录来源标识、纹理通道、色彩空间、ST、UV、导入格式与属性块。对照 [Environment 输入](../../../Environment_URP/Documentation~/index.md#贴图通道)，外来打包图的 G 可能是发光遮罩，Ho 合并图的 G 是介质 F0。语义不一致时分离通道，保留原文件和映射依据。
- 用编号和 API 同时记录 UV。`Mesh.uv2` 对应 `TEXCOORD1`，零起算的 UV2 对应 `GetUVs(2)`。核对灯珠、烘焙 UV、真实光照图索引、探针与 ShadowMask。保留缺流和特殊索引的语义，避免批量补零或覆盖灯珠次序。
- 分开核对投射、接收、投射物层和排除表。机身、发光镜片、玻璃、贴花与地台各自验证。切掉镜面捕获、灯光与后期分别看一次，确认亮度问题发生在材质或后续阶段。复用同一材质的两个实例要检查属性块是否相互覆盖。见[第一轮校光](../../../HoLive/Documentation~/Rendering.md#新舞台的第一轮校光)。

## 重开后局部颜色或反射变化

1. 固定相机与 TAA 相位，先查[主表面和次级命中](../ho-urp-extension/references/rtgi-regression.md)。主表面仅底色跳变时，在副本里轮流隐藏两层再同时隐藏，观察同一像素的深度、法线和镜面参数。单独隐藏能切换颜色、同时隐藏才露出后景，优先查共面绘制顺序。
2. 确认原模型的覆盖关系和材质共享范围。[Environment 同步逻辑](../../../Environment_URP/Editor/EnvironmentMaterialUtility.cs)在 `_QueueControl` 关闭时从表面类型和 `_QueueOffset` 推导队列。自动模式保留模式、改局部偏移，手动模式才改 `renderQueue`。用 `SyncMaterial` 后的有效队列、保存重开和正反加载顺序验收。不要给整个材质族统一加偏移。
3. 次级光线反复命中相同几何却读到不同材质时，先排查合并版和分件是否同时加入加速结构。按世界空间三角形、法线、UV 与子网格核对，再查材质差异、反射探针和预制件绑定。确认重复后优先停用冗余实例，保留可还原的引用。光栅绘制队列不能决定重合光追实例的命中次序。

## 验证

按改动范围在仓库根目录选用只读检查。共享库的一致性、Ho 通道编码和单测分别使用以下命令。

```sh
python Tools~/ShaderLibrary/sync.py --check
python Tools~/ShaderLibrary/check_ho_pass_encoding.py
python -m unittest discover -s Tools~/ShaderLibrary/tests -p "test_*.py"
```

[跨包夹具](../../../Tests~/MaterialInspector/README.md)和[面板夹具](../../../LWGUI/Tests~/README.md)给出所需资源、报告变量和运行约束。需要图形验证时使用满足夹具保护条件的隔离工程，保留图形设备。按场景选入口，避免把全部夹具混入生产项目。

- 面板改动对照 `LwguiInspectorContracts.Run` 的 LWGUI 与 Fallback。检查空操作无脏写、多选、Undo / Redo、保存后重载和实际派生状态。复制用 `ClipboardStateChecks.Run`，曲线副本用 `ShadowRampEditabilityChecks.Run`。
- 轮廓使用 `OutlineRuntimeChecks.Run`，对比材质与属性块的开关、零宽、可见壳和 Ho 附件。运动使用 [`SpecializedMotionChecks.Run`](../../../Skin_URP/Tests~/SpecializedMotionChecks.cs) 并核对其支持的材质集。
- 光照选 `HairLightingIntegrationChecks.Run`、`ThreeBandAdapterChecks.Run` 或 `CastScopeChecks.Run`，用已知正向贡献和关闭状态做对照。涉及关键字组合再查 `MaterialVariantChecks.Run`。

交付时指出对应的输入、材质字段、实际生效的渲染通道和可复核结果。区分静态检查、编译、真实像素与未实测平台。

## 验收后清理

- 需要临时产物时，新建本任务独占的目录，登记路径和借用方，交付另存。只读排查不删文件。
- 保留源材质、贴图、槽位清单、可回退版本及同镜对照。线性帧和对象编号若靠归档复查，先从归档试读并核对哈希，再清散件。
- 只按登记清单逐项核对真实绝对路径、目录内容、跨对话交接、任务队列、进程和锁。路径越界、涉及符号链接或目录联接、混有外来文件或未交付改动、仍在用或归属不清时跳过。进程退出不代表借用结束。不要停其他任务或清扫共享目录。
- 验收通过、确认交付不依赖临时目录且所有借用方已释放后，直接删除本轮独占且不再需要的临时工程及缓存、逐帧图和验证视频。保留正式工程、源文件、恢复备份和用户指定内容。待复核或验收未过时保留现场。清后复查交付引用，简述结果及跳过原因。
