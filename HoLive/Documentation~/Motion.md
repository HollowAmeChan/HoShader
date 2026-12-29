# 动作处理

[演出手册](index.md) · [两秒手势方案](MotionExample.json) · [批处理入口](../Editor/Motion/HoMotionBatch.cs) · [编辑 API](../Editor/Motion/HoMotionEdit.cs)

主要输入为 FBX 动画或 Unity AnimationClip。保留原件，输出新片段和秒制图层方案。运行时只需要导出的动画。VMD 适配和演出播放单独处理。

## 从视频开始

同一版 HoShader 的技能 ZIP 内有 `ho-live-motion`。已有成品优先核对版本、选角与时钟。只有视频时，用 `scripts/motion_capture.py plan` 查输入与可选的 FlowHMR-Windows 环境。`inspect` 可以离线核对逐人 SMPL-H、标准化时钟和遮挡。运行推理前先确认本机或云端资源、费用和素材范围。单人本机入口需要另装兼容环境和权重。多人先选人并完成场景配准。具体操作见技能内 `references/capture.md`。

## 换人和换装验收

工程副本在角色、辅助骨和组合动作更新后采样。技能内 `references/surfaces.md` 说明如何选择实际蒙皮或道具表面，用 `scripts/motion_review.py` 对比同一装配的原版、改版与撤回版。换人或换装后重新生成三组。报告标出手脸、头发、衣袖、邻人、水平地面等已登记区域的间隙和相交帧。骨骼距离只用于筛选，未运行的布料物理、材质位移和帧间运动另验。如果手已经碰脸，按 `retainedWhileMoving` 找到仍在变化的接触处，分开复核每根手指。局部手型层可用 `--keep-fingers LeftRing LeftLittle` 保留左无名指和小指的原局部旋转。诊断文件只放在本地工作区。

## 定位演员与只读试算

先确定曲段、主演位置和具体剪辑。用户说“手打开”可能指展掌，也可能指摆臂。前者看手指肌肉曲线，后者在有独立 HoDynamics 时可量测摆幅和打点。动作力度、节拍位置和手型分开验收。

技能内的 `scripts/motion_probe.py` 提供四个只读入口。用 `doctor` 看工具和依赖，`inspect` 核对源演员、采样率和文件指纹，`locate` 读取工程快照或临时清单，`preview` 试算一个已确定的区间。用法及输入例子见技能内 `references/dynamics.md`。调幅需要另配 HoDynamics 1.2.x，未安装时仍可用 Python 3.11+ 离线定位。两个 Unity 包不互相依赖。无需注册服务。

- 演出区间与源秒数按左闭右开处理，报告里的源帧号从 0 开始、包含尾帧。叠化、多个图层、保持姿势、换角和重复出现的来源会保留标识及贡献。找不到唯一源或素材指纹不匹配时先看报告，不替换整首动作。
- 试算保留原演员次序与保护，使用演员自身左右。增幅是源动作上有效样本的统计，手腕允许的额外位移与最小间距是两种约束。要求避开旁人时使用 `--require-neighbours`。查看 `sourceProxy` 确认演员表、时间和站位一致且完成子帧检查。代理没有新增穿插仍需检查既有接触、换装、鞋底和相邻演员。
- 这一入口不导出或切换新动作。工程侧的可选取样模板只读当前播放器、素材与选角，不保存场景。下方原有编辑和接触命令仍单独使用。

## 只替换一次出场

“第二次副歌挥得更开，第三次保留原动作”可以直接交给 `ho-live-motion`。保留原编舞和原片，准备新版本后先在副本上预演。工程侧只需要 HoUnityTools 的编舞与播放器，HoLive 和 HoUnityTools 的运行时仍可分别安装。

