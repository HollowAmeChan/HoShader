# 原切线恢复、HairT 接槽与实际预览边界

日期：2026-11-15。按当前优先级先校正普通材质输入，暂停深入投射阴影、角色预深度和独立 Feature。本文区分输入正确、保存/重开正确、局部画面变化与原游戏视觉等价；本轮没有重新操作游戏或抓帧。

## 已进入实际保存场景

隔离工程为 `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject`，场景为 `Assets/EndfieldPreview/EndministratorPreview.unity`。角色仍使用真实模型、骨架和三段动作，原资源与报告只保留在忽略目录。

- Hair01、Cloth02/03/04 使用仅替换原始切线的独立 Mesh 资产。FBX、导入设置及其余 Mesh 通道不改。
- 后续 Cloth01 也已接入：使用同FBX的独立关闭焊接副本恢复被合并的N/UV角点，再clone替换原切线，原FBX/importer仍不改。实际构建、重开及独立落盘复核通过；详见 [Cloth01SurfaceGeometry.md](Cloth01SurfaceGeometry.md)。
- 同一个头发 SkinnedMeshRenderer 恢复 Hair/HairT 两材质槽，共用原网格、骨骼与 rootBone，不复制第二个角色/renderer。
- 原生 HairT 单独按真实原名导入，6 个所选 Forward 槽全部绑定原始 GPU Texture2D 和 ST。Native SpecRamp 消费 `_SpecRampMap`，不是 legacy `_HairRSMap`。
- 保存场景中 renderer cast、灯光阴影和 URP 主/附加阴影支持保持关闭，renderer 中仍为零自定义 Feature。包内原生 caster 和外部输入接口保留。
- 预览控制器的真实 `Start` 和面罩显隐入口也保持 `_MaterialType=5` 的未接影卡关闭；几何面罩仍可显示/隐藏，不禁用骨骼或角色对象。
- 默认显示仍是持久 Neutral 临时适配；没有把本轮离线原 LUT 候选伪称为已安装的原后处理。

## 切线为何需要恢复

原 FBX 的12个 geometry 都有 normals，但没有 tangent layer；Unity 使用 CalculateMikk 重算。原程序的真实 packed basis 位于 NORMAL.x 的32位数据：bit30选择压缩分支，三个10位字段分别恢复 oct normal 和 diamond tangent angle，bit31为手性。stride0 的 TANGENT 仅是未压缩回退，不能作为实际原切线。

两次提供帧的20个对应 draw，VB0 packed32 与原 bundle 数据逐字节一致。静态原网格到实际导入网格通过精确 P/UV 和完整有向三角形匹配，坐标变换为 `(-x,z,y)`、det=+1，UV不变；原/目标均采用 `B=cross(N,T)*W`，因此保持 W。

| 当前导入网格 | 切线最大方向差（恢复前） | >5° 顶点 | W 不同顶点 | 当前处理 |
|---|---:|---:|---:|---|
| Hair01，7908顶点 | 179.087° | 193 | 10 | 仅替换 T |
| Cloth02，470顶点 | 8.537° | 3 | 0 | 仅替换 T |
| Cloth03，1548顶点 | 10.137° | 21 | 0 | 仅替换 T |
| Cloth04，7811顶点 | 157.705° | 126 | 1 | 仅替换 T |
| Cloth01，旧焊接导入27301顶点 | 旧网格不作无歧义重排结论 | — | — | 后续以独立验证的27317顶点no-weld基底恢复N/UV/T，见后续记录 |

Hair原源网格7900顶点，当前导入7908是拆顶点结果，索引仍27615；不能混用两种计数。Cloth01 的 FBX 保留原序属性，但旧焊接导入在22个非零面积三角形出现23个角点的属性重分配，涉及10个旧导入顶点：8个三角形有法线异常，14个有UV异常。这是四网格修复时的历史边界；后续仅更换副本GUID与weldVertices的隔离实验已确认关闭焊接后101994个角点均恢复正确，不把Cloth01套入仅替换T的四网格路径。

`EndfieldOriginalTangents.Configure(actor, generated, results)` 只在隔离 DTO 存在时启用。先完整核验来源、实际导入通道、逐角点映射与四个内存 clone，再创建 `generated/Meshes/<renderer>_NativeTangents.asset` 和绑定。拒绝覆盖已有未知资产；失败回滚，不修改原 FBX。保存前后 immutable fingerprint 覆盖非T顶点属性/布局、索引、submesh、骨骼权重、bindposes和blendshapes；四份均相同。侧车与数学解码比较逐 float32 位一致，导入后新T误差及W差为0。

