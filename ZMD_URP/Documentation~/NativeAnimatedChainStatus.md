# 原程序动态整链进度与验收边界

2026-11-15。本页记录隔离工程的实际 GPU 里程碑。它不宣布整景、原游戏同帧或最终材质验收完成；下述新协调器、完整前向适配和连续预览仍在 `Tests~/ZMD_URP/Research`，不是基础 UPM 材质已经自动接入这些渲染阶段的声明。

## 已实际通过的双姿态功能链

`ResearchAnimatedGpuStages-20261115-TwoNatural-v2` 在隐藏 Unity 6000.3.15f1 / D3D11 中实际退出 0，独立审计重新计算了全部原格式输出、CPU 常量和真实姿态身份。

输入来自真实 Animator 的 current/previous `2/1` 和 `6/5`，不是手动调用 `Animator.Update`、重复静止姿态或捕获图像。两份 current **不相邻**，均须重置时域历史。

同一不可变 camera/pose/palette packet 连续生产：

1. 原角色 PreGB 42–49、地面 54，以及地面写入后的 58 深度复制和 68 半尺寸最小深度。
2. 原角色 D16 atlas → GPU Load R16 → RG8 resolve；独立 16 个原 punctual caster 生产另一张 D16/R16 atlas。
3. 当前骨骼世界矩阵生成 capsule，再由当前深度、法线和半尺寸 DS 生产 VisibilitySH。
4. 原前向 78–85、地面 87，以及生产版 105 在同一 R11 HDR 上接收当前 SH 和角色 atlas。

独审重建两份 canonical float32 身份和每帧 226 个完整 CPU CB，核对 504 份实际输出；source58、CPU min2×2 source68、完整深度/stencil 保持、半尺寸 stencil73、两类 D16→R16 编码均零差。HDR、depth、motion、SH、role atlas 和 punctual atlas 分别有 677309、682902、682896、677612、257610、321839 个存储字随真实动作改变。

该链使用明确固定的原世界 light VP、临时排除 visor caster，以及中性 CSM/ASM/cloud 控制。它没有墙体 86、outline 50–52、source53 或后期。旧 cast-off 场景保持不变。

## 已闭合与仍开放的数值门禁

| 项目 | 当前结果 |
| --- | --- |
| Forward 真 Unity 顶点输入/输出 | 8 draw、50,588 vertices、1,512,348 个原 VS 输出字，逐 bit 等于原生 SO；真实 vertex-ID marker 和两种 sentinel 均通过。 |
| Forward HDR | 自有 Unity 实际状态读出比较函数为 `Greater`。把原生参考中误设的 `GreaterEqual` 改正后，8 次累计 HDR 及最终 HDR/motion/depth/stencil 均逐字相同；历史 6 字失败记录保留。详见 [NativeForwardRasterParity](NativeForwardRasterParity.md)。 |
| Floor87 真 Unity 顶点输出 | 4 vertices ×19 个输出字，双 sentinel 全同原生 SO。 |
| Floor87 当前实际资源 | 6 个完整 GPU CB、VB0 和显式传入的两张 GPU BC7 全部 13 mips，逐字等于原输入。插件回调时 PS SRV 已被 Unity 清空；注册纹理不是“观察到的 draw 时 SRV 绑定”。 |
| Floor87 片元 | 原生参考漏绑原始 PS 实际使用的 Base s2。补全 ABI 后，完整原程序对实际 Unity 的 R32 RGBA、R11 HDR、motion、D32、S8 全部逐字相同；新 Unity V17 回归与当前动画帧 afterWall→after87 的 R11/DS 额外控制也通过。详见 [NativeFloor87PhysicalParity](NativeFloor87PhysicalParity.md)。 |
| Wall86 | 99 个局部/静态浮点精度声明修正后，原 VS SO、原生光栅、Unity 光栅和真实生产 include 回归均严格通过。生产 include 的初始种子及最终 HDR/D32/S8 共 32,768,000 字零差；现有历史三帧配置未原地修改，新动态配置须重新运行。详见 [NativeWallPhysicalParity](NativeWallPhysicalParity.md)。 |
| Capsules | 当前真实骨骼驱动链已执行；原静态方向 22 个数值字、原 cull/filter/order 的资格仍未闭合。 |

这些独立顶点门禁只排除各自固定输入下的 IA、骨骼、VS 算术和 flat transport；它们不证明片元插值、纹理采样、所有动态姿态或完整画面。

## 连续全身预览与后期

