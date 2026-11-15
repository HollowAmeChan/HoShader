# 原 Uber304 后处理消费者独立审计

2026-11-14。审计范围是冻结的 `20261114T101925510Z` 八组消费者结果。审计只读 production shader/core、原程序和既有输入、raw、EXR；没有启动 Unity/GPU，没有修改 source、expected 像素或容差。结果可证明指定路线在冻结输入上的完整图像一致，不能作为完整后处理或角色界面的最终验收。

## 结论与可重读证据

八组保存 EXR 的 **24,687,104 个 RGBA 分量** 独立解码后，均与未修改原 Uber304 DXBC 写出的完整 raw **逐位一致**；RGBA 最大绝对误差为 0，alpha 最大误差为 0，没有非有限数。审计额外重算了历史失败图像的误差及失败分量计数，与原失败报告一致。

| 证据 | 路径 / SHA-256 |
| --- | --- |
| 被审 Unity 正式报告 | `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject/TestResults/NativePostConsumerChecks/20261114T101925510Z/native-post-consumer-checks.json` |
| 独立 CPU 审计 | `D:/ZMD_unpack/work/native_post_consumer_audit_20261114/native-post-consumer-independent-audit-v2.json`；`F188D5E3587C89FFF3B40F5B8CC1455CFAD3B44B1D9EBD6259FE0B17AF0D5CAB` |
| 审计器 | 同目录 `audit_native_post_consumer.py`；成功版本另存 `audit-source-v2-retained.py` |
| harness / source 留存封口 | 同目录 `audit-provenance-seal.json`；`D15FF0E0D4F31F32F6088246E9B43196E25DE632A9A2AC6CBF1BEFE856F91BA5` |
| 冻结 fixture | `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Research/NativePostConsumer_20261114/consumer-fixtures.json`；`FBA25C8C1A88D3AA04C92C3F88060E7FBAD27572467FBCBC71336EA5CA0F260E` |

独立审计共重读 88 个唯一文件，包括原 DXBC、输入/报告、float32 CB 字节、资源、原完整输出、Unity EXR、原 LUT Builder 输入与曲线、原场景 raw 与仅行反转的规范化 raw，以及关键源文件快照。正式 shader SHA 为 `42FE7C35EFA0C96EE42197A0749A151DDB711ED1388AF96FAC48CD6B095D0B0E`，core SHA 为 `8F6686F9787495D73FE2A57833593BE5A2C6F49E06EEB5FE39B981F9F08C808E`；均与成功报告绑定值相同。

| 正式组 | 尺寸 | RGBA 分量 | 独立最大误差 |
| --- | ---: | ---: | ---: |
| orientation-f00 / f10 / f01 / f11 | 各 96×64 | 合计 98,304 | 0，全部逐位一致 |
| source-overview-rest，两个环境候选 | 各 1920×1080 | 合计 16,588,800 | 0，全部逐位一致 |
| portrait-without-visor，两个环境候选 | 各 1000×1000 | 合计 8,000,000 | 0，全部逐位一致 |

这里没有使用 CPU 近似结果替换原 expected。expected 始终是原始程序实际执行的 `R32G32B32A32_Float` 完整输出。

## 原程序、输入和 LUT 链路

原路线为 `HGRP/PostProcessing/UberPost` LOD600、native entry 304、parameter entry 16、`VIGNETTE` 且无 `BLOOM`。PS SHA 为 `66AAC75E9C301C392F8E44C432A0008CDC79AC1167F9D669E4EECF81406B3055`，3052 B；原 VS SHA 为 `A8C084C37EBA0ECC78F26D984A2B8C658F8D743002048C84431807D9DEE0CE4E`，608 B。八组原报告均为 unchanged-original PS/VS、一次 draw、有效 signature 和有限输出。

独立检查不是只相信 fixture 自报的向量：逐个把 fixture 向量转为 float32，与原 input 的物理 CB 行对应，再将完整 CB 序列化 bytes/SHA 与实际 runner 报告相核对。映射为 `b0 row0 ScreenSize`、`b0 row27 ExposureWithMiscParams`；`b1 row1/2 VignetteParams`、`row4 VignetteColor`、`row7 Lut_Params`、`row26/27/28 SplitScreenZoomParams`。原 VS `b0 row0.yz` 的 clip flips 与 fixture 两个 flips 一致。纹理 `t0 InputTexture` / `t1 LogLut2D` 的格式、尺寸、row pitch、字节和 SHA 均与原报告一致。

