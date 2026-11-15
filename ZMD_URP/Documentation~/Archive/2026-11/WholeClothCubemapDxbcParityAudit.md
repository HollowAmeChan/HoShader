# Cloth 原始 Cubemap 消费端完整 PS 对照

更新：2026-11-14。结论范围：**选定 Cloth01 原始完整 DXBC，在受控干态输入、原始静态 sampler 合同以及非零 cubemap 下，生产材质消费端通过 34/34 对照；独立 Unity/native cubemap 采样通过 72/72。** 本轮没有修改生产 shader。

这是一份新增证据，不重写 `WholeClothDxbcParityAudit.md`、既有 232 项历史报告、旧 runner 快照或它们的黑 cubemap 限制。它也不是完整角色界面场景、动画、原模型 VS、运行时输入生成或游戏帧验收。

## 1. 精确原程序与资源

| 项目 | 绑定事实 |
| --- | --- |
| 材质 / shader | `M_actor_endminf_cloth_01` / `HGRP/CharacterNPR` |
| 原程序 | native entry **666**，parameter entry **113**，LOD600，ForwardLit pass0 |
| 原始完整 PS | 65,100 bytes；SHA-256 `9F3E5A0EF3E820E863D2C0571CD8B6FACC3E02C3433C4EE15364C0058DA33EC2` |
| 参数 blob | SHA-256 `F86A524FF167381CF56960E1BB7DDF668DE47B00E211157C28A6BF6CACC7E2D1` |
| `_CharMaxCubemap` | descriptorType2，packedBinding4279500546，packedInfo66815；选定 PS **t19**、cube 维度 |
| 原始 cubemap | `T_hdri_reflection_char_01`；CAB `CAB-4616e0962ecbba74212bec5736d752e9`，PathID `-8084913603968714749` |
| 原始 payload | **128² × 6 faces × 8 authored mips**；线性 BC6H unsigned；131,232 bytes；SHA-256 `898FF663C8D447456666612E55697F7AECDE13C03B19B74F9DF5B73735E2C9DF` |

程序链接来自 `D:/ZMD_unpack/work/secondary_specular_validation/selected-character-program-links.json` 及其完整审计 `character-program-links.json`，按 **shader 名 + parameter entry** 选择；entry 编号本身不是全局唯一键。

原始 PS 的 DXBC 只有 ISGN、OSGN、SHEX，没有 RDEF。这里的 descriptor、sampler 与参数关联来自精确序列化数据及恢复后的符号源码，不宣称做了不存在的 RDEF reflection。

原始 payload 清单位于 `D:/ZMD_unpack/work/cp_palette_recovery/charmax_cubemap/cubemap_payloads.json`。逐一核对了 48 个 face/mip 的范围、字节数、SHA、rowPitch、slicePitch。BC6H 的 pitch 按 4×4 block 计算；末级仍至少一个 block。Unity 保存的原资源 `_typelessdata` 与全部原始 payload 字节一致。原包 classID89 的内部 dimension2 与当前 Unity 资产 dimension4 属于不同序列化约定，不能直接当成同一个枚举比较。

## 2. 本轮先修正的是对照条件

### 2.1 选定程序的静态 sampler 闭环

原始序列化文件：

`D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/HGRP_CharacterNPR/serialized_shader.json`

SHA-256：`EF23B0194E088A665FF97CD19F3A2FB5180653985F071EBFB3C4CFB6A9564697`。

精确路径如下，而不是从别的 pass 或 variant 抽取相似字段：

1. `m_SubShaders[0].m_Passes[0].progVertex.m_PlayerSubPrograms[3][144].m_BlobIndex == 666`。
2. 同位置 `m_ParameterBlobIndices[3][144] == 113`。
3. 该 program 的 `m_CommonParameters.m_Samplers` 为 `{85, bindPoint218103813}`、`{1, bindPoint218103812}`、`{341, bindPoint218103814}`。
4. 这些编码 bindPoint 的 descriptor index 分别是 **5 / 4 / 6**，不能误叫作 PS sampler5 / 4 / 6。parameter113 的精确 descriptor 再将它们关联到 PS **s0 / s1 / s2**。

