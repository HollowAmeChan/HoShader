---
name: ho-urp-extension
description: 配置、排查或修改 HoShader 的 HoUrpExtension 渲染包。用于定位 HoURP 中 Renderer 与 Volume、材质表面与区域、角色合成和阴影、体积光固定遮挡、平面反射、光追按需计算、RTGI 跨进程回归、分层后处理和相机输出。评审 Feature 职责、控制粒度、跨效果依赖及旧场景兼容性。
---

# HoUrpExtension 渲染扩展

先判断需求落在场景配置、材质生产者、扩展计算还是输出调用方。按[扩展手册](../../../HoUrpExtension/Documentation~/index.md)选择实际依赖。把相机、Renderer、质量档、Volume Profile 和目标平台作为一个复现条件。目标栈为 Windows、Unity 6000.3、HoURP 17.3、D3D12 与 Render Graph，光追路径另查设备能力。以下实现路径相对 `HoUrpExtension` 包。

## 从最早出错的阶段查

| 症状 | 入口与检查 |
| --- | --- |
| Renderer 已挂载，效果仍关闭 | 用[界面名与脚本类型](../../../HoUrpExtension/Documentation~/FrameData.md#界面名与脚本类型)查 `Runtime/Core/Frame/HoVolumeNames.cs`。核对相机实际 Renderer、Volume Mask、局部体积权重和优先级。写 Profile 时勾选覆盖，读混合栈用 `HoVolumeActivation` 检查组件 `active` 和开关值。默认 Profile 解析后可能丢失 `overrideState` |
| 材质正确但选区或散射缺失 | Ho Region Mask 对应 `HoObjectBufferRendererFeature` 与 `HoObjectBufferVolume`。从 `Runtime/Surfaces` 下 GeometryBuffer、Identity、Regions 到 Queries 依次核对深度与法线、表面槽位、共享选区、材质语义、反选范围。运行时改材质后检查 `HoGeometryMaterialPasses.Synchronize` 及实际写入的 Pass |
| 角色串色、阴影缺失 | 按[角色受光](../../../HoUrpExtension/Documentation~/FrameData.md#角色受光)查同物体上的区域登记、本地选区和角色特化开关。前发跟随角色主光，实投阴影查 `Runtime/Lighting/Shadows`，材质分色带还有各自的 Cast 权重 |
| 镜头间调灯 | [按角色调灯](../../../HoUrpExtension/Documentation~/PostTimeline.md#按角色调灯)用 `HoCharacterLightingPlayback.Describe(actor)` 导出本角色灯光 ID，分相机绑定。角度已由 Transform 控制时只调光量、色彩和法线影响。用 `HoCharacterLighting` 测试过滤器验证 |
| 叠加场景后灯束消失，背景灯烘焙被排除 | [区域登记表](../../../HoUrpExtension/Runtime/World/Atmosphere/Regions/HoAtmosphereRegionRegistry.cs)全局只接受一个启用区域。[筛选逻辑](../../../HoUrpExtension/Editor/World/Spatial/HoVisibilityPlan.cs)查同场景根节点、父级组件、Cookie、格数与四盏灯限制。[HoLive](../../../HoLive/Documentation~/Rendering.md#单灯输出)灯具按层级排除。按[固定背景灯设置](../../../HoUrpExtension/Documentation~/Renderer.md#给固定背景灯烘焙空气遮挡)区分编辑器烘焙和 Volume 使用许可 |
| 平面反射、镜中阴影档位、同屏第四块镜面消失 | 对照[探针捕获设置](../../../HoUrpExtension/Documentation~/Renderer.md#平面反射的镜中阴影)与[接收材质](../../../Environment_URP/Documentation~/index.md#平面探针与镜面地台)。[调度器](../../../HoUrpExtension/Runtime/World/PlanarReflection/HoPlanarReflectionProbeScheduler.cs)跳过 Overlay，每相机选前三个探针，同一材质槽只绑定一次。`HoPlanarReflectionCapture` 将 `SingleCameraShadowMode` 传给 HoURP 的单相机请求 |
| RTDI 或 RTGI 无结果 | `Runtime/RayTracing` 追踪 Scene、Direct、Indirect 与历史，再查 `HoLightingProducts` 及 `Runtime/Post/Lighting`。直接光要同时发布漫反射和高光，间接光提供漫反射。[按需计算](../../../HoUrpExtension/Documentation~/Renderer.md#按相机和混合层决定是否计算)默认关闭。启用后查当前 Base 机位的 [HoLightingMix.Requested](../../../HoUrpExtension/Runtime/Post/Lighting/HoLightingMix.cs) 和 RT 调试可见性。只预览遮罩不会触发计算 |
| 进入播放时报告光追缓冲未释放 | 从首条分配栈确认归属，按 Renderer 销毁、GPU 完成、脚本重载顺序复查[延迟释放](../../../HoUrpExtension/Documentation~/Renderer.md#编辑器重新加载脚本时的光追资源)。分别记录进入播放、返回编辑模式和退出编辑器。 |
| 重启后 RTGI 亮度或纹理漂移 | 固定机位、时间、采样帧和切镜历史，分开比对原始 GI、降噪和最终画面。先筛有效主表面，再按次级位置与几何法线对齐，比较底色和粗糙度。检查重复网格与[只遮挡材质](../../../HoUrpExtension/Documentation~/Renderer.md#rtgi-次级命中与只遮挡材质)。用[跨进程回归与读回脚本](references/rtgi-regression.md)检查同一加速结构中的混合材质 |
| 重复图层、预设、图像效果接管 | 对照[效果目录](../../../HoUrpExtension/Documentation~/Effects.md)、`Runtime/Post` 和 `Editor/Post`。`HoPostVolume.layers` 整表覆盖。`Enable` 与 `ReplaceBuiltinPostProcessing` 独立。光照混合在透明物前，普通滤镜在后期阶段 |
| 切镜拖影、屏幕黑帧、重复复制 | 按[相机输出](../../../HoUrpExtension/Documentation~/Output.md)对照 `Runtime/CameraOutput`。检查 Base 相机、最终解析、`BeforePost` 与 `Program`、共享订阅的 `Count` 和 `Unavailable`。区分历史重置、清空共享输出、回读和编码 |

## 改动约束

- **按相机登记。** 参考 `HoAttributeCompositeConsumerRegistry` 的渲染开始和结束回调、阴影与光追 Feature 的 `OnCameraPreCull`。对象身份在剔除前登记。消费方声明所需输入，冻结当前相机的请求与设置，嵌套渲染后恢复外层状态。局部选区缺失时验证反选不会泄漏到整屏。
- **声明资源。** 新通道使用 `RecordRenderGraph`，声明全部读写。`TextureHandle` 的有效范围仅限当前图。跨帧历史由各效果持有，在当前图重新导入。覆盖切镜、失效、重分配、停用、销毁与在途 GPU 资源释放。共享逻辑放入 Core 或对应的查询接口，检查模块循环依赖。参见[架构与实现](../../../docs/HoUrpExtension/README.md)。
- **新增图层。** 保持 `HoPostEffect` 既有编号。核对 `HoPostCatalog` 的浏览器入口、时机、遮罩和 Shader，并同时维护 `HoPostDefaults`、检查器和资源。创建用 `HoPostLayer.Create`，复制用 `Duplicate`，排序保留原 ID。历史按相机与图层 ID 隔离。对照调整前后的预设、撤销、重载与构建裁剪。

## 评审跨效果改动

按[舞台能力的兼容性评审](../../../docs/HoUrpExtension/README.md#舞台能力的兼容性评审)分开列出包版本差异、当前工作区和消费工程的改动。先找使用同一份本地包和 Renderer Data 的项目。检查“只打开旧场景、旧脚本重建、新建”三种情况。

- 沿相机画出 Feature、回调、实际入队的 Pass、帧资源与历史的读写关系。复用 Feature 也可能改变成本或顺序。给可选项做关闭与恢复实验，确认正常出图、另一个相机的结果和旧历史。查是否改写了共享资产、全局状态或别的开关。
- 先暴露创作者能直接判断的参数。质量、导入系数、存储格式和诊断分开。保留失活模式下的值与曲线，核实切回后可用。检查器首次启用可能补齐多个值，脚本只写一个标志要单测。
- 涉及后期先读[实际输入与顺序](../../../HoUrpExtension/Documentation~/Post.md#列表顺序与实际输入)。测同类双层、恒等插层、强度为零、禁用、遮罩预览和 MSAA。用同一帧的线性输入分清光源、滤镜与最终编码，固定动画时钟、分辨率和切镜后的历史帧数。
- RT 阴影核对独立和托管的选灯范围、可用名额和真实接收。区分表面 Cookie、SD 出光口与空气遮挡各自的适用条件。分别关掉屏幕反射、平面捕获与环境反射，检查缺图回退、Alpha 和机位切换。
- 复用[逐相机光束与表面](../../../HoUrpExtension/Documentation~/LightOptics.md#逐相机提交光束图集与粒子)时，分开测试灯表、镜头图集、透明粒子、原生体积光、TAA 与节目输出。切到另一台相机核对被替代灯的启用状态。指定发光来源后插入第二个 Glow，再测重名和移到下游。
- 雾先测球内、球外、深度遮挡、天空和正交镜头，按[雾量单位](../../../HoUrpExtension/Documentation~/Post.md#局部球雾和远景雾)分别归零。反射按真实帧记录探针纹理、实际追踪和历史，另测同帧刷新预算。CPU 提交与同步读回耗时不能直接当 GPU Pass 耗时。
- 测成本时固定相机、画幅和可见对象，在同一次播放内交替两种设置。跳过切换后的预热帧，记录各段 GPU 标记、样本数和分位数，避免把嵌套标记重复相加。
- 对有时域累积的光追效果，先测同一版本的重播和重启差异，再比较版本。保留完整设置，只在验证副本里逐项停用光追间接光、直射光和降噪，核对送入渲染的灯、几何与实际时间戳。

## 后处理时间表

先读[脚本时间表](../../../HoUrpExtension/Documentation~/PostTimeline.md)、[滤镜参数速查](../../../HoUrpExtension/Documentation~/PostFilterFields.md)与[计划和验收范围](../../../docs/HoUrpExtension/PostPlan.md)。通过 `HoPostTimeline.Describe` 导出实际 Profile 的图层 ID、用途备注、字段和值域。跨舞台时按本地填写的备注选择图层，不按名称或顺序猜测。用备注、可选轨或相对运算时使用第 2 版表，按 Schema 和各舞台清单校验后再绑定。保留 Volume 开关、图层顺序与 RT 的生产条件。新增参数时运行 `HoPostFilterChannelTests`，再用 `HoPostPipelineTests` 对照手调、取样、退出和回跳的画面。切镜与降帧预热分开验证。

## 按改动验证

改动光追材质、复用或资源释放时，按[回归步骤](references/rtgi-regression.md)分开验证同版本稳定性、版本间差异和进程退出。确认实际产生了有效命中，再解释零差异。

在 HoShader 仓库根目录做静态检查。`--worktree` 包含当前未跟踪但未被忽略的文件。公共编码以仓库 `ShaderLibrary~` 为源，检查同步时保留 `--check`。

```powershell
python Tools~/HoUrpExtension/check_package.py --worktree
python Tools~/ShaderLibrary/sync.py --check
python Tools~/ShaderLibrary/check_ho_pass_encoding.py
```

按范围选 `Tests/Editor` 的 `HoSurfaceRequestTests`、`HoShadowSwitchTests`、`RTLightingContractTests`、`HoVolumeLightShadowTests`、`HoPostEditingTests` 或 `HoPostPipelineTests`。先比较关闭、启用、缺输入与关闭还原，再查多机位、重复采样、切镜和分辨率变化。

- 光照按需计算用 [HoRayTracingTests](../../../HoUrpExtension/Tests/Editor/RayTracing/HoRayTracingTests.cs) 的 `OnlyWhenUsedFollowsEachLayerAndReleasesOldViews` 和 `RequestedLayerChecksSceneViewAndMaskPreview`。
- 静态遮挡用 [HoSpatialTests](../../../HoUrpExtension/Tests/Editor/World/HoSpatialTests.cs) 查两处开关、裁剪网格和过期判定。镜中阴影用 [PlanarReflectionTests](../../../HoUrpExtension/Tests/Editor/World/Planar/PlanarReflectionTests.cs) 的 `ShadowLimitsBelongToIndividualProbesAndDefaultToAll`。

需实测时按[隔离验证](../../../docs/HoUrpExtension/Validation.md)分别验证源码与安装包，使用独立输出目录。对照同机位、相同预热和采样的截图，Windows Player 另查 Shader 可用性。回报实际执行的测试、截图差异和仍缺的环境条件。静态检查无法断言 GPU 画面或性能。

## 验收后清理

- 需要临时产物时，新建本任务独占的目录，登记路径和借用方，交付另存。只读排查不删文件。
- 保留基线、相机与 Volume 配置、关键帧、性能记录和复现所需的抓帧。跨启动或时序回归要等所有轮次完成。
- 只按登记清单逐项核对真实绝对路径、目录内容、跨对话交接、任务队列、进程和锁。路径越界、涉及符号链接或目录联接、混有外来文件或未交付改动、仍在用或归属不清时跳过。进程退出不代表借用结束。不要停其他任务或清扫共享目录。
- 验收通过、确认交付不依赖临时目录且所有借用方已释放后，直接删除本轮独占且不再需要的临时工程及缓存、逐帧图和验证视频。保留正式工程、源文件、恢复备份和用户指定内容。待复核或验收未过时保留现场。清后复查交付引用，简述结果及跳过原因。
