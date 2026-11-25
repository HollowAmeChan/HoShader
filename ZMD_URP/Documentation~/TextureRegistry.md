# ZMD 材质纹理注册表

更新：2026-11-25。由 `Editor/EndfieldTextureRegistry.json` 生成；请修改 JSON 后运行 `Tools~/texture_registry.py --write`。Inspector 贴图中控直接读取同一份 JSON。

稳定槽 ID 与 Shader property 是长期维护键；文件名仅为来源信息，禁止按后缀猜测绑定。原始资源不随 UPM 分发。当前数据取自 build `20261016_66da2b09`，跨角色扩展必须重新核对原材质、选中变体与纹理 sidecar。

`source-verified`：当前选中原程序的槽/通道消费已核对，不表示最终画面完全一致。`source-optional`：原始可选槽或独立 Pass，当前分支关闭或验证边界独立。当前保留 29 个有源数据消费者的槽；T16–T22 历史近似槽已退役，ID 不再复用。

## 固定材质槽

| ID / 当前槽 | 原槽 / 家族 | 颜色空间 / 证据 | RGBA 与作用 | 采样与边界 |
|---|---|---|---|---|
| T01 `_BaseMap`<br>基础色 / 遮罩 | `_BaseMap`<br>Body/Cloth/Face/Hair/Eye/Overlay | Source<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) · [NativeOverlayIntegration](Archive/2026-11/NativeOverlayIntegration.md) | RGB 为基础色×BaseColor；Body/Face A 为 AO；Iris A 为散射；服装/头发 A 为源透明信息；Overlay RGBA 用于源乘法/灰度透明度。 | 原生表面/Overlay：线性 Repeat + 捕获 SampleBias；裁剪/描边有独立消费者。<br>角色色图为 sRGB；当前眼影遮罩为 Linear。颜色空间以精确 sidecar 为准，不按属性名字猜。 艾尔黛拉Cloth02/03源DepthOnlyOutline51/52也用Base alpha×BaseColor.a−Cutoff，按真实_EnableAlphaTest/编译关键词启用，不能误读源同名_AlphaClip=0。 已审Hair01/Fur02的Rim tint使用能量缩放前的RGB（Fur含层色/Dye），不含独立VFX加色或Alpha预乘；保留原MAD操作数，不能从已舍入diffuse反推。 |
| T02 `_BumpMap`<br>法线 / 双法线 | `_BumpMap`, `_SplitNormalMap`<br>Body/Cloth/Hair | Source<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [NativeNormalAudit](Archive/2026-11/NativeNormalAudit.md) · [HairCoreNativeAudit](Archive/2026-11/HairCoreNativeAudit.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) · [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | 身体/服装 XY=(R×A,G)×2−1，先重建 Z 再缩放 XY；已核 mapped 毛壳还用源 floor 后、缩放前 Z 生成分层 AO。头发普通 N 用 RG；双法线 HN 的 RG 为漫反射、BA 为高光 XY。 | 线性 Repeat + 捕获 SampleBias；共用 BaseMapST UV，不读独立 Normal ST。源高光法线关键词选 HN，否则选普通 N，休眠槽不得覆盖活跃槽。所选面部不采样法线。<br>使用 Default 保留对象源格式；通常为 Linear，但艾尔黛拉毛壳t20／不透明底层Forward t16／PreGB t1均为 BC7 sRGB 512²/10 mip，先作源 RGB 解码，A 不变。不可强制全槽 Linear。Unity NormalMap 或双通道重编码会破坏 HN.BA；源 BC5 隐式 A=1。 艾尔黛拉原PreGB40–49将这些法线写入独立R10产品；opaque Hair01描边只重投影读取其RG，不再次采样_BumpMap或旋转normal。 |
| T03 `_PackedMap`<br>P 材质数据 | `_MetallicGlossMap`<br>Cloth/Hair | Linear<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) | 服装 R 金属度/G 反射率/B AO/A 光滑度。头发 R 切线框架混合/G 反射率/B 阴影/A 次各向异性；头发 R 不是金属度。 | 原生：线性 Repeat + 捕获 SampleBias；由真实源关键词决定启用。 |
| T04 `_DiffRampMap`<br>RD 漫反射 | `_DiffRampMap`<br>Body/Cloth/Face/Hair/Eye | Linear<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) · [IlluminationNativeAudit](Archive/2026-11/IlluminationNativeAudit.md) · [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | RGB 为原始漫反射色带；A 为单独的视角/辐射权重，不可丢弃。 | 线性 Clamp、固定 LOD0；受光 grade 与视角 grade 是独立采样坐标。<br>Hair Forward存在独立view-grade alpha查询；秋栗native523 Outline只在grade U／.5采样一次RD，其view门为解析函数，不能套双采样。 艾尔黛拉opaque Hair01 Outline94同样只采一次，但grade/view使用解码材质法线；秋栗透明Outline使用palette radial，不能混用。 |
| T05 `_SpecRampMap`<br>RS 高光 | `_SpecRampMap`<br>Cloth/Hair | Linear<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) · [SecondarySpecularNativeAudit](Archive/2026-11/SecondarySpecularNativeAudit.md) · [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | RGB 为原始高光响应；头发/服装的查询坐标不同；当前源 PS 不消费 A。 | 线性 Clamp、固定 LOD0。<br>服装原模式0使用NDF与alpha构成的U；原两次DIV保留。模式1向饱和N·V平方切换（连续值不钳制），同次RGB供主光/点光F0；环境另作两次MAD选择基础F0或F0×RS。洛茜Cloth03三捕获mode1且槽开启；艾尔黛拉Cloth05虽存mode1但关键词关闭。原RS权重为1，直接取样本，避免额外lerp舍入。源RS A未参与。该槽合同不等于角色native光照/原帧对齐。 |
| T06 `_SkinShadowLUT`<br>角色阴影 LUT | `_ShadowLutTex`<br>Body/Cloth/Face/Hair/Eye | sRGB<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [SkinNativeAudit](Archive/2026-11/SkinNativeAudit.md) · [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | RGB为源阴影颜色响应，当前PS不读A；皮肤、服装、头发及已核秋栗Outline共用。32 slices打包为1024×32，通道布局／翻转为显式输入。 | 线性 Clamp、固定 LOD0，相邻 slices 插值。<br>所选皮肤 LUT 是 BC7 sRGB；后处理 log LUT 则是 RGBA16F Linear，不能套用“LUT 一律线性”。 |
| T07 `_SDFMask`<br>面部 CMM | `_SDFMask`<br>Face | Linear<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [SkinNativeAudit](Archive/2026-11/SkinNativeAudit.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) | R 为 albedo-rim 遮罩；G 为 SDF/几何/探针混合与高光缩放；B 为脸/身体 rim-scale 门控；A 为 CP8/9 AutoRim 门控。 | 原生：线性 Clamp + 捕获 SampleBias，按隐式导数选择 mip，不是 LOD0。<br>原生 CMM 唯一主槽。当前源为 BC7 Linear、256×256、9 级 authored mip。 |
| T08 `_SDFLightmap`<br>面部 SDF | `_SDFLightmap`<br>Face | Linear<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [PunctualNativeAudit](Archive/2026-11/PunctualNativeAudit.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) | RG 进入 wrapped-grade/次级 Rim 门控；B 构造原漫反射法线；A 用于 punctual face 主方向 SDF。 | 原生：线性 Clamp、固定 LOD0。<br>RGBA 都是数据，不可只保留一个 SDF 通道。 |
| T09 `_FaceLipMap`<br>面部高光 | `_HighlightMap`<br>Face | Linear<br>source-verified<br>[SkinNativeAudit](Archive/2026-11/SkinNativeAudit.md) · [SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) | 完整 RGB 为带视角位移的高光，当前原生 PS 不消费 A。 | 原生：线性 Repeat + 捕获 SampleBias；偏移使用原参考坐标中的 HighlightMapVector.xy。<br>完整 RGB 数据，不是单通道唇部遮罩；不要转灰度。 |
| T10 `_EmotionMap`<br>表情图集 | `_EmotionMap`<br>Face | sRGB<br>source-verified<br>[SkinNativeAudit](Archive/2026-11/SkinNativeAudit.md) · [SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) | RGB 替换已 tint 的 Base RGB，权重=A×EmotionBlend；保留原 Base A。 | 原生：线性 Repeat + 捕获 SampleBias，保留源 signed-fraction 的图集索引。<br>所选女管 keyword 启用但 Blend=0，不能因有图就硬设为 1。 |
| T11 `_HairStrokeMap`<br>Stroke 位移 | `_StrokeMap`<br>Hair | Linear<br>source-optional<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [HairCoreNativeAudit](Archive/2026-11/HairCoreNativeAudit.md) | R 为各向异性位移；与高光 Line 是两条独立分支。 | 保留源 ST；当前女管原生变体 StrokeOn=0，关闭分支不等于绑定缺失。<br>可选原槽不表示所有关闭的 Stroke 变体已独立验证。 |
| T12 `_HairLineMap`<br>Line 线条 | `_LineMap`<br>Hair | Linear<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) · [HairCoreNativeAudit](Archive/2026-11/HairCoreNativeAudit.md) | R 为原生线条调制；所选源 Line 作用于漫反射，不额外发光。 | 线性 Repeat、隐式导数、无 bias 的 Sample；保留源 ST，绕过捕获及 URP 两种 mip bias。<br>当前女管 scale=(6,1)、offset=(1,0)，不能推广为所有角色的通用 ST。 |
| T13 `_EyeMatcap`<br>虹膜 MatCap | `_MatcapTex`<br>Eye | sRGB<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) · [WholeIrisDxbcParityAudit](Archive/2026-11/WholeIrisDxbcParityAudit.md) | RGB×MatcapColor.A + A×MatcapColor.RGB，再乘原 inside-iris 门控；A 是有效混合数据。 | 原生：线性 Clamp + 捕获 SampleBias，由原虹膜 view-normal 构造查询。 |
| T14 `_EmissionMap`<br>自发光 | `_EmissionMap`<br>Body/Cloth/Face/Hair/Eye | sRGB<br>source-verified<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [NativeSurfaceMipBiasContract](Archive/2026-11/NativeSurfaceMipBiasContract.md) · [ColorTransportAudit](Archive/2026-11/ColorTransportAudit.md) · [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | RGB×EmissionColor×EmissionStrength；原服装透明预乘独立应用；当前发光采样不消费 A。 | 原生表面：线性 Repeat + 捕获 SampleBias。<br>所选 Cloth04 启用发光；Iris 虽保存非零颜色，源 UseEmission=0，不能因有图/颜色就开启。秋栗Cloth01／佩丽卡Cloth02的非白EmissionColor分别经三捕获CB、真实Importer与生产uniform逐位认证，仅这两件精确源身份执行一次作者Color.linear到目标HDR转换并保存重开；黎风白色只作identity控制。贴图sRGB解码与独立颜色uniform转换分别认证，原图payload、采样及slot不变；不等于完整材质或同帧图像通过。 |
| T15 `_OutlineMask`<br>轮廓遮罩 | `_OutlineMask`<br>Body/Cloth/Face/Hair/Eye | Linear<br>source-optional<br>[SurfaceChannelCoverage](Archive/2026-11/SurfaceChannelCoverage.md) · [FeatureIntegration](FeatureIntegration.md) · [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | 源 VS：R 为扩边宽度遮罩，G 为深度偏移乘数；BA 不消费。 | 共享 BaseMapST 后的 UV，显式 LOD0、线性 Repeat；独立 OutlineMask ST 不参与。<br>秋栗及艾尔黛拉Hair01／Cloth02已核BC7 Linear512²／10mip完整字节。94入场的source91 Face使用T_actor_common_female_face_01_ST（128²／8mip），93 Cloth01使用T_actor_ardelia_cloth_01_ST（512²／10mip），均已核完整payload／GUID／原VS。source52、90、92无Mask采样。共用原VS核覆盖opaque94、扩壳50/51和入场91/93；R调width，G调Z偏移，BaseST及标量逐float32核对。源蒙皮／相机／viewport和完整原帧仍单独验收。 |
| T23 `_SilkStockingsMask`<br>丝织物遮罩 | `_SilkStockingsMask`<br>Cloth | Linear<br>source-optional<br>[01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | R 丝光强度；G 映射到 −.95–.95 的各向异性方向；B 为湿润光滑度；A 为湿润厚度。Advance 关闭时四通道均不采样。 | 原生线性 Repeat + 捕获 SampleBias；只有 _SILK_STOCKINGS 且 Advance>.5 时采样。<br>赛希 Cloth03 Advance=0，原槽为空。当前预览干燥；雨雪表面生产者未绑定，不按贴图存在强开。 |
| T24 `_HairBrowMask`<br>眉眼接收遮罩 | `_HairBrowMask`<br>Hair | Source<br>source-optional<br>[01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | R 与 _HairBrowMaskThreshold 比较，小于阈值裁剪，相等保留。GBA 不消费。Hair Forward 不读；PreGB 与部分 Outline 变体消费。 | 按变体保留：早期已核 PreGB draw49 为线性 Clamp；艾尔黛拉 Hair730 PreGB47 与 DepthOnlyOutline50／opaque Outline94 为线性 Repeat。均使用 native SampleBias、BaseMapST UV，无独立 ST。不能按 pass 名称统一采样器。<br>赛希 Hair 开启、阈值 .5，HairT 关键词关闭。旧几何 Receiver 保留其 Clamp 适配；艾尔黛拉独立 native PreGB 使用已核 Repeat，source50扩壳深度与opaque94描边也已接线。艾尔黛拉空槽／white 默认与实际 4² sRGB 描述符及双 hash 佐证为白图候选，无捕获 pixel/SHA；不可强制全槽 Linear。 |
| T25 `_ClearCoatMask`<br>涂层遮罩 | `_ClearCoatMask`<br>Cloth | Linear<br>source-optional<br>[01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | R 为覆盖权重。 | 共享BaseMapST后的UV，显式LinearRepeat／SampleBias（捕获−1）；不读独立ClearCoatMask ST。<br>伊冯Cloth03实际t16只读R、mask>.001激活，GBA不消费。512² BC7 Linear／10mip完整源与目标payload逐字节一致；捕获仅descriptor和顶层CRC佐证，没有原GPU完整mip字节。14render及只读重开14render确认真实输入贡献，不代表旧／新NDF最终HDR差、7月生产几何已对齐10月源或完整原帧。 |
| T26 `_VFXSpecialMainTex`<br>服装特效主图 | `_VFXSpecialMainTex`<br>Cloth | Source<br>source-optional<br>[01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | RGB 乘效果颜色，A 控制透明度。启用 Red as Alpha 时使用 R，RGB 取白色。 | 以 Base ST 后的 UV0 或 UV1 为主坐标；先加混合 R 扰动与 XY×源时间，再应用 Main ST。显式线性 Repeat / LOD0。<br>艾尔黛拉 Fur02 原 t22=Main，BC7 sRGB512²/1 mip；t23 为 Blend。原时间是 _VFXParams0.w，独立角色 MPB 优先于相机 API，再退到 Unity 预览时间。屏幕/投影 UV 尚需坐标生产者。 |
| T27 `_VFXSpecialBlendTex`<br>服装特效混合图 | `_VFXSpecialBlendTex`<br>Cloth | Source<br>source-verified<br>[01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | R 控制溶解和主图 UV 扰动，RGB 乘混合色，A 参与混合权重。 | 关闭独立混合 UV 时复用主坐标；否则选择 Base ST 后 UV0 或 UV1。先加 ZW×源时间，再应用 Blend ST，线性 Repeat / LOD0。<br>艾尔黛拉 Fur02 原 t23=Blend，BC7 sRGB1024²/1 mip。R 同时参与扰动与溶解阈值，RGB/A 参与 HDR 混合；可选整体透明度乘子与颜色叠加独立。 |
| T28 `_FurDirMap`<br>毛皮方向 / 密度 / 长度 | `_FurDirMap`<br>Cloth | Source<br>source-verified<br>[01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | RG 解码为噪声图 UV 的流向，仅此偏移乘连续 _FurDirMapEnable；B 是覆盖密度乘数，A 控制顶点外推长度，B/A 不随流向强度关闭。 | 使用原始 UV0 和线性 Repeat。顶点 A 固定 LOD0；片元 RGB 通过 native sampling transport 消费动态源全局 bias，本帧值为 -1，不在 Fur 核心写死。<br>秋栗使用 512×512 BC7 Linear，10 级 mip；艾尔黛拉实际源 t16 为同尺寸/级数的 BC7 sRGB，RGB 应先按各自原格式解码，A 不作 sRGB 变换。保留对象 sidecar，不按槽名强制 Linear。后者的完整活跃变体仍单独验收。仅 _CHARACTER_FUR 薄壳采样。 |
| T29 `_FurMap`<br>毛皮噪声 | `_FurMap`<br>Cloth | Linear<br>source-verified<br>[01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | R 与方向图 B 相乘形成覆盖，同一次 R 也参与非零 _FurNoise 的主光 TT 调制；不是 AO。_FurSharpen 将层阈值向平方根混合，不锐化纹理本身。 | 流向和壳深偏移从 BaseMap 已变换的 UV 起算，ST.x 同时缩放两轴、zw 为偏移；ST.y 不被原式消费。线性 Repeat 和动态源 SampleBias 使用既有角色 profile、相机 override、fallback 优先级。<br>秋栗 ST 为 (100,100,0,0)。原图128×128/8 mip保留；resident图逐字节复制原BC7 mip2–7为32×32/6 mip，不重压缩。三帧顶层1024字节加实际desc的CRC32C均为e7ee6624，另两张独立BC7正对照也匹配，支撑顶层来源；低mip和更新后GPU字节仍未证明。原bias -1由profile动态发布；源关闭的Color/Dye/Noise/Sharpen不因绑定纹理而开启。 |
| T30 `_FurDyeMap`<br>毛皮染色图 | `_FurDyeMap`<br>Cloth | Source<br>source-verified<br>[01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) | RGB 在分层染色后执行原屏幕式染色融合；A 不被此分支消费，不改变 Base Alpha。强度由 _FurDyeIntensity 保留，不裁到 0–1。 | Base ST 逆变换恢复 UV0 后应用独立 _FurDyeMap_ST.xy/zw；线性 Repeat、原生动态 SampleBias，沿用角色/相机/fallback 优先级。<br>原 _CHARACTER_FUR_DYE 编译门决定是否采样，贴图绑定不自动开启。艾尔黛拉原 T_actor_ardelia_fur_01_D 为 2048² BC7 sRGB、12级完整 mip；秋栗此变体关闭。独立槽与完整角色画面对齐是两项验收。 已审Hair01/Fur02的Rim tint使用能量缩放前的RGB（Fur含层色/Dye），不含独立VFX加色或Alpha预乘；保留原MAD操作数，不能从已舍入diffuse反推。 |
| E01 `_MainTex`<br>主效果纹理 | `_MainTex`<br>Effect | Source<br>source-verified<br>[04-StageGeometryAndMotion](TechnicalAudit/04-StageGeometryAndMotion.md) | 原 RGBA；可用 R 代替 A 并令 RGB=1。Tint×顶点色后参与遮罩、混合、溶解与预乘。 | 保留原 Filter/Wrap、sRGB 与全部 GPU mip；SampleBias=trunc(材质偏移)+捕获 GlobalMipBias。_MainTex_ST；速度和旋转，支持已观察的极坐标权重。<br>赛希五组原变体与女管理员新增精确变体共用同一 Shader；第二扰动、第四共享采样及独立 Soft/Fresnel/VertexOffset 分支按原程序审核。实际游戏纹理、挂接、时钟和最终画面另行验收；polar 的活动 ScreenUV 仍不支持。 |
| E02 `_SampleTex0`<br>共享采样 0 | `_SampleTex0`<br>Effect | Source<br>source-verified<br>[04-StageGeometryAndMotion](TechnicalAudit/04-StageGeometryAndMotion.md) | 原 RGBA 或 R-as-alpha；按 Weight0/2/3/4/5 分配第一扰动、权重、遮罩、混合、溶解，具体可用项取决于精确变体。 | 保留原 Filter/Wrap、sRGB 与全部 GPU mip；SampleBias=trunc(材质偏移)+捕获 GlobalMipBias。由 Disturb1 / Weight / Mask / Blend / Dissolve 的 ST 加权，非 _SampleTex0_ST。<br>赛希五组原变体与女管理员新增精确变体共用同一 Shader；第二扰动、第四共享采样及独立 Soft/Fresnel/VertexOffset 分支按原程序审核。实际游戏纹理、挂接、时钟和最终画面另行验收；polar 的活动 ScreenUV 仍不支持。 |
| E03 `_SampleTex1`<br>共享采样 1 | `_SampleTex1`<br>Effect | Source<br>source-verified<br>[04-StageGeometryAndMotion](TechnicalAudit/04-StageGeometryAndMotion.md) | 原 RGBA 或 R-as-alpha；按 Weight1 参与第二扰动，再累计权重、蒙版、混合和对应变体的溶解。 | 保留原 Filter/Wrap、sRGB 与完整 GPU mip；SampleBias=trunc(材质偏置)+GlobalMipBias。ST 包含 Disturb2 / Weight / Mask / Blend / Dissolve 的实际权重；polar 在像素阶段求 UV。<br>赛希五组原变体与女管理员新增精确变体共用同一 Shader；第二扰动、第四共享采样及独立 Soft/Fresnel/VertexOffset 分支按原程序审核。实际游戏纹理、挂接、时钟和最终画面另行验收；polar 的活动 ScreenUV 仍不支持。 |
| E04 `_SampleTex2`<br>共享采样 2 | `_SampleTex2`<br>Effect | Source<br>source-verified<br>[04-StageGeometryAndMotion](TechnicalAudit/04-StageGeometryAndMotion.md) | 原 RGBA 或 R-as-alpha；承接原加权扰动，累计权重、蒙版、混合；三共享采样变体由此提供最后溶解，四采样变体继续传给 Sample3。 | 保留原 Filter/Wrap、sRGB 与全部 GPU mip；SampleBias=trunc(材质偏移)+捕获 GlobalMipBias。由 Weight / Mask / Blend / Dissolve 的 ST 加权；之后扰动再流向 Main。<br>赛希五组原变体与女管理员新增精确变体共用同一 Shader；第二扰动、第四共享采样及独立 Soft/Fresnel/VertexOffset 分支按原程序审核。实际游戏纹理、挂接、时钟和最终画面另行验收；polar 的活动 ScreenUV 仍不支持。 |
| E05 `_SampleTex3`<br>共享采样 3 | `_SampleTex3`<br>Effect | Source<br>source-verified<br>[04-StageGeometryAndMotion](TechnicalAudit/04-StageGeometryAndMotion.md) | 原 RGBA 或 R-as-alpha；按 Weight3/4/5 参与蒙版、混合和四共享采样变体的最终溶解。 | 保留原 sampler、sRGB 与完整 GPU mip；偏置为 trunc(材质偏置)+GlobalMipBias。使用实际逻辑 Mask / Blend / Dissolve 加权 ST，承接原扰动与 polar UV。<br>赛希五组原变体与女管理员新增精确变体共用同一 Shader；第二扰动、第四共享采样及独立 Soft/Fresnel/VertexOffset 分支按原程序审核。实际游戏纹理、挂接、时钟和最终画面另行验收；polar 的活动 ScreenUV 仍不支持。 |
| E06 `_OffsetTex`<br>顶点位移 | `_OffsetTex`<br>Effect | Source<br>source-verified<br>[04-StageGeometryAndMotion](TechnicalAudit/04-StageGeometryAndMotion.md) | R 参与原双向偏移换算；按位移强度、粒子 Y 相位、方向空间和可选顶点 Alpha 权重移动顶点，不作为片元颜色采样。 | 保留原 sampler 与 sRGB，顶点阶段显式 LOD 0；使用 _OffsetTex_ST、UVSet、速度及源时间。完整 authored mip 仍保留。<br>原 native2202 位移表达式有独立 24 组受控 GPU 对照；不等同于未修改原 VS 的全几何对照或角色最终画面。 |

## 同帧渲染输入（不是可拖入的材质槽）

以下是材质直接消费的外部纹理合同。AO / DoF 的完整中间图不枚举为材质槽，详见 [集成指南](FeatureIntegration.md)。

| ID / 输入 | 发布方 | 通道与合同 | 证据 |
|---|---|---|---|
| R01 `_EndfieldCharacterCubemap` | EndfieldIlluminationPublisher / actor profile | RGB native character environment, complete source cubemap mip chain | [IlluminationIntegration](Archive/2026-11/IlluminationIntegration.md) |
| R02 `_EndfieldIlluminationScreenShadowMask` | Native character-shadow renderer / explicitly qualified source74 receiver | RG current-camera opaque scene directional / role visibility. Ardelia source74 uses same-producer mapped normal/owner258 and final50-54 stencil/copy58 depth; an installed invalid profile publishes valid0 without geometric fallback. Other cameras retain the geometric receiver adapter. Source-specific strength stages, not per-punctual visibility; independent HairT/Fur/Spot paths are preserved. | [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) |
| R03 `_EndfieldHairTShadowInputs` | Character receiver / HairT input feature | R source-strengthened scene visibility; G source-strengthened role visibility. HairT applies CP1.z to R only; not a static material mask. | [HairTShadowInputsAudit](Archive/2026-11/HairTShadowInputsAudit.md) |
| R04 `_EndfieldPunctualShadowVisibility` | Native character-shadow renderer integration | Current-camera array with publisher-stable shadow visibility slices. Source light identities are actor-specific, not universal hard-coded indices. | [NativeCharacterShadowIntegration](Archive/2026-11/NativeCharacterShadowIntegration.md) |
| R05 `_EndfieldPunctualCameraDepth` | Native depth request / receiver | Raw current-camera depth; needed for native punctual/Rim queries | [NativeCharacterShadowIntegration](Archive/2026-11/NativeCharacterShadowIntegration.md) |
| R06 `_EndfieldSecondaryCharacterShadow` | Native role-shadow resolve | Secondary/rim eligibility; not a second material chain | [NativeRoleShadowFeature](Archive/2026-11/NativeRoleShadowFeature.md) |
| R07 `_EndfieldOverlayNormalMetadata` | Character receiver feature | Geometric actor-normal/type adapter with hair identity; not the mapped native PreGB material-normal product | [NativeOverlayIntegration](Archive/2026-11/NativeOverlayIntegration.md) |
| R08 `_EndfieldOverlaySceneDepth` | Overlay feature | Current scene raw depth for occlusion | [NativeOverlayIntegration](Archive/2026-11/NativeOverlayIntegration.md) |
| R09 `_EndfieldOverlayActorDepth` | Character receiver feature | Actor raw depth, stencil ownership handled with native receiver | [NativeOverlayIntegration](Archive/2026-11/NativeOverlayIntegration.md) |
| R10 `_EndfieldOverlayScattering` | Overlay fog publisher | 3D source fog scattering; profile/validity-gated | [NativeOverlayIntegration](Archive/2026-11/NativeOverlayIntegration.md) |
| R11 `_EndfieldStageShadowTexture` | Stage shadow feature | Depth comparison map consumed by current floor receiver | [StageFloorCastShadow](Archive/2026-11/StageFloorCastShadow.md) |
| R12 `_EndfieldSelfShadowTexture` | External input API (optional adapter) | R generic self-shadow weight input; not native atlas master switch | [FeatureIntegration](FeatureIntegration.md) |
| R13 `_EndfieldScreenRimTexture` | External input API (optional adapter) | RGB generic extra screen rim; not source-native Rim occlusion master switch | [FeatureIntegration](FeatureIntegration.md) |
| R14 `_EndfieldHairShadowTexture` | External input API (optional adapter) | R generic face hair-shadow adapter | [FeatureIntegration](FeatureIntegration.md) |
| R15 `_EndfieldGITexture` | External input API (optional adapter) | RGB generic external GI adapter | [FeatureIntegration](FeatureIntegration.md) |
| R16 `_EndfieldFurRoleDepthAtlas` | EndfieldCharacterShadowRendererFeature / current camera role0 casters | D16 raw atlas; Fur Forward performs original nine hardware comparisons and keeps continuous strengthened role G. Independent of HairT RG8, camera-valid only. | [03-RenderFeatures](TechnicalAudit/03-RenderFeatures.md) |
| R17 `_EndfieldOutlineRoleDepthAtlas` | EndfieldCharacterShadowProduct / scoped native Outline raster pass | D16 current-camera raw role atlas. Transparent native Outline performs original four hardware comparisons; immutable Role raw ray/bias/tile/strength snapshot with explicit policy and owner. | [03-RenderFeatures](TechnicalAudit/03-RenderFeatures.md) |
| R18 `_EndfieldOutlineSpotDepthAtlas` | EndfieldCharacterShadowProduct / scoped native Outline raster pass | D16 current-camera raw punctual atlas. Inline Spot9 uses original receiver matrices and stable slices, source MAD tap coordinates, bias/fade; never opaque screen visibility or caster VP. | [03-RenderFeatures](TechnicalAudit/03-RenderFeatures.md) |
| R19 `_EndfieldOutlineMaterialNormalTexture` | EndfieldNativePreGBPass / producer-owned raster VP and execution publication | Independent R10G10B10A2 source-ordered mapped normal: RG preview-world XZY oct, BA source material metadata. Opaque Hair01 Outline reprojects interpolated carrier, integer Load RG once; current camera/frame/subject/resource/origin required. | [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) |
| R20 `_EndfieldOutlineMaterialNormalCoverage` | EndfieldNativePreGBPass | Independent R8 audited material-normal coverage; zero rejects unknown/background/outside source adapter. This validity product is not an original game GBuffer channel. | [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) |
| R21 `_EndfieldOpaqueOutlineRimDepth` | EndfieldNativeRimDepthPass / scoped opaque consumer | Ardelia qualified source depth: private clone of original PreGB40-49 D32S8, Hair50/Cloth51-52 hulls, exact original Sphere53/Floor54 geometry, then Blit58 PointClamp LOD0 raw R32. Bound with same-graph camera/frame/subject/normal-resource/VP/origin and matching ZBufferParams. Installed producer failure rejects the native caller; it never substitutes URP depth. Cameras without the explicit producer retain the preceding preview adapter. Current noTAA skin/view grid, not captured pixels. | [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) |
| R22 `_EndfieldOpaqueOutlineRoleRG` | Scoped alias of EndfieldCharacterShadowProduct.RoleMask / R02 | Current-camera opaque RG sampled at projected carrier pixel. G is raw without repeated directional strength; R retains source cast composition. Qualified Ardelia uses completed source74 mapped-normal/owner258/final-DSV inputs; Outline draw and later depth publication both reject incomplete Role products. Other cameras retain their explicit geometric adapter. | [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) |
| R23 `_EndfieldRimDepthCopySource` | EndfieldNativeRimDepthPass / independent source40-54 D32S8 continuation | Depth plane of the private D32S8 clone after source actor hulls50-52 and original Sphere53/Floor54. Source Blit58 PointClamp/LOD0 copies raw R into R32 for R21; stencil remains separately preserved, never sampled as depth. Current owned noTAA full grid/origin, original PreGB DSV and normal products untouched. | [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) |
| R24 `_EndfieldNativeHairRimDepth` | EndfieldNativeRimDepthPass / audited opaque Hair01 Forward caller | Same source58 raw R32 as R21, PointClamp LOD0. Separate from the legacy URP punctual-depth adapter. Only the audited material flag consumes it after completed same-graph native PreGB/source50-54/copy58, camera/subject/grid/origin/VP and rigid-map checks. Missing inputs skip the source Hair Rim term without substituting URP depth. Source-space palette radial eligibility applies to negative-shadow-index NPR3. Current noTAA/Unity skin/view adapter; shared-material multi-actor ownership and original-frame pixels remain unproved. | [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) |
| R25 `_EFRR_Owner` | NativePreGB owner fourth MRT / qualified source74 input; legacy receiver on other cameras | R10G10B10A2 UNorm stores the original32-bit owner word split low10/next10/next10/high2. All ten qualified Ardelia draws write258 in the same raster/clip/stencil as mapped normal. Typed bytes02010000; original resolve reassembles the word and selects sole-role index0. Current registry count1 is proved equivalent to source5 only for this role0, not a general population reconstruction. | [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) |
| R26 `_EFRR_Normal` | NativePreGB mapped-normal MRT / qualified source74 input; legacy geometric normal on other cameras | Exact R10G10B10A2 attachment. Original source74 consumes RG oct-normal only; B/A metadata changes leave the resolve invariant. Identity, grid, origin and actual RasterVP are tied to the same PreGB owner publication. Current world/Unity-skin/noTAA mapping remains an explicit adapter. | [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) |
| R27 `_EFRR_Depth` | NativeRimDepth source58 R32 / qualified source74 input; legacy receiver depth on other cameras | Raw R32 snapshot after actor40-49, hull50-52 and Sphere53/Floor54. Resolve reconstructs preview absolute world using the actual producer RasterVP inverse and one integer-pixel-centre correction. The separately bound final D32S8 identity/origin must match the same copy58 completion, preserving source Ref4/Read7/Equal stencil rejection including FloorRef5. | [01-SurfaceMaterials](TechnicalAudit/01-SurfaceMaterials.md) |

## 当前已登记的原始 Texture 库存

这是当前角色闭包的原对象目录，包括未映射的 VFX 和其他 Pass 资源，不等于这些资源都应启用。sourceResources 在 JSON 记录 build、payload SHA256 与原材质引用；不保存资源字节。跨 build 同名对象分别登记。

| 资源名称 | 原格式 / 色空间 / 尺寸 / mips | 原槽（含关闭/未实现分支） |
|---|---|---|
| `T_fx_lightning_302_02_M` | BC7 / sRGB / 512×512 / 1 | `_VFXSpecialMainTex` |
| `T_fx_actor_ardelia_fur_02_D_M` | BC7 / sRGB / 1024×1024 / 1 | `_VFXSpecialBlendTex` |
| `T_actor_ardelia_fur_01_D` | BC7 / sRGB / 2048×2048 / 12 | `_BaseMap`, `_FurDyeMap` |
| `T_actor_karin_fur_01_M` | BC7 / Linear / 128×128 / 8 | `_FurMap` |
| `T_actor_karin_hair_01_M` | BC7 / Linear / 512×512 / 10 | `_FurDirMap` |
| `T_actor_common_body_01_RD` | RGBA32 / Linear / 256×1 / 1 | `_DiffRampMap` |
| `T_actor_common_cloth_04_RD` | RGBA32 / Linear / 256×1 / 1 | `_DiffRampMap` |
| `T_actor_common_cloth_04_RS` | RGBA32 / Linear / 256×256 / 1 | `_SpecRampMap` |
| `T_actor_common_eyeshadow_01_M` | BC7 / Linear / 32×32 / 6 | `_BaseMap` |
| `T_actor_common_eyeshadow_02_M` | BC7 / Linear / 32×32 / 6 | `_BaseMap` |
| `T_actor_common_face_01_RD` | RGBA32 / Linear / 256×1 / 1 | `_DiffRampMap` |
| `T_actor_common_face_01_hl_M` | BC7 / Linear / 512×512 / 10 | `_HighlightMap` |
| `T_actor_common_female_emotion_atlas_01_D` | BC7 / sRGB / 1024×1024 / 11 | `_EmotionMap` |
| `T_actor_common_female_face_01_SDF` | RGBA32 / Linear / 1024×1024 / 1 | `_SDFLightmap` |
| `T_actor_common_female_face_01_ST` | BC7 / Linear / 128×128 / 8 | `_OutlineMask` |
| `T_actor_common_female_face_01_cm_M` | BC7 / Linear / 256×256 / 9 | `_SDFMask` |
| `T_actor_common_femaleskincolor02_lut_D` | BC7 / sRGB / 1024×32 / 1 | `_ShadowLutTex` |
| `T_actor_common_hair_01_RD` | RGBA32 / Linear / 256×1 / 1 | `_DiffRampMap` |
| `T_actor_common_hair_09_RS` | RGBA32 / Linear / 256×256 / 1 | `_SpecRampMap` |
| `T_actor_common_hairline_03_M` | BC7 / Linear / 512×512 / 10 | `_LineMap` |
| `T_actor_common_hairst_01_ST` | BC7 / Linear / 512×256 / 10 | `_StrokeMap` |
| `T_actor_common_matcap_08_D` | BC7 / sRGB / 256×256 / 9 | `_MatcapTex` |
| `T_actor_common_matcap_10_D` | BC7 / sRGB / 256×256 / 9 | `_MatcapTex` |
| `T_actor_endminf_body_01_D` | BC7 / sRGB / 1024×1024 / 11 | `_BaseMap` |
| `T_actor_endminf_body_01_N` | BC5 / Linear / 1024×1024 / 11 | `_BumpMap` |
| `T_actor_endminf_cloth_01_D` | BC7 / sRGB / 2048×2048 / 12 | `_BaseMap` |
| `T_actor_endminf_cloth_01_N` | BC5 / Linear / 2048×2048 / 12 | `_BumpMap` |
| `T_actor_endminf_cloth_01_P` | BC7 / Linear / 2048×2048 / 12 | `_MetallicGlossMap` |
| `T_actor_endminf_cloth_03_D` | BC7 / sRGB / 1024×1024 / 11 | `_BaseMap` |
| `T_actor_endminf_cloth_03_N` | BC5 / Linear / 1024×1024 / 11 | `_BumpMap` |
| `T_actor_endminf_cloth_03_P` | BC7 / Linear / 1024×1024 / 11 | `_MetallicGlossMap` |
| `T_actor_endminf_cloth_04_D` | BC7 / sRGB / 1024×1024 / 11 | `_BaseMap` |
| `T_actor_endminf_cloth_04_E` | BC7 / sRGB / 1024×1024 / 11 | `_EmissionMap` |
| `T_actor_endminf_cloth_04_N` | BC5 / Linear / 1024×1024 / 11 | `_BumpMap` |
| `T_actor_endminf_cloth_04_P` | BC7 / Linear / 1024×1024 / 11 | `_MetallicGlossMap` |
| `T_actor_endminf_face_01_D` | BC7 / sRGB / 1024×1024 / 11 | `_BaseMap` |
| `T_actor_endminf_hair_01_D` | BC7 / sRGB / 2048×2048 / 12 | `_BaseMap` |
| `T_actor_endminf_hair_01_HN` | BC7 / Linear / 2048×2048 / 12 | `_SplitNormalMap` |
| `T_actor_endminf_hair_01_P` | BC7 / Linear / 2048×2048 / 12 | `_MetallicGlossMap` |
| `T_actor_endminf_hair_01_ST` | BC7 / Linear / 512×512 / 10 | `_OutlineMask` |
| `T_actor_endminf_hair_01_sw_M` | BC7 / Linear / 512×512 / 10 | `_HairBrowMask` |
| `T_actor_endminf_iris_01_D` | BC7 / sRGB / 512×512 / 10 | `_BaseMap` |
| `T_actor_seraph_body_01_D` | BC7 / sRGB / 1024×1024 / 11 | `_BaseMap` |
| `T_actor_seraph_body_01_N` | BC5 / Linear / 1024×1024 / 11 | `_BumpMap` |
| `T_actor_seraph_cloth_01_D` | BC7 / sRGB / 2048×2048 / 12 | `_BaseMap` |
| `T_actor_seraph_cloth_01_E` | BC7 / sRGB / 2048×2048 / 12 | `_EmissionMap` |
| `T_actor_seraph_cloth_01_N` | BC5 / Linear / 2048×2048 / 12 | `_BumpMap` |
| `T_actor_seraph_cloth_01_P` | BC7 / Linear / 2048×2048 / 12 | `_MetallicGlossMap` |
| `T_actor_seraph_cloth_01_RD` | RGBA32 / Linear / 256×1 / 1 | `_DiffRampMap` |
| `T_actor_seraph_cloth_02_RS` | RGBA32 / Linear / 256×1 / 1 | `_SpecRampMap` |
| `T_actor_seraph_eye_01_D` | BC7 / sRGB / 512×512 / 10 | `_BaseMap` |
| `T_actor_seraph_face_01_D` | BC7 / sRGB / 1024×1024 / 11 | `_BaseMap` |
| `T_actor_seraph_face_01_N` | BC5 / Linear / 1024×1024 / 11 | `_BumpMap` |
| `T_actor_seraph_hair_01_D` | BC7 / sRGB / 1024×1024 / 11 | `_BaseMap` |
| `T_actor_seraph_hair_01_HN` | BC7 / Linear / 1024×1024 / 11 | `_SplitNormalMap` |
| `T_actor_seraph_hair_01_M` | BC7 / Linear / 1024×1024 / 11 | `_MetallicGlossMap` |
| `T_actor_seraph_hair_01_N` | BC5 / Linear / 1024×1024 / 11 | `_BumpMap` |
| `T_actor_seraph_hair_01_RS` | RGBA32 / Linear / 256×256 / 1 | `_SpecRampMap` |
| `T_actor_seraph_hair_01_ST` | BC7 / Linear / 512×512 / 10 | `_OutlineMask` |
| `T_actor_seraph_hair_01_sw_M` | BC7 / Linear / 512×512 / 10 | `_HairBrowMask` |
| `T_fx_Mask_605_M` | BC7 / sRGB / 128×128 / 8 | `_MaskTex`, `_SampleTex0` |
| `T_fx_UI_113_UI` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_baifenhao_901_UI` | BC7 / sRGB / 32×32 / 6 | `_MainTex` |
| `T_fx_biaoti_901_UI` | BC7 / sRGB / 128×64 / 8 | `_BlendTex`, `_MainTex`, `_SampleTex0` |
| `T_fx_biaoti_902_UI` | BC7 / sRGB / 256×64 / 9 | `_BlendTex`, `_MainTex`, `_SampleTex0` |
| `T_fx_cross_901_Sub` | BC7 / sRGB / 1024×1024 / 11 | `_MaskTex`, `_SampleTex0` |
| `T_fx_daima_901_UI` | BC7 / sRGB / 256×256 / 9 | `_BlendTex`, `_SampleTex0` |
| `T_fx_daima_902_Sub` | BC7 / sRGB / 128×128 / 8 | `_MainTex` |
| `T_fx_endminf_cloth_01_M` | BC7 / sRGB / 512×512 / 10 | `_MaskTex` |
| `T_fx_flow_01_M` | BC7 / sRGB / 64×64 / 1 | `_DissolveTex`, `_DisturbTex1`, `_DisturbTex2`, `_MaskTex`, `_SampleTex0`, `_SampleTex1` |
| `T_fx_flow_101_M` | BC7 / sRGB / 128×128 / 8 | `_BlendTex` |
| `T_fx_flow_102_M` | BC7 / sRGB / 64×64 / 7 | `_DisturbTex1`, `_SampleTex0` |
| `T_fx_flow_28_M` | BC7 / sRGB / 256×256 / 9 | `_DisturbTex1`, `_SampleTex0` |
| `T_fx_flow_302_D` | BC7 / sRGB / 256×256 / 9 | `_MaskTex`, `_SampleTex0` |
| `T_fx_flow_30_M` | BC7 / sRGB / 256×256 / 9 | `_DissolveTex`, `_SampleTex1` |
| `T_fx_flow_404_M` | BC7 / sRGB / 512×512 / 10 | `_DissolveTex`, `_SampleTex0` |
| `T_fx_flow_41_M` | BC7 / sRGB / 256×256 / 9 | `_DisturbTex1`, `_SampleTex0` |
| `T_fx_guzhang_901_a_Sub` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_guzhang_902_a_Sub` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_guzhang_903_a_Sub` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_guzhang_904_a_Sub` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_guzhang_905_a_Sub` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_guzhang_906_a_Sub` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_guzhang_906_a_Sub_gfx` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_guzhang_907_a_Sub` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_guzhang_908_a_Sub` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_head_905_UI` | BC7 / sRGB / 64×64 / 7 | `_MainTex` |
| `T_fx_head_906_UI` | BC7 / sRGB / 64×64 / 7 | `_MainTex` |
| `T_fx_hud_902_UI` | BC7 / sRGB / 128×128 / 8 | `_MainTex` |
| `T_fx_hud_903_UI` | BC7 / sRGB / 128×128 / 8 | `_MainTex` |
| `T_fx_jianmao_901_UI` | BC7 / sRGB / 256×128 / 9 | `_MainTex` |
| `T_fx_jiemian_901_UI` | BC7 / sRGB / 128×256 / 9 | `_MainTex` |
| `T_fx_keji_901_Sub` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_kuang_901_UI` | BC7 / sRGB / 256×128 / 9 | `_MainTex` |
| `T_fx_mask_01_M` | BC7 / sRGB / 64×64 / 7 | `_MaskTex`, `_SampleTex0` |
| `T_fx_mask_03_02_c_M` | BC7 / sRGB / 64×64 / 7 | `_DissolveTex`, `_SampleTex1` |
| `T_fx_mask_03_M` | BC7 / sRGB / 256×256 / 9 | `_MaskTex`, `_SampleTex0` |
| `T_fx_mask_04_M` | BC7 / sRGB / 256×256 / 9 | `_MainTex`, `_MaskTex`, `_SampleTex0` |
| `T_fx_mask_129_M` | BC7 / sRGB / 64×64 / 7 | `_BlendTex`, `_SampleTex2` |
| `T_fx_mask_18_M` | BC7 / sRGB / 64×64 / 7 | `_MaskTex`, `_SampleTex0` |
| `T_fx_mask_227_C_M` | BC7 / sRGB / 64×64 / 7 | `_MaskTex`, `_SampleTex1` |
| `T_fx_mask_227_M` | BC7 / sRGB / 64×64 / 7 | `_MainTex` |
| `T_fx_mask_25_C_M` | BC7 / sRGB / 256×256 / 1 | `_MainTex`, `_MaskTex`, `_SampleTex0` |
| `T_fx_mask_28_02_M` | BC7 / sRGB / 128×128 / 8 | `_MainTex` |
| `T_fx_mask_29_M` | BC7 / sRGB / 256×256 / 9 | `_BlendTex`, `_MainTex`, `_SampleTex0` |
| `T_fx_mask_309_C_M` | BC7 / sRGB / 64×64 / 7 | `_MainTex`, `_BlendTex`, `_SampleTex1` |
| `T_fx_mask_315_M` | BC7 / sRGB / 256×256 / 9 | `_MainTex`, `_MaskTex`, `_SampleTex1` |
| `T_fx_mask_325_C_M` | BC7 / sRGB / 64×64 / 7 | `_DissolveTex`, `_SampleTex1` |
| `T_fx_mask_603_c_M` | BC7 / sRGB / 128×128 / 8 | `_MaskTex`, `_SampleTex0` |
| `T_fx_mask_704_M` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_mask_903_M` | RGBA32 / sRGB / 128×1 / 8 | `_MainTex` |
| `T_fx_mask_905_M` | RGBA32 / sRGB / 128×1 / 8 | `_BlendTex`, `_SampleTex0` |
| `T_fx_number_901_Sub` | BC7 / sRGB / 128×128 / 8 | `_MainTex` |
| `T_fx_obj_1101_UI` | BC7 / sRGB / 512×256 / 10 | `_MainTex` |
| `T_fx_red_901_UI` | BC7 / sRGB / 128×64 / 8 | `_BlendTex`, `_SampleTex0` |
| `T_fx_smoke_903_M` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_sousuolan_901_UI` | BC7 / sRGB / 256×32 / 9 | `_MainTex` |
| `T_fx_star_202_D` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_star_hx_03_gfx` | BC7 / sRGB / 128×128 / 8 | `_MainTex`, `_MaskTex`, `_SampleTex0` |
| `T_fx_tiao_901_Sub` | BC7 / sRGB / 256×64 / 9 | `_MainTex` |
| `T_fx_tiao_902_Sub` | BC7 / sRGB / 512×256 / 10 | `_MainTex` |
| `T_fx_time_901_Sub` | BC7 / sRGB / 512×256 / 10 | `_MainTex` |
| `T_fx_timeback_901_UI` | BC7 / sRGB / 256×128 / 9 | `_MainTex` |
| `T_fx_trail_174_D` | BC7 / sRGB / 512×256 / 10 | `_MainTex` |
| `T_fx_ui_903_UI` | BC7 / sRGB / 256×128 / 9 | `_MainTex` |
| `T_fx_ui_hud_902_UI` | BC7 / sRGB / 512×256 / 10 | `_MainTex` |
| `T_fx_window_901_UI` | BC7 / sRGB / 256×128 / 9 | `_MainTex` |
| `T_fx_window_902_UI` | BC7 / sRGB / 256×128 / 9 | `_MainTex` |
| `T_fx_window_903_UI` | BC7 / sRGB / 512×256 / 10 | `_MainTex` |
| `T_fx_wire_ramp_D` | BC7 / sRGB / 128×4 / 8 | `_BlendTex`, `_SampleTex2` |
| `T_fx_words_901_UI` | BC7 / sRGB / 512×256 / 10 | `_MainTex` |
| `T_fx_words_902_UI` | BC7 / sRGB / 128×64 / 8 | `_MainTex` |
| `T_fx_words_903_UI` | BC7 / sRGB / 512×256 / 10 | `_MainTex` |
| `T_fx_color_201_C_D` | BC7 / sRGB / 128×4 / 8 | `_BlendTex`, `_SampleTex2` |
| `T_fx_color_207_C_D` | BC7 / sRGB / 32×16 / 6 | `_BlendTex`, `_SampleTex1` |
| `T_fx_flow_104_M` | BC7 / sRGB / 64×64 / 7 | `_MaskTex`, `_SampleTex0` |
| `T_fx_flow_119_M` | BC7 / sRGB / 128×128 / 1 | `_MaskTex`, `_SampleTex0` |
| `T_fx_flow_121_M` | BC7 / sRGB / 64×64 / 7 | `_DissolveTex`, `_RefractTex`, `_SampleTex1` |
| `T_fx_flow_138_M` | BC7 / sRGB / 256×256 / 9 | `_BlendTex`, `_SampleTex0` |
| `T_fx_flow_146_M` | BC7 / sRGB / 512×512 / 10 | `_DisturbTex1`, `_SampleTex0` |
| `T_fx_flow_17_M` | BC7 / sRGB / 64×64 / 7 | `_MainTex` |
| `T_fx_flow_18_M` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_flow_26_M` | BC7 / sRGB / 64×64 / 7 | `_DissolveTex`, `_SampleTex1`, `_SampleTex3` |
| `T_fx_flow_810_D` | BC7 / sRGB / 128×128 / 8 | `_BlendTex`, `_SampleTex1` |
| `T_fx_flow_902_M` | BC7 / sRGB / 64×64 / 1 | `_OffsetTex` |
| `T_fx_glow_105_D` | BC7 / sRGB / 128×64 / 8 | `_MainTex` |
| `T_fx_glow_115_D` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_hit_123_M` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_lizi_107_D` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_mask_117_c_M` | BC7 / sRGB / 128×128 / 1 | `_MainTex` |
| `T_fx_mask_119_M` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_mask_151_M` | BC7 / sRGB / 128×128 / 8 | `_MainTex` |
| `T_fx_mask_21_C_M` | BC7 / sRGB / 256×256 / 9 | `_MainTex`, `_MaskTex`, `_SampleTex0` |
| `T_fx_mask_304_M` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_mask_401_M` | BC7 / sRGB / 256×128 / 9 | `_MaskTex`, `_SampleTex0` |
| `T_fx_mask_504_M` | BC7 / sRGB / 64×64 / 1 | `_MaskTex`, `_SampleTex1` |
| `T_fx_mask_gfx_01` | BC7 / sRGB / 128×128 / 8 | `_MainTex` |
| `T_fx_mask_gfx_02` | BC7 / sRGB / 256×256 / 9 | `_BlendTex`, `_SampleTex2` |
| `T_fx_noise_gfx_001_M` | BC7 / sRGB / 256×256 / 1 | `_DisturbTex1`, `_SampleTex0` |
| `T_fx_ray_308_M` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_ray_902_M` | BC7 / sRGB / 256×256 / 1 | `_MainTex` |
| `T_fx_smoke_100_M` | BC7 / sRGB / 128×128 / 1 | `_MainTex` |
| `T_fx_star_01_b_D` | BC7 / sRGB / 64×64 / 7 | `_MainTex`, `_MaskTex`, `_SampleTex0`, `_SampleTex2` |
| `T_fx_star_07_D` | BC7 / sRGB / 512×512 / 10 | `_BlendTex`, `_MainTex`, `_MaskTex`, `_SampleTex0` |
| `T_fx_star_08_2_D` | BC7 / sRGB / 512×512 / 10 | `_MainTex` |
| `T_fx_star_102_D_M` | BC7 / sRGB / 128×128 / 1 | `_MainTex` |
| `T_fx_star_119_D` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_star_2405_D` | BC7 / sRGB / 1024×1024 / 11 | `_MainTex` |
| `T_fx_star_909_D` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_star_gfx_01` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_fx_trail_103_D` | BC7 / sRGB / 256×128 / 9 | `_MainTex` |
| `T_fx_trail_gfx_01` | BC7 / sRGB / 128×128 / 8 | `_MainTex` |
| `T_fx_trail_gfx_02` | BC7 / sRGB / 128×128 / 8 | `_MaskTex`, `_SampleTex1` |
| `T_fx_trail_gfx_03` | BC7 / sRGB / 256×256 / 9 | `_MaskTex`, `_SampleTex1` |
| `T_fx_trail_gfx_04` | BC7 / sRGB / 256×256 / 9 | `_MainTex` |
| `T_actor_ardelia_hair_01_N` | BC5 / Linear / 2048×2048 / 12 | `_BumpMap` |
| `T_actor_ardelia_hair_01_HN` | BC7 / Linear / 2048×2048 / 12 | `_SplitNormalMap` |
| `T_actor_wulfa_cloth_03_RS` | RGBA32 / Linear / 256×256 / 1 | `_SpecRampMap` |

## 原资源与分支边界

- 原 `_HairBrowMask` 已登记 T24：仅把 Hair PreGB 的 R/阈值选择性裁剪片段接入 Unity Receiver 与 Overlay 接收深度，不加入 Forward 颜色。完整原 Stencil / 五 RT 输出仍是独立边界；HairT 没有原关键词时不因非空图强开。
- 一个纹理对象可能被多个材质/Pass 引用，‘资源数’‘非空槽数’‘当前 Forward 采样槽数’‘可见贡献数’分别统计。历史女管闭包的 39 个 Texture 对象和 50 个主体 Forward 采样绑定是不同口径；当前跨角色对象目录见上表，不沿用历史总数。
- 默认纹理、零权重、关闭关键词、未启用 Pass 都必须记录；不根据资源存在强开分支。

## 维护约定

1. 先保留原材质 DTO、shader variant/program identity、纹理 header/payload/mips 与来源 build，再登记映射。
2. 新材质 shader（未来场景等）在 JSON `shaders` 追加真实源码路径，槽位追加唯一 ID / shader / property；复用 property 名时用 shader 区分。不要改变现有 ID 或已有材质的 property ABI。
3. 在 `families` / `originalProperties` / `channels` / `sampling` / `evidence` 中填写实际证据，未验证项使用 compatibility 或 source-optional，不使用 source-verified。新增材质家族需同时扩展 Inspector 的家族判定。
4. 运行 `python ZMD_URP/Tools~/texture_registry.py --write` 生成表，然后 `--check` 校验材质槽覆盖、重复项、源码消费者、证据链接与生成表一致性。该静态检查不证明 GPU 分支执行或图像一致。
5. 查看器只引用原材质；不得另建第二套‘最终/预览’材质来掩盖材质合同差异。

## 压缩、解压、导入与使用

完整操作、命令与验收要求维护在 [TextureWorkflow.md](TextureWorkflow.md)，与本表共同维护。原始 BC payload 导入优先；PNG 是检查/明确降级路径，不能继承原 mip 链保真结果。