| PS slot | 原 descriptor | 原静态整数 | 本轮明确 native 状态 |
| --- | --- | --- | --- |
| s0 | `s_linear_clamp_sampler`，index5 | **85 / 0x55** | `MinMagLinearMipPointClamp` |
| s1 | `s_linear_repeat_sampler`，index4 | **1 / 0x01** | `MinMagLinearMipPointRepeat` |
| s2 | `s_linear_clamp_compare_sampler`，index6 | **341 / 0x155** | 保留既有 `ComparisonClampLessEqual` 干态 fixture；本轮不新增阴影比较覆盖 |

parameter113 自身同时列出未绑定的 `s_trilinear_clamp_sampler`（packedInfo 0x10056）和实际 s0 的 `s_linear_clamp_sampler`（0x10055），清楚区分 bilinear 与 trilinear。

额外使用 **stock Unity 6000.3.15f1、`-nographics`** 构建独立测试 bundle。测试 shader 显式声明并使用 PointClamp / LinearClamp / TrilinearClamp，UnityPy 从编译产物读回 84 / 85 / 86；bundle SHA 为 `26E7A55673DABF0CFED35A6A53BB372A87434B4D5232EB304F0527943E99571A`。再结合独立 GPU 观测：Unity inline LinearClamp 在 coded cube 的 LOD2.5 返回 mip3 值 `(0.21875, 0.625, 0.6875, 1)`。它不是 mip2/3 的线性均值 `(0.203125, 0.5625, 0.65625, 1)`。

因此，选定原始 sampler85 对应 **min/mag linear、mip point、clamp**。cubemap 资产自己的 filterMode2 不能覆盖显式 s0。这个结论来自选定程序的静态资源事实、独立 Unity 编译序列化和采样观测；仍不声称该 variant 在某一实际游戏帧被选中。

完整闭环：

`D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/source-sampler-contract.json`

SHA-256：`18B881A1EA7043DFC00EB2792FF442A33B2FD65AE85E2B5BE282827082BC8101`。同目录 `audit_source_sampler_contract.py` 可重新只读核对其全部来源。

### 2.2 保留 v1 / v2 的失败，不归为生产 bug

旧 native runner 的历史名字 `LinearClamp` / `LinearRepeat` 实际建立的是 **MinMagMipLinear**。原有单 mip 2D 控制资源和黑 cube 不会暴露这一区别；非零多 mip cube 会暴露。

| 阶段 | 条件与观测 | 判定 |
| --- | --- | --- |
| v1 | native 使用历史 trilinear alias；Unity probe 使用 inline LinearClamp。在 coded face0、LOD2.5 首次失败，误差 **0.0625** | 精确定位 mip 选择差异；保留失败报告 |
| v2 | 仅 probe 改成显式 TrilinearClamp，以核对 native 所选控制条件。72/72 direct 误差0；生产仍使用正确的 core `sampler_LinearClamp`，完整 PS **21/34** 通过，13 个绑定分数 LOD case 失败，最大0.004105120897293091 | 不同控制 sampler 条件造成的差异，**不是生产 shader bug** |
| v3，本次正式范围 | 从原静态 sampler 恢复 s0/s1 的 mip-point 合同；probe 使用生产同款 core `sampler_LinearClamp`。native 与 Unity 都使用明确的新合同 | 72/72 direct + 34/34 完整 PS 通过 |

v1 / v2 的目录、输入、原始 expected、raw 输出和报告均未覆盖。旧 native aliases 的行为也没有更改。共享 runner 只新增名称明确的状态与实际 D3D11 sampler description 记录。v3 使用新隔离 build、新输入和新原始 PS 输出，不把旧 expected 改到“通过”。v2 摘要位于 `D:/ZMD_unpack/work/cloth_cube_contract_20261114/v2-controlled-sampler-readback.json`，其中明确 `productionBugClaim=false`。

## 3. 新增 runner 能力与边界

### Native

`D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/Program.cs` 新增单独的 Cubemaps 输入：immutable Texture2D、arraySize6、mipLevels8、TextureCube 标志与**显式 TextureCube SRV**。48 个 initial-data 索引为 `mip + face * 8`；输入要求完整线性 Float RGBA32 或 BC6H_Uf16、唯一有效资源 slot、完整 payload SHA 和全部 slice SHA/pitch/range。

