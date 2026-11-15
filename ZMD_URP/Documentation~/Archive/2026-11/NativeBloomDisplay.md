# 当前角色画面的原352与Bloom预览

2026-11-15，隔离工程已实际运行固定2560×1600的GPU路径：当前角色相机 → 显式FP16 HDR → 17级原Bloom计算 → 原352完整LUT/Bloom/Vignette合成。两个原LUT候选分别保存，不自动选择环境winner。这里没有套用URP Bloom或另外增加曝光/对比度。

实现位于 `Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplaySession.cs`。基础UPM新增 `EndfieldNativeBloomGraph`，持有独立compute实例、每级不可变raw CB和17张实际R11纹理；上一张GPU输出直接成为下一次dispatch的SRV，不进行每帧CPU上传。原352消费者仍使用包内 `EndfieldNativePost.shader` 的 `EncodedOutput352BloomVignette` pass。

源相机通过既有单相机render request渲染，原304输出仅保留为不用作最终结果的控制路径。已校准的整行传输先获得top-down FP32，再以整数Load写入实际RGBA16F目标；后续不再翻行。原352的encoded结果保存在non-sRGB FP32目标，presentation仅执行既有逆传输并存入sRGB目标，不增加第二次显示编码。

## 实际运行与独立原程序对照

隐藏Unity运行 `NativeBloomDisplay-20261115-0748` 通过：221个不对称FP16传输标记、两个候选相同HDR/相同17级Bloom、源相机和临时相机/Animator设置恢复、预览资源文件不变、八份实际实现源码身份不变。实现源码与隔离工程实际编译的四份Editor源码哈希一致。恢复与marker属于冻结checker的运行断言；报告未保存每个恢复前后对象的序列化快照或全部marker raw，不能把这部分称为独立离线重算。

随后对**同一份刚保存的FP16输入**重新执行17次未修改原compute DXBC和两次未修改原352像素DXBC。独立脚本直接比较Unity已保存的输出，没有复用历史相机输出、没有改期望值，也没有将只允许改compute身份的旧v3清单套到新source。

结果：两候选共34份R11中间结果及两份FP32 encoded结果，合计152,917,240 bytes / 49,151,930诊断分量，全部raw逐字节相等，最大误差0。该数字按两候选各自保留的17级计数；实际每帧是17次dispatch，不是34次。presentation只核对身份、尺寸与输出域，不冒称原游戏UNORM目标的逐字节比较。

| 本机证据（相对 `Tests~/ZMD_URP/`） | SHA256 |
|---|---|
| `UnityProject/TestResults/NativeBloomDisplay-20261115-0748/native-bloom-display-checks.json` | `86609669A2E8E2A1292593F4CD6A3ABCBC4A453CDD4F16143C680F68C4007A9C` |
| 同目录 `source-info.json` | `78D4EDB2B8E1EB178FD2AB36B4612DEA43122B43CE1626B48DB13AB715ABCF7A` |
| 同目录 `candidate0-source.rgba16f` | `3B491C170E1ABDD1B04B7B813019BC7FE397FAF40A960FB36DC215B4E1F4DCC9` |
| `Research/NativeBloomDisplay_20261115/IndependentAudit0748-v1/independent-audit.json` | `8F35134B4CA856C39A8AC651CFF5090DB82AF22EFEB445FF92E5CFDCDA656338` |
| `Research/NativeBloomChain_20261115/fixtures-display0748-v1/native-bloom-chain-fixtures.json` | `7AC7999665DF90DF27BF810EC5FB5375F06F5AF72222AAA5621C1718BBBC1E72` |
| `Research/NativeBloomChain_20261115/display-original-dxbc-independent-audit-0748-v1.json` | `3D8FFF64E9A210DEC37F20DF15AF3D679E3A0EFAC2C88A45CE036A0F559C365A` |

## 实际 Play Mode 与自然动画

隐藏 Unity 实际进入、退出 Play Mode 的运行 `NativeBloomDisplayPlayChecks-20261115-075150-762` 通过。运行时间为北京时间 2026-11-15 07:52:01–07:52:20，Unity 6000.3.15f1 / Direct3D11 / Linear。checker 使用场景已有 Animator，不写 Animator 属性、不手动求值或采样动画，不在 Play 中重新应用姿态。场景自己的 `EndfieldPreviewControls` 正常执行 Start/Update/LateUpdate。

同一个 `A_actor_endminf_ui_overview_loop` 状态在自然时间 `0.4001052933673469s`（frame827）和 `0.8004795351473922s`（frame961）各渲染两个 LUT 候选，间隔 `0.4003742417800453s`；normalizedTime 从 `0.1905263513326645` 前进到 `0.3811808228492737`，骨骼 pose hash 不同。每个时刻两个候选的 FP16 HDR 与最终 R11 Bloom raw 相同，encoded 结果不同；跨时刻四种输出 raw 均改变。