1. 通过试算后，用技能的 `scripts/motion_take.py apply` 输出独立版本。已有手型编辑或接触成品可用 `collect` 归档。用 `verify` 复查原片、成品和修改依据。
2. 用 `place` 指定演员与第几次出场。主轨上复用同一素材时只替换那一条剪辑。单段循环时需要明确总轮数，先在副本上展开，各演员按同一时间播放。跨剪辑混合、换人、剪辑重排、来源不确定时重新定位。
3. 工程用技能内的 `HoMotionSnapshot.cs.txt` 和 `HoMotionVariants.cs.txt` 模板生成新编舞并对照。原来有走位时，使用匹配的参考骨架重新采集。完整用法见技能的 `references/versions.md`。
4. 同一时间可以切换原版与修改版。撤回某次修改会生成一份保留其他独立修改的新编舞。同一位置有后续编辑时先撤回依赖项。保留 `Assets/HoMotionVersions` 里的版本、回执和元数据，重启后仍可按记录恢复原编舞。

当前直接替换支持同源、同长度、同采样率的原生 `.anim` 主轨。换装后的接触、脚底和道具需要按最终演员复查。裁剪小样、多人联合修正及未验证回导的 GLB 保留为候选。

## 保留原舞，只借一部分

同一次出场可以在不同部位分别使用动作版本。例如第二次副歌左手在原姿势上再打开一点，右手换成指定手势。技能的 `motion_take.py layer` 沿用出场定位和版本校验。工程用 `HoMotionVariants.BuildLayer` 生成独立编舞，再用 `Activate` 对照。保留主轨、走位和角色绑定。

| 想要的画面 | 选择 |
| --- | --- |
| 左手指换成 B 的姿势 | `--blend override --mask LeftFingers` |
| 只借修后 B 比修前 A 多出来的变化 | `--blend additive --mask LeftFingers`，在当前演员上逐帧取 A 与 B 的局部旋转差 |
| 只动肩和手臂，保留腕与手型的局部旋转 | 选 `LeftArm` 或 `RightArm`，腕和手指另选 |

使用完整 Humanoid `.anim`。借到不同底片时用 `--donor-frames` 明确来源帧，首尾均包含。淡化按节目秒数设置。只在遮罩和时段允许时叠层。技能的 `references/layers.md` 说明了参考时间、保护段与多角色操作。

保留首次添加时的修改 ID，用 `SetMuted` 临时关闭或恢复，用 `Revert` 只撤这一层。每次操作都在当前版本上进行，激活后才能继续修改。静音仍保留这层和引用。修改手臂会改变指尖在舞台上的位置，演出时要复查脸、衣物和邻人。

## 让技能在后台处理

在安装了 `ho-live-motion` 的工作区可直接描述原片、目标、时段和希望保留的动作。技能先检查绑定，生成小样并验证，再用同一份方案输出全片。默认不打开界面。工作区有 `motion.cmd` 时可用它代替下方的 `python -B $M`。脚本随技能分发，源码路径在仓库的 `.agents/skills/ho-live-motion`。完整参数见技能内 `references/cli.md`。

```powershell
$M = '.agents/skills/ho-live-motion/scripts/ho_motion.py'
python -B $M inspect Dance.fbx
python -B $M edit Dance.fbx --hand soft,open,point,peace,soft --range 10 12 --draft --out work/hand.anim
python -B $M edit Dance.fbx --plan work/hand.motion.json --out work/dance_v2.anim
python -B $M stop
```

后台使用 Python 3.11+ 和本机 Unity 6 编辑器，在单独的缓存工程中加载核心代码和输入副本，连续调用复用进程。小样两侧各留 0.3 秒，`sourceRange` 记录它在原片上的位置，方案用原片时钟。新 `.report.json` 记录重导校验、修改和未选曲线、选区外差值和文件摘要。后台从原始 FBX 重建导入设置。要准确使用自定义 Avatar、导入分段、对象引用或二进制 `.anim`，可在源工程使用下方的编辑器批处理。

## 换人后的手脚接触

