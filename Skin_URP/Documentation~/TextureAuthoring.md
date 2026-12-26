# Skin 与 Eye · 贴图制作和通道

[材质选型与表面模式](index.md) · [Eye 光滑度](EyeSmoothness.md) · [Eye 实时 AO](EyeRealtimeAO.md)

本页提供线性数据图与颜色图的原始 PNG。脸部和关节示例使用示意 UV。主色、底层法线、烘焙 AO、覆盖、实时 AO 权重和投影遮罩共用主色的 UV0 变换。面部 SDF 与薄度使用原始 UV0。光滑度、发光和像素或世界毫米模式的描边遮罩各用独立变换。

## Unity 导入设置

| 贴图 | Texture Type | 色彩空间与导入约定 |
| --- | --- | --- |
| 底色、Tension 目标底色 | `Default` | 勾选 `sRGB (Color Texture)`，颜色放 RGB。裁切和半透明的覆盖范围放在 A 通道，显式保留源 A。 |
| 基础法线、Tension 目标法线 | `Normal map` | 使用已烘好的切线空间法线图，关闭 `Create from Grayscale`。凹凸方向接反时，用固定侧光检查 `Flip Green Channel`。 |
| 阴影 Ramp | `Default` | 关闭 sRGB。`Alpha Source = Input Texture Alpha`，关闭 `Alpha Is Transparency`。先用 `Clamp`、`Bilinear`、无 Mip Maps、`Compression = None`，Max Size 至少等于原图长边。 |
| 脸部 SDF | `Default` | 导出 RGB PNG，关闭 sRGB，设置 `Alpha Source = None`。使用 `Clamp`、`Bilinear`、无 Mip Maps、`Compression = None`，Max Size 至少等于原图长边。 |
| 独立 AO、Ho SSS 薄度 | `Default` | 关闭 sRGB。保存为灰度图或把灰度写在 R。首次检查使用无压缩，确认采样方向后再评估压缩。 |
| Eye 覆盖图、Skin 描边遮罩 | `Default` | 关闭 sRGB，首次检查使用无压缩。Eye 用 R，Skin 描边用 R、G。关闭 `Alpha Is Transparency`。 |

把数据贴图的通道作为单独的灰度层编辑，按表中的通道用途导出 PNG。对使用 A 的数据图，导出后检查 A 为零的 texel 是否仍保有原来的 RGB。`Alpha Is Transparency` 会扩展颜色，数据图应关闭这个选项。非二次幂贴图需要保留原像素布局时，把 `Non Power of 2` 设为 `None`。 [Unity Default 导入设置](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/textures/textures-reference/texture-type-default) · [Unity Normal Map 导入](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/built-in/shader-built-in-configure-properties/standard-shader-texture-maps/material-parameter-normal-map/import)

## 覆盖与裁切

![原创眼部覆盖 R 通道示例](Images/eye-coverage-example.png)

[下载 256×128 Eye 覆盖示例](Images/eye-coverage-example.png)。白色是完全覆盖，黑色是空白，灰色是软边。示例把灰度复制到 RGB 便于查看，Shader 读取 R。

`_AlphaSource = 0` 时，覆盖为 `_BaseMap.a × _BaseColor.a`。选择独立覆盖图时使用 `_CoverageMap.r × _BaseColor.a`。两种输入都沿用 `_BaseMap_ST`。

**Stylized** 默认不透明，启用 `_AlphaClip` 后按 `_Cutoff` 二值裁切。Forward、Shadow、Depth、DepthNormals、Ho 数据和倒壳共用裁切结果。**Eye** 的表面模式另提供以下选择。

| Eye 表面 | 覆盖与渲染 |
| --- | --- |
| Opaque | 眼球或眼白等全覆盖表面。忽略覆盖图 |
| Cutout | 硬边眉睫和眼片。`_Cutoff` 默认 0.5。可选 Alpha to Coverage，仅在 MSAA 目标上改善前向裁切边缘 |
| Transparent | 半透明眼部叠层。正常绘制底图 RGB，着色后由 Shader 预乘。Alpha Floor 默认 0.001，实际阈值不低于 0.0001。Transparent Depth Write 默认关 |

Eye 的捕获合成权重和表面覆盖独立，见[透明与捕获](index.md)。

## 三阶阴影与投影遮罩

Skin 与 Eye 都有 Native、ThreeBand 两种阴影模式，开启 Shadow 后生效。Skin 的 Lighting Model 另控制几何明暗与面部 SDF。三阶模式按灯计算颜色、分界、柔化、法线影响和投影接收。亮暗过渡由各阶参数直接计算。

![左黑、中灰、右白的投影接收遮罩示例](Images/cast-shadow-mask-example.png)