配置相机版 V2cR4 已在隐藏 Unity 中实际完成三个相邻的自然 Animator current `2/3/4`。独立审计重算 450 个文件、1,198,219,506 bytes，核对精确 JSON、原始与扩展 canonical、真实前后帧关联和每帧 43 个 Global 相机窗口。相机 near≈0.1、far=10000 已由真实配置统一生成，不再沿用旧 PreGB far=50 的深度线性化参数。旧 roundtrip、shader 名称、浮点中间精度及 jitter 验证器失败均保留。

同一真实 packet 的当前 HDR、R10 motion 和共享 D32S8 接入原 DoF 十一个核；每帧实际 `11 dispatch / 27 bindings`，历史 reset 为 `1/0/0`。上一已完成的 108 对象关联由运行时身份守卫检查；独审核对其固定实现及实际报告，不声称 CPU 能重建对象地址。每帧两份 R11 拷贝共 20,480,000 bytes 逐字相同，117 有限，连续 HDR、motion、骨骼及 palette 均真实变化。014649 与 061736 的 DoF profile 仍保持独立。

五边界功能合同通过：墙不改变角色深度或 stencil，但可以合法遮住更远地板。三帧合法地板遮挡变化分别为 40,581、41,141、40,816 点；它们是观测结果，不是硬编码验收条件。旧 `actorFloorDepthPreserved=false` 是先前错误前提的遗留诊断，不应取代新的 `sceneBoundaryIntegrationPassed`。该功能合同不证明墙体原程序数值、缺失 pass 或最终游戏画面等价。

原捕获在 DoF 后存在外部 DLSS 路由。已恢复的 118 blit 和 119 velocity combine，不构成“117 直接输入 Bloom120”的证据。另有明确命名的 `NativeSizeNoUpscale` 预览控制：同尺寸 R11 Load → FP16 RGB，alpha=1，不执行升采样或时域处理。两个真实 HDR 夹具已实际验证全部输入回读和 32,768,000 个 half 存储字零差；它不是原 DLSS 的实现或原后期整链验收。

之后两套明确的 `CharInfo_Env` / `Env_Migrated_CharInfo_Volume` 配置均实际完成三个连续帧：当前 117 → 显式同尺寸 FP16 桥 → 17 级 Bloom → 352 encoded non-sRGB FP32 → 一次解码的 linear GUI 目标。两份独立基础审计各核对 459 个文件；每帧 16,384,000 个 FP16 存储字及所有 alpha 逐位通过。配对帧的 67 个上游 raw 文件逐字节相同，LUT 后输出有实际差异，未选择环境 winner。

在这六份实际 V2cR4 输出上，另已完成原始 DXBC 同输入回归：两套环境各取自然 Animator current `2/3/4`，实际执行 **102 次原 Bloom compute dispatch、6 次原 352 draw**。每案均使用该实际帧导出的同尺寸 FP16 输入及其实际 `PreGBGlobal448`，配合原 `014649` 的 1,488-byte profile；未使用旧 `014558` 常量。原 352 的 encoded non-sRGB FP32 输出与对应 Unity 实际导出逐 `uint32` 比较，每案 16,384,000 字、六案合计 **98,304,000 字，差异 0**；严格容差为 0，各通道最大绝对误差和 ULP 均为 0。

独审另核对原生 17 级的程序、CB、SRV、dispatch、物理 R11 输出及独立格式解码；三对环境的同帧输入、实际 Global3328/current448、profile、程序、常量和 dispatch 相同，实际原生 Bloom 17 级输出也逐字节相同。这些属于原生链自检及两套原生回放之间的比较；**与 Unity 中间 17 图的比较次数为 0**，没有导出并逐图对照 Unity 的 17 张 Bloom 中间图。上述严格零差仅对应最终 encoded raw 目标。

本轮证据固定在这批 R4 输入，**未包含之后接回的最终动态 outline 链**；该链须针对自己的新 raw 再作 fresh 回归。采样器仍为明确控制的 `LinearClamp`，没有恢复原游戏 draw 时的实际 sampler state；两套 LUT 的实际配置分别固定但未选环境 winner。这一数值门禁不构成原 DLSS、完整 GUI 呈现、原游戏同帧或整景验收。

GUI 解码另与 CPU 高精度 sRGB 方程作本地一致性诊断，最大绝对误差 ≤3.7714e-7，再编码为 8bit 后最多相差一级；它不是原 352 的逐位数值对照。17×13 独立 transfer marker 也已实际通过，但未据此宣布完整 GUI 屏幕方向。离线图同时保存原始行序和明确标记的 flip-Y 诊断，原 VP 的负 Y、raw 存储行序和 GUI 呈现是三个不同合同。

