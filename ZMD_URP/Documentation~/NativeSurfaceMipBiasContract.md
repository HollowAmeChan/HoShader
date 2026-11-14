# 原生表面 mip-bias 输入与多 mip 验证

2026-11-15。本次只处理已选原角色 PS 的表面 `SampleBias` 与 Hair/HairT LineMap 的无 bias `Sample` 合同。新增独立输入和新的多 mip GPU 探针；没有改旧 whole-PS fixture 的 expected，没有修改纹理 filter/mip/颜色空间，也没有把此项当作完整图像验收。

## 证据与输入边界

历史 [Native2DSamplerAudit.md](Native2DSamplerAudit.md) 已核对原程序：Base、Bump/SplitNormal、Packed、Emission、Emotion、Highlight、Face CMM 和 Iris MatCap 的对应读取使用原 `_GlobalMipBias`；Hair/HairT LineMap 使用 `Sample`，不带该 bias。SDF、RD、RS 和 skin LUT 的已选读取是固定 LOD0。

后续 live 捕获现在提供真实值 **-1**，不再以 URP 默认值推断原游戏。例：014649/event78，原 `ShaderVariablesGlobal_raw[26].x`，PS b1，float32=-1，uint32=3212836864，窗口 SHA256 `E03EDCD73C116002CD33FD412F1C2794CDA3A797534B964A96869DE56856FE9D`。语义证据位于本机忽略目录：

```text
D:/ZMD_unpack/work/live_capture_20261114/character-cb-semantics-20261115-final/character-cb-semantics.json
```

URP 自己的 `_GlobalMipBias` 属于缩放/TAA 的采样合同。它可以和原游戏的值同时不同，不能把捕获的 -1 写回 URP 全局来混用两者。

## 最小实现

`EndfieldNativeSampling.hlsl` 新增 `_EndfieldNativeMipBias=(enabled,bias,0,0)`，位于材质 CBUFFER 外；未改现有材质布局或 Properties。默认零值禁用原生覆盖。

后续实际预览接入增加独立的 `_EndfieldNativeSurfaceSampling=(enabled,bias,0,0)` renderer/index MPB：由 `EndfieldIlluminationProfile.nativeSurfaceMipBiasEnabled/nativeSurfaceMipBias/nativeSurfaceMipBiasEvidence` 管理，默认关闭。选择顺序为显式 actor profile → camera API → URP；兼容材质始终使用 URP。独立名称保证 profile 关闭时不会以一个零 MPB 把有效 camera API 遮住。Publisher 对无效来源/非有限值、opt-out、target移除和禁用均清零，并保留其它 MPB 属性。

- 原生专属 `SampleBias` 查询使用 `PLATFORM_SAMPLE_TEXTURE2D_BIAS`，启用覆盖时直接传原生 bias；禁用时回退 URP `_GlobalMipBias.x`。没有用 URP `SAMPLE_TEXTURE2D_BIAS` 再叠加一次 URP bias。
- 共用的 Base/Packed/Emission 查询额外检查 `_NativeIllumination`、`_SkinNative`、`_HairNative`、`_EyeNative`。原生 uniform 分支使用 Core 已声明的静态 `sampler_LinearRepeat`；普通兼容材质保留传入的资产 sampler 和 URP 值，即使同相机有其他原生材质启用覆盖。
- 原生 Hair/HairT LineMap 改为 `PLATFORM_SAMPLE_TEXTURE2D`。它保留隐式像素导数，忽略原生与 URP 两种 bias；没有改成 LOD0。
- 固定 LOD0 的 SDF/RD/RS/LUT、screen/depth/shadow、outline、兼容专属分支和已选 variant 未读取的 Stroke 均未顺手重写。
- 原生 Bump、Hair SplitNormal、Emotion、Highlight 也明确使用同一个 `sampler_LinearRepeat`，LineMap 使用该 sampler 的无 bias `Sample`。共 7 个带 bias 的 Repeat 读取和 1 个无 bias 的 LineMap；CMM 和两处 MatCap 保留原显式 `sampler_LinearClamp`。静态 Repeat 不受资产自身 Trilinear/Wrap/Aniso 或 ForceEnable 质量策略覆盖；没有全局修改生产工程质量设置、贴图 filter、贴图 anisotropy 或贴图 mip bias。

`EndfieldExternalInputs` 提供相机作用域 API：

```csharp
// 当前相机没有原生输入时，确保清除；Clear(...) 也调用这个复位。
EndfieldExternalInputs.ClearNativeSurfaceMipBias(command);

// 仅当当前相机明确使用已验证原生输入时，在 Clear 之后发布。
EndfieldExternalInputs.BindNativeSurfaceMipBias(command, -1.0f);
```

