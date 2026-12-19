# Skin_URP 研究与实施方案

2026-11-25 · 研究与验收草案

首版已落地。安装与材质操作见 [使用说明](README.md) 和 [贴图制作指南](Documentation~/TextureAuthoring.md)，验证记录与重跑入口见 [Tests](Tests~/README.md)。下文保留设计取舍和后续贴图实验依据。

`Skin_URP` 是 HoShader 中拟新建的风格化角色皮肤 UPM。首版用共用的皮肤表面、阴影 Ramp 和单瓣高光建立脸身基线，再加入头部坐标驱动的脸部 SDF，以及 Ho 的阴影、AO、Tension 和 SSS 接入。保持一个精简的不透明材质入口，用小型编译 benchmark 跟踪各阶段的新增成本。

## 与现有包的边界

| 项目 | 拟定方案 |
| --- | --- |
| 独立身份 | 目录 `HoShader/Skin_URP`，拟用 `com.hoshader.skin-urp-stylized`、菜单 `HoShader/Skin URP`，编辑器程序集用 `HoShader.SkinStylizedURP.Editor`。商业包已占用 `com.hoshader.skin-urp` 和 `HoShader/Skin/URP/Skin`，两包应可在同一项目共装。 |
| Unity 基线 | Unity 6000.3.15f1，URP 17.3.0。标准 URP 可独立渲染，HoURP 与 Ho Extensions 启用后的增量能力单独验收。 |
| 参考用途 | `Hair_URP` 提供小包组织和编译验证方式，`Effect_URP` 提供面板风格及 Ho writer 示例，`Skin_URP_Commercial` 提供 LUT 精度、漫反射与高光分路的实践，`ZMD_URP` 提供可追溯的源着色证据。包内手写 ShaderLab/HLSL，默认图、Ramp 与测试样本使用原创数据。 |

[商业包清单](../Skin_URP_Commercial/package.json) · [商业包现状](../Skin_URP_Commercial/README.md) · [Hair 方案](../Hair_URP/Documentation~/ImplementationPlan.md) · [Effect Inspector](../Effect_URP/Editor/EffectShaderGUI.cs) · [LUT 色带与精度](../docs/skin-urp/11-LUT色带与精度.md)

## ZMD 皮肤证据与取舍

主样本为 `20261016_66da2b09` 的女管理员 Face 和 Body。两者均绑定 `HGRP/CharacterNPR_Skin`，都是不透明且 Metallic 为零。身体有法线图，Smoothness/Specular 为 `.258/.454`，脸部为 `.5/1` 且该材质的法线槽为空。两者实际都绑定 `T_actor_common_face_01_RD`。同一导出里 `common_body_01_RD` 和 `common_face_01_RD` 两份原始 RGBA32 数据的 SHA-256 相同，均为 Linear、`256×1`、单 mip。原始资源表的 39 张贴图和 324 个 mip 已按实际文件重算 SHA-256 并逐项匹配。 [原材质输入](../../../ZMD_unpack/output/endfield/builds/20261016_66da2b09/models/endminf_uimodel_original/unity_material_inputs.json) · [贴图原始数据清单](../../../ZMD_unpack/output/endfield/builds/20261016_66da2b09/models/endminf_uimodel_original/unity_texture_payloads.json)

跨角色核对了佩丽卡和骊风。佩丽卡的脸部启用独立法线，并和身体共用同一套 Shadow LUT。骊风的脸和身体均开启 Ramp，Shadow LUT 槽为空，脸仍保有 SDF、CMM 和局部高光。因此脸部法线与阴面颜色 LUT 都应独立可省。佩丽卡的眉毛、眼妆、虹膜、脸与发影各有 Renderer 和材质槽，可据此划定 Skin 材质覆盖范围。 [佩丽卡材质输入](../../../ZMD_unpack/work/pelica_20261122/original-textures/unity_material_inputs.json) · [骊风材质输入](../../../ZMD_unpack/output/endfield/builds/20261016_66da2b09/character_workspaces/lifeng_v1/assets/model/unity_material_inputs.json) · [佩丽卡 Renderer 槽位](../../../ZMD_unpack/work/pelica_20261122/model-prefab-evidence/renderer-material-slots.json)

