# Layered Toon · 投射、混合与描边

[Effect URP](index.md) · [图层计算](../Runtime/Shaders/effect_layers.hlsl) · [材质同步](../Editor/EffectMaterialUtility.cs) · [参数清单](MaterialContract.json)

`Ho/Effect/URP/Layered Toon` 将五个图层依次合成一组 RGB 和 Alpha。第 1 层使用 `_Main*`，第 2–5 层使用 `_Layer2*` 到 `_Layer5*`。本体、描边和投影共享图层覆盖，但实际裁切还取决于渲染模式。

## 坐标与遮罩

| Mapping | 数据与作用范围 |
| --- | --- |
| 0–3 · UV0–UV3 | 对应四组网格 UV。支持平铺、偏移、中心、旋转与滚动 |
| 4 · Window | 按眼睛计算屏幕 UV，可校正宽高比 |
| 5 · Triplanar | 物体或世界空间，使用原点、XYZ 旋转、尺寸和混合锐度 |
| 6 · Planar | XY、XZ 或 YZ 平面，无盒边裁切 |
| 7 · Decal | 只影响当前网格。有限投射盒、深度及背面剔除，不向其他 Renderer 投射 |
| 8 · MatCap | 法线与视线生成坐标。可叠加 UV1、滚转抵消、透视修正、每眼视差与双重运动 |

**第二层 UV0 View Offset** 只在第二层启用、Mapping 为 UV0、`_RenderMode > 1.5` 的本体 Forward 起效。`_Layer2ViewOffset.xy` 按视角偏移采样。跟随图层的遮罩随之偏移，独立 UV 遮罩保留原坐标。投影和深度使用无视差的图层计算。[Forward 分支](../Runtime/Shaders/effect_forward.hlsl)

独立遮罩可选 UV0–3 或跟随本层投射，支持独立变换、RGBA 通道或亮度、反转。图层共用 Linear / Repeat 采样器，单张图的 Filter / Wrap 不会分别控制共享采样。颜色图通常按 sRGB 导入，遮罩、AO 与灰度因子按线性数据导入。

## 合成顺序

底层以黑或白作为混合基准。每层可直接采色，也可将亮度映射到双色渐变。颜色调整后进入 24 种混合模式之一，完整顺序见 [`EffectLayerBlend`](../Editor/EffectMaterialUtility.cs)。RGB 的混合模式与覆盖更新分开。

令 `w = 层强度 × 遮罩 × 投射范围`，`coverage = saturate(w × 当前层 A)`。第 2–5 层的可见色按 coverage 混合，其 Alpha 有三种策略。

| Alpha Mode | 结果 | 典型用途 |
| --- | --- | --- |
| Preserve | 保留已有 A | 彩饰、发光纹样跟随底层边缘 |
| Over | `A + (1 − A) × coverage` | 增加底层之外的覆盖 |
| Multiply | `A × lerp(1, 当前层 A, w)` | 对已有区域挖孔或衰减 |

末尾用 `_Opacity` 乘合成 A。Opaque 最终输出 A 为 1，Cutout 按 `_Cutoff` 裁切后输出 1。第 2–5 层开关对应本地关键字，先让所需变体进入构建，运行时使用 Weight 动画。仅改开关对应的浮点值无法启用被裁掉的变体。

### 图层 MatCap 与双重运动

采样方式选择 **MatCap**（编号 8）。图层 MatCap 不需要开启光影面板中的独立 MatCap 效果，两者可同时使用。

- UV1 混合的 X / Y 分别把法线投影坐标混入网格第二套 UV。没有第二套 UV 时保持 0。
- 平铺以旋转中心为基准，默认为 `(0.5, 0.5)`。增加平铺数值会缩小图案，不会把公转轨道移走。偏移与流动在缩放、自转后应用。
- 公转半径使用未缩放的 0～1 MatCap UV 单位，XY 相等为圆形轨道，不等为椭圆。公转围绕旋转中心，公转速度为度/秒，相位为度。
- 旋转角度与自转速度控制图案围绕自身中心的旋转，不会改变公转中心。自转速度为度/秒。每层的速度与相位互相独立。
- 默认限制贴图范围，变换后坐标超出 0～1 的部分不参与混合，避免缩小图案后重复铺满物体。关闭后允许 Repeat。
- 黑底且 Alpha 为 1 的图案可使用相加混合。需要严格去除黑底时，将图案同时放入本层遮罩，遮罩坐标选“跟随主色”，通道选“亮度”。