[投影接收遮罩原图](Images/cast-shadow-mask-example.png)　`_ShadowReceiveMask` 使用线性 R，白色保留投影、黑色跳过、灰色按比例接收。ThreeBand 下此图与每阶接收量共同作用。Skin Native 的 `_ReceiveCastShadows` 决定主灯 Ramp 是否引入投影。

**Strength Mask** 也读取线性 R，决定整体三阶效果权重。三张颜色图 RGB 调色，A 控制对主色的替换量。第二、三阶颜色属性 A 控制整阶强度。AO Influence 可让材质与实时 AO 改变阴影分界。

### Skin 原生 Ramp

`_RampMap` 沿横向光照等级在 `y = 0.5` 采样，线性钳制、LOD 0。按 `lerp(_ShadowTint.rgb × ramp.rgb, 1, saturate(ramp.a × shadow))` 混合。未绑定贴图时 RGB 取白，A 使用 `smoothstep(0.36, 0.68, grade)`。Eye 的原生模式没有此贴图入口。[Skin 主灯实现](../Runtime/Shaders/SkinForward.hlsl)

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

**Shadow → Lighting Model = SDF**，`_FaceSdfMap` 绑定线性 RGB。配套 [`SkinFaceFrame`](../Runtime/SkinFaceFrame.cs) 以 Head、Local Forward、Local Up 定义头部坐标系，向 Target Renderers 的 MaterialPropertyBlock 写入方向。骨骼转动时明暗分界应跟随头部，单测批处理时应分开记录身体与脸部。

![原创脸部 SDF 的 R、G、B 通道和 RG 均值示意](Images/face-sdf-channels.png)

[下载 512×512 RGB 脸部 SDF 示例](Images/face-sdf-example.png)

| 通道 | 手工制作方式 | 检查方法 |
| --- | --- | --- |
| R、G | 在 UV 上画一张灰度阈值图，先用同一张图填 R 和 G。沿着鼻梁、两颊和下颌安排连续的明暗过渡。需要进一步塑形时再拆开画两张。着色用两者平均值，下载示例用两条不同的等值线展示这一做法。 | 从头部正前、左侧、右侧和背面依次照亮。观察明暗分界经过鼻子和两颊的顺序。交换 R、G 后应得到相同结果。 |
| B | 先填约 `0.5`，8 位 PNG 可填 128，作为接近头部前向的中性值。需要鼻侧或颊部方向偏转时，从 `112–144` 试起。参考解码中，高于中性值朝主光所在侧偏，低于中性值朝相反侧偏。 | 打开间接照明或加入一盏逐像素附加光后检查方向。几何混合设成全几何时，B 的变化应消失。示例为便于观察加大了 B 对比。 |

**左右翻转**　按主灯在头部右轴上的投影，正值采原始 U，其他值采 `1 − U`。贴图不经过主色 ST。镜像后落到另一块 UV 岛时，需要重新安排脸部 UV 或按当前映射重绘阈值。

**混合与回退**　`_FaceGeometryBlend` 为 0 时用 SDF，为 1 时用几何明暗。ThreeBand 下各阶法线权重决定几何端，分界、柔化、投影和 AO 继续作用于混合坐标。三阶附加灯按各自法线明暗计算。缺贴图、有效头部参考系或主灯在头部水平面上的有效投影时回退几何。脚本换图后同步 `SkinMaterialUtility.SyncMaterial`。[SDF 采样和方向解码](../Runtime/Shaders/SkinFace.hlsl)

## Ho Tension 目标贴图

![基础底色、拉伸色、挤压法线、AO 与薄度通道示例](Images/surface-map-examples.png)

[基础底色](Images/tension-base-color.png) · [拉伸目标底色](Images/tension-stretch-color.png) · [挤压目标法线](Images/tension-compression-normal.png)

Ho GeometryData 的 `HoGeometryDataRendererFeature` 和 `HoGeometryDataTension` 为目标 SkinnedMeshRenderer 提供参考姿态与当前姿态的变化。材质 Tension 开关仅控制消费，属性拼写为 `_HoTesionEnabled`。

- **Stretch / Compression** 各准备完整的目标底色、目标切线法线，保持同一路的 UV 布局与缩放偏移一致。未指派的项沿用基础表面。两路响应范围默认均为 0.02–0.2。
- 底色示例只给关节中心加暖色，边缘保留原色。目标法线保留原有细节，弯曲处增加褶皱。基础法线为空时可从 `(128,128,255)` 起步，按 Normal map 导入。
- 对照静止、拉伸与压缩三帧，分别查看两路颜色和法线。若静置仍有偏移，先核对参考状态与响应区间。[皮肤张力取样](../Runtime/Shaders/SkinHoTension.hlsl)

## Skin 描边遮罩

![原创描边遮罩，绿色区域削弱宽度、红色区域削弱深度偏移](Images/skin-outline-mask-example.png)