耳部按模型绑定处理。离线对照耳骨权重与三角形材质槽，秋栗的高耳骨权重三角形落在 Fur 材质，艾尔黛拉的落在 Hair 材质。首轮薄耳对照使用与脸或身体一体的原创人耳样片，避免把兽耳绒毛和皮肤透光混为一个材质组分。 [秋栗蒙皮绑定](../../../ZMD_unpack/output/endfield/builds/20261016_66da2b09/character_workspaces/akekuri_v1/work/skin_binding_repair/skin_binding_repair_report.json) · [艾尔黛拉蒙皮绑定](../../../ZMD_unpack/work/ardelia_20261122/strict_original_skin/skin_binding_repair_report.json)

| 组分 | 已核对的源行为 | 对 `Skin_URP` 的影响 |
| --- | --- | --- |
| 阴影响应 RD | 身体以法线和光向得到明暗等级，脸可先混合脸部 SDF 与几何光照，再采 `_DiffRampMap`。RGB 参与颜色恢复，A 参与明暗及遮挡门控。主样本绑定 Ramp 的中间 texel 127 为 `(180,120,92,122)`，四通道按 Linear RGBA8 存储。 | 首版先用一条原创 RGBA Ramp。明确 A 表示直射过渡，RGB 给过渡染色。它和实时投影阴影共同决定直射贡献，环境照明独立调节。ZMD 完整的明暗合成留作 A/B 参考。 |
| 阴面颜色 Shadow LUT | 女管理员有一张 `1024×32` 的 32³ 肤色查表，以底色 RGB 索引。Face 在表情覆盖之后、底色 Rim 乘色之前取得用于阴面配色的颜色。已见角色也有省略这张 LUT 的配置。 | 默认用可调阴影色，保留向原创肤色 LUT 扩展的接口。先用同一光源下浅、中、深肤色比较有无 LUT 的色相和明度，再决定预设是否需要第二层资源。 |
| 脸部 SDF／CMM | 原程序在头部参考系中投影主光，用同一次镜像采样取得 `_SDFLightmap` 的 RGBA，采用 Linear Clamp、LOD0。`_SDFMask` 是另一个槽位，绑定 CMM。受控 GPU 已验证 CMM.G 对 SDF 与几何明暗的混合。 | Face 使用一张 Linear RGB 图和可选的几何混合权重。无有效头部参考、无贴图或水平光向退化时回退几何明暗。真实投影遮挡仍然生效。 |
| 主高光与局部高光 | 主光 NDF 具有 GGX 形式，半角向量受相机和投影阴影调节。主样本的 `_HighlightMap` 是另一个按视角偏移 UV 的 RGB 贡献，参与脸部主光合成。洁尔佩塔的脸部 `_Specular=0` 时也保留了 `_HIGHLIGHT_MAP`。 | 用单瓣介电高光作对照基线，先比较标准半角与相机修正半角在侧光和阴影中的稳定性。局部高光可作为独立开关的唇鼻样片候选，双瓣根据对照结果决定。 |
| AO、边缘染色与 SSS | 选定 Body 的 AO 来自底图原始 A，修改材质底色 A 后输出保持一致。已证实的原生皮肤边缘染色会先乘底色，再进入漫反射。源程序还有各自独立的额外 Rim 条件。 | 默认提供独立 AO 输入语义，需要复用底图 A 时显式选择。皮肤边缘染色列入后续外观对照。Ho SSS 的厚度／Profile 和艺术透光各自定义，依据 Ho 的消费协议和耳部测试取舍。 |