这些连续预览仍缺 outline50–52、source53，并保留固定世界光、capsule 数值/cull 等资格边界。轮廓 50/51 的真实深度贡献已证实；独立原程序与 Unity 的受控七输出对照已通过，尚未接回动态整链。不能用三帧通过或图像有限代替整景验收。

## 本机证据

路径均相对 `Tests~/ZMD_URP/`；原资产和大体积 raw 不随 UPM 分发。

| 证据 | SHA256 |
| --- | --- |
| `UnityProject/TestResults/ResearchAnimatedGpuStages-20261115-TwoNatural-v2/actual-two-natural-gpu-stage-report-v2.json` | `213E8AB4444EB516DFCF580D0073593338A908BA63D731243779C45A0C8F2467` |
| `Research/NativeAnimatedGpuStageChainV2_20261115/independent-actual-gpu-chain-audit-v2b.json` | `7EE9A1941D805938C3B7CE865B65FCA6A7E952CC139B2DD016BF5A2773F33736` |
| `Research/UnityForwardPhysicalVaryingGateV1_20261115/independent-actual-physical-varying-audit-v1.json` | `498F6555E7C6D7211C2C3E763158A766779BA6C2333510D8F3E8A049936F85AE` |
| `Research/NativeForwardSamplerGreaterControlV15_20261115/independent-actual-forward-greater-audit-v15.json` | `838925EB4FD3F8E5723EC298AEF4CB9B019443CB54406AA949B0564AB99AE6E3` |
| `Research/UnityFloor87PhysicalVaryingGateV1_20261115/independent-actual-floor87-physical-varying-audit-v1.json` | `E7177CC724EFFCF223EDF2732AA3912E7FF14E87469E1BB761517CCB45BD587F` |
| `Research/D3D11StateProbeV1_20261115/independent-registered-own-floor87-texture-audit-v3.json` | `7AD692A9E19169DF64DDAFB9F112FEC32283BE8A552EF1003DC85B55FF8CC472` |
| `UnityProject/TestResults/NativeSizeNoUpscale-20261115-v1/actual-native-size-no-upscale-transfer-v1.json` | `9A8EF2FE238F9A6877411B7346C1E6298DF86A650AF7429074E211256B6D9EB1` |
| `Research/NativeAnimatedContinuousDoFPreviewV2c_20261115/actual-r4-independent-cpu-audit-v4.json` | `F587F3067D439E82F262D9694AC9168B7CC20FC72CE9DD0063414296D4211E7A` |
| `Research/NativeAnimatedContinuousDoFPreviewV2c_20261115/Mode3ActualAudit-v2/actual-two-mode3-independent-cpu-audit-v2.json` | `40D430E7663E01884D245900143220FBE4078C2BC073111E0670D689BBCD4B20` |
| `Research/NativeMode3OriginalDxbcSameInput_20261115/six-case-cpu-freeze-and-sharing-proof-v1.json` | `4A2CFFA17B936EE15BE9E89522144D1CBB57FAA1BE7E100B94B356CFEDC0F7CF` |
| `Research/NativeMode3OriginalDxbcSameInput_20261115/six-case-original17plus352-independent-summary-v1.json` | `E46E5BECC7E3148D79DF666E9F7E7F783BC108890FF76966B48C9200F983711A` |
| `Research/NativeGuiTransferActualV1_20261115/independent-gui-marker-raw-audit-v1b.json` | `B5AACEDA4EC603A696A9B9A5B5FF0FD6FC0D71AAEFD3FFDDB29E23088DB118C0` |
| `Research/MissingPreBufferScopeV1_20261115/NativeRaster-v3-MipFilterControl/independent-native-raster-final-controls-audit-v3.json` | `3E531CF7794A2AC5B1448DFA496FA6CFD0DBB632C0604BC7578F9B198E02D435` |

双姿态审计另明确列出旧 Visibility 配置中一个未执行的历史 Feature pin；实际执行的是独立 dynamic wrapper，不能把功能通过描述成所有递归历史引用都未漂移。

## 物理追加项

按用户顺序，整景、动画与后期完成验收后，再核实并接入本机 MC1、原角色组件数据及实际骨骼绑定，检查衣物/头发的自然动作和重置行为。当前没有将物理列为已完成，也未为基础 UPM 增加未经核实的插件硬依赖。
