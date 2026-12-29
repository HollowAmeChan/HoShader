# 读懂演出片段并试算动作

优先读项目已有的编舞、曲段、演员表与动捕交付清单。用 [motion_probe.py](../scripts/motion_probe.py) 生成只读定位或试算报告。脚本只向 stdout 输出 UTF-8 JSON。它不写动画、不注册服务、不把任务 JSON 交给 shell。已有的手型、Ajian、接触编辑和导出仍走 [ho_motion.py](cli.md)。

## 最短流程

1. `doctor` 检查依赖。`locate` 只需 Python 3.11+，不启动 Unity。`inspect` 读出真实演员的唯一名称、文件次序、帧数、采样率和输入指纹。
2. 按用户所指的这一次出场查演员和片段。优先用 `--role` 指编舞槽名，或用 `--slot` 指已查明的舞台槽。`--slot 0` 与用户说的“一号”没有固定对应关系。`--side L` 始终是演员自己的左侧，镜像动作先核实左右。
3. 先 `locate`，查 `location.spans`、`blocked`、`sourceFrames` 与 `neighbours`。涉及旁人避让时，试算带 `--require-neighbours`，缺人或站位、时钟、叠层不一致先解决具体差异。用户说“副歌”时按工程标记选择。没有标记时找镜次、用户给的时间或现成分段。不存在唯一对应时先澄清，不能把任意动作窗口当成副歌。
4. 只在单一能确定的主轨区间试算。多版从同一份原片开始。固定目标用 `--sweep-pct` 和 `--speed-pct`，单位为百分比，`--max-mm` 仅限整帧腕位相对基准的额外位移。无数字时先试单一 `--preset wide`、`punch`、`stage`、`calm` 或 `soften`。`lift` 需要 `--side LR`。`neutral` 仅核对空操作。不要擅自改根、下肢、站位、编舞或真实接触。
5. 报告作用的角色、片段实例、源秒与原帧、变动部位、实际摆幅与峰速、偏移最坏帧、保护情况和待验事项。保持原件与当前基准版本。

```powershell
$P = '.agents/skills/ho-live-motion/scripts/motion_probe.py'
$D = 'tools/HoDynamics'
python -B $P doctor --dynamics $D
python -B $P inspect Motion/dance.glb --dynamics $D
python -B $P locate show.json --role lead --section 副歌 --occurrence 2
python -B $P preview show.json --dynamics $D --role lead --section 副歌 --occurrence 2 --side L --speed-pct 20 --max-mm 65 --require-neighbours --fast
python -B $P preview show.json --dynamics $D --role lead --section 副歌 --occurrence 2 --side L --sweep-pct 8 --speed-pct 20 --max-mm 65 --require-neighbours --details
```

上面数字仅示范一种试调。`--fast` 使用局部统计窗口，最终对照需去掉它并固定相同区间、演员和输入。`--tries` 可调搜索次数。`--preset` 不与数值目标混用。`stage` 等预设不会继承示例的毫米上限。用户给了硬上限时用定量试算。动作的用力感有多种来源，速度峰不等于力或节拍。希望提前一拍时应重排剪辑。

### 工具位置与降级

- 识别到已授权的独立 HoDynamics 1.2.x 才运行。工具目录内含 `dynamics.py`、`request.schema.json` 和配套文件。CLI 参数 `--dynamics DIR` 优先，其次 `HOLIVE_MOTION_DYNAMICS` 或已有 [本机配置](cli.md) 中的 `dynamics`，最后找技能的 `references/HoDynamics`。配置可用 `--config FILE`，值相对本机配置文件。不要从任务清单推断可执行程序。
- 默认使用 `HODYNAMICS_PYTHON`、工具自带的 `.venv` 或当前 Python，按此顺序选解释器。依赖以独立包 requirements 为准。解压独立工具后即可与技能并用，无需 MCP。`doctor.ok` 表示技能后端文件齐备，另看 `dynamics.available`。其余可选工具只做路径检查。缺包时返回位置与缺项，保留能执行的环节。
- GLB 和 NPZ 可离线。已知无内置时钟的 NPZ，可在 `inspect` 时指定经核对的 `--input-fps`。FBX 由 HoDynamics 使用 Blender。`.anim` 经独立 Unity 6 后台适配，需要 `--rig Bind.fbx`，仅支持符合条件的 Humanoid 动画。VMD 用配套 PMX 做 FK 预览，快照记录了参考骨架指纹时还会校验该文件。`inspect` 与 `preview` 在相应格式会启动外部宿主。不能启动时只做 `locate`。不要用另一个演员的绑定，也不要求 VMD 中转。
- 多种绑定先由上游准备同一时间、共同原点、同方向和单位的多角色 GLB 或同步 NPZ。需要检查旁人时保留所有邻居输入，只改变目标。已增强版与精修母版不能按文件名互换。