[Skin 原公式与局部 GPU 验证](../../../HoShaderResearch/ZMD_URP/Documentation~/Archive/2026-11/SkinNativeAudit.md) · [原 Body 明暗顺序与 AO 对照](../../../ZMD_unpack/docs/NativeBodyOrderingEvidence_20261114.md) · [原 Face 非恒贴图对照](../../../ZMD_unpack/docs/NativeFaceAddressingEvidence_20261114.md) · [ZMD 阴面 LUT 采样](../../../HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldShadowLut.hlsl) · [洁尔佩塔材质输入](../../../ZMD_unpack/work/gilberta_20261122/original-textures/unity_material_inputs.json)

两帧已有女管理员抓帧以几何和程序哈希匹配了 Body、Face、Brow、Iris 各自的 draw。Face 既有原 DXBC 对照包含 20 项常量输入和 16 项非恒贴图输入，用于判定选定干燥分支的中心像素响应。Body 也有受控的完整原 PS 回放。这些结果分别证明 draw 身份和受控表面响应。选定 Face／Body Forward 程序的资源表未见独立厚度或屏幕空间 SSS 输入，Ho 的扩散、透射与画面边界单独实测。 [抓帧中 Shader 身份](../../../ZMD_unpack/docs/LiveCharacterShaderIdentity_20261115.md) · [Face 完整 PS 对照](../../../HoShaderResearch/ZMD_URP/Documentation~/Archive/2026-11/WholeFaceDxbcParityAudit.md) · [Body 完整 PS 对照](../../../HoShaderResearch/ZMD_URP/Documentation~/Archive/2026-11/WholeBodyDxbcParityAudit.md)

### 脸部 SDF 四通道

已校验 female01／02／03 和 male02 四份贴图的原始 SHA-256。规格均为 `1024×1024`、Linear RGBA32、单 mip。RGB 随贴图变化，四份 A 通道逐字节相同。A 的原始范围为 13–255，约 0.36% 的 texel 低于 255。通道保真检查使用原始 mip0 数据。 [佩丽卡纹理清单](../../../ZMD_unpack/work/pelica_20261122/original-textures/unity_texture_payloads.json) · [艾尔黛拉纹理清单](../../../ZMD_unpack/work/ardelia_20261122/original-textures/unity_texture_payloads.json) · [洛茜纹理清单](../../../ZMD_unpack/work/rossi_20261122/original-textures/unity_texture_payloads.json) · [骊风纹理清单](../../../ZMD_unpack/output/endfield/builds/20261016_66da2b09/character_workspaces/lifeng_v1/assets/model/unity_texture_payloads.json)

| 通道 | 选定 ZMD Face Forward 的消费 | Skin 原型验收 |
| --- | --- | --- |
| R、G | 选择左右发生在采样前。程序用同一个 texel 的 `(R+G)/2` 计算主光 Ramp 等级。选定的 CP14／15 Face Rim 分支也读取这份平均值。 | 首版接主光明暗。分别替换 R、G，核对同等改变量产生同等响应，交换 R/G 后结果一致。 |
| B | 按当前镜像侧生成局部横向量，再重建近水平的漫反射法线。转到世界空间后按 CMM.G 与材质法线混合。 | 在 Face 首轮对照中实现独立漫反射法线，检查鼻颊塑形。保留标准材质法线给高光和法线写入。 |
| A | 原额外灯的 Ramp 类型分支复用主光选侧的 A，与每盏灯的 `sdfDramatic` 形成门控，取 `max(投影可见度 × 法线门控, SDF 门控)`。 | Skin 使用普通 URP 附加光，制作和导入脸部 SDF 时可省去 A。 |

R/G 与 B 已有原完整 PS 的受控差分。A 已核对原指令与灯光字段，现有附加光模块还用传入的 A 数值做过受控公式对照。用于原贴图寻址的 Face 矩阵中，附加光处于关闭状态。补测原贴图时要让普通阴影／法线门控低于可变化的 A 门控，并保持 RGB 恒定。CMM.RGBA 的用途独立于本表。 [原 Face 像素程序](../../../ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/SymbolHLSL/M_actor_endminf_face_01.pixel.symbols.hlsl) · [原 Face 差分](../../../ZMD_unpack/docs/NativeFaceAddressingEvidence_20261114.md) · [灯光字段](../../../ZMD_unpack/docs/CharInfoSceneEvidence_20261114.md) · [附加灯门控实现](../../../HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldPunctualDiffuse.hlsl)