**精度边界：**恢复采用原VS公式的确定性 double 数学解码，最后转为float32；CPU C# 与 Python 的70,948个float组件逐位相同，不等于已经重放原 GPU float32 的每个舍入操作，也不等于原游戏同帧动态 TBN。

## HairT 的常规状态与管线边界

原 renderer 的 slot0 为 Hair、slot1 为 HairT，当前 FBX 丢失第二材质连接。两帧 HairT draw 都重复完整同一头发索引，故单 submesh/双材料恢复源结构即可，不凭空构造独立子网格。

| HairT 源状态 | 保存值 |
|---|---:|
| Surface / AlphaClip / AlphaPremultiply | 1 / 0 / 0 |
| RGB Src / Dst | 5 / 10 |
| Alpha Src / Dst | 1 / 10 |
| Queue / ZWrite / ZTest / Cull | 2985 / 1 / 2 / 2 |

Forward 新增独立 alpha blend 与 `_ZTest`，普通材质无需另加 Feature。`_RenderStateMode=1` 保留明确导入的 blend/depth/pass/queue/tag/GI；普通 inspector 重新验证不会把透明 ZWrite1 改回0。主动切换表面预设/同步按钮则转回模式0、常规透明 RGB5/10、Alpha1/10、ZWrite0、ZTest4。高级UI可查看显式状态。

不能把源 opaque 的 Equal3直接搬进没有原预深度的本地管线：当前 opaque 继续保留原有 LessEqual4适配，HairT保留源数值2，由Unity按平台转换，不手动反转成5。原 Hair/HairT 真实帧有不同的 RT0 resource/view 身份，allocation hash相同不足以合并它们；现有帧没有 live state-creation descriptors。

**实际两视图对照没有新增 RGB。** T-only `041256` 与 HairT+显式状态 `041849` 的 scene-linear portrait/source-camera，RGB逐位相同，只有alpha变化。源 opaque 无discard/clip、alphaToMask0；当前同目标 opaque 已写同几何深度，严格Less的HairT可能被挡住，但本轮没有独立统计实际draw/reject，alpha变化也不能唯一归因HairT Forward。不把ZTest改错来制造差异，不宣称补槽已经改善颜色。原预深度、target、under-brow、outline stencil、AutoRim和专用producer继续作为管线待办。

## 播放控制入口的影卡隔离

`optionalVisorRenderers` 同时包含 cloth03 几何面罩和原本禁用的 cloth05 影卡。旧 `Start()` 会调用 `SetVisorVisible(true)`，从而把影卡重新打开。现在检查目标 renderer 的全部 `sharedMaterials`，任一非空材质具备 `_MaterialType=5` 时始终保持 renderer disabled；其余目标继续跟随面罩开关。不根据物体名称猜类别，不更换共享材质，不改变骨骼激活状态。

独立控制器检查在临时 additive scene 中创建真实生产材质和真实 `EndfieldPreviewControls`，调用实际 `Start` 及 true/false/true 显隐路径。检查 type5 位于混合槽、null 槽、反向命名的物体，核对几何显隐、骨骼绑定/变换、非目标组件和共享材质引用。夹具显式验证全部 scratch 物体归属，不依赖多余的场景激活调用；最终销毁临时对象和材质、关闭临时场景，验证原场景根对象/active/loaded/dirty 状态不变。它覆盖真实方法调用，但不冒充另一次 Play Mode/player 行为测试。

## 实际运行与独立复查

以下路径均相对隔离工程 `TestResults/`，历史失败与旧报告保留不覆盖。

