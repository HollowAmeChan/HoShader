# 渲染阶段与专用 Feature 审核

实现位于 `Runtime/Universal`，在同一 `HoShader/Endfield/URP/Character` 材质链上工作。普通 Scene View、材质 Inspector 小窗与 Game camera 不共享这套 actor 合同。当前支持域是已测试的 D3D11 reversed-Z、非 XR、非 MSAA、完整 viewport base Game camera。

## 正式流水线职责

| 技术 ID / producer | 输出与消费者 | 明确适配或限制 |
| --- | --- | --- |
| PIPE-001 `CharacterReceiver` | 当前 Unity-skinned actor owner、geometric oct-normal/metadata、raw depth、DS；供 Overlay 与 role resolve | 单显示actor身份uint256，非捕获五actor registry；私有资源不替代URP GBuffer |
| PIPE-010 `CharacterOverlay` | eye-white/iris/card 的原乘法、gray alpha、Stencil与PreDepth | 原 full-frame 调度尚未独立复原；当前私有DS及前景depth拒绝是显式集成 |
| PIPE-020 `CharacterShadow` role | 当前caster→4096×2048 D16 role atlas→opaque Gather16/raw G、独立HairT RG、Fur原九比较tent直读 | 各消费者的过滤与强度合同分开；原捕获静态矩阵映射，非通用动态投影更新 |
| PIPE-021 `CharacterShadow` punctual | 当前caster→6144×4096 D16 atlas，捕获的1024²tile→5×5 tent/9 compare→逐角色稳定slice | 原bias/fade/strength；不恢复全部原灯/CSM/ASM/cloud producer |
| PIPE-022 `StageShadow` | 当前角色剪影→独立depth atlas→真实MenuFloor PCF | 单独 live directional floor adapter，不是原角色atlas或Receiver105等价 |
| PIPE-030 `GroundContactOcclusion` | 10个活动骨胶囊→原69 Log-SH→105 AB非线性与CapsuleAoColor→地板 | 每胶囊fullscreen替原sphere hull/stencil；仅真实平面floor receiver |
| PIPE-040 `TransparentDepth` | 正常透明颜色后补cloth02深度→DoF current raw depth | 三个post-depth pass适配，非原完整透明深度链；不改颜色/opacity |
| PIPE-041 `CameraNativeDepthOfField` | current HDR/depth→107–117共11 compute→相机color | 每帧temporal reset；64对齐与subject far-focus显式可关；无真实history/motion |
| PIPE-042 `Effect`（partial） | 原 VFXBaseV2 五个精确变体色彩在 DoF 后、Display 前合成 | 专用 tag、相机显式 opt-in；67 材质已移植，原 responsive/MV MRT、完整时序与整景等价未验证 |
| PIPE-050 `Display` | HDR→原304消费者/本地LUT→display-linear | 完整原Bloom/352仍研究链，URP末端只编码一次 |
| PIPE-090 retirement | 改尺寸/profile/LUT后旧per-camera资源安全退休 | 等SRP end-context的GPU完成标记；失败保留资源并报告 |

上述是职责关系，不是完整 RenderPassEvent 排序清单。每次改调度必须读实际生产代码和 RenderGraph accesses，不能按本表先后顺序直接安排。

## 材质特效时间输入

服装/Fur VFX 的原 `_VFXParams0.w` 通过 `EndfieldExternalInputs.BindNativeVfxTime` 独立传递：MaterialPropertyBlock overload写角色输入，CommandBuffer overload写相机输入，优先级为角色→相机→Unity预览时间。相机 `Clear` 清除相机覆盖；角色/材质索引MPB拥有者须显式Clear对应字段。此接口不依赖原生光照profile，也不自动构造特效Timeline或源全局时间。XY/ZW速度在Main/Blend各自ST前消费该时间。唯一原工程的四组实际C# API/GPU优先级控制通过，包含负时间。