[下载 256×128 Skin 描边 RG 示例](Images/skin-outline-mask-example.png)。示例 B 为 0、A 为 255，R 和 G 都覆盖 0–255。

开启 `_OutlineEnabled`，按 `_OutlineWidthMode` 选择宽度空间。

| 模式 | 宽度 | 遮罩和方向 |
| --- | --- | --- |
| 0 · Pixels | `_OutlineWidth` 按目标像素 | 独立 ST 的 `_OutlineMask`，`_OutlineNormalSource` 控制方向 |
| 1 · Millimeters | `_OutlineWidthMillimeters` 按世界毫米 | 同 Pixels，投影宽度随距离变化 |
| 2 · Local Millimeters | `_OutlineWidth × 0.001` 在物体空间扩张，再应用模型变换 | `_OutlineWidthMask`、`_OutlineZBiasMask` 各读 R，沿用主色 ST。方向与宽度由 `_OutlineVertexR2Width` 指定 |

**像素与世界毫米**　宽度遮罩 R 控宽度，G 乘带符号的 `_OutlineDepthBias`。正毫米推远，负毫米拉近。`_OutlineMaskStrength` 默认 0，提高到 1 后完全采用贴图。方向可选网格法线、第三组 UV（`TEXCOORD2`，有符号切线空间 XY）或 Ho GeometryData。未写入的 UV 值 `(0,0)` 对应网格法线。

**局部毫米**　Object Outline Correction 可选 0 网格法线、1 顶点 R 乘宽度、2 顶点 RGB 解码切线空间方向并以 A 乘宽度、3 GeometryData。`_OutlineFixWidth` 控制近距补偿，`_OutlineZBias` 控制视线偏移。只有启用 `_OutlineDeleteMesh` 才会裁切插值后近零宽度片元。迁移按 `width × 0.01` 计的局部旧值时，同等模型缩放下初值乘 10。

**色彩与数据**　`_OutlineColorMap` 用独立 ST，RGB 乘描边色及可选主色影响，A 不控制覆盖。壳裁切跟随 Skin 表面。Ho GeometryData 的无效槽回退需要 Entries 和 Values 缓冲仍有绑定，D3D12 完全缺少资源时可能跳过绘制。[Skin 描边采样与投影](../Runtime/Shaders/SkinOutline.hlsl)

## AO 与 Ho SSS 薄度

| 贴图 | 权重 | 示例 |
| --- | --- | --- |
| AO | 白色为无遮蔽，黑色为最大遮蔽。在耳廓、鼻翼、颈部接触处留柔和暗部，转灯时检查暗部仍与模型结构一致。可先从一张全白图起步。 | [下载 AO 灰度示例](Images/ao-example.png) |
| Ho SSS 薄度权重 | 黑色为零参与，白色为最大权重。可试耳缘 `0.8`、耳根 `0.3`、厚颊 `0.15`，再按 Profile 的实际效果调整。Profile 在材质中单独指定。薄度权重无物理单位。 | [下载 SSS 薄度灰度示例](Images/sss-thinness-example.png) |

烘焙 AO 读取独立线性贴图 R，底图 A 留给裁切。实时权重和来源组合见 [Eye 实时 AO](EyeRealtimeAO.md)。[Skin 材质写入](../Runtime/Shaders/SkinHoBuffers.hlsl)将 `saturate(_HoSurfaceThickness × _SSSThicknessMap.r × _HoSSSThicknessScale)` 写入材质数据 B。初始权重 `_HoSurfaceThickness` 为 0，调图前先提高该值。

Ho SSS 使用 Geometry、Object、Surface、Attribute Composite 和 Ho SSS。角色部件需登记，`_HoSSSProfileId` 对应散射配置 ID。使用同一 Profile 对比全黑图与局部亮灰图，核对薄耳和厚颊的响应。[Ho 渲染扩展](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/README.md)

## 光滑度与自发光

Skin 和 Eye 共用[独立 R 光滑度](EyeSmoothness.md)约定。`_UseEmission` 启用发光，`_EmissionMap` 使用原始 UV0 与独立 ST。令 `e = map × _EmissionColor`，辐射量为 `e.rgb × e.a × lerp(1, evaluatedAlbedo, _EmissionMainStrength)`。贴图 A 和颜色 A 都是权重。该项加在光照与 AO 之后，随后参与场景雾。Eye 透明在完整着色后预乘。Ho Surface 的 emission RGB 使用相同辐射值，A 为 1 表示有效写入。

主色是普通颜色属性，Unity 在线性工程中处理 RGB 转换。HDR 发光色已表示线性辐射量。需要转换独立混合遮罩时，仅在静态输入、UV 与 ST 可合并且无相关动画或脚本覆盖时，将遮罩 RGBA 逐通道乘入发光图。非 UV0、动态遮罩或非加法混合需要另行处理。