已反汇编三个与现有抓帧匹配的 Face PS，包括女管／秋栗共用、佩丽卡带法线、骊风无 Shadow LUT 的变体。三者的 RG 求和、B 构造和 A 附加灯阈值分支一致，SDF 槽位随变体变化。女管理员已记录的一盏 Ramp 灯的 `sdfDramatic=0`，在非负 UNorm 输入上其 A 门控为零。仍要使用能激活该门控的受控附加灯判断 A 的空间效果。 [三角色抓帧与变体对应](../../../ZMD_unpack/work/perlica_lifeng_akekuri_capture_comparison.json) · [Punctual 审计](../../../HoShaderResearch/ZMD_URP/Documentation~/Archive/2026-11/PunctualNativeAudit.md)

## 建议保留的材质组分

| 优先级 | 组分 | 设计与启用依据 |
| --- | --- | --- |
| 首版 | 表面与高光 | 不透明。底图、主色、单张标准 Normal Map、法线强度、AO、单瓣介电高光强度和光滑度。探针反射沿用表面粗糙度。脸和身体共享输入字段，靠各自材质值区分光泽。 |
| 首版 | 阴影与照明 | 一条 256×1 Linear RGBA Ramp，Clamp、Bilinear、无 mip。先提供中性和暖阴影预设及自定义图。保留接收阴影、主光和环境照明的基础控制。Ho 阴影与 AO 走现有资源门控，附加光共享默认表面响应。 |
| 首版 | Face 专用 | 头骨参考坐标、RGB SDF、几何混合与缺资源回退。先用随头骨更新的最小输入验证，再确定正式供数入口并测批处理影响。 |
| 首版可选 | Ho | 适配 GB/OB/SB、语义、Face Capture、Ho SSS Profile／厚度与 GeometryData Tension。Tension 材质默认关闭。 |
| 定向实验 | 可增加的皮肤特性 | 肤色 LUT 和唇鼻局部 RGB 高光有 ZMD 证据，先对照是否显著改善共用肤色与局部高光。必要时也可试薄处透光，按现有 Ho SSS 的实际效果决定。 |

首版裁掉 lilToon 式多层主色、MatCap、多层发光、独立 Rim/暗边、双瓣高光、毛孔、妆容覆盖、表情图集、Alpha Clip、透明、OIT 和倒壳描边。眼球、眉毛、透明眼妆、发影和绒毛耳壳各用对应材质。已有 Ho 专用消费者依照实际皮肤需求增补对应 Pass 或字段。

Inspector 初版按表面、阴影与照明、高光、脸部、Ho、高级渲染组织。等具体能力可用时再加入相关行，缺贴图的组分显示中性回退。CMM 可借鉴多区域控制的做法，首版优先使用有独立语义的输入，合图与通道布局等到采样预算和常见制作流程明确后再定。

## URP 与 Ho 渲染接入

使用单一手写 Shader，Face 和 Body 共享表面、光照与辅助 Pass。ShaderLab 负责调度，HLSL 按输入和表面、照明、Face、Ho 适配拆分。所有 Pass 共用固定 `UnityPerMaterial` 布局。基础 Pass 为 `UniversalForwardOnly`、`ShadowCaster`、`DepthOnly`、`DepthNormalsOnly`。`Meta` 和蒙皮 `MotionVectors` 分别按烘焙与时域需求安排。只在使用方 Pass 上放材质局部关键词，预设切换靠数据。记录 SRP Batcher 状态、首次导入、单个 HLSL 修改触发的重编译耗时和逐 Pass 变体数。 [Unity URP Pass Tags](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/shaders/writing-custom-shaders-urp/use-built-in-shader-methods/urp-shaderlab-pass-tags) · [Unity Shader Keywords](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/shaders/writing-custom/shader-writing/sl-multiple-program-variants)

