# 独立渲染扩展接入表

调研始于 2026-11-14，正式链状态更新于 2026-11-16。下方分别记录当前接入和历史研究；“本机有实现”仅表示读到源码，**不表示 ZMD 材质已接入或通过视觉验证**。材质原生公式、资源导入、运行时参数发布和额外渲染阶段分别验收，不能以其中一项替代另一项。

## 当前边界

**2026-11-15 用户新优先级：** 现在优先补齐脚边AO/景深、眼影/影卡Overlay完整合成、角色阴影/Rim遮挡三项正式能力；此前角色自阴影暂缓安排已被覆盖。LUT/Bloom及物理精调后置。下表已更新到本轮 v8 实际 D3D11 / 保存重开 / 开关 A/B 证据；历史研究记录不自动构成原游戏整帧等价。

**只交付一套终末地专用 Character 材质与正式渲染链，需要的 Renderer Feature 直接依赖。** 原工程中已接入原胶囊 SH 脚边 AO、原 107–117 景深、眼白/虹膜/影卡 Overlay、当前蒙皮角色 role atlas 与两个原 spot/Rim atlas 遮挡。URP SSAO/Gaussian 和旧无遮挡发布策略已停用。普通 Unity 灯光 cast 仍关闭，专用 Feature 使用当前几何生成所需资源。原 DXBC 回放仅作测试基准；Warfarin Studio 对照见 [WarfarinStudioReference](WarfarinStudioReference.md)。

`FormalCapabilities-20261116-v8` 已完成脚部/背景/双眼/阴影/Rim A/B、真实前景控制及保存重开；`PlayerValidation-20261116-v11-capabilities` 新Player自然播放4.212225秒、五项效果均有可见差异、MC1五组仍正常、runtimeErrors为空。完整数据和显式适配边界分别见下列专题文档。

### 当前正式链

| 内容 | 生产入口 / 消费者 | 状态与边界 |
| --- | --- | --- |
| 原材质颜色、纹理和原动作 | `EndfieldCharacter`、原 importer / CP / punctual publisher、现有 Animator | 保留一套正式材质，不以研究 raw-CB 预览替换；完整同帧游戏视觉仍需验收 |
| 32-slice visibility 与 Hair 深度 | `EndfieldCharacterShadowRendererFeature` → 现有材质消费者 | 原 shadow records 944/945 对应稳定 slice3/11，当前动态 caster 写原尺寸 D16 atlas，经原9次比较采样/5×5 tent PCF解到32slice；其他slice白。当前相机深度与source bias/strength保留；关闭遮挡仍发布有效白资源作A/B。 |
| 不透明角色深度 | `EndfieldStageEffectsSetup.EnsureOpaqueCharacterDepth` | 为可见 opaque Character 启用 URP DepthOnly；不改颜色/贴图参数，不强制透明 HairT 写入此 prepass；不是原 PreGB / overlay 链等价实现 |
| 透明衣摆后处理深度 | `EndfieldTransparentDepthRendererFeature` → 当前 `cameraDepthTexture`；Character 的3个 post-depth pass | 正常颜色混合后补透明 cloth02 深度，支持 depth attachment 与 R32 min/max 两种 URP depth 格式；不改 RGB / opacity，排除 HairT、overlay 和原本写深度的材质。V9 衣摆误糊已修复；这是 DoF 覆盖适配，非原生深度链等价 |
| 原舞台 | `EndfieldGridFar` / `EndfieldMenuFloor` / `EndfieldMenuWall`，隔离 stage integration | 使用本机恢复的原网格、TRS、BC7 全 mip 和恢复材质分支，资产不随包分发 |
| AO | `EndfieldGroundContactOcclusion` / `EndfieldGroundContactOcclusionRendererFeature` | 十个原胶囊随当前骨骼，原SH积分/AB地板接收；只限MenuFloor平面，全屏积分域是显式适配。SSAO停用。见 [CameraCapabilitiesIntegration](CameraCapabilitiesIntegration.md)。 |
| 景深 | `EndfieldCameraNativeDepthOfFieldRendererFeature` → 原107–117 compute graph | 11阶段使用当前HDR/opaque+透明衣摆depth；每帧temporal reset，64对齐与subject far-focus适配明确暴露。Gaussian停用；不声称历史/运动与原游戏等价。 |
| 地面动态投影 | `EndfieldStageShadow` / `EndfieldStageShadowRendererFeature` → `MenuFloor` | 保留已有9 draw地板投影，与角色role和spot atlas分开消费；材质色与原舞台未重做。 |
| 角色自阴影与HairT | `EndfieldCharacterReceiver` / `EndfieldCharacterShadowRendererFeature` | 当前opaque receiver身份/法线/深度；4096×2048角色atlas，9 caster；原role Gather16及CMM消费者；HairT独立1draw加强RG。捕获绝对世界anchor显式映射，角色/灯移动的通用投影更新及XR/MSAA不作等价承诺。见 [NativeCharacterShadowIntegration](NativeCharacterShadowIntegration.md)。 |
| 眼影/影卡Overlay | `EndfieldCharacterOverlayRendererFeature` → 同一Character的3个helper材质 | 原灰度alpha/乘法/Stencil4或20/影卡PreDepth/完整fog；补原第二眼影槽；无面罩AB只影响双眼，真实前景遮挡AB零差。见 [NativeOverlayIntegration](NativeOverlayIntegration.md)。 |
| 显示转换 | `EndfieldDisplayRendererFeature` / `EndfieldDisplay.shader` | 原304消费者与本机 `CharInfo_Env` LUT，exposure1；逆 sRGB 到 display-linear 后由 URP 最终编码。环境身份未证明，原 Bloom / 352 整链未合入正式场景 |
| MC1 | `Tests~` 内原数据导入、导出骨架坐标适配、严格本地SDK兼容和激活检查 | 5组真实 solver / 骨回写及新Player自然初始化通过；修正原baked坐标与FBX相差Y180造成的头发翻折。Coat保留70槽/空槽38，严格核验其不参与44个实际粒子后启用。原资产/参数/hash保留；本地SDK已明确定制，不宣称原HG运行时等价。见 [Mc1PhysicsFix.md](Mc1PhysicsFix.md) |

运行 `ZMD_URP/Tools~/Preview.ps1 -Action Capabilities -CaptureOutput '<新的绝对输出目录>'` 原地升级现有正式场景，保存重开并输出实际 D3D11 画面和 AO / DoF / Hair depth / floor shadow 开关对照。本轮运行报告、视觉检查和 Player 结果分别决定是否通过；源码接入不自动构成验收。以下原生算法的数值记录仍保留其各自受控范围。