`BindNativeSurfaceMipBias` 拒绝 NaN/Infinity，保留有限输入原值，不写 `_GlobalMipBias` 或 `texture.mipMapBias`。调用者必须按相机发布和清除；预览发布由主线程整合，本次未改 `EndfieldPreviewBuilder` 或 `EndfieldOriginalMaterials`。

## 新 GPU 探针

入口：`HoShader.ZMD.Tests.EndfieldNativeMipBiasGpuChecks.Run`。

源：`Tests~/ZMD_URP/Editor/EndfieldNativeMipBiasGpuChecks.cs`。运行前把该脚本同步到隔离工程的 `Assets/Editor/`。必须使用真实图形设备，不加 `-nographics`；输出目录必须是全新不存在的目录：

```text
-executeMethod HoShader.ZMD.Tests.EndfieldNativeMipBiasGpuChecks.Run
-endfieldNativeMipBiasOutput <new-absolute-output-directory>
```

探针直接 include 当前 production `EndfieldInput.hlsl` / `EndfieldLighting.hlsl`，使用新的采样 helper，并实际调用 production `EndfieldNativeHairSetup`、`EndfieldNativeSkinCmm`、`EndfieldNativeSkinHighlight`。它不复制这些函数的采样公式作为被测对象。

新合成纹理为 64²、完整 7 级 RGBAFloat authored mip，不由 Unity 重生成。每级 R 有不同精确 tag，G 是空间梯度，B 是空间交替图案；所有行沿 Y 相同，以避免平台 RT/Y 方向约定污染本次 mip 合同。UV 沿 X 变化并跨越 0–1，采样保留真实隐式导数。两个对照纹理的全部 mip payload SHA256 必须相等，只有 Bilinear 与 Trilinear 的过滤设置不同。

| case | 原生材质 | 覆盖 | native bias | URP bias | 隐式 LOD |
|---|---|---|---:|---:|---:|
| native-default-follows-urp | 是 | 关 | 未发布 | +0.5 | 2.25 |
| captured-minus-one | 是 | 开 | -1 | +0.75 | 2.25 |
| positive-native-bias | 是 | 开 | +0.5 | -1 | 2.25 |
| different-implicit-derivative | 是 | 开 | -1 | +1 | 3.25 |
| compatibility-material | 否 | 开 | -1 | +0.5 | 2.25 |

每 case 10 次 draw：共享 Base、原 CMM clamp、原 Highlight、真实 HairLine、错误三线性、错误 HairLine 加 bias、URP 默认控制、直接无 bias Sample 控制、共享 Packed、导数/两种 bias 读回。共 **50 draw、200 个预先冻结的像素观测**。

Disable baseline 之后新增 **ForceEnable 的第二组 50 draw/200 个观测**，使用同一组 UV、mip 像素和偏置。152 条静态 sampler / 诊断观测必须在原容差内与已通过物理模型的 baseline 相等；48 条资产 sampler 对照（错误三线性、URP、兼容 Base/Packed）必须在精确红色 mip tag 上变化超过 0.01。兼容 Base/Packed 还必须与 ForceEnable 下的 URP 控制相等。ForceEnable 下的各向异性结果不冒充可用普通三线性公式预测。第二组关系由首个 draw 前独立写入 `native-mip-bias-quality-contract.json` 固定，不更改既有 baseline fixture 的公式、坐标或容差。

预期由独立 CPU bilinear + mip-point 参考计算，在首个 GPU draw 前写入 `native-mip-bias-fixtures.json` 并记录 SHA256。过滤 RGBA 容差预声明为 0.004；正确 mip 的精确 R tag 另以 1e-5 限制，错误三线性控制的插值 tag 容差为 0.001，导数/全局值容差为 0.0005。错误三线性与错误 Hair bias 必须和正确 mip-point/无 bias 参考至少分离 0.01，不能靠提高容差把负例当成生产结果。

额外检查包括：原生 API 不改 URP 全局、Clear 恢复禁用状态、NaN 输入被拒绝、所有像素都被写入且有限、无异步 shader 编译、完整原生 HairLine 与直接无 bias 控制相等、Disable baseline 的默认回退与非原生材质分别和 URP 控制相等。负控制分离布尔值必须同时满足自身物理模型，不能因采样器失效而误报成功。探针保存每次 RGBA32F 读回、生产源 SHA256、生成 shader 和冻结 fixture；退出前恢复旧全局值和旧 `QualitySettings.anisotropicFiltering`，并记录恢复验证。

## ForceEnable 缺陷与官方合同

首轮真实 GPU 输出保留在：

