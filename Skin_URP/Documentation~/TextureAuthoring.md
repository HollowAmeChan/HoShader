# Skin_URP 贴图制作指南

从一张底色图开始准备不透明的 **HoShader/Skin URP** 材质。法线和 AO 按模型需要添加，阴影可用 Ramp 预设。眼球、眉睫和带软边的眼部叠层使用同包的 **HoShader/Eye URP**，根据实际覆盖选择表面模式。

本页的 PNG 都是原创制作示例，可以下载查看原始通道。脸和关节使用示意 UV，给自己的角色制作时要换成该模型的 UV。

## 第一次配置材质

1. [从磁盘安装 Skin_URP](../README.md)，新建材质并选择 **HoShader/Skin URP**。
2. 在 **Main Color** 指定 **Base Map**，在 **Surface Inputs** 指定 **Normal Map** 和 **Smoothness**。底图的 Tiling／Offset 同时应用于基础法线和 AO。在 **Ambient Occlusion** 选择独立 AO 图的 R 或底图的 A。
3. 在 **Shadow Response** 选 **Neutral** 或 **Warm** 作为 Ramp 起点，用 **Shadow Tint** 调暗部综合色。清空 **Shadow Ramp** 时使用内置解析过渡。**Skin Specular** 的 **Dielectric F0 Weight** 同时影响直接高光和环境反射，**Direct Specular Strength** 单独调整直射高光。

## Unity 导入设置

| 贴图 | Texture Type | 色彩空间与导入约定 |
| --- | --- | --- |
| 底色、Tension 目标底色 | `Default` | 勾选 `sRGB (Color Texture)`，颜色放 RGB。底色 A 如用于 AO，显式保留源 A，关闭 `Alpha Is Transparency`。 |
| 基础法线、Tension 目标法线 | `Normal map` | 使用已烘好的切线空间法线图，关闭 `Create from Grayscale`。凹凸方向接反时，用固定侧光检查 `Flip Green Channel`。 |
| 阴影 Ramp | `Default` | 关闭 sRGB。`Alpha Source = Input Texture Alpha`，关闭 `Alpha Is Transparency`。先用 `Clamp`、`Bilinear`、无 Mip Maps、`Compression = None`，Max Size 至少等于原图长边。 |
| 脸部 SDF | `Default` | 导出 RGB PNG，关闭 sRGB，设置 `Alpha Source = None`。使用 `Clamp`、`Bilinear`、无 Mip Maps、`Compression = None`，Max Size 至少等于原图长边。 |
| 独立 AO、Ho SSS 薄度 | `Default` | 关闭 sRGB。保存为灰度图或把灰度写在 R。首次检查使用无压缩，确认采样方向后再评估压缩。 |
| Eye 覆盖图、Skin 描边遮罩 | `Default` | 关闭 sRGB，首次检查使用无压缩。Eye 用 R，Skin 描边用 R、G。关闭 `Alpha Is Transparency`。 |

把数据贴图的通道作为单独的灰度层编辑，按表中的通道用途导出 PNG。对使用 A 的数据图，导出后检查 A 为零的 texel 是否仍保有原来的 RGB。`Alpha Is Transparency` 会扩展颜色，数据图应关闭这个选项。非二次幂贴图需要保留原像素布局时，把 `Non Power of 2` 设为 `None`。 [Unity Default 导入设置](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/textures/textures-reference/texture-type-default) · [Unity Normal Map 导入](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/built-in/shader-built-in-configure-properties/standard-shader-texture-maps/material-parameter-normal-map/import)

## Eye 覆盖贴图

![原创眼部覆盖 R 通道示例](Images/eye-coverage-example.png)

[下载 256×128 Eye 覆盖示例](Images/eye-coverage-example.png)。白色是完全覆盖，黑色是空白，灰色是软边。示例把灰度复制到 RGB 便于查看，Shader 读取 R。