本轮 `Tests~/ZMD_URP/UnityProject/TestResults/FormalIntegrated-20261115-v9/formal-preview.json` 已实际返回 `passed=true` / `reopened=true`：13份材质在 V9 运行前后文件 SHA 全同，floor shadow 9 draws、32 punctual slices 与当前相机 depth 有效，11张 GPU 输出通过 finite / 错误色门禁。前一轮仅为5份 opaque 材质补开 DepthOnly。全身与透明衣摆已看图确认清晰、背景保留景深；原游戏同帧视觉等价仍需独立对照。MC1 分组证据位于同级 `MC1Activation-20261115-v1/mc1-activation-checks.json`，`availableGroupsSimulationPassed=true`、完整五组 `passed=false`，原数据与 hash 保持不变。

同级 `PlayerValidation-20261115-v9/player-validation.json` 已实际通过：Unity 6000.3.15f1 / D3D11 / RTX 4060，原 overview loop 自然播放4.200246秒，312骨骼 / 51,069顶点 / 9可见 renderer，0不支持材质、0非有限顶点、0 runtimeErrors；MC1 四组 Player 初始化通过。地板投影9 draws，实际开关 A/B 差异9,940像素；12张动画序列全部不同，`preview-animation.gif` 保存在该目录。Player 构建 `Succeeded`，0 errors / 5 warnings，未宣称零警告或原游戏像素等价。手动打开工程应选择 `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject`，不要选择上一级工具目录。

以上 V9 MC1 结论为历史初始化检查，**未证明骨姿态正确**。用户指出头发问题后，新增空间审计与真实图像检查并完成修复：`MC1Activation-20261115-v2-five-groups` 五组均实际求解/回写；`PlayerValidation-20261115-v10-mc1-fixed` 在同一6000.3.15f1正式场景通过五组初始化与坐标证据断言，Coat/Hat/Ribbon/Ribbon2/SideHair粒子数44/4/10/6/35。约4.215秒自然播放取得12张不同PNG和新GIF，运行错误/不支持材质/非有限顶点均0。验证专用目标60fps，实际228个动画采样帧，平均delta约18.49ms、最大62.71ms，不冒称严格固定步长。材质与渲染链未为物理修复改写；原始空间适配V2报告仍保留补丁前4组状态，后续5组证据独立保存。

景深的生产 `EndfieldNativeDepthOfFieldGraph.Record` 已分别完成默认 `NormalizedRgba32` 和显式 `NativeDepthMotion` 的实际受控数值验收：各6次记录、66次dispatch、90份原格式raw逐字节等于原DXBC，112/114保留同UAV，108/117复用同scene。三参数默认合同未改；原24项记录前拒绝保留，Native另通过55项mode/format零命令拒绝。Native直接使用共享D32S8的Depth aspect与纯颜色R10，未以RGBA32F展开替代原格式Linear采样。它是纯runtime调度器，尚不代替相机深度/运动/历史生产者，也不自动启用Renderer Feature。packed R11的D3D11 `Sample` 查询假阴性经过独立存储探针与实际采样定位，仅对该平台/格式保留窄例外；不降低raw比较要求。实际报告和独审见 [CapturedDepthOfField.md](CapturedDepthOfField.md)。

可选 `HoShader.ZMDURP.Universal` 程序集现提供 `EndfieldNativeDepthOfFieldRendererFeature`：显式一次性相机submission、输入/十四个target的RenderGraph访问声明、当前图内product和下游读取。Native与默认模式各六链/90份原格式输出及六份下游117均逐raw相同；Native25项构造/Arm/Declare错误在登记前拒绝，未改的默认checker保留18项。受控D32S8/R10格式与调度已通过，真实角色/舞台depth、原编码motion、独立水深和跨帧history仍由调用方提供并另行验收；登记后配置异常且没有执行回调时的保守资源保留仍是开放边界。准确manifest/report/audit及入口见 [NativeDepthOfFieldFeature.md](NativeDepthOfFieldFeature.md)。

原生 opaque 角色 raw-G resolve 现有实际生产 raster：14组浮点、14组原生RG8、5组stencil及14项命令前拒绝检查通过。真实固定姿态九个caster→D16 atlas→独立R16_UNorm资源→生产resolve两组也已对照原DXBC逐字节/逐bit通过；仅增加`precise`修复编译器运算收缩/重排，原controls浮点最大误差随之为0，原容差未放宽。`EndfieldNativeRoleShadowResolve`保留原atlas/owner/oct-normal合同和Ref4/ReadMask7/Equal；它不生成atlas、不发布全局或开启cast。当前tile、rasterizer和sampler仍是明确受控状态，尚非原live atlas、动画、面罩处理或最终整景验收。专用Feature/HoURP资源桥须接真实当前角色、相机及选择性接收，见 [NativeRoleShadowResolve.md](NativeRoleShadowResolve.md)。

可选 `EndfieldNativeRoleShadowRendererFeature` 现已提升到生产Universal程序集并实际回归：all/visor-excluded两组真实固定姿态caster/receiver，每组3次相机请求、6imports、1生产pass和1声明依赖下游，RG8全字节等于原PS；五个输入及receiver D32S8保持不变。首次import前开始持有图资源，异常须待owner确认图退出/GPU引用退休后才可释放；六项协议检查明确为模拟，不冒充实际失败图恢复。Feature不生成atlas或自动开启cast，详见 [NativeRoleShadowFeature.md](NativeRoleShadowFeature.md)。

可选 `EndfieldNativeVisibilitySHRendererFeature` 已用真实固定姿态角色加地板54输入完成生产程序集实际RenderGraph回归：原depth/normal GPU对象直接绑定，Feature和声明读取的下游各8,192,000 RGBA16F bytes精确等于同物理输入的原69 DXBC；其它相机、未Arm相机和重复Arm隔离通过，首次import前资源所有权缺口也已修复。它只包装原生SH生产者，不生成stencil/动态capsule、不直接合成标量AO。原105 receiver的两组完整draw、颜色/D32/S8共131,072,000字节也已原DXBC对照通过，但当前裁脚机位只有2个地板贡献像素，尚非脚边AO或舞台HDR合成验收。当前half-stencil73仍为显式控制，见 [NativeVisibilitySHFeature.md](NativeVisibilitySHFeature.md) 与 [NativeGroundReceiver.md](NativeGroundReceiver.md)。

这组固定姿态角色draws42–49的原IA来源、原VS native StreamOutput及Unity实际Mesh/CB/palette全部输出现已分别逐位验收，见 [NativeSceneInputContract.md](NativeSceneInputContract.md)。它明确了当前Feature输入的成功范围；真实三角形PS、Animator到原current/previous palette的转换、地板及最终屏幕消费者仍须各自验收，不能由相同输入的SH精确结果反推上游全部等价。