表面采样也可独立于光照发布：`BindNativeSurfaceMipBias(MaterialPropertyBlock,float)` 写 `_EndfieldActorSurfaceSampling`，优先级为独立角色→光照profile→相机→URP。相机Clear不清角色，光照发布器不拥有独立角色字段；fixed LOD和Hair LineMap的无偏移Sample不受影响。`EndfieldSurfaceInputsPublisher` 将有证据且有限的bias与固定绝对VFX时间分别发布到renderer和已存在的material-index MPB；移除目标、禁用或销毁时只清自己的字段，保留外来属性。它不推导动画时序，也不提供光照。唯一原工程D3D11的14次GPU绘制、9项API及93项MPB所有权/生命周期检查通过，覆盖有效和无效光照profile交错发布；报告为 `SurfaceInputs/actor-surface-inputs-gpu.json`。此哨兵测试不证明原BC7内容或最终帧。

## Receiver 与 Overlay

receiver 用当前活动 opaque 几何、相同蒙皮/alpha，iris stencil20，其余参与角色stencil4；Hair metadata.W=1。Overlay采用当前actor的owner/depth/normal及私有重建DS，避免card PreDepth污染其它feature共享产品。

赛希原 Overlay shader 的 SubShader 与两个 pass 均为 `Queue=Transparent-100`（有效 2900）；两张眼影材质保存 raw queue `-1`，当前统一 Character shader 将其解析为 2000，hairshadow 则双方均显式 2910。当前三张影卡的相对顺序一致，Feature 无 queue 范围过滤、按 actor 遍历后显式排序绘制；保留作者 raw 值不等于恢复原 full-frame queue 调度。证据：`D:\ZMD_unpack\work\seraph_20261116\overlay-source-queue-20261116.json`，原 shader metadata SHA256 `D6DDDB3B1B5BD70D3266364945D6EA128CE9F010F9D402103018686797AAF6B2`。

| 原材质 | Gray-as-alpha | Stencil ref / readmask | PreDepth |
| --- | ---: | --- | --- |
| M_eyewhiteshadow_common_01 | 1 | 4 /20 Equal | 关 |
| M_eyeshadow_common_03 | 1 | 20 /20 Equal | 关 |
| M_hairshadow_common_03 | 0 | 4 /20 Equal | 开 |

color blend为RGB Zero/SrcColor、alpha One/One，不能改成普通alpha-over。原眼影mesh一submesh但两material slot，第二槽使用最后submesh复用已恢复。card仍用原cloth_05 geometry，无补造mesh。隐藏面罩应同时隐藏其card，保留两个眼Overlay。

fog保留原71–87行的atmosphere/双层exponential/volumetric alpha；当前捕获菜单关闭贡献来自原constants，不能强写CP12跳过冒充复原。开启volumetric必须有实际3D scattering并声明图读取，否则拒绝。逐灯抑制保留type4资格，但32灯排序枚举仍是适配。

v8前景opaque quad负控中Overlay开关像素相同；quad不保存入场景。仅验证当前前景遮挡合同，不等于原full-frame所有透明遮挡。原38 raw DXBC、24 fixed-state和9 negative-state oracle仍冻结；该生产core尚未由新现场A/B追认为全oracle逐项通过。

详见 [NativeOverlayIntegration](../Archive/2026-11/NativeOverlayIntegration.md)。

## Role、HairT 与逐灯阴影

捕获061736绝对anchor为(-300,300,-300)，不能把local frame当source world frame。setup映射为 `sourceToPreview * Translate(300,-300,300)`。原矩阵、tile、bias和light方向保留；当前9个role caster、每灯8个punctual caster（合计16），cloth02从punctual casting明确排除，visor exclusion仅诊断默认关。

role使用原Gather16/nonlinear filtering；opaque R在当前forced-scene合同保持1、G为raw role。HairT另1 draw生成其strengthened role G；不得把raw opaque G直接绑定HairT。原caster CullOff只用于专用caster，不改变Forward culling。

逐灯保留source records944/945，normal-bias乘数5、tile/fade/strength与9个hardware compare的5×5 tent权重。v8两像素probe [0,1]实测当前D3D11空D16物理Load0、reference.5的compare1，不能凭sampler名字猜比较方向。

关闭punctual cast意味着空occluder set；仍发布有效white visibility给32稳定slice和真实深度。旧PunctualVisibility feature如保留应为Disabled occlusion，防止覆写。不能关闭两盏Rim灯来掩饰遮挡错误。

大幅运动的follower灯、任意actor移动需原投影更新规则。当前caster是活动蒙皮，但投影仍捕获静态矩阵，不把这一事实隐藏为generic spot重建。原native GPU vertex deformation、CSM/ASM/cloud、全部过滤/actor registry与XR/MSAA仍开放。

