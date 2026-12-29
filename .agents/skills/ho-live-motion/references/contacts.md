# 在最终骨架上处理接触

用于托脸、指尖相接、双人击掌、牵手和支撑脚。先把动捕、手型、头颈和转身做成单人片段，再读取每名演员最终要用的骨架。对齐接触后，交付独立动画和外部摆位。没有运行时脚本、窗口或 VMD 依赖。

## 先确定目标

1. 向编排侧取片段、最终角色、外部父节点变换、速度和两段在演出时钟上的交集。先把剪辑、变速和交叉淡化烘成对齐的本地片段。当前支持静态父节点，移动父节点的走位先烘入动作。角色自身的水平移动保留在动画里。切勿再次加一次同样的轨迹。
2. 用 `inspect` 核对实际 Take 和时长。源 Humanoid FBX 可给 `bind`，它是同一动捕骨架的静态 T 姿势。`model` 指目标 FBX 或从已标定 Avatar 导出的 `.horig`。两者的用途不同。使用原工程的 Avatar 时可在含 HoLive 的工程以 `-batchmode -projectPath ... -executeMethod HoLive.Motion.HoMotionAvatar.Capture -hoAvatar Assets/.../Actor.prefab -hoRig Review/Actor.horig -quit` 导出。已开的工程可在可信 Editor 脚本用 `HoMotionAvatar.Write(model,path)`，避免抢占工程锁。快照只含骨架、绑定与人体标定，包含骨名，按角色数据保管。自动配置不等于原工程 T 姿势。
3. 看原始镜头前后，标出何时开始靠近、接触、分开、回到舞步。不要把两个人经过、挥手或短时遮挡都当成击掌。手臂、手指和站位要分开看。缺失的手型先用 `edit` 或已知参考片段补好，足底用脚跟与脚尖共同稳定的区间。给每个动作一个可解释的名称。
4. Python 3.11+ 安装 NumPy 和 SciPy。处理 Unity 片段用独立 Unity 6 后台工程。已有 `.hotake` 的几何试算可直接运行，无需 Unity。导出骨架 FBX 另需配置 Blender。用法与[调用约定](cli.md)一致。

```powershell
python -B $M contact shot.json --out work/probe
python -B $M contact shot.json --out work/final --anim human --fbx --strict
python -B $M contact shot.json --out work/fit --anim human --fit-reach targets --limit-mm 150 --strict
python -B $M stop
```

## 一个最小的双人方案

两条至少两秒的片段，演员面向对方。示例以原点附近的静止角色和掌面为例。原片里已有队形时应按编排使用实际父节点。先在没有指定目标坐标的情况下按手掌中点试解，再根据镜头改成明确的 `keys`。

```json
{
  "version": 1,
  "actors": {
    "A": {"source":"A.anim","model":"A.horig","fps":60,"anchor":[-0.35,0,0],"yaw":90},
    "B": {"source":"B.anim","model":"B.horig","fps":60,"anchor":[0.35,0,0],"yaw":-90,"scale":0.91}
  },
  "contacts": [{
    "name":"击掌",
    "span":[0.40,0.85,0.97,1.45],
    "ends":[
      {"actor":"A","bone":"RightHand","marker":"palm","offset":[0,0.014,0.038],"lead":1.6},
      {"actor":"B","bone":"LeftHand","marker":"palm","offset":[0,0.014,0.038],"lead":1.6}
    ],
    "keys":[{"at":[0,1.2,0],"up":[0,1,0],"normal":[1,0,0]}],
    "separate":[0.055,0,0],
    "toleranceMm":2,
    "centerToleranceMm":15
  }]
}
```

