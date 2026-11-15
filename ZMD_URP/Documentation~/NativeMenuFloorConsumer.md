# 原始角色展示地板 54 / 87 的独立入口

更新：2026-11-15。对象是 `061736` 抓帧中的 `CharFloorEffect`、材质 `M_CharInfoFloor_graph_0_material`、shader `HGRP/Effect/VFXDistanceField`。event 54 使用 `HGBuffer`、event 87 使用 `ForwardOnly`。两者共用原始 VS。

本阶段保留完整原始材质、SDF、motion/reactive 和雾运算，提供独立 PS 消费入口与原网格入口。没有修改已有预览场景，也没有把角色投射阴影、接触 AO 或地板阴影认定为该材质的一部分。

## 原始程序与接口机械恢复

| 程序 | 未改原始 DXBC SHA256 |
|---|---|
| 共用 VS | `DB743AFBE58FE13BFBD28BA7C6A67FC0516B81629DA671FCF5D15CB83C3F09A1` |
| 54 PS / HGBuffer / 五 MRT | `20B7CAF186A6CFA565F2B6BFDD7505E25CA8960D0C4EA7370AD0BF1C2CAD9154` |
| 87 PS / ForwardOnly / 双 MRT | `088CECC8554D97202E56F504277A643A790F0089C315ADA560C6DFB3C118D4C0` |

生产核心为 `EndfieldNativeMenuFloorVertex.hlsl`、`EndfieldNativeMenuFloor54Core.hlsl`、`EndfieldNativeMenuFloor87Core.hlsl`。初始恢复的 `prepare_floor.py` 对命名、接口和显式 base-instance 参数逐项反向校验。后续物理格式对照证明54的标量反编译文本还需恢复原`float2`运动向量运算分组，当前生产修复见下节；不能再把当前54源码称为与旧反编译文本全文可逆。核心公式没有简化，也没有将 ForwardOnly 的 atmosphere、exponential、volumetric fog 改成常量颜色。

## 54 原生运动向量精度修复

2026-11-15：真实八个角色draw加原地板54的Unity实际物理对照已通过。旧标量写法在RT1的1,231个像素产生±1个10-bit编码值差异；仅添加`precise`仍有882个像素不一致。恢复原`float2`除法、差分、符号、连续平方根及`mad`分组后，五张MRT和D32/S8合计114,688,000 bytes与未修改原54 DXBC逐字节相同，没有放宽阈值。

生产仅修改`EndfieldNativeMenuFloor54Core.hlsl`的运动向量分组与对应说明。RT1.w的responsive运算、全部其它材质输出、资源绑定与状态不变。生产shader重新编译的VS/PS字节均与已经原生物理对照通过的候选相同；随后实际Unity生产引用回归的全部36份保存资源与候选一致，包括角色、地板、深度桥、VisibilitySH、Feature及下游读取。地板仍覆盖489,742像素，没有替换角色。

原54输出只在确认七项初始物理资源、六个CB、语义IA/索引、原BC7各mip与view、显式校准状态完全相同时复用。旧失败、两种`precise`失败候选和V5检查器旧shader名称guard错误均保留；V6修正准确的名称guard后执行，生产V7独审中PNG诊断长度的统计错误也保留并在V8按字节修正。这些修正没有改变像素门槛。

| 本次证据（相对`Tests~/ZMD_URP/`） | SHA256 |
| --- | --- |
| `UnityProject/TestResults/NativeFloorMotionVector-20261115-140404-321-v6/actual-floor-motion-vector-report-v6.json` | `14EED46A57B3EEA336E4DE21C07A7656A927D048975520C523696F779E80F614` |
| `Research/NativeFloor54MotionVectorV6_20261115/IndependentActualAudit-v6-root-v1/independent-actual-floor54-vector-v6-audit.json` | `BBDA5689ED76AB2A194C0B2BD56202203B6824FC3BFD1BE44D5B576C04CEEBAA` |
| `UnityProject/TestResults/NativeFloorMotionProduction-20261115-141051-089-v7/actual-floor-motion-vector-report-v6.json` | `CDB1B6217C73897AF922A38E15BF25C7A515303A61D5C9668A4F98B0E4BBE115` |
| `Research/NativeFloor54MotionVectorV6_20261115/ProductionRegression-v7/IndependentActualAudit-v8/independent-production-floor54-vector-v8-audit.json` | `793CD4B4C5041ED9106788D47BE10A684AF6DEF468A2EA86851C515EE5014C6C` |