先在动作片段内完成手型、头颈和节奏的编辑，再按最终骨架和实际站位运行 `contact`。补托脸用相对头部的位置和掌向。双人击掌给两组对应的掌面，比心给两对指尖。脚锁需要支撑时间和鞋底标定。不同角色各用自己的骨长与指长。整曲编排保留演员槽和演出时钟。

```powershell
python -B $M contact duet.json --out work/check
python -B $M contact duet.json --anim human --fbx --strict --out work/final
```

方案有 `version: 1`、`actors` 和 `contacts`。演员指定 `source`、`model`、`anchor`、`yaw`、`scale`，动画统一采样到同一时钟。`span` 按片段内秒数列出进入、完全接触、开始松开和退出。方案全文、JSON 示例、比例补偿和接触检查见技能内 `references/contacts.md`。几何计算需要 NumPy 和 SciPy，可在 CPU 上执行。

- 源动画 FBX 的 T 姿势与目标角色标定分开管理。`--bind` 使用源静态 FBX。用 [HoMotionAvatar](../Editor/Motion/HoMotionAvatar.cs) 导出目标 Humanoid 骨架的 `.horig` 时无需复制模型纹理或角色脚本。
- 够不到时先看 `reachOptions`。允许移动手势轨迹时用 `--fit-reach targets`，允许移动父节点时用 `--fit-reach placement`。用 `--limit-mm` 限定单次位移。两种选项都只写入本次输出，不修改场景。
- [HoMotionContactClip](../Editor/Motion/HoMotionContactClip.cs) 可直接在原工程将采样结果写成新动画。命令行的 `--anim human` 重导后会在目标 Avatar 重放并复测。`--anim generic` 输出同层级的骨骼局部曲线。`--fbx` 追加纯骨架动画。
- `stage.json` 给出父节点变换、时间和各角色文件名。`contact.json` 可复用，仍需能访问方案中的输入文件。检查 `report.json` 的 `verified`、`met`、`playback` 与 `floors`。标记贴合后还要检查过渡帧、手指接缝、衣物和鞋面。更换角色、加入动作层或改站位后重新复核。

## 可选窗口

在 Unity 的 **Tools → HoLive → 动作处理** 打开窗口。直接使用项目内的 AnimationClip，包括 FBX 内的动画子片段。窗口位于 `HoLive.Motion.Editor`。基本编辑、预览、导出 `.anim` 都不要求安装 Python、Ajian、Blender 或 HoUnityTools。

## 在原片上试一次

1. 从 Project 拖入 FBX 或 `.anim`。有多个 Take 时在右侧选片。给 Humanoid 指定带有效 Avatar 的角色，给 Generic 指定路径与静置轴一致的模型。只有骨骼的 FBX 也可以看骨架。手部预览需要能访问的手指 Transform，若导入器开启了骨骼优化，可用未优化副本检查。
2. 下方长条定位整片。上面的时间尺显示当前层附近，浅黄点是控制键，线段示意淡化和强度。可拖动、逐帧移动、键入秒数，把当前帧写入起止点。勾选“选区循环”重复看这一层。手指近景可选“右手”或“左手”，左拖旋转，滚轮缩放。播放使用秒数，不会驱动场景音乐、灯或摄像机。
3. 试 `+ 手型`，右侧选中一帧，按预设或逐指调整。移动到新时间后按“在此 K 帧”保存那一刻的插值。按“移至当前帧”改变所选键时间。按“+ 取姿”可直接捕获原片上某组肌肉或局部旋转。比如在 `RightDigits` 的取姿层中展开“从参考片取姿或借一段”，用另一段动画同组通道的某一帧覆盖选中的键。需要整句手势时，设参考起点、终点和采样间隔，按“借一段到本层”。采样会替换这一层的键，自动伸缩到本层选区，也能把终点放在起点之前倒放。默认每两帧取一个姿态，两端保留。按 Ctrl+Z 可撤销。参考段已写入方案，不依赖参考片文件。
4. 点 A 看原片、B 看编辑结果。勾选“原骨架”可在 B 叠加橙色原片骨架和薄荷色结果。演出服与外套重叠时可在“预览网格”关闭分组。这些开关不改角色。窗口用独立骨架和简化材质预览蒙皮，不执行原角色控制器、约束、布料、自动换装或舞台后处理。手指触物和衣袖穿插要在实际角色上另验。
5. 先另存方案，再导出新 `.anim`。窗口支持 Ctrl+Z。方案不嵌入动画或角色，换片后保留各层，逐项检查时间和绑定。方案是 JSON，载入后会替换窗口中现有的层。动画另存拒绝覆盖旧资产。需要跨 DCC 编辑时可另存纯骨架 FBX。

