# 毛发参考实现研究

研究日期：2026-10-04。结论来自文档与源码阅读；未运行参考工程，尚无画面或 URP 17.3 迁移验证。本轮不编写本包 Shader。

## 1. UnityFurURP

参考：[hecomi/UnityFurURP](https://github.com/hecomi/UnityFurURP)，检出提交 `19e4261f198f7e910e1645b8a0c0e138a6165870`。本机副本在仓库根的 `research/UnityFurURP/`，不提交、不进入 UPM 包。后续参考仓库统一放入 `research/`；已有 Poiyomi 解包资料继续保留在 `research~/poipro/`。

该提交的工程配置为 Unity 2020.3.9f1 / URP 10.5.0。README 的三种路线是 Shell、Fin、Fur Polygon；“单 Pass”指通过几何阶段完成一次颜色绘制，不表示整个帧不再需要深度和阴影 Pass。

### Shell

`Assets/Fur/Shaders/Shell/Lit.hlsl` 的几何阶段把每个输入三角形复制成沿生长方向偏移的壳层，方向叠加层高相关的弯曲与正弦风；片元以噪声和归一化层高裁剪。底层保留基底。`Lit.shader` 暴露 1–14 层，颜色几何阶段的 `maxvertexcount(42)` 与之对应。

这是可读性很好的 Shell 基准。**本包推论：**为提高画质增加层数时，不能只放大滑条；需要同时检查几何输出与插值预算。还应把总毛长和层数分开，避免改变采样质量时顺带改变毛长。主颜色 Pass 采用标准 `UniversalFragmentPBR`、根部 AO 和 Rim，并不是完整纤维散射模型。[Shell 源码](https://github.com/hecomi/UnityFurURP/blob/19e4261f198f7e910e1645b8a0c0e138a6165870/Assets/Fur/Shaders/Shell/Lit.hlsl)。

### Fin

`Fin/Lit.hlsl` 对三角形视角作阈值选择，再从一个顶点到对边中点的位置生成分段侧立条带。条带有独立 Fin UV，使用毛片 Alpha，支持双面输出、弯曲、风与表面/毛片法线混合。`LitTessellation.hlsl` 通过 PN triangles 细分基底，控制生成数量与曲面形状。[Fin 源码](https://github.com/hecomi/UnityFurURP/blob/19e4261f198f7e910e1645b8a0c0e138a6165870/Assets/Fur/Shaders/Fin/Lit.hlsl)。

**本包推论：**这是按三角形生成的 Fin，不是先建立整张网格的唯一边邻接表；数量、分布与原始拓扑有关。视角阈值需要检查移动时是否跳变。可保留“仅轮廓补充”和“全表面风格化毛片”两种使用方式，但不能把相机视角筛选直接套到投影几何上。

### Fur Polygon

`Geometry/Lit.hlsl` 将三角形向毛尖收缩、分段连接成实体毛束，加入随机方向和可调法线。它表现的是可见的多边形毛束，不是单根细毛，也不是 Fin。该路线适合验证风格化的蓬松块面与针毛束。[作者的毛多边形文章](https://tips.hecomi.com/entry/2021/08/12/155948)。

### 动态响应

`FurMover.cs` 为 Renderer 建立 buffer；`Geometry/Lit.hlsl` 在顶点阶段保存位置、速度、位移和时间，以弹簧、阻尼、重力更新状态，然后把位移输入毛束弯曲。当前读取点在 Fur Polygon 的 Lit 路径，Shell/Fin 使用程序化风与弯曲。[动态 Shader](https://github.com/hecomi/UnityFurURP/blob/19e4261f198f7e910e1645b8a0c0e138a6165870/Assets/Fur/Shaders/Geometry/Lit.hlsl)、[buffer 管理](https://github.com/hecomi/UnityFurURP/blob/19e4261f198f7e910e1645b8a0c0e138a6165870/Assets/Fur/Scripts/FurMover.cs)。

这是带历史状态的惯性响应，区别于只随时间摆动；不属于每根毛分段约束、碰撞和纤维互相作用的完整动力学。作者说明了按顶点计算的简化，以及省略 buffer 初始化的起步瞬态。[作者的动画联动文章](https://tips.hecomi.com/entry/2021/08/14/115756)。

### 对本包迁移的检查事项

以下是本包根据源码提出的工程检查，并非已经复现的参考项目故障：

- 更新与渲染拆开：该示例把状态写入绘制阶段，以时间值避免重复执行；本包应由实例组件明确每帧更新一次，所有相机和 Pass 只读同一状态。
- 时间步长：示例使用固定 `1/60`，本包要验证不同帧率、暂停、瞬移和重新启用；采用实际步长或受控子步进，并初始化/重置状态。
- Shadow/Depth 一致性：当前 `Geometry/Shadow.hlsl` 未消费动态 buffer 位移；本包不沿用颜色动了而投影未同步的路径。
- 状态插值：`Geometry/LitTessellation.hlsl` 将第一个控制点 ID 交给细分结果；本包需用根部绑定与插值处理，而非把某个原顶点的响应推广到整片毛。
- 生命周期：实例化材质、全局 UAV 槽、buffer 释放、多 Renderer 共存需重新组织为每实例资源和明确的 RenderGraph 依赖。
- 高质量接入：重新实现标准 URP 17.3 光照、深度法线和运动矢量；不以参考工程的 Pass 标签或旧光照循环作为兼容性证明。

几何生成可以让常规 Renderer 在颜色/阴影阶段各生成毛发，所以 Renderer Feature 不是毛发必需条件。若采用额外重绘或 Compute 生成，则仍需显式接入各阶段。保留这两类实现后端供对照，不提前排除 Geometry Shader。

## 2. lilToon：程序化插片

本机原版：`D:/Unity_Fork/jp.lilxyzw.liltoon-2.3.4/`。检查位置：

- `Shader/Includes/lil_common_vert_fur.hlsl`：`vert`、`AppendFur`、`geom`。
- `Shader/Includes/lil_common_frag.hlsl`：Fur Alpha 与 AO。
- `Shader/Includes/lil_pass_forward_fur.hlsl`：Fur 的输入与颜色流程。

`AppendFur` 在三角形的重心坐标位置交替输出根顶点与尖顶点；`geom` 选择不同重心位置并连成条带。`_FurLayerNum` 增加条带采样/细分，**不是沿表面外扩的 Shell 层数**。方向来自切线空间向量、方向贴图或顶点色，叠加随机方向、长度遮罩和重力偏移。覆盖由噪声、根尖位置和根宽调整，根部 AO 与 Rim 参与风格化。

可参考的内容是插片的根尖结构、毛流输入和形状/覆盖分离；几何密度应重新按面积定义，避免效果过度依赖基底三角形。静态重力偏移属于姿态调整，不等于惯性模拟。

本机魔改版：`D:/Unity_Fork/lilToon/Assets/lilToon/`，包清单为 2.3.2，本地版本可能含未提交改动。`Shader/Includes/lil_common_vert_fur.hlsl` 仍保留同类 `AppendFur` 路线，但与上述 2.3.4 原版并非同一文件；两者版本不混称。

## 3. Poiyomi：Shell 与 lilFur 分支

研究副本：`research~/poipro/Assets/_PoiyomiShaders/`，本轮读取 9.3 的本地源码；仅记录设计观察，不复制 Shader、Editor 或纹理到本包。

`Shaders/9.3/Pro/Poiyomi Pro Fur.shader` 的 `geom` 使用 GS invocation 的 `SV_GSInstanceID` 表示壳层，输出偏移后的三角形；还包含距离层数调整、方向顶点色、重力、纹理/高度遮罩、根部 AO。它属于 Shell 路线，和 lilToon 的插片不同。高度纹理被用于毛覆盖控制；本包可以采用长度/覆盖输入，但不实现视差偏移。

`Poiyomi Pro lil Fur.shader` 与对应 `ModularShader/Editor/Poi_FeatureModules/lil_Fur/` 中可见 lilFur 参数，以及 Subdivision/Shrink 选择；生成文件还包含标注来源的 FakeFur 分支。但该生成文件部分几何入口只声明 `maxvertexcount(3)`，旁边有输出预算与注释代码。**仅凭这份生成源码不能确认所有分支实际可运行**，不把其开关或范围直接当作本包的已验证设计。

本轮的共性判断：Shell、插片/收缩毛片、实体毛束具有不同视觉用途，应独立对照；AO、根尖颜色、形状与纤维光照可以共享。生成器、着色与 UI 大体系不随参考实现一起移植。

## 4. 共享 UI 的本机参考

魔改版 `Editor/lilInspector/lilNextInspectorGUI.cs` 用同一个 Inspector 绘制材质、光照、额外效果和管线页；`DrawNextSection` 管理折叠、开关和菜单，`DrawNextFur` 组织毛流、遮罩、形状与 Rim 参数。不同 Shader 根据类型/属性条件显示内容。

本包采纳“多个 Shader、共享材质分组与参数语义”。实现只需显式的类型/能力描述、分组绘制函数和本地关键词校验，不引入 `.lilblock` 导入器、模板生成或大规模模块注册系统。当前设计见 [类型与共享 UI](Shader_and_UI_Architecture.md)。

## 5. 研究结论

1. 基础 Shader 按表现分为绒毛 / 通用毛发；曲线/groom/逐束造型对接单列为资产驱动类型。
2. 通用毛发输入简单贴图，提供 Shell / Fin / 混合三种模式；混合采用内部 Shell、边缘 Fin，计划提供默认 Fin 插片图片，形态由 Shader 参数控制。其余几何路线保留为独立研究。
3. Fin 以自动生成的侧立插片/条带实现；风、静态重力和有历史状态的惯性共用明确的变形输入。
4. 视差毛发完全排除：不做 POM、视差壳层或用视线 UV 偏移假装毛体积。
5. 高质量验收同时包括近景轮廓、毛流、光照、深度/阴影一致性和运动稳定性；参考截图与功能名称不等于本包品质证明。

本次只更新研究与规划。所有路线均未实现、未比较最终画面，也未导入参考工程运行。