在模型 UV0 上从黑底开始，画出睫毛、眉毛或眼妆的可见范围，再沿轮廓留出窄灰边。把图放入 **HoShader/Eye URP → Main Color → Coverage Map (R)**。它跟随 **Base Map** 的 Tiling／Offset，覆盖值为 `Coverage Map.R × Base Color.a`。如果 AO 选择 **Base Map Alpha**，底图 A 仍单独保存 AO。

| 表面模式 | 用法 |
| --- | --- |
| **Opaque** | 适用于全覆盖的眼球或眼白，覆盖图在此模式下闲置。 |
| **Cutout** | 适用于硬边眉睫和眼片。先用默认 **Alpha Cutoff** `0.5`，确有边缘锯齿时，再在开启 MSAA 的相机上尝试 **Alpha to Coverage**。此选项默认关闭，只影响前向裁切边缘。 |
| **Transparent** | 适用于半透明眼部叠层。Shader 根据保留下来的覆盖值输出预乘颜色，底图 RGB 照常制作。**Transparent Alpha Floor** 默认 `0.001`，用于剔除低覆盖片元。**Transparent Depth Write** 默认关闭，确有叠层深度排序需求时开启，并与头、眼球和前发一起检查。 |

可见倒壳描边由不透明 Skin 材质提供。Eye 的覆盖贴图用于眼部表面。

角色使用 Ho Eye 捕获时，可在 **Ho Integration** 设置 **Eye Capture Opacity** 来调捕获合成权重。覆盖贴图仍决定捕获中哪些区域被裁掉。Ho Face 捕获对通过裁切的区域使用完全覆盖。

## 阴影模式

在 Skin 的 **阴影响应** 组，**光照模型** 决定主光的明暗等级来自表面法线还是面部 SDF。**阴影模式** 决定如何把该等级转成颜色。默认的 **原生** 模式使用阴影 Ramp，**三段** 模式提供三段的颜色、贴图、分界、过渡、法线权重和投影接收。两种模式都可以搭配面部 SDF。Eye 的原生模式使用解析阴影。

在 Skin 的 **阴影响应 → 接收投影** 控制投影是否进入漫反射。Native 下只控制主光 Ramp。ThreeBand 下，主光和附加灯逐灯计算三段，遮罩与各段的 **Shadow Reception** 相乘。Skin 和 Eye 的 **投影接收遮罩（R）** 都使用主色贴图的 UV0 和 Tiling／Offset。关闭 sRGB。白色保留接收、黑色跳过接收、灰色按比例接收，留空按白色处理。

![左黑、中灰、右白的投影接收遮罩示例](Images/cast-shadow-mask-example.png)

[下载投影接收遮罩示例](Images/cast-shadow-mask-example.png)。可先把图临时贴到平面上照一次主光投影，对照左右两端确认通道方向。

**Shadow Strength Mask (R)** 也可从这张灰度示例开始。白色保留三段效果，黑色减去效果。三张分段颜色图使用 RGB 调色、A 控制该图替换主色的程度。第二、三段独立色块的 A 控制整段参与程度。**AO Shadow Influence** 调整材质 AO 与 Ho 实时 AO 推动阴影分界的幅度。

### Skin 原生 Ramp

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

在本地研究工作区，可以打开 `D:/ZMD_unpack/work/skin_urp_authoring/ZmdFaceSdfReference.md` 对照终末地原图和各通道。Skin 材质使用线性 RGB，下面的原创图可用于试画和检查导入。

![原创脸部 SDF 的 R、G、B 通道和 RG 均值示意](Images/face-sdf-channels.png)

[下载 512×512 RGB 脸部 SDF 示例](Images/face-sdf-example.png)