```text
D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject/TestResults/NativeMipBias-20261115-030338/
```

该 run 50 draw/200 观测完成，没有 shader 编译错误；20 条导数/全局值和 20 条显式 Clamp CMM 通过，而所有资产 sampler 路线落在 mip 0，160 条失败。冻结 fixture SHA256 为 `60B33C48B12739FAC60255B8FE789605B8C48D7E85F5F6813098CCB3E98C8335`。没有覆盖或重写失败报告、raw readback 和 fixture。

隔离预览工程 `ProjectSettings/QualitySettings.asset` 中 `m_CurrentQuality: 5` 对应 Ultra，其 `anisotropicTextures: 2` 为 ForceEnable。Unity 6000.3 的 [Texture.anisoLevel 官方合同](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/texture/anisolevel) 明确说明 Forced On 会把资产值 1–9 提到 9；值 0 才可以在该策略下保持禁用。D3D11 等非 Metal/Vulkan/OpenGL API 开启各向异性时还启用三线性。因此历史资产审计中的 `FilterMode=1 / Aniso=1` **不足以证明运行时资产 sampler 仍为原 MinMagLinearMipPoint**。首轮退化 Y 导数的 footprint 放大了该差异；导数本身的 20/20 通过不能排除各向异性 mip 选择。

影响范围是纹理关联的自动 sampler：Base/Bump/Packed 及复用 Base 的 Emotion/Highlight/Emission/LineMap。原 CMM/MatCap 等静态 sampler 与资产 sampler 分离；[Unity inline sampler 文档](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/shaders/writing-custom/shader-writing/sl/writing-shader-writing-shader-programs-hlsl/sl-sampler-states) 说明 sampler 可在 shader 中独立声明。当前 URP Core 的 `GlobalSamplers.hlsl` 已包含 `sampler_LinearRepeat`，因此本修正无需重复声明 sampler；保留完整兼容路径，实际最多多一个活跃静态 Repeat 槽。所选原程序的 MinMagLinearMipPoint 依据仍是 `Native2DSamplerAudit.md` 留存的原 serialized descriptor + stock 编码校准，不仅由名称猜测。

官方源全文留在本机忽略目录 `D:/ZMD_unpack/work/mip_bias_gpu_compile/official-sources/`，对应 SHA256：

| 文件 | SHA256 |
|---|---|
| `Texture-anisoLevel-6000.3.md` | `56445A514092ABBC3FFB7275E6F7B34D04B65FB567A54A8E943A6E290C7B7049` |
| `SL-SamplerStates-6000.3.md` | `520CEF5B8DABFF4C3D2E2A34D2727BC41E91773A830D03F5FCF6BBBA5D93F27B` |

历史 sampler 资产报告未检查该质量覆盖，原文保持冻结；本节是后续发现，不把旧审计或旧单 mip GPU 通过追认成多 mip 运行时合同通过。

## 验证状态

已完成不启动 Unity 的 C# 静态编译：Unity 6000.3.15f1 实际托管引用，0 警告、0 错误；局部 diff whitespace 检查通过。真实 production include 经独立 DXC `ps_6_0 / HLSL 2018` 检查，baseline、全部本地材质 feature + forward、全部本地材质 feature + cluster 三组均编译成功，活跃 sampler 分别为 11、14、12，均不超过 D3D11 的 16 槽上限。完整命令、反射 sampler 表和 DXIL 留在 `D:/ZMD_unpack/work/mip_bias_gpu_compile/hlsl/compile-report.json` 及相邻文件。此项是独立类型与资源反射检查，不冒充 Unity 的 FXC/D3D11/GPU 编译。

首轮 GPU 失败已保留。主线程于 2026-11-15 03:20（本机 UTC+8）在新目录 `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject/TestResults/NativeMipBias-20261115-032021/` 完成真实 Unity 6000.3.15f1 / RTX 4060 / D3D11 / Linear 重跑：**100 draw，baseline 200/200、ForceEnable 200/200，共 400 个观测通过**，无 shader 编译错误。Quality 状态为 ForceEnable → Disable baseline → ForceEnable 对照 → ForceEnable 恢复；10 组 API 发布/清除绑定均通过，URP 全局没有被原生 API 修改。

新 run 的 baseline fixture SHA256 仍为首轮的 `60B33C48B12739FAC60255B8FE789605B8C48D7E85F5F6813098CCB3E98C8335`，没有因 GPU 结果修改 UV、CPU 公式或容差。生成 shader SHA256 为 `A756AF2C07CFE35165279820F937F73AA7042601F9B482DE9434F6BA49A35EE8`；最终 `native-mip-bias-gpu.json` SHA256 为 `82055D30A485995622835917710A3AAD93E5F130F72E3751016CD157AE76F555`。