地板54现已恢复原`float2`运动向量运算分组，修复标量重编译引入的1,231个10-bit编码像素差异。实际Unity五MRT+D32/S8的114,688,000 bytes与未改原54 DXBC全部相同，生产引用回归及角色/深度桥/VisibilitySH资源保持检查通过；这为同视图景深保留正确的地板motion，不替代真实Forward HDR、动画双帧或最终脚边AO验收。详见 [NativeMenuFloorConsumer.md](NativeMenuFloorConsumer.md)。

**2026-11-15 前阶段基线记录：当时暂缓投射阴影；当前已恢复专用Feature攻坚。** 当时的隔离预览关闭所有 renderer 的投射、所有灯光的阴影及 URP 主/附加光阴影支持，包内原生 caster pass 和外部输入接口仍保留。角色 atlas G、选择性接收、overlay、punctual shadow 等继续作为 HoURP 适配/独立 producer 待办；不能把所有阴影都笼统归为必须新加 Feature。前阶段先校正实际使用的贴图/通道、颜色、法线、高光和自发光。主体材质已补回 HairT，10 个实例的 50 个所选 Forward 采样槽绑定/ST 全匹配；此数是数据/消费者覆盖，不是效果全部可见。见 [SurfaceChannelCoverage.md](SurfaceChannelCoverage.md) 及 [OriginalTangentsAndHairT.md](OriginalTangentsAndHairT.md)。

2026-11-15 的实际展示页抓帧补充：面罩确实进入角色及附加光 atlas，但两种 ScreenSpaceShadowResolve 的实际输入 `DirectionalShadowParams2=(0,0,1,1)` 将 scene R 强制为1。包提供默认关闭的 profile 分支，由隔离导入器核验证据后启用；runtime 检查有限值与非空来源字符串。不能把它等同于禁用面罩 caster 或把角色 G 清成1。详见 [CapturedMenuShadowAudit.md](CapturedMenuShadowAudit.md)。

| 面罩阴影相关项 | 已确认的行为 / 接口 | 是否需要额外渲染阶段 |
| --- | --- | --- |
| 展示页 fully forced scene visibility | 显式 profile 常量，仅替换缺原生 RG 时的 scene fallback；原生有效 RG 优先 | 不需要 Renderer Feature |
| 角色 atlas G 与 CMM 选择性接收 | 原 Face 消费者保留独立 G 及 CMM mask；`BindNativeShadowMask` 仍要求真实 receiver/normal/atlas resolve | 需要 HoCharacterShadow 等适配或独立 producer，不能直接复用 URP 主阴影 R |
| cloth05 overlay shadow card | 与 cloth03 几何面罩分开；有独立 depth/identity/composition 合同 | 需要先补语义和深度接口，再决定复用 Ho 效果或新加阶段 |

暂停期间，保存场景和预览控制器的实际 `Start` / 面罩显隐入口均保持 type5 未接影卡关闭。几何面罩正常显隐，骨骼不禁用；`SurfacePriorityReload-20261115-044634` 的32项真实方法检查及保存重开验证通过。此防回归措施不构成原影卡算法实现。

原生 CP 主光/环境组合、Face 精确 SDF、阴影相关高光方向、Cloth P.R/A 与专用原始 BC6H 反射、局部 Default/Ramp/Spec/Rim/Fog，以及 CP8/9 AutoRim 和 Face CP14/15/16.z 的材质消费者均已进入普通材质 pass，详见 `IlluminationIntegration.md`。这些数学消费者不需要单独 Renderer Feature，但相关阴影/深度资源仍需真实生产者。原 palette header 的 rootBone 选择与六组动画 frame 已恢复并接入；源静态/构造回退/模型坐标转换仍不等同原游戏同帧状态。最新 MaterialChecks 为603项断言 / 154次生产材质采样，另有3次独立 GPU 屏幕 Load oracle draw；不是603项独立公式。固定报告 `material-checks-whole-ps-snapshot-pass.json` 的 SHA256 为 `48FCBC2875D5D43830F7ACDDD48DFD71DE64D198679D1874C229F0FC75D1C95B`。同一生产快照另通过83组生产顶点入口、149组显式raw-varying适配器的完整原PS消费对照，见 `WholePsSnapshotAudit.md`；这些结果不替代原深度/阴影生产链和同帧整景。下文11:36的476/122为历史记录。

`BindNativeShadowMask` 的 RG 契约独立于旧 self-shadow 接口：R 是原 screen resolve 已施加 directional strength 的场景阴影，所选 opaque Forward 再施加一次同一 strength 后应用 CP1.z；两次都属于原链，不能化简掉。G 是 **character atlas 的 raw visibility**，不是 ContactShadow、最终 main castShadow 或 CP1.z 调整值。原 resolve 的 pass0 使用 Stencil Ref4 / ReadMask7 / NotEqual、输出 G=1；Character pass1 使用 Ref4 / ReadMask7 / Equal，按 GBuffer receiver identity 和 oct normal 查询角色 atlas。生产者必须保持当前相机、像素/eye/slice、身份和深度契约；消费者已恢复 mip0 整数 `Load`，不是归一化 UV 的双线性采样。详见 `SourceShadowProducerAudit.md`。

原女管 Overview 的12个原生灯、最终线性颜色、priority/相机距离排序及五个动画 follower 已接入 decoded publisher；不能粗暴换成12个普通URP灯。当前使用完整枚举，未恢复原候选/culling/容量/cluster列表。不透明 Hair 的 AutoRim 另需偏移场景深度。HairT 的 `BindNativeHairTShadowInputs` 独立接收已经 directional-strengthened 的 scene R=`_3707` / role G=`_3703`，仅 R 再应用 CP1.z；它不读取 opaque RG。旧独立 role 接口保留为 URP scene + 原 role 的 partial adapter。实际生产 ForwardLit 的16断言/16 draws通过，最大误差 `5.960464477539063e-8`；不等于原 atlas 生产者完成，详见 `HairTShadowInputsAudit.md`。缺有效生产者时，两盏原始 shadowed punctual Rim 仍按守卫跳过贡献；当前正式链已发布明确无遮挡 visibility 与真实深度。CP AutoRim 所需的其它 screen/role 原资源仍按各自门控处理。

基础色、法线、打包材质参数、漫反射色带、材质高光、面部 SDF、头发各向异性、眼部 MatCap/视差、自发光、材质空间 Rim 和 inverted-hull 外轮廓仍由同一材质 pass 完成。正式链同时依赖上表的资源生产者，不再以零 Feature 状态定义成品。这里的 SDF 是美术控制的明暗分区，不能视为真实发束遮挡。

场景深度、对象语义、多对象遮挡、跨像素滤波、独立阴影图、屏幕空间间接光和透明排序需要额外渲染阶段。正式升级入口负责安装当前使用的 Feature；其余 Ho 对接项在下表明确区分已接入、仅有接口和未实施。

