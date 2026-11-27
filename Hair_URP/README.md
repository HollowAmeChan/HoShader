# HoShader Hair URP

面向 Ho 渲染体系的独立头发材质包，使用 Unity 6.3 和 URP 17.3.0。

材质面板使用本仓 LWGUI fork，当前验证版本为 1.41.6。开发时通过 Package Manager 的 **Install package from disk** 选择 `LWGUI/package.json`；工程只需安装一份。未安装或版本不在 `[1.41.6,2.0.0)` 时，回退到 Unity 原生平铺属性，材质状态校验继续工作。有 ST 的贴图保留原生纹理与 ST 控件；无 ST 的贴图可使用 LWGUI 的 Tex 同行附属参数。


## 安装与材质

在 Package Manager 选择 **Install package from disk**，指向本目录的 `package.json`。创建材质并选择 `Ho/Hair/URP/Hair`，在 Surface 选择 **Opaque**、**Cutout** 或 **Transparent**。裁切从主色图 A 取覆盖。半透明在此基础上乘 Opacity，并提供独立的投影阴影与 Ho 前表面覆盖开关。

在 PBR 中选发丝轴，默认 V。一张标准法线用于漫反射和高光，高光的法线细节可独立减弱。独立模式可直接设置发丝方向、局部偏移和次瓣遮罩。打包模式使用 Linear RGBA 图，RG 为有符号 U／V 方向，B 为局部偏移，A 为次瓣权重。方向中灰回退选定轴，偏移中灰保持材质原值，次瓣遮罩白色保持材质强度。

在 **PBR → 切线基底修正（Tangent Basis Correction）** 中启用修正，默认关闭。修正图使用网格原始 UV0，Shader 固定 Point Clamp 和 mip 0。将它作为线性 Default RGB 数据导入，关闭 sRGB、压缩、尺寸缩放和 mipmap。PNG 带 Alpha 时也关闭 Alpha Is Transparency。UV 岛用自身数据扩边，拆开需要不同修正的重叠 UV。

RG 将 `cos θ`、`sin θ` 从 `[-1,1]` 编码到 `[0,1]`，解码后平方长度须在 `[0.98,1.02]` 内再归一化。切线在原始切线基内旋转后，B ≤ 0.02 翻转手性，B ≥ 0.98 保留手性。一张 UNorm8 修正图可用 RGB `(255, 127, 255)` 或 `(255, 128, 255)` 表示精确的零旋转和原手性。纯白、纯黑或其他无效像素回退网格原切线基。

网格需带有与烘焙参考一致的 UV0 和切线。Shader 只能检查实际收到的切线值，验证发片时应同时确认导入网格带有 `TANGENT` 顶点属性。

法线贴图与发丝方向共用修正后的切线框架。Forward、Ho OIT 和 MatCap 使用由此重建的着色法线，DepthNormals、Ho Geometry 与 Ho Surface 的着色法线写入也走同一路径。 [复测入口](Tests~/README.md)

在 **高光（Specular）** 中设置 **Primary Highlight Mask (R)**，两种 PBR 输入模式均可使用。它读取线性 R 通道，使用 UV0 和独立的平铺与偏移。默认白色保留主瓣强度，黑色只去除主瓣。次瓣沿用自己的遮罩，被主瓣压低的重合区域可能重新显出次瓣。

Shadow Response 使用原 lilToon 的三阶颜色、分界、柔化、独立法线影响和接收阴影参数；不再采样 Ramp 或隐藏的迁移权重。关闭时使用 Lambert 直接漫反射，保留 SH 环境光和头发高光。Lighting 的阴影接收强度先控制全局可见度，再由各阶接收参数控制漫反射；高光沿用自身路径。AO、MatCap、普通 Rim 及 Ho Rim 接收保留各自作用。

环境照明、高光、MatCap、边缘光和描边可在折叠标题直接开关；AO 额外压暗与 Ho 边缘光接收各有独立开关。新增开关默认启用，保留既有材质的强度、颜色和描边宽度，原本为零的贡献仍为零。关闭和重新开启不会重置参数，也不增加 Shader keyword。PBR 与基础照明设置保持常开，AO 来源独立影响阴影等级。

描边开关同时控制颜色倒壳与 Ho 轮廓附件，在 HLSL 中响应材质或 MaterialPropertyBlock 动画；编辑器不会将其烘成 pass 禁用状态。

## 发束和发片

有厚度的发束可开启 Hair Outline，宽度默认按当前渲染目标像素设置；迁移旧描边可显式选择物体空间，保留宽度原值及近距补偿。宽度／深度 Mask 共用主色 UV，R 控宽度，G 控深度偏移。启用 Smooth Normals 时从 UV2（第三组 UV）读取有符号切线空间 XY。裁切或半透明发片可以在 Card Line 中接一张原创 R 遮罩，只在现有覆盖范围内混合暗线，适合只由 Alpha 切出的尖端与孔隙。 [前发与刘海描边](Documentation~/FringeOutline.md) · [物体描边、GD 与 Stencil 兼容](Documentation~/OutlineCompatibility.md)

## Ho 渲染

不透明和裁切材质可写 Ho Geometry、Object、Surface、语义及轮廓数据。前发标签来自 Ho 的 Renderer 注册组件。实时 AO 和专用 Rim 由各自 Feature 提供。

半透明材质可在 Rendering 中启用 **Use Ho OIT**，需搭配支持 `HoOIT` 的 Ho Weighted OIT Feature。Feature 及当前相机的深度、层和队列兼容时启用加权累积，其余情况使用标准 Alpha Blend。自定义队列可通过材质面板编辑，或由编辑器脚本在设置后调用 `HairMaterialUtility.SyncSurfaceMode` 同步模式和队列。

[执行与验收](Documentation~/ExecutionPlan.md) · [验证记录](Documentation~/Validation.md) · [Hair 自有 benchmark](Tests~/README.md)

LWGUI is maintained in this repository: [fork, local installation and release packages](../LWGUI/FORK.md).

阴影响应使用包内 HoThreeBandShadow.hlsl 契约副本，共 28 项运行时输入。_ShadowAOInfluence 只影响阴影等级，原生 AO 输入和额外压暗保持独立。第二、三阶颜色 Alpha 是层强度；颜色贴图 Alpha 在底色与贴图颜色间混合。移除颜色 LUT、SDF/平面遮罩、柔化遮罩与采样 LOD，不新增材质关键词。顶点附加光模式在三阶开启时逐光重算，关闭时保留原生顶点照明。

MatCap 提供独立 UV0/ST 的 R 遮罩，默认为白；黑色关闭贡献，Add 与 Multiply 均保持原始输入颜色。普通及 Ho 描边支持材质或 MaterialPropertyBlock 的运行时开关与宽度动画；描边颜色参与 URP 场景雾。