| Ho 入口 | 写入与验证 |
| --- | --- |
| `HoGeometryBuffer` / `HoObjectBuffer` | 对齐可见覆盖、深度、法线和 owner。1x 回退及项目实际可用的 MSAA 模式、Selection 开关各验证一组。 |
| `HoSurfaceBuffer` | 区分网格与材质法线。发布受光前的线性底色，以及粗糙度、反射率、厚度、材质分类和 SSS Profile。用无 SSS 的皮肤和前景材质测试中性值，按 owner 和 depth 核对遮挡。 |
| `HoSurfaceSemantic` / `HoSurfaceCorrelatedV1` | 使用 OB 的部件身份与材质语义权重，核对 Pass 名 `HO_SURFACE_CORRELATED_V1`、逐样本路径和未登记材质的回退。 |
| `HoCharacterCapture` | Face 通过 OB 的 Face 标签与 Face mode 向 MRT0 写受光脸色。FaceHairDiffuse 从 GB 获取深度，使用 AC 的 Face 覆盖和角色身份限制前发扩散。Body 无 Face／Eye 捕获资格。 |
| 条件接入 | 可见倒壳进入范围时一起提供 `HoGeometryBufferOutlineNormalDepth`。需要 DXR 次级表面时再接 `HoRTGISecondarySurface`，按 DXR 路径单验。 |

独立适配 HLSL 要先验证标准 URP 导入可解析。确有必要引用 Ho 私有 helper 时，先确定可共用的接口和发布位置，再决定是否需要拆单独的 Ho 适配包。Ho SSS 走现有 Feature／Volume，按有效 Region Mask、Geometry Buffer 材质表面和 Profile 组合验收。材质默认能在缺少 Ho 资源或相机未启用对应 Feature 时正常绘制。 [Geometry Buffer 材质表面](../../lilToon-URP-Extensions/Documentation~/Ho-SurfaceBuffer.md) · [SSS Volume](../../lilToon-URP-Extensions/Documentation~/SSSVolume.md) · [Character Capture](../../lilToon-URP-Extensions/Runtime/CharacterSpecialization/Shaders/HoCharacterCaptureCommon.hlsl) · [FaceHairDiffuse](../../lilToon-URP-Extensions/Documentation~/角色特化/CharacterSpecialization_FaceHairDiffuse.md) · [Correlated Semantic](../../lilToon-URP-Extensions/Runtime/AttributeComposite/HoRegionMaskCorrelatedSemanticPass.cs)

现有 Ho SSS 在表面有效时从 SB 底色取扩散源，末端把结果与已受光的相机颜色合成。用同一细高光固定取样，记录 SSS 开关前后的峰值、半高宽和遮罩边界。这个对照决定高光保留需要的合成处理。 [Ho SSS Source 与 Composite](../../lilToon-URP-Extensions/Runtime/SubsurfaceScattering/HoSubsurfaceScattering.shader)

### Ho GeometryData Tension

沿用 `HoGeometryDataRendererFeature` 和 `HoGeometryDataTension`。组件持有蒙皮网格的参考状态，Feature 在绘制前发布按实例分开的拉伸、挤压、角变化与有效位。材质顶点按 `SV_VertexID` 查值，经 `unity_RendererUserValue` 的高 16 位取 Tension 槽，低 16 位继续服务 OB。当前可用平台先跟现有 D3D11／D3D12 生产端走。缺 Feature、组件、缓存、有效顶点或纹理时回退原表面。 [GeometryData 使用和验证](../../lilToon-URP-Extensions/Documentation~/Ho-GeometryData.md) · [Tension GPU 读取](../../lilToon-URP-Extensions/Runtime/GeometryData/Shaders/HoGeometryTension.hlsl)

材质保留拉伸、挤压各一组可选 BaseColor RGB 与切线空间法线，以及范围和强度。两路按对称权重混合，颜色在照明前生效，法线在 TBN 转换前生效。AO、原 Alpha、覆盖和几何位置沿用基础表面。角变化留给源数据调试。优先沿用现有 `_HO_GD_TENSION` 与材质同步接口。 [现有材质混合](../../lilToon/Assets/lilToon/Shader/Includes/lil_gd_tension.hlsl) · [材质同步接口](../../lilToon-URP-Extensions/Runtime/GeometryData/Tension/HoGeometryTensionMaterial.cs)

