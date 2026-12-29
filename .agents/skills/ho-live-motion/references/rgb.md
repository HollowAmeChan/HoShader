# 用 RGBMoCap 复查动捕

仓库内可看[技术评估与整曲实验](../../../../docs/HoLive/RgbMotion.md)。现有动捕和修正可直接用时优先复用。`motion_rgb.py` 只读解析上游导出的文件，Python 3.10+ 标准库即可。不会安装模型、执行推理、修改上游工程或改写源动作。

## 先选取舍

- 没有动捕时按[视频采集流程](capture.md)确认素材权利、镜头、演员顺序和现有产物。已有合法的 RGBMoCap 环境可以作为另一条采集路径。用重模型前确认本机显存及是否可占用，必要时问可用云服务、机型、费用上限、上传范围与删除约定。密钥留在本机，不自动注册服务。
- 两人互挡或牵手先查丢人、串人和世界坐标。PromptHMR 可以补充多人身体判断，不提供活动手指。同步多机位才值得评估 MAMMA。FlowHMR 的 HaMeR 是手部细化。ViDiHand2 用于第一人称手部，不用于普通舞台远景。
- 后坐、落地、脚滑与转脚需要同版技能的支撑分析。先检查 `references/support.md` 和 `python -B scripts/ho_motion.py support --help`。缺少该入口仍可提取接触时段、读取表情和对照已有报告。不要让旧求解器执行 `trial` 计划。只用外部接触轨定位分歧。要的是音乐重拍力度用 HoDynamics，遮挡造成的小段动作缺失用 Ajian 加可信锚点，手型和双人接触查实际骨架与当前服装。不要把几种整身修正连续叠加。
- 在同一视频里，两套界面都使用 FlowHMR 时，重建误差可能同源。保留未修版，分开比较原始、Ho 单修、外部单修。不要把交集直接标成真值。

## 接触轨输入