两份 1024×32 FP16 LUT 分别是 `CharInfo_Env` 与 `Env_Migrated_CharInfo_Volume` 候选的 **原完整 LutBuilder2D 程序输出**。原 builder PS SHA 为 `BD2E9F585CE82616768C50934102969CF82966EEA6826E15DAA2A5CA2BD521EE`，原 VS SHA 为 `51C3C79975DAEA42913CBAD2AF387DEEBEDD45A823768EEF8C1FA816F6591C37`。独立读回核对了 source closure 中 16 个活跃 CB 行以及 8 张 R16 曲线的真实 half 字节。两份 LUT 互相最大差为 `.5244140625`，不是一张占位 identity LUT；其来源也没有用解析 ACES 曲线替代。builder 未使用的 c0/c1 在实验中明确置零，原未知 padding bytes 未被声称已恢复。

两份候选都使用已恢复 source 配置；**实时 active environment winner 没有观察到**。原场景输入是早先冻结的本地 UPM 材质与 URP shadow adapter 输出，已核对原 Unity raw 到 top-left raw 仅作逐位行反转；这些输入不是原游戏像素，也不是随后更新的预览场景。

## 源码与输出域审查

对 `Runtime/Shaders/EndfieldNativePostCore.hlsl`、`EndfieldNativePost.shader` 与原 304 精确符号源码逐项核对，保留了：

- split side 条件、对应变换及出界时黑色/alpha1 返回。
- 原 vignette 的半径、aspect/shape、power 和颜色乘法；exposure 与 LUT 贡献按原顺序作用。
- 原 log 变换、clamp、blue slice floor、32³ strip LUT 的相邻两次采样及 slice 插值。
- 原分段 encoded-sRGB 输出、三个不同频率的 source dither、`min(input alpha,1)`。
- 原 bottom-left fullscreen triangle、clip-position flips，以及独立的原 UV `(x,1-y)`；没有用数学等价的 top-left triangle 或插值后 UV flip 取代。

core 中所有十进制浮点系数还自动核对了 float32 位值均来自原精确源码。Shader 输出域是 **已经编码的 sRGB 数值，含原 dither**。测试使用 linear input / linear LUT、非 sRGB float render target，没有额外输出编码；不能把该返回值直接当线性 scene RGB 再交给一次 sRGB 编码。

EXR 证据采用明确固定的文件存储转换：CPU 读出 Unity `EncodeToEXR(OutputAsFloat)` 的未压缩 FLOAT scanline 后，统一反转行，恢复测试原始 read-back 行次序。所有正式及历史失败图像使用同一种转换；没有逐案例挑选 UV、颜色、曝光或对齐来拟合 oracle。独立审计同时记录未经行反转的差异；实际色值在固定转换后逐位相同。该转换只处理 EXR 存储行次序，不改变 production shader UV。

## 失败记录与诊断边界

`20261114T101511439Z` 的首次有效渲染失败及 `first-effective-failure-source` 仍在：f00/f01/f11 原本就是 0；f10 的 49 个失败分量最大差 `.0013725757598876953`，对应一个 dither 周期。四张大图分别有 23,026 / 23,015 / 27,165 / 27,155 个失败分量，最大差约 `.00142908` / `.00143194` / `.00141329` / `.00141549`。独立解码旧 EXR 后重新计算，均复现报告计数与误差。

修复只恢复了原 fullscreen triangle/clip-flip 表达；两份报告使用相同 fixture、core、原 expected 与固定 `2e-5 + 2e-5*abs(expected)` 容差。最终八组恰为 0，不是阈值被调宽。更早 `20261114T101114985Z` 的 sampler 重复定义编译失败报告也保留，三个 draw 计数均为 0，不能计入任何渲染通过。

冻结成功报告还有 1 次 SV_Position transport 和 1 次 double-encoding negative，报告后者最大差 `.28483957052230837`，源码要求大于 `.03` 才接受反例有效。但这一次 harness 将两张诊断图 `out _` 丢弃，因此它们在本次独立审计中只能完成源码和报告复核，**不能从已存图像独立重算该数值**。随后 canonical harness 已新增保存 `transport-sv-position.exr` 与 `negative-double-encoding.exr`，等待下一次实际执行后才能关闭这个证据保留缺口。

成功报告绑定了 shader/core SHA，没有绑定 C# harness SHA。独立审计已冻结执行时的 Unity `Assets/Editor` 副本；它与首次有效失败保存的 harness 逐字节相同。审计进行时 canonical harness 增加上述两处诊断图保存，尚未部署；这两份不同版本均独立留存。最初独立 audit v1 因不必要的当前镜像相等检查捕获了并发差异，失败报告与源脚本也保留；这不是 shader 像素失败。

## 不能外推的范围

本次冻结八组只测试 `exposure=(1,0,0,0)`、`Lut_Params=(1/1024,1/32,31,1)`、identity split transforms、`split0.w=-1`、`VignetteParams1.w=0` 与 `VignetteParams2.w=0`。它们覆盖四种 clip flips、启用/关闭 vignette 和两份 source LUT，但没有完整覆盖 split 分隔线/越界、非默认 exposure/aspect/shape、任意 LUT 大小、alpha>1 或负值等参数矩阵。