本轮已恢复 build `20261016_66da2b09` 女管理员自身的 14 个 Material、真实 texture ST/keywords、Texture2D 导入设置、队列/禁用 pass 和原始 DXBC。匹配 forward 像素程序与可读 HLSL 保存在 `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/`。此前因旧解析器结构错配得出的 `metadata_only` / 外部 blob 缺失结论已撤回；RS 坐标不再是仅凭属性名猜测的未知项。原始资源、程序恢复与 URP 最终视觉等价仍是三项不同的事实。

## 已进入基础材质的本轮内容

| 内容 | 当前实现与原始输入 | 不应混淆的未完成部分 |
| --- | --- | --- |
| RD / Skin LUT | 独立 shadow/albedo 分支、P.B 明暗 gate、chroma 加权与有界亮度恢复；RD/RS 按原始 Linear + Clamp 导入；LUT 为 RGB、Y 不翻转，依关键字启用；source-static CP/原生光照输入已发布 | Auto IV 资源、live irradiance/曝光和同帧环境状态仍未闭合，不能把局部公式及源候选发布称为整个光照系统完成 |
| Skin native / Face 材质内核 | 原生 shadow-dependent H/NDF、`.04*Specular` F0、`.96*(1-metallic)`、CMM R/G/B 与独立 `_SDFRimColor`；完整 XY/RGB Highlight 仅进主灯；Emotion 2×2 atlas 真 keyword gate；LUT 在 Emotion 后、rim 前取索引。对应绝对值/关键字/LUT/三灯模式 GPU 夹具已通过；source rootBone palette 列已恢复 | CP8/9 与 Face CP14/15 消费者已实现，缺项转为原 screen/role/depth 生产者及 live CP 状态；Auto IV、运行时表情控制、目标镜头采样和同帧画面对照仍未闭合 |
| Native 法线与正反面 | Body/Cloth R×A/G、缩放前重建 Z、raw interpolated N/T、归一化后 front/back factor；Face 无图几何路径。独立 GPU compute 和80个真实透视 raster case通过，生产 ForwardLit 三类正反面夹具也通过 | 原纹理实际采样、动画/蒙皮全链及目标镜头下的 mip/最终画面对照仍独立验收；见 `NativeNormalAudit.md` |
| CP 次级 AutoRim / Face rim | CP8/9、Face CP14/15/16.z 的原式 helper及真实材质调用已实现；逐 renderer origin、pre-radiance diffuse cutpoint、非零与缺资源门控 GPU 检查通过 | 当前 CP8.rgb 为 source-static 0，CP14.rgb 为 constructor fallback 0；不证明所有 live frame 都禁用。opaque G、Hair depth 与 HairT role-atlas 的原生产者仍未适配 |
| Cloth native specular / RS | camera-modified H、原生 NDF/visibility 与 `.04*P.G`；RS U=`D_raw*(alpha²+.0001)`、V=`(1-metallic)*(1-smoothness)`；原始导入关闭额外 broad/aniso 艺术波瓣 | 非零 clear-coat 分层、未启用的其它材质分支、环境能量与法线过滤差异仍待核对；本目标四件 cloth 的 clear coat 为 0 |
| Hair native | HN.RG diffuse / BA specular；P.R 各向异性 frame、P.G reflectivity、P.A 次瓣；原生 RS、次瓣抑制、Stroke R signed shift、Line 乘性暗化/饱和度及真实 keyword gate；独立 ST；source rootBone palette frame；raw TBN 与原2^-14 main-half floor已独立GPU验证。Hair/HairT 的 authored back-face factor 及 HairT 独立 resolved RG 消费者已通过16项生产片元检查 | CP AutoRim 消费者已接入；不透明 Hair 的原深度/阴影生产者、HairT独立scene/role生产者及 draw-under-brow 仍未闭合。独立“高度压暗”尚无所选 dry 程序证据，不能添加自创渐变当作恢复 |
| Iris native / brow 分类 | UV 圆盘、视差 Y×.25、两套伪球法线、MatCap RGBA 交叉混合、alpha scattering；brow 属于 Eye family，关闭 iris 几何与通用 GGX | 眼睛越过头发的捕获/深度显示需独立渲染链；它不能由 iris 高光或透明混合自动实现 |
| 基础 inverted-hull 外轮廓 | `CharacterOutline` / `SRPDefaultUnlit` pass 已实现，含 FOV/投影宽度、平滑法线入口、RG 宽度/Z mask、alpha clip 与原始色彩控制 | 内轮廓、屏幕深度边缘、屏幕扩张场和动态背景剪影属于另一类生产链；基础 hull 不代表它们已实现 |
| 原始资源覆写与审计 | 隔离 importer 先清社区残留，再读取材质/资源 DTO 和 `unity_texture_payloads.json`；39 张原始 GPU 纹理、324 mips、56,188,400 bytes 原样保存为 native `.asset`，BC5×4 / BC7×28 / RGBA32×7，独立第二 Unity 进程 raw SHA/format/sRGB/mip 校验通过。PNG 只作检查副本；原先缺 PNG 的眼影已由 native payload 恢复 | 完整纹理字节保留不等于所有原始字段均有消费者，材质实例化/别名/禁用条目仍按场景审计。Face 的 `_HIGHLIGHT_MAP` partial 是 keyword/runtime 边界，不代表 RGB 公式未实现；不能用 TexturePayloads-only 的未实例化行判断场景材质状态 |

2026-11-14 11:36:44 单次 MaterialChecks 已在 Unity 6000.3.15f1 / D3D11 / RTX 4060 / Linear、零自定义 Feature 下通过：122 次采样均只有一次 render request。476 项断言由 244 项前后关键字/属性状态、122 项 finite 和其余 110 项功能/数值/渲染状态/编译检查组成，不能称为 476 项独立数学验证。Skin 的 43 次采样、41 项功能/数值/导入检查包含 LUT、三灯模式 Highlight、非平坦法线和真实 Face 空槽导入链。此结果不完成原游戏同帧视觉对照，也不替代原始 FBX/动作验收。

## 仓库归属与证据版本

| 代号 | 本机仓库 | 调研时提交 | 角色 |
| --- | --- | --- | --- |
| U | `D:/Unity_Fork/HoUrp17.3.0` | `df159689e0636c9fa71725e932f2609e844f506c` | URP 基座，包名仍是 `com.unity.render-pipelines.universal` |
| E | `D:/Unity_Fork/lilToon-URP-Extensions` | `380c6310907ec4d7eee906d3c04e9c3283e04f5a` | Ho 专用效果、GB/OB/SB/AC 数据体系，包名 `jp.lilxyzw.liltoon.urp.extensions` |
| L | `D:/Unity_Fork/lilToon` | 本机工作树 | 已有 Ho 材质消费者，可核对语义，不应将其中接口视为自动适用于本包 |

下表源码路径以对应代号的仓库根目录为起点。E 大部分代码位于 `lilToon.URP.Extensions.*` 命名空间。不要把 HoURP 基座和 Ho 扩展包混为一个依赖项。