当前生产core54 SHA256为`E2CC1F59F9FAB01975E9FFD9773BD27C454BA0ED0025AD5AE319605914AA6C82`。这是固定姿态、明确受控采样/光栅状态下的完整地板draw验收，不是原live状态描述、自由相机、脚边AO、动画、最终HDR或整景验收。下文14组浮点控制属于修复前的历史生产快照，证据和原固定容差继续保留。

原反编译输出有两个必须机械修复的接口问题：

1. 两个 `float2` varying 都被写成 `TEXCOORD1`。原始 DXBC ISGN/OSGN 明确规定 UV0 为 **semantic TEXCOORD0、register1.xy、mask3**，UV1 为 **semantic TEXCOORD1、register1.zw、mask12**。恢复 semantic0/1 后由编译器按这两个 component mask 打包，没有拼接或修改 UV 数值。
2. 反编译输出将 `SV_Position` 放在结构末尾，直接重编译会排到 register5；原始 DXBC 为 register0。把声明移到结构首位，恢复原始寄存器顺序，不改 `SV_Position` 值或 fragment-coordinate 运算。

独立审核比较了原 PS54、PS87 与机械移植版的**全部** ISGN 项：semantic、index、system type、component type、register、mask、usedMask 全部相同。原 VS OSGN 与生产单 UV mesh adapter 的完整输出签名也全部相同。该修复基于原始 DXBC 签名与实际 GPU 输出，不是仅凭编译成功判断正确。

## 完整 PS 的 Unity 实测

真实 Unity 6000.3.15f1、D3D11、Linear 已运行 `EndfieldNativeMenuFloorChecks.Run`。14 次正式 draw、49 份 MRT、**150,528 个 float 分量，失败 0，非有限值 0**，最大绝对误差 `1.1920928955078125e-7`。容差固定为绝对 / 相对 `2e-5`，没有根据结果放宽。

| 用例组 | 54 / 五 MRT | 87 / 双 MRT |
|---|---|---|
| captured-material-clamp / repeat | 原材质参数、受控 sampler | 原材质参数、受控 sampler |
| sdf-depth-ramp | SDF / 深度切换输入 | SDF / 深度切换可见颜色 |
| hdr-exposure-alpha | tint / alpha 参数 | HDR / 曝光 / alpha |
| motion-responsive | motion / reactive 输出 | motion / reactive 输出 |
| sdf-responsive-near / far | SDF 深度影响 reactive 阈值的显式控制 | — |
| atmosphere-exponential | — | 完整 atmosphere / 双层 exponential fog |
| volumetric-synthetic-3d | — | 明确合成的 3D scattering，开启完整 volumetric 分支 |

每项用例由未改原始 PS DXBC 在独立硬件 D3D11 CLI 中生成预期 raw，Unity 正式使用生产 hlsl/shader 与 `EndfieldNativeMenuFloorConsumer`。双方输入是明确的非恒定合成纹理、受控 fullscreen varying、identity view / inverse-view、原 CB 前缀加已记录 patches、明确 Clamp/Repeat sampler、BlendOff / depth-off；这些控制输入不冒充游戏 live 状态。

54 的捕获材质把 surface / responsive 设为 0，SDF 计算对当前五个 MRT 的可见影响被掩掉。因此额外提供 near/far 阈值控制：原始 DXBC 的 RT1.a 非零像素分别为 **2 / 178**，两者有 **176 像素**不同，证明 SDF / depth 的比较不是对一组不显露该运算的常量结果验收。87 的 Clamp/Repeat、fog 分支也改变实际原始输出。

独立的 17×13 五 MRT 校准 draw 以 CPU 确定坐标、CB marker、2D Load 和 3D Load 预期，覆盖 **4,420 分量**；原始 CLI 与实际 Unity raw 均与 CPU 预期逐字节相同。明确校验 raw 的物理行与 MRT 顺序，不根据误差拟合翻转或改采样位置。运行时还验证：原 volumetric 分支开启但调用者没有提供 3D scattering 时必须拒绝创建 consumer。

独立审核重新读取所有正式 raw、全部校准 raw 和 oracle 身份，没有只信任 `passed` 字段：

```text
Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/fixtures-v5/floor-controlled-audit.json
  SHA256 BE6F62AB4C348A178385860CA8A1DE06A62196F217D269A882A69069F0CE4075

Tests~/ZMD_URP/UnityProject/TestResults/NativeMenuFloor-20261115-0815/native-menu-floor-checks.json
  SHA256 B129591F57A59D5F6BDBDC9D77FF2C8EB2621275B52B089880F526C09721447B

Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/unity-independent-review-v1.json
  SHA256 C08D1ABEEBFAFB7982C095926BE8E3329F248B0A3673A8BC232D0E7A0A850535
```