## 清单由 AI 生成

最小例子如下。只有定位时不需要示例中的外部文件。`show.json` 默认以所在目录为工作区。可显式传 `--workspace DIR`，此时清单本身和所有输入都必须在该目录内，数据路径统一相对它。无曲段标记时直接用 `--seconds START END` 或 `--show-frames FIRST END`。

```json
{
  "version": 1,
  "clock": {"fps":"60000/1001"},
  "sections": [
    {"name":"副歌","start":12,"end":18},
    {"name":"副歌","start":48,"end":54}
  ],
  "parts": [
    {"role":"lead","slot":2,"actor":"当前主演","cuts":[{"clip":"dance"}]},
    {"role":"partner","slot":0,"actor":"当前搭档","cuts":[{"clip":"dance"}]}
  ],
  "takes": {
    "dance": {
      "fps":30, "frames":2400,
      "inputs":["Motion/dance.glb"],
      "roster":["A","B"],
      "actors":{"lead":"A","partner":"B"},
      "recipe":{"version":"1.0","pins":[1498],"protect":[{"actors":[1],"sides":"L","frames":[1510,1514]}]},
      "contacts":[{"name":"牵手","frames":[1550,1560],"ends":[{"actor":1,"bone":"LeftHand"},{"actor":2,"bone":"RightHand"}]}]
    }
  }
}
```

| 字段 | 如何取得 |
|---|---|
| `role`、`slot`、`actor` | 分别是编舞槽名、从零起的舞台链接、当前模型。无舞台链接可略 slot。整场中途换人时用顶层 `cast` 数组替代静态绑定，每项含 `role, slot, actor, start, end`，区间按演出秒。提供完整的演员表，空档、重叠与跨换角须分开处理 |
| `takes` | 每份同场输入一项。`actors` 从槽名映射到源演员，当前模型与源演员分开。`inputs` 可用相对文件名或 `{"path":"…","sha256":"…","bytes":1}` 形式的真实清单记录。可选 GLB `animation` 从 0 起、FBX `armature`、匹配的 `rig`、无内置时钟 NPZ 的 `inputFps`。`fps`、`frames` 必须与实际所有输入一致 |
| `roster` | 编写配方时的演员次序，首位为 1。数字选择器只能按原表转为唯一姓名，随后与新输入 `inspect` 对照。不可从当前文件顺序倒推原名单。姓名重复、缺人、散列或时钟不符须停下 |
| `recipe` | 既有源配方或只读请求文件路径，也可给内联配方。可读 `tune` 或 `preview` 请求的内联 `plan`，不会采用其中的命令、输入路径和旧目标数值。目标、各层和每条保护分别重映射。复用 `mapping, pins, protect, peaks, blend, margin_mm` 及原选区限制，新强度由本次参数给出。全局保护继续全局生效。含分层、腿根或躯干控制的旧配方仅定位，另行提取并核对所有原始约束后才试单段 |
| `contacts` | 这里填**源时间**的接触保护。每项含 `ends` 的参与人和骨名，配 `frames` 或 `seconds`。左右按骨名前缀识别，其余保守锁双侧。HoLive `stage.json` 的 `localSeconds` 先按实际剪辑入点和速度转换。保留原接触求解方案，几何目标交给 [contact](contacts.md) |

有现成 `Motion/Takes.json` 格式的交付时，`takes` 内一项可直接写成下例。`catalog` 和 `take` 从清单取帧率、帧数、原名单和 GLB 哈希。需要分人 NPZ 才加 `order`，内容为所有演员的唯一名，允许换序。该格式的文件路径相对交付根，`--workspace` 指向交付根。数字配方必须与这份目录的原始演员次序一致。

```json
{
  "catalog":"Motion/Takes.json", "take":"approved-take",
  "actors":{"lead":"A","partner":"B","support":"C"},
  "order":["C","A","B"], "recipe":"Examples/guards.json"
}
```

此三人例子需要在 `parts` 中同样列出三个人。原 1 号是 A，当前 NPZ 输入里是第 2 个。运行上面的 `--dynamics $D` 与 `--details` 示例后，核对 `sourceActorIndex=2`、`plan.actors=["A"]` 和每条保护，不能把第 1 个文件 C 当成主演。

### 工程编舞和时钟

