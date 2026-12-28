# HoUrpExtension 开发说明

[后处理计划与进度](PostPlan.md) · [扩展手册](../../HoUrpExtension/Documentation~/index.md) · [帧数据与类型表](../../HoUrpExtension/Documentation~/FrameData.md) · [图层目录](../../HoUrpExtension/Documentation~/Effects.md) · [验证与发布](Validation.md)

HoUrpExtension 在 HoShader 内独立打包，面向 Windows、Unity 6.3、HoURP 17.3、DX12。每个效果拥有自己的 Renderer Feature、Volume 和绘制代码。项目能按镜头选装，纯调色无需接入几何缓冲和光追。

## 一台相机怎样画出一帧

1. **判断开关。** Feature 挂载资源并决定绘制时机。默认 Volume 关闭，读取本相机混合后的 Volume 栈。已解析的默认 Profile 可能有值但不再带覆盖标记，统一按 [HoVolumeActivation](../../HoUrpExtension/Runtime/Core/Frame/HoVolumeActivation.cs) 检查组件和开关。不要在绘制回调里再读可变的全局 Volume。
2. **登记需求。** 身份登记要赶在剔除前，供材质写入对象身份。需要选区的效果声明本次相机用到的名称、语义和范围。没有选区需求的普通调色不创建查询。嵌套相机返回时恢复外层登记。
3. **准备表面。** Ho Geometry Buffer 先输出深度、法线及按需启用的材质数据。Ho Region Mask 再解析身份、覆盖率与具名选区。几何缓冲可以单独工作，不读取区域结果。表面编号、角色编号和材质语义分别处理。
4. **计算和叠加。** GTAO 提供遮蔽。Ho Shadows 统一决定常规和角色路径，角色单开时独立提供可见度。Ho RT 为本次相机准备光追场景，RTDI、RTGI 只发布光照结果。[HoLightingPass](../../HoUrpExtension/Runtime/Post/Lighting/HoLightingPass.cs) 在透明物前按图层混合。独立的 Ho RTShadow 和 Ho Shadows 代管路径共享同一份光追阴影，避免重复计算。
5. **完成输出。** 透明物之后可以取 `BeforePost`。管线处理后，[HoPostPass](../../HoUrpExtension/Runtime/Post/HoPostPass.cs) 按列表依次执行普通滤镜。`Program` 取最终显示编码和屏幕覆盖之前的画面。[取图示例](../../HoUrpExtension/Documentation~/Output.md) 包含切镜与释放方式。

这些是数据依赖。实际调度使用 HoURP 的渲染事件和 Render Graph 依赖，同一事件的 Feature 才能用拖动改变先后。所有新增绘制走 `RecordRenderGraph`。

## 修改代码时从哪里开始

| 包内目录 | 负责什么 | 约束 |
| --- | --- | --- |
| [Runtime/Core](../../HoUrpExtension/Runtime/Core) | 相机和当前帧的共享数据、开关、显示名 | 只保留多处使用的约定，不依赖具体效果 |
| [Runtime/Surfaces](../../HoUrpExtension/Runtime/Surfaces) | GeometryData、GeometryBuffer、Identity、Regions、Queries 和本帧表面数据 | 从 Queries 请求或读取输入，避免互相引用具体的 Feature |
| [Runtime/Lighting](../../HoUrpExtension/Runtime/Lighting) | GTAO、次表面散射、常规和角色阴影 | 保留独立开关和看图工具，角色组件仅描述局部范围 |
| [Runtime/RayTracing](../../HoUrpExtension/Runtime/RayTracing) | 场景、直接光、间接光、阴影、降噪 | 按相机共享场景和可见灯光，分开管理各效果的历史与输出 |
| [Runtime/Post](../../HoUrpExtension/Runtime/Post) | 图层、默认值、资源、两种绘制时机 | 同一列表控制顺序和预设，滤镜在这里消费光照结果 |
| [World](../../HoUrpExtension/Runtime/World) · [Characters](../../HoUrpExtension/Runtime/Characters) · [Transparency](../../HoUrpExtension/Runtime/Transparency) | 大气、反射、体积光、角色效果和加权透明 | 子相机、材质和灯光各自声明依赖 |
| [Preview](../../HoUrpExtension/Runtime/Preview) · [CameraOutput](../../HoUrpExtension/Runtime/CameraOutput) | 各效果的看图工具、相机输出和切镜 | 预览只影响指定视图，不把调试纹理当作正常输出 |
| [Editor](../../HoUrpExtension/Editor) | 原生 Renderer 与 Volume 检查器、图层浏览器、场景手柄 | 显示名取自 `HoVolumeNames`，保留 Unity 折叠、排序和撤销行为 |
| [ShaderLibrary](../../HoUrpExtension/ShaderLibrary) · [ThirdParty](../../HoUrpExtension/Runtime/ThirdParty) · [Plugins](../../HoUrpExtension/Runtime/Plugins) | 共享编码、第三方着色器、原生降噪库 | 公共编码在仓库 [ShaderLibrary~](../../ShaderLibrary~) 维护，更新后运行同步与编码校验，保留许可证 |