### 给补帧指定一个中间手型

在“补帧”层选好两端可信帧，播放头停在缺口里。点“保留两端，在当前帧加一键”，这一层会转为取姿层，并选中中间键。两端继承前面各层的结果。中间键初值取自完整修补，之后可点手型预设、调整 20 条手指肌肉、取原姿或从参考片抓一帧。若中间原姿本来就坏了，避免直接取原姿。新层保留原强度，想完全覆盖坏帧可把强度调至 1。Ctrl+Z 可回到补帧层。

## 先选通道，再选编辑方法

| 操作 | 适合的修改 | 约束 |
| --- | --- | --- |
| 手型 `hand` | 放松、张手、指向、剪刀手、握拳、伸拇指，以及五指独立弯曲和分指 | Humanoid 的 `LeftDigits` 或 `RightDigits`。按拇、食、中、无名、小指和分指顺序提供 6 个 0–1 控制量。前五个 0 为伸直、1 为弯曲。生成每手 20 条肌肉曲线，握持接触需另查 |
| 微调 `offset` | 头颈点拍、肩部起落、腕部重音 | Humanoid 使用有符号肌肉增量。Generic 使用局部 XYZ 欧拉角增量，单位为度，按 Unity 的 Quaternion.Euler 约定右乘 |
| 取姿 `pose` | 锚定可见手型、维持动作、跨片段借姿 | Humanoid 是绝对肌肉值，保留导入时的原始范围。Generic 是绝对局部四元数 XYZW。取姿时不能混用两种绑定 |
| 补帧 `heal` | 消除一段遮挡、坏帧或跳点 | 选区首尾是可信姿态。按边界两侧的运动趋势做限速 Hermite 连接，强度 1 时替换内部样本。缺口过长请在中间加意图键或分段 |
| 平滑 `smooth` | 高频抖动、收尾振动 | 按原始帧率对称采样，半径 `radius` 为 1–30 帧。快速动作从小半径开始 |
| 限幅 `limit` | 某个 Avatar 上出现手指反折或过卷 | 仅对指组在选区内向 −1 … 1 范围混合。越界不必然代表错误，先对照 |

`Head`、`Neck` 依次为点头、侧倾、左右转。`Chest`、`UpperChest`、`Spine` 依次为前后、左右、扭转。`LeftWrist` / `RightWrist` 是上下、内外。`LeftShoulder` / `RightShoulder` 是上下、前后。`LeftForearm` / `RightForearm` 是伸展、扭转。也可选一条实际存在的肌肉名。`LeftDigits` / `RightDigits` 的取姿顺序为拇、食、中、无名、小指，每指依次是第一节伸展、分指、第二节伸展、第三节伸展。没有手部捕捉的 Humanoid 可以用 `hand` 或指组 `pose` 从肌肉默认值生成指组轨。角色本身没有对应骨骼时看不到这些轨。

Generic 使用 `bone:` 加完整 Transform 相对路径，仅列出具有 `m_LocalRotation.xyzw` 四条曲线的非根节点。缺曲线时请在副本上检查 FBX 的 Resample Curves 和压缩。没有通用规则能从任意轴向猜出手指的弯曲方向。Generic 不提供手型预设，建议先选具体关节做小角度试转。