| 运行 | 结果与边界 |
|---|---|
| `NativeTangentsPreview-20261115-041256` | 四个clone成功；24幅预览、三动作、Forward/Forward+/Deferred编译及非有限值检查通过，零自定义Feature |
| `NativeTangentsReload-20261115-041640` | 50检查/2次camera request；保存重开raw完全相同，源文件未变 |
| 独立落盘流复查 | 直接解析四个`.asset`顶点流，与旧035450逐位核对P/N/UV/索引、与原数学解码侧车核对T；再与041640导出交叉。Cloth01的P/N/UV/T/索引、原FBX GUID/localID均未变。其它权重等属性引用helper fingerprint，不冒称也已独立反解 |
| `HairTSurfacePreview-20261115-041849` | 第10主体材质已保存；50个实际Forward槽的GUID/ST均匹配；同样完成24幅、三动作及三种renderer模式检查 |
| `HairTSurfaceReload-20261115-042525` | 首次失败保留：测试把native SpecRamp误查legacy HairRS，0次camera draw，源文件未变。只修正测试槽名，不改生产纹理或降低标准 |
| `HairTSurfaceReload-20261115-042849` | 独立HairT保存材质检查95项通过；完整序列化在Validate(false)前后完全相同；Validate(true)只测clone。另51检查/2次camera request通过，保存重开raw误差0，文件未变；增强snapshot核验原身份文件及clone的P/N/UV/索引 |
| `SurfacePriorityVisualComparison-20261115-042310` | 同Builder姿态本地三checkpoint对照。切线恢复有局部高光变化，portrait全幅linear RGB MAE约`3.51e-5`，source camera约`6.02e-6`；不可夸大成整体还原程度。HairT阶段RGB差为0 |
| `HairTSurfaceColorCandidates-20261115-042158` | 两视图×两原LUT、共4个未改原304 DXBC回放；全部有限、冻结源/副本哈希不变。实际打开四图检查直立和姿态；仍是noBloom304候选，不是实帧352/Bloom、active LUT winner或材质完整验收 |
| `SurfacePriorityPreview-20261115-043714` | 最终完整重建完成24幅预览、三动作、三种renderer模式；10主体材质/50实际Forward槽再次核对，GUID/ST全匹配。两视图scene-linear完整RGBA与041849逐字节相同，最后审计元数据和控制脚本变更没有改变静态材质输出 |
| `SurfacePriorityReload-20261115-043903` | 首次控制器夹具在临时additive场景激活断言失败，未运行Start/toggle或camera draw；临时scene/material清理和原活动scene/dirty状态恢复成功。保留失败报告，不能把静态编译当实际通过 |
| `SurfacePriorityReload-20261115-044634` | 修正夹具后实际Unity运行：控制器32检查、4条真实方法显隐记录及全部隔离/清理检查通过；HairT95检查通过；保存重开52检查/2次camera request通过，raw误差0，所有受监控文件哈希不变，原scene仍clean。实际打开重开图复查；这不是原游戏同帧视觉验收 |
| `Cloth01SurfacePreview-20261115-051128` | 独立验证的Cloth01 no-weld基底与原T clone进入保存场景；24幅、三动作及三renderer模式通过。材质/照明输入未调，画面仅局部高光变化；详细几何与显示差异边界见Cloth01SurfaceGeometry |
| `Cloth01SurfaceReload-20261115-051435` | 控制器32、HairT95、重开52检查/2次camera request通过，raw误差0，全部监控文件未改；独立离线核对Cloth01全部非T语义字节/索引/bindposes/shapes、T侧车、实际重开流及scene引用通过，其余四份完整clone资产未变 |

关键摘要：

| 文件 | SHA256 |
|---|---|
| 041256 `original-packed-tangents-import.json` | `77E298EA0A7610A06F1EDAE287495714A6E47830E3E454233DB147ED8D020D48` |
| 独立切线落盘/reload完整JSON | `00AF281AD9A3EB5686AC4D56DD8657382389B2CEEE56501E4457C3DAC3DC0A55` |
| 042849 `hairt-material-checks.json` | `658E8D44306F007767460B4C672BB6465D70B021E6D9F7728FB2FCE4BF2F9904` |
| 042849 `surface-preview-reload.json` | `F86D477C81D6EC81BA020E8691D27F2C373338FBBDE21ACAD34521CB28FAAED0` |
| 043714新50槽逐项JSON | `E66CA02BCFED9EFCFA4148F2607091CD158EB0F59EDA3C5201A3ED47E14159CE` |
| 044634 `preview-control-checks.json` | `7EAD6A2D1B282A493C80408C8F25D457E59C87E024891FBE0F3FC75E85C4475D` |
| 044634 `hairt-material-checks.json` | `F4022DB4424FBE55C7D0D8D3FC375B1C247934DD28B3379C87739AE544B28350` |
| 044634 `surface-preview-reload.json` | `4EC98292F08AA70F7EA572A09885E0D652A40D6F1423E0DB17DBDF4E0870495D` |
| 新4份颜色候选`results.json` | `E6438AAA2EBAE330AB8F0B1657B385653AD92086655201EC7C73515A820060F5` |

完整切线源/映射/CPU解码/落盘独立审查位于 `Tests~/ZMD_URP/Research/SurfaceChannelAudit_20261115/`；HairT边界说明位于 `Tests~/ZMD_URP/Research/HairTMaterialReview_20261115/HairTIntegrationReview.md`。这些本机原始证据不复制进UPM。

Cloth01导入接缝与切线恢复已完成受控接入，未据此认定原游戏视觉一致。下一优先级仍是原实际使用的颜色与常规效果：隔离真实显示变换、核对目标镜头和带动作时的细节。投射/角色阴影、HairT目标和深度生产阶段保持待办；不用硬开Emotion/Stroke/VFX零贡献分支凑“全图使用”。
