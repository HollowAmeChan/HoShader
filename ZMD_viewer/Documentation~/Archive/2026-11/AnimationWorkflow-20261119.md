# 动画获取、验证与发布

动画获取与可播发布分开：非空 `.anim`、ACL 解码成功或结构审计通过，都不足以证明
它能驱动当前 FBX 骨架。只有绑定状态以 `verified` 开头且对应 Animator state 存在的动作才允许播放。
本页保留可复现流程；2026-11 导出库存、完整路径和逐次审计见
[动画历史快照](AnimationWorkflow.md)。

## 当前来源与状态

| 来源 | 用途与边界 |
| --- | --- |
| 用户 `ENDMINF/Anim/chr_0003_endminf_uimodel.fbx` | 26 个原始 take；游戏 build 未知，保留实测 `useFileScale=false` 导入合同 |
| `PreparedOriginal` | 保留 overview loop、relax special 02、team idle 01 三个基准动作及其 GUID，不重烘 |
| VFS build `20261016_66da2b09` | 当前 build 原始动画证据；尚未通过当前骨架绑定，不能用于发布 |

当前 **24 个可播动作 = 3 个保留基准 + 21 个历史 FBX 派生动作**。
`happy_loop_additive` 和 `idle_loop_additive` 是分层动作，不作为独立姿态。
过渡动作按 single-shot 提供，不虚构原 UI 状态机排序。
当前 build 原生 VFS 动作的 **可播数仍为 0**；历史导出库存不并入这 24 个。
已有 Player 采样的证据与边界见 [Validation](../../Validation.md)。

## 在唯一工程导入

使用 `D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`，
Unity `6000.3.15f1`。先保存并关闭该工程和 Player，再从 HoShader 仓库执行：

```powershell
& ./ZMD_viewer/Tools~/Viewer.ps1 -Action Motions
```

Editor 菜单入口为 `HoShader > Endfield Viewer > Import original Endministrator motions`；
底层方法为 `HoShader.ZMD.Viewer.Editor.EndfieldMotionImporter.ImportAll`。

| 输出 | 内容 |
| --- | --- |
| `Assets/EndfieldPreview/Viewer/Endministrator.asset` | 角色与可播动作定义 |
| `Assets/EndfieldPreview/Viewer/Motions/*.anim` | 验证通过的额外派生动作，本地忽略 |
| `TestResults/ViewerAnimations/motion-catalog.json` | 来源 hash、接受 / 排除 / 拒绝项、逐 clip 绑定与变形测量 |

Importer 通过显式反射定位本地已验证的 `EndfieldRestDeltaRetargeter`。
生产 UPM 不依赖本地测试 assembly 或私有源资产；适配器缺失时明确失败，
不回退为直接复制不兼容的局部 TRS。工程位置与包边界见 [Guide](../../Guide.md)。

## rest-delta 转换与验证

物理世界 bind delta 按以下合同转换：

```text
T(t) = C * S(t) * inverse(S(reference)) * inverse(C) * T(rest)
```

`C` 来自解剖 rest frame，不是假定 yaw；源 reference 来自跨 mesh 核对的 skin
bindpose，不使用源 prefab 中无关的默认姿态。
适配器检查主 rest 对应、局部 TRS 重建、世界位置及 13 个 off-grid 求值点；
通过 `finally` 恢复两个 rig，防止一个 take 的末姿态污染下一个 take 的 rest。

60 Hz 源 take 经非线性转换后可能需要更密的 bake。
仅 off-grid 插值精度失败才依次尝试 120 / 240 Hz；每次仍使用 **5 mm** 门槛。
临时源 clip 只改采样元数据，不改原 key 或源文件。
单位、层级、shear 等失败直接拒绝，不能通过放宽精度重试；实际 bake Hz 与次数写入报告。

Importer 另查全部 binding path / component、有限 key 值、七个蒙皮姿态、
非零顶点运动和米制人体 bounds。新旧 rig 的次级 / corrective bones 不完全相同：
只使用已有独立证据的 alias，未匹配 deform bone 保持在匹配祖先下的局部 rest。
MC1 是单独的实时次级物理层；此转换不恢复缺失的 IK、LookAt、Timeline、挂件或表情。

## 整批发布与缓存

