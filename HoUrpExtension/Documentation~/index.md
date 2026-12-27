# HoUrpExtension 渲染扩展

[安装与依赖](../README.md) · [Renderer 和 Volume](Renderer.md) · [帧数据与材质接口](FrameData.md) · [图层与遮罩](Post.md) · [脚本时间表](PostTimeline.md) · [滤镜参数速查](PostFilterFields.md) · [后处理效果目录](Effects.md) · [相机输出](Output.md)

HoUrpExtension 使用 **15 对独立的 Renderer Feature 与 Volume**。Renderer 决定该相机具备哪些能力，混合后的 Volume 决定本次渲染启用哪些功能。材质提供几何、表面属性与专用通道。后处理按层消费颜色或光照。相机输出接口将画面交给舞台屏幕、录制或其他调用方。

## 按目标选择依赖

| 目标 | 需要启用或提供的上游 | 下游与核对点 |
| --- | --- | --- |
| 按光源绘制镜片星芒或试排出光口径 | 单视图透视相机、深度与世界空间发光面。整束口径还需要有效体积光 | [灯面光刺与相机口径](LightOptics.md) 说明 `HoLightOptics` 的相机隔离与生命周期 |
| 全屏调色或风格化 | Ho 后处理与至少一个有效图层 | [效果目录](Effects.md)。纯颜色层可单独使用 |
| 限定角色、服装、发梢 | Ho Region Mask、场景成员与共享名称。材质限定另需 Ho Geometry Buffer 的材质表面和语义 | [选区来源](FrameData.md#区域查询与作用域) 供图层与角色效果按覆盖率采样 |
| 表情张力、关节压缩、描边修正 | Ho GeometryData 与目标网格的参考数据 | [张力与修正](Renderer.md#几何张力和皮肤散射) 供材质按顶点读取 |
| 环境遮蔽与皮肤散射 | GTAO 需要几何深度与法线。SSS 另需材质表面、区域身份与匹配的 Profile | [GTAO 与 SSS](FrameData.md#遮蔽与散射) 分别检查遮蔽纹理与薄度贡献 |
| 为一名角色补光，让前发投影跟随 | 在角色特化 Volume 打开「角色受光」。角色根节点同时挂 Ho Region Mask 和 Ho Character Lighting | [主光和补光](FrameData.md#角色受光) 仅照亮该角色，支持[按镜头调灯](PostTimeline.md#按角色调灯) |
| 前发投影、眼透、轮廓、胶囊 AO、专用 Rim | Ho CharacterSpecialization、角色区域与对应专用组件 | [角色合成](FrameData.md#角色合成) 处理角色内部层次和接收范围 |
| 主光、附加光、局部阴影 | Ho Shadows 的常规和角色开关独立，角色路径另配接收选区和包围盒 | [阴影配置](Renderer.md#阴影的三个开关)。光追阴影可独立生产或由常规路径托管 |
| 光追直接光或间接光 | Ho RT、Ho Geometry Buffer 的材质表面、Ho RTDI 或 Ho RTGI | [光照混合](FrameData.md#光照产品和叠加) 由对应图层在透明物之前完成 |
| 加权透明 | Ho Weighted OIT 与材质的 `HoOIT` 通道 | [透明与阴影通道](FrameData.md#材质通道) 分别控制透明累积与接收 |
| 演出灯束与固定布景 | Ho Atmosphere、Ho VolumeLight，所有已加载场景合计一个 Ho Atmosphere Region，局部灯另挂 Ho Volume Light Source | [实时与固定遮挡](Renderer.md#单独控制光束里的阴影)。[HoLive](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Documentation~/Rendering.md) 可向灯具写入逐帧状态 |
| 地面或水面反射 | Ho Planar Reflection Probe 和接收面，每相机最多选 3 个探针 | [平面反射设置](Renderer.md#平面反射的镜中阴影)。场景组件独立于 15 对渲染入口 |
| 舞台节目或导出取图 | 单视图 Base 相机、尺寸、取图阶段 | [HoCameraOutput](Output.md) 提供共享 RenderTexture。录制、颜色转换与编码由使用方完成 |

## 工程接入

[包清单](../package.json) 为 `com.hoshader.urp-extension`。目标环境为 Windows、Unity 6000.3、[HoUrp17.3.0](https://github.com/HollowAmeChan/HoUrp17.3.0) 和 [HoUrpConfig17.0.3](https://github.com/HollowAmeChan/HoUrpConfig17.0.3)，使用 Direct3D 12 与 Render Graph。Ho RT 需要内联光追支持，RTGI 等路径还要求 DXR。单独使用后处理无需安装角色材质或启动光追。

Renderer 原生菜单及顺序见 [15 项配置表](Renderer.md#推荐顺序)。脚本类型与 Shader 入口见 [实现对照](FrameData.md#界面名与脚本类型)。新增 Feature 默认没有开启对应 Volume。排障时核对当前 Quality 管线、相机实际 Renderer、Volume Mask 和本相机的覆盖结果。

## 时间、预算与运行边界

- **按镜头计算。** RTDI、RTGI 的[按需计算](Renderer.md#按相机和混合层决定是否计算)分别可选，默认关闭。开启后，当前视图既无有效混合层也无调试需求时释放相应历史。需要提前预热或由自定义通道读取纹理时保持关闭。
- **把静止与运动分开。** 固定背景灯可使用[局部遮挡烘焙](Renderer.md#给固定背景灯烘焙空气遮挡)。带 HoLive 脚本的灯具和投影网格会被排除，动态角色遮挡和移动投影保留实时。反射面可以单独选择全部、仅主灯或无实时阴影。
- **切镜与出图。** 同一机位突变时重置时域历史。切镜可保留上张节目画面或主动清屏。预览纹理只用于定位问题，按 [BeforePost 与 Program](Output.md#给屏幕或导出工具取图) 对比处理前后。

[更新记录](../CHANGELOG.md) · [第三方声明](../Third%20Party%20Notices.md) · [源码架构](https://github.com/HollowAmeChan/HoShader/blob/main/docs/HoUrpExtension/README.md) · [源码与安装包验证](https://github.com/HollowAmeChan/HoShader/blob/main/docs/HoUrpExtension/Validation.md)