## 061736历史独立回放记录

以下记录保留当时隔离对照的成功范围，不代表当前正式 Feature 的开关状态。当时使用默认 false 的 `disableRimShadowOcclusionForPreview` 进行局部无遮挡比较；当前正式链保持该 bypass 关闭，由上表的当前相机 producer 发布明确的无遮挡 visibility 与 Hair 深度。旧实测机位和6张后台对照见 [CapturedCameraAndRim.md](CapturedCameraAndRim.md)。

| 本轮差异 | 当前状态 | 阶段判断 |
|---|---|---|
| 机位/画幅 | 061736未抖动pose及FOV规则已接入独立副本 | 不需Feature；TAA时序/抖动另记 |
| 右侧Rim/侧光 | 两盏原Rim实际绑定，CP8 AutoRim=0；无遮挡对照恢复右侧外套边光 | 材质公式不需Feature；正确遮挡及Hair depth需要真实资源 |
| 背景/地板摆位 | 原CharInfo四mesh/五draw已对应，原几何/TRS/Bounds保存重载通过；修正重复Y反射的新墙/地板/角色组合已保存重载并自然Play，312骨骼中296根localPose变化；新HDR上17原Bloom+两原352逐raw相同，显示行序已独立GPU校准，见 [NativeWallFloorBasisStudy.md](NativeWallFloorBasisStudy.md) | 墙面材质不需Feature；墙尚无未改DXBC的独立native raster oracle，当前固定basis不等于通用自由相机。外球、AO/DoF/cast及游戏画面分别验收 |
| 地板基础材质/SDF | 原54/87完整PS、原VS、4v6i/两张BC7全部mip已在Unity实际运行；确认原VP已含负Y。正确IdentityRows下camera/direct逐bit相同，九MRT对原native固定容差全部通过；早期重复反射造成的20,770超限现场保留，见 [NativeFloorCameraTransport.md](NativeFloorCameraTransport.md) | 材质消费者不需Feature；当前只通过固定捕获basis。authored opaque/ZWrite/LEqual/CullBack已解析，live状态/自由相机及组合scene分别验收。缺失scattering 3D输入保持接口，开启而缺资源时拒绝 |
| 地面投影/脚AO | 原68/69 producer→105 receiver已对应；生产raster在三个受控row的12,288,000个SH分量、全部packed输入与half-depth逐raw相同，见 [NativeVisibilitySHRaster.md](NativeVisibilitySHRaster.md)；当前cast仍关 | 仍需真实depth/normal、场景stencil、动态骨骼到capsule CPU repack与Ho调度。固定raw输入的producer通过不等于真实脚AO已接入，不能用普通SSAO代替 |
| 调色/Bloom | 隔离研究 HDR 接入17级R11→原352；新source上两套LUT的全部中间与encoded输出逐字节相等于重新执行的原DXBC，见 [NativeBloomDisplay.md](NativeBloomDisplay.md) | 研究结果不自动合入正式场景；当前正式链使用 Display Feature，原sampler、LUT环境身份和同帧游戏视觉未验收 |
| 景深 | `EndfieldCameraNativeDepthOfFieldRendererFeature` → 原107–117 compute graph | 11阶段使用当前HDR/opaque+透明衣摆depth；每帧temporal reset，64对齐与subject far-focus适配明确暴露。Gaussian停用；不声称历史/运动与原游戏等价。 |

## 效果选择表

