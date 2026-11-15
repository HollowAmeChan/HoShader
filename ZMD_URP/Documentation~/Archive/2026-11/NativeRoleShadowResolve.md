# 原生角色阴影 raw-G resolve

2026-11-15：包内 `EndfieldNativeRoleShadowResolve` 已通过实际 Unity 6000.3.15f1 / D3D11 / Linear GPU 验证。除了原格式资源到原生 RG8 的生产 raster，固定抓帧姿态的九个真实 caster → D16 atlas → 独立 R16_UNorm 采样资源 → 生产 resolve 也已对照原 DXBC 通过。当前成功仍限定明确的受控状态；动画 caster、原 live atlas/rasterizer 状态、相机接入和最终材质消费继续开放，不能把本结果视为场景 cast 完成。

## 输入与输出合同

构造时显式传入 shader、原 b0/b1/b3 字节窗口及四张调用方拥有的纹理。CB 以原始 uint bits 上传，不重排矩阵、不重写角色数。此版本限定已确认的展示页 forced-scene 分支：scene R=1，角色 G 仍由真实 atlas 计算。

| 资源 | 合同 |
| --- | --- |
| t0 depth | 全分辨率 `R32_SFloat`，PointClamp |
| t2 role atlas | `R16_UNorm`，单 mip，LinearClamp；Unity 侧显式 `FilterMode.Trilinear` |
| t5 receiver owner | 全分辨率 `A2B10G10R10_UNormPack32`，保留原角色标识编码 |
| t6 normal | 同格式原 oct normal，保留原完整 packed words；不能换成 URP oct888 |
| receiver stencil | 与输出匹配的独立 `D32_SFloat_S8_UInt`，原接收分类 |
| 正式输出 | `R8G8_UNorm`：R=1，G=原始角色 visibility |

`Record` 只清 RG 为1，保留调用方 stencil，再执行 `Ref4 / ReadMask7 / Equal`。未分类的像素保留1。原 normal bias、角色矩阵、16次 Gather 和非线性 visibility 保留；G 不是 URP 主阴影、ContactShadow、最终 attenuation 或已经乘 CMM 的值。正式输出交给现有 `BindNativeShadowMask` 消费时，仍须满足同相机、像素坐标、有效 viewport、allocation、eye/slice 和角色身份合同。

`RecordUnclassifiedForControls` 只用于浮点数学诊断，输出 `R32G32_SFloat`；它不提供 stencil 分类，不能作为正式相机接入的替代。两条入口在记录任何命令前校验输入、输出及生命周期。调用方持有资源到 GPU 完成，并负责之后的命令缓冲状态。

## 实测与独审

原始 PS DXBC 的 SHA256 为 `1F30E122A6D9C3257FDC2CC3BDC2B72EF60F7D1926138F89DBD6962C7FA24C52`。14组受控输入首先由该原始程序分别渲染到浮点与真实 RG8 目标；Unity 生产 shader 随后使用相同 CB、原格式纹理及显式 sampler 候选比较。原始 capture 没有完整纹理像素或 sampler 创建描述，故这些是受控程序对照，不是原游戏整帧逐像素验收。

| 检查 | 实际结果 |
| --- | --- |
| 浮点数学 | 14组及5组stencil，精度修复后原 RG 浮点 bits 全相同，最大误差0；固定容差 `5e-6` 未放宽 |
| 原生 RG8 | 14组 / 6,188字节，与原 PS 硬件输出全部相同 |
| stencil | 5组，覆盖 ref0、ref4、ref12/readmask7、ref5拒绝与局部 pattern |
| 上传及输入保持 | 56份初始上传和56份最终输入 raw 均独立重读并相同 |
| API拒绝 | 14项，命令字节数前后均为0，记录计数不变 |
| Shader 编译 | 无诊断消息 |

不能以 CPU nearest-even 换算浮点结果作为 RG8 的期望值：它与真实原 PS 的 RG8 输出有96字节不同。本次正式比较只采用原 PS 在原生目标上的真实字节，不加入补偿或放宽阈值。

首个 Unity v2 尝试在输入上传阶段停止，正式 draw 为0：D3D11 主机拒绝以普通 `Texture2D` 创建该 packed R10 格式。v3 只修测试上传路径，使用此前验证的 typed `RenderTexture` 和 GPU word 上传；56份 readback 确认 packed bits 不变。三个 runtime 源文件、原始 CB、oracle 和容差没有因此改动。失败报告和 v2 源保持在隔离研究目录。

## 真实 caster 链与运算精度