详见 [NativeCharacterShadowIntegration](../Archive/2026-11/NativeCharacterShadowIntegration.md)、[NativeRoleShadowResolve](../Archive/2026-11/NativeRoleShadowResolve.md)、[NativeRoleShadowFeature](../Archive/2026-11/NativeRoleShadowFeature.md)。

### 秋栗材质顺序与透明薄壳阴影

以下为秋栗 build `20261016_66da2b09`、抓帧 `031607` 的独立合同，不套用上文女管理员的投射排除项。当前 D3D11 场景已验证原材质/源 mip 子链、九槽角色/Rim八槽×2投射计数、一张 HairT RG 接收、Fur Forward 直接接收、三张 Overlay 和一张 PreDepth。当前场景与下文逐式核对相互补充，都不代替原帧像素验收。

- `EndfieldAkekuriPassState` 应用源材质 `disabledPasses`，同时处理普通 Pass 名与 LightMode；不触碰专用 Receiver/Atlas。Cloth02 原 Forward PS `3de34f817ea737cb` 没有 discard，而 ShadowCaster `044b75548e7c9fd7` 有裁剪，故 `_ForwardAlphaClip=0` 与源 `_AlphaClip=1` 分开保留。投影阈值为 `.52`，不是默认 `.5`。
- `EndfieldAkekuriCapturedOverlay` 使用现有普通 Overlay/Receiver Feature。draw94 白眼、95 虹膜在同一 Renderer 内按槽0/1稳定排序，有效队列2900；发影 PreDepth96/乘法97 为2910，全在普通 HairT99（2985）之前。两张眼片使用真实遮罩、gray-as-alpha、Stencil4/20，只有发影开 PreDepth。
- source log draw93 绑定 DSV `c5057d7e` 后直至100没有深度清理或重绑。秋栗显式打开 early 共享深度合同：先将当前主深度 seed 到 private D32S8，重建 receiver stencil 并执行 PreDepth/乘法，再仅将 depth 回写主附件。Stencil 不回写，其它角色默认路径不变。验证中双方都 seed 相同内容，诊断开关仅控制 copyback，避免把 seed 导致的颜色变化误认为 HairT 遮挡已修复。
- 秋栗发影原 `_BaseMap` 为 null、默认白图，并非缺失资源；其 `BaseColor=(.8399999,.756,.77839994,1)` 与非灰度乘法共同着色。Fog 合同保留原 globals 和源矩阵；第6号 Fog 灯由 `Akekuri Overlay Fog Publisher` 仅向两张 helper Renderer 发布，角色根的七灯 publisher 明确排除这些 helper，避免竞争覆盖同一 MPB。原 HairT 描边 draw100 的颜色、灯光与模板仍独立验收。

`EndfieldAkekuriCapturedShadows` 校验并设置 Role9 槽：iris、brow、body、cloth01、face、furBase、cloth02、furShell、hair；两组 Rim 各8槽，仅删除 furShell。`punctualExcludedCasterMaterials` 是材质槽级排除，不能改成整个 Fur Renderer 排除而丢失底面。Cloth02 投影为 `.52` cutout，Fur 壳投影为现有 `sqrt(BaseMap.a×BaseColor.a)` 随机覆盖；源投影 VS 不膨胀薄壳。Rim 灯索引2/5分别使用记录944/945和稳定 slice0/1。

透明 Fur 的原 PS 不消费 opaque `_ScreenSpaceShadowMask`。此前借用 HairT 的 Gather16→RG8 角色接收不符合本变体，现由 `EndfieldCharacterFurRoleShadow.hlsl` 在 Forward 直接对原生 D16 图集执行九次硬件比较，重建原 5×5 tent，保留连续 float；Fur 不再进入 HairT RG8 接收集合。这里的“九比较”是过滤 tap 数，与上面的九个角色投射材质槽无关。opaque Gather16 与真正 HairT 的既有 RG 路径保持独立，不能据此宣称 HairT 原过滤也已验收。