| 通道 | 手工制作方式 | 检查方法 |
| --- | --- | --- |
| R、G | 在 UV 上画一张灰度阈值图，先用同一张图填 R 和 G。沿着鼻梁、两颊和下颌安排连续的明暗过渡。需要进一步塑形时再拆开画两张。着色用两者平均值，下载示例用两条不同的等值线展示这一做法。 | 从头部正前、左侧、右侧和背面依次照亮。观察明暗分界经过鼻子和两颊的顺序。交换 R、G 后应得到相同结果。 |
| B | 先填约 `0.5`，8 位 PNG 可填 128，作为接近头部前向的中性值。需要鼻侧或颊部方向偏转时，从 `112–144` 试起。参考解码中，高于中性值朝主光所在侧偏，低于中性值朝相反侧偏。 | 打开间接照明或加入一盏逐像素附加光后检查方向。几何混合设成全几何时，B 的变化应消失。示例为便于观察加大了 B 对比。 |

先在模型上用 UV 棋盘标出头部左右，确认 `U → 1 − U` 能访问预期一侧。左右根据头部坐标和主光方向决定。遇到左右重叠 UV 或脸部岛不在预期镜像位置，先确认 UV 适配方式，再绘阈值。SDF 使用 `Default` 纹理类型，B 是一路局部方向数据。测试时每次只改阈值、B 或头部朝向中的一项。 [SDF 采样和方向解码参考](../../ZMD_URP/Runtime/Shaders/EndfieldIllumination.hlsl)

开启 **阴影响应**，将 **光照模型** 设为 **面部 SDF**，再指定贴图。给角色添加 `SkinFaceFrame`，把 **Head** 指向头骨、把脸部 Renderer 加到 **Target Renderers**，按骨骼轴向调整 **Local Forward** 和 **Local Up**。**与几何阴影混合** 为 0 时主光采用 SDF，为 1 时采用几何明暗。在三段模式下，各段的法线权重决定各自的几何端，分界、柔化、投影和 AO 继续作用于混合后的坐标。三段附加灯使用其各自的法线明暗。缺贴图、有效头部参考系或光线在头部水平面上的投影时，自动使用几何明暗。头部坐标使用 Renderer 的 Material Property Block，测批处理时应分别记录脸和身体。

## Ho Tension 目标贴图

![基础底色、拉伸色、挤压法线、AO 与薄度通道示例](Images/surface-map-examples.png)

[基础底色](Images/tension-base-color.png) · [拉伸目标底色](Images/tension-stretch-color.png) · [挤压目标法线](Images/tension-compression-normal.png)

1. 从同一张 UV0 底色或切线法线复制一份。针对拉伸与挤压各自制作需要的颜色或法线。每一路的两张图使用相同的 UV 布局和缩放偏移。
2. 制作目标色时仅修改受影响区域。示例给关节中心略加暖色，边缘保留基础底色。画出要混合到的完整颜色，作用范围和强度由 Tension 响应控制。
3. 制作目标法线时，保留基础法线已有的细节，在关节弯曲处加入柔和皱褶。基础法线为空时可从近似 `(128,128,255)` 起步。示例的挤压法线用 `Normal map` 类型导入后，可以用侧光检查褶皱方向。
4. 将原姿势、明显拉伸和明显挤压各留一帧。先只加一张目标图，确认方向正确后再加第二路。颜色槽或法线槽留空时，该项沿用基础表面。 [Ho GeometryData 与张力贴图约定](../../../lilToon-URP-Extensions/Documentation~/Ho-GeometryData.md)

使用 Ho 渲染时，在 Renderer Data 添加 `HoGeometryDataRendererFeature`，给目标 `SkinnedMeshRenderer` 添加 `HoGeometryDataTension` 并准备参考状态。在材质 **Tension** 打开 **Enable Ho Tension**，按 Stretch／Compression 分别设置贴图和响应范围。需要关闭该对象的张力数据生产时停用组件。材质开关控制消费。

## Skin 描边遮罩

![原创描边遮罩，绿色区域削弱宽度、红色区域削弱深度偏移](Images/skin-outline-mask-example.png)

[下载 256×128 Skin 描边 RG 示例](Images/skin-outline-mask-example.png)。示例 B 为 0、A 为 255，R 和 G 都覆盖 0–255。