编辑范围由通道、选区和强度共同决定。非编辑曲线、事件、原始帧率与剪辑设置从原片复制。局部旋转会带动下游骨骼。Humanoid 在不同 Avatar 上重建身体时，髋部或脚底可能有细微世界位移。轴向错误、脚底滑动、穿插和长距离换位不能仅靠局部补帧解决。

## 方案与候选

[可载入的样例](MotionExample.json) 要求至少 2 秒的 Humanoid 动画。`version` 为 1，`layers` 是自上而下依次应用的数组。每层指定 `mode`、`target`、`start`、`end`、`fade`、`strength` 和 `keys`。`name` 是标题，`muted` 可跳过整层。起止、淡化用源片秒数，强度为 0–1。淡化按选区两侧较近的边计算，最长为半个选区。内部选区的边界锚定原值。整片首尾需要覆盖时将 `fade` 设为 0。`heal` 始终保留两个观察端点。

`keys` 中的 `u` 是选区内 0–1 的相对时间，严格递增，`values` 顺序见上表。单个键可保持姿态。普通关键帧使用保形分段三次插值，Generic 绝对姿态用四元数球面插值。无键的平滑、限幅和补帧层使用空数组。选区内按源帧率、已有键时刻和手工键补样。带权曲线在边界切分，选区外尽量保留原插值。

可选求解器通过 `candidate` 返回 `solver`、`mode`、`target`、原键副本 `anchors` 和同格式的稠密 `samples`。每个人工键都必须在 `samples` 中以相同的时间与数值出现。`useCandidate` 控制是否采用它。修改控制键后窗口会退回手工插值，批处理拒绝使用锚点不匹配的候选。调整区间时稠密候选随相对时间伸缩，节奏显著改变后建议重算。其他求解器可使用同一结构，输出前检查有限值、相同通道范围与意图键保持情况。

## 本地扩展

脚本随 `ho-live-motion` 技能单独提供，源码路径为 `.agents/skills/ho-live-motion/scripts`。安装技能后选择可信的本地可执行文件和脚本。窗口不下载模型，不接受托管命令，不启动云服务。