Fur 角色核对应原 PS `587dae3af5b76673` 的 t5/s2、反汇编698–724：未膨胀 carrier 世界坐标配合归一化且经过 VFACE 的几何法线，`grazing=1−clamp(dot(N,ray),0,.9)`，先沿 `−ray×grazing×bias.x`、再沿 `N×grazing×bias.y` 偏移。矩阵保留源 Y-mul→X-mad→Z-mad→translation-add 顺序，只取 xyz，不除 w；z 下限 .01，域外返回1。tile.zw 是尺寸。保留捕获 ray，不对 Fur 再归一化；本帧 bias 为 `(.0025589168071746826,.005117833614349365)`，role0 tile 为 `(0,0,.25,.5)`。九次采样的原累加次序、权重与偏移单独恢复，没有 Spot 的 normal-bias×5、距离或边缘 fade。角色 strength 仅应用一次，CP1.z 仍只控制 scene R，不重复作用于角色 G；次级 AutoRim 直接使用同一连续 G。

Forward 的两个 Spot 阴影仍用 carrier 世界坐标和几何法线，调用共享 `EndfieldCharacterSpotShadowFilter.hlsl` 的九比较 5×5 tent PCF，不采样同像素背后的 opaque visibility。Spot 与 Fur role 只共享硬件比较思想，不混用 bias/fade。深度图集、各自矩阵、ray/光位置、bias 和 tile 在同一相机 RenderGraph 发布；普通透明消费全局纹理依赖，相机前后清理 Fur valid/诊断位，不能复用上一相机资源。

`fur_role_tent_oracle.py` 从 SHA256 锁定的原 DXBC 以十六进制 float immediate 执行 bias/矩阵/tent 指令，角色动态索引仅专门化到已核实的 role0；比较指令被截获，由逐 tap basis response 提取权重，不在 CPU 仿造硬件 PCF。21 组输入包括 subtexel、边界、非单位 tile、斜坡 bias、面因子、不除 w 与三个捕获 role0 世界位置。`EndfieldFurRoleShadowChecks` 在唯一原工程 D3D11 将 SV_Depth 图案写入与生产相同的 D16/RawDepth/Point 图集，先核对物理0/1的比较方向和非恒定深度图，再让原 tap 参考与生产函数读取同一纹理；21组 raw/strengthened 最大误差0，若经过 RG8 则最大误差 `.00194545416`。valid=0白值负例通过。这证明所选输入上的算法与真实比较采样一致，不是原 caster 深度字节、完整 PS 或原帧画面等价。

`akekuri-fur-role9-sm5-scene-gpu.log` 的当前原工程检查通过：耳/尾角色开关改变11,001/251,249像素，Rim改变214/3,562像素；Fur专用黑/白接收控制改变15,465/56,706像素，证明新分支参与实际Forward。九比较与旧Gather16连续float对照在耳部29像素存在大于1e-6的差异、最大HDR差 `.008911133`；尾部此机位无差异，不能把零差推广到其它姿态。两处恢复后重复差都为0，所有相机请求后Fur valid和诊断位清零。源薄壳分支及Gather诊断仅为 `_CHARACTER_FUR` 提升至target4.5，其它材质保留原目标；每次实际渲染均检查Shader编译错误，避免输出调色后的紫色错误材质漏过颜色阈值。结果另存 `ears/tail-role9-filter-contract.json`。

复现：运行 `ZMD_viewer/Tests~/fur_role_tent_oracle.py --capture <031607原目录>`；将生成清单设为 `ENDFIELD_FUR_ROLE_FIXTURES`。同步两份 `EndfieldFurRoleShadowChecks` helper 后，在唯一工程D3D11执行 `HoShader.ZMD.Viewer.Tests.Editor.EndfieldFurRoleShadowChecks.RunSceneBatch`，串行检查硬件核与已保存场景；`RunBatch`只检查硬件核。

源窗口为 `deduped/f599c23e.buf`：Globals byte66048/3328、LightData21760/33024、ShadowData151040/6400、实例矩阵131328/64；Rim 96字节记录在 `deduped/73106706.buf` 的268736/268832。安装器逐窗校验 SHA256。`akekuri-depth-transport-controls-gpu.log` 的原工程检查通过：耳/尾 Role 开关改变11,061/251,248像素，Rim 改变214/3,557像素，全部恢复后两处重复差均为0；源32²子链/128²改变29,313像素；Cloth02 Forward gate改变1,391像素；三张 Overlay 改变1,455像素。

