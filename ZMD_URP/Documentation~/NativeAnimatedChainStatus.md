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
| Capsules | 当前真实骨骼驱动链已执行；原静态方向 22 个数值字、原 cull/filter/order 的资格仍未闭合。 |

这些独立顶点门禁只排除各自固定输入下的 IA、骨骼、VS 算术和 flat transport；它们不证明片元插值、纹理采样、所有动态姿态或完整画面。

## 连续全身预览与后期

新的连续 NoPost 预览使用原 014649 相机 basis 创建真实 Unity camera，再由桥接器生成当前 packet；原墙体几何和 authored render state 单独接回。第一次导出 roundtrip 失败后，V1c 采用独立精确 JSON codec，保留旧 JSON 和原 `Require`。第一份真实 GPU 帧已通过严格往返，角色头脚完整，墙体背景、地面投影和脚边 SH 均有实际输出，数值有限且 stencil 不变；仍在检查从 floor54 到最终画面的 42015 个深度字变化，未通过连续三帧门禁。V1b 的墙 shader 名称绑定失败和全部旧失败证据也保留。

另已确认新相机 far=10000、旧 PreGB 模板 far=50 的深度参数不一致；当前 camera rows 没有更新深度线性化字段。新候选须从同一次真实相机配置生成真正的 PreGB Global 并统一所有下游，之后才接景深。这一上游缺陷没有用后期输入替换掩盖。

DoF 已有受控原格式算法及 Feature 验证。新 same-packet adapter 须进一步验证三份真实相邻 current、reset `1/0/0`、真实上一已完成 108 历史和同格式 R11 拷贝。014649 的原 DoF profile 与 061736 前两个 float 不同，不能混用机位配置。

原捕获在 DoF 后存在外部 DLSS 路由。已恢复的 118 blit 和 119 velocity combine，不构成“117 直接输入 Bloom120”的证据。另有明确命名的 `NativeSizeNoUpscale` 预览控制：同尺寸 R11 Load → FP16 RGB，alpha=1，不执行升采样或时域处理。两个真实 HDR 夹具已实际验证全部输入回读和 32,768,000 个 half 存储字零差；它不是原 DLSS 的实现或原后期整链验收。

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

双姿态审计另明确列出旧 Visibility 配置中一个未执行的历史 Feature pin；实际执行的是独立 dynamic wrapper，不能把功能通过描述成所有递归历史引用都未漂移。

## 物理追加项

按用户顺序，整景、动画与后期完成验收后，再核实并接入本机 MC1、原角色组件数据及实际骨骼绑定，检查衣物/头发的自然动作和重置行为。当前没有将物理列为已完成，也未为基础 UPM 增加未经核实的插件硬依赖。