- `source`、`model` 和 `bind` 相对方案文件。可用带动画的 FBX、配模型的文本 `.anim`、已采样的 `.hotake`。FBX 多 Take 用 `take`。`rig` 默认为 `human`，Generic 设 `generic`。源 `range` 是原片秒数，`fps` 是采样率。`.hotake` 已有时钟和骨架，不填导入选项。要求所有演员采样数、采样率和总时长一致。名称只用汉字、字母、数字、下划线与连字符，区分字符但不能仅靠大小写区分。
- `anchor` 为 Unity 世界 XYZ 米，`yaw` 为绕 Y 轴的度数，`scale` 为均匀正比例。默认原点、0 度、1 倍。世界点计算为 `anchor + yaw * (scale * clipPoint)`。缩放固定在脚下某一点时，同时调整父节点，让参考足点留在原世界位置。只改臂长时用对应 Avatar，不要缩放整个人。
- Generic 的 `bones` 可把人体关节名映射到 `.hotake` 里的真实名称，例 `{"LeftUpperArm":"arm.L","LeftLowerArm":"elbow.L","LeftHand":"wrist.L"}`。上下肢保持连续层级。掌面朝向还要食指、中指和小指根。缺失手指时使用单腕标记并省略 `up` 和 `normal`。
- `span` 是截取后的本地秒数，依次为进入、完全生效、最后接触、退出。检查包含接触首尾两个采样，帧号从 0 开始。60 Hz 的 589 个采样时长为 9.8 秒。零宽淡入或淡出表示在对应边界立即切换。相邻事件可共用零权重边界，同一肢体的非零区间不能重叠。`weight` 默认 1，降低会放宽姿态混合但不会放宽误差判定。
- 一个事件有一个或两个 `ends`，末端为 `LeftHand`、`RightHand`、`LeftFoot` 或 `RightFoot`。双人可同时约束两对掌，两个事件各自指定近侧和远侧。单人也能双手相接。每条链保留原上臂、前臂或大腿、小腿长度。
- `keys` 默认世界坐标。`space` 可填 `"A.Head"` 等关节，`at` 和 `separate` 变成随该坐标系运动的局部米数，方向在同一局部坐标系。参考坐标系取该事件开始求解时的姿态，避免再被后续事件修改。一个常量键可省 `t`，多个键必须用递增的本地秒数、相同的字段。区间内分量做保形三次插值，边界外取最近键。不要给平行的指向与法向或跨越零向量的方向。
- `at` 是接触中心，单端为自身目标，两端共用。省略双端 `at` 时，`balance` 为从第一端到第二端的比例，默认 0.5。`up` 给手指方向，`normal` 给第一只掌的外法向。第二只掌默认相反，`flip` 可指定是否反向，`mirrorAcross` 可指定镜像平面的法向。`surfaceNormal` 可对实测掌面倾斜做局部补偿。
- `marker` 默认使用末端本身，也可用子骨名，`offset` 为该骨局部米数。`"marker":"palm"` 的局部 Z 从腕指向中指根，Y 指出掌心，X 为 Y 叉乘 Z。默认偏移 `[0,0.012,0.035]` 只供起步。量出角色掌厚、指长和鞋底，再看蒙皮近景。不同角色需要各自的偏移。
- `pole` 为肘或膝的偏向，`poleWeight` 默认 1。省略 `pole` 时沿用输入弯曲面。`smooth` 用秒控制弯曲面平滑，默认 0.035。`reserve` 默认 0.0002 米，预留伸直余量。`twist` 分配前臂扭转，默认 0.65。`lead` 为 1 到 8，增大可让掌先翻正、离开时迟些放开。`follow:true` 会跟随小臂转动再对准。
- `separate` 是第一端指向第二端的间隔向量，用于两手靠近和离开时。淡入淡出中点增加指定总间隔，按五次缓动权重 `w` 乘 `4w(1-w)`，完全接触时不增加间隔。向量方向按实际演员取，不要用屏幕左右推断。`transition` 检查淡入淡出采样在该方向上的标记顺序，负间距超过 `toleranceMm` 会失败。它检查标记，不能代替蒙皮检测。

## 托脸、比心与支撑

托脸用 `"space":"A.Head"` 和单个腕目标，随头转动微调 `at`、`up`、`normal`。先做头颈和手指，再解手臂。检查眼镜、脸、刘海和两个拇指。尤其看首次举手和收手。

比心在两个 `ends` 内各写两个同序 `markers`，替换单个 `marker` 和 `offset`。每个标记写 `bone` 和 `offset`，如 `[{"bone":"LeftThumbDistal","offset":[0,0.019,0]},{"bone":"LeftIndexDistal","offset":[0,0.019,0.005]}]`。另一只手用自己的轴和尺寸。每个键增加 `"axis":[0,1,0]`，方向从拇指到食指。`at` 取两点中间。事件可加 `"fitOpening":{"balance":0.5,"maxDegrees":7}`，在限度内转动两个指根，先把两只手的开口调到相近。检查 `opening` 与 `points`，两对指尖要分别通过。无法自然捏出轮廓时回到手型层调整。

踩地时先锁一个校准好的脚底标记。脚底离地应结合鞋和地台判断。下例的数值只是局部坐标示意。

