# Skin_URP 贴图制作指南

从一张底色图开始准备皮肤材质。法线和 AO 按模型需要添加，阴影可以使用 Ramp 预设。脸部 SDF、Tension 和 Ho SSS 只有在相应功能启用时才需要准备专用贴图或材质参数。

本页的 PNG 都是原创制作示例，可以下载查看原始通道。脸和关节使用示意 UV，给自己的角色制作时要换成该模型的 UV。

## 第一次配置材质

1. [从磁盘安装 Skin_URP](../README.md)，新建材质并选择 **HoShader/Skin URP**。
2. 在 **Surface** 指定 **Base Map** 和 **Normal Map**。底图的 Tiling／Offset 同时应用于基础法线和 AO。AO 可从独立 **AO Map** 的 R 或底图 A 读取。
3. 在 **Lighting** 选 **Neutral** 或 **Warm** 作为阴影 Ramp 起点，使用 **Shadow Tint** 调暗部综合色，使用 **Smoothness** 和 **Specular Strength** 调光泽。清空 **Shadow Ramp** 时使用内置解析过渡。

## Unity 导入设置

| 贴图 | Texture Type | 色彩空间与导入约定 |
| --- | --- | --- |
| 底色、Tension 目标底色 | `Default` | 勾选 `sRGB (Color Texture)`，颜色放 RGB。底色 A 如用于 AO，显式保留源 A，关闭 `Alpha Is Transparency`。 |
| 基础法线、Tension 目标法线 | `Normal map` | 使用已烘好的切线空间法线图，关闭 `Create from Grayscale`。凹凸方向接反时，用固定侧光检查 `Flip Green Channel`。 |
| 阴影 Ramp、脸部 SDF | `Default` | 关闭 sRGB。`Alpha Source = Input Texture Alpha`，关闭 `Alpha Is Transparency`。先用 `Clamp`、`Bilinear`、无 Mip Maps、`Compression = None`，Max Size 至少等于原图长边。 |
| 独立 AO、Ho SSS 薄度 | `Default` | 关闭 sRGB。保存为灰度图或把灰度写在 R。首次检查使用无压缩，确认采样方向后再评估压缩。 |

把数据贴图的通道作为单独的灰度层编辑，最后合成 RGBA PNG。导出后重新打开看通道，尤其检查 A 为零的 texel 是否仍保有原来的 RGB。`Alpha Is Transparency` 会扩展颜色，数据图应关闭这个选项。非二次幂贴图需要保留原像素布局时，把 `Non Power of 2` 设为 `None`。 [Unity Default 导入设置](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/textures/textures-reference/texture-type-default) · [Unity Normal Map 导入](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/built-in/shader-built-in-configure-properties/standard-shader-texture-maps/material-parameter-normal-map/import)

## 阴影 Ramp

![阴影 Ramp 的 RGB 和 A 分通道预览](Images/skin-ramp-channels.png)

[下载 256×1 RGBA Ramp 示例](Images/skin-ramp-example.png)

1. 建立 `256×1` 画布。左端对应低光照等级，右端对应高光照等级。
2. 分开画两条曲线。RGB 决定过渡染色，亮端用白色可以保留原肤色。A 以灰度控制直射过渡权重，左端黑，右端白，中间过渡决定阴影边缘的软硬。
3. 下表是示例中的三个像素，可以在同一位置设色标。导出后分别单看 RGB 与 A。固定曝光转动主光，先改 A 看过渡，再改 RGB 看颜色。

| 像素 x | RGB 字节值 | A 字节值 |
| --- | --- | --- |
| 0 | `(153, 106, 112)` | `0` |
| 133 | `(226, 181, 167)` | `138` |
| 255 | `(255, 255, 255)` | `255` |

示例在 x≈77 至 x≈184 之间平滑提升 A。把这段缩短可做更硬的边缘，拉长可做柔和过渡。文件里的 RGB 是线性调色数据，在普通看图软件里看到的颜色仅供辨认。

## 脸部 SDF

在本地研究工作区，可以打开 `D:/ZMD_unpack/work/skin_urp_authoring/ZmdFaceSdfReference.md`，直接对照终末地原图的 RGBA、R/G 平均值与 A 通道放大图。下面的原创图适合用来试画和检查导入。

![原创脸部 SDF 的 R G B A 四通道示意](Images/face-sdf-channels.png)

[下载 512×512 RGBA 脸部 SDF 示例](Images/face-sdf-example.png)

| 通道 | 手工制作方式 | 检查方法 |
| --- | --- | --- |
| R、G | 在 UV 上画一张灰度阈值图，先用同一张图填 R 和 G。沿着鼻梁、两颊和下颌安排连续的明暗过渡。需要进一步塑形时再拆开画两张。着色用两者平均值，下载示例用两条不同的等值线展示这一做法。 | 从头部正前、左侧、右侧和背面依次照亮。观察明暗分界经过鼻子和两颊的顺序。交换 R、G 后应得到相同结果。 |
| B | 先填约 `0.5`，8 位 PNG 可填 128，作为接近头部前向的中性值。需要鼻侧或颊部方向偏转时，从 `112–144` 试起。参考解码中，高于中性值朝主光所在侧偏，低于中性值朝相反侧偏。 | 打开间接照明或加入一盏逐像素附加光后检查方向。几何混合设成全几何时，B 的变化应消失。示例为便于观察加大了 B 对比。 |
| A | 先整张填白 `255`，导出时保留该通道。将来使用适配的 Ramp 附加灯时，才在 A 上绘制低值局部门控。 | 基础光照可沿用全白 A。只在具备该灯光门控时比较全白图和局部低值图。 |

