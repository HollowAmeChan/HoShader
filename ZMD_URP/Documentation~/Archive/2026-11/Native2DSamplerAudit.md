# 原 2D 采样器与当前材质资产审计

2026-11-14。范围为女管 Body、Face、Hair、HairT、Iris、Brow、Cloth 01–04 的已选 LOD600 ForwardLit 原程序，核对 exact serialized native/parameter 关联、活跃 PS 资源/采样器槽、原纹理设置、当前 `.mat` 引用、当前纹理 YAML 和 production 采样点。只读 CPU 审计，没有 Unity/GPU 执行，没有修改 production shader、贴图过滤设置或既有 fixture/expected。本文是采样合同审计，不能代替编译后 sampler 读回、完整材质或游戏图像验收。

## 结论

没有发现当前女管已导入表面贴图被意外设置为三线性过滤。39 张当前 `NativeTextures/*.asset` 均为 `FilterMode=1`、`Aniso=1`、`MipBias=0`，filter/mipCount/wrapU/V/W 均与导入报告中保留的原设置逐项相同。9 个已实例化的目标材质中，47 个映射的非空原纹理槽，其当前 `.mat` GUID 全部指向预期原生贴图资产。

原 static sampler 的 `linear` 是 **MinMagLinearMipPoint**，不是 trilinear：Repeat 编码 1、Clamp 编码 85；原 trilinear 分别是 2/86。结论来自精确 serialized sampler/descriptor 和已独立保存的 stock Unity 编码校准，不能由贴图自身 `filterMode` 覆盖原 explicit sampler。

确认一处操作合同差异：原 Hair/HairT `_LineMap` 在 **PS** 中用原始 `Sample`，保留隐式导数但没有 `_GlobalMipBias`；审计时的 UPM `EndfieldHair.hlsl:42` 使用 URP 重定义的 `SAMPLE_TEXTURE2D`，会额外加 URP 全局 bias。该差异只在非零 bias 影响 mip 选择时显现。当前默认预览 `RenderScale=1`、动态分辨率关闭、TAA mip bias=0，按实际 URP 公式计算 bias=0；**不能将这项合同修复宣称为当前大图观感差距的主因**。

## 冻结证据

所有隔离证据位于 `D:/ZMD_unpack/work/native_2d_sampler_audit_20261114/`。

| 证据 | 文件 / SHA-256 |
| --- | --- |
| 逐材质、逐资源读回 | `native-2d-sampler-assets-and-source.json`；`51D04CBA7377883C8D14CB6B3B29456D570C7D4DB89A0439DF322D4AD3019CC5` |
| HairLine 源 PS / 平台宏 / 默认 bias 证据 | `hair-line-macro-contract.json`；`DF7E8703183DD98D11675FF04EDC90E295D570B03087FAEA4CE96B0E5FEB9B14` |
| 修正前 19 份材质 production 源码 | `production19-before-hairline-fix/manifest.json`；`F674AC95811E0FBEF3FC723FE17F21AFD1AA742E003A3D98AB9F59F705770993` |
| 修正前 Hair 源码 | 上述 snapshot 中 `EndfieldHair.hlsl`；`A6EC2BFF60CA64E2D76F0B7426E7B2373A4F1F8D4001786A19B88CBE91972E06` |
| 审计器 | `audit_native_2d_samplers.py`、`audit_hair_line_macro_contract.py` |
| 源快照 | `snapshots/` 保存当前材质、纹理 header、关键 HLSL、实际测试 URP Core、HoURP Core、runner/harness 和平台 API 宏 |
| 原 sampler 最终校准 | `D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/source-sampler-contract.json`；`18B881A1EA7043DFC00EB2792FF442A33B2FD65AE85E2B5BE282827082BC8101`；本隔离目录另存 `final-source-sampler-contract-retained.json` |

19 份 snapshot 不包含独立的 `EndfieldNativePost.shader` / `EndfieldNativePostCore.hlsl`。审计结果绑定上述修正前源码；后续修改需要单独验证，不能覆盖这些快照来宣称继承旧通过。

逐资源 JSON 读回时引用的是 sampler 校准早期 SHA `79703BAFBCB37F05D9F96085A799B50A7A42639A3E7B53604FDC79CE36C51759`；随后校准补强了 stock builder 源/脚本留存。`final-calibration-reference.json` 另行核对最终校准仍为85/1/341和同一 stock bundle，并保存完整最终文件；没有重写已冻结的逐资源报告。

## 原程序与活跃 PS sampler

各项都从对应 shader、对应 parameter entry 过滤 descriptor，而非把 entry 当作全局唯一值；再把 descriptor packed PS slot 与原符号 HLSL `register(sN/tN)` 核对。native/parameter 来自 exact serialized player row。FF sentinel 声明没有冒充活跃绑定。

