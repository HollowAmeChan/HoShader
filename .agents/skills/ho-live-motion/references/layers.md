# 只在一次出场覆盖姿势或叠加修改量

沿用[版本与回退](versions.md)的工程副本、两份 Editor 模板、`take.json` 和 [show 清单](dynamics.md)。`layer` 只写一份新指令，AI 在已装 HoUnityTools 的独立工程里应用。用原播放器的局部旋转层。无需安装 HoLive 运行时或 HoDynamics 来播放。

## 判断想要的动作

| 目标 | 使用哪份动作 | 做法 |
| --- | --- | --- |
| 第二次整段换成修好的一版 | 同源主轨和完整成品 B | [`place`](versions.md)，原来有走位时重采 XZ |
| 只换左手手型，手腕和手臂沿用原舞 | 选手指在 B 中的姿势 | `layer --blend override --mask LeftFingers` |
| 保留目标舞 C 的手型，只加修前 A 到修后 B 的变化 | A、B 同一源时刻的局部旋转 | `layer --blend additive --mask LeftFingers`，用 `RelativeTo(A)`。满权重结果为 `C × (inverse(A) × B)` |

B 来自 `apply` 或 `collect`，`verify` 要通过。A 是该版本的 `source`，两个输入都用完整、同帧率、等长的绝对动画。不要把差值文件再当 B，或用首姿、C 的首帧充当 A。查看主轨来源、已有层和版本链。如果目标已包含这次修正，复用对应版本或恢复该层。仅凭文件名不能排除曾经合并烘焙过的修改。手指遮罩包含弯曲与分指。若只要横向分指，先用[通道编辑](cli.md)做只改分指的 B。

此入口面向原生 Humanoid `.anim`。对齐和重定向好的素材才能参与。仍在 VMD、GLB 或视频阶段时先查现有可用版本。裁剪小样、多人联合接触成品不能单独贴一人的局部。脚锁、根位移、队形用[接触流程](contacts.md)和主轨处理。相同的手指角度不保证接触点在相同位置。

## 生成一次指令

1. 从工程当前快照用 `motion_probe.py locate` 定位目标 C，查演员、左右、曲段、选角和时钟。主轨交叉淡化、跨段、空档保持、换人或时钟歧义要先解决。`layered_pose` 单独出现时可以继续检查局部层范围。只评估时到此为止。
2. 用 `--role` 或已确认映射的 `--slot` 选择目标。出现次数从 1 开始。也可传节目秒数 `--seconds a b` 或节目帧 `--show-frames i j`，这两者右端都排除。单段循环另给 `--cycles`，须满足[有限展开条件](versions.md)。播放已展开的编舞时交给它未回绕的动作秒数。
3. 来源就是目标主轨 A 时，默认沿用所选区间的源时间、裁剪和变速。换另一段舞必须显式给 `--donor-frames`。用动作起点、打点和收势检查映射，缺少依据时先定位或澄清。借别人的动作另用 `--donor-actor` 核对版本里的源演员，不改变目标选角。确认手势、体型和接触适用。
4. 查目标动作的 `recipe.protect`、`pins` 和 `contacts`。跨动作或重新定时时，遇到目标侧的有效保护就拆选区或另做接触校正。使用同源同时间的 HoDynamics 成品可以沿用已经核验的同一组保护。没有登记接触也要按实际演员检查。
5. 按需设 `--strength`，范围大于 0 且不超过 1，默认 1。`--fade 进 出` 为两段**节目秒数**，之和最多等于所选时长，默认 0。成品已经带进出权重时避免重复淡化。借姿若边缘有突跳，预演一对短淡化后复查打点。

`$T` 指向技能的 [motion_take.py](../scripts/motion_take.py)。命令在同一数据工作区执行，可传 `--workspace`。两个独立例子如下。

```powershell
# 同源第二次，左手只加修正
python -B $T layer show.json --take Takes/Hand/take.json --role lead --section chorus --occurrence 2 --blend additive --mask LeftFingers --out tickets/fingers.json

# 借另一段舞的姿势，右腕和右手指一起覆盖
python -B $T layer show.json --take Takes/Pose/take.json --role lead --seconds 9.15 10.875 --donor-frames 12 80 --blend override --mask RightWrist RightFingers --strength 0.72 --fade 0.15 0.20 --out tickets/pose.json
```

