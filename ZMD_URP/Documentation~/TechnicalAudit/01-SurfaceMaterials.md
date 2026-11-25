# 表面材质分类审核

技术 ID 对应 [techniques.json](techniques.json)。共同入口是唯一 `HoShader/Endfield/URP/Character`，`_MaterialType` 选择家族；Body/Cloth/Face/Hair/Eye/Overlay 是同一链的不同消费者。2026-11-16 清理已移除无原生依据的历史调参和近似效果；正式导入选中原始输入。

## 基础数据与采样（SURF-001、002）

主要实现：`EndfieldInput.hlsl`、`EndfieldNativeSampling.hlsl`，原始资源 importer 与 `EndfieldExternalInputs`。通道、固定 slot 及压缩流程以 Texture 注册表为准。

- D/Base alpha 按家族参与 AO、散射、alpha clip 或透明，不能统一解释为不透明度。
- Body/Cloth 法线 XY 为 `(R*A,G)*2-1`，先重建 Z，再缩放 XY。raw raster N/T 先组合再归一化，之后施加原 front/back factor；Face 选中无贴图的几何 normal 路径。
- 表面 Base/Bump/Packed/Emotion/Highlight/Emission/MatCap 对应原 SampleBias；SDF/RD/RS/skin LUT 的所选分支使用 LOD0；HairLine 是不带两种 bias 的隐式 Sample。
- 独立角色表面输入 → 原生 actor profile → 相机 API → URP 的 mip bias 有独立优先级。当前捕获 -1 不写入 URP `_GlobalMipBias`，不用纹理 `mipMapBias` 冒充 runtime 原始输入。
- 显式静态 Repeat/Clamp sampler 保留原 MinMagLinearMipPoint；ForceEnable 各向异性对资产 sampler 的影响已有独立负例和修复，不能只看 `.meta` 的 FilterMode 下结论。

证据：[SurfaceChannelCoverage](../Archive/2026-11/SurfaceChannelCoverage.md)、[NativeNormalAudit](../Archive/2026-11/NativeNormalAudit.md)、[NativeSurfaceMipBiasContract](../Archive/2026-11/NativeSurfaceMipBiasContract.md)、[WholePsSnapshotAudit](../Archive/2026-11/WholePsSnapshotAudit.md)。正常 decode 和原 block 保留不等于屏幕目标尺度下的全部 minification 已同帧对齐。

## 源颜色属性传递（SURF-003）

`EmissionColorTransport/source-audit.json` 的12次真实执行覆盖秋栗Cloth01三次、佩丽卡Cloth02三次及黎风Cloth02六次；均选PS `c459aece0e923e44`，精确链接 `HGRP/CharacterNPR` native667／ref114。源 `_EmissionColor` 是普通Color（原属性flags0），捕获CB6 byte112存其线性RGBA，byte28是独立亮度；原t19发光图按SampleBias取RGB，再乘该颜色及亮度。目标属性为HDR，直接保存非白作者色会改变实际uniform。

| 选中材质 | 作者RGB → 原CB线性RGB | EmissionStrength |
| --- | --- | --- |
| 秋栗 `M_actor_karin_cloth_01` | `(1,.9254902,0)` → `(1,.838799119,0)` | 2 |
| 佩丽卡 `M_actor_pelica_cloth_02` | `(1,.86019504,.40566033)` → `(1,.710930109,.136869937)` | 8 |

generic `EndfieldFormalActorImporter.ApplyMaterial` 仅对 `chr_0019_karin / M_actor_karin_cloth_01` 与 `chr_0004_pelica / M_actor_pelica_cloth_02` 的 `HGRP/CharacterNPR / _EmissionColor`，在Linear项目从不可变源作者值执行一次 `Color.linear`，保留alpha。8个真实Importer clone的源值、同源重入、disabled及另一材质身份控制通过；8次相同HDR属性、直接include生产 `EndfieldInput.hlsl` 的RGBAFloat uniform probe与物理源CB逐float32 bits相同，不以CPU公式充当颜色期望。黎风白色只作identity控制，不据此推广其它非白颜色。

`scene-gpu.json` 与 `scene-saved-reopen-gpu.json` 各28render通过，使用实际原图与原renderer；秋栗两机位分别改变12／6个HDR像素、最大差.0078125／.0023651123，佩丽卡为221／36像素、最大差.288085938／.116210938。repeat、emission0忽略颜色及完整恢复的RGB／alpha差均0。`material-deployment.json` 仅对两件原mat各替换一行EmissionColor，不调用SaveAssets／SaveScene；5586份Assets范围文件（377mat／3unity／5206meta）严格diff仅这两个目标，其它字节全同。保存后只读重开不注入基线，再现同样贡献与零恢复；scene SHA050e73da…160be4不变。

T14既有发光图的sRGB解码与独立Color uniform转换分别认证；纹理payload、采样合同、亮度、关键词及slot不变。这里闭合两个选中源颜色输入及当前Forward贡献，完整材质、原相机／变形／上游光照及同帧图像仍保持partial。

## Body / Skin（SURF-010）

实现：`EndfieldSkin.hlsl`、`EndfieldLighting.hlsl`、`EndfieldIllumination.hlsl`。女管 Body 不启用 P 图，使用原 body D/N、face RD、skin LUT 以及原始 scalar Specular/Smoothness。

原式保留 shadow-dependent camera-modified H/NDF、`.04*Specular` F0、`.96*(1-metallic)` diffuse energy、CMM 控制的 rim-albedo。RD 的 RGB 色度/亮度恢复与 A 明暗 gate 分开，不能用直接乘 RD.rgb 或普通 GGX 替代。skin LUT 在 Emotion 后、rim tint 前索引。

已通过独立内核、真实 production caller 与选中原完整 PS 对照；开放项为其它皮肤/天气分支、Auto IV、原游戏运行时值和相同原模型变形/镜头的整景比较。额外艺术 SSS 不属于已恢复目标。

## Cloth（SURF-020）

实现：`EndfieldLighting.hlsl`、`EndfieldEnvironment.hlsl`、`EndfieldSpecRamp.hlsl`、`EndfieldClearCoatCore.hlsl`。P.R/G/B/A 分别为 metallic/reflectivity/shadow/smoothness，启用 P 时不额外乘 inactive no-map scalar。RS 是二维线性图，基础U保留原 `mad(alpha,alpha,.0001)` → `1/x` → `D_raw/x` 两次DIV；不可只用代数等价的乘法。V=`roughness*(1-metallic)`，模式选择U为 `mad(mode,mad(NoV,NoV,-baseU),baseU)`。保留原半向量、NDF/visibility 与 CP 控制。

历史女管理员四件服装的涂层均关闭，这只限定这些选中材质及其 whole-PS fixture，不能概括伊冯的活跃涂层。Cloth03 的 alpha test 由源关键词决定，Cloth04 发光使用原黄色 `(1,.8947368,0,1)` 和亮度 3。原 BC6H 反射独立使用 CP16 yaw、LOD 和 rational BRDF。

证据：[WholeClothDxbcParityAudit](../Archive/2026-11/WholeClothDxbcParityAudit.md)、[WholeClothCubemapDxbcParityAudit](../Archive/2026-11/WholeClothCubemapDxbcParityAudit.md)、[Cloth01SurfaceGeometry](../Archive/2026-11/Cloth01SurfaceGeometry.md)、[EnvironmentNativeAudit](../Archive/2026-11/EnvironmentNativeAudit.md)。部分历史 PS fixture 只用 black cube；真实 cubemap 的保真/采样与完整反射图像须分别读证。

洛茜 `M_actor_wulfa_cloth_03` 的RS模式由 `rossi_iridescent_source_audit.py` 精确核定：三捕获draw95／97／96的888个indices匹配原renderer，PS `1c713293230ca0d6` 对应native664／ref111；`_SPEC_RAMP_ON` 开启、CB6 byte16的mode1，t12为Linear RGBA32 256²／1mip。RGB同次样本供主光／点光的F0×RS，环境另保留 `mad(mode,mad(F0,RS,-F0),F0)` 两MAD；Alpha不用，mode／F0不额外钳制。原RS权重为1，导入时不保留旧目标艺术权重.35；unit权重直接使用样本，避免 `(RS−1)+1` 舍入。隐藏或关闭关键词的槽不据此强开；艾尔黛拉Cloth05的休眠mode1是明确负例。ClearCoat仍独立使用自己的RS坐标与F0。

`RossiSpecRamp/NativeOracle` 的64输入／192原GPU job保留8条UV指令、独立direct F0及相邻环境F0链；签名、wrapper与MOV已改，绝非完整原PS。Runtime的128次函数绘制逐RGBA float32 bits相同。真正Forward另140draw通过：128次direct／environment切点逐bits相同，4个空间色带、4个实际Clamp区域与4个禁用RS控制；以Metal1／Reflectivity0和raw颜色注入隔离上游F0作者值与舍入，不冒称完整材质前缀已验。当前洛茜保存材质仍用URP灯光适配，native环境F0只在上述受控caller验通；原RS payload与目标Texture2D资产字节相同，不等于捕获中的GPU资源字节已经导出或原同帧图像一致。实际视角与后续持久化检查见验证记录。

### Clear Coat

`YvonneClearCoat/source-audit.json` 核定10月build的Cloth03三捕获：ForwardLit105／100／99使用PS `9c7e7b7df24d3228`，native838／parameter250；8,622个indices及1,871个位置逐字节匹配10月源网格。当前保存预制件仍用7月几何，该源身份检查不表示生产mesh／skin／pose已对齐。CB6为smoothness .85、metallic .517、NormalMode1和白色CoatColor；t16的T25为512² BC7 Linear／10mip，t15为RS。源与当前Mask／RS完整payload和各mip一致，捕获侧descriptor／顶层CRC佐证不等于导出了GPU完整mip载荷或原像素覆盖。

T25只读R，使用共享BaseMapST UV、显式LinearRepeat与SampleBias（捕获−1），不消费独立Mask ST，严格mask>.001才进涂层瓣。Coat法线保留连续几何／mapped混合，F0为 `mad(metallic,.96,.04)*CoatColor.rgb`，再乘 `(sat(N·V)^2,.5)` 的RS／Clamp／LOD0。主光底层specular乘 `(1-mask*Fresnel)^2`，漫反射透射为 `1-mask²*Fresnel`；点光独立加coat瓣，环境为base IBL加mask×独立coat IBL，两层沿用CP16 yaw。这些源消费与历史女管whole-PS验收分别成立。

生产主光现直接调用 `EndfieldClearCoatCore.hlsl`：alpha=max((1−smoothness)²,1/128)，NDF保留两次MAD、随后平方／DIV与等值返回1；删除旧NoH钳制和denominator epsilon。点光NDF原已保留该链，本轮未改。`YvonneClearCoat/production-gpu.json` 的55个正常同适配器modified-original-token对照逐RGBA float32 bits零差；另1个+Inf raw serializer diagnostic也逐位一致，但缺completed replay、adapter与实际CB上传报告，不提升为第56个同适配器oracle。生产draw56＋旧式诊断draw56的raw比较全匹配，旧式NDF在19行不同；`formalNativeOracleAccepted` 与 `formalNativeReplaySuitePassed` 仍为false，不写成完整NativeOracle或whole-PS通过。

捕获smoothness .85的6个有界NoH控制中，3个能区分旧式舍入：NoH1时源D=1975.52417（`44f6f0c6`）、旧式1975.30969（`44f6e9e9`）；紧邻1下方为1974.59448与1974.38025。额外NoH−1.25等越界反例仅说明算术合同，不能当作实际源栅格输入或实景贡献证据。

`YvonneClearCoat/scene-gpu.json` 的当前保存角色两机位14render通过：原Mask对black改变86,989／64,578像素，white对black改变157,050／131,171，smoothness改变86,947／64,685；alpha差0，repeat／restore精确，scene及材质磁盘字节不变。这验证真实Forward涂层输入与激活，不是旧／新NDF最终HDR差、原主光完整瓣或同帧图像对比。随后 `scene-saved-reopen-gpu.json` 从原保存mat／scene只读重开，不Configure、不注入baseline又14render通过，贡献相同、repeat／restore的RGB／alpha差0，scene／mat SHA前后不变；本轮仅Shader代码修复，不保存mat／scene。湿表面、原几何／蒙皮／相机及完整原帧保持partial。早期独立预制件3,383像素结果保留为历史范围。