候选生成期间 clip 保持 transient；整批无拒绝项且至少有 12 个已验证 standalone
motion 后，才写入 clip、扩展既有 controller 并更新 profile。
保留既有 baseline state 和 default motion，不逐个提前发布候选。

拒绝发生在发布前时，既有 clip、profile、controller 和成功 catalog 保持；
拒绝报告单独写入：

```text
TestResults/ViewerAnimations/Rejected/motion-catalog-<UTC timestamp>.json
```

报告保留 `candidateClipCount`、逐项原因及 `publicationStatus`。
成功发布前的 catalog 另存 `TestResults/ViewerAnimations/History`。
该拒绝门禁在 **2026-11-16 仅完成静态审查**，尚未故障注入实跑；
也不承诺发布写入已经开始后发生中断时的事务回滚。整理文档没有重新导入或重烘动作。

缓存必须同时匹配源 / 目标 FBX SHA256、双方 importer `.meta`、
两份本地 adapter 源码、viewer importer 源码、Unity 版本和输出 `.anim` SHA256。
任一变化使缓存失效；命中缓存仍执行精确 binding 与七姿态蒙皮检查。
不得仅凭同名 clip 或文件存在跳过验证。

## 复用解包工作区

`Tools~/Extract-Motions.ps1` 包装 `D:/ZMD_unpack` 已验证的版本感知工具，
不在 Viewer 里另写 VFS 或 ACL 解码器。以下为女管理员 UI / relax / team 的选择示例；
运行前确认 build、VFS 和 hierarchy closure 相互匹配：

```powershell
& ./ZMD_viewer/Tools~/Extract-Motions.ps1 `
  -UnpackRoot 'D:/ZMD_unpack' `
  -BuildRoot 'D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09' `
  -HitReport 'D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/endminf_all_string_hits.json' `
  -CharacterToken 'endminf' `
  -VfsRoot 'E:/Arknights Endfield bilibili/games/Endfield Game/Endfield_Data/StreamingAssets/VFS' `
  -HierarchyClosure 'D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/endminf_uimodel_closure' `
  -ClipExcludeRegex '^(?!A_actor_endminf_(?:ui_|uiteam_|relax_))'
