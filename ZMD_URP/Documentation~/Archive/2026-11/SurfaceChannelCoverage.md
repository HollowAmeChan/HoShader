# 女管理员表面通道覆盖与验收边界

更新：2026-11-15；原 build `20261016_66da2b09`。本表依据初始只读快照及补回 HairT 后的 04:37 完整重建、逐槽复查，区分资源库存、保存绑定、HLSL 消费路径和实际画面验收。**有资源、有消费者或受控测试通过，都不等于角色渲染闭合。** 原资源、原着色器与大体积报告留在隔离目录，不复制进 UPM。

当前优先级是贴图、颜色与常规材质效果，再验证带动作的实际预览。复杂阴影暂缓为待办；暂缓不是已还原，也不阻塞先修正常规输入。表中的“已接”只指本轮核对的绑定、ST、参数和源码消费者，不作为完整效果 PASS。

## 57 / 50 / 10 / 50 / 55 分别代表什么

| 数量 | 统计口径 | 不能据此宣称的内容 |
|---:|---|---|
| 57 | 10 个原 actor 材质全部非空纹理槽，包含其他 pass 与关闭变体的库存 | 57 个槽都在当前 Forward 中生效 |
| 50 | 各材质选定原 Forward PS 实际采样的槽；57−50 的 7 槽属于其他 pass 或关闭分支 | 全 pass 或所有变体已覆盖 |
| 10 | 当前保存的独立主体 `.mat`；已恢复同一个头发 renderer 的 Hair/HairT 两个材质槽 | HairT 已复现原目标、深度与透明合成阶段 |
| 50 | 这 10 个实例对应的原 Forward 采样槽，全部有正确 GUID/ST 和当前 HLSL 消费路径；原来 44 个加 HairT 的 6 个 | 50 个效果都有非零或可见贡献；Emotion 原 Blend=0，当前 HairT 补槽对照 RGB 没有变化 |
| 55 | 当前已映射非空槽的 GUID 全匹配；其中 50 个 Forward 槽的 ST 也全部匹配。比 50 多 Outline×3 和关闭的 Stroke×2 | 55 个槽都被本次 Forward 消费，或资源绑定等于整帧一致；剩下两个 HairBrowMask 属于另 pass |

初始 03:39 只读审计的历史口径为 9/44/47，报告保留不覆盖。更新后的 10/50/55 在 `SurfacePriorityPreview-20261115-043714/channel-audit/surface-channel-audit.json` 复查通过，SHA256 `E66CA02BCFED9EFCFA4148F2607091CD158EB0F59EDA3C5201A3ED47E14159CE`。04:37 的两视图 scene-linear RGBA 与 04:18 输出逐字节相同，既有四份原304颜色候选仍使用相同输入。该逐槽审计仍不是实际 GPU uniform、其他 pass 或原游戏同帧整图验收。真实预览、原切线恢复与保存重开检查另见 [OriginalTangentsAndHairT.md](OriginalTangentsAndHairT.md)。

## 各家族的原槽、通道与当前状态

缩写：RD=`_DiffRampMap`，RS=`_SpecRampMap`，LUT=`_ShadowLutTex`（当前兼容槽 `_SkinShadowLUT`）。RD 使用 RGBA；所选 RS 使用 RGB；skin LUT 读取 RGB，原 A 不消费。

