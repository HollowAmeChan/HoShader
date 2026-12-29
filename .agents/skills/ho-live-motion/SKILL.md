---
name: ho-live-motion
description: 为 HoLive、MMD 与视频动捕处理动作。用 FlowHMR 从视频规划或采集动作、检查多人遮挡，用 RGBMoCap 复查接触与表情，用 Ajian 修手型或补帧、HoDynamics 调摆幅和打点。按演员与曲段单次换片、局部覆盖、叠加或撤回。换人、换装后复核实际蒙皮、手脸穿插、衣物、脚底与邻人接触。支持 FBX 与 Unity 动画。
---

# HoLive 动作处理

先确认要改的是手型、手臂轨迹还是时机。检查实际输入和演出记录，保留原件、保护段、走位与未指定演员。只评估时停在只读报告。不要让用户自己装脚本、开编辑器或手写配置。

## 视频动捕和换角验收

- **有 RGBMoCap 工程、脚掌转动被锁死、接触区间有争议或面部丢帧。** 先按[RGBMoCap 交叉检查](references/rgb.md)提取只读证据。用 [motion_rgb.py](scripts/motion_rgb.py) 对齐本人、片段、帧率和支撑报告，产出逐侧独有区间，或把带追踪状态的脸部 TXT 交给 HoFace。外部锁点只供复查。首次启用重模型前先确认显存、本机或云端可用性及素材范围。
- **从视频开始。** 先查[FlowHMR 与多人结果回读](references/capture.md)。已有可用动作直接复用。用 [motion_capture.py](scripts/motion_capture.py) 的 `plan` 只读规划，`inspect` 检查逐人 NPZ、时钟和遮挡。FlowHMR 等重模型先查本机显卡、显存、模型和运行环境。用户尚未指定时，先问本机是否方便跑、有哪些可用的云算力。云端还要确认服务、费用和上传范围。不要直接启动推理。多人先核对身份与共用舞台坐标。
- **换人、换装或担心穿插。** 先筛查源动作，再按[真实角色网格验收](references/surfaces.md)在工程副本回读。每套装配用自己的原片、修改版和撤回版。分开交付新增相交、原有接触、间隙变化、同机位画面和未覆盖项。手已经碰到头发或脸时，细分到每根手指，附加半帧复核。只要求检查时不要顺手改动作。

## 副歌、演员、打点与动作幅度

- **先定位。** 多人、同一首歌的重复使用、舞台机位时间或叠层需要先看[定位与只读试算](references/dynamics.md)。用 [motion_probe.py](scripts/motion_probe.py) 读取现有曲段与选角，必要时由 AI 在工程副本收集快照。歌曲段落没有唯一依据时，先定位可确定的部分，只澄清有歧义的时段或演员。镜头左右与演员自身左右分开。
- **“左手打开”。** 看姿势和上下文。展掌走下方手型流程，显式传 `--target LeftDigits`。手臂挥开走 HoDynamics 摆幅，`--side L`。确实难以区分时只问张开手指还是挥开手臂。可以先试无歧义的打点。两者都要时分开比较，单独的腕位变化不代表改变了手型。
- **“打点更有力”。** 先试只提升速度峰。需要动作更开时再比较组合版。移动拍点、重排节奏交给剪辑。HoDynamics 可选，使用独立工具。缺失时仍可定位、标记风险、使用原动作编辑流程，不编造测量结果。
- **“别碰脸、别碰别人”。** 要求避开旁人时提供同时间、同空间的全部邻居，用 `--require-neighbours`。检查 `sourceProxy.aligned`、`audited` 与各邻居的 `review`。把刻意接触与禁碰分开。逐人核对原保护表。预览只能比较源骨架风险，真实角色、袖口、道具、换装后间距需要单独检验。不能用增量为零推断原片没有穿插。报出具体时点及未验证部分。

## 先选换片、覆盖或叠加

用户要整段换成成品 B，用下方 `place`。只改一部分时，先看[局部覆盖与差值叠加](references/layers.md)，用 `motion_take.py layer` 生成一次出场的指令。已有修前 A 和修后 B 就复用，不再重做一次修补。

- “把第二次副歌的左手换成这个手型，手臂照旧”选 `override` 和 `LeftFingers`。手指、手腕和手臂分开选。个别手指需要沿用原动作时加 `--keep-fingers LeftRing LeftLittle`。若只要横向分指且要保留弯曲，先用手型编辑分离分指通道。
- “保留现在这支舞的手势，只借上次多张开的一点”选 `additive`，用 B 相对 A 同帧的局部变化。目标已含这次修改时先找回执，避免叠两次。换底片要明确供取样的帧段。
- 静音、恢复和撤回用改动 ID。保留其他层。检查淡入淡出、遮罩外骨骼、相邻剪辑、跳播和换人后的实际接触。只做差值叠加时无需另导一份动画。

## 只换其中一次、对比与回退

先看[动作版本与单次替换](references/versions.md)。确认用户要生成新版本后，使用 [motion_take.py](scripts/motion_take.py) 的 `apply` 或 `collect`，保留源片及全部依据。用 `verify` 验证后，`place` 只为指定主轨位置生成指令。区分同片多次剪辑和单段多次循环。后者需要有限轮数和未回绕的动作时钟。

在工程副本上生成新编舞，保留原版和上个版本。局部撤回只影响指定的一次，若存在依赖先确认撤回顺序。核对接缝、邻人、重采走位、跳播和重启恢复。GLB 与原生 Humanoid 要分别回读，禁止借用其他动作版本充当回导结果。

## 原片编辑与修补

手型、短缺口、借姿、Ajian、目标骨架上的接触与导出用 [ho_motion.py](scripts/ho_motion.py)。工作区已有 `motion.cmd` 时可沿用。先看秒数和绑定，出小样，用户要求导出时从原件按同一方案生成新片段。

