# 09 新表面组合：曲线条带、细胞状光滑度与平滑对照

日期：2026-11-24。新增四组指定 UV 区域，区别于既有 Seraph P.A 格纹、Yvonne P.A 环状结构和 Endministrator N.RG 人字纹。本页记录本机已导入资源的纹理与消费者证据；没有运行源 Unity、采集游戏帧或把材质名称当作物理面料鉴定。

**新发现是不同通道可以采用不同图案与尺度。** Lifeng01 的法线有密集斜交结构，而光滑度额外出现弯曲条带；Ardelia02 的光滑度有不规则细胞状分区，法线同时承担缝线和微小起伏；Karin01 的斜交底纹与更宽的肋带/拼缝并存。Lifeng02 的指定小片则没有法线变化，仍有很高的光滑度。

## 证据链和区域

工具 [survey_surface_sources.py](../Tools~/survey_surface_sources.py) 读取当前 Prefab 的 SkinnedMeshRenderer、实际 Material slot/GUID 与 Mesh GUID/local file ID；离线解码这个原生 Mesh 的 UV0/索引，再核验 Material 绑定的 Texture GUID、序列化 Texture2D 原始字节、payload manifest/header/SHA 和 mip0 独立解码 PNG 的数值一致性。不是按文件名配图。

离线 Mesh 解码器与既有五份 Unity Mesh 导出逐个对比：UV 最大绝对误差均为 **0**，三角索引一致。随后仍以本次各个实际绑定的 Mesh 为准。所选区域在对应材质 submesh UV 覆盖内，并排除单侧 UV 边界及四像素保护带；这不能证明无重叠岛、无岛内设计接缝，也不能由纹理区域确定具体身体部位。全部裁片 `tileable=false`。

以下源纹理均核验到 build `20261016_66da2b09`；D 是 BC7 sRGB，N 是 BC5 Linear，P 是 BC7 Linear。BC5 只有 RG 为 authored 通道，检查 PNG 中 B=0/A=255 是填充值。所有绑定的 D/N/P 的序列化 ST 均为 `(1,1,0,0)`；本批不涉及非单位 ST 的转换。

| 编号 | Prefab / 实际 Mesh / Material（slot 均为 0） | 绑定的纹理前缀（D/N/P） | Unity UV0 矩形 `[u0,v0,u1,v1]` | PNG 矩形 `[left,top,right,bottom)` | 私有检查图 |
|---|---|---|---|---|---|
| L1 | LifengFormal / `S_actor_lifeng_cloth_01_lod0` / `M_actor_lifeng_cloth_01` | `T_actor_lifeng_cloth_01` | `[.7578125,.625,.8203125,.6875]` | `[1552,640,1680,768]`，128² | [sample02](../../Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/source-survey-final/M_actor_lifeng_cloth_01/sample-02/channel-contact-sheet.png) |
| A2 | ArdeliaFormal / `S_actor_ardelia_cloth_02_lod0` / `M_actor_ardelia_cloth_02` | `T_actor_ardelia_cloth_02` | `[.9140625,.578125,.9765625,.640625]` | `[1872,736,2000,864]`，128² | [sample03](../../Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/source-survey-final/M_actor_ardelia_cloth_02/sample-03/channel-contact-sheet.png) |
| K1 | AkekuriFormal / `S_actor_karin_cloth_01_lod0` / `M_actor_karin_cloth_01` | `T_actor_karin_cloth_01` | `[.140625,.1640625,.203125,.2265625]` | `[288,1584,416,1712]`，128² | [sample01](../../Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/source-survey-final/M_actor_karin_cloth_01/sample-01/channel-contact-sheet.png) |
| L2 | LifengFormal / **`S_actor_lifeng_cloth_03_lod0`** / **`M_actor_lifeng_cloth_02`** | `T_actor_lifeng_cloth_02` | `[.115234375,.037109375,.130859375,.052734375]` | `[236,1940,268,1972]`，32² | [sample01](../../Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/source-survey-final/M_actor_lifeng_cloth_02/sample-01/channel-contact-sheet.png) |

L2 可容纳的安全区域仅 32²，未放大后当成 128² 原图证据。最后一行的 Mesh03→Material02 是实际 GUID 引用，不能按编号猜配。

## 实际通道和新组合

