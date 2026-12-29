# 保留原动作，只换一次出场

适用于“第二次副歌再有力些”“拿这版跟原版对一下”“撤回昨天改的左手，第三次副歌别动”。先读[定位与试算](dynamics.md)。只要求分析时停在定位或试算。要生成版本时用 [motion_take.py](../scripts/motion_take.py)。所有路径由工程脚本传入。不要让用户手写清单。

## 按目标选择操作

| 操作 | 输入 | 产物 |
| --- | --- | --- |
| `apply` | 同一份演出清单和通过的 `preview --details` | 重跑选择、约束和目标，调用已安装的 HoDynamics 输出独立版本，校验回读后的文件和报告 |
| `collect` | [edit 或 contact](cli.md) 的磁盘报告、原片和演员 | 归档已验证的成品、计划和依据。保留旧工具的解算结果 |
| `verify` | `take.json` | 对照输入和归档逐文件校验。加 `--engine` 可再次调用 HoDynamics 检查输出包 |
| `place` | 工程快照、明确的时间和演员、已验证的完整原生动画 | 生成对一次使用有效的 JSON。工程脚本核对这份文件后再复制编舞 |
| [`layer`](layers.md) | 同一套定位和版本，另选局部遮罩与混合方式 | 保留主轨，独立覆盖姿势或叠加同帧修正。按改动 ID 静音、恢复或撤回 |

默认在数据工作区执行。命令也可指定 `--workspace`，所有数据路径相对同一根目录。不要把候选放进 Unity 的 Assets。输入可以在原位置，按原相对路径和指纹保留，优先放在已提交的工程副本或只读素材库。缺失、同名改写或外部工具重存后要重新核验。所有输出路径必须是新名字。生成成功的版本以最后写入的 `take.json` 为准，保留整个目录。

## 在工程副本定位

1. 在有 HoUnityTools 的工程，把 [HoMotionSnapshot.cs.txt](../scripts/HoMotionSnapshot.cs.txt) 和 [HoMotionVariants.cs.txt](../scripts/HoMotionVariants.cs.txt) 放进同一个 Editor 程序集，去掉 `.txt`。模板只供工程脚本调用。先保存副本及其编舞、主轨动作。使用要操作的那个场景实例。
2. 用 `File.WriteAllText(path, HoMotionSnapshot.Capture(player, links))` 原样保存快照。`links` 是可选的舞台选角组件，普通工程省略。按[时钟与清单](dynamics.md)设置 `snapshot`、`clock`、`sections` 和 `takes`，不要同时写 `parts`。用 `cuts[].clip` 的完整 GUID 和本地编号作 `clips` 的键，绑定 `performer` 和快照里的 `sha256`。角色显示名不能代替素材指纹。
3. 需要回填 Unity 时，拿**实际导入工程的 .anim** 及配套模型 FBX 做源输入，使用同一个 Avatar 标定。Unity 可能在导入时改写二进制文件。用 `inspect` 核对演员标识、采样率与帧数。时间区间右端排除，源帧号包含尾帧。录制帧率和源动作帧率要分开。
4. 用 `locate` 看每段实际参与的动作。选演员自身左右。要求邻人检查时补齐同时间、同空间的演员再加 `--require-neighbours`。整段替换时，选区内存在叠化、保持姿态、局部层贡献、跨片或换人歧义时，先找出能单独处理且覆盖整段修改的区间。无法确定就停止。

## 生成动作

下面以第二次副歌为例。`$S` 指安装后技能的 scripts 目录。工作区名和文件名由 AI 按工程填写。只在预览得到 `ok`、`candidate` 和 `sourceProxy.audited`，并确认范围及警告符合需求后继续。

```powershell
$P = Join-Path $S 'motion_probe.py'
$T = Join-Path $S 'motion_take.py'
python -B $P preview show.json --role lead --section chorus --occurrence 2 --side L --preset punch --fast --details |
    Set-Content preview-B.json -Encoding utf8
if ($LASTEXITCODE) { throw 'Preview failed' }
python -B $T apply show.json --preview preview-B.json --out Takes/B
python -B $T verify Takes/B/take.json --engine
```

源演员表、时钟、保护段、固定帧、试算目标或所选参数变化会中止输出。重跑时只接受定位与调节参数。可执行文件和写入位置不取自报告。GLB、NPZ 的输出仍保留其源格式。它们需要各自验证过的重定向与回导流程，不能把另一个已导出的 Humanoid 版本当作本次结果。

手型、借姿和局部补帧沿用原工具。对已通过的整段编辑或接触成品可以直接收录，下面两行是相互独立的例子。