### 服装特效发光

莱万汀 Cloth05 在三份抓帧中的 draw 分别为 67、64、71，Cloth02 为 68、65、72，均使用 PS `767af608f84f0728`（原生条目 750）。t22 分别绑定各自的混合图，t21 为原默认白图。两次 3D 展示使用 UV1、Linear Repeat、LOD0 和零滚动。混合图 R 同时控制溶解和两轴 UV 扰动，结果经过 Fresnel 后叠加到发光。T26 和 T27 保留这两项输入。

历史 Viewer 检查逐个切换两件服装关键词，两侧机位均有像素变化且无非有限值；该结果仅覆盖上述静态UV1模式。当前正式 `EndfieldClothVfx.hlsl` 与 `EndfieldClothVfxBinding.hlsl` 已独立恢复原Mesh UV0/UV1选择、主/混合独立ST、扰动、滚动、溶解、Fresnel、HDR叠加和可选整体透明度乘子。Main先选Base-ST后的UV0或UV1，再加Blend.R扰动和XY速度×原时间，最后Main ST；Blend按UseBlendUVSet选择是否复用Main，先ZW滚动再Blend ST。Main/Blend都保留线性Repeat与LOD0；>=1.5的屏幕/投影分支明确未实现，不静默替成UV1。

艾尔黛拉Fur02原PS SHA256 `871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9` 的三份CB/time窗口加控制，共36组原指令夹具。唯一原工程D3D11共117次生产函数/UV边界/时间API绘制通过：颜色与coverage/Fresnel误差0，UV最大1.90734863e-6；实际Character Forward的90次常量/空间RGBAFloat和actor/camera时间传递控制最大误差0。后者以已经独立核对的纯core、源参数与直接采样为参考，测试物料传递；不冒充原BC7、完整原PS或整帧。非平凡Fresnel在函数夹具覆盖，Forward控制用源Bias2/Flip1的Fresnel1分支。另7次实际native Forward绘制以非零普通发光底色、最终alpha=3/16及预乘0/.7/1核对源1276/1277/1440的完整输出与开关差分，最大误差0，可排除漏乘或双乘。

真实FormalImporter的独立GPU检查另发现HDR颜色传递错误：源Fur02 `_VFXColor/_VFXBlendTint` 的非零捕获值遵循普通Color式上传合同；原ShaderLab flags仍未知。源G=.34117934应为CB .0953091383，BlendTint.R=5.992157应为51.3668633；直接赋给本包HDR属性会保留原值。仅对已证实的 `chr_0025_ardelia / M_actor_ardelia_fur_02 / HGRP/CharacterNPR` 两字段，在Linear项目从不可变源执行一次 `Color.linear`，保留A，不改变其它角色合同或Shader属性flags。真实私有ApplyMaterial应用两次、原Properties/CBUFFER探针共18次观察：修复前最大45.3747063，修复后0，原始输入/属性块hash都留在 `cloth-vfx-color-transport-gpu.json`。三帧全零的FresnelColor保持源值，仅作为零值保留控制，不外推其非零颜色传递规则。Importer另有5组UV边界/源关键词优先级控制，且缺少原始贴图字典与表面输入合同的Ardelia内存材质，其Fur/Dye/VFX均保持关闭；这些是未满足合同的发布门控检查，不是完整材质已发布。这是fresh内存材质检查；没有据此宣布保存的完整艾尔黛拉Fur或原帧已完成。 新能力接入后，`cloth-vfx-akekuri-reimport.log` 的13/13材质、32原图重导以及 `cloth-vfx-saved-scene-gpu.log` 的完整保存场景Fur/Role/Rim/Overlay/early-depth回归均通过；这同时回归了前述独立Fur no-map法线入口。

## Silk / 丝织物（SURF-021）

赛希三帧的 PS `bb456dacd421499c` 均精确对应 `HGRP/CharacterNPR` LOD600 ForwardLit native696、parameter134（serialized slot3 / row174），PS SHA256 `4D824BF8B7339CC1D12449C4EA9CC52082A1B6AEBDCA948D467E0EA17D58D245`。反射直接沿同一 serialized 行链接，不由关键词相似度推断。

`EndfieldSilk.hlsl` 保留 Base.A×BaseColor.A 的厚度、`1.05−saturate(N·V)` 的指数颜色覆盖、独立干湿底色/暗部底色混合、映射法线下的 Gram–Schmidt 切线，以及原服装半向量加 `View×SpecularValue` 后的双轴 NDF。丝光瓣相加于原 cloth 各向同性瓣；不以通用 GGX 代替。额外点光在原程序中仍使用原 skin/cloth 路径，并不使用这个主光丝光瓣。

原赛希 Cloth03：`_SILK_STOCKINGS` 开启，Advance=0、mask 空、Min/Max=0/.9、AnisoDirection=−.04、SpecularInt=.2、SpecularValue=1.7。三帧材质窗口 SHA256 均为 `1B0E78EE49458F93E34D41B10BCB30FEFBADF13E7F9574850AC07DD389702165`；Color 的源 sRGB `(.19215685,.19215685,.2)` 对应捕获线性 `(.03071344,.03071344,.03310476)`，目标使用普通 Color 上传，禁止再手动线性化。三帧 CP10.x=0、所用 instance row13 的 weather bytes=0，实际选择干燥分支。

边界：目前只把干燥 showroom 分支接入实际材质；湿润参数纯材质函数保留，但 weather-byte、雨纹理法线与雪表面生产者尚未绑定。高级遮罩 T23 为真实源可选槽，赛希当前不启用。静态映射/编译或独立公式测试不等于整角色 GPU 图像验收。

独立 D3D11 验证：`Tests~/ZMD_URP/Tools/verify_silk_kernel.py` 对照固定身份的 exact-symbol 原 PS 表达式切片，覆盖 1024 组厚度/干湿/高级遮罩/粗糙度/切线符号与 NDF 等值分支，共 16,384 个 float；最大绝对差 `1.1920929e−7`。这是自行编译的受控 compute 切片比较，并非原始完整 PS 字节码或 Unity caller 验收。原始数据及详细运行结果留在本机 `D:/ZMD_unpack/work/seraph_20261116/silk-kernel-v2/report.json`，不随包分发。

## 最终材质调色（SURF-022）

莱万汀 `M_actor_laevat_cloth_03` 的三捕获实际Forward draw97／88／98均绘制原Cloth03的10,698个indices，PS `168c2bd7f2a0ccdb` 精确链接 `HGRP/CharacterNPR` native675／ref117，原DXBC SHA256为 `135b25965ed786752775596a86f4069f58942eae340be4d143d291eea9429680`。PS CB6实际绑定firstConstant227472／32 constants，即物理pool byte3,639,552的512字节窗口；三帧窗口SHA均为 `115af0699656f84d89d6921ad47e953e77db1d37016678011d1b37511002c3ea`。row3=(enable,brightness,saturation,contrast)=(1,1,1,1)，row4.xy=(width,intensity)=(.7649999857,2.49000001)，row8为白色／alpha0，row9为线性红rim。源开关实际启用，不能由BlendAlpha0判为无贡献；Emission非零存储值对应的独立发光关键词仍关闭。

`EndfieldVfxColorAdjustment.hlsl` 在全部punctual光累加后、exposure之前消费完整RGB与signed `dot(view,shadingNormal)`；按原顺序执行饱和度、对比度、亮度、颜色替换，再加rim。enable严格大于.5才入分支；BlendAlpha只控制颜色替换，不控制rim。原2254–2276含gate／endif共23条指令，内核2256–2275共20条，保留原DP3／ADD／MUL／6条MAD／DIV顺序，仅NoV与rim插值因子saturate，不额外钳制RGB、width或intensity。这是材质最终光照尾部，与 `EndfieldOverlayCore.hlsl` 原有独立blend／alpha分支及CP／NPR Rim tint分别认证。该核无纹理指令，无新增slot或注册表条目。

捕获rim RGB为 `(.1953312904,.01820767857,.01820767857)`，对应作者色 `(.4792453,.14377354,.14377354)`。本轮Laevatain专用 `EndfieldLaevatainFormalImport.ApplyMaterial` 仅对选中 `M_actor_laevat_cloth_03 / HGRP/CharacterNPR / _ColorAdjustmentRimColor`，在Linear项目从不可变作者值执行一次 `Color.linear` 后赋给目标HDR属性，保留alpha；其它字段／材质及Overlay颜色合同不据此改变。`importer-checks.json` 的4个真实入口clone检查通过，作者色转换对三份捕获CB的实际最大误差0；同源重入不二次linear、禁用开关及另一真实材质身份均通过，原内存材质与scope磁盘字节不变。该项是Importer传递检查，无GPU绘制或保存；generic Importer本轮无新增Laevatain转换。`source-audit.json` 的production hashes冻结修复前缺口快照，不充当当前生产hash。

`LaevatainVfxColorAdjustment/NativeOracle/result-audit.json` 的44个原token GPU job与 `production-gpu.json` 的44次生产纯函数绘制，RGB逐float32 bits相同；生产alpha=1另独立逐位核对，原oracle的A只是r13.w观察值。wrapper／签名／MOV切点已改，RGB／signedNoV是控制输入，不是完整原PS或原像素重放。禁用与.5阈值、BlendAlpha0／1、BSC、NoV／width阈值、width0／1及intensity等均覆盖；未过滤非有限值，但这44组的实际输出全为finite，不宣称已验证其它非有限类别。

临时捕获参数的实际Forward两机位14render已通过：BlendAlpha0下rim分别改变26,583／32,961个HDR像素，最大差.4124756／.395751953，alpha差0；repeat、enable0对照和完整恢复差0，scene／material磁盘SHA不变。`material-deployment.json` 随后通过定点文本插入五项scalar与一行RimColor、同步ImportAsset完成部署，不调用SaveAssets／SaveScene；377材质、3场景及5206meta范围内仅Cloth03改变，原enable／blend及其它字节保留。该材质8055→8328字节，SHA be39f09f…fd1ec→e1785b5c…63703b4。

`scene-saved-reopen-gpu.json` 已从磁盘重开，再两机位14render通过；六项scalar与颜色RGBA逐位读取保存值，不注入基线。rim贡献与上述计数、最大差相同，alpha及repeat／enable0控制／完整恢复仍差0；材质SHA e1785b5c…63703b4与scene SHA050e73da…160be4前后相同。保存部署及当前Forward贡献已限定通过；原变形、相机、上游光照、原纹理采样与整帧仍未闭合，SURF-022及整体保持partial。

## Face（SURF-030、031）

Face 固定使用恢复的皮肤公式与原生 wrapped SDF；GooAngle 等历史解法及其选择参数已删除。SDF 从动画头部 frame 计算投影/左右镜像，保留 camera/light wrap、平均 RG 阈值和 CMM.G 与几何 NoL 的混合。不能用 SDF 来消除真实头发/面罩遮挡。

CMM 是一份原 linear-clamp implicit-mip 样本，R/G/B 分别参与原 rim/geometry/specular 门控；不另造全局脸部阴影开关。Highlight 保留 XY 偏移和 RGB，只进主光；Emotion 是 `_EMOTION_MAP` 真 keyword 下的 2×2 atlas 替换/alpha blend，不能以绑定贴图自动启用。Face 额外 CP14/15/16.z Rim 与 CP8/9 AutoRim 不合并。

证据：[SkinNativeAudit](../Archive/2026-11/SkinNativeAudit.md)、[WholeFaceDxbcParityAudit](../Archive/2026-11/WholeFaceDxbcParityAudit.md)、[SecondarySpecularNativeAudit](../Archive/2026-11/SecondarySpecularNativeAudit.md)。运行时 expression 索引/混合、原游戏相同 pose 与机位仍未闭合；constructor fallback CP14=0 不代表所有时刻无 Face Rim。