- `--donor-frames 12 80` 是 A 和 B 的零基源帧，两端都含。30 Hz 下取 69 帧即 [0.4, 2.7) 秒。上例若节目与动作时钟一致，映射到 1.725 秒，局部层速度为 4/3。只做线性对齐。多处拍点错开时先分段，不擅自拉伸整首舞。
- `--mask` 可列多个区域。躯干 `Torso`、颈头 `Head`、肩至前臂 `LeftArm`、腕 `LeftWrist`、指 `LeftFingers`。右侧用 Right 前缀。双侧组合有 `Arms`、`Wrists`、`Fingers`，整个上身用 `UpperBody`。遮罩只限制关节的局部旋转，肩动会带动腕和指尖。
- 只在命令成功且 `ok` 为真时继续。核对 `motion`、`layer.donor`、`layer.speed`、`warnings`。按 `neighbours` 中的角色逐条处理风险。提醒用户哪些演员尚未映射。`finalCastVerified` 仍为假。
- 如果换人后只有某几根指头靠得太近，先考虑 `--mask LeftFingers --keep-fingers LeftRing LeftLittle`。这会让左无名指、小指的三节各自保留叠加前的局部旋转。可选左右手的 Thumb、Index、Middle、Ring、Little，每个名字都加 Left 或 Right 前缀。不支持缺少对应指骨、缺少该手手指遮罩或指定一只手的全部五指。使用此选项的指令为第 3 版，旧模板会拒绝。已有整手保护、时间和遮罩重叠检查继续生效。手腕移动或混合蒙皮仍可带动这些顶点，要在[真实装配上重测](surfaces.md)。
- 同时保留指令和返回值。可把调用的 stdout 收到 `$reply`，确认 `$LASTEXITCODE -eq 0` 与 `($reply | ConvertFrom-Json).ok` 后，保存到新文件 `$reply | Out-File -Encoding utf8 -NoClobber tickets/fingers.result.json`。只保存指令会丢掉最初拿到的校验值和文件路径。

## 建层与恢复

把返回的 `ticket`、`ticketSha256`、`file` 和 `basis` 原样交给 [HoMotionVariants](../scripts/HoMotionVariants.cs.txt)。后两项分别是 B 和 A 的路径。下面的 `at` 是当前未回绕的动作秒数，普通非循环编舞可以传 `null`。`links` 是可选的舞台选角组件，普通工程传 `null`。

```csharp
var added = HoMotionVariants.BuildLayer(player, ticket, ticketSha256, file, basis, links);
string editId = added.id;
HoMotionVariants.Activate(player, added.Asset, at, links);

var quiet = HoMotionVariants.SetMuted(player, editId, true, links);
HoMotionVariants.Activate(player, quiet.Asset, at, links);
var resumed = HoMotionVariants.SetMuted(player, editId, false, links);
HoMotionVariants.Activate(player, resumed.Asset, at, links);

var without = HoMotionVariants.Revert(player, editId, links);
HoMotionVariants.Activate(player, without.Asset, at, links);
```

- 每步从播放器**当前激活**的编舞开始。创建和切换分开。静音、恢复、撤回始终用最初的 `editId`，不能换成静音版本的 ID、层名或层序号。保留所有版本目录。重开后用 `History(asset).active` 查 `placement.track == "layer"`、演员、时间与遮罩。可切回 `Parent`，整场恢复用 `RestoreOriginal`。
- 同时间的左右手可以独立建层。同一部位时间相交时先决定保留哪一版。静音仍保留范围，需替换时先局部撤回。已有逐关节权重时额外核对其范围。依赖该剪辑的层要先撤回，再换主轨。旧版模板不能读新层回执，模板和脚本使用同一版本。
- 在目标 Avatar 上对照原版、修正版、静音版、撤回版。核对入点前后、淡化中点、打点、出点、另两次出场和随机跳播。满权重同源差值应还原 B 的选中关节。不同底片时对照实际 C 的局部旋转。遮罩外关节、髋脚、走位、邻人和时间都要查。复查指尖对脸和邻人、刻意接触、袖口与服装。报告实际取样和没验证的范围。无可用工程时保留已校验的候选与指令，不宣称已上台。