- **Ajian 试算**　在本机设置中选择包含 NumPy 与 SciPy 的 Python、[Ajian Motion](https://github.com/Ajian-Motion/ajian-motion) 的 `motion.py` 和技能的 `ajian_candidate.py`。Node 需可从该进程启动，可设置 `AJIAN_NODE`。验证组合为 Ajian 6.3.1、Python 3.11、NumPy 2.2.6、SciPy 1.15.3、Node 22。对手型或腕、头、颈的微调与取姿层提供选区首尾在内的 3–21 键，时长 0.1–30 秒。求解器按中性骨架上的局部控制量重建，再映回意图键的时间并限制过冲。不会根据视频推断没有给出的手型。超范围的原始取姿和 Generic 旋转可留在手工层。
- **导出 FBX**　设置 Blender 4.5 可执行文件和技能的 `export_fbx.py`。先按当前预览骨架和源帧率采样，再由全新的后台 Blender 进程生成一个带静置骨架的 FBX Take。Humanoid 取 Avatar 的可映射人体骨，Generic 使用有动画的路径及其祖先。仅包含骨骼平移与旋转。模型、材质、辅助系统、缩放曲线、表情和动画事件留在原工程或 `.anim`。骨名需唯一且 UTF-8 长度不超过 63 字节。若改用已有姿态的场景实例，先检查静置骨架。重导建议先用 Generic、关闭动画压缩核对 FK，再单独验证目标 Avatar 的重定向。
- **演出交接**　HoUnityTools 的编舞素材可直接引用新 `.anim`。替换片段后按使用的源骨架重采走位。VMD 播放与适配独立，不是本窗口的中间格式。

## 编辑器批处理

以下命令用未打开的测试工程。`$Unity` 指向 Unity 编辑器，`$Project` 指向工程，`$Scratch` 为已存在的工作目录，`$Plan` 为方案绝对路径。报告和动画均使用新路径。若 FBX 只有一个 Take，`-hoMotionClip` 可省略。Inspect 的 `samples.seconds` 是绝对秒数，写入图层键前再换算为 `u`。

```powershell
$common = @('-batchmode','-nographics','-quit','-projectPath',$Project)
& $Unity @common -executeMethod HoLive.Motion.HoMotionBatch.Inspect -hoMotionSource Assets/Dance.fbx -hoMotionReport "$Scratch/inspect.json"
& $Unity @common -executeMethod HoLive.Motion.HoMotionBatch.Inspect -hoMotionSource Assets/Dance.fbx -hoMotionClip Take -hoMotionTarget RightDigits -hoMotionTimes '0,0.5,1' -hoMotionReport "$Scratch/hand.json"
& $Unity @common -executeMethod HoLive.Motion.HoMotionBatch.Borrow -hoMotionSource Assets/Reference.anim -hoMotionTarget RightDigits -hoMotionTimes '0.78,2.38' -hoMotionStride 3 -hoMotionRange '0.63,2.03' -hoMotionOut "$Scratch/borrow.json"
& $Unity @common -executeMethod HoLive.Motion.HoMotionBatch.Bake -hoMotionSource Assets/Dance.fbx -hoMotionClip Take -hoMotionPlan $Plan -hoMotionOut Assets/Dance_Edit.anim -hoMotionReport "$Scratch/bake.json"
& $Unity @common -executeMethod HoLive.Motion.HoMotionBatch.ExportTake -hoMotionSource Assets/Dance_Edit.anim -hoMotionModel Assets/Dance.fbx -hoMotionOut "$Scratch/Dance.hotake"
& $Blender --background --factory-startup --python-exit-code 2 --python "$Scripts/export_fbx.py" -- "$Scratch/Dance.hotake"
```

Borrow 从参考动画提取独立的取姿层。例子把 1.6 秒右手手势放进目标的 1.4 秒，保留自己的腕、肘和根轨。指定 `-hoMotionPlan "$Scratch/borrow.json"` 即可在 Bake 中使用。只借单帧用 Inspect。置信度转方案和候选命令见下节。

每步先检查 Unity 退出码、报告和目标路径。新编辑器脚本可直接调用 `HoMotionEdit.Bake(source, plan, out bindings)`，返回调用者负责释放的内存动画。`HoMotionBatch.Save` 将其副本写到 Assets 下已有目录的新文件。[骨架采样入口](../Editor/Motion/HoMotionTake.cs) 只负责本机中间文件。

## 可选脚本

`$Python` 是受信任环境的解释器，`$Scripts` 是技能下的 scripts 目录，`$Ajian` 是包含 motion.py 的目录。脚本的输出路径都应为新文件。

```powershell
& $Python "$Scripts/confidence_plan.py" "$Scratch/track.csv" --fps 30 --threshold 0.1 --max-seconds 0.4 --out "$Scratch/repair.json"
& $Python "$Scripts/ajian_candidate.py" $Plan --ajian $Ajian --layer 1 --layer 2 --out "$Scratch/solve.json"
```

置信度文件每行按 `frame,left,right` 排列，第一行写列名，帧号从零连续，左右手置信度在 0 到 1 之间。低于阈值的连续区间两端都要有观测，时长按两侧可信帧间隔计算。脚本在标准输出列出所有区间，`edge` 和 `long` 留给人工判断，`proposed` 生成补帧层。阈值依捕捉器和遮挡程度选择，空方案表示没有合适的区间。求解器命令中层号从 1 开始，可多次指定。内采样率会在极短区间提高，原片帧率保持不变。