该消费者没有恢复 live auto exposure、Bloom producer、live 环境竞争/混合、LUT 重新生成调度和完整后处理 render graph，也没有接入默认角色预览。本次只验收 **冻结输入下的原 LUT 消费及编码路线**；完整渲染材质、最新预览场景、同帧游戏参考与动画外观仍须各自验证。

## 第二轮冻结输入与诊断图独立复核

2026-11-14 追加审计 `20261114T104715559Z`，保留上文第一轮全部结果和历史限制。该轮仍为 8 次正式比较、1 次坐标 transport 和 1 次 double-encoding negative；这一次两张诊断 EXR 均已实际保存并独立解码。没有重新执行 Unity/GPU，没有调整 fixture、原 expected 或比较容差。

| 第二轮证据 | 路径 / SHA-256 |
| --- | --- |
| Unity 正式报告 | `Tests~/ZMD_URP/UnityProject/TestResults/NativePostConsumerChecks/20261114T104715559Z/native-post-consumer-checks.json`；`CBB8B7F13649FDCC2D4E94127AE18BE8F650047BD3856735B696528D479A9BE3` |
| fixture | `Tests~/ZMD_URP/Research/NativePostConsumerCurrent_20261114/consumer-fixtures.json`；`E7991B6D568FAE58C216669FE520E97E0DBBF3D10273DD78AAC752E274FCE7CC` |
| 独立 CPU 审计 | `D:/ZMD_unpack/work/native_post_consumer_audit_20261114/native-post-consumer-current-independent-audit-v3.json`；`ED7FFBA932FE44E665E24C83C3A76211F207DC4FDB7F318B6CD25BA4A689DD84` |
| 审计器及源快照 | 同目录 `audit_current_native_post_consumer.py`、`SourceSnapshots-v3-current/`；只复用已留存 v2 的严格 EXR 文件解码器 |
| transport EXR | 正式报告同目录 `transport-sv-position.exr`；`A67EC6D021CBBD3849945B4E71F9C7B2B85A33CDA7AD3AB1A1320D9C2605A2D0` |
| negative EXR | 正式报告同目录 `negative-double-encoding.exr`；`B366BDCD6D1D8BE055B46ED49F12911961478A22678D7401A1920AF51A5DDD1A` |

第二轮重读 79 个唯一文件，独立核对原程序、输入、资源、float32 CB 字节与原完整输出，以及两份 LUT 原 builder 的 16 个活跃 CB 行和 8 张曲线真实 half 字节。8 张正式 EXR 的 **24,687,104 个 RGBA 分量** 在同一固定 EXR 存储行转换后再次全部逐位相同，最大 RGB/alpha 误差均为 0。两份 LUT 的最大候选差仍为 `.5244140625`，没有选择一个未经观察的实时胜者。

`transport-sv-position.exr` 的 17×13、共 **884 个分量** 独立与完整网格 `(x+0.5,y+0.5,1,1)` 逐位比较通过，重新确认 readback 行方向。`negative-double-encoding.exr` 与正式 `orientation-f00` 的 **18,432 个 RGB 分量** 逐一比较，全部与正式值不同，最大差为 `.28483957052230835`（与 JSON 报告的同一浮点值一致），其中 15,360 个分量大于 `.03`；alpha 逐位保留。因此上文第一轮所述的“诊断图未保存、只能复核自报数值”缺口在第二轮关闭；第一轮事实没有被追溯改写。

本轮 canonical 与 Unity `Assets/Editor` harness 已逐字节相同，并与生成的 transport shader 一同留存源快照。正式报告仍只绑定 production shader/core SHA，没有新增执行时 C# harness SHA 绑定；本次快照是独立审计时读到的版本。

新的两张线性场景输入来自 `NativePostInput/WholePsCurrent-20261114-v1/linear-inputs.json`（`6C639533AB5B40FC2D35559502AD0D65A7663CA7650C21BF70726CB38F186E5C`），记录捕获时段为 **2026-11-14 10:46:51–10:47:01 UTC**。独立审计再次证明源 Unity raw 到原程序所读 top-left raw 只是逐位行反转，所有场景像素有限、URP post processing 关闭。这是该时刻冻结的本地 UPM 材质与 URP shadow adapter 输出，替换了第一轮的大图输入；线性输入报告本身没有绑定 19 份材质源码 SHA，不能外推为随后源码或最新场景已获同一验证，更不能称为原游戏画面。

第二轮没有扩大参数分支覆盖：曝光仍为受控 1，Bloom 关闭，环境 winner 未观察，split/shape/alpha 等未覆盖范围仍依上文。结论仍限于指定冻结输入的原后处理消费者及输出编码路线。