| 家族 | 原纹理槽与通道作用 | 已接范围 | 未闭合或需要保留的边界 |
|---|---|---|---|
| Body | `_BaseMap` RGB×BaseColor、A 为 AO；`_BumpMap` 以 `(R×A,G)` 解 XY，先重建 Z 再缩放 XY，原 B 不消费；RD RGBA；LUT RGB | SkinNative=1、NormalEncoding=1、Bump=.6、Roughness=.742、Reflectivity=.454、AO=1；4 槽绑定与消费者已接 | 捕获 mip 输入已发布；实际模型 TBN 与同帧照明/颜色尚需验证 |
| Face | Base RGB、A 为 AO；`_SDFMask`/CMM RGBA；`_SDFLightmap` RGBA；RD RGBA、LUT RGB；`_HighlightMap` RGB；`_EmotionMap` RGBA；`_OutlineMask` 另 pass | SkinNative=1；源无 NORMALMAP 且空槽，当前 Bump=0；SDF/CMM/RD/LUT/Highlight/Emotion 本地路径已接；Highlight 映射 `_FaceLipMap` | CMM/SDF 部分贡献依赖 CP、screen/role/depth 等 producer；Emotion keyword 开但 Blend=0，动态表情需真实控制；Outline 不属于本次 Forward 验收 |
| Brow | Base RGBA；RD RGBA；LUT RGB | Eye 家族但 EyeNative=0；RD/LUT=1；Bump/Matcap/Highlight/Scattering/Parallax=0，与源一致 | 不应为“补效果”开启源未用分支；整帧对照未完成 |
| Iris | Base RGB、A×BaseColor.A 为 scattering；RD RGBA；`_MatcapTex` RGBA：`tex.rgb×Color.a + tex.a×Color.rgb`，再乘 insideIris | EyeNative=1；Matcap/Highlight/Scattering=1；Parallax=.03、MatcapNormalScale=.9；Matcap 映射 `_EyeMatcap` | Matcap A 是有效混合数据，不能按普通透明 alpha 丢弃；最终几何/视线/颜色仍待实际预览核对 |
| Cloth01–04 | Base RGBA；Bump `(R×A,G)`；`_MetallicGlossMap` R metallic/G reflectivity/B AO/A smoothness；RD RGBA、RS RGB；Cloth04 `_EmissionMap` RGB | Packed/RD/RS/Bump=1；Packed R/A 不再二乘 scalar；Cloth02 透明、Cloth03 AlphaClip=1；Cloth04 EmissionStrength=3，其他=0；Cloth02/03/04 仅恢复T，Cloth01使用独立no-weld基底恢复N/UV角点再换原T | Cloth01实际构建/重开/独立落盘复核通过，局部高光变化很小，不能作为游戏视觉等价；透明排序、目标镜头采样和全帧仍待验证 |
| Hair | Base RGBA；Packed R 为 tangent-frame blend/G reflectivity/B AO/A 次各向异性强度，R **不是 metallic**；`_SplitNormalMap` RG diffuse、BA spec normal；RD RGBA、RS RGB；`_LineMap` R；另有 Outline/HairBrowMask/Stroke | HairNative=1；Packed/HN diffuse/HN spec/RD/RS/SpecularLine=1；Line ST scale=(6,1)、offset=(1,0)；Stroke=0；原 packed 切线已恢复 | 当前选定 Forward 的 6 槽已接；静态切线恢复不等于原游戏同帧动态 TBN；HairBrowMask 无当前消费者，须另 pass；Outline 独立验收 |
| HairT | 原 9 个非空槽：Base、RD、HairBrowMask、Line、Packed、Outline、RS、SplitNormal、Stroke；其中选定 Forward 消费 6 槽 | **已独立实例化并恢复原 hair renderer 的 slot1**，共用网格/骨骼；6 槽 GUID/ST 全匹配；保留原 Surface/Blend/独立 alpha blend/queue/ZWrite/ZTest 数值 | 两次实帧 HairT 与 opaque 的目标身份不同，当前只接普通透明适配。两视图的本地开槽前后 RGB 完全相同，不能称可见效果完成，也不把 ZTest 改错来强出差异；under-brow、目标/深度与专用 producer 保留接口待办 |

Face 的通道细节不能压成一张“明暗遮罩”：