## Hair / HairT（SURF-040、041）

实现：`EndfieldHair.hlsl`、`EndfieldHairCore.hlsl`。HN.RG diffuse normal、BA specular normal，P.R 选择各向异性参考 frame，P.G reflectivity，P.A 次瓣。原主瓣 200-power RS 坐标、strict ToH>0 gate、次瓣 exponent/抑制、2^-14 主 half guard、Line 乘性压暗/饱和度与 Stroke signed R shift 均分开。贴图存在不自动打开 `_STROKE_ON`；女管 Line 开启、Stroke 关闭。

HairT 使用自己的已经 directional-strengthened scene R/role G，不能读 opaque raw RG 或重复应用 role strength。其独立 receiver pass 和原 alpha/深度状态不能由普通 Transparent 模式推断。split BA specular normal 不随 diffuse normal 做 backface flip。

证据：[HairCoreNativeAudit](../Archive/2026-11/HairCoreNativeAudit.md)、[WholeHairDxbcParityAudit](../Archive/2026-11/WholeHairDxbcParityAudit.md)、[WholeHairTDxbcParityAudit](../Archive/2026-11/WholeHairTDxbcParityAudit.md)、[HairTShadowInputsAudit](../Archive/2026-11/HairTShadowInputsAudit.md)。已知 dry 程序没有独立 height-darkening 证据，不能补自创高度渐变并称原生。原完整 pre-depth/眉眼穿发、所有材质 variant 和原 GPU palette 仍未整体复现。

艾尔黛拉普通N／双法线HN变体另有 `hair_normal_variant_source_audit.py`：三捕获×Hair01/HairT/Hair02共9个实际绑定，原PS/VS、CB窗、sampler、每级mip SHA和源顶层创建CRC均核对。Hair02 draw111（PS `a413674795cbc539`、native228/ref51）在关闭 `_SPECULAR_NORMALMAP` 时读 `_BumpMap=T_actor_ardelia_hair_01_N`，BC5 Linear2048²/12mip，CRC `02feab47`；RA解码中A硬件为1，所以保留现有RG diffuse核即可，spec复用已翻面的diffuse。Hair01/HairT启用该关键词，使用BC7 Linear同尺寸/级数的 `_SplitNormalMap=...HN`，CRC `7e20b792`，RG/BA分别为diffuse/spec，spec不随背面翻转。三者均共用BaseMapST后的UV和bias−1，不读独立Bump/Split ST。

原材质同时保存两个槽；Importer现在按源编译关键词选择，休眠项单列为 `inactiveTextureSlots`，不再由JSON后序覆盖。22个已保存Hair材质中只发现Hair02实际错绑异图；Wulfa的双槽同指一张BC5，不误报为错误。原工程 `hair-normal-selection-micro-v2-gpu.log` 通过9个真实ApplyMaterial场景（含正反槽序、两个scalar/keyword冲突和no-map政策控制）与90次正式HairSetup采样cutpoint绘制；真实原BC5/BC7全链payload SHA核对，独立期望纹理/偏差采样差0，法线最大差1.19e−7，脏独立normalST差0。此处未恢复或证明Hair02的原始no-map程序、完整Forward或最终帧，随后 `hair-normal-selection-saved-scene-gpu.log` 正式重导18/65并从唯一保存场景验证10次Forward：N对旧错误HN的全身/头部近景分别变化91/413像素，最大HDR差.0991211/.0698242，恢复HDR/alpha差0；Role13/Spot10/1灯/2透明Hair保持，scene文件SHA未变，同场景秋栗回归通过。

### HairBrow 选择性接收片段（SURF-042）

固定槽 T24 `_HairBrowMask` 来自 Hair 的 `_DRAW_UNDER_BROW` PreGBuffer 分支，不是 Forward 漏用的颜色图。早期已定位的同 shader 族原 PreGB draw49 在 t2 上以 LinearClamp、原 SampleBias 采样 R，并执行 `discard(R−_HairBrowMaskThreshold<0)`；保留片段的 normal metadata.w 为 1。原 Hair/HairT Forward 的 exact-symbol PS 不声明或采样此图。赛希 Hair 原材质启用该关键词、阈值 .5；HairT 虽保存同图与阈值，但没有此关键词，不能因非空槽强开。

`EndfieldCharacterReceiver.hlsl` 的 `EndfieldReceiverClip` 将这段选择性裁剪接入 Unity live receiver adapter，同时作用于 Receiver 身份/法线/深度与 Overlay 接收深度；采样保留原 UV、线性 Clamp 和 native mip bias，不增加 ST，也不改 Forward 颜色。 这仅描述该旧适配：艾尔黛拉 Hair730 的实际 PreGB47 为 LinearRepeat，不能把 Clamp 推广到整个 PreGB 家族；独立 native PreGB 按其已核变体使用 Repeat。Inspector 用独立紧凑折叠栏与一行遮罩/阈值维护原开关。此项为原 PreGB 选择性 mask 片段加 Unity 适配，尚不证明完整原 Stencil、五 RT 输出、原调度或赛希同帧 PreGB/图像一致，登记为 partial / source-optional。

本机证据：`Tests~/ZMD_URP/Research/NativeSceneInputProducerV1_20261115/prepared-v4/shaders/draw49-ps.hlsl` 保留原 PS 算术（只改资源别名）；该研究目录根部的 `actual-config-bindings-v2.json` 记录 `_HairBrowMask` 资源身份。赛希当前开关来自其 `unity_material_inputs.json` 原材质 DTO，而不是由上述旧女管帧推断。后续需在原机位动作下分别验证开启/关闭的接收覆盖、Overlay 合成及 HairT 不被误裁剪。

秋栗原 opaque Hair 的 `_ZTest=3`（Equal），HairT 为2（Less），二者 `_ZWrite=1` 且共用源 submesh0。普通预览硬件 LEqual 适配不能代替原选择性 PreGB Equal。已安装原生光照的秋栗 Hair 现用 `_HairNativeDepthEquality` 读取同相机 Receiver 的 R32 raw depth，以精确 `SV_Position.z == receiverDepth` 保留该依赖；HairT 不开此门，Forward 仍不新增 HairBrow 纹理采样。Receiver 和 Forward 共用 `EndfieldVertex`，图资源由 opaque pass 的全局纹理依赖声明消费，有效位在每个相机前后清除。原遮罩在当前前视姿态的 on/off 颜色差为0；实际网格换黑色 PreGB 遮罩并停绘 HairT 后，Equal/LEqual 控制改变39,839像素，确认门有效。此为当前 Unity receiver 的选择性深度适配，未恢复完整原生 PreGB/MRT/Stencil；仅在唯一 D3D11、单采样 Game 相机验收。保存该 hidden 门的材质依赖有效 Receiver，相机缺该产品、SceneView 或材质小球会裁掉 opaque Hair，不能当作独立预览已支持。

### 秋栗耳朵与尾巴薄壳（SURF-043）

Build `20261016_66da2b09`，秋栗抓帧 `031607`。头发 draw 83/99 分别是 Hair/HairT，使用独立的 `HGRP/CharacterNPR_Hair`；薄壳 draw 102 是 `HGRP/CharacterNPR` 的 `_CHARACTER_FUR` ForwardLit，VS `1a35d3c7704c57ff`、PS `587dae3af5b76673`。原头发的有效队列为 2450/2985，HairT 不参与原普通 DepthOnly 和 ShadowCaster。原 HairT 描边 draw 100 仍需按单独调度和程序验收。

主体 Forward 的原 PS 静态采样清单如下。计数以 exact DXBC 中真正用于采样的 PerMaterial 寄存器为准，不把 DTO 非空槽直接算成运行消费者，也不证明动态分支逐像素都执行。

| Draw | 原材质 | PerMaterial 采样绑定数 |
| --- | --- | ---: |
| 76 / 77 / 78 | Body / Iris / Brow | 4 / 3 / 3 |
| 79 / 80 / 81 | Cloth01 / Face / Fur02 底面 | 6 / 7 / 4 |
| 82 / 83 / 99 / 102 | Cloth02 / Hair / HairT / Fur01 薄壳 | 4 / 7 / 7 / 6 |

十次绘制合计 51 个采样绑定，对应 28 个源纹理对象名、27 个 GPU hash（Body RD 与 Face RD 内容相同），而 DTO 的非空槽为 61 个。32 张原图中，两张 `common_eyeshadow` 是独立 Overlay 消费者，`karin_hair_01_ST` 属于独立 Outline，`common_hairst_01_ST` 的原 `_STROKE_ON` 关闭；不能为凑齐 Forward 槽而强开。Hair/HairT 七张实际材质图的格式、尺寸和 mip 均与本帧描述符吻合；Fur 的 D/P/RD/RS/Dir 也吻合，差异集中在下述 FurMap 驻留尺寸。索引链为 `original-shader-fnv64-index.json` → exact DXBC → `character-program-links.json` → 原 PerMaterial reflection。

`S_actor_karin_fur_01_lod0_20` 使用一个蒙皮 Renderer。材质槽 0 的 `fur_02` 是 520 顶点、2,862 索引的底面；槽 1 的 `fur_01` 是 19 层、9,880 顶点、54,378 索引的透明薄壳。每层以源 `TEXCOORD1.x` 的 `layer/19` 编码，底面为 0。draw 102 从索引 2,862 开始，只绘制一个实例；保留源壳网格，勿生成附加壳层。该 draw 使用背面剔除、深度比较 LEqual、写入深度以及 SrcAlpha/OneMinusSrcAlpha。

原干燥分支以 T28 `_FurDirMap`.A 在顶点阶段按原 UV0 和 LOD0 控制外推长度。位移为 `0.01 × 2.34 × layer × A`，方向沿归一化世界法线弯向世界下方，重力强度 .45，弯折权重为 `0.5 × (1−N.y) × layer`。片元方向图按 BaseMap ST 的逆式取回 UV0；噪声图则保留原 VS 已应用 BaseMap ST 的 `baseUV`，以方向图 RG 驱动 `(baseUV − layer × .005 × (2×RG−1)) × FurMap_ST.x + FurMap_ST.zw`。原式不消费 ST.y；本材质 x=y=100。方向图 B 与 T29 `_FurMap`.R 相乘作为覆盖噪声。覆盖阈值从 .05 到 .525 随层深变化，平滑区间是阈值 ±.25 并钳制到 [0,1]；覆盖乘 `dot(N,V) − .475 + 1 − layer³` 后饱和，Alpha 低于 .003 的片元被裁剪。原 Packed.B 乘 `lerp(.636,1,layer)`。这些数值来自原 draw 常量，避免使用取整后的材质表显示值。

两张图以 BC7 Linear 保留源数据。方向图 t15（VS t1）为 512×512、10 mip；噪声图 t14 抓帧描述符为 32×32、6 mip，同名源资产为 128×128、8 mip。三份抓帧都没有该纹理字节，不能声称捕获字节相同。`EndfieldAkekuriFurMipSource` 为薄壳创建角色局部 `T_actor_karin_fur_01_M_Stream32_SourceMip2.asset`，从完整原载荷偏移 20,480 直接复制 mip 2–7，共 1,392 字节，不解压、重压缩或生成 mip；子链 SHA256 `7BE044A124B667CECCDEDD62CEFCD60102CAED180A319005CFABB0A5DFA322D1`。完整 128² 原图保留，派生图仅是 source-derived capture-size candidate。