`overlay-depth-contract.json` 从普通透明之前的真实主深度读回：PreDepth copyback改变391像素，关闭PreDepth时深度/颜色差均为0。但此姿态下透明HairT及最终颜色差为0，报告明确 `hairTDependencyObserved=false`、`capturedHairTParityVerified=false`。这证明深度传输及负例，不证明原HairT遮挡画面已一致；原描边、其它动作/机位与原动态投影/整帧对照仍未验收。

## 地板AO与DoF

AO每帧由真实骨骼重建10胶囊，保留authored radius/height/intensity与diag(-1,1,-1)导出basis，使用原Log-SH LUT/69 integrator/105 AB/CapsuleAoColor。只对原MenuFloor做ZTestEqual乘法，正常输入是当前floor plane的oct xz/y，不冒充全场景normal。原directional term排除，以免与独立地板cast重复；URP SSAO关闭。

DoF在透明cloth02补深度后、普通URP post前执行原107–117。dry menu的water depth显式复用current depth。160byte profile保留；reset和屏幕尺寸是当前运行时值。focus adapter只改far start/end，默认padding.25m、transition11m，可关闭。size adapter向上取64倍数后重采样回相机尺寸，不声称原分辨率像素等价。

temporal每帧reset，motion中性/history零值是合法reset分支输入，不是恢复了原motion/历史。旧Gaussian停用，不能叠两次DoF。AO ceil-half viewport支持odd Game-view尺寸，但没有放宽原DoF图尺寸约束，而由显式size adapter处理。

早期非零 R10 motion 输入传输研究已保存源码、helper 和[复现准备入口](../../../Tests~/ZMD_URP/Tools/DoFDiagnostics/README.md)。六个 profile 均已完整执行，但 LinearClamp 的三个 profile 存在 motion 采样及 108 u1 差异，整体仍为 `passed=false`。深度填充探针的 `completed=true` 也只表示诊断矩阵完成；这些研究不提升当前正式 reset 链的 motion/history 或整景验收等级。

逐轮 Unity `TestResults` 已于 2026-11-19 清理；上面的结果是历史记录，不代表本地报告仍可读取。
源码和 helper 的复现入口保留，后续运行须从当前唯一工程创建新的结果目录。

详见 [CameraCapabilitiesIntegration](../Archive/2026-11/CameraCapabilitiesIntegration.md)、[CapturedDepthOfField](../Archive/2026-11/CapturedDepthOfField.md)、[NativeDepthOfFieldFeature](../Archive/2026-11/NativeDepthOfFieldFeature.md)、[NativeVisibilitySHFeature](../Archive/2026-11/NativeVisibilitySHFeature.md)。

## DoF 后特效色彩（PIPE-042，partial）

`EndfieldEffectRendererFeature` 只消费 `EndfieldEffectAfterDOF` tag，在原相机 DoF
的事件 550 后以 551 绘制，随后进入事件 600 的 Display。普通 URP transparency
不会重复消费此 pass。相机需显式 `EndfieldEffectStage`、有效 evidence 和
`visualEnabled`；当前限定 D3D11、非 XR / MSAA 的 base Game camera 与当前有效
color / depth attachments。