后续真实几何输入暴露了控制纹理没有充分覆盖的运算收缩/重排差异。V2 中，九个 caster 的 IA roundtrip 为2,823,984字节相同，4096×2048 D16 atlas 的16,777,216字节及桥接后逐sample uint words均等于原程序，但 resolve 仍有4,209个 G 像素不同。四个独立原生程序对照分别隔离 baseline、仅 reciprocal 顺序、仅 `precise`、二者组合；只有包含 `precise` 的两组恢复全部原 RG8 和 float bits。生产修复仅增加 `precise` qualifier，未改公式、采样、像素原点、CB 或阈值。世界重建使用原整数 pixel，只有读取深度的 UV 加0.5。

V3 实际 Unity 使用生产修复后，all-casters 和 visor-excluded 两组 atlas、RG8、float bits 全相同，receiver D32S8 保持不变，分类外写入为0、R不为1的像素为0。D16 到 R16_UNorm 是两个资源之间的已验证 Load 桥，不能称为相同 backing。原14组控制、5组stencil、56份上传及56份最终输入也使用同一新生产源码重跑并独立逐字节复核。

该实验显式选择 tile0 `(0,0,1024,1024)`、CW/back、clear0、GreaterEqual、no bias 和 sampler；capture 未给出原 live rasterizer 创建描述或 atlas 像素，因此这些状态不宣称为全部恢复。去除 visor 后的 G 阴影像素从632,681降到621,912，只证明测试组不同，**不证明脸部面罩阴影已解决**。固定姿态和逐pass相等不替代 Animator、HairT/overlay、原材质最终消费或整景画面验收。

## 重现入口

```powershell
& .\Tools~\Preview.ps1 -Action NativeRoleShadowChecks -NativeRoleShadowManifest '<role-shadow-unity-manifest-v3.json>'
```

该命令只在隔离工程隐藏运行，要求新的结果目录。原资源、runner、实验 manifests 与 raw 均在 Git 忽略的 `Tests~`，不随 UPM 分发。

| 本机证据，相对 `Tests~/ZMD_URP` | SHA256 |
| --- | --- |
| `Research/RawGNativeRG8Oracle_20261115/Execution-v1/native-role-rg8-oracle-execution.json` | `EB30A92FD5B6E8BCB92F07247A2A65A49C32AF8E7CEFFAA7C274711791793A17` |
| `Research/RawGNativeRG8Oracle_20261115/IndependentActualAudit-v1/independent-actual-audit-v1.json` | `287E2B7810F71F432D80326490744493C8CD45E38A055B5A457C9C1DA84161BD` |
| `Research/RawGUnityRasterPortV3_20261115/role-shadow-unity-manifest-v3.json` | `7554BE0BBFCB25C5BFED30C2D6760004DE5A4052C461D3A994F6D41BDA53D785` |
| `UnityProject/TestResults/NativeRoleShadow-20261115-112903-644-v3/native-role-shadow-checks.json` | `2915BBC4CBC4E5F66368A461259C5CA2CC3201199F7275B9F6BFC23C18A98914` |
| `Research/RawGUnityRasterPortV3_20261115/independent-actual-audit-v3r3.json` | `C9E24BEBFB03C0851E01E609DED97A12F94F2C01BC8C27B9783C94753F5B2286` |
| `UnityProject/TestResults/UnityRoleCasterChain-20261115-131110-244-v3/actual-role-caster-chain-v3.json` | `45BAA09406E49BDF986D3950BDA9C2630582EAE140CB51E9634E425B16F89E09` |
| `Research/UnityRoleCasterChainV3_20261115/IndependentUnityAudit-v3/independent-actual-audit-v1.json` | `4A4F4D9DC0EAB81542996255E9F53D2481CAB22D1D093FBD2B11413E9CF0DC83` |
| `UnityProject/TestResults/RoleShadowPrecisionControls-20261115-131220-306-v3/native-role-shadow-checks.json` | `A79D2CADE5A8596B8F6F595D37BBA10C5340CC6658F9CEDD4D01E97AABE3C052` |
| `Research/UnityRoleCasterChainV3_20261115/IndependentPrecisionControlsAudit-v3.json` | `A2F2D97CF231C614A7BB8C86368B1750EA7B6BE97852E51E093842DCA12E8F62` |

## 接下来需要接通的资源

1. 将固定姿态已验证的 atlas 链扩展到当前角色/当前光的动画与相机，确认原矩阵、bias、active slots 和原 rasterizer 状态；Ho 最终 attenuation 不能冒充 atlas 深度。
2. 实际 preGBuffer 的 owner、oct normal、原分类 stencil，以及正确相机深度。
3. 角色、面罩、HairT/overlay 的不同投射与接收合同；面罩 scene R 已强制1不等于角色 G 可清1。
4. 原 opaque RG 消费与 HairT 独立 R/G 消费分别接通，再在新研究场景启用，保留旧 cast 关闭基线。

此 producer 不发布全局纹理，不改变材质、灯光或 renderer 的 cast 开关，也不自行创建 atlas。专用 Renderer Feature / HoURP 资源桥应拥有这些调度与生产职责。