顶层来源现有进一步佐证：`fur_resident_hash_audit.py` 从三帧实际 `.dsc` 与绑定日志复算创建资源 hash，源 mip2 的32²顶层1,024字节与44字节 D3D11 描述符连接后的 CRC32C 为 `e7ee6624`，与031543/031607/031629的t14均吻合。独立正对照t15方向图=`af5bff70`、t19 BaseMap=`78b8b7d4`也全部匹配，共9/9；仅描述符或整条1,392字节链都不匹配，修改顶层一字节即失败。修改低mip仍得到相同hash，证明本方法不覆盖低mip。缓存XXMI源码支持DataHash→DescHash链，但缺具体函数体；当前缓存配置为texture_hash=0/track_texture_updates=0，也不能证明每帧历史配置。结论限于32位非加密创建hash对顶层来源的有力佐证，不能升级成完整捕获链或更新后GPU字节的SHA一致。逐项证据与负例见 `TestResults/AkekuriFurNative/fur-resident-hash-audit.json`。

PS 的 `_GlobalMipBias` 是 `ShaderVariablesGlobal` b1 row26.x 动态输入，本帧为 −1，不能固化进可复用 Fur 核心。两个片元采样继续使用已有角色 profile → 相机 native override → fallback 的 native sampling transport；`EndfieldAkekuriCapturedLighting` 从校验过的抓帧窗口建立完整可发布 profile，传递该值。VS 方向图长度读取独立为 SampleLevel(0)。D3D11 当前场景验证读回毛壳 MPB 为 `(1,-1,0,0)`，完整 128² 与 32² resident slice 在同机位尾巴近景改变 29,314 个像素。原 `.rdc` 和同帧最终颜色仍缺失。

生产路径为 `EndfieldFur.hlsl`、`EndfieldGeometry.hlsl`、`EndfieldIlluminationBinding.hlsl`，材质导入由 `EndfieldFormalActorImporter` 的原关键词控制。位移只改变光栅位置，光照和视向保留外推前的载体世界位置；边缘覆盖使用未再归一化、未翻面的插值法线。TT 在原生主光相机包裹和 CP grade 偏移之前执行 `clamp(dot(N,L)+layer×.166,−1,1)`，AO 继续传入 Cloth 主光 direct/fallback/specular gates。选中变体的 Fur Color、Dye、Noise、Sharpen 均关闭；未启用槽不能作为待补颜色图或自动开关的依据。

同一原 PS 内现已恢复三项材质参数语义：`_FurColorEnable` 与 `_FurColor.rgb` 以 `albedo *= lerp(1, color, saturate(layer×enable×.5))` 在暗部底色之前染色；`_FurSharpen` 将层阈值向其平方根插值后才执行原 ±.25 平滑；`_FurDirMapEnable` 只连续缩放 RG 流向，VS 始终取 A、PS 始终取 B，零值不关闭整张图。Importer 保留秋栗的 ColorEnable/Sharpen=0 与 DirEnable=1，Inspector 使用独立紧凑行和悬浮说明。

`ZMD_viewer/Tests~/fur_instruction_oracle.py` 通过 `D3DDisassemble` 读取 SHA256 锁定的原 DXBC，执行原指令的寄存器写掩码与 swizzle，而不是把生产 HLSL 抄作参考。覆盖/流向基线1,320组、TT300组、位移240组，以及恢复变体的324组和染色25组均通过，最大覆盖误差 `1.42e-7`、UV误差 `5.59e-6`。15组从原指令生成的独立恒值纹理夹具在唯一工程 D3D11 调用生产 Fur 函数，最大覆盖误差 `2.99e-8`、位移误差 `7.46e-9`，阈值/染色无可测误差。结果分别为 `TestResults/AkekuriFurNative/fur-instruction-oracle.json`、`fur-material-gpu.json`；该验证不覆盖实际采样器、mip 选择、完整 PS 或原帧图像。

上述简化的干燥公式还有明确实例边界：本帧 instance byte131328/256 的 row13 uint4 全零，SHA256 `e9dbd660606f0e06f3e17cf9cf422879e83537e2de6f3ed735ceb09bb9b925e4`；globals row120.x=0，因此不能误用 row120.y 的全局 packed65280。原程序另有实例雪/地面 mask、FurNoise 随机流向、重力和 TT 调制，当前并未恢复这些非零分支。它们在本帧退化，不构成本帧新增效果；后续非零变体必须带原实例输入单独恢复，不能静默沿用零 mask 简式。

另以 `EndfieldFurSamplingProbe` 在原工程 D3D11 直接调用生产方向图/噪声图采样函数，11项 mip 哨兵和空间色块检查通过，最大误差为零：角色 profile 优先于相机 native override，随后才回落 URP bias；正/负偏移不重复叠加；小数 LOD 选择单一最近 mip；越界 UV 按 Repeat 且在接缝线性插值。测试故意把纹理对象设为 Trilinear/Clamp 或 Point/Clamp，确认生产显式 sampler 不依赖这些对象设置。原 reflection168 的 `s_linear_repeat_sampler` binding=`0x0001ff03`、info=`0x00010001`，对应本变体的 VS s0/PS s1；实际纹理读取仍为原 SampleLevel(0)/SampleBias。`TestResults/AkekuriFurNative/fur-sampling-gpu.json` 记录逐项值。这补足采样语义检查，不证明合成哨兵与游戏 BC7 像素或流送内容相同。