1. 按皮肤 UV0 分别画两张线性灰度图。从白色起步，沿需要减细的轮廓压低 R，在需要减弱壳面深度偏移的区域压低 G。合成时保持归一化范围 `0–1`，填入 **Outline → Width and Depth Mask (RG)**，用该贴图自己的 Tiling／Offset 对齐 UV。
2. 打开 **Enable Outline** 并先试 **Width (px)** `2` 或 **Width (mm)** `2`。R 乘所选单位的宽度，G 乘带符号的 **Depth Bias (mm)**。偏移正值推远壳面，负值拉近壳面。G 只控制倍率，`0.5` 表示保留一半偏移。遮罩强度为 `0` 时沿用全白倍率，为 `1` 时完全使用图中数据。
3. **Normal Source** 默认用 **Mesh Normal**。有烘好的平滑方向时可选 **UV2 Smooth Normal**，从 `TEXCOORD2` 读切线空间有符号 XY。也可以选 **Ho GeometryData**，从已绑定的描边数据读方向及宽度权重。缺失有效切线或 Ho 数据时回到网格法线，未写入的 UV2 值 `(0,0)` 也对应网格法线。

固定参考相机对照脸颊、下颌和遮挡边缘。屏幕像素宽度在缩放时保持目标像素数，世界米宽度随投影改变。

旧物体描边可显式选择 **Object Units (x0.01)**。此时 `_OutlineWidth` 的保存值每单位代表 `0.01` 物体单位，沿物体法线扩张后再变换到世界；不要把旧数值当作米或固定像素。此模式单独使用主色 UV 的宽度 R／偏移 R 图、相机近距因子、顶点 R 宽度或 RGB 方向＋A 宽度，以及 GeometryData。像素／米模式原有的 RG 遮罩、视深偏移和 Normal Source 保持各自语义。零宽壳可显式裁切；未裁切且存在物体视线偏移时仍能形成壳面。

**Outline Color Map (RGB)** 使用自己的 Tiling／Offset，并与描边颜色及可选主色影响相乘，默认白图。A 不控制覆盖；Skin 的覆盖仍由独立 Coverage R 定义。采用原生无光照壳着色，旧描边受光／阴影混合属于明确的新模型差异。

GeometryData 是显式 Ho 接口模式。无有效条目的回退要求接口仍绑定中性 Entries／Values SRV；D3D12 对完全未绑定 SRV 的变体会在执行 Shader 分支前跳过 draw。独立普通材质用默认 Mesh Normal；启用 Ho 数据来源时由 Ho Feature 绑定接口资源。[Skin 描边采样与投影](../Runtime/Shaders/SkinOutline.hlsl)

## AO 与 Ho SSS 薄度

| 贴图 | 怎么画 | 示例 |
| --- | --- | --- |
| AO | 白色为无遮蔽，黑色为最大遮蔽。在耳廓、鼻翼、颈部接触处留柔和暗部，转灯时检查暗部仍与模型结构一致。可先从一张全白图起步。 | [下载 AO 灰度示例](Images/ao-example.png) |
| Ho SSS 薄度权重 | 黑色为零参与，白色为最大权重。第一次可试耳缘 `0.8`、耳根 `0.3`、厚颊 `0.15`，再按 Profile 的实际效果调整。Profile 在材质中单独指定。薄度权重无物理单位。 | [下载 SSS 薄度灰度示例](Images/sss-thinness-example.png) |

需要用底图 A 保存 AO 时，先确认原文件的 A 已被保留，再显式选择该来源。首版皮肤为不透明，AO 的 A 与可见覆盖独立。SSS 首次检查用同一 Profile 对比全黑与局部亮灰，先确认薄耳和厚颊的贡献方向。 [Ho Surface Buffer 字段](../../../lilToon-URP-Extensions/Documentation~/Ho-SurfaceBuffer.md) · [Ho SSS 薄度权重实现](../../../lilToon-URP-Extensions/Runtime/SubsurfaceScattering/HoSubsurfaceScattering.shader)