运动在 MatCap 平面中发生，图案随视角与表面法线分布变化，不代表围绕物体背面的真实三维轨道。球形表面在正交视角下可保持图案的屏幕形状。明显偏离球形或法线不连续处仍可能变形。

### 每层 HSV

第 1 层使用 `_MainHue`、`_MainSaturation`、`_MainValue`、`_MainHueSpeed`，其余层使用相同后缀。色相 0–1 为一圈，速度以圈每秒计，负值反向。饱和度和明度以 1 为原值。调整发生在采色或双色映射后、层间混合前，Alpha 和遮罩不变。

计算时分离正 RGB 峰值，调整归一化颜色，再还原强度。负 RGB 作为有符号残量保留并随明度缩放。中性设置直接返回原色，HDR 不做 0–1 截断。各层参数可独立打动画。[颜色计算](../Runtime/Shaders/effect_color_hsv.hlsl)

## 光照、MatCap 与边缘光

**Shadow** 默认关。开启后使用三阶分界、柔化、法线影响和 Cast 接收权重。各阶的分界默认依次为 0.5、0.15、0.25，柔化均为 0.1，法线影响均为 1，Cast 默认 0。第二、三阶颜色 A 控制该层混合，颜色图 A 是贴图替换权重。`_AOMap` R 为烘焙 AO，`_AODarken` 额外压暗默认 0。该模型没有面部 SDF 或 Native Ramp 采样。

`_Lighting` 控制环境和灯光贡献。`_AdditionalLightStrength` 与 `_AdditionalLightSaturation` 分别控制附加光强度和染色。`_AdditionalLightLimit` 为正时限制附加光最大 RGB 分量。支持光照探针，无 Lightmap、Meta 或 Deferred GBuffer Pass。

本体、描边和独立 MatCap 共用逐灯附加光采样，支持 Forward 与 Forward+ 的点光、聚光和附加方向光，并遵守光层、Cookie、距离衰减与对应接收路径的阴影。即使 URP 配置为逐顶点附加光，也逐像素求分阶，避免先合并灯光后误用主光方向。本体的 `_Lighting`、描边的 `_OutlineLighting` 和 MatCap 的 `_MatCapEnableLighting` 分别控制各自受光；本体照明关闭不会关闭另外两项。附加光的强度、饱和度与峰值限制在三条路径中共用，峰值限制在各自着色与照明强度之后应用，独立于主光和环境的 `_LightMin` / `_LightMax`。

**独立 MatCap 与 Rim** 在本体光照后各合成一次，均有独立本地关键字，沿用 24 种混合模式。可启用后通过强度动画显隐。二者可按一阶明暗衰减、屏蔽背面、跟随表面透明度。VR 视差 0 使用双眼中心方向，1 使用各眼方向。

- MatCap 使用网格法线，有单独的颜色图、RGB 混合遮罩、UV1 混合与滚转补偿。遮罩可取 UV0–3。模糊依赖 Mip Maps。
- MatCap 的 `_MatCapShadowMask` 按每盏光的一阶可见度衰减该光的贡献；主光暗部不会遮掉另一盏可见附加光。所有光合成后只执行一次选定的混合模式，Normal、Multiply 等模式不会因灯数增加而重复覆盖底色。Rim 保持原有的主光与环境照明。
- Rim 可按主光方向分开设置正面与背光颜色、分界和柔化。颜色贴图和遮罩可选 UV0–3，颜色 Alpha 参与强度。

## 描边宽度与方向

`_OutlineWidth` **使用世界毫米**，范围 0–10，默认 2。宽度先乘独立 R 遮罩，`_OutlineFixedWidth` 从 0 到 1 逐渐引入视深倍率以近似固定透视投影宽度。`_OutlineZBias` 同样以毫米计，正值推远，独立 R 控制倍率。`_OutlineDeleteZero` 默认开启，在顶点阶段剔除零宽处几何，触及该点的三角形可能整片消失。