独立审计核对 16 份保留纹理、475,136,000 bytes，逐份复算 SHA256、尺寸、格式、row pitch 和有限值，检查 85 个源资源的完整文件集合、13 份实现源码身份及隔离工程实际源码副本。它把本次实现源码另存快照，并从 presentation raw 生成四张 PNG 和两时刻×两候选 contact sheet。没有把运行报告的 pose/对象恢复哈希和 221-marker 断言冒称为独立离线重算：其底层序列化快照和 marker raw 未逐份保留。这两个新动画时刻也**尚未重新执行原 DXBC oracle**；上节静态逐字节对照仍只对应上节那份输入和八源码证据集。

本次隐藏进程的**实际源 viewport 是 640×480**；2560×1600 是独立 GPU 目标尺寸。checker 仅在进入 Play 前临时设置 `fixedCapturePreviewAspectOverride=1.6`，相机 aspect 为 `1.600000023841858`，FOV 为 `22.169836044311523°`，与 `EvaluateVerticalFov(1.6)` 一致。这不调整 Game View 或窗口像素尺寸。退出后显式 override 恢复为 0、原 aspect 恢复为 `1.3333333730697632`，相机、Transform、Animator、Overview 的稳定状态哈希前后一致；源场景保存文件哈希仍为 `B88666A8E8E812101EBF533DA3BA151EF109ACFF8B4AAA0DBC2226B3A1FCCEE5`。

以下是独立的 Play 证据集，不替换上节静态证据表。

| 本机 Play 证据（相对 `Tests~/ZMD_URP/`） | SHA256 |
|---|---|
| `UnityProject/TestResults/NativeBloomDisplayPlayChecks-20261115-075150-762/native-bloom-display-play-checks.json` | `23B6CCB61952AE6595C8DB3D9CC4F558700FF30C7C3DB90C0E51E88FD36740CE` |
| `Research/NativeBloomDisplay_20261115/IndependentPlayAudit0752-v1/independent-audit.json` | `5090648F935C845868AA05F5D92C39E70A8364EB0F6394B4D7BE5B63D0936050` |
| 同目录 `play-two-times-two-candidates-contact.png` | `596313E0BF618268F5FF5A7F9DDB08E1A333F6594D038B1A22CFEB8B416F2D22` |

下表是运行时冻结的 13 份实现身份，源码快照保存在上述审计目录的 `implementation-source-snapshot/`；文件被纳入身份集合不表示其所有入口均被实际调用。尤其该次运行**没有打开或校准 Window**。

| 0752 Play 实现源码（相对 `HoShader/`） | SHA256 |
|---|---|
| `Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplayPlayChecks.cs` | `ED89E706C7F17868A9D61CE5049FB4CE0C62AD1FF40241C65D197A606E4F1019` |
| `Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplayWindow.cs` | `26DE5FA36C908445C30AA883E34C1F1DA983B804BFB66767977CEB59B8CB000B` |
| `Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplayChecks.cs` | `FD8F58DAC0223CE4F9428CD6F9541D07C6E5EC245DD534FD001C1BFAD19EFB9B` |
| `Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplaySession.cs` | `769B374B830A6A9A69AFDF52F5CF2EF715DE040EED861469B055647E8BC7E25E` |
| `Tests~/ZMD_URP/Editor/EndfieldNativeDisplaySession.cs` | `0ECC44DABF81A1B9B25D553D46BCEB81BF99EB9272AB43006E61C885E6C5AE7D` |
| `Tests~/ZMD_URP/Editor/EndfieldNativeDisplayImport.cs` | `8B89D1CD05F10BFC68C2063F1F83DC07FEBA9D334054A8D7E9EF73DA6EB6794C` |
| `Tests~/ZMD_URP/Editor/EndfieldNativeDisplayProfile.cs` | `B702617ADF4B60F827AFC8CB9523F166697BD63B38DB44E8FF2228EC0A90D545` |
| `Tests~/ZMD_URP/Runtime/EndfieldSourceOverviewCamera.cs` | `ADBCD02E0728A8F1EB137D88458E342EFBAFC9FEEF030FD3EFB359DDBFAA2FDF` |
| `Tests~/ZMD_URP/Runtime/EndfieldPreviewControls.cs` | `286DE274674FD5C325AD6C9A044A9A4F3016D6C00DA8A00F25642D74C9F1D393` |
| `ZMD_URP/Runtime/EndfieldNativeBloomGraph.cs` | `E0287AAF8E275347DC2A772C7A002058F2B8701B80B459A0CDB4FFCF3CAF6B38` |
| `ZMD_URP/Runtime/Shaders/EndfieldNativeBloom.compute` | `796A4FEFD473E65F432F885AC28856A9654E5FD1BB2FEC57755008D175E33898` |
| `ZMD_URP/Runtime/Shaders/EndfieldNativePost.shader` | `71FFC57B8D0BF6AF8C5454F1D7F2C925E4C64D70E2BDA87E28E3E943E51E2F10` |
| `ZMD_URP/Runtime/Shaders/EndfieldNativePostCore.hlsl` | `4D78E6A00EAC5CB400E199533632DFFAFA739F5FAA7624B0B7C394B0C1403A7F` |

