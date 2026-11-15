# HoShader Endfield URP

终末地角色材质复刻 UPM 包，目标为 Unity 6000.3 / URP 17.3.0。以女管理员的真实模型、贴图和原动作进行本机验证；包内不包含游戏资产。

**当前集成（2026-11-16）**在 `main` 分支推进，查看器设施由独立的
[`ZMD_viewer`](../ZMD_viewer/README.md) 提供；唯一原工程现位于
`Tests~/ZMD_viewer/UnityProject`。已通过 Editor 检查的 24 个动作来自保留的 3 个基准动作和
21 个新增用户 FBX 派生动作；另行完成的 28 个原生导出与中断批次 562 个文件仍无通过
当前 Unity 绑定的可播结果，原生导出可播数为 0。**本轮viewer、固定槽与档案整合已完成
实际验收**：v13 Build、Viewer核心交互与独立渲染/5组MC1回归通过，实际搜索UI已看图；
唯一工程迁移、环境绑定清理与历史故障证据见[交付验收入口](../ZMD_viewer/Documentation~/DeliveryValidation.md)。
这不是全部角色或整个shader逐像素逆向完成；Inspector OnGUI、Importer故障注入与全时物理
仍保留未执行/保真边界。[本轮记录](Documentation~/ActiveGoal.md)汇总完成范围。

**2026-11-15 历史阶段记录：只维护一套正式 Character 材质和场景，所需 Renderer Feature 直接依赖。** 当轮场景已接入当前相机深度与 Rim visibility、原始 Floor / Wall / GridFar 舞台、原 LUT 显示转换、URP AO / Gaussian 景深、地板专用动态投影与透明衣摆后处理深度。V9 已通过实际 D3D11、保存重开、11张输出和 Windows Player 自然动画验证。原 DXBC 回放仅作测试基准，其数值结果不替代正式场景验收。用户提供的 Warfarin Studio 实现对照见 [WarfarinStudioReference](Documentation~/WarfarinStudioReference.md)。

## 安装与材质

在 Package Manager 中选择 **Add package from disk**，选本目录的 `package.json`。Shader 为 `HoShader/Endfield/URP/Character`。材质面板沿用 HoShader 的中英切换、分组折叠、分组重置和渲染队列约定。

材质类型包括 Body / Cloth / Face / Hair / Eye / Overlay，均使用 `HoShader/Endfield/URP/Character`。正式预览使用原 CP / punctual 参数发布与下述 Feature；不再将缺少这些资源的零 Feature 路径作为另一套成品。

下表保留 2026-11-15 V9 的历史接入快照；当前 native AO/DoF/Overlay/角色阴影与Rim链以
上述本轮交付报告为准，不把旧URP适配表当作最终默认链。

| V9 历史链内容 | 接入方式 | 明确边界 |
| --- | --- | --- |
| 原材质、贴图、光照参数与动画 | 单一 Character shader、现有 importer / publisher / Animator | 保留已校正的颜色参数；原游戏同帧环境与完整视觉仍需对照 |
| 右侧 Hair Rim / 相机深度 | `EndfieldPunctualVisibilityRendererFeature` | 发布 32 个无遮挡 visibility slice 和真实当前相机深度；原 punctual atlas 遮挡暂缓 |
| 原展示舞台 | `EndfieldGridFar`、`EndfieldMenuFloor`、`EndfieldMenuWall` | 使用本机原网格、原格式贴图与恢复参数；资源不随包分发 |
| 脚附近 AO / 背景景深 | 官方 URP SSAO 与 `EndfieldStageDepthOfField` | URP 适配；不声称等价原 VisibilitySH 或原景深 107–117 |
| 透明衣摆后处理深度 | `EndfieldTransparentDepthRendererFeature` + Character 的3个独立 post-depth pass | 正常透明颜色混合后补当前相机深度，修正 cloth02 被当成远景误糊；不改 RGB / opacity，排除 HairT 与 overlay；属于 URP DoF 适配 |
| 地面投影 | `EndfieldStageShadowRendererFeature` + `EndfieldStageShadow` | 当前角色 ShadowCaster 只由专用 atlas 投到 MenuFloor；角色自阴影和面罩选择性接收暂缓 |
| LUT / 暗角显示转换 | `EndfieldDisplayRendererFeature` | 当前明确选用本机 `CharInfo_Env`；环境身份未证明；输出 display-linear 后由 URP 编码一次；完整原 Bloom 链未合入正式场景 |