| 目标效果 | 已有实现 / 真实源码入口 | 接入所需输入与约定 | 建议 | ZMD 状态 |
| --- | --- | --- | --- | --- |
| 主光、附加光与标准级联阴影 | U `ShaderLibrary/Lighting.hlsl`、`RealtimeLights.hlsl`、`Shadows.hlsl` | 标准 URP 灯光、阴影宏与 ShadowCaster/Depth pass | 保持基础路径，无需 ZMD 独立 Feature | 基础实现范围 |
| 基础外扩轮廓 | ZMD `Runtime/Shaders/EndfieldOutline.hlsl`、`EndfieldCharacter.shader` 的 `CharacterOutline` | 当前蒙皮/UV/法线、可选平滑法线、原始 outline mask 与 alpha clip；source disabledPasses 决定是否绘制 | 保留材质内 inverted hull，无需另开屏幕 Feature | 已实现且受控 GPU 夹具通过；完整视觉待验收 |
| 原始角色预深度与材质深度测试 | 原始 Material `_ZTest` / `_ZWrite` 与 `disabledPasses`；原 Shader 的 character-depth / overlay-depth 阶段 | 相同蒙皮、裁切、双面、目标身份与深度精度。主体源 `_ZTest=3`（Equal）、HairT 源数值为2；不能将后者误记为5或仅凭 reversed-Z 手动反转。普通相机深度纹理不等于这条阶段链 | 待恢复阴影/深度工作时再核对 U/E 中可复用的调度；当前 opaque 保留 LessEqual4 适配，不硬开 Equal | 原生产链未适配；HairT 源 ZWrite1 / ZTest2 和独立 alpha blend 已保存，但两视图新增 RGB 为0，不能计为完整深度/合成效果 |
| 角色高分辨率自阴影、软阴影 | E `Runtime/CharacterShadow/HoCharacterShadowRendererFeature.cs`、`HoCharacterShadow.cs`、`Shaders/HoCharacterShadowSampling.hlsl` | `HoCharacterShadow` 登记角色；OB Renderer 身份；`_HoCSAtlas`、`_HoCSActive`、组/部件表；采样文件也依赖 RTShadow 采样契约 | 优先接现有 Ho-CharacterShadow；不要另建功能重叠的 ZMD shadow atlas | `_ExternalSelfShadow` 接口；适配未完成 |
| 原生 screen-shadow RG resolve / character atlas | 原始 ScreenSpaceShadowResolve 两个分类pass及角色atlas producer已审计；E CharacterShadow、GB/OB/深度阶段是候选基础 | Ref4/ReadMask7，pass0 NotEqual输出G1，pass1 Equal按receiver身份/oct normal过滤atlas；R的producer/consumer两次strength均保留，G保持raw；当前像素/eye/slice与寿命一致 | 比较Ho atlas/owner数据后补最小原契约resolve adapter；不能把Ho raw atlas、ContactShadow或通用self-shadow直接绑定RG | native整数Load消费者及独立GPU负例已通过；原classified producer、身份writer/atlas/filter适配未完成 |
| HairT 独立 scene / role resolve | ZMD `EndfieldExternalInputs.BindNativeHairTShadowInputs` / `EndfieldIlluminationBinding.hlsl`；原 HairT 直接查 CSM/ASM 和角色 atlas，不消费 opaque screen mask | 当前相机、full-resolution integer-pixel RG；R=`_3707`、G=`_3703`，二者已应用 directional strength。仅 R 在材质中应用 CP1.z；G 同供 material gates 和 AutoRim。旧 `BindNativeSecondarySpecularInputs` 只在无完整 HairT resolve 时供 partial adapter 使用 | 基于 Ho 的真实 scene/role 结果分别还原原 resolve stage 与 receiver/filter/strength 后绑定；不能复用 opaque raw G 或已 CP1.z 的主阴影 | 独立接口、优先级、opaque RG 隔离与 stage 数值16项/16 draws通过；原 scene/role atlas 生产者、像素身份、动态分辨率/XR及最终画面仍未闭合 |
| 独立附加灯、第二方向光阴影 | E `Runtime/ShadowCast/HoShadowCastRendererFeature.cs`、`Shaders/HoShadowCastSampling.hlsl`、`HoShadowCastShaderContract.cs` | `_HoShadowCastAtlas`；`HoShadowCastMainAttenuation` / `HoShadowCastTryGetAdditionalLightAttenuation`；容量 keywords `HO_SHADOW_CAST_CAPACITY_MEDIUM/HIGH` 与 CPU 档位一致 | 角色确有多灯投影需求再接，避免同一灯重复乘两份 shadow attenuation | 仅调研 |
| 原生 Overview NPR 灯阴影与 Hair Rim 深度 | ZMD `EndfieldPunctualVisibilityRendererFeature`、`EndfieldPunctualPublisher` / `EndfieldPunctualBinding.hlsl` | 按稳定 source-light slice 发布最终 visibility array；opaque Hair 消费真实当前相机深度与匹配 ZBuffer/ScreenParams。原遮挡若恢复仍须保留 filter/projection、receiver 和 slice 身份 | 当前采用明确无遮挡策略，不把 Ho raw atlas 直接当最终可见度 | 正式链已接 32 个无遮挡 slice 和实际 depth；原 punctual 遮挡未恢复 |
| 发束对脸的屏幕空间投影 | E `Runtime/CharacterSpecialization/HoCharacterSpecializationRendererFeature.cs`、`HoCharacterSpecializationSettings.cs`、`HoCharacterSpecializationShaderConstants.cs` | OB 的 Face/Hair 标签与角色组；`_HoCharacterHairShadowParams*`、颜色；Feature 的语义、捕获和合成链 | 优先复用现有 hair shadow，针对 ZMD 的脸/发子网格补语义适配；这是屏幕空间近似，不能标为游戏原算法 | `_ExternalHairShadow` 接口；适配未完成 |
| 被头发遮挡的眼睛可读性 | E 同上；`Shaders/HoCharacterCaptureCommon.hlsl` | `LightMode=HoCharacterCapture`；`LilHoCharacterBuildCaptureOutput` 双 MRT；OB Eye/Face 标签，角色 ID；`_lilHoCharacterEyeColorTexture` / `EyeDataTexture` | 使用既有 eye reveal；需要真实材质 capture pass，不以透明混合代替 | 基础包不启用；capture pass 待接 |
| 屏幕空间亮边 / 深度边缘光 | E `Runtime/ScreenProcess/ScreenProcessShaderConstants.cs` 的 `EdgeLightShaderName`；`Runtime/CharacterSpecialization/HoCharacterSpecializationSettings.cs` 的主体 / 增强轮廓 | GB 法线深度、AC/OB 角色覆盖与选择；Feature 后处理参数；与材质 Fresnel Rim 的算法和输入不同 | 先比较 ScreenProcess EdgeLight 与 CharacterSpecialization 主体轮廓，选一条适合参考画面的链；都不是只加一张 Ramp 就可完成 | `_ExternalScreenRim` 接口；适配未完成 |
| 屏幕描边、内轮廓与外扩场 | E `Runtime/CharacterSpecialization/Shaders/HoCharacterSubjectOutline.shader`；`Runtime/GeometryBuffer/HoGeometryBufferShaderConstants.cs`；`Runtime/GeometryData/HoGeometryDataRendererFeature.cs` | `HoGeometryBuffer` / `HoGeometryBufferOutlineNormalDepth` pass；OB owner；修正后的几何法线，角色语义，像素宽度 | 优先已有 GB/GD + CharacterSpecialization；与已实现的材质 hull 分开开关、分开验收 | 仅调研；基础 hull 不能计作这一条的完成 |
| GTAO / 接触遮蔽 | E `Runtime/GTAO/HoGTAORendererFeature.cs`、`HoGTAOShaderConstants.cs` | GB normal-depth、运动/历史数据；公共 `_HoAOTexture.r` 是可见度，1 为无遮挡；它不是金属度或“阴影比例” | 后续桥接到间接/直接明暗响应时分别控制，不将 AO 重复相乘 | 无默认依赖；尚无专用 AO 权重属性 |
| SSGI / 彩色反弹光 | E `Runtime/SSGI/HoSSGIRendererFeature.cs`、`HoSSGIShaderConstants.cs` | `_HoGITexture`；GB 几何和屏幕历史；输入源、时间滤波与曝光域需要核对 | `_ExternalGI` 作为线性间接光输入的权重接口；接入时确认其添加位置，避免同一 GI 既材质采样又屏幕合成 | 接口；适配未完成 |
| Ray-traced 软阴影 | E `Runtime/RTShadow/HoRTShadowRendererFeature.cs`、`HoRTShadowReceiver.cs`、`Shaders/HoRTShadowSampling.hlsl` | DXR/RT 配置、OB 接收组；`HoRTShadowTryMainVisibility(positionWS, owner, out visibility)`；有效生产者、owner 和深度关联检查缺一不可 | 性能与平台允许时作为高质量可选方案；不要绕过 owner/depth 验证直接采 `_HoRTShadowVisibilityTexture` | 仅调研 |
| 屏幕 SSS / 透射扩散 | E `Runtime/SubsurfaceScattering/HoSubsurfaceScatteringRendererFeature.cs`、`HoSubsurfaceScatteringShaderConstants.cs` | AC 覆盖率与 SB 表面参数；profile ID、厚度、透射；`_lilHoSSSDiffusedTexture` 等是屏幕合成资源 | 女管皮肤先用材质色带建立基准；确需空间扩散时再接 Ho-SSS，不重复开发 blur feature | 无默认依赖；材质厚度语义 pass 待补 |
| 透明层次 / OIT | E `Runtime/OIT/WeightedOITRendererFeature.cs`、`WeightedOITShaderConstants.cs` | 自定义 `LightMode=lilToonOIT`，accumulation/revealage MRT；不是标准 Forward pass 的直接替代 | 先保留原始 cloth02 透明、hairt 2985 / ZWrite=1、cloth03 alpha-test 等不同合同，不为避排序而统一裁切；只有比较证明需要时再考虑 Ho OIT，并记录与原算法差异 | 标准透明基础路径；原始深度次序/OIT 均未闭合 |
| 地面反射 / 平面反射 | E `Runtime/PlanarReflection/HoPlanarReflectionSurface.cs`、`HoPlanarReflectionRendererFeature.cs` | 镜面平面组件、SB 反射参数、GB/OB/AC；`_HoPlanarReflectionProcessedTexture` | 属于预览环境可选效果，不是女管角色材质复刻的阻塞项 | 仅调研 |
| 原角色界面调色、Bloom 与 Vignette | 正式 `EndfieldDisplayRendererFeature` 复用原304消费者；原 builder、352和17级R11 Bloom图另保留研究回归 | 正式输入是 HDR camera color 与本机原LUT，输出 display-linear，由 URP 最终编码一次；研究 `EncodedOutput` 则须 non-sRGB 目标。两者不可混用编码合同 | 正式链选用 `CharInfo_Env`、exposure1、原暗角；不再使用旧 Neutral 适配。完整原 Bloom / 352 未合入 | 正式环境身份与游戏画面尚未验收；研究 raw 回归范围见 `NativeBloomDisplay.md`、`NativeBloomChain.md` |