## 手动动态窗口入口

在隔离工程准备好对应脚本和原 LUT profile 后，打开保存场景 `Assets/EndfieldPreview/EndministratorCapture061736.unity`，菜单为 `HoShader/Endfield/Live original352 Bloom display candidates`。窗口提供 LUT 候选、显式 spec 文件选择、Live GPU/FPS、Render now、Play/Pause 和 1:1 device pixels。spec 必须与固定 2560×1600 捕获规格 SHA256 `E647E71BF8F3E89874285F0A273FDD29FE935033B5BDDA7FDF962B6FB0F35EB1` 一致，窗口不会自动选另一份规格或 LUT winner。

源相机必须来自上述场景，绑定启用的 captured-pose Overview 与 PreviewControls，camera aspect 必须为 1.6，FOV 必须与该 Overview 的 `EvaluateVerticalFov(1.6)` 相符。可使用 16:10 Game View；需要固定离屏画幅时，也可在进入 Play **之前显式**把 Overview 的 `fixedCapturePreviewAspectOverride` 设为 1.6。字段默认 0，保持原先按实际 viewport 计算画幅的行为；它仅在 `Apply` 未传入正 aspect 时生效，不能冒称更改了实际 viewport。窗口本身不应用姿态、改 FOV、设置 override、停用 Animator 或采样 clip；若不满足条件会停止 live 并报错。

独立审计后补上了 Window 的同场景 adapter 绑定、有限 aspect 和 FOV 拒绝条件，当前 Window SHA256 为 `1EAAC3C38C8352C954374AB12FF7CCB40F57AA534610EE615B8AFA65F1E4D7C1`，与上表 0752 历史身份不同。修改后仅做离线 Roslyn 编译和源码契约检查：0 errors，保留 1 个 CS0436 警告（引用的现有 Editor assembly 已含旧 Window，编译器明确选用新源定义），不宣称零警告 Unity 构建。证据 `Research/NativeBloomDisplay_20261115/StaticCompilePlay-v5/compile-contract-report.json` SHA256 为 `D54E9EE4EA7F9064176376EC0499D9C47E93AF5DEFFB9E3C2500E9F643888D0D`。新 guard 尚未经过 Unity/GUI 实际运行；窗口屏幕传输亦未校准，Fit 会重采样 dither，1:1 可能裁切。

## 后台复现入口

在包目录执行，`CaptureOutput`必须是不存在的新目录；同一隔离工程不可并行运行多个Unity进程。

```powershell
& .\Tools~\Preview.ps1 -Action NativeBloomDisplayChecks `
  -NativeBloomDisplaySpec 'D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\NativeBloomChain_20261115\captured-2560x1600-spec.json' `
  -CaptureOutput '<fresh-output-directory>'
```

launcher使用隐藏D3D11 batch进程，不打开显示窗口或操作游戏。checker读取独立 `EndministratorCapture061736.unity`，冻结本次静态对照的Animator、应用已恢复的1.6画幅机位，结束前恢复临时设置且不保存场景。原默认预览文件不被覆盖。

自然动画检查使用同一 launcher 的 `-Action NativeBloomDisplayPlayChecks`，仍传入 `-NativeBloomDisplaySpec` 和不存在的新 `-CaptureOutput`。它使用实际 Play 生命周期、持久化的总超时/清理超时，并且只有样本、自然时间/pose/pixel 改变、恢复和文件身份全部通过才写 `passed=true`；提前退出、超时或 Editor quitting 均记录错误。不要把退出 Play 的事件本身当作通过条件。

## 仍未验收

- 输入是当前复刻工程的HDR，**不是捕获内缺失的原游戏纹理像素**。上述逐字节相等验证后期计算与调度，不证明角色材质、姿态、舞台和原游戏最终同帧画面相等。
- 原sampler创建描述、环境LUT winner、TAA/history与一般动态分辨率策略仍未闭合。这里明确使用受控LinearClamp及固定捕获尺寸/CB/dispatch图。
- 当前静态画面仍使用既有背景；原CharInfo几何已另行导入，完整原背景材质/顶点链、地面投影及脚AO独立推进。
- 这一路尚未包含剩余完整DoF链。已通过前四核的受控数值，不等于已经在场景输出中恢复景深。
- 没有操作桌面，也没有校准这个新窗口的屏幕呈现；保存的GPU raw与离线PNG属于离屏证据。

全链精度修正和六组独立核回归见 [NativeBloomChain.md](NativeBloomChain.md)；DoF边界见 [CapturedDepthOfField.md](CapturedDepthOfField.md)。