对已有环境按上游 [CLI 文档](https://github.com/toyxyz/toyxyz_RGBMoCap/blob/02d07f104cec54d2896d242fb2f6acb262263ecd/docs/CLI.md) 从 `RGBMoCapCLI.cmd project inspect PROJECT --model flowhmr --json` 开始。用 `RGBMoCapCLI.cmd contacts list PROJECT --model flowhmr --take single --json` 读取同一版。多演员要把 `single` 换成实际 take ID。模型、结果、主体、人物 ID、根目录和工作时钟要同时对应。只保存标准输出 JSON 为两个新 UTF-8 文件。命令行输出不含所有身体轨，也不能证明已用编辑后的锁点重新求解。

以下从技能目录执行。

```powershell
python -B scripts/motion_rgb.py contacts inspect.json contacts.json --person-id 1 --take single --actor Lead --out contact-review.json
```

已经取得换人后的校准鞋底 `support` 报告时，命令可加 `--support scan.json --take-sha256 HASH --origin 3000/30`。HASH 要从实际目标动作独立取得，与报告的 `takeSha256` 核对。`--origin` 表示报告首采样在 RGB take 内的秒数。若两个文件均已裁成同一起点，传 0。无变速时按源窗口边界向上取整到目标采样，左闭右开。变速、回放反向、混合过渡或同片多次使用，先定位实际剪辑实例并拆成可唯一对齐的段。不得用片名或舞台总秒数替代源时钟。上游的 contacts 文件没有独立的模型和 take 指纹，脚本不承诺证明两次导出的版本一致。

- 看 `tracks` 中的左脚、右脚、左手、右手。手动轨 `null` 回退到自动，`[]` 明确无接触。自动轨也缺失时状态为未知。`stay_in_place` 和 `hand_floor_guard` 的 `null` 则表示启用时覆盖整段，不能反推开关已开。
- 看 `support.comparisons` 的转角和支点，以及 `differences` 中 `hoOnly`、`rgbOnly` 和共同采样数。Ho 的 `review` 段不参与已确认集合。转脚保留支点和旋转，足底离地优先复查脚跟脚尖和地面。手部不能用脚底逻辑下结论。缺信息时先补映射和时钟。
- 真要改上游时先用 `project copy` 创建隔离分支，保留原设置与编辑轨。`contacts set` 或 `reset` 会写入，之后还需 `correct`。回到实际演员和装束查脚底高度、漂移、转脚、膝盖、衣袖、相邻演员与半帧接触。只把认可的片段接到指定实例并保留旧 take。

## 只对选中的一个区间提议修正

已有带支撑对照的 `contact-review.json` 才可继续。`onReview` 是上游确认且 Ho 标为待复查的区间，`outsideHo` 没有本地支撑窗。后者需要重新取样或独立核实。先核对动作、地面、鞋底与支点。下列数值来自一次 30 Hz 试验，实际按当前镜头选择。示例在同一工作目录生成一个新计划，求解器另写副本。

```powershell
python -B scripts/motion_rgb.py trial contact-review.json scan.json actor.hotake shoes.json --actor Lead --side Right --frames 5658 5754 --mode pivot --ease 10 --knee 5 --step 1.75 --out trial.json
if ($LASTEXITCODE -eq 0 -and (Test-Path scripts/contact_support.py -PathType Leaf)) {
    python -B scripts/ho_motion.py support --help
    if ($LASTEXITCODE -eq 0) { python -B scripts/ho_motion.py contact trial.json --out candidate --strict }
}
```

- `--frames` 是当前目标骨架的帧号，左闭右开；`--ease` 是两端各留的过渡采样数。示例保持段为第 5668 至 5743 帧，双端均含。要求同时落在同一侧的一个 RGB 区间和一个 Ho 区间内。跨越断点时拆开复核。脚本校验鞋底、动作和报告指纹，不全片抬高或自动换片。原动作和计划内的绝对路径应留在私有工作目录。
- 先合并本演员、全局和相关接触方的保护时段，转为目标帧号。按需重复 `--protect 5500 5658 --protect 5754 5800`。只要改动或过渡碰到声明的保护区间即拒绝。不会自动读取其他软件的保护表或确认舞台编号。多演员联合求解时把确认的局部窗口纳入原计划，保留约束与保护。
- `ground` 只校高度，`pivot` 固定原有支点并保留转动。`plant` 仅对本地已判定站稳的窗口开放。不能从交集推出脚不该动。一次整曲对照中，84 个被 RGB 完整覆盖的待复查窗口，用 10 帧过渡锁支点后有 78 个满足接触要求，只有 6 个同时通过膝盖限制。若只校高度时仍大幅屈膝，先查 `feet.<侧>.restMarkerPitchDeg`、`windows[].medianFloorMm`、前后掌和根高度。不要对整曲直接抬高或批量加锁。
- `--knee` 限制相对原片增加或减少的膝盖弯曲角度，`--step` 限制该角度变化每帧的跳动。两者单位为度。严格模式有时会写出失败样本；只有返回码 0、`verified` 与 `met` 同时为真才进入下一轮回读。复查选段外位置与旋转、接缝、膝盖、手部接触、衣装和舞台时钟。不从低误差直接推断美感。

## 面部

选 `export --face txt` 生成的带状态 TXT。Live Link CSV 丢失缺失状态，不能替代。先核对人物、裁切、前置参考帧和真正源时刻。CLI 标定中显示帧和导出文件帧号可能有不同起点。

```powershell
python -B scripts/motion_rgb.py face exported.txt --person "Actor 1" --out review.json
```

输出记录工作帧率、采集帧率、导出与原始时间、最后一次观测和原始系数。剔除前置静止参考行，区分 `tracked`、`held` 与 `missing`，排除上游未测量的 `tongueOut`。不凭缺失补造舌姿或视线。

- 要查原始时钟与通道质量，可将结果交给 HoTools 的 `ho-face-rig/scripts/prepare_capture.py`，真实录制、测试、来源不明分别选 `--kind recorded`、`test`、`unknown`。其默认预览把沿用和缺失都按 LOST 处理。`--on-gap hold` 只针对重采样间隙。状态以本脚本的 `frames[].state` 为准。
- 要验证绑定，交给 HoUnityTools 的 `ho-unity-character/scripts/face_pair.py`。用 `--rgb review.json --person "Actor 1" --rows 0 90` 选行，只有明确需要保留上游沿用值时才加 `--use-held`。这是离线检查，不会接管正式设备或时间轴。