| 原槽 | 通道消费者 |
|---|---|
| CMM R/G/B/A | R 为 albedo-rim mask；G 混合 SDF/geometric/probe 并缩放 specular；B 控制 Skin/Face rim-scale 与 face gate；A 进入 CP8/9 AutoRim gate。消费者存在不代表缺失 producer 时能产生原贡献。 |
| SDFLightmap R/G/B/A | R+G 进入 wrapped grade/secondary-rim gate；B 构造原 diffuse normal 再与 CMM.G 混合；A 的主方向 SDF alpha 进入 punctual face context。 |
| Highlight RGB | 保留 view offset 的 X/Y 与 RGB；原 A 不消费。兼容槽为 `_FaceLipMap`，不是艺术化 `_FaceHighlightMap`。 |
| Emotion RGBA | 2×2 atlas；RGB 替换已 tint 的 Base RGB，权重为 A×Blend；不替换 Base A。原 Index=0、Blend=0。 |

## 仍需完成的常规输入与呈现合同

- **捕获 mip bias 已进入实际保存预览。** 两帧20个真实draw及两份原始CB窗口经严格身份/哈希/位模式核验后，隔离导入器配置profile为−1，Publisher通过独立 `_EndfieldNativeSurfaceSampling=(1,-1,0,0)` 发布到renderer和已有非空index MPB；默认关闭时继续使用camera API/URP回退，不覆盖URP全局。Base/Normal/Packed/Emission/Emotion/Highlight/CMM/Matcap使用原SampleBias，Hair LineMap仍无bias，RD/RS/SDF/LUT固定LOD0。新100 draw/400观测及22项profile/优先级检查（含6次GPU draw）通过；新预览24幅输出、三段真实动作和保存重开50检查也通过，详见下文运行记录。这些结果仍不等于原游戏最终画面一致。
- **五个目标网格的原切线输入已恢复。** 原 FBX 有 12 个 geometry、0 个 tangent layer；原 VS 从 NORMAL.x 的 packed32 解码 basis，并非读取 stride0 TANGENT fallback。Hair01、Cloth02/03/04 通过完整有向三角形及逐角点 P/UV/normal 验证，克隆网格仅替换 T；保存和重开后的 P/N/UV/索引与旧基线逐位相同，T 与原数学解码侧车逐位相同。Cloth01的旧导入有角点属性冲突，后续已使用同FBX的隔离关闭焊接副本恢复全部101994个角点，再clone换T，原FBX/importer未改。05:11实际完整预览、05:14保存重开与独立全部非T流/索引/蒙皮/落盘交叉通过，详见 [Cloth01SurfaceGeometry.md](Cloth01SurfaceGeometry.md)。未宣称原 GPU float32 运算逐位或同帧动态 TBN 等价。
- **HairBrowMask 属于另 pass。** 原 Hair 的 `_DRAW_UNDER_BROW` 需恢复 pass、stencil 和排序合同；选定 Forward PS 本身没有读取这张图，不应随意塞入 diffuse/specular。
- **完整原 post 是 Uber352，不是304。** 原 `BLOOM,VIGNETTE` 路由为 pass/native/parameter=`0/352/64`，PS SHA256 `AB47BE6896022308B646557F6AC329DD1D6AB9750E3DDDE0A4497091EC6B7F49`。现有 NativePost 的受控实现是刻意关闭 Bloom 的304路由（`0/304/16`），不能冒称完整352；352 的 t1 是 Bloom、t2 是 LUT，304 的 t1 才是 LUT。
- 当前预览使用持久化的标准 **Neutral 临时显示适配**，没有另加 EV/contrast/custom Bloom。它不是原 LUT/Bloom，不能用它验收最终材质颜色。原 LUT authored 目标为 N32、1024×32、RGBA16F、non-sRGB；原环境 phase winner、live global exposure、原 Bloom 链和输出编码仍有独立边界，详见 `OriginalPostInputAudit.md`。
- 两视图 × 两份完整原 LUT 的 **原始304无Bloom离线候选** 已在新 scene-linear 输出上重放，位于 `TestResults/HairTSurfaceColorCandidates-20261115-042158/`。这些只是显示变换候选，没有作为默认场景的原后处理，也不认定任一 LUT 为实帧 winner。颜色差异应先隔离显示变换，不能靠乱改 BaseColor、加 EV 或硬开未用通道补偿。

