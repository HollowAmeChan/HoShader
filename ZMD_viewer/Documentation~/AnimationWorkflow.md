# 动画获取、验证与发布

动画获取与可播发布分开：非空 `.anim`、ACL 解码成功或结构审计通过，都不足以证明
它能驱动当前 FBX 骨架。只有绑定状态以 `verified` 开头且对应 Animator state 存在的动作才允许播放。
本页保留可复现流程；2026-11 导出库存、完整路径和逐次审计见
[动画历史快照](Archive/2026-11/AnimationWorkflow.md)。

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
已有 Player 采样的证据与边界见 [Validation](Validation.md)。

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
不回退为直接复制不兼容的局部 TRS。工程位置与包边界见 [Guide](Guide.md)。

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

特效作为独立 cue 接口维护，角色身体动作与特效序列分别审核。当前角色渲染工作已暂停。
已有 cue 定义保留在 `EndministratorEffectCues.json`，原组件、触发状态、时序与局部迁移记录集中到
[特效研究快照](Archive/2026-11/AnimationWorkflow-20261119.md#展示特效序列与原生粒子)
和[女管理员特效审计](Archive/2026-11/EndministratorEffectAudit.md)。

### 原始特效色彩与局部预览

材质分支、GPU 受控用例和局部预览报告见
[归档记录](Archive/2026-11/AnimationWorkflow-20261119.md#原始特效色彩与局部预览)。
恢复工作时按实际角色、动作、挂点、秒数与画面重新验证。