运行时和编辑器分别编译。包内模块按目录组织，发布前检查跨目录的循环引用。每个绘制阶段显式声明纹理和缓冲读写。`TextureHandle` 仅在当前图内借用，跨帧内容由效果持有，重新导入下一张图。切镜、输入失效、分辨率变化、相机销毁和 Feature 释放均要处理。GPU 仍在读取的资源要等同步完成再回收。

## 新增滤镜

1. 在 [HoPostEffect](../../HoUrpExtension/Runtime/Post/HoPostEffect.cs) 分配稳定类型编号，在 [HoPostCatalog](../../HoUrpExtension/Runtime/Post/HoPostCatalog.cs) 声明名称、图标、Shader、输入、遮罩能力和阶段。浏览器排序不能更改已有编号。
2. 用 `HoPostLayer.Create` 创建带默认值的图层，移动保留标识，复制用 `Duplicate` 生成新标识。有状态的效果按相机和图层标识保存历史，删层或停用后清理。添加面板和预设时一并检查撤销、复制和保存后重载。
3. 普通颜色变换可参考[色阶](../../HoUrpExtension/Runtime/Post/Resources/HoPost/Color/LevelAdjustment.shader)。只有读写范围明确的效果声明遮罩。景深等已有专用逻辑的效果保留专用处理。发光和模糊会采样邻居，先明确边沿如何扩散，再决定是否显示遮罩。未声明的效果不显示控件，也不消费残留参数。
4. 需要光照结果时通过 [HoLightingProducts](../../HoUrpExtension/Runtime/Core/Frame/HoLightingProducts.cs) 读取本帧资源。滤镜负责混合，开启一个图层不会替用户打开光追。可以多次使用相同计算结果，不能通过列表将普通后期挪到透明物前。
5. 补充独立运行、缺输入、两层交换顺序、关闭恢复和安装包测试。新增运行时 Shader 时还要在 Windows Player 检查是否被构建裁剪。

## 舞台能力的兼容性评审

