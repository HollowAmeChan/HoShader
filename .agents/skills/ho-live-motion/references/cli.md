# 后台处理调用约定

使用 Python 3.11+。入口 [ho_motion.py](../scripts/ho_motion.py) 基础编辑只用标准库和已授权的本机 Unity 6 编辑器。接触计算另需 NumPy 和 SciPy。已有 `.hotake` 采样可脱离 Unity 解算。若工作区提供 `motion.cmd`，下面的 `python -B $M` 可以直接换成该脚本。普通操作没有窗口，不会连接已经打开的编辑器。工具只在私有缓存工程内处理输入副本，不载入用户场景。

定位曲段、试算打点或摆幅时，另见[只读接入](dynamics.md)。这些命令不经原片编辑会话。

## 配置与启动

`$M` 是 `scripts/ho_motion.py` 的路径。Windows 自动检查 Unity Hub 已安装的 6000 系列编辑器。生产任务宜固定为与源工程一致的版本，验证版本为 6000.3.15f1。用 `python -B $M --config local.json inspect Dance.fbx` 指定受信任的本机配置。配置键如下，路径相对配置文件，可用同名的 `HOLIVE_MOTION_` 加大写键名环境变量覆盖。`HOLIVE_MOTION_CONFIG` 可指定配置文件。

| 键 | 用途 |
| --- | --- |
| `unity`、`version` | Unity 编辑器可执行文件和版本。能从目录推断时可略版本 |
| `engine` | HoLive 包的 `Editor/Motion` 目录。仓库内自动定位。离线独立技能包也可从 `references/engine` 加载核心代码 |
| `dynamics` | 独立 HoDynamics 解压目录，内含 `dynamics.py` |
| `flowhmr`、`flowhmr_python` | 选用[视频动捕](capture.md)时指定受信的 FlowHMR-Windows 源码目录及其推理解释器。后者默认在该目录的 `.venv` 下。可用命令参数 `--flowhmr` 和 `--python` 覆盖 |
| `cache` | 专用新目录，默认 `work/HoLiveMotionHost`。复用同一路径可命中已导入的输入。不要指向正式工程 |
| `idle`、`timeout` | 空闲退出秒数，默认 120，可设 5–1800。单次启动或单项任务超时默认 240 秒 |
| `ajian` | 可选的 Ajian Motion 6.3 工程目录。解释器需装 NumPy、SciPy，Node 从 PATH 或 `AJIAN_NODE` 取得 |
| `blender` | 可选的 Blender 4.5 可执行文件。仅输出 FBX 时运行工厂配置的后台实例 |