## 实际 IA / 原始 VS 的独立验证

原 mesh 是四顶点、六 UInt16 索引的 `CharFloorEffect`，没有重建拟合几何。

| 原 IA 输入 | 捕获布局 |
|---|---|
| POSITION0 | slot0，stride40，offset0，float3；物理 buffer offset3087664 |
| TEXCOORD0 / 1 / 4 | 同一 slot1 / offset0 / stride8 float2；物理 buffer offset3087824 |
| COLOR0 | slot3，stride **0**，offset4，UNORM8 white |
| TEXCOORD4 的缺失分量 | D3D float2 扩展为 `(u,v,0,1)` |
| instance index / base instance | 捕获都是 0；单实例入口 |

生产 adapter 从原 mesh 的 POSITION / UV0 重建以上已观察到的 IA 默认值，未给源 mesh 写入猜测顶点色。源 JSON positions / UV0 的 float32 字节与捕获 IA 精确一致；索引顺序保持原始 `0,3,1,3,0,2`。

对 54 / 87 各自物理 CB 窗口，在硬件 D3D11 中直接执行原始 VS DXBC，用 stream-output 读取全部顶点输出。每组 **72 float + 4 uint**，原始 VS、完整 IA port、生产单 UV mesh adapter 的 raw **逐字节相同，最大绝对误差 0**。独立 IA / raw CB / stream-output CPU marker 校准的 416 分量也逐字节通过。该结论仅覆盖本捕获的实际 IA、单实例、当前 / 上一帧矩阵，不能推广为任意实例布局或自由相机一致。

```text
Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/vertex-v2/floor-vertex-audit.json
```

## 原网格 / 原 BC7 / 原 raw CB 入口

`EndfieldNativeMenuFloorCaptured` 与 `Hidden/HoShader/Endfield/NativeMenuFloorCaptured` 提供原 source mesh、原 VS、54 / 87 完整 PS 的独立 DrawMesh 入口。四个 pass 对应 54 Clamp / Repeat、87 Clamp / Repeat；调用者分别绑定 5 / 2 份 MRT。

| raw CB | 声明字节数 |
|---|---|
| 共用 VS b0 / b1 / b2 | 1312 / 320 / 65456 |
| 54 PS b0 / b1 / b2 | 448 / 448 / 112 |
| 87 PS b0 / b1 / b2 | 720 / 1408 / 112 |

运行时检查声明长度与共享 VS/PS 的 view / globals 前缀一致性。54 / 87 各自保存完整原始 material raw；它们首个未使用 float 分别为 1 / 10000，不能因为当前运算不用就将二者改成同一个 CB。

| 输入 | 原数据 |
|---|---|
| `_BlendSDFTex` → `_EndfieldFloorSDF` | `deco_charInfo_floor_output_1`；2048² BC7，linear，1 authored mip，4,194,304 B；SHA `14508ABECF45AB78EC485621A33C41EC6818FFEFC662B2EF7331321F01D3797E` |
| `_BaseTex` → `_EndfieldFloorBase` | `T_D_CharFloor`；2048² BC7，linear，12 authored mips，5,592,432 B；SHA `09155D8E3B19BEC5AB9A22F1D5D7E615B4018076048453F2972EDAFFA4947405` |
| `_IntegratedLightScattering` → `_EndfieldFloorScattering` | 87 t2 是外部 3D fog 资源；capture 只有 binding，没有 descriptor / texel payload；保留接口 |

两个原生 Texture2D header 均单独解析并精确消费对应 object；原 BC7 blocks / 全 mip chain 不 decode、flip、remip 或重压。源 header 的 filter/wrap 只记为来源元数据，不能据此宣告已知道捕获中的 live sampler。

87 捕获 globals row83.z 为 0，原 volumetric 分支关闭；缺少 t2 不阻止这份明确捕获的 inactive 分支入口。开启分支则必须显式提供真实或明确标注的研究 3D 输入，不能静默放一张假 live fog 纹理。controlled 测试使用的合成 4³ 纹理只证明完整 shader 消费数学，不证明原 live fog 内容。

固定捕获 raw 相机 / TAA 矩阵对应 2560×1600。该入口不使用 Unity 自由相机的 view/projection；测试状态明确为 CullOff、ZTestAlways、ZWriteOff、BlendOff、D32 attachment，以及 inline linear Clamp / Repeat。Unity 此 inline `linear` 合同为 **MinMagLinearMipPoint**，不是 trilinear；下节记录独立 native 对照如何确认并更正对照采样条件。没有声称这些状态等于原游戏 live raster / depth / blend / sampler。