```

1. `map_character_animation_bundles.py` 把 build 专属 string hit 映射为 logical Bundle；
   仅引用动作名不能证明 Bundle 拥有该 clip。
2. `extract_vfs_files.py --all-groups --require-all` 只读请求记录，按版本解码并逐个核对
   decrypted MD5；缺失请求 Bundle 即失败。
3. `export_endfield_character.ps1` 联合候选 Bundle 与原 hierarchy closure；
   复用原 ACL / semantic path 解析，排除 `A_fx_*`、`P_*` EffectAnimation。
4. `catalog_extracted_motions.py` 流式审计实际 YAML，保存来源 CAB / Bundle / PathID、
   SHA256、曲线、时长、未解析 hash、有限值和完整 event block。
5. 角色专用 bind-space 转换与 Unity 蒙皮检查通过后，才可提升为 playable。

每次使用新输出目录，保留旧证据。允许输出位置仅为以下根下的**新命名子目录**：
`D:/ZMD_unpack/work`、`D:/ZMD_unpack/output` 或包内忽略的 `Tests~/RawMotions~`。
工具在建目录前规范化绝对路径，拒绝生产源码 / 文档路径、越界及 symlink / junction
祖先；不能把允许根本身当运行目录。此 safelist 不受可配置 build / tool 根影响。
宽泛 `endminf` token 还会匹配 NPC、unmasked、dialogue、constraint，不能视为同一 rig。

## 原始 catalog 与新角色合同

原始与派生 catalog 均标记 `zmd-viewer-motion-catalog-v1`，但证据含义不同：

- 派生 catalog 的 `motions` 使用 verified binding，`playableClipCount` 记录已发布结果。
- 原始 catalog 始终 `playableClipCount=0`，结构通过也不自动晋升。
- CAB + PathID 标识原始对象；PathID 使用十进制字符串，避免 64 位 JSON 精度损失。
  clip 名称保留为来源与显示信息，不能用同名去重身份。
- 中断输出以 `--source-graph ... --extracted-directory ...` 单独审计，
  标记 `interrupted-export-inventory-only`；`terminalExportAccountingAvailable=false`、
  `failedClipCount=null`，不伪造完成报告。

每个新角色需独立的 build 来源、模型 / hierarchy closure、源与目标 rest、
attachment 分类、clip catalog 和播放测量。
不能套用女管理员 alias，也不能将 Generic clip 当作 Humanoid muscle clip。
查看器只消费通过的 definition；材质和渲染技术仍由唯一 `ZMD_URP` 实现。

## 展示特效序列与原生粒子

特效不能作为普通身体动作导入，也不能依据单帧把所有部件永久挂在角色上。
接入时分别恢复原 Animator state → clip → `AnimatorBehaviourPlayEffect`、
`EffectSetting` 的 delay / duration、挂点和 follow / finish 标记，以及每个
`EffectAnimation` 的开始 / 循环 / 结束片段。

赛希 `chr_0011_seraph` 当前 build 的源证据已恢复：

| 触发动作 | 原状态与部件 | 原数据边界 |
| --- | --- | --- |
| `A_actor_seraph_ui_overview_start` | `Overview.FromOveview`；四个 `P_fxui_seraph_overview_start_01..04` | 空挂点、stationary、退出状态结束；不是 overview loop 常驻物 |
| `A_actor_seraph_ui_overview_to_weapon` | `Weapon.FromOverview` / `Weapon.FromEquip`；funnel 与 misc 两件 start | 挂点分别 `Funnel_Point_001`、`wep_R` |
| `A_actor_seraph_ui_weapon_to_overview` | `Overview.FromWeapon`；上述两件 end | 各自原延迟与持续时间 |
| `A_actor_seraph_ui_weapon_to_eqiup_01` | `Equip.FromWeapon`；上述两件 fromEquip end | 保留原命名；不能按名字猜另一个动作 |

四件 overview 部件共 111 节点、52 原生 ParticleSystem、46 MeshRenderer、
67 材质。共用动画长 `4.6666665 s`，但 EffectSetting duration 为 `6 s`；
不能在 clip 末帧提前截断剩余粒子。六件武器部件另含 18 ParticleSystem，
其闭包没有 Animator 或 AnimationClip；需使用粒子本身的时间，而非虚构额外动作。
这些是原始库存和调度证据。四个 overview 根现已完成下文的正式 Viewer 接入与
多时刻渲染；六件武器部件不因此视作已经接入，完整原游戏序列仍未验收。

### 原始曲线保持身份与插值

历史 AnimeStudio 导出 `.anim` 不能直接用于特效验收：其 `FloatCurve.Equals`
忽略 script PPtr，会把同路径、同属性的两个不同 MonoBehaviour 合并；
非 Transform streamed float 曲线还会丢弃原三次插值斜率。
赛希 `all/post` 的 RadialBlur 与 ChromaticAberration 都使用 `_intensity`，
正好触发该身份冲突。不能仅替换 `script_<hash>` 字符串后宣称完整。

`Tools~/extract_effect_curve_channels.py` 从完整原始 TypeTree 证据读取
streamed / constant 通道，保留精确 CAB + PathID、script 身份、四项三次多项式
系数、incoming / outgoing derivative 与 step 标记。材质属性依据原始保存字段的
CRC28 恢复，纹理 `_ST` / `_TexelSize` 依照各实际纹理槽补入候选。
不唯一的字段和未解析路径均不能猜绑。

```powershell
python ./ZMD_viewer/Tools~/extract_effect_curve_channels.py `
  --evidence 'D:/ZMD_unpack/work/seraph_20261116/fx-prefab-evidence-v2' `
  --clip 'A_fx_seraph_ui_overview_gfx_start_01' `
  --output '<新的本地输出文件>.json'
```

该源 clip 完整计数为 204 个 binding、260 个标量通道
（203 streamed + 57 constant）；两个 post script 分别保留。
39 个 binding 涉及的 18 个 path hash 尚未找到精确节点，继续保留为缺口。
离线 16,470 个 off-grid 点的 Hermite 与原多项式最大绝对差为 `9.87e-7`；
这是标量数学检查，不是 Unity 导入、后处理或渲染等价检查。

### 原生序列化迁移探针