`motion_host.py` 只复制核心曲线、数据、批处理与骨架代码。`HoMotionWorker.cs` 只在带标记的私有批处理工程中执行。用本机文件队列串行处理，空闲后退出，不监听端口。源码变化会在下一条命令重启私有实例。同一缓存可能由多个任务排队复用。先核对在途请求、待处理队列和借用方。仅限本任务独占且已完成的实例可执行 `stop`，等进程退出、锁释放后按[验收后清理](../SKILL.md#验收后清理)处理一次性工程。保留约定复用的缓存。缓存和日志可能含私有素材，勿发布或纳入版本控制。

## 输入和输出

- 输入为本地独立 FBX 或 Unity 文本序列化 `.anim`。路径可以是绝对路径。默认用 Humanoid 重新导入原始 FBX，保留姿态和根朝向、关闭压缩。多 Take 先 `inspect`，再用 `--take`。Generic 指定 `--rig generic`，目标路径以 `bone:` 开头时自动选择 Generic。`.anim` 的类型由自身决定。
- 后台工具不会沿用其他工程的 FBX 导入分段、Avatar、重映射和压缩设置。动捕 FBX 的源静态 T 姿势可用 `--bind Rest.fbx` 提供，要求同一层级。目标角色的既有映射用 `--model Avatar.horig`。其他自定义导入规则在源工程使用 `HoMotionBatch`。二进制 `.anim`、外部对象引用和自定义脚本依赖也用源工程批处理。编辑资产需要 Animatable 肌肉曲线或完整的局部四元数轨。
- `edit` 产出新 `.anim`、同名 `.motion.json` 和 `.report.json`。`--fbx` 同时输出纯骨架 FBX，输入是 `.anim` 时用 `--model Rig.fbx` 指定适配骨架。`export` 直接转换或截取，可输出 `.anim`、`.hotake`、`.fbx`。后两种可传 `--fps 60` 指定采样频率，实际频率由片长和整数帧间隔确定。目标文件或对应 meta 已存在时拒绝覆盖。
- `--draft` 自动裁到所有启用编辑层的最早到最晚时间，两侧默认留 0.3 秒，可用 `--pad` 改。多处远隔的修补建议分项试。小样从 0 播放，方案仍然使用完整源片的绝对秒数。小样和手动截段仅保留区间内事件并关闭循环。不加 `--draft` 就是整片。
- 命令行来自受信任本机配置。方案和批量 JSON 只放数据，禁止在里面指定解释器、缓存位置、脚本或运行命令。

- `contact scene.json --out work/pair --anim human --fbx --strict` 对齐换人后的手、脚或两对指尖。支持 `--anim generic` 与 `--anim both`。可用 `--fit-reach targets` 或 `--fit-reach placement` 处理够不到的双人目标。输出含 `stage.json`、`contact.json` 和 `report.json`。详见[接触方案](contacts.md)。独立脚本的核心文件还包括 `HoMotionContactClip.cs` 与 `HoMotionAvatar.cs`。

## 常用任务

```powershell
python -B $M inspect Dance.fbx
python -B $M inspect Dance.fbx --target Head --times 10 10.2 10.5
python -B $M export Dance.fbx --range 10 13 --out work/take.anim
python -B $M export work/take.anim --model Dance.fbx --out work/take_3s.fbx
python -B $M edit Dance.fbx --hand soft,open,point,peace,soft --keys 0 .18 .44 .72 1 --range 10.1 12.9 --ajian --draft --out work/gesture.anim
python -B $M edit Dance.fbx --target LeftDigits --heal --range 10.2 10.6 --pin soft --at 10.38 --draft --out work/repair.anim
python -B $M edit Dance.fbx --borrow Other.anim --from .78 2.38 --stride 3 --range 10.63 12.03 --draft --out work/borrow.anim
python -B $M edit Dance.fbx --target Head --offset -.12 .03 .01 --range 10.3 11.4 --out work/nod.anim
python -B $M edit Dance.fbx --target LeftWrist --smooth 2 --strength .5 --range 12 12.7 --out work/smooth.anim
python -B $M edit Dance.fbx --confidence scores.csv --fps 30 --threshold .1 --max-gap .4 --out work/gaps.anim
python -B $M edit Dance.fbx --plan work/gesture.motion.json --fbx --out work/final.anim
```

`--target` 默认 `RightDigits`。`--hand` 可选 `soft,open,point,peace,fist,thumb`，对应放松、张手、指向、剪刀手、握拳、伸拇指。`--keys` 是 0–1 位置。`--offset` 是一个带回落的增量，普通肌肉按组的顺序给值，Generic 提供 XYZ 三个角度。`--limit` 仅限指组。`--strength` 和 `--fade` 控制强度及淡化秒数。`--heal` 不加淡化，起止必须可信。`--pin` 会将修补改成三键绝对姿态层。`--borrow` 提取同一组动作，支持用相反顺序指定参考时间倒放。多 Take 参考片用 `--reference-take`。`--confidence` 要求 `frame,left,right` CSV，从 0 起连续，帧率、行数必须匹配。报告 `gaps` 中检查 `edge` 和 `long`。不满足条件时不生成假修补。

`--plan` 支持多层，范围、目标、键和权重从文件读。`--ajian` 求解所有支持的启用层，`--solve 1 3` 只求解第 1、3 层。每层 3–21 键含首尾，0.1–30 秒。求解器缺失或出错时保留原因并去掉可选求解参数重试。不要把手动插值写成求解器结果。

## 批量与验收

`python -B $M batch jobs.json` 逐项执行。使用 JSON 数组。字段名和命令行去掉双横线后相同，单词间连字符改成下划线。各项路径相对于任务文件。`edit` 的 `plan` 也可内联为对象。`contact` 的 `plan` 使用 JSON 文件路径，演员的输入路径相对这份文件。某项失败不影响后续项，整体返回非零。

```json
[
  {"action":"inspect","source":"take.anim","target":"RightDigits","times":[0,1.2]},
  {"source":"take.anim","hand":["soft","point","soft"],"range":[0,2],"out":"work/hand.anim"},
  {"source":"take.anim","target":"Head","offset":[-0.12,0,0],"range":[0.3,2.1],"draft":true,"out":"work/nod.anim"},
  {"action":"contact","plan":"pair.json","anim":"human","out":"work/pair","strict":true}
]
```

- 验收每项 `ok`。动作输出要有 `verified`。`changed` 在 stdout 是写入曲线数，在报告内是绑定列表。`preservedKeys` 只统计当前输出区间内未写的曲线。比较事件、帧率、绑定集合和重导键值，失败时不交付文件。
- `maxChange` 和 `maxOutside` 是源帧时刻肌肉或四元数分量的最大绝对差，`peakTime` 是原时间轴上的峰值秒数。数值没有毫米或角度的含义。选区外超过 0.001 拒绝输出。强度为零、形状已经相同或变化仅在帧间时，检查警告。
- `engineMs` 表示 Unity 内执行耗时，`ms` 包含准备、可选求解和校验，但不含解释器启动和最后文件复制。`cold` 表示该项启动了编辑器。报告包含源、输出的 SHA-256。FBX 需在目标工具重导核对，`verified` 只表示 Unity 动画核对通过。
- 判断效果要结合实际角色，涉及接触时看末端位置，涉及舞步时看足底和根轨。无法确认时明确列出疑点。