## 跨 Shader 适配的基础数据

下列 Pass 并非已经加入 ZMD shader；它们是复用现有 Ho 效果前需要实现并验证的数据契约：

| 数据 | 生产 / 消费入口 | 必须保持的语义 |
| --- | --- | --- |
| Object Buffer / 稳定身份 | E `Runtime/ObjectBuffer/HoObjectBufferShaderConstants.cs`、`Shaders/HoRendererIdentity.hlsl`、`HoObjectBufferGroup.cs` | `LightMode=HoObjectBuffer`；Renderer Shader User Value 的低 16 位是 OB partId，高 16 位给 GD；Face/Hair/Eye 标签在 OB 部件表中。缺失 OB 时角色捕获不应伪造身份。 |
| Geometry Buffer | E `Runtime/GeometryBuffer/HoGeometryBufferShaderConstants.cs` | `HoGeometryBuffer` 与可选 `HoGeometryBufferOutlineNormalDepth`。深度、normal、coverage、owner 必须匹配实际 alpha clip、蒙皮与双面规则。 |
| Surface Buffer | E `Runtime/SurfaceBuffer/HoSurfaceBufferShaderConstants.cs`、`Shaders/HoSurfaceBufferCommon.hlsl` | `HoSurfaceBuffer`、`HoSurfaceSemantic`；使用共享 octa 法线与 owner 两字节编解码。颜色、发光、材质参数、反射、分类、owner 应由真实材质输出。 |
| Attribute Composite | E `Runtime/AttributeComposite` | 合成 OB 与 SB 的归属和语义，不能通过“材质名包含 hair”代替每像素身份。当前 Ho-SSS 等消费者以 AC 为门面。 |
| Eye / Face capture | E `Runtime/CharacterSpecialization/Shaders/HoCharacterCaptureCommon.hlsl` | `HoCharacterCapture` 双目标输出、捕获覆盖率和线性深度；复用 `LilHoCharacterBuildCaptureOutput`，裁剪规则与主 pass 相同。 |

## 需要数据或材质实现，但不应先新增 Feature 的内容

| 未闭合项 | 已有证据 / 当前接口 | 应先完成的工作 | 是否必需 Renderer Feature |
| --- | --- | --- | --- |
| `CharacterParams` / IV / 全局曝光和环境乘数 | native CP producer、actor Overview/global source stack与手动曝光settled target已恢复并逐相机发布，fallback单独标记；原 Material sidecar本身不含live值 | 补 Auto IV 资源和 live Sun/曝光/环境状态，保留 source-static、constructor fallback 与同帧观测区别 | 单纯常量/矩阵发布不需要；若输入是渲染纹理，再按生产链接入 |
| Hair / Skin 蒙皮 palette 参考 frame | 原 palette header 已确定为有效 renderer rootBone localToWorld、否则renderer Transform；12 renderer对应6组，native-to-imported-rest修正随动画发布。独立实际.anim曲线审计通过144帧 | 后续核对GPU camera-event时刻、残留变形差异与同帧游戏姿态；不再把已闭合的rootBone生产者列为未知，也不将其泛化为所有角色/路径 | 常量/矩阵 property-block 发布不需要新 Feature |
| Face emotion atlas / expression indices | `_EMOTION_MAP` 真 keyword、原生 2×2 UV/alpha blend、原始 index/blend 已实现并通过四格、keyword-off、blend-zero GPU 检查 | 恢复运行时 animation/controller 的表情索引、混合值和更新时序；材质公式完成不等于表情行为恢复 | 材质内 atlas 采样和动画参数不需要 |
| Face 完整 Highlight / `_SDFRimColor` | 完整 XY view offset、RGB 采样、独立 CMM rim-albedo 已实现；三种灯模式证明 Highlight 不随附加灯重复；原 `_HighlightMap` 使用兼容 `_FaceLipMap` 槽位；source palette列及CP候选已发布 | 补live CP/IV、原阴影生产者并核对目标画面。旧审计里的 keyword partial 不能再解释为红通道唇图近似；source候选不是同帧radiance/shadow | 局部采样/数学不需要；真实发束遮蔽另外接 |
| Skin normal / mip 精确性 | Body/Cloth/Face raw TBN与正反面生产调用已修正；独立compute2160 fixtures及80个真实透视raster case通过。CMM linear-clamp/implicit mip采一次复用G。39张原始BC/RGBA payload与324 mips已跨进程校验；独立 native bias API 与 sampler 的100 draw/400观测通过 | 两帧原游戏 global bias 均为-1；独立输入不改URP全局，HairLine仍不加bias。真实预览已在核验20条draw后发布捕获-1并验证保存重开；实际模型的动态几何、目标镜头mip、原环境与同帧game parity仍需验证，见 NativeSurfaceMipBiasContract | 数据、材质采样与全局参数发布本身不需要新 Feature |
| 非零 clear coat / 其它静态材质分支 | 原程序与字段可审；本目标 cloth clear coat 为 0 | 另建源值明确的非零夹具验证 normal、金属、Fresnel、base/diffuse 能量与 IBL，不能从本目标零贡献推断通过 | 局部分层材质不需要；环境资源另行核对 |
| 原始网格与动作重映射 | 原FBX已提升为默认，三段原动作的bind-reference映射、实际BakeMesh/GPU变形刷新已验证，素材和工程仍在隔离目录 | 保留15个未映射deform bone、领口权重与IK/LookAt/布料动力学边界；构建/变形通过不等于原游戏动画和材质同帧一致 | 不需要；它是角色数据与导入工作，不应转成渲染 Feature 问题 |

### 后续接入次序