Forward、Face Capture、DepthNormalsOnly、Ho GB 和 SB 按各自的输出契约共用张力后的表面求值。每个 Pass 只编译实际需要的颜色或法线分支。ShadowCaster、DepthOnly、OB 与语义保持原覆盖。仅启用 Tension 的相关变体增加顶点读取、插值和 SM 4.5 要求。基础包的 Shader import 在标准 URP 下也要成立，现有 Ho 资源的读取放在独立适配层。分别测试材质开关与组件开关带来的成本，组件仍启用时，关闭材质消费并不会停止 GPU 生产。

## 实施顺序与验收

1. **独立包基线。** 在隔离工程中建标准 URP 与 Ho 矩阵。Unity 6000.3.15f1 的 D3D11／D3D12 各通过本地 UPM 导入、四个基础 Pass、普通网格与蒙皮网格、SRP Batcher 检查。标准 URP 测 Forward 和 Deferred 下的可见性、投影、深度与 SSAO 法线，另在一套工程共装商业包检查 ID、程序集及 Shader 查找。记录冷启动导入和逐 Pass 变体基线。
2. **身体造型。** 用原创头颈和身体样片以及三档肤色，锁相机曝光和色调映射。主光扫前、侧、后，独立开关投影、AO、环境、高光。检查脸颈接缝、暗面肤色、柔硬过渡和高光随光移动。用 Linear 浮点输出核对 Ramp 的 RGB／A 单独改动、零 AO 和全遮挡的响应。用同一灯光的单 Ramp 与附加肤色 LUT A/B 决定第二层是否入包。
3. **脸部 SDF。** 固定身体材质，做左右方向灯、从正面连续转过侧面、动画头骨旋转、相机绕脸、竖直光和无 SDF 比较。可标出鼻梁和两颊区域，检查明暗正确换边、退化时有限且稳定、光向切换时前发或面罩的实际阴影仍在。用轻微独立法线和无面部法线两种样片检查 SDF 过渡、高光与脸颈一致性。
4. **Ho 读写、Tension 与 SSS。** 记录实际 Pass 调度和缓冲读回。Tension 测原姿势、拉伸、挤压、同网格双实例、缺基础法线、缺图以及双相机资源差异，逐项核对 Forward 颜色与各法线写入。SSS 分别测厚度为零、未知 Profile 回退、薄耳和厚颊、前发与面罩交叠，以及同 Profile、近共面双角色的串色。高光分别取 SSS 关闭、仅扩散、扩散加透射三组，每组用高光开关的线性色差测峰值和半高宽。
5. **收敛首版。** 只对有明确问题的候选做单变量对照，保留同灯光和同曝光的并排图、分通道调试与 GPU 计时。最后补桌面 Player 的实际渲染和变体剥离验证，再确定发布清单。

## 编译 benchmark

用 [SkinShaderCompileBenchmark](Tests~/SkinShaderCompileBenchmark.cs) 对实际 Shader 逐 Pass 发出同步编译请求，单独记录强制重导入、第一次请求和后续三次热请求。JSON 保存 Unity、图形 API、构建目标、Shader 依赖哈希、关键字和首次请求前后的编译状态。工程内部已有缓存时，第一次请求单独标记为已编译，冷启动比较使用独立工程缓存。 [运行方式和测量边界](Tests~/README.md)

固定比较矩阵包括四个基础 Pass、主光阴影的 Forward、Face 开启的 Forward，以及 Ho 接入后的 Tension off/on 和实际消费 Tension 的 Pass。新增关键字后对比同一项目、同一 API 和同一配置下的样本，用三轮的中位数看回归。工具统计所选样本，整包逐 Pass 变体数量和剥离结果由固定 Player 构建日志另行记录。