先在模型上用 UV 棋盘标出头部左右，确认 `U → 1 − U` 能访问预期一侧。左右根据头部坐标和主光方向决定。遇到左右重叠 UV 或脸部岛不在预期镜像位置，先确认 UV 适配方式，再绘阈值。SDF 使用 `Default` 纹理类型，B 是一路局部方向数据。测试时每次只改阈值、B 或头部朝向中的一项。 [SDF 采样和方向解码参考](../../ZMD_URP/Runtime/Shaders/EndfieldIllumination.hlsl)

在材质的 **Face** 区开启 **Face SDF** 并指定贴图。给角色添加 `SkinFaceFrame`，把 **Head** 指向头骨、把脸部 Renderer 加到 **Target Renderers**，按骨骼轴向调整 **Local Forward** 和 **Local Up**。**Blend With Geometry** 从 0 到 1，1 使用几何明暗。缺有效头部参考系时自动回退。头部坐标使用 Renderer 的 Material Property Block，测批处理时应分别记录脸和身体。

## Ho Tension 目标贴图

![基础底色、拉伸色、挤压法线、AO 与薄度通道示例](Images/surface-map-examples.png)

[基础底色](Images/tension-base-color.png) · [拉伸目标底色](Images/tension-stretch-color.png) · [挤压目标法线](Images/tension-compression-normal.png)

1. 从同一张 UV0 底色或切线法线复制一份。针对拉伸与挤压各自制作需要的颜色或法线。每一路的两张图使用相同的 UV 布局和缩放偏移。
2. 制作目标色时仅修改受影响区域。示例给关节中心略加暖色，边缘保留基础底色。画出要混合到的完整颜色，作用范围和强度由 Tension 响应控制。
3. 制作目标法线时，保留基础法线已有的细节，在关节弯曲处加入柔和皱褶。基础法线为空时可从近似 `(128,128,255)` 起步。示例的挤压法线用 `Normal map` 类型导入后，可以用侧光检查褶皱方向。
4. 将原姿势、明显拉伸和明显挤压各留一帧。先只加一张目标图，确认方向正确后再加第二路。颜色槽或法线槽留空时，该项沿用基础表面。 [Ho GeometryData 与张力贴图约定](../../../lilToon-URP-Extensions/Documentation~/Ho-GeometryData.md)

使用 Ho 渲染时，在 Renderer Data 添加 `HoGeometryDataRendererFeature`，给目标 `SkinnedMeshRenderer` 添加 `HoGeometryDataTension` 并准备参考状态。在材质 **Ho Integration** 打开 **Ho Tension**，按 Stretch／Compression 分别设置贴图和响应范围。需要关闭该对象的张力数据生产时停用组件。材质开关控制消费。

## AO 与 Ho SSS 薄度

| 贴图 | 怎么画 | 示例 |
| --- | --- | --- |
| AO | 白色为无遮蔽，黑色为最大遮蔽。在耳廓、鼻翼、颈部接触处留柔和暗部，转灯时检查暗部仍与模型结构一致。可先从一张全白图起步。 | [下载 AO 灰度示例](Images/ao-example.png) |
| Ho SSS 薄度权重 | 黑色为零参与，白色为最大权重。第一次可试耳缘 `0.8`、耳根 `0.3`、厚颊 `0.15`，再按 Profile 的实际效果调整。Profile 在材质中单独指定。薄度权重无物理单位。 | [下载 SSS 薄度灰度示例](Images/sss-thinness-example.png) |

需要用底图 A 保存 AO 时，先确认原文件的 A 已被保留，再显式选择该来源。首版皮肤为不透明，AO 的 A 与可见覆盖独立。SSS 首次检查用同一 Profile 对比全黑与局部亮灰，先确认薄耳和厚颊的贡献方向。 [Ho Surface Buffer 字段](../../../lilToon-URP-Extensions/Documentation~/Ho-SurfaceBuffer.md) · [Ho SSS 薄度权重实现](../../../lilToon-URP-Extensions/Runtime/SubsurfaceScattering/HoSubsurfaceScattering.shader)

Ho SSS 需要 Renderer 中的 Geometry Buffer、Object Buffer、Surface Buffer、Attribute Composite 与 Ho SSS，角色需要在 Object Buffer 登记部件。材质 **Ho Integration → Subsurface Scattering** 的 **SSS Profile ID** 对应 Ho SSS 的配置 ID。**SSS Thinness Weight** 与贴图 R、**SSS Thinness Scale** 相乘。默认权重为 0，需要 SSS 时先提到一个可见的数值再调图。需要 Ho 的角色阴影、Cast 或 RT 主光阴影时，在同面板启用 **Ho Cast Shadows** 并配置对应 Feature。