`--capabilities` / `--validate` 在设备创建前返回；未知 capability、错误 cube 与错误 sampler schema 都提前拒绝。实际 GPU report 记录读取到的资源描述、SRV 描述和 sampler `Description.Filter`。资源 SHA 代表源上传字节，**不冒称 GPU 显存逐字节读回**。

新 build 只位于 `D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/runner-build/`。旧二进制不覆盖。preflight 重验整个 12 文件 build 闭包，而非只检查可能不变的 .NET apphost EXE；本次 managed DLL SHA 为 `CDE740908B0DE7F5AF19F02204A9A087DF5FC13CB7D7C6F9E773D3D876B33ADE`。

### Unity

测试 runner 为 `Tests~/ZMD_URP/Editor/EndfieldNativeBodyReplayChecks.cs`，本轮执行的 canonical、Assets 副本和冻结源 SHA 均为：

`0B8C176E7D1A1ED1B48E4C17196056D61F1B5BB5FEB9B5777846FD713B4C5DC9`。

测试创建类型明确、线性的 Cubemap，逐 slice 上传原始 bytes，`Apply(false,false)`，不生成 mip；再读回并核对全部 **48 个 CPU 存储 slice**。这个 CPU 检查与下面的独立 GPU 采样记录分别统计。

72 个 direct probe 先核对 native 输入/报告/raw SHA、HLSL 的 t19/s0、显式方向/LOD、native 实际 sampler 描述及 cube 上传 slice，再在 Unity GPU 上采样。全部通过后才允许有 cube 的完整 PS case。每个完整 PS row 重置 `_EndfieldCharacterCubemapValid`，无 cube row 不能继承前一个绑定。

Cloth01 的物理 cube slot 为 t19；runner 预留了显式 emission-mapped Cloth04 的 t20 识别，但**本轮没有覆盖 Cloth04 非零 cube + emission 组合**。

## 4. 原生 140 次执行与 Unity 106 个比较 fixture

原生原始/控制执行分解，不能把 source cuts 算成原始完整 PS：

| 类型 | 数量 | 证明用途 |
| --- | ---: | --- |
| 完整、未改原始 Cloth01 PS | **34** | 17 对 cube bound/unbound 最终 RGBA oracle |
| 原始源码 query 前缀控制 cut | **17** | 实际 cube 采样 RGBA、方向及显式 mip |
| 原始源码 main 前缀控制 cut | **17** | 原 main RGB/Y/S、曝光、diffuse alpha 因子及省略 S 的误差 |
| 独立 cube SampleLevel 控制 | **72** | 六面、LOD 与真实 BC6H 传输/采样校准 |
| 合计 | **140 draws / 208 raw MRTs** | 全部保留独立输入、报告、raw 及编译身份 |

direct 72 = constant12 + face/mip-coded36 + authored BC6H24。三组分别覆盖六个轴向：

- constant：LOD0、7；
- coded：LOD−2、0、2.5、5、7、9；
- authored：LOD0、2.5、5、7。

这些方向/LOD 不是“每个 face 的每个 integer mip 都被 GPU 独立采样”，更不是 GPU 显存全 payload 哈希。所有 48 slice 的上传来源与 CPU 存储核对、以及已列出的 GPU 覆盖各自保留边界。

17 对完整 PS 输入除 cube binding、label、output 外完全相同，覆盖：

| 变量 | case |
| --- | --- |
| 常量 cube | identity、yaw90 |
| face/mip-coded cube | identity、yaw90/180/270、非单位 yaw `(0.6,1.4)` |
| 粗糙度 | coded0.25 / 1；authored0.25 |
| 原始 BC6H | identity、yaw90、粗糙度0.25 |
| CP0.w | 0、1.8；基准0.9 |
| 曝光 | Exposure.y0.35 |
| 组合与次序 | diffuse alpha0 + premultiply；HDR main |

历史黑 cube 基准的 CP16.xy 为 `(0,0)`；本轮显式 identity 为 `(0,1)`，不是把历史零值当作 identity。原始 CP16.xy 已经是旋转系数，非单位 case 不归一化。原显式 mip 使用 `1.2 * log2(max(roughness, 0.001)) + 5`，mip 边界由 sampler 处理。

