# 面罩原始 ShadowCaster 静态证据审计

2026-11-14。**原版阴影生产流程仍未闭合，本报告不是材质还原验收。** 当前 build `20261016_66da2b09` 的面罩材质没有禁用 `ShadowCaster`，原始 renderer 也保存了 enabled／cast 标志。因此不能用“原版面罩本来不投影”解释当前 URP 脸部大条纹，更不能直接永久关闭面罩投影后宣布恢复完成。

本轮只使用现有解包工作区与 CPU 工具，没有重新整体解包，没有启动 Unity／Player／GPU，没有修改生产 shader、Builder、材质、场景或原始资源。目标是把原始 caster 的身份与少量关键差异连接到可复算的字节证据；原始运行帧的实际变体、筛选和 raster state 仍需另行验证。

## 证据范围与复算

本机审计目录：

```text
D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Research/ShadowStripeAudit_20261114/NativeVisorShadow
```

| 产物 | SHA-256 |
| --- | --- |
| `audit_native_visor_shadow.py` | `6C7B32C392AB2B90398335E27B689E1C192BAFAC0773B94E0BF25AB628A62EA9` |
| `native-visor-input-lock.json` | `28E1C979B9EE567CF58EB1EBFC33B1E8C69B862FE4283ABE791B0460E530B867` |
| `visor-shadow-caster-contract.json` | `C694CFE42A47D95F44D29FFB50F1426421A72C796068397C5DDCF433E4560801` |
| `renderer-shadow-headers.json` | `8DE34D62660E90148EBF31E1EA282CF3C1365FCD6CCC47BC487C0A699A962855` |
| `native1907-decompile.json` | `1FA620B45C8F39FEFA33611FD9D7CE2C43EC175C802A821E4CCB9E1653E38EA6` |

```powershell
python 'D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\ShadowStripeAudit_20261114\NativeVisorShadow\audit_native_visor_shadow.py'
```

该命令锁定并核验 105 个输入文件，包含现有模型闭包的 79 个 bundle。它独立读取 serialized pass 的 slot／row、chunk 索引和原始记录切片，重解析 parameter descriptor tail，再与现有 exact-link 报告交叉核对。已有 contract 只有逐字节一致才返回 `verified_existing`；输入或结果变化会失败，不会覆盖历史证据。`PASS_CPU_STATIC_EVIDENCE_ONLY` 只表示这条静态证据链通过。

适配代码的比较对象已原字节保存在 `adapter-snapshot`，后续生产 shader 变化不会静默改变本报告的比较基准：

| 源快照 | SHA-256 |
| --- | --- |
| `EndfieldCharacter.shader` | `C43044E59603C23F407D9AB855C0A59D0CBA08AFBF8F88FEFE588767690B7361` |
| `EndfieldGeometry.hlsl` | `3BF6829FFC67A2D61E98705F197C601437A40D1B60A6CBD1CB91F41E726AFF2A` |
| `EndfieldInput.hlsl` | `8A4B03271628A219CA11D5DC3DD604B35CAA4FE675C445E9B881A2E806A8CC25` |

原始 bundle、DXBC 与反编译文件保留在本机忽略研究目录，不作为 UPM 分发资产。

## 原始 pass 与程序的确切身份

| 层级 | 身份 |
| --- | --- |
| Build | `20261016_66da2b09`，不混用旧 `20260711` |
| Shader | `HGRP/CharacterNPR` |
| Bundle | `68cd4add9b25cfce8eeaff4b.ab` |
| CAB | `CAB-8e64a7d61483ea16539b04f304be9ed7` |
| Shader pathID | `-7822190029627442914` |
| Shader object | 43,592,064 bytes，SHA-256 `BFAD6E5697455CD48BBA2CB499F04613C66366A7915034FF400172B5E2377528` |
| Shader object 消费边界 | `exact_object_consumption=true`，remaining `0` |
| Pass | subshader `0`，LOD `600`，passIndex `5`，stateName `ShadowCaster` |
| LightMode | `SHADOWCASTER` |
| 直接序列化关联 | `progVertex.m_PlayerSubPrograms[3][1] → native 1907`；同 slot／row 的 `m_ParameterBlobIndices → 1883` |
| 后端 | native kind `33`，platform index `0`，D3D11 |
| Keywords | `HG_ENABLE_PER_OBJECT_MV`、`SRP_INSTANCING_ON`、`_ALPHATEST_ON` |