`Tools~/prepare_seraph_fx_sources.py` 将四件 overview 的完整原层级、组件 JSON、
材质证据和状态调度写入唯一工程的 `Assets/EndfieldLocal/Seraph/Effects/Original`。
它拒绝覆盖不同内容，原游戏载荷仍处于本地忽略目录。
完整 `exact-curve-channels.json` 另由上述通道导出器生成；
`Tests~/Editor/EndfieldSeraphEffectProbe.cs` 消费它创建临时源空间层级，
通过 `EndfieldNativeSerializedJson` 按当前 `SerializedObject/SerializedProperty`
类型逐字段写入原粒子模块，并输出原生 serializer 快照。不能直接用无版本的
`EditorJsonUtility.FromJsonOverwrite` 搬运旧原生类：裸 JSON 会被静默忽略，
即使补上类封套，缺失版本号仍会触发 delay / burst / scalingMode / Color 的错误迁移。

探针所有 Renderer 都被关闭，且不写入正式场景或发布 prefab。
这一步检查的是版本迁移与有限数值，缺失的 HGRP shader、post 组件、对象指针、
角色导入坐标转换及完整激活历史均需独立验证。
入口是 `HoShader.ZMD.Viewer.Tests.EndfieldSeraphEffectProbe.Run`；
使用环境变量 `ENDFIELD_FX_RESULTS` 指定新的空结果目录。

```powershell
python ./ZMD_viewer/Tools~/audit_effect_migration.py `
  --inputs '<唯一工程>/Assets/EndfieldLocal/Seraph/Effects/Original/source-reconstruction.json' `
  --probe '<结果目录>/probe-report.json' `
  --output '<新的迁移审计文件>.json'