17 个 bound/unbound 差值中 16 个可观察到非零 cube 贡献；CP0.w0 对的差值严格为0。原始 IBL 位于 main S 之后、曝光之前，不随 diffuse alpha premultiply 消失。source-main cut 独立决定是否需要省略 S 负对照，不能用 post-main cube 导致的 final RGB 亮度反推 S 激活。

## 5. 结果与独立 CPU 读回

| 检查 | 结果 |
| --- | --- |
| CPU schema | 140 个合法输入通过；16 个错误输入全部拒绝；创建 GPU 数0 |
| 原生矩阵 | 140/140，全部 finite、uniform，208 个 raw target 逐一核对 |
| Unity direct cube GPU 对照 | **72/72，最大绝对误差0** |
| Unity 完整 PS RGBA | **34/34，最大绝对误差1.1920928955078125e−7** |
| 容差 | 保持 `2e-5 + 2e-5 * max(abs(expectedRGBA))` |
| raw varying 四路 GPU 校准 | 34/34，最大误差0 |
| 原生产 vertex 的额外交叉检查 | 34/34 |
| 必需的 main-S omission mutant | 2/2 被严格拒绝，拒绝门槛仍为 `max(0.001, tolerance * 100)` |
| Unity cube source uploads | 89 次（72 probe + 17 bound row），每次48 source slices |
| 测试当时生产源码快照 | 21 文件；哈希与执行报告一致 |

Unity 的 72 + 34 是比较 fixture 数，**不是把 facing、raw varying、原 vertex、normal diagnostic 和 mutant 等辅助 draws 隐去后声称的总 GPU draw 数**。

核心工件：

| 工件 | 路径 / SHA-256 |
| --- | --- |
| 新计划 | `D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/cube-contract-plan.json`；`3CBAF4FAEBBDF9BF77357E7213A5820276CDEF3E0CFD8FD3242D04EC4DA107FA` |
| 原生完整报告 | 同目录 `original-gpu-v1/cloth-cube-results.json`；`693646F1DF5B1DBCBB477F856BCD228F2A0B525DA6B68B4DC48581FE515EC9C3` |
| consumer manifest | 同目录 `original-gpu-v1/cloth-cube-consumer-fixtures.json`；`426FEB37D1E14A853F5F16BD37178549A229BA39C1674FE81D2948F3CD273AF4` |
| Unity 完整报告 | `Tests~/ZMD_URP/UnityProject/TestResults/NativeMaterialReplayChecks/20261114T104500006Z/native-material-replay-checks.json`；`3956F425BDC54DD9433C8C50515C064EF35F4875AEA2BA71FD3F9E618A28E5F2` |
| 独立 CPU 读回 | `Tests~/ZMD_URP/Research/WholeClothCubemapEvidenceReadback_20261114.json`；`6B0DE7313BF9C3F81B441C4C1952A9491E238129DA94BB419C61F1D7C67BF3C6` |

可重复的独立审计脚本为 `Tests~/ZMD_URP/Research/audit_cloth_cubemap_document_evidence_20261114.py`。它不启动 Unity、shader compiler 或 GPU；重新核对 157 个 plan 文件引用、10 个 sampler 闭环文件、全部140输入/报告、208 raw targets、shader/CB/resource 身份、123 次原生 cube 上传、bound/unbound 配对、main-S 门控、72/34 Unity 对照、89 次 Unity source slice 上传和21个生产源码快照。

原始资源、DXBC、完整解包文件和大型测试产物都留在隔离/忽略目录；UPM 内不加入原游戏二进制资产。本次 HoShader 改动只涉及测试 runner、新审计脚本/结果和本文档，生产 shader 未改动。

## 6. 仍未由本轮证明的内容

- 选定程序之外的 variant、Cloth04 非零 IBL + emission、weather/rain/snow/clearcoat/iridescent mode。
- 原场景中 CP、灯光、exposure、环境强度、cube yaw 等实时 producer 的逐帧同值。
- Body / Face / Hair / Iris 等其他材质的独立 mip、sampler 和真实多 mip 2D 贴图覆盖；历史单 mip fixture 不能替代这些测试。
- 原模型 VS、骨骼、蒙皮、动画以及最终角色界面构图/阴影/post 的完整游戏帧对照。