这里的 metadataStage `progVertex` 包含一对 PS＋VS，并非只包含顶点程序。恢复目录有 33 个 CharacterNPR ShadowCaster 静态链接；本报告选择的是 alpha-test、无 dither、无 VFX 的对应 pair，与当前材质静态开关相容。**没有捕获原游戏帧，不能将静态选择冒充实际 draw 的已观测变体。** Forward 使用的 diffuse／specular／normal 等 keyword 不应全部硬塞到 caster 选择中。

| 原始切片 | 位置／校验 |
| --- | --- |
| Native 1907 | chunk `6`，offset `3,830,012`，length `6,988`；programCode 从记录内 byte `104` 开始，length `6,828` |
| Parameter 1883 | chunk `6`，offset `3,787,368`，length `1,356`；SHA-256 `0B4700DA1F7FEE9631CA1489410BECB36F2DD9FF968F43DF5EDE893BCA46426C` |
| Pixel DXBC | programCode 内 offset `176`，length `516`；SHA-256 `BBEFBEC97AA7E2402BA33CE3E18385664F4CB476F3B795E7D35FDA1EA5E52977` |
| Vertex DXBC | programCode 内 offset `692`，length `6,136`；SHA-256 `55D5528624744A9B0BAD8F95CEF93DD7D1BDAFF130D0FF5CFCD70EE83CA213AB` |
| Chunk 0 索引 | SHA-256 `B3081FA3737A7FD88339E1FC1F8A3F200F6178024EE773A944484041BA0494E3` |
| Chunk 6 | SHA-256 `3A9BA0871203326AE496AA7DA611B550384BE7A91B48046E5CB222C0A6FA5421` |

两份 DXBC 均与 programCode 内原始切片逐字节相等，DXBC 自身 header length 也匹配。Native 记录 programCode 后仍有 56 bytes 的尾部元数据，本审计保留其长度与 hash，没有声称全部语义解析。Parameter 1883 的 constant-buffer entries 与唯一 `serialized-count` descriptor tail 精确解析至 byte `1356`；byte `348–519` 的 172 bytes engine-resource stream 保持 opaque，不能称整段 engine-resource 格式已经恢复。

## 原始材质与 renderer 没有静态禁用面罩投影

`models/endminf_uimodel_original/unity_material_inputs.json` 与 `unity_resource_settings.json` 给出：

| `M_actor_endminf_cloth_03` 项目 | 原始值 |
| --- | --- |
| Shader | `HGRP/CharacterNPR` |
| Alpha test | keyword `_ALPHATEST_ON`，`_EnableAlphaTest=1` |
| 另一个序列化字段 | `_AlphaClip=0`；不能仅据此单字段判断 caster 无裁剪 |
| Threshold／color alpha | `_AlphaClipThreshold=.5`，`_BaseColor.a=1` |
| BaseMap | `T_actor_endminf_cloth_03_D`，ST identity |
| 常规材质 Cull | `_Cull=2` |
| Self shadow／surface | `_DisableSelfShadow=0`，`_SurfaceType=0` |
| Queue | `2450` |
| Disabled passes | 仅 `GBuffer`、`ReflectionForwardOnly`；不含 `ShadowCaster` |

独立 `RendererHeaderProbe` 使用已锁定 AnimeStudio commit `1fbe5a570976d1f05db514993b4e1697e43cfa5d` 的 Endfield 2021.3 renderer layout，读取现有 79 包闭包内 12 个角色 renderer。探针保留上游原来读后丢弃的字段，并把读取结果继续推进到 material PPtrs，逐项与解码器已经得到的 material PPtrs 交叉核对。**这是 header through material PPtrs 的边界验证，不是整个 renderer 对象的全部语义消费。**