```text
Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/captured-input-v1/captured-floor-unity-input.json
  SHA256 239BE41322E91CA22696B25A4332A805888F387DE0C0BD4A9E98B3A3EFEE3C5A
```

```powershell
# 主任务串行后台运行；此研究子任务不启动 Unity。
-executeMethod HoShader.ZMD.Tests.EndfieldNativeMenuFloorChecks.Run `
-endfieldNativeMenuFloorManifest D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\NativeMenuFloor_20261115\fixtures-v5\floor-controlled-audit.json `
-endfieldNativeMenuFloorOutput <fresh-result>

# 原网格 / 原 BC7 / 原 raw CB GPU 入口。
-executeMethod HoShader.ZMD.Tests.EndfieldNativeMenuFloorCapturedChecks.Run `
-endfieldCapturedFloorInput D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\NativeMenuFloor_20261115\captured-input-v1\captured-floor-unity-input.json `
-endfieldCapturedFloorOutput <fresh-result>
```

## 原网格入口的实际 Unity checkpoint

主任务已运行 `EndfieldNativeMenuFloorCapturedChecks.Run`，独立审计重新读取其全部实际 raw：

- 四个真实 DrawMesh，54 / 87 各两种 address mode；14 份 65,536,000 B RGBA32F raw，共 **229,376,000 float 分量，非有限值 0**。
- 54 / 87、两种 sampler、所有 MRT 的 geometry coverage 逐像素完全相同，均为 **643,261 像素**。
- 原四顶点 / 六索引逐 float32 / index 精确核实；当前 mesh 文件等于 checker 的 before / after，checker 对已有 preview 文件集合的哈希检查通过。
- 两份 linear BC7 源块与 1 / 12 级 authored mip 在 Unity CPU 存储中逐字节保留；原物理 CB 窗口完整原样传入。
- shader compiler message 为 0。原 live sampler、原 native raster 像素、原游戏整帧三个通过标记在此原始 checkpoint 中均保持 false；后续独立 native 对照另记新证据，不重写旧报告。

```text
Tests~/ZMD_URP/UnityProject/TestResults/NativeCapturedFloor-20261115-0822/captured-menu-floor-gpu.json

Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/captured-independent-review-v1.json
  SHA256 C9B48B402213B95E3CF2A1CFA44901BB999ED1F83C40BCE3CAF53B9EB8A8A92F
```

## 原 VS + PS 完整 native raster 对照

为避免把 source mesh 真实出现和有限值检查当成原 shader 数学验收，另外在 ignored Research 中创建独立 D3D11 runner。它在同一硬件上执行**未修改的原 VS DXBC + 原 PS DXBC**，显式绑定捕获 IA、UInt16 IB、原 raw VS / PS CB、两张原 BC7 全 mip 和明确控制状态。原始 DXBC 没有被重编译成“原始预期”。

runner 只在新研究目录扩展原 replay source，保留可逆 source-adaptation 记录；旧 runner / 已有 fixtures / 原 expected 均未重建或覆盖。新增能力包括原 IA 的 stride-zero / packed UV 输入、indexed draw、逐 authored mip BC7 upload、D32 attachment、明确 clear。每个 BC7 mip 还经 D3D11 staging resource **实际 GPU 压缩块读回**，逐字节 hash 与原 source mip 相同；四次 draw 共验证 52 份 mip 读回，不把 CPU storage 检查冒充 GPU 显存检查。

两组独立 CPU transport 校准先执行并重新审计：

| 校准 | 范围与判据 |
|---|---|
| 五 MRT / 2D / 3D / CB | 17×13×5×4 = 4,420 分量，CPU 预期逐字节相同 |
| 实际 indexed IA / IB / stride-zero UNORM / 双 UV / float2 扩展 | 4,420 分量；坐标 / marker / 缺失分量逐位相同，UNORM 至多 1 ULP；独立 affine UV 的 CPU `(x+.5)/W` 与光栅插值允许绝对 `1e-6` |

上表第二项的插值容差只属于该 CPU 校准，不影响正式原 shader 对照。正式原 shader 比较仍固定绝对 / 相对 `2e-5`；没有翻行、UV / 颜色 / 阈值调参、图像 resample 或容差放宽。

### 保留 v1 失败并恢复正确的对照 sampler 合同

