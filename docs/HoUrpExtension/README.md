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

## 材质自定义区域接口

[HoMaterialRegionFrame](../../HoUrpExtension/Runtime/Surfaces/Queries/HoMaterialRegionFrame.cs) 预留两种数据。`Tag` 表示某类表面，例如衣服金属边。`Weight` 表示连续强度，例如发梢从根到尖渐变。请求由稳定名称、种类和角色范围组成，0 表示全场景，1–255 限定角色。

生产者使用当前相机本次请求快照调用 `TryPublish`，发布带权覆盖、已写覆盖、所属对象和眼空间深度。零权重与没有写入必须能区分。使用者调用 `TryRead` 后声明图读取，再按[采样约定](../../HoUrpExtension/Runtime/Surfaces/Queries/Shaders/HoMaterialRegion.hlsl) 校验归属、深度和数值。重复发布和跨相机读取会被拒绝。当前只提供接口与测试，现有材质没有新增写入或默认开销。

[历史记录与研究方向](../work/HoUrpExtension/RendererNotes.md)保留入口合并和已移除图层的编号，供迁移旧 Profile 时核对。
