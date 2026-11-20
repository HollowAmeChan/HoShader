# 渲染阶段与专用 Feature 审核

实现位于 `Runtime/Universal`，在同一 `HoShader/Endfield/URP/Character` 材质链上工作。普通 Scene View、材质 Inspector 小窗与 Game camera 不共享这套 actor 合同。当前支持域是已测试的 D3D11 reversed-Z、非 XR、非 MSAA、完整 viewport base Game camera。

## 正式流水线职责

| 技术 ID / producer | 输出与消费者 | 明确适配或限制 |
| --- | --- | --- |
| PIPE-001 `CharacterReceiver` | 当前 Unity-skinned actor owner、geometric oct-normal/metadata、raw depth、DS；供 Overlay 与 role resolve | 单显示actor身份uint256，非捕获五actor registry；私有资源不替代URP GBuffer |
| PIPE-010 `CharacterOverlay` | eye-white/iris/card 的原乘法、gray alpha、Stencil与PreDepth | 原 full-frame 调度尚未独立复原；当前私有DS及前景depth拒绝是显式集成 |
| PIPE-020 `CharacterShadow` role | 当前caster→4096×2048 D16 role atlas→原 Gather16/raw opaque G 与独立HairT RG | 原捕获静态矩阵映射；live Unity皮肤变形；非通用动态投影更新 |
| PIPE-021 `CharacterShadow` punctual | 当前caster→6144×4096 D16 atlas，两1024²tile→5×5 tent/9 compare→稳定slice3/11 | 原bias/fade/strength；不恢复全部原灯/CSM/ASM/cloud producer |
| PIPE-022 `StageShadow` | 当前角色剪影→独立depth atlas→真实MenuFloor PCF | 单独 live directional floor adapter，不是原角色atlas或Receiver105等价 |
| PIPE-030 `GroundContactOcclusion` | 10个活动骨胶囊→原69 Log-SH→105 AB非线性与CapsuleAoColor→地板 | 每胶囊fullscreen替原sphere hull/stencil；仅真实平面floor receiver |
| PIPE-040 `TransparentDepth` | 正常透明颜色后补cloth02深度→DoF current raw depth | 三个post-depth pass适配，非原完整透明深度链；不改颜色/opacity |
| PIPE-041 `CameraNativeDepthOfField` | current HDR/depth→107–117共11 compute→相机color | 每帧temporal reset；64对齐与subject far-focus显式可关；无真实history/motion |
| PIPE-042 `Effect`（partial） | 原 VFXBaseV2 五个精确变体色彩在 DoF 后、Display 前合成 | 专用 tag、相机显式 opt-in；67 材质已移植，原 responsive/MV MRT、完整时序与整景等价未验证 |
| PIPE-050 `Display` | HDR→原304消费者/本地LUT→display-linear | 完整原Bloom/352仍研究链，URP末端只编码一次 |
| PIPE-090 retirement | 改尺寸/profile/LUT后旧per-camera资源安全退休 | 等SRP end-context的GPU完成标记；失败保留资源并报告 |

上述是职责关系，不是完整 RenderPassEvent 排序清单。每次改调度必须读实际生产代码和 RenderGraph accesses，不能按本表先后顺序直接安排。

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