```json
{
  "version":1,
  "actors":{"A":{"source":"Dance.fbx","fitHeight":{"limitMm":80,"kneeMarginMm":3}}},
  "contacts":[{
    "name":"左脚支撑","span":[0.1,0.24,0.8,0.99],
    "ends":[{"actor":"A","bone":"LeftFoot","offset":[0,-0.09,0.02]}],
    "lock":0.48,"ground":0,"toleranceMm":2
  }],
  "floors":[{
    "actor":"A","bone":"LeftFoot","ground":0,"sole":[[-0.03,-0.09,0.02],[0.03,-0.09,0.02]],
    "pads":[{"bone":"LeftToes","points":[[0,-0.025,0.04]]}],"clearanceMm":0.3,"softenMs":30
  }]
}
```

- `lock` 在事件内取最近采样的点和末端朝向，可用 `ground` 设置该点的世界 Y。选站稳的一帧，避开脚尖滚动。`floors` 检查整段脚底最低点，`sole` 在脚骨局部，`pads` 适配独立脚趾。它只抬出下穿，不会把跳跃压回地面。地面为水平平面。
- 腿长不匹配才指定 `fitHeight`。脚锁需要 `ground`。求解所有支撑帧允许的统一高度改量，保留原有水平走位和上下起伏。看 `stageYmm`、`withinReach` 和 `horizontalMisses`。改量已烘入动画，不要再加给父节点。异常时先缩短不可靠的支撑区间，或另做步幅与走位修订。

## 够不到时如何处理

默认 `project:true` 允许每个采样在两臂可达区域内寻找最近公共点。`project:false` 固定目标。`toleranceMm` 默认 3，检查对应标记间距。`centerToleranceMm` 另限接触中心偏离原定点的最大值，镜头或道具要求确切位置时明确给出。手能碰到仍可能离构图位置很远。

世界坐标有明确 `at` 的双手目标超出臂展时，`reachOptions` 给出保留至少 5 毫米弯曲余量的候选。默认不改变关键轨迹和摆位。脚本可显式选一种策略，`--limit-mm` 限制每个平移向量的长度。

| 选择 | 调整范围 |
| --- | --- |
| `--fit-reach targets` | 每个够不到的事件以一个固定 XYZ 偏移移动全部目标键。演员不动，适合必须踩准原走位时使用。 |
| `--fit-reach placement` | 以全部指定接触共同约束每个超距演员的整段 XZ 平移。原目标键不动。将结果交给编排侧确认遮挡和队形，脚本不会改场景。 |

无可行解或任一偏移超限时整组不应用，`met` 为假。`reachFit` 记录策略、预算、可行性和改量。再次求解后按新方案测量。`contact.json` 中已写入应用后的键和摆位，重跑时直接使用它。新的角色要从未调整的编排原件重新算，避免累计校正。建议还要看肩膀、手穿身体、服饰和移动路线上相邻演员的距离。

## 如何判定和交接

- 目标目录必须全新。`contact.json` 重算时从本文件定位输入，源资产仍需保留。`report.json` 提供源摘要、输出摘要、骨长变化、误差和最差秒数。`stage.json` 给外部父节点、每名演员的文件名、时钟和各接触区间。由动画采样时另记模型摘要、源片名和截取范围。骨名相同也可能臂长不同，写回前会核对静态姿势。先验 `ok`、`verified` 和 `met`。`verified` 只说明写回检查完成。`--strict` 在误差超限时保留诊断结果并返回非零。不要交付失败的动作。
- 每人带一个 `.hotake`，仅作重采样中间件。`--anim human` 生成 Humanoid 动画并在重导后复测，必须同时读 `playback` 下的时段与地面。`--anim generic` 用同一路径的 Transform 轨，适合对应层级的 Generic 播放。`--anim both` 额外文件名为 `角色.generic.anim`。`--fbx` 追加纯骨架 FBX，不含角色网格。纯 `.hotake` 方案可算几何与导出 FBX，写 Unity 片段需原动画和模型，或在源工程调用 `HoMotionContactClip.BakeHuman` / `Bake`。
- 看 `beforeMm`、`afterMm`、`points`、`missedSamples`、`worstSecond`、`centerErrorMm`、`shiftMm`、`transition`、`floors`，并抽查前后、接触中间、脚底、逆序重取和侧机位。误差单位为毫米。标记误差不等于皮肤间隙，换装换人后重新标定，重点镜头应采样最终蒙皮。游戏或舞台时钟、遮罩、混合、再次重定向都会改变接触。把处理放在最后一次相关改动之后。