下表为不拉伸、不调色、不滤波的原值 byte min…max。D.R 处于 sRGB 编码域；N/P 为线性数据域。P 的 R/G/B/A 分别是 metallic、reflectivity、shadow/AO、smoothness；通道语义与源码消费见 [材质叠层](02-MaterialStack.md)。

| 区域 | D.R / D.A | N.R / N.G | P.R / P.G / P.B / P.A |
|---|---|---|---|
| L1 | 33…109 / 255 | 3…249 / 18…232 | 0…1 / 254…255 / 152…255 / 0…178 |
| A2 | 54…247 / 255 | 0…255 / 13…238 | 0…1 / 254…255 / 252…253 / 8…192 |
| K1 | 72…147 / 255 | 44…192 / 64…254 | 0…1 / 254…255 / 42…235 / 60…134 |
| L2 | 62…84 / 255 | 127 / 127 | 0 / 255 / 255 / 238…239 |

- **L1：微小斜交起伏与曲线光滑度条带分工。** N.R/G 的细斜交结构贯穿选区，P.A 在细结构之上另有宽窄相间、方向逐渐改变的曲线条带；Base 中也有更宽缓的弯曲色带与一条深色分区。它适合指导自有资产把微法线、装饰色带和粗糙度带分别绘制。P.A 条带的方向是纹理空间图案，不能据此宣称启用了各向异性 BRDF。
- **A2：细胞状光滑度和缝线分层。** P.A 明显出现细密、不规则多边形/细胞状明暗；N 同时包含细小起伏、轮廓凹凸和缝线。可以据此设计“皮革感”原创粗糙度，但本证据不鉴定它是皮革，也不将所有 N 高频都认作织纹。选区含设计缝线，本身不是干净的平铺 master。
- **K1：细斜交底纹叠加较宽肋带。** Base 与 P.A 都有规则斜交明暗，N 在细纹之外还有横向分段起伏及纵向拼缝。适合把细织纹与更宽的技术布/拼接结构分层，避免只用一张同幅度噪声同时驱动所有通道。
- **L2：高光滑度不要求细法线或 Coat。** 这一小片 D 是平滑颜色变化，N.R/G 恒为 127，P.A mean 为 **0.936194**、std 为 **0.001742**。P.R=0。它是本次的平滑、非金属、无 Silk/Coat 分支对照；不能把较亮较窄的高光自动解释成涂层。

相同的 `H=x−Gaussian(x, sigma=2px)` 统计支持这些区域存在高频变化：L1 的 N.R/N.G/P.A 的 H/std 分别为 .923/.996/.798；A2 为 .580/.927/.738；K1 为 .517/.316/.952。RMS 取去掉六像素边界后的值，方法继承 [首批裁片](05-ReferenceFindings.md)。这些是各通道自身的频率比例，不能跨通道排序渲染贡献。L2 仅 1 byte 的 P.A 残差即便 H/std=.975，也不能被解读为显著微图案。

## Silk、Coat 与实际消费者

四组代表材质都没有 `_SILK_STOCKINGS` 或 `_CLEARCOAT` keyword，`_UsePackedMap=1`、`_UseBumpMap=1`，Silk/Coat mask 均未绑定。共同 Silk 参数按完整属性后缀记录如下：

| `_SilkStockings…` | 四组代表材质的值 |
|---|---|
| 无后缀 / Advance / AnisoDirection | 0 / 0 / 0 |
| MinAffect / MaxAffect | .05 / .9 |
| SpecularInt / SpecularFalloff | 5 / .8 |
| SpecularMinAtMinWetness / SpecularValue | 0 / 2 |
| Color / DryColor / WetColor | `(0,0,0,1)` / `(1,1,1,1)` / `(1,1,1,1)` |

它们的 `_ClearCoat / _ClearCoatSmoothness / _ClearCoatMetallic / _ClearCoatNormalMode` 为 `0/.95/0/0`；K1 例外是 `0/0/0/0`。ClearCoatColor 均为白。分支关闭时，保存着 Silk 强度 5 或 Coat smoothness .95 并不能证明这些层参与渲染。

又核验了两个边界案例，均有本次 [私有来源报告](../../Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/source-survey-final/survey-report.json)：