在源码仓库中令 `$M` 指向本技能的 `scripts/ho_motion.py`。使用 Python 3.11+ 和可用的 Unity 6 编辑器。下例使用 PowerShell，路径按实际素材替换。

```powershell
$M = '.agents/skills/ho-live-motion/scripts/ho_motion.py'
python -B $M inspect Dance.fbx --target RightDigits --times 12.1 12.5 13
python -B $M edit Dance.fbx --hand soft,open,point,peace,soft --range 12 14 --draft --out work/test.anim
python -B $M edit Dance.fbx --plan work/test.motion.json --out work/Dance_v2.anim
python -B $M stop
```

- 默认使用独立、无界面的缓存工程。相邻命令复用同一进程。优先把一批操作写成 JSON 数组，`python -B $M batch jobs.json` 一次执行。命令行和批量字段见[调用约定](references/cli.md)。
- `--draft` 只写有效图层首尾间的片段和两边各 0.3 秒。`sourceRange` 记录它在原片上的区间。输出 `.motion.json` 始终使用**原片秒数**，回放方案要给原片。只需截取或转换时用 `export`。需要跨 DCC 再用 `--fbx` 追加纯骨架输出。
- 读取 stdout 的 JSON，退出码 0 且 `ok`、`verified` 为真才接受编辑。逐项看 `changed`、`preservedKeys`、`sourceRange`、`maxOutside`、`peakTime`、`warning`。失败时看 `error`，不要把已有的旧文件算作成功。不覆盖源文件或已导出的文件。批量检查每个 `jobs[]`。会话结束调用 `stop`，空闲也会退出。

## 选处理方法

1. **先验证源片。** 核对左右、帧率、Take、角色和时间基准。普通 FBX 默认 Humanoid，Generic 加 `--rig generic` 或指定 `bone:` 完整路径。检查原片和角色同帧，排除重定向问题。单目视频里的置信度和可见性不能证明画外姿势。只提供 VMD 时先走已有播放适配，取得可编辑的重定向动画。跨演员编排、走位、换台交给编舞侧。
2. **短缺口。** 用 `--heal --range 12.2 12.6`，起止点都取可信帧。另有可信姿势时用 `--pin peace --at 12.4` 或自定义 `pose` 层，替换中间键。多人、左右手分别对时。用 `--confidence hand.csv --fps 30` 从原始置信度提案，过长或缺端点的区间留待判读。抑抖先试 `--smooth 2 --strength 0.5`。手指越界先对照原动作，慎用 `--limit`。
3. **借姿或创作。** 有参考片先借一小段。只换手指就保留腕、肘和走位。没有参考时先定起势、最清楚的意图帧和回落。`--hand` 按五指弯曲和分指生成 20 条手部肌肉轨。头颈、肩和腕另加 `offset` 层。多层和自定义键用[方案样例](../../../HoLive/Documentation~/MotionExample.json)与[通道表](../../../HoLive/Documentation~/Motion.md)。自动补帧、借姿和人工补演应分别说明。
4. **求解器是可选项。** 先保留普通插值。需要比较时使用 `--ajian` 或 `--solve 1 2`。只为手型、腕、头或颈的有效控制层试算。对照手工锚点、时机和接触，不默认选求解器。没有可信观测时不能承诺还原。用相同遮帧、键位、角色和机位评测新算法，参见[验证记录](../../../docs/HoLive/Motion.md)。
5. **换人与接触。** 先按[接触方案](references/contacts.md)确认最终的角色、T 姿势、父节点、比例、时钟和地面，再在目标骨架上解算。只做接触校正时直接用 `contact solve.json --anim human --out work/v2 --strict`。托脸用头部局部轨迹，击掌用两只手的掌面，比心用成对的拇指与食指标记，可选 `fitOpening`。脚跟与脚尖同时稳定才安排脚锁。腿够不到时评估整段 `fitHeight`。超出臂展先查 `reachOptions`。站位固定时用 `--fit-reach targets`，允许调整摆位时才用 `--fit-reach placement`，通过 `--limit-mm` 约束改量。在过渡段用 `separate` 检查标记顺序，按[实际网格](references/surfaces.md)复查最终蒙皮。把 `stage.json` 交给编排侧。报告同时检查 `verified`、`met`、`playback`、`afterMm`、`centerErrorMm` 和 `floors`。
6. **交付。** 复查选区前后、手指与服装接触、脚底、走位和倒序重取。用户关心效果时提供同机位 A/B。保留文本方案供下次微调。用 `HoMotionClip.clip` 引用新片段，同步交付角色父节点的静态变换和时段。按目标骨架重采走位。换演员、改站位或叠层后要再验接触。

## 验收后清理

- 需要临时产物时，新建本任务独占的目录，登记路径和借用方，交付另存。只读排查不删文件。
- 保留原片、标定、选中的动作版本、换片与撤回链、接触报告和最终同镜样本。核对所有出场和叠层引用。只淘汰未采用的试算与中间读回，保留共享权重与云端文件。
- 只按登记清单逐项核对真实绝对路径、目录内容、跨对话交接、任务队列、进程和锁。路径越界、涉及符号链接或目录联接、混有外来文件或未交付改动、仍在用或归属不清时跳过。进程退出不代表借用结束。不要停其他任务或清扫共享目录。
- 验收通过、确认交付不依赖临时目录且所有借用方已释放后，直接删除本轮独占且不再需要的临时工程及缓存、逐帧图和验证视频。保留正式工程、源文件、恢复备份和用户指定内容。待复核或验收未过时保留现场。清后复查交付引用，简述结果及跳过原因。