```powershell
python -B $T collect edits/left.report.json --source input/dance.anim --rig input/Bind.fbx --actor Dancer --out Takes/Hand
python -B $T collect solved/report.json --source input/dance.anim --actor Dancer --out Takes/Contact
```

`edit` 的 `--actor` 是已确认的源演员，`contact` 使用报告里的演员。接触成品要求写出动画后实际回读达标。多人接触整组保留，不拆出一个人单独替换。裁剪或重采样成品留作对照。短样满意后从原片与原方案重新生成全长版。

## 单次替换

```powershell
python -B $T place show.json --take Takes/B/take.json --role lead --section chorus --occurrence 2 --out tickets/B.json
```

核对脚本退出码后，保留命令返回的 `ticket`、`ticketSha256` 和 `file`。把三者分别传给下面的工程脚本，不要在切换时重新计算一个指纹代替最初收到的值。

- **主轨放了三次。** 槽位和主轨序号选中一次。曲段的出现次数从 1 开始，剪辑与循环序号从 0 开始。也可用 `--slot`、`--seconds`、`--show-frames` 定位。指令同时记下场景演员、Avatar、编舞与动作指纹、源时间、裁剪、速度、偏移和走位方式。重排后重新获取快照。
- **单段循环三遍。** 给 `clock.loopSeconds` 设置一次编舞的实际时长，加 `--cycles 3`。按变换后、尚未回绕的动作秒数选轮次。只在编舞副本上展开所有角色，保留每段偏移。各槽必须从 0 开始、等长并使用原生主轨。含局部层或 VMD 的循环先明确整理为有限编排。展开后把连续的动作时间交给播放器，外层不能继续按旧周期取余。没有轮次信息时不猜测。
- **走位。** 原版已采集 XZ 时，`reference` 传原始绑定 FBX 资产的 Animator，不能使用换装后的场景演员。新动作重采全部走位，保留各片段偏移，默认最大水平差 0.5 毫米。确需改位移时给出单独的验收范围并复查脚底、接缝和队形。使用原生位移时不增加走位曲线。
- **边界。** 直接换片限同来源、同类型、同帧率、等长的完整 `.anim`。带动画事件或对象引用曲线的片段单独处理。首次从 FBX 工作请先建立经核对的独立原生基线。换片不会改变局部层、选角、灯光或摄影机。

```csharp
// 在工程侧 Editor 脚本中。links 可省略，已停止或非循环编舞的 at 可为 null。
var b = HoMotionVariants.Build(player, ticket, ticketSha256, file, reference, links);
var bId = b.id;
var original = b.Original;
HoMotionVariants.Activate(player, b.Asset, at, links);
HoMotionVariants.RestoreOriginal(player, at, links);
HoMotionVariants.Activate(player, b.Asset, at, links);
```

`Build` 只新增编舞、动作与回执，不切换播放器。`Activate` 成功后保留已绑定播放器的采样时间和播放或暂停状态。循环对照时 `at` 必须是当前**未回绕的动作秒数**，例如第二遍 3 秒处给 `一次周期 + 3`。停止的播放器保持停止。工程脚本决定是否保存副本场景。模板不会保存场景、修改原资产或自动接管外部时钟。

## 局部撤回与整场恢复

每个新编舞都在 `Assets/HoMotionVersions/<id>/`，随版本保留 `Editor/revision-*.json` 和 Unity 元数据。记录资产路径和修改 ID。重启后通过 `AssetDatabase.LoadAssetAtPath<HoChoreography>(path)` 打开，`History(asset)` 可查 `Original`、`Parent`、`active` 以及每次改动的角色、剪辑与源帧。不删除上一个版本。

```csharp
// 当前是 A B C，保存的 bId 指向第二次改动。操作后得到 A A C。
var onlyC = HoMotionVariants.Revert(player, bId, links);
HoMotionVariants.Activate(player, onlyC.Asset, at, links);
// 对比撤回之前的版本，或恢复最初的编舞。
HoMotionVariants.Activate(player, onlyC.Parent, at, links);
HoMotionVariants.RestoreOriginal(player, at, links);
```

独立位置可以继续用同一原始编舞的指令。若要在 B 上继续编辑同一次，重新捕获当前编舞并把 B 作为输入。后续修改依赖 B 时先撤回最上层。切换失败时恢复先前引用和采样。发生冲突时保留版本目录，不强行改索引或覆盖文件。

验收要从节目时间回读关节和走位，比较过渡两侧、未选中片段、其余演员、固定帧、随机跳播、原版切换和重启后的恢复。手指、衣袖、鞋底与邻人仍需在最终角色上检查。文件验证或骨架测距不能证明成片无穿插。