`Editor/Universal/EndfieldStageEffectsSetup` 在现有 renderer / camera / volume 上配置 AO、景深和不透明角色 DepthOnly；透明 HairT 不强行写入不透明深度。完整场景由隔离的 `EndfieldFormalPreviewUpgrade` 原地升级，避免重新创建另一套角色材质。

本轮报告为 `Tests~/ZMD_URP/UnityProject/TestResults/FormalIntegrated-20261115-v9/formal-preview.json`：`passed` / `reopened` 为 true，实际 floor shadow 9 draws、punctual 32 slices 和当前相机深度有效，11张 GPU 输出通过 finite / 错误色门禁。V9 运行前后13份 `.mat` 文件 SHA 全同；前一轮 V8 仅给5份不透明材质补开 DepthOnly。全身与透明衣摆已人工看图确认清晰、背景保留景深；不据此宣称原游戏逐像素等价。

`PlayerValidation-20261115-v9/player-validation.json` 已实际 `passed=true`：Unity 6000.3.15f1 / D3D11 / RTX 4060，原 overview loop 自然播放4.200246秒，312根骨骼、51,069顶点和9个可见 renderer 均参与验证；不支持材质、非有限顶点和 runtimeErrors 均为0。MC1 四个可用组在 Player 初始化通过，地板投影实际执行9 draws，开关 A/B 差异9,940像素。12张实际动画序列全部不同，同目录 `preview-animation.gif` 可直接查看。Player 构建成功，0 errors / 5 warnings（两项资源名与文件名不一致、MC1 obsolete、两项 HLSL 潜在未初始化）；不把运行通过扩展成原游戏视觉等价。

- P 图：**R 金属 / G 反射率 / B Shadow-AO / A 光滑度**，粗糙度取 `1-A`。原生 Hair 的 P.R 选择各向异性参考 frame，P.G 为高光系数、P.A 为第二高光强度。
- 原始纹理优先按 GPU 原格式和 authored mip 链创建 native `.asset`；法线数据保持线性与原通道。只有显式 PNG 兼容路径才选 Default + `RawRG`，不要让 Normal Map 导入器重排原始 RG/BA。
- 原生 Body Skin 按 `(R*A,G)*2-1` 解码，先重建 Z 再缩放 XY；脸部无 normal keyword/空槽由 importer 设为 BumpScale0，native 早退保持几何法线。非平坦 alpha/scale、scale0 与真实 Face fresh-import/倾斜几何回归已通过，误差分别为 `2.235e-8`、`0`、`7.45e-9`。
- 原生 HN 图使用 RG 漫反射法线、BA 高光法线；先重建 Z 再缩放 XY。旧社区法线混合模式仅作显式兼容分支。
- RD / RS 是彩色响应图，但原始 Texture2D 设置为 **Linear + Clamp**；Skin LUT/MatCap 使用 sRGB。隔离预览优先读取原始 `unity_resource_settings.json`，不要套用旧社区 `.meta`。
- `_SkinNative` 采用原始 body/face 的 shadow-dependent H/NDF、`.04` F0、`.96` 漫反射能量、独立 CMM rim 色；Face 保留真实 Emotion 2×2 图集和完整 XY/RGB Highlight，LUT 在 Emotion 后、rim 前索引，Highlight 仅进入主灯。
- 原生 Face CMM 用 shader 自己的 LinearClamp 与隐式 mip，几何混合复用同一次 G。两份游戏帧中原 `_GlobalMipBias=-1`；独立 native bias API、profile 发布和 sampler/bias 回归已通过。实际预览已在核验20条真实 draw/两份原始窗口后发布捕获-1，不覆盖 URP 全局量；目标镜头的最终采样仍需游戏画面对照。原始 BC/mip 数据已原样保留并校验，见 [NativeSurfaceMipBiasContract](Documentation~/NativeSurfaceMipBiasContract.md)。
- Face SDF 需要 `EndfieldHeadBasis`，在绑定姿态指定头骨后执行 **Calibrate head axes from character root**。模型应朝根节点 +Z；不同模型请调整轴向。
- Eye 支持材质内视差和 MatCap。Body/Cloth 支持自发光、实时阴影和材质边缘光。