- 有 HoUnityTools 时，将 [取样模板](../scripts/HoMotionSnapshot.cs.txt) 临时复制为工程副本的 `Assets/Editor/HoMotionSnapshot.cs`。用已有 Editor 脚本调用 `HoMotionSnapshot.Capture(player)`，有 StageMotionCast 时传第二参数 `stageCast`。函数返回 JSON，调用方将报告写入任务目录。核实是目标播放器。脚本只读当前绑定和持久化片段，不播放、不保存。暂存片段由工程脚本另列时间与源身份。无需在两个包之间加引用。
- 将上例的 `parts` 替换为 `"snapshot":"snapshot.json"`。可先省略 `takes`，按 `--role` 或已知 `--slot` 定位并列出所有实际剪辑 ID。若片段与交付源有可核对的对应，在对应的 take 中填 `"clips":{"GUID:localId":{"performer":"A","sha256":"实际资产的64位小写散列"}}`。用导入记录或上游清单核验来源，不能为让检查通过而照抄未知文件的值。FBX 还核对导入设置 `metaSha256`。如交付目录已有 `fbx` 和 `fbx_meta` 记录，可直接用其散列，显式填写的值也必须一致。快照上的文件、导入设置或时钟不一致时不得替代母版。
- 手工输入中 `cuts` 每项用 `clip,start,from,to,speed`。时间单位秒，默认从 0 开始，`to=-1` 取完整时长。空间信息可带 `offsetXZ`（二元数组或 Unity Vector2）和 `capturedPath`。模板还会采集角色父节点相对播放器的 `formation`，按行存放 3×4 变换矩阵。动态换角表需要提供各区间实际站位。同名图层用 `index` 区分。`layers` 含 `name,mask,blend,muted,strength,weights,strips`。`strips` 在剪辑字段上增加淡入淡出、强度、参考片段及参考时间。跨片段和局部混合时以实际工程取样为准。
- `--frame N` 仅定位单个输出帧。演出帧、演出秒均左闭右开。`--section` 同名时通过 `--occurrence` 指定按时间排序的第几次，从 1 起。`clock.fps` 为输出帧率，`clock.clipIn` 为节目入点。节目时间 = 入点 + 本段帧号 / 帧率。可用分数字符串。`clock.motion` 与 `clock.stage` 各自可选 `{"origin":100,"start":55,"speed":0.8,"bounds":[46,89]}`，分别将节目时间映射为 `start + (节目时间 − origin) × speed` 再钳制。缺省同一时钟。仅在实际重复时设 `loopSeconds`，避免重复应用外部播放器的循环。
- 剪辑的 `keys` 按该段自己的 `fps` 计，母版的 `sourceFrames` 按 take 时钟计。两者都从零起、两端含。出现 `clip_clock_mismatch` 时对照 `takeClock`，先核对重采样和截取关系，本阶段不自动换算未确认的版本。`sample` 和 `weight` 是每段起点、中点和终点左侧极限，实际帧按起点读取。主轨空档保持，局部空档不生效。层的 `weight` 已含叠化、进出和层强度，骨骼遮罩及权重另列。`sameClipCuts` 是同轨重复使用的位置，后续操作定位到具体实例。`location.blocked` 非空先读原因。多段、混合、空档、换角或无法唯一归属时只返回定位，不能静默选择一侧。

已确认要输出时，把带 `--details` 的预览 JSON 保存在工作区。按[独立版本和单次回退](versions.md)执行输出、换片和重启验证。只读命令本身始终不写动画。

### 如何验收

`locate.ok` 表示成功读出时间和贡献，可以同时有 `blocked`。`preview` 运行前先检查名单、散列和时钟，定量试算要求 `target_met`、`recommended` 及完整 `plan`，再核验短窗或全曲预览。`--details` 包含重映射后的原方案、实际输入与试算配方。完全锁住、无合格样本、没有变化、代理风险增加或任何守护失败，都不升级为候选。除 `neutral` 基准外，只有 `ok` 和 `candidate` 均为真才可报告有效的源片试算。

`candidate` 只表示源片候选。多人判断另读 `sourceProxy`。

- `aligned` 为真表示已声明的演员表、时钟、剪辑与相对站位在选段内一致。无快照的手填清单依赖填写者核实共同空间。缺情况看 `issues`、`missingPerformers` 和每段的 `neighbours[].review`。若未启用 `--require-neighbours`，可以只评价目标的摆幅和速度，不得把错位的代理结果用于现场避碰。
- `audited` 为真表示预览对全部输入做了八分步检查，仍需看完整告警与代理风险。`locate`、基准空操作和无可用候选均不能证明多人安全。当前演员、绑定、服装和队形需要在工程复验。

看 `preview.actors` 的合格样本、实际变化与最坏帧，并检查受保护位置、峰位漂移、另外两侧或演员、`warnings`、`subframe_audit` 和 `new_or_worse_proxy_pairs`。既有穿插、服饰、真实间距与换人结果不会由该值证明。`pending` 留给换角与实景验证，`finalCastVerified` 本阶段始终为假。此入口不提供写回、发布和安装命令。
