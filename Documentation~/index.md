# HoShader 功能手册

[当前变化](changes.md) · [材质选型](materials.md) · [安装与跨包排错](integration.md) · [发行批次](https://github.com/HollowAmeChan/HoShader/releases)

按画面中需要改变的对象查功能。**材质**决定网格能输出什么，**Renderer 与 Volume** 决定每台相机实际运算什么，**HoLive** 决定哪组设备在什么时间输出什么。安装包内的同名入口随版本保存。

## 按画面查功能

| 目标 | 对应入口 | 关键条件 |
| --- | --- | --- |
| 让服装随关节形变换色或改变法线 | [Cloth](../Cloth_URP/Documentation~/index.md) · [张力与参考网格](../HoUrpExtension/Documentation~/Renderer.md#几何张力和皮肤散射) | Skinned Mesh 的参考状态、GeometryData 及材质里的拉伸或挤压响应 |
| 处理面部明暗、眼部覆盖和刘海关系 | [Skin / Eye](../Skin_URP/Documentation~/index.md) · [Hair](../Hair_URP/Documentation~/index.md) · [角色合成](../HoUrpExtension/Documentation~/FrameData.md#角色合成) | 脸部 SDF 与眼部贴图通道、前发范围、当前角色的区域身份 |
| 让薄纱和发卡重叠时保持透明层次 | [材质模式与 OIT](materials.md) · [Renderer 配置](../HoUrpExtension/Documentation~/Renderer.md) | 材质透明模式、参与的 Pass、深度以及相机实际启用的透明路径 |
| 给蒙皮网格加短绒 | [Fuzz](../Fur_URP/Documentation~/Fuzz_URP.md) | 几何着色器能力、外扩 Bounds 与运动向量 |
| 做地台镜面、逐灯阴影或天空 | [Environment](../Environment_URP/Documentation~/index.md) · [反射探针](../HoUrpExtension/Documentation~/Renderer.md#平面反射的镜中阴影) | 接收材质槽、探针覆盖、优先级与镜中阴影预算 |
| 组合五层投射、贴花、灯带和视频 | [Effect](../Effect_URP/Documentation~/index.md) · [Stage Screen](../Effect_URP/Documentation~/StageScreen.md) | 贴花在当前表面求值。屏幕需明确视频、纹理或节目机位来源 |
| 只调整一个角色的衣服 | [按区域与语义选取](../HoUrpExtension/Documentation~/Renderer.md#让色阶只影响角色衣服) · [图层与遮罩](../HoUrpExtension/Documentation~/Post.md) | 角色范围与材质语义取交集。全屏调色可以省去这两种限定 |
| 叠加光追光照或控制降噪开销 | [光照产品](../HoUrpExtension/Documentation~/FrameData.md#光照产品和叠加) · [按需计算](../HoUrpExtension/Documentation~/Renderer.md#光追直接光和间接光) | 逐台相机核对硬件、表面、图层、调试与调度状态 |
| 编辑演员动作 | [HoLive 动作处理](../HoLive/Documentation~/Motion.md) | FBX 与 AnimationClip 的局部编辑、预览、可选求解和导出 |
| 在舞台上接管一部分灯和观众 | [HoLive](../HoLive/Documentation~/index.md) · [JSON 字段](../HoLive/Documentation~/Cues.md) · [器材与挂点](../HoLive/Documentation~/Equipment.md) | 设备清单、组名或精确地址、外部时钟。灯面、照明和空气光束可分别控制 |
| 场内屏幕跟随节目机位，切镜时清历史 | [相机输出](../HoUrpExtension/Documentation~/Output.md) · [舞台回授](../HoLive/Documentation~/Rendering.md) | 源机位实际渲染，按尺寸与阶段共享输出，显式处理切镜和订阅释放 |

## 接口与资源

- [六个 URP 材质包](materials.md)列出完整 Shader 菜单、输入要求和材质同步 API。[LWGUI](../LWGUI/Documentation~/index.md)负责分组控件和属性编辑。
- [HoUrpExtension](../HoUrpExtension/Documentation~/index.md) 提供 [15 对 Feature / Volume](../HoUrpExtension/Documentation~/FrameData.md)、[可添加效果](../HoUrpExtension/Documentation~/Effects.md)与独立的相机输出。
- [HoLive 器材规格](../HoLive/Documentation~/Fixtures.md)对应库存资产。[JSON Schema](../HoLive/Documentation~/HoLiveCue.schema.json)与[编排样例](../HoLive/Samples~/Automation/README.md)对应外部控制接口。

## 同批可选模块

| 包 | 适用范围 |
| --- | --- |
| [Skin Commercial](../Skin_URP_Commercial/Documentation~/index.md) · `com.hoshader.skin-urp` | 标准 URP 皮肤响应原型，Native 两级 LUT 或 ThreeBand。主线风格化皮肤与 Eye 的包名是 `com.hoshader.skin-urp-stylized`。 |
| [Effect BIRP](../Effect_BIRP/Documentation~/index.md) · `com.hoshader.effect-birp` | Built-in 前向渲染，五层特效与模板描边。 |
| [Gem BIRP](../Gem_BIRP/Documentation~/index.md) · `com.hoshader.gem-birp` | Built-in 透明宝石，双面折射和切面光学。[预设原图](../Gem_BIRP/Documentation~/GemPresetShowcase.png) |

[仓库首页](../README.md) · [AI 任务入口](../AGENTS.md) · [研发与验证](../docs/README.md)