| 原材质 | native / parameter | 活跃原 PS sampler |
| --- | --- | --- |
| Body | 156 / 33 | s0 LinearClamp 85；s1 LinearRepeat 1；s2 ComparisonClamp 341 |
| Brow | 34 / 8 | 同上 |
| Cloth01 | 666 / 113 | 同上 |
| Cloth02 | 675 / 117 | 同上 |
| Cloth03 | 671 / 113 | 同上 |
| Cloth04 | 667 / 114 | 同上 |
| Face | 180 / 57 | 同上 |
| HairT | 226 / 49 | 同上 |
| Hair | 220 / 46 | s0 PointClamp 84；s1 LinearClamp 85；s2 LinearRepeat 1；s3 ComparisonClamp 341 |
| Iris | 30 / 4 | s0 LinearClamp 85；s1 LinearRepeat 1；s2 ComparisonClamp 341 |

Linear/Comparison 的 common serialized static sampler 还与 descriptor 编码核对。Hair 的 PointClamp 活跃项由其 parameter descriptor 与 PS 声明核对；该项没有出现在同一 ForwardLit program 的 common sampler 列表，JSON 保留这个区别。它用于 camera depth，不是表面颜色 sampler。

## 材质资源与当前采样点

表中“当前正确”指审计时源声明和真实资产共同表达相同过滤/寻址/LOD 操作；未声称做过编译后 D3D sampler 描述读回。所有原非空纹理名称、ST、资源槽、当前 GUID、mip 数和原表达式行号保留在 JSON。

原 `SampleBias` 读取 HGRP `ShaderVariablesGlobal` 的 `_GlobalMipBias`；当前宏读取 URP 自己发布的 `_GlobalMipBias.x`。这里核对的是操作和避免重复加 bias，原游戏该 CB 的实时数值没有恢复，不能把 URP 数值当作已观察到的原值。

| 原资源 / 材质 | 原采样操作 | UPM 实际点（修正前） | 本次判断 |
| --- | --- | --- | --- |
| BaseMap：全部目标材质 | LinearRepeat、SampleBias(GlobalMipBias) | `EndfieldLighting.hlsl:385`，`sampler_BaseMap` 隐式宏 | 当前 BaseMap 全 bilinear/repeat，宏恰加一次 URP bias；没有当前过滤缺陷 |
| BumpMap：Body / Cloth | LinearRepeat、SampleBias(GlobalMipBias) | `EndfieldInput.hlsl:143,170`，`sampler_BumpMap` | 当前 bilinear/repeat；native mapped 路线170相符；143还供兼容分支 |
| SplitNormalMap：Hair / HairT | LinearRepeat、SampleBias(GlobalMipBias) | `EndfieldHair.hlsl:12`，兼容槽 `_BumpMap` / `sampler_BumpMap` | 当前 bilinear/repeat，与原偏置操作相符 |
| MetallicGlossMap：Cloth / Hair | LinearRepeat、SampleBias(GlobalMipBias) | `EndfieldLighting.hlsl:398`，`_PackedMap/sampler_PackedMap` | 当前 bilinear/repeat，无当前过滤缺陷 |
| EmissionMap：Cloth04 | LinearRepeat、SampleBias(GlobalMipBias) | `EndfieldLighting.hlsl:551`；`sampler_EmissionMap` 宏为 `sampler_BaseMap` | 当前对应 BaseMap sampler 为 bilinear/repeat，原 E 贴图保留11级mip |
| EmotionMap：Face | LinearRepeat、SampleBias(GlobalMipBias) | `EndfieldSkin.hlsl:48`，`sampler_BaseMap` | 当前 bilinear/repeat、11级mip，偏置操作相符 |
| HighlightMap：Face | LinearRepeat、SampleBias(GlobalMipBias) | `EndfieldSkin.hlsl:145`，`_FaceLipMap/sampler_BaseMap` | 当前 bilinear/repeat、10级mip；不能改成固定LOD0 |
| SDFMask / CMM：Face | **LinearClamp**、SampleBias(GlobalMipBias) | `EndfieldSkin.hlsl:32`，显式 `sampler_LinearClamp` | 当前正确；原 texture 自身为 Repeat，但shader explicit clamp优先 |
| SDFLightmap：Face | LinearClamp、SampleLevel0 | `EndfieldIlluminationBinding.hlsl:175`，显式 `sampler_LinearClamp` | 当前正确；原 SDF 单mip |
| DiffRampMap：全部目标材质 | LinearClamp、SampleLevel0 | `EndfieldIlluminationBinding.hlsl:182,184`；Eye:74 | 当前正确；原 RD 单mip，不应替换成implicitLOD |
| SpecRampMap：Cloth / Hair | LinearClamp、SampleLevel0 | native对应采样及 `EndfieldIlluminationBinding.hlsl:381` | 当前正确；原 RS 单mip |
| ShadowLutTex：Body / Face / Brow | LinearClamp、SampleLevel0 | `EndfieldLighting.hlsl:18,19`，`_SkinShadowLUT/sampler_LinearClamp` | 当前正确；原 LUT 单mip，两次采样组成原插值 |
| MatcapTex：Iris | **LinearClamp**、SampleBias(GlobalMipBias) | `EndfieldIlluminationBinding.hlsl:282`；Eye:73 | 当前正确；MatCap texture 自身Repeat、9级mip，不应继承它的寻址 |
| LineMap：Hair / HairT | LinearRepeat、**Sample，无bias** | `EndfieldHair.hlsl:42`，`SAMPLE_TEXTURE2D` | 非零URP bias下存在操作差异；当前纹理10级mip |