以下是开发评审方法。当前可用选项以[相机与 Volume](../../HoUrpExtension/Documentation~/Renderer.md)、[图层实际顺序](../../HoUrpExtension/Documentation~/Post.md#列表顺序与实际输入)和[器材生成接口](../../HoLive/Documentation~/Fixtures.md)为准。

### 判断一项改动放在哪里

| 要解决的问题 | 归属与边界 | 合入前的反例 |
| --- | --- | --- |
| 相机对不同深度的高亮怎样成像，泛光怎么采样 | Ho 渲染扩展负责算法、格式、成本、回退。复用现有 Ho Post，保留可选的传统路径 | 普通散景与分层散景切换后再返回。旧曲线、颜色、预设和已有 Pass 索引应可恢复 |
| 哪几盏灯进入镜头，何时出现，演出切镜如何处理 | HoLive 管地址、灯组、时间、节目机位和实例。相机光学接收逐灯输入 | 相同灯头在节目机位有光斑，副机位没有。关光斑仍有投影和光束，关全屏发光可留光斑 |
| 上游单位、素材通道、镜头曲线、缺失值和绑定例外 | 导入器保存原值、单位、依据和转换方法。场景持有镜头表、特例、素材与手调 | 替换节目后能复用同一舞台。第二次导入保留来源标识与场景对象的对应关系、引用、手调和未管理图层 |
| 用一次绘制实现多种光学运算 | 可以在输入、采样空间、合成顺序和输出相同的前提下合并执行。各项仍有独立的中性值、开关和诊断 | 单开、合开、插入恒等层、调序、复制、回跳和停用。检查受影响的输入，而不只检查最终颜色 |

可见的创作参数应当能描述画面意图，例如对焦位置、光斑大小、灯组、亮部扩散范围。把采样数、格式与分辨率放在质量设置。上游系数、位标志、通道反转和特定画幅的层数上限留在适配或高级入口。相同含义只设一个主要写入方。多个操作需要分别保留时，先记下基值、时间线求值和制作人的调整，再导出最终参数。关闭或解除绑定时恢复接管前状态。

### 哪些情况下增加 Feature

1. 先列出每台相机的输入、写入目标、事件、消费者和停用时行为。区别 Renderer 里的 Feature、内部 Pass、Render Graph 里的多次绘制及相机回调。一个 Feature 可以增加多个 Pass，同一事件的入队顺序也会改变结果。
2. 同一输入和时机下的滤波算法优先放在原效果内。只有需要独立安装、调度、资源生命周期或多方消费的能力，才考虑新增生产者。先画出依赖并说明无生产者时的结果。后处理不能为取得一张图而改写另一个功能的开关。
3. 同阶段需要同时读处理前和处理后图像时，先明确生产层、作用域、有效期和缺图策略。现有 `_HoPreGlowTexture` 默认取相邻 Glow 之前的输入。设置 `preGlowKey` 可以按唯一的 `bindingKey` 指向同阶段更早的 Glow。来源无效时回退到当前输入。跨层做差也会包含中间效果，测试时须覆盖插层、重名、停用和改序。
4. 不把节目最终显示、灯光响应、镜头光效和反射的开关绑成一个总开关。试验功能用独立 Renderer Data 和 Profile。关闭可选功能时验证原机位仍可出图，普通相机、Scene View、反射相机和叠加相机无残留。

现有 Ho Post 提供球内解析积分和深度雾，Ho Volume Light 接收相机提交的光束与镜头绘制，Ho Post 在时间抗锯齿之后重绘标记表面。三条路径可分别停用。HoLive 负责节目画面和排演数据的生命周期。项目可以用自己的材质和曲线驱动这些接口，地板屏幕空间追踪仍由项目试验。接口与默认值见[后处理](../../HoUrpExtension/Documentation~/Post.md)和[光学效果](../../HoUrpExtension/Documentation~/LightOptics.md)。

### 回归矩阵

| 条件 | 观察内容 |
| --- | --- |
| 打开旧资产、用旧脚本重建、用新面板创建 | 分别比较序列化值、解析后的有效值和画面。单独检查工厂默认值、首次开关初始化与代码只改一个标志的差别 |
| 全关、仅 A、仅 B、A+B，再切回全关 | 比较每阶段输出、资源申请、阴影灯名单、历史重置和显存。正常的图像运算允许不满足交换律。检查 A 是否暗改 B 的输入来源、开启条件或保存数据 |
| 同类双层、插入恒等层、强度降零、时间表停播 | 精确定位到图层 ID 或唯一用途备注。记录哪些层实际入队、每层读哪张图、遮罩可用性及回退原因 |
| 无遮罩、有遮罩、预览、单采样、多采样、切分辨率 | 核对雾相对透明物的顺序、景深的有效路径、Alpha、负值和阈值附近的精度。改变质量设置后复测同一构图 |
| 主方向灯、声明灯、全部支持灯，独立与托管 RT 阴影 | 检查相机 Volume 覆盖、请求、拒绝、产出和消费。托管四席按主灯、普通灯、带 Cookie 的灯依次分配，同档保留稳定次序。满额再放一盏带 Cookie 的 Spot，检查 `BudgetExceeded` 和原有灯位，另测指定名单、没有接收者与普通阴影回退 |
| 同机位切镜、暂停、重取、回跳，第二台相机接着画 | 固定时钟与历史帧数。用[后期前与节目输出](../../HoUrpExtension/Documentation~/Output.md)和中间缓冲定位首个差异。没有匹配输入时只记观察，不归因到某一算法 |

通用默认值变更应单独列出受影响的旧资产和重建脚本。优先提供新建节目的起点和显式迁移方式，保留已有场景的选择。测试结果注明基线版本、使用的包、相机、设备和未覆盖的条件。见[隔离验证](Validation.md)。

### 混合材质的 RTGI 回归

在 DX12 下，直接把未适配的光栅材质复制到只遮挡的命中材质上，可能使同一加速结构内其他实例把纹理读成灰色。已验证的触发条件包括没有纹理槽的光栅着色器与有纹理的接收面共存。无须改动场景贴图或调节灯光。控制实验保留同一批射线，切换只遮挡命中材质的构造方式。问题发生在次级表面取样，早于灯光重采样和降噪。此定位不涉及对驱动内部实现的推断。

- [GPU 复现](../../HoUrpExtension/Tests/Editor/RayTracing/HoRayTracingTests.cs)用带已知颜色纹理的顶板接收反弹光，同时注册仅参与遮挡的异构材质。检查有效命中的 RGBA8 漫反射，保留少量量化容差。可用测试名 \`MixedOpaqueMaterialsKeepTheAuthoredSecondaryTexture\` 筛选。
- [材质生命周期](../../HoUrpExtension/Tests/Editor/Post/Scene/RTGIMaterialHistoryTests.cs)检查同一视图内共享的只遮挡材质、按源诊断、切换着色器和更新加速结构后再释放旧适配器的顺序。保留受支持材质的纹理变换及历史签名。
- 比较多个进程时记录实际采样帧、分辨率、切镜、有效灯光内容与几何数量。实例编号和资源标识随进程变化，不能单凭签名数值判断灯光不同。确认原始间接光后再评估降噪和最终图。完全共面的两个实例即使位置和法线相同也可能对应不同材质，需同时核对网格来源与变换。

### 进入播放时的光追资源

开启编辑器原生分配栈，使用启用 Ho RT 和 RTGI 的真实场景。让离屏相机在编辑阶段绘制，再进入播放并重载脚本。记录 Renderer 销毁、消费者归还缓冲、GPU 完成信号、最后一次编辑器更新、脚本重载的顺序。若销毁时 GPU 尚未结束，重载前已完成，延迟释放队列仍可能错过下一次更新。

[生命周期回归](../../HoUrpExtension/Tests/Editor/RayTracing/HoRayTracingTests.cs)覆盖尚未记录信号时的保留，以及已提交工作结束后的单次释放。另在 D3D12 下复测实际工作流，保持相机、RTGI 和降噪设置不变。分别检查进入播放与返回编辑模式，最后才退出进程。详见[编辑器资源归属](../../HoUrpExtension/Documentation~/Renderer.md#编辑器重新加载脚本时的光追资源)。

## 材质自定义区域接口

[HoMaterialRegionFrame](../../HoUrpExtension/Runtime/Surfaces/Queries/HoMaterialRegionFrame.cs) 预留两种数据。`Tag` 表示某类表面，例如衣服金属边。`Weight` 表示连续强度，例如发梢从根到尖渐变。请求由稳定名称、种类和角色范围组成，0 表示全场景，1–255 限定角色。

生产者使用当前相机本次请求快照调用 `TryPublish`，发布带权覆盖、已写覆盖、所属对象和眼空间深度。零权重与没有写入必须能区分。使用者调用 `TryRead` 后声明图读取，再按[采样约定](../../HoUrpExtension/Runtime/Surfaces/Queries/Shaders/HoMaterialRegion.hlsl) 校验归属、深度和数值。重复发布和跨相机读取会被拒绝。当前只提供接口与测试，现有材质没有新增写入或默认开销。

[历史记录与研究方向](../work/HoUrpExtension/RendererNotes.md)保留入口合并和已移除图层的编号，供迁移旧 Profile 时核对。