同目录另存 `independent_native_mip_audit.py` 与 `independent-native-mip-audit.json`。独立解析不使用探针 JSON 的 `expected`、`mipPointReference` 或 `passed` 作为参考：它核对两份 authored payload 的全部 7 级像素，从原始 mip 字节和单独声明的输入重算空间双线性、mip-point、三线性、Clamp/Repeat，然后直接比较全部 100 份 RGBA32F GPU 读回。111 个源/fixture/shader/payload/readback proof 的 SHA256 与字节数全部匹配，独立 baseline 200/200 和 ForceEnable 200/200 通过。独立报告 SHA256 为 `BB3815574CA4F6CB7ED05CF2A89A8DAFEA74A8772084E90FDEFD823CC75FACC6`，解析器 SHA256 为 `95B5BC84BF562868BCE682D74676EF76D444C71B8EBD97B434C389990160CC28`。

正确 mip 的精确 R tag 误差为 0；production Base/Packed/Highlight 的最大 RGBA 误差为 0.001453400，CMM 为 0.000876188，均低于预声明 0.004；错误三线性物理对照最大误差为 0.002962589，仍满足原容差并与正确 mip-point 分离。导数最大误差为 0.000006914。ForceEnable 下 152 条静态 sampler / 诊断观测与 Disable baseline 完全相等，48 条资产 sampler 负控发生预声明的 mip-tag 变化；兼容 Base/Packed 与 ForceEnable URP 控制相等，HairLine 与无 bias 静态 Repeat 控制相等。

通过范围是独立 bias 运输、合成纹理的隐式导数/mip 选择，以及直接执行的共享 Base/Packed、原生 CMM/Highlight/HairLine 对上述采样器合同的遵循。原生 Bump/SplitNormal、Emotion、Emission、MatCap 在本探针中没有逐个执行其完整生产查询路径；独立完整 variant 编译不等于这些路径均已完成多 mip GPU 直接验证。032021 run 当时尚未接入实际预览；后续完成情况见下节，不能用本次通过外推原 PS 全函数、多 pass或完整画面验收。

## 实际保存预览的捕获输入发布

`EndfieldCapturedSampling` 仅在隔离工程读取 `ProjectSettings/EndfieldCapturedSamplingInputs.json`。它校验固定的原语义报告SHA/schema、原DXBC/FNV身份、完整几何身份、20条draw的真实PS b1绑定、两份原始pool/window及其保存二进制；`row26.x` 必须逐位为 `BF800000`。全部验证通过才配置profile，不能把一整套source-static CP标记成captured frame。

| 实际运行 | 结果 / 报告 SHA256 |
| --- | --- |
| `SurfaceSamplingProfile-20261115-034559/surface-sampling-profile-gpu.json` | 22项检查，含6次生产bias选择函数GPU draw；actor/camera/URP优先级、兼容路径、renderer/index MPB清理和外部属性保留通过；`564FE244B4D812CDA1BBBE7D0DCF24B50A99154FFA2F367976A2CB698E79E4C1` |
| `NativeMipBias-20261115-035044/native-mip-bias-gpu.json` | 新profile支持后的100 draw/400观测及独立raw/mip模型审计再次通过，原fixture/容差未改；`634C42C7AFF53A782D98BCFF440ABD01866206FA086A5B01105450E064DA6AB3` |
| `SurfacePreview-20261115-035124/captured-surface-sampling-import.json` | 真实JsonUtility导入、20条draw/10材质/两窗口核验；保存profile启用−1；`0BCBF80BC3AA59DFD50BB048BE5C70269EA77A409CD214D7A93CBB44C8CC8E24` |
| `SurfaceReload-20261115-035450/surface-preview-reload.json` | 50检查/2次实际相机绘制；全部目标MPB为(1,−1,0,0)，保存重开图像最大差0、无资产变化；`562BF2EE497D1E1F4F7A0116628A1B88EDA55B03076FE7E47E2CF5E40058B6CB` |

以上目录均位于 `Tests~/ZMD_URP/UnityProject/TestResults/`。034317失败记录保留：测试曾把需要camera-follow证据的源profile改成非camera模式，额外触发CP11来源校验，尚未进行GPU draw。修正的是测试夹具，使其保留源camera-follow并提供真实测试Camera；没有降低profile来源校验或更改shader预期。

当前角色实际使用−1已闭合为发布/保存合同；原纹理的目标镜头LOD、动画TBN、同帧环境与完整颜色/原PS图像对照仍按各自证据验收。