当前 47 个映射纹理槽全部匹配并不等于每个原槽都有 PS consumer：Face/Hair `OutlineMask` 属于其他 pass；Hair `HairBrowMask` 未映射且 selected ForwardLit 没有其读取。`StrokeMap` 虽有材质槽，selected Hair/HairT 都没有 `_STROKE_ON` 读取；现有 UPM native stroke 查询不能据此声称已恢复该未选 variant。HairT 原程序已审，但旧原导入报告 `targetAsset` 为空、当前 Assets 中也没有独立 HairT `.mat`；不能声称其场景资产绑定验证通过。

## HairLine 最小修正建议与泛化边界

原 Hair `M_actor_endminf_hair_01.pixel.symbols.hlsl:399`、HairT `:413` 位于 `frag_main()`，表达式均为 `_LineMap.Sample(s_linear_repeat_sampler, float2(mad(uv.x,ST.x,ST.z),mad(uv.y,ST.y,ST.w)))`。当前实际测试 URP `Core.hlsl:194–203` 将 `SAMPLE_TEXTURE2D` 改为 `PLATFORM_SAMPLE_TEXTURE2D_BIAS(...,_GlobalMipBias.x)`；D3D11 API 再将它展开为 `.SampleBias`。

最小建议只将 `EndfieldHair.hlsl:42` 的 native LineMap 查询改为 `PLATFORM_SAMPLE_TEXTURE2D(_HairLineMap,sampler_BaseMap,TRANSFORM_TEX(s.uv,_HairLineMap)).r`。该宏在随本机包提供的 D3D11、GLCore、GLES3、Metal、Switch、Switch2、Vulkan、WebGPU 八份 API header 中均直接是 `.Sample`，保留隐式导数和一次 ST，又绕过 URP 的额外 bias。保留当前已确认正确的 repeat/bilinear BaseMap sampler，不增加 sampler 寄存器。没有检查未随公开包提供的专有平台 API，也没有在本轮编译这些平台。

此建议不是对全局 `SAMPLE_TEXTURE2D` 的替换。Body/Face/Cloth/Hair 的其他 active 表面查询本来就应 SampleBias；SDF/RD/RS/LUT 本来就应 LOD0。兼容分支、Outline、weather、screen/cookie/fog/IV producer 和未选 Stroke variant 均不应顺手改写。

表面 autosampler 目前与原合同一致，但仍存在**泛化条件**：以后若使用者把 Base/Bump/Packed 或被共享的 BaseMap sampler 改为 Trilinear、Clamp 或 anisotropic，原 explicit LinearRepeat 合同会随资产改变。若要让 native 模式完全独立于任意新贴图的 sampler 设置，应以 native 专用 keyword/采样 helper 逐点绑定 `sampler_LinearRepeat`；这是后续硬化设计，不能冒充当前资产缺陷。必须同时核对 D3D11 16 个活跃 sampler 上限和兼容分支，不能全局替换或修改 `texture.filterMode` 来掩盖 shader 合同。

## 旧 whole-PS 测试的 mip 覆盖缺口

独立重读八组旧 whole-PS report 的 **201 个 input row**，核对 input SHA，并重读所有引用纹理文件的实际单 subresource 字节数。Body40、Face20、Hair47、HairT20、Iris20、Brow20、Cloth01 24、Cloth04 emission10；各输入原 PS `GlobalMipBias` 全是0。

原 runner 的普通 2D upload 固定只建1级mip（`Program.cs:82`），Unity材质检查的合成2D纹理也使用 `mipChain=false`。旧 runner `LinearClamp` / `LinearRepeat` 名称实际上是 `MinMagMipLinear`；这些历史输入和报告全部保留。本轮已恢复的原 explicit sampler 是 `MinMagLinearMipPointClamp/Repeat`。**单mip纹理下二者通过不能证明多mip语义**，旧测试也不能暴露 HairLine 多加 bias 的差异。

后续需要另建非恒定、至少多个可辨mip、非整数导数LOD和非零bias的原PS/UPM对照；同时保留repeat/clamp越界控制与错误trilinear负例。当前审计没有执行该GPU矩阵，不扩大已有通过范围。