```

比对器核对输入和逐组件 SHA，分别报告共享字段数值偏差、原生缺失字段和未解析
指针；保留 dormant 模块的原载荷，但不以其非激活数值变化冒充当前效果差异。
有限模拟或字段读回通过，都不能自动将 `renderParityVerified` 提升为真。

Unity `6000.3.15f1` 的第三轮探针 `FxMigration3` 已实际执行：196 个原生组件、
52 个 ParticleSystem 的主参数门禁通过；24,477 个有效共享字段匹配、数值差异 0。
68,175 个禁用字段与 7,732 个 Gradient 无效尾槽分别列出。仍有 2,199 个
缺失源字段和 144 个未绑定 PPtr，前者包含 HGRP fork 的 per-renderer lighting /
outline、粒子 alive-distance 等字段；不是完整 fork 组件等价。未绑定的 46 个
mesh / 98 个 material 引用由后续身份绑定工厂处理，不能计入本探针已完成项。
1 秒源空间模拟的四组粒子数为 10 / 0 / 1 / 124；这仅证明有限模拟有效。

### 原始特效色彩与局部预览

`Tools~/prepare_effect_material_contracts.py` 以捕获中的 VS / PS 成对 runtime hash、
原 Shader parameter entry 和 DXBC SHA256 锁定五组 `ForwardOnly`：
2149 / 2152 / 2155 / 2159 / 2182，不靠名字或单个 PS 候选猜变体。
当前四根闭包的 67 材质均进入 `HoShader/Endfield/URP/Effect`：29 个无关键词、
32 个 Sample0、3 个 Sample01、2 个 Sample012、1 个 polar Sample01。
原 polar 变体虽含 ScreenUV keyword，实际 `_UseScreenUV=0`；polar 的活跃 ScreenUV
仍明确拒绝。共享 Shader 后续已补入第二扰动与 Sample1 Weight1 的原表达式，
不再因未消费的残留 `_UseDisturb2` 数值拒绝无采样变体。
71 张实际消费原纹理保留 GPU blocks、全部 authored mip、sampler 与 sRGB 状态；
固定 E01–E06 槽及身份由纹理注册表维护，其中新增 E05 / E06 供 Sample3 / vertex offset。
载荷、每级 mip、捕获 CB pool / slice 和来源文件均校验 SHA256。

材质 Color 使用原生上传转换：低段 sRGB、高于等于 1 的 HDR 段为 `pow(v,2.2)`。
动画保留原 source-gamma 值和三次插值，再在 Shader 内转换；不预先线性化 key。
RGB 先乘覆盖率，Additive 才把输出 alpha 设零。Sample0 UV 的 ST 来自各逻辑槽
权重和，不能直接套 `_SampleTex0_ST`；原零 camera-offset 仍保留 1 mm 位移。
Sample1 / Sample2 按原顺序承接扰动与累计权重，最后一个共享采样提供溶解；
polar UV 必须像原程序一样逐像素求值，不能先在顶点计算后插值。
独立 D3D11 受控实验以未修改的原 PS DXBC 对照实际 production Core，24 组
原材质 / 活跃参数 / UV 控制全部通过，最大绝对误差 `9.536743e-7`；原侧 UV
取自精确原 VS 表达式。实验用合成单 mip 浮点纹理，不证明原模型蒙皮、
authored mip 过滤、深度 / 混合状态或整景画面等价。

后续女管理员精确源审计扩展了 Sample3、polar0 / polar0123、soft intersection、
Fresnel、vertex offset 与无共享采样的纯参数 dissolve。58 份 VFXBaseV2 对应的
83 个原 PS DXBC / production Core 受控 GPU case 通过，位移表达式另有 24 case
通过；7 份 LitEffect、3 份 VFXRefract 继续 withheld。该结果不替代女管理员正常
Viewer 的特效安装或多时刻渲染。误差、原程序身份和完整实验边界集中在
[特效技术审核](../../../../ZMD_URP/Documentation~/TechnicalAudit/04-StageGeometryAndMotion.md#原展示特效序列fx-001motion-003partial)。

`Tools~/prepare_effect_meshes.py --meshes <EndfieldMeshStreams 的 mesh-streams.json>
--output <本地 Effects/Original/source-meshes.json>` 复用解包工具的原 mesh 输出，
验证全部原始二进制和 bundle hash。两个同名 Plane001 保持 CAB + PathID 独立身份；
三张 mesh 的位置 / UV / 颜色 / 索引 / winding 不做 FBX 转换。缺失 COLOR 的两张
mesh 明确以白色适配，尚不证明原运行时 stride-zero COLOR。

`Tests~/Editor/EndfieldSeraphEffects.cs` 入口
`HoShader.ZMD.Viewer.Tests.EndfieldSeraphEffects.Run` 默认使用 `MaterialInputsV3`，
可用 `ENDFIELD_FX_MATERIAL_INPUTS` 指定另一个本地合同目录。
绑定原 PPtr，输出四个 `_partial_source_space.prefab` 和受支持的 `_partial.anim`。
每个动画 Renderer 有独立材质实例；未解析路径、post script、未验证分支及
不支持的属性均进入 exclusions。工厂临时打开唯一场景，但不保存场景或注册 Viewer cue。
本地包装层显式使用 `M*C`、`C=diag(-1,1,-1)`；原 spawn-frame 挂接和 Shader
时钟相位仍未证实，不能把此适配称为原特效完整调度。

该局部预览使用专用 `EndfieldEffectAfterDOF` tag 在原 DoF 后、Display 前绘制，
不参加普通 URP 透明 pass。使用 `ENDFIELD_FX_RENDER_RESULTS` 指定新的空结果目录；
入口会在 1 / 3 秒以 0.02 秒步长重模拟，并对同姿态进行 1600×900 RGBAFloat
Feature 开关 A/B。门禁同时要求无 Shader error、当前相机执行、HDR 全有限以及
非零像素贡献。首轮 `Effects1` 的 stopped 粒子没有发射，已补显式 emission
初始化与固定网格模拟；不能沿用只由卡片贡献通过的首轮标记验收粒子。
2026-11-16 的 `Effects3` 在 D3D11 / Unity 6000.3.15f1 实跑通过，Shader message
为空，98 个 Renderer 启用。早前 `Effects2` 的 6 个 withheld 材质现已移植；
这不表示 67 个材质都在当前取样时刻实际贡献颜色。

| 时间 | 可绘制粒子 | 总特效 A/B 改变像素 | 仅粒子 A/B 改变像素 | 仅粒子最大 HDR 差 |
| --- | ---: | ---: | ---: | ---: |
| 1 s | 125 | 119,682 | 14,993 | 0.876205 |
| 3 s | 126 | 135,017 | 49,223 | 0.998564 |

所有粒子位置与 HDR 均有限，feature 回调属于当前相机。仅粒子对照先禁用全部
MeshRenderer，避免卡片掩盖未绘制粒子。按四根计数分别为 1 / 0 / 0 / 124 与
2 / 0 / 0 / 124；它们使用激活曲线历史与 0.02 秒网格，不等同于迁移探针的
“采终姿、从零整体 Simulate(time)”计数，也不据此证明原完整激活历史。
仅 LastExecutedFrame 或发布了 prefab 不代表渲染通过。A/B 通过仍不自动提升 `renderParityVerified`、
`fullSequenceVerified` 或 `actorAttachmentBasisVerified`。

附加离线采样接口 `ENDFIELD_FX_ADDITIONAL_TIMES` 接受逗号分隔的 0–6 秒时间，
例如 `0.05,0.25,0.5,2,4,4.666,5.5`；默认 1 / 3 秒仍保留并执行原非零贡献门禁。
附加时刻允许原状态自然空白，但仍要求 HDR / 粒子位置有限及当前相机执行。
设置该变量还会对上述新增的 6 个材质逐一暂时关断、恢复原槽，记录每时刻
活跃 Renderer / 粒子、改变像素与 HDR 差，以及是否曾在取样时刻有非零贡献。
材质比较保持其它材质和粒子状态一致；不以合并后的总 A/B 代替单材质可见性。
`Effects4` 已实际运行 0.05 / 0.25 / 0.5 / 1 / 2 / 3 / 4 / 4.666 / 5.5 秒，
九点均通过 finite / 当前相机检查；新增 6 材质中的 5 个至少在一点有独立非零贡献。
随后 `Effects5b` 补采 1 / 3 / 3.63333344 / 3.66666675 / 3.8 / 3.93333340 秒，
六点均通过 finite / 当前相机检查，六个新增材质均有独立非零时刻。native2182 的
`M_fx_seraph_ui_overview_start_02` 绑定 `all/1/S_back1/kaiguan` 的 MeshRenderer，
在 3.66666675 / 3.8 秒单材质关断对照实际改变像素；3.93333340 秒回到零，
与原 binding145 的 `_TintColorAlpha` 窗口一致。该报告证明窗口内局部材质贡献，
仍不证明连续完整序列、原 spawn-frame 挂接、native post 或 Shader 时钟相位。
离散采样不能证明连续 6 秒完整序列。

### 正式 Viewer 与独立 Player

`EndfieldSeraphEffectSetup.InstallMenu` 将上述四个根安装到唯一正式场景，
绑定 `A_actor_seraph_ui_overview_start`。正常 Viewer 的播放、暂停、拖动、循环和切换
共同驱动 `EndfieldEffectTimeline`；该适配器不恢复原游戏跨状态调度。
安装会保存重开并检查四个 cue、52 个粒子系统、98 个 Renderer、camera stage 和 Feature。

身体动作长约 6.6 秒、FX 曲线长约 4.6667 秒、源寿命为 6 秒，分别保留。
曲线末帧之后继续保留粒子寿命，6 秒时清理，不把动作归一化进度拉伸到寿命。
派生 FX 属性 clip 必须在 Editor 中设为 `legacy=true` 后构建；运行时改 flag 不能重新编译
通用属性绑定。`Prepare()` 拒绝非 Legacy FX，角色身体 Animator clip 不改。

当前验证入口为 `Tests~/Editor/EndfieldSeraphEffectPlaybackChecks.cs` 和
`Tests~/Runtime/EndfieldEffectPlayerProbe.cs`。独立 Player 除多时刻 HDR A/B 外，
还检查原节点的 Transform、UV 偏移和透明度实际值，以捕获“粒子非空但属性曲线未执行”。
CLI 为 `Tools~/Viewer.ps1 -Action CheckEffects -Output <新的空目录>`。
当前 `EffectsPlaybackV6b` / `EffectPlayerV6b` 已在共享 Shader 扩展后重跑通过，
Editor 编译覆盖 13 组精确组合的两个 pass；独立 Player 使用保存的 D3D11，
自然播放、循环、暂停、回拖、动作 / 角色切换清理与源属性值门禁通过，运行时错误 0。
实际报告、失败轮次与剩余来源边界见 [Validation](../../Validation.md)。

共享 Effect Shader 依据源 `_RenderTransparentAfterDOF` 选择自定义 beforeDoF 或 afterDoF pass；
一个材质只贡献其中一个阶段，普通 URP 透明 pass 不重复绘制。源材质和原始 shader 分支仍需逐项审核，
新增 stage 并不代表女管理员的 LitEffect、折射、拖尾和屏幕后处理已经移植。