毛壳角色阴影另按原 PS t5/s2 恢复为九比较 5×5 tent，直接在 Forward 读取当前 D16，撤掉原来借用的 Gather16→HairT RG8；保留连续角色 G 给主光和 AutoRim。它不新增材质贴图槽，也不改变 T28/T29 的颜色空间或 mip。原 DXBC tap 参考与生产函数在同一实际 D16 图上的21组 D3D11对照最大误差0；仅表示这些角色核输入通过，完整原帧尚未验收。bias、几何法线、strength、相机生命周期与复现工具见[渲染阶段档案](03-RenderFeatures.md#秋栗材质顺序与透明薄壳阴影)。

`EndfieldAkekuriCapturedLighting` 还保留 CP0–16、原方向光 globals、共享 BC6H cube 和 7 个有效局部灯，NPR kinds 为 `0/0/3/0/1/3/4`。灯的 binning 并集只有 `0x7f`，后续缓存记录不参与本帧。实例矩阵的原 4° 旋转与 `(-300,300,-300)` 平移保留在 `actor.localToWorld × diag(-1,1,-1) × draw.inverse` 中；各 Renderer 的骨骼参考帧单独设置，不能把耳尾 Fur 的 Spine 参考骨改成 Head_Local。影卡合成、九槽角色投影、两组各八槽 Rim 投影，以及透明毛壳自己的几何阴影解析见[渲染阶段档案](03-RenderFeatures.md#秋栗材质顺序与透明薄壳阴影)。

本机源证据：`D:/ZMD_unpack/work/perlica_lifeng_akekuri_capture_comparison.json` 及 `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/HGRP_CharacterNPR/0BCE34C4E2053E6AF71B348647C3129946CCC2FDFD254CCF71153FACC7B0E98E.dxbc`（native entry731、reflection entry168）。CPU 元数据、单一材质公式、当前场景 GPU A/B 与原整帧图像是独立证据。新增链的当前相机检查已通过，包括各阴影开关和 early PreDepth 主深度传递；状态仍为 partial：原帧颜色、原游戏动态光照/流送、非零 Noise/实例变体、HairT 后段描边颜色，以及更多姿态下的透明遮挡还需对齐。实际结果见[验证记录](../../../ZMD_viewer/Documentation~/Validation.md)。

**后续活跃变体证据：艾尔黛拉。** `M_actor_ardelia_fur_02` 的三帧确实绑定 runtime PS `6c2a09200fc882b9`，对应 native769/ref198、DXBC SHA256 `871A71CA1C5B93F113083FCA06E91AFF1D177CC327B445E0891770AAC5197EE9`。三个实际 CB6 窗口均为 byte3674624/768、相同 SHA；Noise=1、DyeIntensity=.644、Sharpen=1，不能继续套秋栗的零分支。Dye 为独立 t15/s1 的 RGB SampleBias，恢复 UV0 后应用独立 DyeST；关键词 `_CHARACTER_FUR_DYE` 是编译门，所选 reflection 没有额外 `_FurDyeEnable` uniform。层染色后按原 MAD 顺序实现屏幕式融合，再构造暗部底色；A不消费且不改变原alpha。图为 `T_actor_ardelia_fur_01_D`、BC7 sRGB 2048²/12mip。其方向图 t16 也是 BC7 sRGB 512²/10mip，与秋栗 Linear 不同，须保留各自 sidecar，不能按槽名强制颜色空间。

`fur_variant_source_audit.py` 可复跑源选择/窗口/描述符核查：Dye144组、432通道最大误差 `1.19e-7`，Noise TT648组最大 `4.60e-8`，输入纹理值为注入的已解码样本。三个实例的 row13 uint4 均为零、global row120.x=0，terrain/snow/rain mask 在这些帧休眠，不能因原程序包含分支就误记为活跃。Noise 另有层 hash 流向和向1.15调制的 TT 两个消费者；t14.R是毛噪声，不是AO，CPU sin不能作为GPU严格随机oracle。

Dye 已由候选晋升正式 `EndfieldFurDye.hlsl`，接入生产 `EndfieldFur.hlsl`、Importer、Inspector 和固定槽 T30 `_FurDyeMap`。保留染色前 base 与层 tint 两个操作数及原 MAD 顺序，不用已舍入乘积重建 `1−B`；关键词决定编译变体，绑定贴图不自动开启，也不改变 alpha。唯一原工程 D3D11 通过208项生产函数/采样检查、31次真实 Character ForwardLit albedo cutpoint（24次源夹具、2次 mip/bias、5次空间 ST 控制，最大误差 `5.96e-8`）及15组原秋栗生产夹具回归。原UV最大误差 `1.49e-8`；合成RGBA32的sRGB解码按编码侧半ULP、过滤按格式精度核对，不能冒充实际BC7回放。最新 `fur-dye-production-v2-gpu.log` 使用 source-audit v2，输入SHA256 `b157c7a428763c1d8264de87055928a2e4a7cb8c8861644f3fb61c727fd1ba88`。Forward通过 MPB `SetVector` 注入原夹具已解码颜色，未验收普通 ShaderLab Color 序列化/Importer颜色传输。Dye发布后秋栗13/13材质、32张原图重导和保存场景薄壳检查均通过，不等于艾尔黛拉整材质或原帧完成。

艾尔黛拉驻留另有独立 `fur-sampler-residency-audit.json`：三帧四图共12/12的实际描述符与源 mip0 尺寸/格式相符；t14 FurMap为512²/1mip Linear，t15 Dye为2048²/12mip sRGB，t16方向图及t20法线均512²/10mip sRGB。源顶层加描述符的创建CRC32C均匹配，分别为 `d45e5c03/71f76e51/abd764c3/05f2621c`。这支持全尺寸顶层来源，不继承秋栗32²/mip2子链；缺捕获像素载荷，仍不证明低mip、创建后更新或完整GPU字节一致。所选PS四图为原 SampleBias(−1)，VS方向图长度独立 SampleLevel(0)，显式sampler为 MinMagLinearMipPoint/Repeat。

活跃法线 t20 已接入：Fur 内的 `_NORMALMAP` 现在独立于 native illumination 走 `(R*A,G)` 重建Z、重建Z后缩放XY与原始未归一化TBN；源无贴图分支在不采样已绑定默认纹理的前提下显式使用几何法线。144组原指令夹具×2个native-light状态、288次生产函数GPU读回最大误差1.19e-7；真实Forward再以15组mapped与1组no-map fixture在光照开关两态下32次验证，最大误差5.96e-8。图格式检查保留艾尔黛拉t20 BC7 sRGB512²/10mip；合成RGBAFloat值注入，未证明原BC7采样、任意插值TBN或最终帧。VFX 的 **t22=Main、t23=Blend**，真实offset `.6100000143`、阈值 `.2222000211`，不是恒零；Blend载荷有145,467个texel的理想线性R超过阈值，这只否定全局判零，不证明可见栅格贡献。MainUVSet=0使用BaseST后的UV0，Blend复用该UV；Main滚动 `(-.05,-.025)×_VFXParams0.w`，三帧w为368.7240/390.3584/403.0835。正式服装VFX现已支持该UV和时间输入，生产函数/Forward/颜色传递的核对范围见前节；`VFXAlphaAffectTotalMat=0` 只关闭整体透明度乘子，不关闭独立颜色叠加。完整材质实例、屏幕UV、Outline及原帧对照仍使SURF-043保持partial；Noise、normal与mesh-UV VFX仅闭合所述受控消费者，不等于完整艾尔黛拉Fur完成。

Noise 已接入正式 `EndfieldFurNoise.hlsl`、覆盖UV、原生主光与普通光照适配、Importer和Inspector。`_FurNoise=0` 保留秋栗原路径；非零时先在方向强度之后加入每层signed hash，再以同一次t14.R调制TT，最终按原MAD将coefficient×layer加到NoL，之后才camera-wrap。横向light保留2^-14的Y，相机仅按XZ归一化；不钳制Noise强度，也不以AO替代t14.R。艾尔黛拉Fur02现仅在8张活跃原图身份完整、三份原始CB1窗口哈希及源material/texture manifest哈希均通过后受控发布；不按角色名盲目放行。已恢复的Noise、normal、mesh-UV VFX之外，其余源材质、场景输入与原帧验收继续独立推进。 `fur-noise-akekuri-reimport.log` 的13/13材质、32张原图重导及 `fur-noise-saved-scene-gpu.log` 的保存场景回归均通过；尾部薄壳52,390像素、Role/Rim开关与Overlay/early-depth控制保持有效，复测差0。

`prepare_fur_noise_native_slice.py` 从原SHEX byte`0x4C1C..0x4D14`逐字节复制8条/248字节，片段SHA256 `987327a1c5ac429b7f1b85dc11006932a3205f8f89e2fb33d929f26397b41df2`，受控I/O wrapper明确 `originalWholeShaderUnchanged=false`。原网格UV1 SHA256 `cf5aa2359dd4da6f7bc28c289c3498d603bf40f05f487bcdd422b1b93f5a113e` 的20个真实float32层号（每层476顶点）加原合成压力层，共123组同设备D3D11源指令GPU oracle与生产函数读回一致，最大误差0；不能拿秋栗i/18层号替代其真实i/19位值。另648组原12条TT指令、16组camera/light gate和246次真实Forward原生grade/空间流向/独立AO控制均最大误差0。报告见 `FurNoiseNativeSlice/fur-noise-{production,tt-production,forward}-gpu.json`。

Forward的独立参考UV来自原指令GPU观测的flow，R取同GPU直接LinearRepeat采样后由原12条指令解释器计算TT。理想float双线性曾与实际Forward出现最大.00037563 grade差；改用同设备采样后误差0，避免将纹理过滤精度误判成hash或TT误差，也没有放宽容差掩盖问题。这些使用合成2×2 RGBAFloat，不证明源BC7、derivative/mip、完整原PS或最终画面。离线preparer的 `gpuExecuted=false` 只指准备阶段；实际执行证据在独立 `result-audit.json`，123/123通过。

## Iris / Brow（SURF-050）

实现：`EndfieldEye.hlsl`。Iris 保留 UV 圆盘、视差 Y×.25、两套伪球 normal、RGBA MatCap 交叉混合、原 highlight 与 alpha scattering。Eye 家族不叠通用 GGX；Brow 是 Eye 家族但没有 iris/MatCap/highlight keyword，不是 Overlay，也不强制 alpha clip。

证据：[WholeIrisDxbcParityAudit](../Archive/2026-11/WholeIrisDxbcParityAudit.md)、[WholeBrowDxbcParityAudit](../Archive/2026-11/WholeBrowDxbcParityAudit.md)。虹膜局部公式不能自动产生“眼睛在头发前显示”，此项取决于深度/身份/调度。

## Overlay / VFX / Outline（SURF-060、070、080）

眼影/眼白影/影卡继续用上述 Character 材质的专用 passes，由专用 Feature 执行原乘法及 PreDepth，详见 [渲染阶段档案](03-RenderFeatures.md)。toppotential VFX 只有原输入闭包与诊断路径，不能把被禁用对象计作完整 VFX 已还原。

CharacterOutline 是反向 hull、FOV/投影宽度、可选 smooth normal/宽度-Z mask、alpha clip 的普通材质 pass，无须新 Feature；它不等于原内部深度边线或所有屏幕描边。


艾尔黛拉实物发布使用 `prepare_ardelia_fur_surface_inputs.py` 从三次抓帧的真实 CB1 binding 提取 byte66048/3328 窗口；三个SHA固定校验，并随原始资产保留。正式Importer再次核验窗口字节、源材质和贴图manifest，才激活Fur02的Fur/Dye/VFX，原始Packed虽已绑定但无关键词而休眠。`EndfieldArdeliaFurInputs` 将bias=-1与capture2绝对VFX时间390.3583984375发布到唯一两槽毛发SMR；选择固定相位便于重现，尚未恢复与动画的时间原点。Fur01继续作为不透明底层，不启用壳几何。其三帧draw86/84/86的原PS `a84606ad5ad04c1d`（native643/ref93、SHA `42749db70cefa084520d48d676491aede57d4bc98b785440229e7d0bb3f15f1d`）在t16读取相同sRGB法线，bias=-1、BumpScale=.54；22条decode/rawTBN/VFACE指令与壳层在180组原指令注入输入上相同。SourcePacked Cloth的表面法线现独立于native-light开关；UnityNormal编码0仍走原路径。唯一工程D3D11的360次生产normal函数读回、120次无Fur的真实Forward normal读回全部通过，最大误差1.19e-7；24次独立raw-interpolant探针验证非单位插值N/T，另有12组UnityNormal编码0旧路径对照。数据来自180组原指令fixture及真实恢复网格的N/T，贴图值注入为已解码RGBAFloat；不冒称原BC7过滤或完整原VS/蒙皮。报告 `opaque-fur-normal-gpu.json`。Inspector保留原格式说明，Normal Scale改为Float以容纳原始2.12而不被Range上限2约束。这份早期表面检查使用 `_NativeIllumination=0` 的URP预览光照；当前保存材质已由下述capture2原生光照安装替代。旧表面结果本身不提升阴影／Outline或原帧合同。

Body、Face、Hair 按材质家族选择对应的局部公式。Character 贴图槽以注册表为准，包括 Silk 可选槽 T23、HairBrow 接收槽 T24、Clear Coat 遮罩 T25、服装特效 T26–T27、毛皮薄壳 T28–T29 和染色图 T30。历史公式的研究证据保留在归档。

艾尔黛拉capture2原生光照输入由 `ardelia_captured_lighting_audit.py` 固定：13项物理binding、实际8灯bins、Rim index5的shadow944、共享BC6H CharInfo cube的48个face/mip切片和palette根都有来源。`EndfieldArdeliaCapturedLighting` 已在原场景安装12个普通Surface SMR／14个材质的独立profile和8灯；原FX与两个Overlay renderer排除。9个Surface与2个Hair参考系使用原rootBone PPtr和C=diag(−1,1,−1)，完整instance矩阵保留约2°Y旋转；3个Cloth参考系因静置rest差异不发布，相关auto-Rim消费在源CP8.rgb=0下休眠。CP11及灯列表仍冻结于捕获，不代表动作时序、动态cluster或所有15个参考系一致。正式重导18/18材质、65原图已保留14个native标志和源caster模式；实际GPU验证结果独立记录于Viewer验证表，源输入通过不等于完整BSDF或原帧通过。

实物验收 `ardelia-fur-actual-scene-stabilized-gpu.log`：原工程23次绘制通过；9520顶点／20层、9个已绑定槽中8个活跃消费者、bias=-1及绝对time390.3583984375均核对。默认机位/正侧近景的Fur、Dye、Noise、normal、VFX控制均有非零画面差；正面分别35,252／34,673／85／31,607／2,142像素。材质对照前的稳定检查及三视角最终repeat共4次HDR最大差0。冷提交另保留且仍有13,114像素初始化差异；这不证明丝袜首帧问题已修复。完整源光照/阴影/Outline与原帧精度不在此普通光照预览验收中。

原生光照实物验证 `ardelia-native-saved-scene-gpu.log` 已从保存场景重开通过：3视角合计51draw，CP主光/cube/8灯RGB归零、Fur/Dye/Noise/normal/VFX、Role/Spot和毛壳黑白阴影均有非零贡献；正面毛壳五项分别35,580／34,797／121／35,040／2,619像素。6次稳定HDR/alpha repeat最大差0；本次native条件3次冷提交也差0，不外推此前generic丝袜首帧问题。3个时刻42次参考系观察误差0，只验输入随既有骨架发布；原蒙皮/动作仍独立。Role13／actor Spot10／2透明Hair接收器、独立caster投影GPU误差0与旧秋栗回归均通过。外部Spot37、完整Outline/Overlay、动态cluster和原帧精度仍未完成；Hair02休眠HN覆盖普通N的源槽选择已另行修复并通过上述实际Forward控制，仍不能把14个native标志当成14件材质全部精确。

`hair_ordinary_normal_format_audit.py` 补查22个inline-keyword和伊冯2个实际keyword-fallback材质，当前24个Hair中，普通N仅3材质/2图，均BC5 Linear2048²/12mip；原payload、逐mip SHA与实际asset typelessdata一致，mipsStripped=0。这只支持当前A=1的RA→RG等价；未来BC7/RGBA普通N仍须恢复R*A，不能泛化当前核。

两件Fur的 `ardelia_fur_material_transport_audit.py` 另核6个真实CB6窗及20个源开关，未发现新离线候选不一致。Fur02非白BaseColor的author(.392,.36615384,.35323074)对应CB(.1273304075,.1103702262,.1024159938)，符合target普通Color惯例，不再手动linear。FurColor为白且ColorEnable0，无法判别非白上传；VFX两字段沿用先前限定HDR修复。未映射的VFXScreenUVUseDepth1在MainUVSet0时休眠，BaseMapUVSpeed为零。这里只做源值/已保存值和flags审核，没有新增target GPU颜色证据。

### 原生描边：秋栗透明变体与艾尔黛拉 Hair01

秋栗三帧 draw100 固定为 native523/ref453，独立 PS `5c9fcb65273d35f5`（SHA `A89F16C20162BA015417FC0F9902DE454D7366BC04B09B7370D2A9F9ECD048D5`）。共享 VS 不能用来选 opaque 变体。运行代码由 `EndfieldOutlineNative.hlsl` 调用独立 Geometry／Prelight／Lighting／Role4／Spot／Fog 核；隐藏 `_OutlineNative=1` 为这件已审计 HairT 放行，普通 CharacterOutline 不再重复绘制它。艾尔黛拉 Hair01 使用下述独立 opaque caller，其余变体继续使用既有路线。秋栗生产函数检查及唯一原场景25draw已通过并保存；这不提升为原游戏同帧像素一致。

固定贴图槽 T15 `_OutlineMask` 保留 BC7 Linear512²／10mip，原／当前完整压缩链一致、top＋descriptor CRC为5e39ccc8。VS t1／Repeat／LOD0 共用 BaseMapST 后的 UV，R控制扩边、G控制深度偏移、BA不消费，独立 MaskST 不参与。Base 为 PS t16／Repeat／SampleBias(−1)，RD 为 t14／Clamp／LOD0，LUT 为 t15／Clamp 两次LOD0；RD不能沿用表面纹理的bias采样。三帧VSb3／PSb6均57088／512且同SHA；208／212／216／220／224／236／240字节依次是Width .5、Offset0、Brightness .35、Sat1.2、Average1、TintEnable0、TintRGBA0。TintEnable非零替换prelight RGB，alpha不乘Tint或OutlineStrength；透明度为sat(dot(Base.aa,Color.aa))且最终精确SurfaceType==1门。Importer已停止把TintColor别名到颜色乘数；非零源Tint的作者颜色上传惯例尚无这三帧的证据。

几何核保留后蒙皮74条指令的signed atan多项式、mask之前的带符号最小屏宽、透视深度重投影和单次raster jitter。当前cameraFrame由同一RecordRenderGraph复制公开URP view/projection，在draw执行时按实际attachment UV origin确定GL GPU矩阵；canonical Y必须反射整个Y行和相关输入，不能只对atan取绝对值。`EndfieldOutlineCameraInputs` 的两个阶段六次实际读回最大误差0，Reset与错误相机负控均通过；首次显式warm避免URP CreatePipeline重建renderer丢掉临时测试feature。生产限制为无TAA／XR／动态分辨率的完整base Game camera，未验证Player/backbuffer或非零时序jitter。原MV／previous-pose仍未生产。

PS接收未扩边carrier和原VS插值normal，PS只归一化一次供Role／Spot bias，不能换成平滑扩边normal。秋栗Main与局部光另用source世界下 `(carrier.x-origin.x,2^-14,carrier.z-origin.z)` 归一化后映到preview方向。`outline_palette_origin_audit.py` 把实例palette偏移432031和实际Hair／Face相同rootBone PPtr锁到 `Head_Local`，故现有publisher原点有身份依据。Main保留.96能量、原shadow LUT、单次RD、view/direct/fallback/lift门和source premultiply MAD操作数；不会调用含strand／GGX／cube的完整Hair Forward binding。

Role4直接读取本相机D16图集，raw ray、bias、offset／size和atlasInfo从fresh Shadow.Frame冻结；四个轴向±.707 texel硬件比较均值在Main只施加一次方向阴影强度。Spot对所需stable slice直接查D16，保留receiver投影Y-mul→X-mad→Z-mad→translation-add、每个tap的MAD坐标、x5 normal bias、九比较tent和源fade；不复用caster VP、opaque屏幕可见度或Fur Role9。政策区分原输入可用、显式禁投与缺输入；缺失时native draw裁剪，不伪造白色。七个已捕获灯仍按实际列表有序发布；未shadow的Ramp／Rim用原radial资格门，Fog4不加额外normal权重。

全局雾的RGB核与Overlay最终alpha约简分开。`EndfieldOutlineFogNoVolume.hlsl` 保留原analytic／height transmission和scattering，caller把当前source世界位置转为camera-relative；仅支持捕获选中的无volume分支，volume开启拒绝。三帧源fog确实得到T=(1,1,1)、S=(0,0,0)，此结论来自原输入和原指令。19组夹具另含10组非零／正交／近零高度控制，不能用当前恰为identity掩盖接口缺失。

`native-outline-production-kernels-v2-gpu.log` 已验证真实Runtime：Main56组／624draw最大误差4.77e−7，Prelight368draw最大2.98e−8，Role4三十组／126draw坐标和可见度误差0，Geometry33组VS核通过；Fog19组／117draw最大2.03e−6。另有候选原指令Main618draw和bias-normal／view／NPR3／NPR4共143draw。全部算术输入／合成D16测试的范围均显式限定，不等于源atlas texels、原VS蒙皮或完整帧一致。

`EndfieldAkekuriCapturedOutline.Configure` 在既有唯一材质上切换到早cards→HairT99→Outline100→主深度回写路线，早深度单独publication与late模式保持互斥。事务快照包含材质Native／alpha／pass、Overlay、相机、层、renderer列表与mask及MPB，失败聚合恢复错误；失败后新建renderer资产保留为未注册文件，不暗中删除。原始draw98仍未知，Floor101未还原，原MRT／MV、动态cluster和整个原帧仍未闭合。

艾尔黛拉的opaque Outline现限定 `chr_0025_ardelia` 的 `S_actor_ardelia_hair_01_lod0` slot0／`M_actor_ardelia_hair_01`（GUID `890313970b6012f4a8d4f17efdf9c121`），对应捕获2 draw94 PS `75576a00d3d97fdf`／native526/ref455；不是整个角色的opaque变体放行。`EndfieldOutlineOpaqueNative.hlsl` 由独立pass消费当前相机的材质normal产品：未扩边carrier投影处GBuffer1.RG解码normal承担probe／NoL／Rim／局部光，palette径向只作资格门，原VS插值normal归一化一次后单独供bias。T24 BrowMask用R／Repeat／SampleBias(−1)，等于阈值保留。三帧97／94／97默认Brow由runtime b7ff7a6e指向dedup03d46264；64字节FF＋44字节sRGB descriptor重现当前hash，16字节FF重现creation hash，并有独立BC7和变更负控。源slot null/default white支持受控白图候选；仍无捕获pixel／SHA与捕获DLL源码commit，不能升级为逐像素证明。


眼部PreGB的Draw Over Hair状态由 `outline_stencil_state_audit.py` 另核：当前12角色共24份Eye源材质（Brow与Iris）均显式 `_PreZStencilRefOption=52`；源ShaderLab枚举Off36／On52，默认36。52分别按Overlay readMask20及Outline readMask16得到20与16，不能用Iris着色开关判断这个位。当前Receiver与private Overlay receiver改为按整个Eye家族选择Eye pass，并从同名隐藏源属性写stencil；其他表面继续固定4。Importer按源float导入，未来未覆盖值保持源默认36，不能将所有Eye强制20。源HairT99则StencilRef0／全Keep，不写16；Outline100 Ref16／NotEqual／全Keep，StencilWriteMask0与源255在这组全Keep行为等价。


实际部署 `akekuri-native-outline-saved-scene-v2-gpu.log` 正常exit0，五个真实Core故障点均恢复旧状态（覆盖新资产保留但未注册），成功配置后25次渲染并保存原场景。三个视角的native描边开关分别改变2,217／4,467／5,824像素，真实OutlineMask开关改变3,541／14,007／18,908像素；各视角恢复和控件还原共6次HDR／alpha重复误差0。brightness／replacement Tint均有真实贡献，Tint不改变alpha；Overlay3／PreDepth1／IrisOverlay1／HairT+Outline2／bridge2、Role9／Spot16正确。实际Spot独立138draw通过，projection与逐tapUV误差0，最终visibility最大1.38e−6；Default／Ramp非零预乘的300次生产调用最大误差0。完整源图集像素、原动画／MRT／MV／draw98／Floor101仍未完成。

独立 native PreGB 材质法线现由 `EndfieldNativePreGB`／`EndfieldNativePreGBPass` 和 `EndfieldArdeliaNativePreGB.Configure` 接线。旧 Receiver 继续提供其几何法线／身份／深度；新产品独立持有 R10G10B10A2 normal、R8 audited coverage、R32 selected depth 和 D32S8，coverage 不占用原 normal 的 BA。三帧源日志明确在首个Eye PreGB前清 Depth0／Stencil0；按40–49十次原索引／Cull／clip／stencil顺序绘制，不复制旧 Receiver 的DSV。缺少合格模式的片段只写无效normal／coverage0；不能回填几何normal或白图伪装源材质normal。当前只接通已审计的Hair01 opaque Outline消费者，完整角色仍未放行。

| 原 PreGB | 程序／模式 | 法线消费 | normal A literal → A2 |
|---|---|---|---|
| Iris40／Brow41 | e24a99a76178cdf5／2 | 无map，raw N几何分支 | .7 → 2/3 |
| Body42 | 78015be8a27acd24／3 | t1 N.R×A／G | .4 → 1/3 |
| Face43 | 69107d3c6860ba9a／2 | 无map，raw N几何分支 | .4 → 1/3 |
| Cloth44–46 | 816908364e93e433／3 | t1 N.R×A／G | 0 |
| Hair47 | 00cf31fc5c40c10d／1 | t1 split HN.RG | 1 |
| Cloth48–49 | f3926abc95fa801a／3 | t1 N.R×A／G，Base alpha clip | 0 |

几何分支首个normalize无floor；映射分支保留Z-before-XYscale、raw TBN及FLT_MIN floor，之后都乘facing、再次normalize并XZY oct。所有normal B为0。独立附属 `ardelia_pregb_other_normals_audit.py` 冻结十draw每项literal bits、物理CB窗口、target类型／开关、BaseST和实际原图GUID／payload。Eye／Face不读取默认法线图；源缺少UseSpec字段的事实保留，target0只是适配门。Fur01底层的PreGB t1是BC7 sRGB512²／10mip，不能跟其余BC5 Linear一起强制Linear；HN仍是BC7 Linear2048²／12mip。共享BaseST只应用一次，不读独立normal ST。


持久化重开 `akekuri-native-outline-saved-reopen-gpu.log` 再通过25draw，直接使用保存后的native／layer／renderer／Overlay输入，不重配、不重存。三视角贡献和6次HDR／alpha恢复与首次部署完全一致，scene SHA保持f568650e…。下一条opaque法线链的copy已由 `ardelia_outline_copy_audit.py` 从manifest定向恢复单31,943字节bundle并匹配原PS369077d5c1ad162e／VS29650ea7d07a6c9a：srcPreGB MRT3→Blit57t0、Blit57o0→Outline94t13都是2560×1600 R10G10B10A2_UNORM／1mip／1sample；PointClamp／LOD0／RGBA原样，无swizzle或额外normal变换。viewport／scissor和normal颜色clear仅有CPU指针，不能推断未导出数值。独立深度日志另证三帧在首个Eye PreGB前显式ClearDepth0／Stencil0／Flags3，不能沿用此前DepthOnly的DSV内容。新attachment若同格式、同实际当前像素网格可直接消费，但覆盖／背景／当前无TAA与源非零jitter的适配仍须独立核对。


Hair PreGB原算术核已在唯一工程 `ardelia-hair-pregb-normal-kernel-gpu.log` 正常exit0：31组原指令夹具／186draw通过，float核最大误差2.39e−7，实际R10G10B10A2传输相对连续值最大.000488759（约半个10-bit码值，独立于float核阈值）。使用明确已解码HN RGBA和非单位插值N／T、正背面及BumpScale控制，保留两次normalize和源XZY oct。该报告只建立已知原程序的核与格式边界；原BC7、实际当前camera attachment与Brow clip由后续独立场景检查覆盖，完整opaque Outline仍不能据此宣称完成。

源sampler另由 `native_surface_sampler_filter_audit.py` 独立核对十draw的13条native／reflection链，活跃Repeat均为static code1；stock Unity6000.3编译校准和唯一Viewer现存11项分数LOD／空间探针支持MinMagLinearMipPoint，而非trilinear。未取得游戏live D3D11_SAMPLER_DESC，不能把静态编译合同称为已抓到实时硬件descriptor。

艾尔黛拉opaque Main由 `EndfieldOutlineArdeliaLighting.hlsl` 实现 `ardelia_outline_branch_audit.py` 锁定的CP1.y=1／CP8.rgb=0分支。源shadow color先乘亮度.55再用饱和度1.1，没有ShadowLUT采样；t5.RG在carrier像素读取，Role G保留raw值，不再乘方向阴影强度。材质normal、palette资格向量与bias normal明确分开，不能套用秋栗以radial供Main的wrapper。29组原HEX夹具的326次Runtime绘制最大误差4.77e−7；夹具注入已解码normal、R／G和光照切点，不代替它们各自的producer验证。

当前两盏活跃NPR3保留opaque point-clamp depth gap门、材质normal的View XY投影和原prelight `.96` MAD，不能替换为透明view-width门。`EndfieldOutlineOpaqueRim.hlsl` 的29组／203draw／812标量检查最大误差9.54e−7，linear-depth误差0；原始depth值在算术检查中注入，硬件采样由实际caller另验。D3D11的PS `SV_POSITION.w` 是插值后 `1/clipW` 的倒数，等于透视插值的clipW，不能再取倒数。与秋栗共用的Spot0九比较核另经28组原HEX逐切点对照，坐标／权重／visibility误差0；不据此推广Point／cube或证明源atlas texels。

`EndfieldOutlineMaterialNormalInputs` 在同一producer pass内冻结camera／frame／subject、像素网格、View及专属GPU VP；消费者按carrier投影、ftou和单次RG Load解码XZY oct，coverage无效即拒绝native draw。独立56draw最大误差1.19e−7。实际原场景8render／3次同pass探针在Reset前读取矩阵，ownedVP／UNITY GPU VP／View及source-order投影误差均0；owned VS clip相对CPU最大1.19e−7。五份完整raw buffer（材质normal／coverage／selectedDepth及旧几何normal／depth）与HDR／alpha重复完全一致，不使用render结束后的旧global反推当前矩阵。当前仍限定无TAA／XR／动态分辨率的完整base Game camera。

实际 `OpaqueOutline/scene-gpu.json` 的8render只执行这件Hair01 native描边：开关改变17,261像素、最大HDR差.8694458；减去Forward本身变化后的独立Rim贡献为2,510像素、最大.864135742。缺少材质normal producer时执行数0，与明确禁用caller的HDR／alpha完全相同；重复、producer恢复和全部输入恢复误差0。该报告未保存scene／asset，不是原同帧对齐证明。随后独立部署仅新增1个组件／相机指针，882→883对象、33,605处原PPtr无额外变化，Hair01仅native0→1，17行雾参数逐位核对通过；scene SHAacedc3af…c1f64bf4。`scene-saved-reopen-gpu.json` 再从磁盘重开、不Configure、不保存，又8render得到相同贡献与零恢复差。无Overlay的opaque caller直接持有源fog rows71–87共17行，通过 `EndfieldSourceFogInputs` 与既有Overlay共用有限值／刚性映射／无volume传输算法，取雾输入不再依赖Overlay组件。秋栗2机位／8render共享fog回归贡献仍2,217／4,467像素、恢复差0。实际D3D11 position-W探针的4组三角形／64像素也确认raw PS w等于透视插值clipW，差0。

此前Hair01报告使用URP Rim采样深度；现由 `EndfieldNativeRimDepth`／`EndfieldNativeRimDepthPass`／`EndfieldNativeRimDepth.hlsl` 独立生产源顺序深度。`EndfieldArdeliaNativeRimDepth.Configure` 先只读核对三个完整SHA合同、原VS／PS／CB、当前47–49材质与normal输入、原贴图及既有Sphere／Floor Mesh GUID和payload，才安装typed组件；不重导、不改材质或ActorPrefab。原40–49 D32S8复制后按50–52三件扩边壳、SphereOutside53、CharFloorEffect54续写，再按58的PointClamp／LOD0快照为R32，保留原PreGB五份normal／coverage／depth产品。原55只写Buffer，56是另一份深度copy，57是normal copy，58前没有遗漏的DSV写入。产品冻结同graph camera／frame／subject／grid／origin和owned VP，采用当前near／far与jitter0；安装后缺失、未完成或坐标图不匹配时opaque caller拒绝，不回退URP Rim采样深度。

独立生产核检查通过：三源变体的102组／408draw几何最大误差7.45e−9；N／T原归一化54draw最大5.96e−8；Stage515draw覆盖全部513个原顶点的relative／pre-jitter clip／final clip三个切点，误差均0，另含两个状态负控。这些原指令夹具不证明原蒙皮或栅格像素。实际 `StageDepth/scene-gpu.json` 以9render通过3Hull＋2Stage：壳前Point copy与独立PreGB MRT depth逐byte相同，旧五份raw buffer完全不变；壳改变14,768个深度像素，Stage再改变333,854。用源顺序深度替换旧URP Rim采样改变505个HDR像素、最大.7911377，alpha差0；重复、producer禁用／缺失、错误source map拒绝及全部输入恢复的HDR／alpha差均0。该首次加载报告未做保存或重开，后续持久化结果另列；当前Unity蒙皮／无TAA相机与源viewport数值／原像素仍是适配范围。

94的旧private DSV曾复制原PreGB模板，再以URP camera depth桥接scene veto并回写共享深度。当前显式配置由 `EndfieldNativeOutlineEntry`／`EndfieldNativeOutlineEntryPass` 独立复制source58切点的D32S8，依序重放88 Wall、89 Floor和90–93四件actor Outline，形成94入场产品；这条源路径取消旧URP深度桥，source58 R32 Rim采样快照仍保持独立。Role74继续使用mapped normal／owner258／50–54 DSV和58快照。`ardelia_outline_final_dsv_continuation_audit.py` 已闭合55–94实际API链：40次执行、22次finalDSV draw，15次角色draw按完整IB字节匹配原renderer／material及VS／PS pair；没有未解析写状态的draw。

| 94入场前的原draw | 已解析的源深度／模板状态 | 当前恢复边界 |
| --- | --- | --- |
| 73–77 Resolve／Deferred | 不写Depth／Stencil | 以实际draw状态及原pass认证，不把临时bind误算为写入 |
| 78–87角色Forward | 源材质 `_ZWrite=1`、Equal，Stencil Keep | 相等测试限制写入；无像素载荷时不宣称逐byte幂等 |
| 88 GeoSphere001／M_charInfo_wall | CullFront／LEqual／ZWrite1，Stencil Always／Keep；独立于53 SphereOutside | 重用原Mesh和矩阵；保留活跃 `0x3a83126f`（约.001）camera径向offset |
| 89 CharFloorEffect | CullBack／LEqual／ZWrite1；Stencil Ref0／WriteMask32／Always Replace | 明确重放冻结source54 Mesh／矩阵；即使该机位深度差0，也不能省掉bit32续写 |
| 90 Body01、91 Face01、92 Cloth04、93 Cloth01描边 | CullFront、Less、`_ZWrite=1`；Stencil Replace36／WriteMask255，可清bit16 | 已按原顺序恢复四次DSV续写；58-cutpoint本身仍不是94入场终态 |

该audit逐份核7个actor原DXBC的SHA／FNV。四次前缀的3个PS全程序无discard、Depth／coverage输出或UAV写，alphaToMask均为0；两组Skin／Cloth VS在规范材质CB布局后，完整319／324行反汇编分别一致。91／93用t1 RG、Repeat、LOD0：R乘扩边宽度、G乘Z偏移，UV共用BaseMapST，不消费独立MaskST；90／92不采mask。四件当前材质的Width／Offset／Average／Mask及BaseST逐float32核对，两张Mask完整压缩链和原t1资源hash匹配。专属无颜色fragment不复用带PreGBClip的Hull fragment。Wall88原PS也无discard／自定义Depth／coverage；实际CB证明static POSITION、无屏幕warp，但camera offset仍为.001，不能简化成纯ObjectToWorld。其径向方向保留源绝对world-add的运算顺序，投影另用相对translation。

`OpaqueOutlinePrefix/Wall88/wall-production-kernel-gpu.json` 通过1,033个point（全部1,028个原位置＋5个源顶点spot control）：生产relative／pre-jitter clip最大误差0，radial offset为2.328e−10。期望来自实际88 CB上的CPU原指令切点，pre-jitter直接取原168–171，未由final clip反减jitter；这不是原GPU oracle或状态／栅格证明。

`OutlineEntry/scene-gpu.json` 在原加载场景19render通过，实际六次DSV-only前缀＋一次94消费；source58→独立entry改变285,376个深度像素，旧URP raster适配→源entry改变4,983个HDR像素、最大.532959，alpha差0。省略90／93分别影响315／651个HDR像素；近景94实际贡献18,892像素、最大.7180481。重复、错误slot／Mask、缺Role、禁用entry的拒绝及完整恢复均精确，原PreGB五份与Rim三份共享产品不变。89零深度／HDR差不构成省略许可。首次报告为临时配置；后续保存重开另见下段。原viewport／scissor数值、完整D3D状态描述符和原DSV像素仍未导出。当前camera／skin／noTAA适配、其它opaque变体、环境normal／背景、AutoIV／volume fog、动态cluster与完整源帧继续保持partial。

`OutlineEntry/State/state-gpu.json` 另通过12个受控case，直接将生产Wall／Floor／Actor三Pass画入D32S8，以八次硬件Stencil Equal位测试读全8bit模板，确认52／20／36及精确深度。Floor在equal深度按LEqual将52清bit32为20；Actor按strict Less在equal深度保留52，近处替换36。Cull、拒绝门、ColorMask0和透明／AlphaClip材质输入不触发clip均通过。夹具修正了ClearRenderTarget逻辑深度转换、ShaderLab探针float属性和直出RT绕序，未修改生产实现；该状态验证不等于原DSV像素或viewport覆盖验收。秋栗 `AkekuriFurNative/NativeOutline/scene-shared-fog-loaded-gpu.json` 两机位8render回归贡献2,217／4,467、合计6,684像素，HDR／alpha恢复精确且scene SHA保持2da0e8af…2d306b5e；新entry的独立保存重开证据见下段。

`OutlineEntry/Deployment/scene-deployment.json`、`saved-reopen-audit.json` 与 `OutlineEntry/scene-saved-reopen-gpu.json` 现分别通过typed部署、只读重开及不Configure／不Save的19render。scene SHA为 `050e73da97fc5acc710fa7e77da9a2cc671235f4de4de58cc698e2815f160be4`；885→886只新增entry组件及其camera pointer，旧885个文档除该pointer字节不变，核33,638处PPtr。保存前原10,769个内存对象／106,093处PPtr不变；5,898份scope资产字节不变，范围仅Assets内既有mat／meta／prefab／unity／controller／overrideController、模型源及非Texture2D的serialized asset，排除Texture2D payload asset、animation clips、脚本／shader与Library。首次SaveScene意外flush三份旧诊断材质cache／defaults，严格资产门已拒绝；冻结证据逐SHA恢复三材质与原scene、重开后重试通过，未保留意外参数，失败报告保留。重开GPU再次得到相同贡献与精确恢复；健康帧后立即disable、即使preview flag为true仍拒绝，wrong-slot预期error读回单次清队列。四张saved PNG位于OutlineEntry目录；这些持久化与当前D3D11验收不提升原帧partial边界。


毛壳材质内部AO另有独立用途，不能把T02只归为normal方向。`fur_normal_occlusion_source_audit.py` 锁住原native769/ref198 PS6c2a09200fc882b9的t20解码及761–769：Z从R×A/G重建，经过原 `0x24e69595`（约1e−16）下限后、BumpScale前保留；`q=min(Z+Z,1)^2`，`AO=mad(layer,mad(-q,FurAO,1),q*FurAO)`。需保留两次MAD的原操作数，不能从已round的rootAO反减重写。三帧terrain/snow AO blend实读0，`.88` weather lift只作独立算术核，不冒称weather producer已还原。原decimal反汇编把tiny下限打印为0，早期文字据此误判；精确HEX与原指令fixtures一直是1e−16，以此为准。

正式 `EndfieldFurNormalOcclusion.hlsl` 与Input复用同一次normal SampleBias，将Z旁路传到Surface AO切点；限定source-encoding／UseBump／no-Packed的已核mapped变体。秋栗no-map／Packed.B×scalar路径保持不变。原所有活跃Main／specular／IBL／Rim已消费s.ao，修复的是缺失的normal AO生成器。原图mip0的92432/262144 texels可使q<1，只是原图非平面的CPU范围证据；不能代替真实UV／mips／采样与画面贡献。

`fur-normal-occlusion-production-gpu.json` 已通过219次Runtime纯核绘制：216原指令夹具＋3weather算术控制，最大误差9.71e−7，576次极端Z逐bits比较通过，288次tiny-positive AO的相对误差与ULP均0。`fur-normal-occlusion-forward-gpu.json` 另通过222次真正Character ForwardLit AO-debug绘制，最大3.11e−7；覆盖原216夹具的normal/scale/layer传递、3个no-map/Packed回归和3个native材质flag控制。后者未建立有效native灯光输入合同，证明surface合同独立，不是native最终RGB验证。原BC7／source bias／真实角色native-light可见消费由加载后场景报告另验。


实际原Scene同次加载验收 `ardelia-material-normal-and-fur-ao-gpu.log` 的PreGB8draw与AO9draw均通过。十个normal源draw输出覆盖239,680像素，alpha类型直方图Cloth／Skin／Eye／Hair为120,838／26,391／2,452／89,999；Hair换flat HN改变89,834个packed normal，89,999个同深度几何重叠的RG码值最大差0，旧几何buffer重复完整相同。黑Brow使Hair覆盖0，回退出现的其它材质normal保留。所有HDR／alpha恢复差0。该coverage直方图按类型，不冒称每件材质各有可见像素。

AO真实scene的native MPB为(1,2,1,0)：FurAO1／0改变28,806像素，原BC7 normal与flat Z1的AO-debug改变4,404像素；flat mapped AO1与no-map scalar AO1精确相同，warm／AO恢复／beauty恢复的HDR与alpha差均0。图与报告位于 `ArdeliaFurSource/NormalOcclusion`；当前机位和source profile不是原同帧图像一致证明。

独立无状态改写部署后，`saved-deployment-source-audit.json` 已通过：原881个serialized对象保留，新增1个native组件，旧对象仅对应相机的component指针变化，0删除／0其它语义变化；10绑定／60材质标量与源模式逐项一致，保存scene SHA `9c2cda13f1c76a431913aa867a847b36992766ec0e121aac9eb591eda75ab4e0`。旧全组件JSON恢复路径已删除，Configure失败回滚只恢复typed subject／bindings／evidence／enabled。C#保存后观察器曾把既有fake-null与real-null比较为不同；独立YAML证明引用未变，比较器需按Unity null语义判断。这里是磁盘持久化检查，不冒称另一次保存重开GPU验收。

本轮source-depth另已保存并重开：`StageDepth/scene-saved-reopen-gpu.json` 不重配又7render通过，深度变化与完整HDR／buffer恢复完全一致；独立YAML审计883→884、只加组件／相机指针，原对象和PPtr无其它变化。快照内377材质／161 Mesh／18模型源／556meta共1112文件字节均未变；16个sourceMap和32个Stage矩阵float32逐位核源，scene SHAaad3ba57…fea3f77f。这里闭合当时当前noTAA网格的源顺序Rim产品和opaque Outline消费；Forward Hair和RoleResolve另有后续验收。94 raster scene-veto的旧URP桥现已由前述source88–93生产入场替换，专属状态GPU和885→886保存重开已另行通过。

Hair01原Forward draw85（PS `3d2d6ee19fc7732f`，native220/ref46）也在t3/s0读取同一58 R32／PointClamp，而此前Forward仍采URP深度。现仅该已审材质启用隐藏 `_NativeHairRimSource`，以R24独立接入完成的同graph源深度，不改其它族的旧深度路径。`EndfieldForwardHairRim` 保留原source世界XZ径向、Y=2^-14再归一化后刚性映到preview的资格门，负shadow-index NPR3使用 `saturate(dot(radial,lightDirection)+1)`；原阴影灯继续自身visibility。原深度门是linearized sample减raw PS W；当前普通Forward保留代数等价的-ViewZ，不再声称旧translated-W观察能证明该语义。source AutoRim也采用这个等价输入，但本帧CP8.rgb=0，不能冒称其非零颜色已验。默认材质flag0保留原路径；失效源产品会跳过该材质Rim而非回退URP。当前全局valid加特定材质／已证palette publisher的范围，不是任意共享材质多角色owner API。

`forward-hair01-rim-production-gpu.json` 的20径向／15深度原指令夹具共35draw通过，最大误差4.77e-7；其中10径向例区分白资格、8深度例区分错误rcp(W)。`ForwardHairRim/scene-gpu.json` 与保存材质后重开 `scene-saved-reopen-gpu.json` 各13render：全程禁用native Outline，源58替换URP改变2,115像素（最大HDR .902526855），实际源Forward Rim贡献1,676像素；关闭NPR3灯或material opt-out后源／URP差精确0。径向当前实物视角差0，如实保留其数学核与可见贡献边界；重复、缺producer／错误map拒绝、恢复的HDR／alpha差0，8份原几何／normal／深度buffer逐字节不变。独立保存审计377材质仅Hair01新增flag0→1，所有其它字段／纹理／关键词／状态不变，原scene SHA不变。尚未合入原prelight tint MAD舍入改进，也未证明完整原PS／原帧对齐。

此前的owner基础阶段只验证第四MRT；实际Role接线现见下段。原PreGB40–49的十次物理PerDraw word均为258，六个原PS的o2按low10／next10／next10／high2拆分，并乘原float32的1/1023、1/3输出至R10G10B10A2。`EndfieldNativePreGBOwner`与真实 `EndfieldNativePreGBNormal` 第四MRT保留这个编码；每个Binding的packedOwner按draw冻结，用SetGlobalInteger传原bits，finally清0。该基础阶段的保存绑定当时仍为0、旧Role仍使用独立几何输入；不能用新增RT本身宣称Role精度。`RoleReceiver/native-owner-fourth-mrt-gpu.json` 的52原指令案例＋17真实第四MRT控制共190draw／310原格式readback全通过，编码／独立PS Load误差0，258存储字节02010000；其它通道和高两bit、前三MRT不变、原Role纹理validator拒绝错误格式／尺寸均通过。MatrixProbe由u3迁u4，与四个MRT错开；actual-producer 8render／3probe通过。新增MRT后另7render的8份原buffer SHA与修改前完整相同，见 `fourth-mrt-source-products-regression.json`。完整Role仍需同producer owner身份、最终DSV与map／VP资格及实际材质消费验收。

源Role74接线现由 `EndfieldNativeRoleReceiver`／`EndfieldNativeRoleReceiverInputs` 显式限定艾尔黛拉：同一次40–49绘制的R10 mapped normal与第四MRT owner258、50–54续写后的最终D32S8及58 R32必须同camera／frame／subject／grid／origin／map，校验各实际texture ID及actual RasterVP。owner publication另冻结十个实际draw word；renderer／material-slot MPB的错误integer或非integer override会拒绝。最终DSV ID与其58 copy一起发布，不能换成尺寸相同的旧DSV。源t6只读RG，BA元数据不参与；t5重组258选择role0。保留原Gather16、Ref4／Read7／Equal／Keep及当前单role registry1；原count5只对这个role0证明等价，不外推多角色。

Role重建使用生产者实际RasterVP.inverse，并保留一次原integer-pixel中心修正。只克隆本次Role用的transform constants，不原地改共享Frame，旧Punctual上传保持原矩阵。旧geometry Role mask仍独立生成并供HairT使用；Fur Role9与Spot仍保持独立图集／接收器。新mask仅发布给已安装native profile的opaque R02／R22；无效或未完成时valid0、白mask，绝不偷偷回退geometry。Outline还检查本graph Role完成状态；失败不仅不绘制，还停止向后续cards／透明物发布其私有深度。实测曾查出停止绘制但仍发布深度造成1,211像素副作用，现以同graph执行标志同时门控，两种明确禁用状态HDR／alpha差均0。

`RoleReceiver/kernel-original14-gpu.json` 重新核190项必要源字节证明，14组原DXBC参考分别比较Float与原硬件RG8，另两组只改normal.BA的派生不变性对照、5种Stencil（含Floor ref5拒绝）共37项结果通过；14项API负控、64份输入上传／最终不变性也通过。这些BA对照复用原PS只读RG的证明，不冒称新增原DXBC重放；缺少的历史旁证单列，不用于当前准入。

实际 `RoleReceiver/scene-gpu.json` 的16render通过：253,090像素写入实际owner258，65,953像素Role G非白。源输入替换旧geometry使mask变化40,206像素、当前Forward HDR变化28,819（max .498535156）；单独mapped-normal控制为36,308／28,610像素，58对40–49深度控制为6,132／239像素。这里是消费与贡献证据，不是原同帧误差。旧五份PreGB／geometry buffer、旧geometry Role、HairT、Role／Spot图集和各Spot visibility读回保持完整字节／SHA一致；重复、owner／map／subject拒绝及恢复差0。其中3render确认native Outline实际贡献17,155像素、缺native Role与明确关Outline差0。

独立部署审计 `RoleReceiver/saved-deployment-source-audit.json` 确认884→885，只新增1个typed组件／相机指针及十个packedOwner0→258，旧对象／PPtr无其它语义变化；377材质、161 Mesh、18模型源及556meta共1112文件字节不变。scene SHA `2da0e8af6dcf70c5bfccc9016aef901a013d33bfce63a8e75627df5e2d306b5e`。从保存场景重开、不Configure的15render同样通过，相同owner／G覆盖及零恢复差；秋栗两机位8render回归通过。注册表新增R25–R27低层owner／normal／depth合同。仍不提升原蒙皮／动画、源viewport／jitter、caster／atlas／environment或完整原帧边界；prelight→Rim tint首个MAD见下段，94 raster入场另有前述source88–93生产、12case状态及885→886独立保存重开资格，不借用本段Role结论。

原Rim tint的浮点切点现已闭合所选dry Hair01／Fur02。Hair PS3d2d6ee19fc7732f的r9是decoded Base×BaseColor，Fur PS6c2a09200fc882b9的r5再包含层色／Dye；两者天气／snow均关闭，独立VFX加色不改该寄存器，Alpha也到最终NPR3贡献才应用。首MAD不能用已舍入的diffuse减.5或.25替代。`EndfieldNativeRimTint` 保留Fur原753 `mad(-rawMetal,.96,.96)`、首MAD(prelight,energy,-midpoint)、次MAD(strength,offset,midpoint)。只对隐藏 `_NativeRimTintSource` 指定的Hair01 opaque／Fur02 noPacked生效，Fur读取raw `_Metallic`，不经过通用surface的saturate；其它材质默认0保留原路径。共享energy也进入合格Fur主光diffuse／shadow等消费者，不能描述成永远只改Rim；当前捕获metal0使这部分差0。Auto tint算术已覆盖，但本帧CP8.rgb0，不宣称其非零颜色已验。

`RimTint/NativeOracle` 的8个受控PS逐字节保留原MAD，first／final分开观察、final两MAD相邻，注入原prelight／rawMetal与原strength CB位置；签名／wrapper／MOV已修改，绝非完整原PS未修改。108输入／216个原生GPU job提供R32G32B32A32_Float原始位，预备阶段不生成CPU预期RGB。另 `NativeOracleEnergy` 保留全部v1冻结文件，增加9个金属输入／18job，包括因式表达反例及-.25／1.25的无clamp控制。原生DXGI description与Unity设备名均为NVIDIA GeForce RTX4060；runner未提供LUID，不外推任意多GPU机器身份。

`production-gpu-with-legacy-control.json`／`production-energy-gpu.json` 对234次Runtime纯核绘制逐float32 bits全同原GPU；单独216次明确分步MUL→减法负控有138行／227lane不同，其中90首MAD、48最终tint。该负控刻意禁止再融合，不等于旧完整shader当前driver的输出。`actual-forward-gpu.json`／`actual-forward-energy-gpu.json` 另通过479次真正Character ForwardLit绘制：117组prelight／energy／首MAD／最终tint，加Hair Alpha分离和Packed Fur／HairT资格拒绝。全部位相同，未放宽容差；合成已解码RGBAFloat texture与raw MPB颜色注入排除普通Color作者值转换。源码half声明在此D3D11后端没有把这些切点固定量化成FP16；不据此外推其它后端或原BC7 sampler／完整材质／原帧。

两视角 `RimTint/scene-gpu.json` 和干净保存重开 `scene-saved-reopen-gpu.json` 各16render通过；当前最终ARGBHalf画面source／legacy差0，重复／恢复／无NPR3负控也差0，如实保留这一不可见精度边界。独立 `saved-material-source-audit.json` 确认377材质中仅Hair01／Fur02增加该flag0→1，其余字段／纹理／keyword及377meta不变，scene SHA仍2da0e8af…2d306b5e。初次SaveAssetIfDirty曾顺带固化Fur的既有Shader默认值，审计已拦截并按部署前字节恢复；最终仅编辑原YAML的目标scalar、同步重导入再复验，不将默认值扩散写入源材质。秋栗两视角8render回归通过；T01／T30注册表补充这条RGB用途，不增加虚构活跃贴图槽。当前8个活跃Fur输入无新漏绑证据；休眠ScreenUV／weather／top-potential等变体仍按各自合同继续，不把本轮精度验收提升为完整角色对齐。
