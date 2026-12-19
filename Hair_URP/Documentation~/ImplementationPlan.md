# Hair URP 实施方案

开发基线是 `com.hoshader.hair-urp` 0.1.0、Unity 6.3、URP 17.3.0。最终提供不透明、透明裁切、半透明三种模式。当前实施优先验收不透明和对应的 Ho 数据通路。

首版交付范围与通过条件见 [Hair URP 执行与验收](ExecutionPlan.md)。

## 工作边界

Hair_URP 将头发高光、方向法线、Rim 和透明收在独立包。包内独立编写 ShaderLab 和 HLSL，当前包依赖为 URP。终末地的程序与贴图用于研究输入和表现，包内 Ramp、响应图和预览发束使用原创数据。 [头发研究交接](../../docs/hair-urp/01-研究边界与终末地Rim线索.md) · [搭建终末地角色 Shader 预览环境](codex://threads/01a1d744-2c24-7513-a783-4b37b9a0720c)

## 材质面板

沿用 Effect_URP 的色条分组、紧凑贴图行和按需折叠。随着功能接入，按创作顺序扩充如下。预设修改记录 Undo，多个材质可以一起修改，同一组分的置灰状态和混合选值使用统一表现。 [Effect Inspector](../../Effect_URP/Editor/EffectShaderGUI.cs)

| 分组 | 控制项 |
| --- | --- |
| 表面 | 主色 RGB、Alpha 与裁切阈值、AO 来源与输入。Alpha 默认读取主图 A。 |
| PBR | 单张标准法线、细节强度、各向异性方向与双瓣参数。贴图来源可切换独立输入和打包输入，默认独立。 |
| HoRP | 语义权重及可选遮罩、确有下游用处的材质分类与表面数据。前发等标签由 Ho Object Buffer 的 Renderer 组件提供。 |
| 阴影与照明 | 阴影渐变预设、自定义 Ramp、阴影接收、主光与附加光强度、环境照明及 AO 压暗。 |
| MatCap 与 Rim | 单层 MatCap，普通 Rim、Ho 专用 Rim 接收各自可控。 |
| 头发描边 | 屏幕宽度、颜色、宽度／偏移遮罩、平滑法线输入及必要的深度参数。 |
| 高级渲染 | Cull、队列、适用的深度和 Stencil、实例化以及后续透明相关状态。 |

## 头发造型

### 双瓣高光

终末地的已审计 Hair 使用分离的漫反射及镜面法线。源 HN.RG 是漫反射法线，BA 是镜面法线。源 P 图的 R 控制方向混合，G 是反射率，B 是 AO，A 控制次瓣。主、次瓣分别将发丝方向沿法线偏移，以偏移方向和半向量夹角的截面响应形成高光带，主瓣可接二维 RS，次瓣受主瓣遮罩压低。Line 纹理主要调漫反射，Stroke 是独立的方向偏移输入。 [发丝高光实现](../../../HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldHair.hlsl) · [原生输入和分支审计](../../../HoShaderResearch/ZMD_URP/Documentation~/Archive/2026-11/HairCoreNativeAudit.md)

Hair_URP 先用网格 TBN 和可选方向图建立发丝方向。一张标准法线图提供基础细节，漫反射与高光分别控制细节参与度。双瓣各自调色、宽度、强度和偏移，由主瓣压低重合区次瓣。宽度在 Inspector 中映射到指数。二维 RS 和 HN 兼容输入作为后续风格扩展。

#### PBR 贴图输入

PBR 组内提供「独立贴图」和「打包贴图」，默认独立贴图。独立模式可逐项拖入已有源贴图，允许混用不同尺寸和各自的 UV 缩放／偏移。打包模式读取一张 Hair 数据图，各通道共用该图的 UV。两种模式共用下表的解码规则、法线槽和材质标量。

| 数据 | 独立贴图 | 打包通道 | 默认行为 |
| --- | --- | --- | --- |
| 面内发丝方向 | 发丝方向图 RG | RG | 使用材质选定的 U／V 轴。 |
| 局部高光偏移 | 偏移图 R | B | 0.5 为中性，解码为有符号偏移后叠加到两瓣各自的偏移。 |
| 次瓣强度 | 次瓣遮罩图 R | A | 白色为中性，乘以次瓣强度。 |

这些数据图按 Linear 导入，标准法线沿用 Unity Normal Map 导入。AO 有独立槽位，按材质选择烘焙、实时或混合。模式切换时各自保留已有的贴图引用和 UV 设置。

发丝方向在蒙皮后的切线框架中解算，校验镜像 UV 的 tangent.w、负缩放与切线退化。内置素材先明确沿发丝的 UV 轴，测试换轴与方向图校正后，高光能沿弯曲发束移动。方向纹理默认中性，网格没有可靠切线时退回普通照明。

### 阴影 Ramp 和 AO

已审计的原生 Hair／HairT Forward 按光照和视角采样 `_DiffRampMap`，源 Hair RD 为 256×1、Linear、单 mip。其 A 控明暗响应并参与遮挡门控，RGB 调色。原生 Forward 的 hair 分支排除 32³ 颜色 LUT，部分独立描边与通用预览路径另有颜色 LUT 消费。 [Forward 阴影分派](../../../HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl) · [RD 明暗门控](../../../HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldIllumination.hlsl) · [HairT 独立描边光照](../../../HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldOutlineNative.hlsl)

Hair_URP 用一条 256×1 的 Linear RGBA Ramp 表达风格化暗亮响应。Clamp、Bilinear、无 mip。U 来自映射到 0–1 的 N·L，RGB 用于底色阴影染色，A 决定直射亮区权重。主光阴影按可见度抑制直射亮区，环境照明单独加入；常规 URP 和 Ho 的接收策略使用同一个着色入口。首组预设为中性柔和、硬边、冷阴影，内置 Ramp 都以原创曲线生成。Inspector 选择预设仅替换当前 Ramp，保留其他材质参数。

AO 来源为关闭、烘焙、实时、混合。混合默认相乘。Ho 侧实时 AO 由 `_HoAOAvailable` 决定是否采样 `_HoAOTexture.r`，无数据时可见度为 1。AO 压暗独立调节色和强度，按最终可见度执行一次。用标准／Ho 阴影、两类 AO 和暗部纯色的组合对照检查重复压暗。Ho Capsule AO 当前的接收面叠色路径按自己的 Feature 工作。

### 几何描边与 Rim

终末地头发描边以 Cull Front 倒壳扩边，角色可用后蒙皮平滑法线，遮罩 R 控宽、G 控深度偏移。扩边法线服务于几何，着色及深度查询可使用未扩边位置和材质法线。具体 stencil 与透明合成因资产而异。 [Outline 几何审计](../../../HoShaderResearch/ZMD_URP/Documentation~/TechnicalAudit/01-SurfaceMaterials.md) · [Outline 几何实现](../../../HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldOutlineGeometry.hlsl)

先给有厚度的不透明发束实现按像素宽度的倒壳。把投影后的法线方向转到像素度量后归一化，再用 render target 尺寸与 clip W 换回齐次空间。可见描边和 Ho 描边法线／深度 Pass 共用位置、遮罩、偏移和覆盖计算。只有 Alpha 定义的边缘在裁切阶段单独处理，重点查看刘海尖端、额头内重叠和眉眼穿发。 [前发与刘海描边](FringeOutline.md)

普通 Rim 先用视角边缘，专用 LightRim 从现有角色特化 Feature 获取灯光和接收范围。终末地不透明 Hair 的深度门用漫反射法线 XY 在屏幕偏移后读当前相机深度。已审计 HairT 则走视角边缘。深度门在合适相机、有效深度和执行时序下作为后续可选项。 [Hair Rim 研究交接](../../docs/hair-urp/01-研究边界与终末地Rim线索.md)

## Ho Pass 契约

以 Ho Renderer Feature 的实际调度和附件为核对基准。写入端和 Forward 采样使用独立适配 HLSL，复用 Ho 的资源与编码契约。以带和不带 Ho Feature 的工程核对行为。

| LightMode 或 Pass | 头发侧责任 |
| --- | --- |
| `HoGeometryBuffer` | 写世界法线和线性眼深。对 Cutout 的剔除、顶点变形及 Alpha 跟随主体。 |
| `HoObjectBuffer` | 读 `unity_RendererUserValue` 的 owner ID，按实际 MSAA 和 Selection MRT 分支写入。当前 RenderGraph 的 1x 配置走不透明回退，原生 Cutout 验收使用实际协商成功的 2x／4x。 |
| `HoSurfaceBuffer` | 写七个 MRT 的表面信息，分开写材质法线与网格法线。粗糙度、反射与传输采用可供下游解释的头发参数或中性值。 |
| `HoSurfaceSemantic` 和 `HoSurfaceCorrelatedV1` | 对照 OB palette 写语义 lane 和材质权重。保持 `HO_SURFACE_CORRELATED_V1` Pass 名、逐样本覆盖和可用性行为，防止遗漏 correlated writer 令支持路径整体降级。 |
| `HoGeometryBufferOutlineNormalDepth` | 与可见倒壳几何一致。在主体深度与 Stencil 延续上写轮廓的法线／深度、owner、权重和有效位。 |
| `HoCharacterCapture` | 核对现有 Face／Eye 适用范围。当前前发遮挡由 GB／OB 和 AC 的前发标签实现，Hair 本身的捕获验收是无 Face／Eye 写入。 |
| `HoOIT` | 半透明阶段同步迁移调度和写入命名，保持积累／透过率 MRT 契约。验证 Feature 与筛选实际启用时才接管，同时覆盖普通半透明绘制。 |
| `MotionVectors`、`Meta` | 对接运动向量与烘焙入口。 |
| HoRTGI DXR 适配 | `HoRTGISecondarySurface` 由 HoRTGI 的私有命中 Shader 提供。Hair 接入需要在 HoRTGI 侧识别源材质，并把主色、Alpha 和其他所需字段映射到命中材质，再按真实 DXR 命中验收。 |

## 实施顺序与验收

1. **不透明基础。** 接通 GB、OB、SB，Forward 与 DepthNormals 共用法线解算，建立 Hair 自身的 benchmark。
2. **不透明造型和角色语义。** 完成双瓣、Ramp、描边、MatCap、AO 与 Rim，接入 Semantic／Correlated。用 UV 镜像、非均匀缩放和蒙皮测试发束。
3. **透明裁切。** 用同一张 Alpha 图核对 Forward、投影阴影、深度、Ho MRT 和角色合成。按实际 1x、2x／4x 及 Selection 分支验证，并单列 Alpha 边界描边。
4. **半透明和平台验证。** 接入统一命名的 Ho OIT、透明排序、MotionVectors、Meta 与生产项目的兼容检查。DXR 按确认的交付范围验证。

编译策略以每个 Pass 实际读取的功能为单位。Alpha Clip 用局部 fragment keyword，描边等整条 Pass 优先用材质 Pass 开关，简单的材质强度和选择项用常量或统一分支。昂贵采样是否值得单独变体，看 GPU 计时和变体统计再决定。D3D11 的逐样本语义和 DXR 扩展各自保留平台限制。每个阶段在同一 Unity 版本、图形 API 与固定场景下记录数据，以本包基线为参照。 [Unity 6.3 Shader Keywords](https://docs.unity3d.com/6000.3/Documentation/Manual/SL-MultipleProgramVariants.html) · [URP Pass Tags](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/urp-shaders/urp-shaderlab-pass-tags.html)

### 已完成的基线检查

初始 URP 原型已在 Unity 6000.3.15f1 的标准 URP 与本机 HoURP 下用 D3D11／D3D12 完成安装与四个基础 Pass 的编译检查。阶段性 benchmark 入口见 [Hair Benchmark](../Tests~/README.md)。

不透明开发基线增加了双瓣高光、三套 Ramp 和三个 Ho 缓冲写入。标准 URP 的 D3D11／D3D12 相机读回均区分了硬边／柔和 Ramp、冷阴影色相、高光偏移和主瓣对次瓣的压制。D3D12 标准 URP 与 D3D11 HoURP 的独立 benchmark 均通过七个 Pass 的 16 组不透明编译请求。

D3D11 的 HoURP Renderer List 夹具读回了 Geometry 的法线与眼深、Object 的 owner 和覆盖、Surface 的材质与写入标记。Object 的 R16_UNorm 分支在单采样附件上核对了签名和 ID 编码。实际 2x／4x 附件、生产 Feature 排序与角色合成仍按执行文档进行验收。