面罩 `S_actor_endminf_cloth_03_lod0` 的身份：

| 项目 | 原始值 |
| --- | --- |
| Bundle | `301066774f5a1dbac6eec265.ab` |
| CAB | `CAB-8c91ca8d0a4391905bf71e63148a9c65` |
| Renderer pathID | `9197939310970527171` |
| Object SHA-256 | `9E6FE50871309FF469C370564AE9F7625C2C4237507B1D7F89A68AA299DC4E5F` |
| Header offset／前 20 bytes | `12`／`0101010100010001010101030000000001000000` |
| Enabled／Cast／Receive | `1 / 1 / 1` |
| Static／Realtime shadow caster | `0 / 1` |
| PlatformSpecificCastShadows | `1` |
| SubMeshRenderMode／CharacterIndex | `0 / 1` |
| RenderingLayerMask | `258 = 0x102` |
| Material PPtr | fileID `15`，pathID `-5776609843457913041`，解析为 `M_actor_endminf_cloth_03` |

原始 `cloth_05_lod0` 也为 `enabled=1`，其材质是 `M_hairshadow_common_03`；先前 URP 诊断 scene 的 `enabled=false` 是 adapter 场景状态，不能反推成原资源禁用。

这些静态标志不能确定原游戏帧最终会投影：运行时代码仍可覆写 renderer，定制 rendering layer／character index／queue 可影响 renderer list，其他 caster pass 和 atlas 分配也尚未闭合。但现有证据不支持“原材质或原 renderer 明确禁止面罩 cast”的结论。

## 与冻结 URP adapter 的已验证差异

| 项目 | 原始静态证据 | 冻结 URP adapter | 当前判断 |
| --- | --- | --- | --- |
| Culling | pass `culling.val=0`、name `<noninit>`，固定 Cull Off | SubShader `Cull [_Cull]`，caster 未覆盖；面罩材质 `_Cull=2`，Back | 确有 authored state 差异；未证明它单独造成大条纹 |
| Depth／clip state | `zClip=1`、`zTest=4`、`zWrite=1`、offset factor／units 均 `0` | depth caster ZWrite On，并执行 URP near clamp | 还需核对运行时 raster override 和投影约定 |
| Alpha sample | PS 显式 `SampleBias`，linear-repeat sampler，bias 来自 `_GlobalMipBias` | `EndfieldClip` 使用普通 texture sample，`_AlphaClip>.5` 时裁剪 | 实际 GlobalMipBias 未恢复，不能宣称当前误差已量化 |
| 顶点阴影偏移 | 恢复 VS 最终以 `_ShadowpassVP` 投影 world position，无 URP 式 normal／light offset 和 near clamp | `ApplyShadowBias` 后 `TransformWorldToHClip`，再 `ApplyShadowClamping` | 不能据此说原版 bias 为零；生产流程可能在 shader 外施加偏移 |
| Color mask | authored RT0 mask `15` | `ColorMask 0` | 状态不同；depth-only target 上不能单凭此认定视觉缺陷 |

### Alpha 裁剪与 descriptor 对应

Recovered PS 的语义是：

```text
discard if BaseMap.SampleBias(linear_repeat, transformedUV, GlobalMipBias).a
           * BaseColor.a - AlphaClipThreshold < 0
```

这不是将 DTO 中 `_AlphaClip=0` 解释为无裁剪。被恢复的 alpha-test PS 实际有 discard。CPU 反编译由已有 `HLSLDecompiler.exe` 完成，tool SHA-256 `168AA2B21451DC96F09393AEB37CF94F1DD73E7E1EEC6BF500181E162DC8415B`，两次 exitCode 都是 `0`。原始输入 DXBC 和输出 HLSL 的 hash 均已记录并锁定。