材质来自 VFXBaseV2 `ForwardOnly` 的原 VS / PS 成对 hash 与 parameter entry，
五组精确变体的 67 个源材质色彩已移植，原 responsive / MV MRT 没有自动随色彩 pass 恢复。
四根 overview 特效及源曲线仍为 partial；原 spawn-frame 挂接、完整激活历史、
native post script 和 Shader 时钟相位未验证，不能只因 pass callback 执行而验收。
`Effects3` 实跑无 Shader error，98 个 Renderer 的同姿态 RGBAFloat 开关 A/B 在
1 / 3 秒改变 119,682 / 135,017 像素；可绘制粒子 125 / 126。禁用全部
MeshRenderer 后，粒子独立贡献仍改变 14,993 / 49,223 像素，最大 HDR 差
0.876205 / 0.998564，当前位置 / HDR 均有限。该结果修正了首轮 stopped 粒子
零发射的问题；67 材质均被接受不等于每个材质均对这些时刻贡献颜色。
`Effects4` 的九个离散时刻均 finite / 当前相机通过，新增 6 材质中 5 个有独立
非零贡献。`Effects5b` 补采 3.63333344–3.93333340 秒窗口并通过六个时刻的
finite / 当前相机检查；native2182 在 3.66666675 / 3.8 秒单材质关断对照中实际
改变像素，3.93333340 秒回零，与源 `_TintColorAlpha` 曲线相符。
原序列、spawn 挂接、时钟相位与独立 Player 特效仍未由此验收。
资源、曲线、迁移与批处理边界统一维护在[动作工作流](../../../ZMD_viewer/Documentation~/AnimationWorkflow.md#原始特效色彩与局部预览)。

## 生命周期、相机隔离与验收

每相机开始/结束清有效位与相机常量；screen资源不可跨camera/eye/slice或上帧复用。AO/DoF resize、profile或LUT变化后，旧whole-state等SRP end-context GPU marker完成再释放；one-pixel异步depth readback只作完成标志，不参与效果。请求失败保留并报告，不用固定几帧延迟碰运气。

每个feature均看实际callback的CameraInstanceId/Frame/draw或dispatch数，再用固定pose开关A/B确认可见贡献。保存重开和Player必须独立检查。原Feature受控资源raw等价、正式当前帧A/B、整景同游戏视觉是三类证据，互不替代。


## 艾尔黛拉 capture2 原始光照与投射输入

`EndfieldArdeliaCapturedLighting` 使用025956 draw110自己的Globals/CP0–16、LightData、ShadowData、完整instance矩阵和8个实际bin内灯记录；不复用秋栗7灯。12个普通Surface SMR／14材质接入，独立源FX与两个Overlay renderer排除。9个源rootBone参考系按真实PPtr与C=diag(−1,1,−1)骨架共轭关联；Cloth01/05/renderer06的bind-derived rest与默认TRS有小旋转差，不据此校准动画。这三件Cloth关闭参考系，当前唯一相关auto-Rim消费者在CP8.rgb=0时提前退出；Silk/Clearcoat和其它Cloth主光不读该轴。CP11、灯顺序和scene→preview变换是冻结捕获输入，不宣称动态跟随、源cluster culling或所有动作原帧一致。

角色投射审计逐IB匹配全部13个draw，投射VS不展开Fur。Cloth05/Fur02用原stochastic alpha，Hair02使用cutoff=.1、Cloth02/03使用.5，其余为空PS；alpha均为1，采样bias=-1。四个原shader家族的serialized ShadowCaster均为固定Cull Off、LEqual、ZWrite On、零raster bias，不能以材质_Cull代替。角色atlas4096×2048、role0的1024²tile、receiver bias和强度来自原ShadowData；这不证明原深度像素。

Spot944的11次原绘制中，仅10个与艾尔黛拉当前角色索引匹配；另一个4043顶点/21303索引的实例尚未识别。它在三次展示状态里的位置和Role/Spot参与情况变化，Source BaseMap `1b47a43d`未匹配当前65图及resident子链，不认定为静态场景物、缓存或任何猜测角色。当前只安装10个已识别本角色Spot投射，明确不宣称完整原Spot图集。

投射与接收矩阵分开保存：`SetCapturedPunctualContract`仍保留原96字节receiver record；`SetCapturedPunctualCasterProjection`可额外提供原VS四columns的64字节。Role反推与原VS相同；Spot从receiver record反推有1–3ULP误差，故艾尔黛拉直接使用原VS byte258816/64（SHA `a2042d3691ab356e29ca52096f434440519bbaca00f7a8dc24b29f47a3bc46dd`）。RenderGraph只将该独立投射输入交给caster；resolve继续读取原receiver矩阵、bias、tile。旧角色未提供独立矩阵时保持原两步反推。

透明头发接收器为2个：Forward105的HairT01与111的Hair02。后者同时启用AlphaBlend和AlphaTest，但两个原PS均直接消费几何Role/CSM/ASM/Spot，无opaque ScreenSpaceShadowMask绑定；不能按名字把Hair02从该路由移除。

源证据由 `ardelia_captured_lighting_audit.py` 和 `ardelia_shadow_caster_audit.py` 维护；原场景已保存配置并重导18/18材质、65原图；`ardelia-native-saved-scene-gpu.log` 重开通过51次实际绘制，Role13／actor Spot10／1盏shadow lamp／2透明Hair接收器、Role/Spot开关与毛壳黑白控制有效，6次稳定HDR/alpha复测差0。3个时刻42次骨骼参考系观察误差0，不能外推源动画精度。真实RenderGraph caster矩阵四像素读回与原VS×source-to-preview逆矩阵差0，receiver反推差1.5258789e−5；同一打开场景的秋栗旧fallback、Fur/Role/Rim/Overlay/early-depth回归通过。外部实例37、原始深度字节、完整BSDF和最终帧仍开放。

## 原生描边接线与边界

秋栗HairT99→Outline100共享41901索引与blend，93–102间保持同一源MRT/DSV。现有Late链可复用early cards→manual HairT/Outline→late cards→bridge，不需要同时开启互斥的旧Early主深度发布；普通透明层必须排除该renderer以防Forward重复，opaque与prepass层仍保留。原draw98未识别，Floor101未恢复，因此只属于限定有序适配。`EndfieldAkekuriCapturedOutline` 现已实现异常事务快照／恢复：可能创建专用renderer/layer并注册pipeline，失败时恢复旧配置、保留未注册的新资产并明确报告，不把“不调用SaveScene”当成无副作用。空late-cards覆盖早期PreDepth计数的问题已改为每camera归零后分pass累加；实际事务与场景执行结果独立记录。

当前URP17.3非compat路径中，某些deprecated public GPU/no-jitter getter只返回default，不能用于生产者。新 `EndfieldOutlineCameraInputs` 使用当前frame公共P/V并仅放行无TAA、非XR、非动态分辨率的base Game相机；执行期按同一声明的activeColor的公开UVOrigin复现URP flip，再生成P×V，清理前后valid并检查camera/frame。它不使用反射、Camera.projectionMatrix猜测或history global；已在唯一原场景 `outline-kernels-and-infrastructure-v2-gpu.log` 通过两个实际RasterGraph阶段／6draw：当前VP/Projection/Screen/owner、Reset及wrong-camera清理误差均0；一次独立初始化warm后renderer稳定。该次明确观察到pipeline由null创建、renderer cache重建，解释首个未预热探针失败。scene SHA和rendererData前后不变；该工具现已接入秋栗专用native Outline caller；具体场景验收另查当前报告。整套Y canonical转换另有66个原指令算术case误差0，P/VP整行、carrier/previous/jitter的Y共同转换并还原输出，不能用abs atan替代。TAA/STP/temporal-upscale仍保留显式nonjitter接口缺口。


`EndfieldOutlineShadowInputs` 从本相机成功TryBuild现场冻结owner／frame和明确Role／Spot政策，复制source receiver矩阵、raw Role ray及源atlas／bias／tile，不借用稀疏resolve CB。LateHair的native draw显式声明D16 RoleDepth和PunctualDepth读取，Forward仍消费自己已有的HairTMask／punctual屏幕输入；每draw独立bind／finally-reset自己的camera、shadow和fog有效标志，保留后续Fur所需的共享输入。Fog rows／worldToSource／相机向量同样在Record时冻结并重绑，不能依赖早期Overlay残留的globals。缺输入仅使native Outline裁剪，不破坏其他已存在的Forward或Fur生产者。当前consumer限秋栗透明CustomTint／零AutoRim／无volume fog／受限相机合同；艾尔黛拉opaque GBuffer正常图与Brow完整路线仍未接。


Source Eye PreGB的StencilRef不能从`_EyeNative`推断：Iris着色与Draw Over Hair为独立选项。当前24个源Eye材质都为52（32|16|4），原默认Off36只保留32|4；旧private接收器把Brow写4而漏掉16。Eye两种receiver pass现直接用`_PreZStencilRefOption`，两个feature按Eye家族提交，不改非Eye固定4契约。Overlay使用20掩码、native Outline使用16掩码；source bit32的其他用途仍未研究。不要把HairT99的Keep状态改成猜测的Replace16。


唯一原场景 `akekuri-native-outline-saved-scene-v2-gpu.log` 已通过并保存：25draw、3视角真实native贡献，6次恢复HDR／alpha误差0，Overlay3／PreDepth1／IrisOverlay1／HairT+Outline2／bridge2以及Role9／Spot16。实际Core五个故障点包括创建asset之后均成功回滚，保留的asset未注册；随后成功配置使用同一专用renderer。原scene SHA从4a1498c7…变为f568650e…；这是有意部署，不再是此前不改场景的输入工具探针。