| 材质 / 实际 Mesh | 当前完整相关参数差异 | 可证明的结论 |
|---|---|---|
| Ardelia Cloth04 / **Cloth06** | `_SILK_STOCKINGS`；Silk=1、Advance=0、AnisoDirection=−.658、Min/MaxAffect=0/.9、SpecularInt=0、Falloff=0、MinAtMinWetness=1、SpecularValue=−1.39；SilkColor=`(.22352937,.19424832,.19215682,1)`，Dry/WetColor 均白；Coat=`0/.95/0/0`、颜色白；BumpScale=1.29 | [EndfieldSilk.hlsl](../../ZMD_URP/Runtime/Shaders/EndfieldSilk.hlsl) 的 intensity 含乘数 SpecularInt，因此这里新增丝光瓣强度为 0。视角染色仍可执行。不能拿其非零 AnisoDirection 作为新“缎面方向高光”正例。 |
| Ardelia Cloth05 / Cloth05 | `_CLEARCOAT`；Coat=`1/.908/1/1`、颜色 `(.6579857,.552125,.875,1)`；Silk 参数等于上表共同值；UsePackedMap=0、Metallic=.768、Roughness=.595；没有绑定 P 或 CoatMask | 这是有颜色、偏金属的 Coat 参数对照，不当作新增皮革/布料身份。D/N 仍实际绑定 Cloth01，且 ST 为单位值。 |

Ardelia04 的 D/N/P 实际绑定 `T_actor_ardelia_cloth_03_*`，D/N/P ST 均为单位值，SilkMask 未绑定，CoatMask 也未绑定。Ardelia05 的 D/N ST 亦为单位值。没有绑定的 mask 不存在可报告的纹理 ST；其 Material 空槽保存的 scale/offset 不能冒充采样证据。

这两个材质都引用当前导入的 [EndfieldCharacter.shader](../../ZMD_URP/Runtime/Shaders/EndfieldCharacter.shader)，其 ClearCoatMask 默认白。当前 [EndfieldLighting.hlsl](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl) 在 native cloth + `_CLEARCOAT` 条件下采样该 R；因此 Ardelia05 在此实现中使用默认覆盖，不是已验证的 authored 微涂层遮罩。NormalMode=1 选择映射后法线。这里仍只是导入材质与当前消费者的关系，没有本次实际游戏帧的材质绑定或光照结果证明。

## 复查、复现与边界

- [最终 survey report](../../Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/source-survey-final/survey-report.json)：6 个材质 / 17 块裁片，全部通过；验证缓存中 118 个来源/裁片文件重验，66 个裁片/元数据快照通过，裁片与原 PNG 矩形像素一致。
- [实际 Renderer/材质/参数清单](../../Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/source-survey-final/material-inventory.json)：保留全部相关 floats、colors、texture GUID 与 ST。各材质子目录的 `source-evidence.json` 包含精确 Prefab/Mesh/Material SHA、UV 与索引；`sample.json` 包含 texture GUID、payload/PNG SHA、build、原像素矩形及所有通道统计。
- 初次候选提取中的 Pelica01/02 因 UV 离开 `[0,1]` 被拒绝，保留在私有 `source-survey-v2` 的 PARTIAL 报告中；没有擅自 modulo UV 后声称具备正确区域。最终报告只包含可完整核验的材质。

| 最终文件 | SHA256 |
|---|---|
| `survey-report.json` | `8aca5ff9f052f11bd91f61c3870be715153952534117611ae413f38581258180` |
| `material-inventory.json` | `ecf421e10a134974b28667e16236b66d9dad74326dc5bd397d776bc01692d3c2` |

复现需使用新的私有输出目录，不能覆盖既有证据。例如：

```powershell
python HoZmdTextureResearch/Tools~/survey_surface_sources.py --output Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/new-survey --material M_actor_lifeng_cloth_01 --material M_actor_ardelia_cloth_02 --material M_actor_karin_cloth_01 --material M_actor_lifeng_cloth_02 --material M_actor_ardelia_cloth_04 --material M_actor_ardelia_cloth_05
```

公开包只增加研究文字和工具；原始图、裁片、通道预览和来源报告均位于 UPM 根外的 `Tests~/HoZmdTextureResearch/LocalReports`，不随包分发。原创表面实验应重新制作无缝图，再用独立模型和固定光照逐层 A/B；本页没有生成或授予原角色 atlas 的可再分发素材。