本轮补上的是此前黑 cube 无法证明的非零原始 character-cubemap 消费端，并在此过程中纠正对照程序的采样条件。最终角色预览仍应按这些剩余边界继续推进，不能据此仓促验收。

## 7. 冻结位置与重跑入口

旧 232 的输入 manifest 不改动：

- 83 项：`Tests~/ZMD_URP/Research/WholePsSnapshot_20261114/original-vertex-fixtures.json`；历史执行报告 `Tests~/ZMD_URP/UnityProject/TestResults/NativeMaterialReplayChecks/20261114T093936670Z/native-material-replay-checks.json`。
- 149 项：`Tests~/ZMD_URP/Research/WholePsSnapshot_20261114/raw-varying-fixtures.json`；历史执行报告 `Tests~/ZMD_URP/UnityProject/TestResults/NativeMaterialReplayChecks/20261114T094142716Z/native-material-replay-checks.json`。
- 它们的 runner：`Tests~/ZMD_URP/Research/WholePsSnapshot_20261114/native-material-runner-2B54E4E7F5098BA501C91F35C3C49DF725775A8F9C7C8F6B5C7D324846328FB4.cs.txt`。
- 旧 native runner：同目录 `native-dxbc-runner-FCD790AC1C467DF39696773BFF9BFE0039A573EBB68B64E52173AC5D4349AD32.cs.txt`。

本次 v3 的 frozen Unity runner 为 `D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/unity-consumer-runner-0B8C176E.cs.txt`；native build 源为同目录 `runner-src/Program.cs`。共享 native 源以**仅包含 Program.cs 的窄提交 `c21f4d08e50776c210d3df50d9f3068c6e2cbea5`** 保存，不包括 ModelExporter 或其他 post 脚本。其源文件 SHA 为 `0181AF7A7D9E19F5969F4867EB45AD4A7BD8F949B9E0DBBE07FAAD6A8D604299`。

仅在获得 GPU/Unity 独占窗口后执行下面的 GPU 命令。`--preflight-only` 与独立审计可单独运行，均不创建 GPU 设备：

```powershell
python D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/run_cube_matrix.py --preflight-only
python D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/run_cube_matrix.py --run-gpu --output D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/original-gpu-repeat-01
```

`--output` 必须是新的子目录，重跑时改名；不要覆盖上面已留存的原生 v1/v2/v3 证据。新输出生成新的 consumer manifest 后，部署 canonical 测试脚本并调用异步测试入口；不要附加会提前退出的 `-quit`：

```powershell
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.15f1/Editor/Unity.exe'
$project = 'D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject'
Copy-Item 'D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Editor/EndfieldNativeBodyReplayChecks.cs' "$project/Assets/Editor/EndfieldNativeBodyReplayChecks.cs" -Force
$fixture = 'D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/original-gpu-repeat-01/cloth-cube-consumer-fixtures.json'
$process = Start-Process -FilePath $unity -WindowStyle Hidden -Wait -PassThru -ArgumentList @(
  '-batchmode', '-force-d3d11', '-projectPath', $project,
  '-executeMethod', 'HoShader.ZMD.Tests.EndfieldNativeBodyReplayChecks.Run',
  '-endfieldNativeBodyManifest', $fixture,
  '-logFile', 'D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/unity-cube-repeat-01.log'
)
if ($process.ExitCode -ne 0) { throw "Unity comparison failed: $($process.ExitCode)" }
```

本次新 runner 对旧 83 + 149 的重新执行是**后续统一调度的回归项**，不是本文所述 v3 的既成结果。它们可用同一个入口分别传入上面的两个 frozen manifest；必须保留新时间戳报告，不覆盖历史 232 报告。新跑完前不把“旧 runner 的 232 PASS”说成“当前 runner 的 232 回归 PASS”。

只读核对本次已留存 v3：

```powershell
python D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Research/audit_cloth_cubemap_document_evidence_20261114.py
```