| `_OutlineVertexColorMode` | 方向 | 宽度 |
| --- | --- | --- |
| 0 MeshNormal | 网格法线 | `_OutlineVertexWidth` 可选 None 或 RGBA 任一通道 |
| 1 RGB | 顶点色 RGB 解码切线空间方向 | 仍由 `_OutlineVertexWidth` 选择，可忽略 A |
| 2 RGBA | 同 RGB | 直接乘 A，0.5 即半宽，不再叠乘顶点通道 |
| 3 GD | Ho GeometryData 绑定槽按原顶点编号读取 | 用绑定数据 A，无需占用网格颜色 |

**RGB / RGBA**　[HoUnityTools](https://github.com/HollowAmeChan/HoUnityTools) 的 FBX 导入选项“烘焙 lilToon 描边顶点色”会重写原顶点色。保留法线、切线及 tangent.w。默认纯黑、纯白、零方向或退化切线会回退网格法线，RGBA 下 A 仍参与宽度。[方向解码](../Runtime/Shaders/effect_outline.hlsl)

**GD**　需要 Ho GeometryData 发布资源，目标 Renderer 拥有对应的描边修正数据。静态合批可能改变原始顶点编号。双层模型要分别登记 Renderer。已绑定中性资源但无有效条目时使用网格法线与原宽度。完全缺少结构化缓冲时，应改用网格或顶点色来源。[槽与顶点读取](../Runtime/Shaders/effect_geometry_outline.hlsl)

`_OutlineLighting` 乘光照和环境色，`_OutlineShadow` 单独混合本体分阶效果。描边有独立的 Cull、ZWrite、ZTest 和 Stencil。需要绘制外壳时，优先检查 Renderer 的 Depth Priming，强制等深测试可能裁掉未出现在本体预通道中的外扩部分。

描边的附加光使用外扩前的世界位置和向外法线，`_OutlineShadow` 同时控制每盏附加光的分阶混合。外壳沿用原生阴影图接收，不读取外扩像素下其他表面的 Ho 屏幕阴影；本体和独立 MatCap 继续使用本体的原生或 Ho 屏幕接收路径。

## 模板描边预设

预设会改写队列、模式和部分材质属性。共用材质会影响所有引用者。内外两份 Renderer 应使用独立材质，并保持蒙皮、网格、变换和形态键同步。

| 按钮或方法 | 表面与模板 |
| --- | --- |
| Inner · `InnerOutline` | 2000，本体可见并投影，模板掩码 1，Always / Replace。默认关描边，描边 ZWrite 关 |
| Outer · `OuterOutline` | 2001，仅描边，无投影，白色 6 mm，照明 0，NotEqual / Keep 排除内层已写位 |
| Reset · `ResetStencilOutline` | 从新建默认材质恢复两组模板、渲染模式、显示、投影和相关轮廓项。保留主色与图层等配置 |

双圈描边可在应用 Inner 后手动启用其描边，第一圈用 NotEqual / Replace 继续保留该位。其他 Renderer 共用模板时需分配不冲突的 Ref、ReadMask 和 WriteMask。Reset 恢复默认值，无法还原操作前的自定义值。

## 表面与脚本

| `_RenderMode` | Blend | 默认队列与深度 |
| --- | --- | --- |
| 0 Opaque、1 Cutout | One / Zero | 2000、2450，写深度 |
| 2 Transparent | SrcAlpha / OneMinusSrcAlpha | 3000，不写深度 |
| 3 Premultiplied | One / OneMinusSrcAlpha | 3000，不写深度 |
| 4 Additive | One / One | 3000，不写深度 |
| 5 Custom | 保留手动状态 | 保留实际队列与深度 |

`EffectMaterialUtility.ApplyRenderMode` 应用模式，前五种默认队列再加 `_QueueOffset`。`Sync` 负责图层、MatCap、Rim、GD、投影 Pass 与接收关键字。`SyncScreenShadowSurface` 只更新屏幕阴影资格，要求 Opaque 或 Cutout、本体开启并写深度、One / Zero、Add 且队列不超过 2500。

投影受 `_CastShadows` 控制，透明与 Custom 可用 `_ShadowClip` 按 `_Cutoff` 裁切。Window 层在 ShadowCaster 使用光源相机坐标。需要稳定投影时，将覆盖留在 UV 遮罩上，窗口层选 Preserve。

[第三方声明](../ThirdPartyNotices.md) · [验证入口](https://github.com/HollowAmeChan/HoShader/blob/main/Effect_URP/Tests~/README.md)