历史 runner 名称 `LinearClamp` / `LinearRepeat` 实际创建 **MinMagMipLinear**。Unity inline `*_linear_*_sampler` 实际为 **MinMagLinearMipPoint**；这是本项目既有 `Native2DSamplerAudit.md`、`WholeClothCubemapDxbcParityAudit.md` 已独立记录的区别。前面的单 mip 合成 PS fixtures 无法证明多 mip 过滤合同。

首轮完整 native raster v1 直接沿用旧 runner alias，因此与实际 Unity 的 mip filter 不一致。其失败完整保留：87 RT0 在两个 address mode 中，各有 **696,074 分量 / 309,815 像素**超出固定容差，最大绝对误差 `0.0037665069103240967`。其余全部 MRT 在容差内；所有 geometry coverage 相同。

四组合定位在同一个 native runner / IA / CB / 原 BC7 / 状态中完成：

| native 组合 | 对原 VS + 原 PS / trilinear 的 87 RT0 |
|---|---|
| 原 VS + port PS | 全 16,384,000 分量逐位相同 |
| port VS + 原 PS | 全分量逐位相同 |
| port VS + port PS | 全分量逐位相同 |
| 只把 native sampler 改为 MinMagLinearMipPointClamp | 改为与实际 Unity 全分量逐位相同 |

因此 v1 是对照 mip-filter 合同错误，不能据此修改生产材质、UV、色彩或 SDF 阈值。v2 单独建立四次原 VS / PS native raster 控制输入，明确使用 MinMagLinearMipPoint Clamp / Repeat，生产源码 / 测试源码 / 原 fixture 均保持不变。

### v2 的通过范围

将 v2 的 14 份原 DXBC native raw 与上节实际 Unity raw 逐分量对比：

- **229,376,000 分量，失败 0，非有限值 0**；固定绝对 / 相对 `2e-5`。
- 最大绝对误差 **`6.258487701416016e-6`**，只出现在 54 RT1；不宣称全部输出逐位相同。
- 87 Clamp 的 RT0 / RT1、87 Repeat 的 RT1 **逐位相同**；87 Repeat RT0 有 22 个分量非逐位、最大绝对误差 `5.960464477539063e-8`，在固定容差内。54 的 RT0 / RT2 / RT3 / RT4 全部逐位相同。
- 合计 **226,907,368 / 229,376,000 分量逐位相同**；其余分量仍按上述固定容差统计，没有将非逐位项写成逐位通过。
- native / Unity 的全部 MRT 均有相同 643,261 像素几何 coverage，没有行 / 采样点拟合。

```text
# v1：保留的错误 trilinear 控制合同与失败
Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/raster-v1/native-floor-raster-audit.json
Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/native-raster-unity-comparison-v1-trilinear-failed.json
  SHA256 3513B194ACD983F94A1BEF524DC61E84B58D2799ADCF8385C28F19C4B4D7A384

# 四组合与仅 sampler 改变的定位输入 / HLSL / DXBC / raw
Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/raster-diagnostics-v1/
Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/raster-diagnostics-v1/four-way-sampler-isolation.json
  SHA256 9E1CF20AF329795B34AA2A187380B6171E149373A27ED3E0903B9386DE01CC80

# v2：新的明确 mip-point 合同
Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/raster-v2-mip-point/native-floor-raster-audit.json
  SHA256 0A28CFF2A851402787BDEAC33C99127F446235B2213D64BBC5590DFADFF0E135
Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/native-raster-unity-comparison-v2-mip-point.json
  SHA256 F81972B2859ADF88D17B56BCDC6F63729622317D829C28B1D8D8727E7BBF8AF8
```

该结论是原 VS / PS 在明确同状态 native / Unity 环境下的完整材质与原 source BC7 消费验证。原游戏 live texture pixels、live sampler / raster / depth / blend、自由相机、与墙体 / 角色组成后的真实 scene、游戏整帧仍各自未闭合。地板投射影、脚部接触 AO、材质以外的灯光、rim、Bloom、DoF、调色仍按各自来源与渲染阶段独立推进。

后续普通 URP 相机检查确认：原矩阵已经包含负Y，先前再乘投影符号的实验造成20,770分量超限。新的IdentityRows路径不再反射clip/PS/导数/raw行，camera/direct逐bit相同，九MRT对原native在原固定容差内全部通过；旧失败现场完整保留。原authored opaque状态、独立全raw审计、MIP_POINT下CalculateLOD未定义的限制及组合场景边界见 [NativeFloorCameraTransport](NativeFloorCameraTransport.md)。该结果仅限固定捕获basis，不替代自由相机或游戏整帧验收。