## 保持源值，不为用齐资源而硬开分支

| 项目 | 当前处理与理由 |
|---|---|
| Emotion | 原 Blend=0，静态零贡献正确；动态表情需要真实动画/控制 producer，不能固定设1冒充修复。 |
| Hair/HairT Stroke | 原 StrokeOn=0、无 `_STROKE_ON`；有 StrokeMap 不代表应启用。LineMap 的 SpecularLine=1 是另一条已接路径。 |
| VFX 与彩虹分支 | 10 个源材质 EnableVFXColorAdjustment=0；Cloth SpecRampIridescentMode=0。未实现全部变体仍是覆盖待办，但不能以此强开当前展示零贡献分支。 |
| Iris Emission | 虽保存非零 EmissionColor，源无 `_EMISSION`、UseEmission=0，实际 Strength=0；不为提亮而开启。 |
| Rim 与天气 | serialized `SkinRimOff=1` 不被所选原 PS 消费，实际使用 SkinRimOffScale=.7/FaceRimOffScale=1；不要按名字禁用。DisableRainEffectOnMaterial=0 只表示允许，雨雪贡献仍需原 packed 位与资源。 |
| 颜色上传 | Hair AnisotropyColor2 与 Cloth04 EmissionColor 已按捕获合同处理 HDR 颜色，不再重复转换；Body/Face SDFRimColor 的 authored 值不能直接同 live linear 值比较判错。详见 `ColorTransportAudit.md`。 |

## 本机完整证据与 SHA256

以下为初始只读审计报告位置与摘要，不包含原资源内容。初始审计本身未启动 Unity/游戏；后续实际 Unity 构建、GPU 预览和重开验证另列于上文及 `OriginalTangentsAndHairT.md`，不能混为同一次运行。两阶段均未重新操作游戏或抓帧。

| 完整路径 | SHA256 |
|---|---|
| `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\SurfaceChannelAudit_20261115\surface-channel-audit.md` | `D5294473F01300DED24201E5356612D39F12FD0B8A26D4D2F104A72B13B5725C` |
| `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\SurfaceChannelAudit_20261115\surface-channel-audit.json` | `549DA2DDB5E046E68270BDB64B086BACD6319E4FAD0D773AE0A193A85B3E4C80` |
| `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\SurfaceChannelAudit_20261115\audit_surface_channels.py` | `1573AFA9DAC898D6E7B4697A9D31846C2EC4B2001AD987842EFE100619B61C9C` |
| `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\SurfaceChannelAudit_20261115\hair-cloth-fbx-audit.json` | `1A2E182EFB87BD162B0699F0764D2A981FD3A0EF8A2EB1E83ACCAACCDDAC86F3` |
| `D:\ZMD_unpack\work\live_capture_20261114\character-cb-semantics-20261115-final\character-cb-semantics.json` | `8CC3F3F594149B1FFCFE54E8237367901B6646FACC7FC3983DBD1A15DB04BC12` |
| `D:\ZMD_unpack\work\charinfo_post_recovery\charinfo-original-post-input-closure.json` | `11759133FA65BBB0EE93EC765B79AE3E4967BC6A5FFD2EAE11506B16BD1AD233` |

其中 mip 示例为014649/event78、PS b1 `ShaderVariablesGlobal_raw[26].x`，值−1/uint32 `3212836864`；该 **CB 窗口** SHA256 为 `E03EDCD73C116002CD33FD412F1C2794CDA3A797534B964A96869DE56856FE9D`，不与整份 JSON 的 SHA 混用。FBX 报告中的原文件 SHA256 为 `D43D45125EBD98B73CBD8B811E6F281640AC48C335BD8C227A6A9BD6CE588E4D`；它不包含尚未执行的原切线对照。