`Debug` 可检查 Base / Normal / Packed / Diffuse / Specular / FaceSDF / AO / External。

## 真实角色预览

唯一原工程位于仓库根的 `Tests~/ZMD_viewer/UnityProject`；Shader 历史工具和研究源码仍在
`Tests~/ZMD_URP`，查看器可复用测试源码在 `ZMD_viewer/Tests~`，这些目录均不代表额外工程。
模型、贴图、动画、第三方研究归档、Library、Player 和截图均不提交。历史报告中的
`Tests~/ZMD_URP/UnityProject/...` 保留执行时身份；实际随唯一工程移动的文件现位于
`Tests~/ZMD_viewer/UnityProject/...`，不要按旧路径重新创建工程。

在 Unity Hub 手动添加工程时，选择 `D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。
以下命令从 `ZMD_URP` 目录运行；`Build` 是显式受限的旧 Goo 舞台研究初始化路径，
当前正式入口配置和打开同一个已保存原场景。

```powershell
# 配置已保存原场景的独立查看器（不新建工程、不重建旧研究舞台）
& ..\ZMD_viewer\Tools~\Viewer.ps1 -Action Configure
# 原地升级现有正式场景、保存重开并输出实际 D3D11 图像与开关对照
& .\Tools~\Preview.ps1 -Action Formal -CaptureOutput '<新的绝对输出目录>'
# 打开唯一原工程
& .\Tools~\Preview.ps1 -Action Open
# 在真实 GPU 上运行材质通道/透明/阴影/脸部 SDF 回归
& .\Tools~\Preview.ps1 -Action MaterialChecks
# 对照已隔离的原Uber304完整输出，验证LUT/暗角/编码消费者
& .\Tools~\Preview.ps1 -Action NativePostChecks -NativePostManifest '<local-consumer-fixtures.json>'
# 在独立实时窗口中查看两份原304无Bloom显示候选
& .\Tools~\Preview.ps1 -Action NativeDisplay
# 分别验证当前GPU输入与真正Play模式动画；同一工程不可同时启动
& .\Tools~\Preview.ps1 -Action NativeDisplayChecks
& .\Tools~\Preview.ps1 -Action NativeDisplayPlayChecks
# 061736实测机位与原Rim无遮挡对照，后台检查、不覆盖场景副本
& .\Tools~\Preview.ps1 -Action CapturedPreviewChecks
# 固定2560×1600的当前角色原352/Bloom离屏验证；输入均为隔离本机证据
& .\Tools~\Preview.ps1 -Action NativeBloomDisplayChecks -NativeBloomDisplaySpec '<captured-2560x1600-spec.json>'
# 17级原Bloom链，以及原景深107–117十一个独立核的数值回归
& .\Tools~\Preview.ps1 -Action NativeBloomChainChecks -NativeBloomChainManifest '<native-bloom-chain-fixtures-precise-output-v3.json>'
& .\Tools~\Preview.ps1 -Action NativeDoFChecks -NativeDoFManifest '<dof-controls-manifest.json>'
& .\Tools~\Preview.ps1 -Action NativeDoF111Checks -NativeDoF111Manifest '<dof-vertical-controls-manifest.json>'
& .\Tools~\Preview.ps1 -Action NativeDoFNearChecks -NativeDoFNearManifest '<production-bound-dof-nearfilters-controls-manifest.json>'
& .\Tools~\Preview.ps1 -Action NativeDoF114Checks -NativeDoF114Manifest '<dof-seeded114-unity-manifest.json>'
& .\Tools~\Preview.ps1 -Action NativeDoFFarChecks -NativeDoFFarManifest '<dof-farcomposition-unity-manifest.json>'
# 六组完整连续GPU链，保持112/114同UAV及108/117同scene对象
& .\Tools~\Preview.ps1 -Action NativeDoFFullChainChecks -NativeDoFFullChainManifest '<dof-fullchain-unity-manifest.json>'
# 实际runtime Graph.Record：14张自有目标、11核一次连续记录、24项拒绝输入检查
& .\Tools~\Preview.ps1 -Action NativeDoFGraphChecks -NativeDoFGraphManifest '<dof-graph-unity-manifest.json>'
# 可选URP17 Feature：未改的默认归一化checker回归，含18项登记前拒绝
& .\Tools~\Preview.ps1 -Action NativeDoFFeatureChecks -NativeDoFFeatureManifest '<dof-normalized-regression-unity-manifest-v2.json>'
# 显式原生D32S8/R10输入：55项合同拒绝与25项Feature登记前拒绝
& .\Tools~\Preview.ps1 -Action NativeDoFNativeViewsChecks -NativeDoFNativeViewsManifest '<dof-nativeviews-feature-unity-manifest-v2.json>'
# 原角色阴影resolve：14浮点/14原生RG8/5 stencil，以及14项API拒绝
& .\Tools~\Preview.ps1 -Action NativeRoleShadowChecks -NativeRoleShadowManifest '<role-shadow-unity-manifest-v3.json>'
# 原网格墙面场景与原Bloom/352的组合控制，保留已有预览
& .\Tools~\Preview.ps1 -Action NativeWallBloomStudy -NativeBloomDisplaySpec '<captured-2560x1600-spec.json>' -NativeWallSceneEvidence '<native-wall-scene-study.json>'
# 原地板两条完整材质消费者与原网格/BC7入口
& .\Tools~\Preview.ps1 -Action NativeMenuFloorChecks -NativeMenuFloorManifest '<floor-controlled-audit.json>'
& .\Tools~\Preview.ps1 -Action NativeCapturedFloorChecks -NativeCapturedFloorInput '<captured-floor-unity-input.json>'
# 固定捕获basis：原VP已含Y翻转，不再额外反射clip/PS/raw行
& .\Tools~\Preview.ps1 -Action NativeFloorCameraBasis -NativeFloorCameraBasisInput '<camera-basis-input-v1.json>'
& .\Tools~\Preview.ps1 -Action NativeWallCameraBasis -NativeWallCameraBasisInput '<wall-camera-basis-input-v2.json>'
# 使用相同原始材质参数、模型和镜头进行本地 HGRP Fix 对照
& .\Tools~\Preview.ps1 -Action Reference
# 构建与运行 Windows 图形自检
& .\Tools~\Preview.ps1 -Action Player
& .\Tools~\Preview.ps1 -Action CheckPlayer
```

默认使用 `D:\ZMD_unpack` 恢复的当前版本女管理员模型、材质 DTO、纹理与资源设置，`-OriginalAssets` 可指定该导出目录；动作来自用户提供的 `ENDMINF` 目录，可通过 `-Source` 覆盖。只有显式传 `-OriginalAssets ''` 才使用旧社区研究输入，工程内已有原始副本不会覆盖这个选择。`-Unity` 可指定所需版本的编辑器安装位置；`-Project` 必须指向上述唯一原工程，工具拒绝副本路径。不要把本机游戏资产复制到本 UPM 包。

原始导入按真实关键词启用材质功能，保留贴图 ST、颜色空间、采样设置和队列，并输出 `TestResults/Endfield/original-material-import.json` / `.md`；其中逐项区分 mapped、partial、unmapped 与 missing，数据成功导入不等于材质已经等价。`Reference` 仅在本机隔离工程内复制显式指定的参考 Shader；参考的默认 CharacterParams 尚非游戏运行时原值，截图不能用作原游戏逐像素评分。

真实帧驱动的颜色传输核验发现并修正了两处隔离 importer 缺陷：原 Hair `_AnisotropyColor2` 和 Cloth `_EmissionColor` 写入目标 HDR Color 前，在 Linear 工程中需要显式线性化一次。眼睛三色保持原值，普通 Skin Color 仍交给 Unity 自动转换。fresh 实际导入后的六个关联字段在 D3D11 GPU 读回中均与捕获值误差为0；该检查独立于完整片元公式与整景验收，见 [ColorTransportAudit](Documentation~/ColorTransportAudit.md)。

展示页面罩投影又确认了一处原生输入差异：面罩的原 ShadowCaster 实际执行，但两帧原 ScreenSpaceShadowResolve 均将 scene R 强制为1，角色 G 仍独立。新增默认关闭、带来源的 profile 分支，保留原生 RG 优先级和角色 mask；这项常量合同不需要独立 Feature。实际源窗口、生产片元回归及预览对照见 [CapturedMenuShadowAudit](Documentation~/CapturedMenuShadowAudit.md)，完整角色阴影 producer 仍未完成。

前阶段按用户优先级暂停实时投射阴影，集中校正贴图、通道与颜色；旧图和原场景备份仍保留作基线。10个独立材质的50个原Forward消费槽均有匹配GUID/ST与消费者；HairT恢复独立slot1，五个目标网格原切线恢复，Cloth01使用隔离no-weld副本保留源角点。绑定不等于可见贡献或整景验收，HairBrowMask另pass、HairT目标/深度仍有待办，见 [SurfaceChannelCoverage](Documentation~/SurfaceChannelCoverage.md)。正式场景现已改用 HDR grading、Tonemapping=None 和 `EndfieldDisplayRendererFeature`，不再使用旧 Neutral 临时显示适配；不添加额外 EV。旧独立窗口仅保留为原304无Bloom消费者测试，见 [LiveNativeDisplay](Documentation~/LiveNativeDisplay.md)。

当前已接入可选的原生 CP 光照链、女管 Overview 分层参数、原生主光转换及 Cloth 专用 BC6H 反射立方体。原 palette header 的 rootBone 选择、六组参考矩阵与动画绑定已恢复；12盏原局部灯的最终颜色、NPR类型、顺序和五个 follower 已进入普通材质消费者。`EndfieldIlluminationPublisher` / `EndfieldPunctualPublisher` 按渲染相机发布；真实角色数值只由隔离 importer 创建，不随 UPM 分发。源静态参数、构造回退、坐标适配及未恢复项见 [IlluminationIntegration](Documentation~/IlluminationIntegration.md)。面罩阴影条纹、原局部灯 culling/cluster/阴影、预深度和同帧游戏视觉仍未验收。

当前本机纹理闭包已恢复全部 39 张原始 GPU payload、324 mips、56,188,400 bytes，并验证 native `.asset` 保存后由独立第二 Unity 进程重载的 raw SHA、格式、sRGB 和 mip 数不变。原来缺 PNG 的眼影已恢复 native BC7；38 张 PNG 仅作检查副本。材质实例化/别名/禁用状态仍按场景导入审计，不能用纹理库存代替。Face 的 Highlight keyword `partial` 是运行时适配边界，不表示近似唇部红通道公式尚未补完。

以下为历史隔离研究与原程序回归记录，不代表正式场景当前采用的全部算法。角色相机曾接入独立的原352/Bloom离屏路径：显式FP16输入、17级原R11中间结果、两份完整LUT候选合成，在刚生成的同一HDR上重新执行原DXBC后逐字节相等。该路径没有替换原默认场景，也不代表游戏同帧验收，见 [NativeBloomDisplay](Documentation~/NativeBloomDisplay.md)。原DoF的107–117十一个独立核之后，六组连续GPU链也已完成66次dispatch、90张原格式输出逐raw相同；120条上游SRV直接绑定实际GPU输出，114原位保留112同UAV的RGB，117复用108同一个scene输入。可选URP17 Renderer Feature的默认 `NormalizedRgba32` 与显式 `NativeDepthMotion` 两路已分别用六组受控输入完成66dispatch/90输出及下游117逐raw对照。Native直接保留共享D32S8的Depth aspect和原格式R10，通过55项合同拒绝及25项登记前拒绝；未改的三参数默认入口及旧checker回归保留18项Feature拒绝，见 [NativeDepthOfFieldFeature](Documentation~/NativeDepthOfFieldFeature.md)。受控原生格式通过不等于真实scene/history通过：角色/舞台深度、原编码运动、独立水深、跨帧历史、动态CB与场景景深仍待接入。原算法证据见 [CapturedDepthOfField](Documentation~/CapturedDepthOfField.md)。

原墙面的网格/BC7/rawCB也已在独立保存scene中与真实角色和该后期链合成；旧scene记录见 [NativeWallBloomStudy](Documentation~/NativeWallBloomStudy.md)。之后确认原墙/地板VP已含负Y，去掉额外wrapper反射后，两者camera/direct都逐bit相同；地板九MRT另对原native固定容差通过，墙面尚无独立原DXBC raster oracle。新的正确basis墙/地板/角色组合已保存重载、实际自然Play，并在新HDR上重执行17原Bloom+两个原352逐raw相同；独立物理marker还校准了完整显示行序，见 [NativeWallFloorBasisStudy](Documentation~/NativeWallFloorBasisStudy.md)。外球、脚AO及完整景深/投射阴影继续独立推进。

原脚AO的68/69 VisibilitySH raster生产者已完成受控row与真实固定姿态角色/地板的逐raw核验，见 [NativeVisibilitySHRaster](Documentation~/NativeVisibilitySHRaster.md) 与 [NativeVisibilitySHFeature](Documentation~/NativeVisibilitySHFeature.md)。原105 receiver已经提升生产程序集，并在新的实际Unity全身同输入R11G11B10/D32/S8回归中再次以98,304,000 bytes逐字节相同通过原DXBC；411,900个Ref5地板像素受live SH变暗，角色bit32区不变，见 [NativeGroundReceiver](Documentation~/NativeGroundReceiver.md)。已知不精确的floor87 V4颜色仅作任意共同输入，CSM/ASM/cloud为中性控制，role atlas来自前次固定姿态submission。统一动态capsule、同submission舞台HDR与最终动画观感仍需分别验收。

隔离 Research 随后已实际跑通两份真实 Animator packet 的 PreGB→角色/16-caster punctual atlas→动态 VisibilitySH→Forward/地面/105 功能链，并独立核验存储输出与相机/骨骼身份。两份 current 非相邻。Forward 最后六字差异已根据自有 Unity 实际 `Greater` 比较函数校正原生参考，八次累计 HDR 与最终四产品逐字一致，见 [NativeForwardRasterParity](Documentation~/NativeForwardRasterParity.md)。Floor87 的原生参考漏绑 Base s2；补全后 R32/R11、motion、D32/S8 及新 Unity 回归逐字一致，见 [NativeFloor87PhysicalParity](Documentation~/NativeFloor87PhysicalParity.md)。新的配置相机预览已实际完成自然 current2/3/4、统一相机 Global、reset1/0/0 的 DoF；两套明确 LUT 的完整 Bloom/352 连续输出也通过独立 raw/身份审计。动态 outline50–52 已接回新 warm-control 链；该链自身三帧的原 Bloom/352 同输入回归合计 49,152,000 个最终输出字零差。

可复现的独立 Editor 预览源码、外置 Dataset 合同、隔离安装和隐藏运行入口现位于 `Tests~/ZMD_URP/NativePreview`。这条原生 raw-CB 预览不经过普通 `Character` 材质 UI，也不是 Player renderer。它使用明确的 NativeSizeNoUpscale 桥，未实现原 DLSS，未选择环境 winner。实际完整画面仍存在角色偏暗及舞台线条缺失，新工程首次零几何覆盖也尚未可靠修复；不能用 warm 数值通过替代普通 UPM 材质或整景验收。全部失败证据保留。当前阻断、证据和渲染验收后的 MC1 追加项见 [NativeAnimatedChainStatus](Documentation~/NativeAnimatedChainStatus.md)。

原墙体 86 的 99 个精度声明也已提升生产源码，并用真实 Packages include 在隐藏 Unity 中重新完成同输入原程序对照；初始种子和最终 HDR/D32/S8 共 32,768,000 字全部零差。夹具与审计器已保留为可提交源码，见 [NativeWallPhysicalParity](Documentation~/NativeWallPhysicalParity.md)。这不把旧场景或旧三帧配置自动升级为整景验收。

菜单舞台导出位于测试目录的 `StageExport`，同样不进入 UPM。若在另一台机器重新建立隔离工程，先用 `Tests~/ZMD_URP/Tools/export_xiyang_stage_blend.py` 从用户提供的 Blender 工程生成它，或用 `-StageExport` 指向已有导出目录；脚本会在缺失时明确报错，不会静默退回 Unity 默认地面。

三个预览动作取自提供的 FBX：overview loop、relax special、team idle。制备工具根据真实 FBX take 范围修复原 meta 的片段尾帧，匹配骨路径并验证实际蒙皮顶点运动。预览支持动画切换、暂停、进度拖动、速度、轨道相机及灯光旋转。

原女管 Overview 相机的 settled dolly 终点、rest LookAt、20°/宽高比适配/26°上限和裁剪范围已从原配置与 native 路由恢复。隔离预览增加 `Source Overview rest / gyro override 0 [0]`，保留原有全身/近景作为检查镜头。此模式明确固定未运行的相机动画和 gyro，不是完整 Cinemachine 或原游戏同帧相机。证据见 [SourceOverviewCameraAudit](Documentation~/SourceOverviewCameraAudit.md)。

## 独立渲染效果

正式链直接依赖其使用的 Feature，优先复用 URP / HoURP 的 RenderGraph、深度与资源接口。AO、Gaussian 景深和地板专用投影明确作为 URP 适配分别验收；安装通用效果不等于恢复原生算法。当前普通角色 renderer 与普通灯光 cast 仍关闭，地板专用 pass 显式绘制当前角色的原 ShadowCaster，不把面罩自阴影重新带回脸部。原生 opaque raw-G resolve 和 `EndfieldNativeRoleShadowRendererFeature` 的受控检查仍保留为研究证据，见 [NativeRoleShadowResolve](Documentation~/NativeRoleShadowResolve.md) 与 [NativeRoleShadowFeature](Documentation~/NativeRoleShadowFeature.md)，不替代原 live atlas、面罩选择性接收及整景验收。

MC1 安装、原数据导入及激活检查均隔离在 `Tests~`。`MC1Activation-20261115-v1/mc1-activation-checks.json` 已记录4组原数据通过 VerifyData，并在约2.20016秒自然 Animator 播放中观察到真实 solver、物理粒子变化与骨骼回写；原资产和 hash 未改。Coat 原 `useTransformList[38]=null` 被本机 MC1 以 `UseTransformNull (600)` 拒绝，保持禁用；因此 `availableGroupsSimulationPassed=true`，完整五组 `passed=false`。不重建 hash、补骨或修剪原数组绕过验证，也不将本机 MC1 宣称为原 HG 运行时等价实现。

基础包为外部自阴影、屏幕 Rim、发影和线性间接光预留显式关闭的采样接口及 `EndfieldExternalInputs` 生产者 API。它不把其他 Shader 的 Ho 数据纹理直接当成兼容输入。

[FeatureIntegration.md](Documentation~/FeatureIntegration.md) 汇总 HoURP 与 Ho 扩展包已有功能、真实源码入口、OB/GB/SB/AC/capture 契约及需要新增/适配的内容。

## 证据与边界

固定捕获姿态的角色 PreGBuffer draws42–49 已单独通过原VS native StreamOutput和Unity实际Mesh/CB/palette的全部输出逐位比较，见 [NativeSceneInputContract](Documentation~/NativeSceneInputContract.md)。该输入合同纠正了原IA来源并恢复VS的`precise`输出限定；它不代替真实三角形PS、动态Animator palette或最终场景验收。下列历史材质/片元检查也不会自动继承为完整生产链通过。

[Research.md](Documentation~/Research.md) 固定公开参考提交、许可证与贴图语义证据。用户提供的 `.mat` 属于前人复刻配置，存在其他角色残留引用，不能视为原始 HGRP 参数。

已恢复当前女管理员实际材质变体的原始像素程序，并从用户提供的两份真实 EFMI 帧确认了10个材质的 VS+PS pair、20个 draw 的完整输入几何及常量窗口。捕获未包含纹理像素和完整可重放帧，仍没有同帧逐像素匹配基准，不能称为彻底等价。实时角色预览继续区分source-static CP/IBL候选与URP适配；两帧的live CharacterParams已逐draw对照，Overview与Document的CP4源值指纹分别记录，不互相覆盖。IBL纹理像素、原阴影/深度生产者、预深度排序、表情、Lightmap/APV、MotionVectors、Ho语义pass和完整游戏后处理仍须按 [MaterialParityLedger.md](Documentation~/MaterialParityLedger.md) 逐项验证。IK、LookAt与布料动力学也没有被虚构成已经恢复的原运行时效果。该轮实测范围见 [LiveFrameInputAudit](Documentation~/LiveFrameInputAudit.md)。

最新受控 GPU 回归在 Unity 6000.3.15f1 / D3D11 / RTX 4060 / Linear、零自定义 Feature 下通过：603项断言 / 154次生产材质采样，另有3次独立 GPU 屏幕 Load oracle draw。断言包含状态、finite及功能/数值/编译检查，并非603项独立材质公式。固定报告为 `Tests~/ZMD_viewer/UnityProject/TestResults/MaterialChecks/material-checks-whole-ps-snapshot-pass.json`，SHA256 `48FCBC2875D5D43830F7ACDDD48DFD71DE64D198679D1874C229F0FC75D1C95B`。真实片元回归包含局部灯 Fog/Default 顺序与门控、CP8/9 AutoRim 和 Face CP14 调用、缺原始资源时禁用贡献、Body/Cloth/Face 正反面法线，以及 padded allocation 上的整数像素 Load。独立算术、真实透视 raster、发布、动画曲线和资产持久化各有单独报告，不得互相替代。CPU MPB rawbits通过但GPU类型曾失败、屏幕坐标首轮假设失败的历史均保留。该次材质回归时原后处理的 authored N32/FP16 LUT 目标和源参数已恢复，尚未接入正式显示；当前 LUT 显示 Feature 的接入见本文开头，完整原 Bloom 仍未合入正式场景；实际环境 winner、原阴影/屏幕生产者、live state 与同帧游戏视觉仍未闭合。详见 [NativeNormalAudit.md](Documentation~/NativeNormalAudit.md)、[SourceShadowProducerAudit.md](Documentation~/SourceShadowProducerAudit.md) 与 [IlluminationIntegration.md](Documentation~/IlluminationIntegration.md)。

同一生产代码快照还通过232组完整原始像素程序消费对照：83组使用当前生产顶点入口，149组仅由测试顶点适配器注入原始插值输入，再调用未改写的生产片元入口。对照涵盖所选 Body / Face / Hair / HairT / Iris / Brow / Cloth01 / Cloth04 程序，最大绝对RGBA误差分别为 `2.384185791015625e-7` 与 `4.76837158203125e-7`。这轮实际修正了 raw tangent、Eye frame、Cloth主漫反射与自发光的alpha premultiply、Emission Repeat采样等问题；原始期望值和容差保持不变。详见 [WholePsSnapshotAudit.md](Documentation~/WholePsSnapshotAudit.md) 及各族审计。它不验证全部原始材质/变体、原模型顶点生产者、非零Cloth IBL或同帧整景。

更新后的实景检查存于独立目录 `TestResults/EndfieldWholePs-20261114T0945Z`；三段动作及 Forward / Forward+ / Deferred 均完成图形检查。Windows Player在 `2026-11-14T09:49:04Z` 构建成功，零错误/警告，随后D3D11运行自检通过，实际蒙皮顶点最大运动约 `.15934m`。这些是运行与资产链验证；实景面罩阴影条纹仍可见，不能据此验收还原效果。

`Hidden/HoShader/Endfield/NativePost` 提供独立的原304无Bloom后处理消费接口：接收linear画面、完整原builder输出的log LUT和原始Vector参数，保留暗角、split-screen、log索引、双slice采样、单次sRGB编码与原dither。8组原始整图对照的24,687,104个RGBA分量逐位相同，详见 [NativePostConsumerAudit.md](Documentation~/NativePostConsumerAudit.md)。该研究pass输出已经编码，需non-sRGB目标并禁止二次编码；独立EditorWindow仍保留为消费者测试，不生成LUT/Bloom或选择环境winner。正式Game View使用开头所述Display Feature，其shader会先还原display-linear后交URP最终编码，两条输出合同不可混用。两份现有捕获的实际exposure1、352路由和17步Bloom绑定已离线确认，见 [LivePostBindings.md](Documentation~/LivePostBindings.md)；完整原后处理仍未验收。