1. 固定已修复的原始FBX、三段原动作、source-rest修正与当前材质/灯光基准；保留残留骨骼/领口权重和runtime动力学边界。社区旧网格基线与默认原始网格分开标注。
2. 先完成当前正式 Feature 的保存重开、开关画面、真实动画与 Player 验证，不再建立第二套零 Feature 材质。
3. 只有选用依赖 OB/GB/SB/AC 的 Ho 效果时，才补相应材质 pass，验证轮廓、蒙皮、裁剪、owner 与法线的一致性。
4. 角色自阴影、头发投影和眼睛可读性分别验证选择性投射/接收，不能通过恢复全局 cast 绕过面罩问题。
5. 当前 AO / DoF / 地板投影保留适配边界。日后以原生算法或 Ho 效果替换时逐项 A/B，避免同一贡献被材质与屏幕合成重复添加。

## 基础包已保留的材质入口

| 属性 | 默认值要求 | 物理量 / 用途 | 接入时注意 |
| --- | --- | --- | --- |
| `_ExternalSelfShadow` | 0 | 外部自阴影贡献权重 | 生产者输出必须定义为可见度（1=无遮挡）或阴影量（1=遮挡），适配器只转换一次。必须有逐相机有效性。 |
| `_ExternalHairShadow` | 0 | 头发对脸的独立遮蔽权重 | 只作用于真实 Face 语义；若由 Ho Feature 后合成，不得再次乘基础颜色。 |
| `_ExternalScreenRim` | 0 | 屏幕空间边缘亮度贡献权重 | 外部纹理的曝光域、线性色域与像素宽度须明确定义；与材质 Rim 可独立开关。 |
| `_ExternalGI` | 0 | 外部线性间接辐照贡献权重 | 黑为中性输入；避免屏幕合成和材质消费双重添加。 |

`Runtime/Shaders/EndfieldInput.hlsl` 定义了以下独立全局输入。它们不是 Ho 内部资源的别名；适配器必须显式发布。上述四个 float 只是材质消费契约，不承诺任何现有 Ho Feature 会自动向它们发布资源。

| 全局输入 | 内容 | 有效性 / 中性值 |
| --- | --- | --- |
| `_EndfieldExternalFlags` | x=自阴影，y=屏幕 Rim，z=头发投影，w=GI；分量大于 0.5 表示对应纹理对当前相机有效 | 默认全 0；每个相机开始必须清零。不可沿用上一相机/帧的有效标记。 |
| `_EndfieldSelfShadowTexture` | R=线性可见度，0 全遮挡、1 无遮挡 | 无效时 flags.x=0；有效中性纹理是白色 |
| `_EndfieldHairShadowTexture` | R=Face 专用可见度，0 全遮挡、1 无遮挡 | 无效时 flags.z=0；有效中性纹理是白色 |
| `_EndfieldScreenRimTexture` | RGB=线性加法光照贡献 | 无效时 flags.y=0；有效中性纹理是黑色 |
| `_EndfieldGITexture` | RGB=线性间接光贡献，在 albedo 调制之前消费 | 无效时 flags.w=0；有效中性纹理是黑色 |
| `_EndfieldIlluminationScreenShadowMask` / `_EndfieldIlluminationScreenMaskValid` | opaque 原生 RG：producer-strengthened scene R，raw character-atlas G；当前片元整数 mip0 Load | 每个相机 Clear valid；原 receiver/atlas 生产者缺失不能以绑定白图视为完成 |
| `_EndfieldHairTShadowInputs` / `_EndfieldHairTShadowInputsValid` | HairT 独立 full-resolution 整数 mip0 RG：R=原 `_3707`，G=原 `_3703`；两者已 directional-strengthened | 每个相机 Clear valid；完整 resolve 优先于 legacy role。只对 R 应用 CP1.z，不读取 opaque RG |
| `_EndfieldSecondaryCharacterShadow` / `_EndfieldSecondaryCharacterShadowValid` | legacy normalized-screen-UV role endpoint，值为 HairT 原 `_3703` | 无完整 HairT RG 时供 material gates / AutoRim；主场景一侧可使用 URP adapter 或证据明确的 forced fallback。缺 role 则 AutoRim 不贡献；不是完整 native resolve |

上述四种 legacy external纹理使用当前相机归一化屏幕UV，XR通过 `TEXTURE2D_X` 对应数组切片；原生 opaque mask 与 HairT resolved RG 是两个彼此独立的合同，均采用当前片元整数像素 `Load`。Ho的raw RTShadow包含owner/depth验证等额外契约，不能直接绑定到简化visibility或原生RG输入；必须在适配阶段完成表面关联、原始强度/过滤及拒绝策略。屏幕空间Feature在透明物体后执行时，也不能将它尚未产生的结果倒接给同一帧的早期材质pass。

## 可能需要新增的内容（尚未实现）

| 候选内容 | 为什么可能需要 | 建议落点 | 优先级 |
| --- | --- | --- | --- |
| ZMD ↔ Ho 通用材质 pass adapter | Ho 现有生产链主要已有 lilToon pass 消费者；ZMD shader 需要正确输出相同 GB/OB/SB/capture 数据 | 单独可选适配模块，依赖 E，基础包不强依赖 | 高，选择 Ho Feature 后实施 |
| 原始 character / overlay 预深度调度 adapter | 主体源 Equal3 与 HairT 源 ZTest2 的目标/深度生产链尚未复现；原两者 RT0 resource/view 身份不同，仅复制队列和禁用 pass 不足以组成这条链 | 复用现有 Ho 角色登记与 depth/capture 阶段；先确认原算法，再决定最小绘制 pass 和 ordering | 暂缓；仍是 hairt / overlay 最终视觉验收前置项 |
| 具有线性中性值与逐相机 valid mask 的外部输入桥 | 防止上帧/其他相机资源残留及未运行的 Feature 产生假阴影 | 小型桥接 pass，发布颜色/可见度和有效标记，不重做 AO/GI 算法 | 高，实际接接口时实施 |
| 若现有 Ho 屏幕亮边无法达到参考效果，再加专用 ZMD 屏幕 Rim | 需要原画面 / 抓帧证明其深度步进、半径和合成与现有 EdgeLight 不同 | 在既有 ScreenProcess/CharacterSpecialization 增加可配置算法；避免先另建一套 | 待 A/B 结论 |
| 基于光空间头发深度的脸部阴影 | 仅当屏幕近似在侧面/遮挡/镜头旋转时明显不够，且高精角色自阴影仍无法满足美术目标 | 角色专化中可选光空间发束遮挡，复用角色登记与 atlas 生命周期 | 低，需参考与性能证据 |

验收须同时看最终画面与数据消费者调试：生产者纹理“有内容”并不证明正确的角色/部件/深度样本被材质消费。已接入的ZMD消费者有各自受控GPU报告；本表Ho扩展生产者的适配条目，在其自身编译、运行和视觉A/B通过前仍保持“未完成”，不能用消费者夹具替它验收。