| 资源／常量 | Descriptor 与 byte offset | 反编译证据 |
| --- | --- | --- |
| `ShaderVariablesGlobal` | pixel b0；`_GlobalMipBias` byte `416` | `CB0_m0[26].x` |
| `UnityPerMaterial` | pixel b1；threshold byte `36`；BaseColor byte `96` | `CB1_m0[2].y`、`CB1_m0[6].w` |
| `_BaseMap` | pixel t0 | `T0.SampleBias(...)` |
| `s_linear_repeat_sampler` | pixel s0 | `S0` |

Descriptor `packedBinding` 的 vertex register 在高 8 bits，pixel register 在随后 8 bits；`255` 表示该 stage 未绑定。不能将全局 index 误当 D3D register。

### 顶点投影与外部 bias 边界

`ShadowVertexBuffer` 的 descriptor 明确绑定 vertex b2；pass common-parameter names 将其 byte `0`、4×4 matrix 绑定为 `_ShadowpassVP`。Recovered VS 最终四个 clip-position 分量只由该矩阵和还原绝对 world position 的三个分量形成。VS normal 路径用于输出 varying，没有进入该最终位置偏移链。反编译位置计算证据为 `native1907-vertex.hlsl:442–448`；这些行的文本与身份已由 contract 锁定。

**这不等于原版无 depth／normal／hardware bias。** 现有 `HGShadowManager` metadata 同时包含：

| 字段 | Offset |
| --- | --- |
| `m_CharacterShadowBiases` | `16` |
| static `m_CharacterDepthBias` | `40 = 0x28` |
| static `m_CharacterNormalBias` | `44 = 0x2c` |
| static `m_CharacterHardwareDepthBias` | `48 = 0x30` |
| static `m_CharacterHardwareNormalBias` | `52 = 0x34` |

现有角色阴影 `CharacterShadowFrameSetup.c`（RVA `0xC13F1CC`）还保留了上述四个 static offset 的写入。它们说明 bias 有 shader 外的生产阶段，不能把 authored pass offset=0 或 VS 无偏移错误放大为整个 producer 零 bias。本轮没有恢复这些写入对应的完整运行时数值／单位、VP 的构造和 raster state override。

`SetupCharacterShadowCasterConstants` 和 `CreateCharacterShadowCasterRendererListDesc` 的现有 metadata 各有多个不同 RVA 候选。本报告将完整候选保留在 contract，不任选一个当作已经确认的实现，也没有对着错误候选继续扩大反编译。

## 与条纹对照的关系及后续门槛

`ShadowStripeAdapterAudit.md` 的 14 组 GPU 对照已证明：在那一套固定 pose／camera 的 URP adapter 中，保持面罩可见而取消其投影可去掉大条纹；只让 `cloth_03` 投影能重现该条纹。该结论定位了当前适配的 caster 来源，没有恢复原版 producer。

本轮进一步证明原始面罩存在可用的 alpha-test caster、双面 authored state 与静态 cast 标志。两轮证据结合后，合理方向是核对原始与 URP 的投影合同，而非将临时禁投影当最终材质效果。仍需完成：

1. 原始运行时 renderer list 的 layer／character index／queue 筛选、caster 成员及 per-character atlas 分配。
2. 原始 `_ShadowpassVP`、depth／normal／hardware bias 的具体来源、单位和运行值，以及实际 shadowmap 格式／精度。
3. 原始 shadow pass 的 `_GlobalMipBias`、sampler 和 shadow-resolution 下的 mip 行为。
4. 在固定模型、pose、相机、光和后处理条件下逐项控制 producer 差异，用原始帧或等价原始程序证据量化结果。
5. 跨动作、镜头、光照和材质开关状态持续回归，不能由单张无条纹图、静态 CPU PASS 或局部开关对照宣布完整还原。

本报告没有请求或实施将 Cull、bias、mip 或 renderer flag 中的任一差异直接写成生产修复；确认原始有效行为后再进行最小适配，并保留验证前后的证据。