Ho SSS 需要 Renderer 中的 Geometry Buffer、Object Buffer、Surface Buffer、Attribute Composite 与 Ho SSS，角色需要在 Object Buffer 登记部件。材质 **Ho Integration → Subsurface Scattering** 的 **SSS Profile ID** 对应 Ho SSS 的配置 ID。**SSS Thinness Weight** 与贴图 R、**SSS Thinness Scale** 相乘。默认权重为 0，需要 SSS 时先提到一个可见的数值再调图。阴影由 Renderer 上的 **Ho Shadows** 提供。材质的 **Cast Scope** 选 Main 时接收主方向光和角色局部阴影。选 Full 还可接收匹配的附加灯投影，并在镜头专用 Renderer 和 RT Shadow Volume 都开启时接收合格的 RT 阴影。


## 裁切、光滑度贴图与自发光

Skin 默认仍为不透明，光滑度无图默认 0.42，自发光关闭。启用 `_AlphaClip` 后，线性 `_CoverageMap.r * _BaseColor.a` 在 Forward、Shadow、Depth、DepthNormals、所有 Ho 通道和倒壳中共同裁切。Coverage 共享 BaseMap 的 UV0/ST；BaseMap A 仍可独立存放 AO。`SkinMaterialUtility.SyncMaterial` 是脚本赋值后的公共同步入口，负责裁切关键字、RenderType、默认渲染队列及贴图指派标记；原有自定义队列保留。

Skin `_SmoothnessMap` 为线性 R，使用独立原始 UV0/ST。指定贴图时使用 `saturate(R * _SmoothnessMapScale)`，倍率默认 1；清空贴图恢复 `_Smoothness` 标量，原标量值不会被改写。迁移 lilToon 时，有图把旧 `_Smoothness` 复制到新贴图倍率（包括旧值 0），无图复制标量。旧的主色 ST 与贴图 ST 串联，需要合成为新贴图 ST：`newScale = mainScale * mapScale`、`newOffset = mainOffset * mapScale + mapOffset`。Hiro Body、WTD Head/HeadAddons、Alue FACE1/FACE_2p 使用此路径。

Skin 与 Eye 的自发光共用语义、独立实现。`_UseEmission` 开关；`_EmissionMap` 使用独立原始 UV0/ST；`_EmissionColor.rgb` 为 HDR 辐射颜色，贴图 A 和颜色 A 都是权重。设 `e = map * color`，最终为 `e.rgb * e.a * lerp(1, evaluatedAlbedo, _EmissionMainStrength)`。自发光在光照、AO 倍率之外相加，随后参与雾；Ho 表面 emission RGB 为同一辐射值，A=1 表示有效写入。Eye 透明仍在完整着色后进行预乘。不要用黑色的颜色 Alpha 意外清掉发光，例如 Hiro Eye 旧颜色 A=0 应保留零发光。

迁移审计中的 11 个已启用发光源均为 UV0、无滚动/闪烁/渐变、Add 模式，旧 Blend=1。NGT Eye/Face 与其重复项、EyeBlue、Hiro Eye/Eyebrow 可直接复制发光 RGBA、颜色及 ST。Alue CLOTHES（由 Cloth 消费）及 FACE1/FACE_2p 还有独立 blend mask，应把旧 mask 的 **RGBA** 逐通道乘入新 RGBA 贴图；FACE1/FACE_2p 的 `_EmissionMainStrength=0.25` 保持为运行时参数，不能把当前底色烘焙进图。只有确认输入静态、UV/ST 可合成且没有相关动画曲线、脚本覆盖后才允许此 mask 烘焙；不满足条件必须标明 bake-required/unsupported。新模块不提供 UV1/2/3、非加法混合、独立动态遮罩、闪烁/滚动/渐变；不能静默丢弃这些语义。

Skin 裁切为二值阈值，不提供旧 `_AlphaToMask` 的 MSAA 边缘平滑。Skin/Eye 的 BaseColor 是普通颜色属性，在线性工程中由 Unity 将保存的 RGB 转为线性；HDR EmissionColor 已是线性辐射值。迁移或 RT 镜像不要将二者不加区分地重复转换。
