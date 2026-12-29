# 从视频到可验收的动作

[视频动捕助手](../scripts/motion_capture.py) 由 AI 调用。它能离线查文件和观测缺口、规划任务，也能在明确选定本地算力后，用独立安装的 [FlowHMR-Windows 0.5.1](https://github.com/xiaoerofficial021-collab/FlowHMR-Windows/tree/bbaa95cd8c9d88aa6b7f96fb541cd702a4bee652) 跑单人片段。多人选角使用已经连接的上游工具或已验证的工程追踪流程。权重、求解环境、视频、素材和云端凭据均不随技能发布。

## 先找可复用的输入

- 已有可编辑的 FBX、AnimationClip、配准动作或回导版本，先按片源、演员、时钟和指纹核对。调整打点用 [HoDynamics](dynamics.md)，修改手型与短缺口用 [Ajian 或普通插值](cli.md)，改一次出场用[局部层](layers.md)。这些任务通常不必重新识别整段视频。
- 只有视频时，先查原片帧时间、机位是否移动、切镜、遮挡、主体数量、左右与镜像。优先选人清楚、脚和地面可见的稳定镜头。先挑能暴露问题的短段，包含交叉前后或托脸的进入和离开。保留原时钟和镜头边界。
- 有现成 NPZ 时可以直接跳到下面的回读。离线分析只需要 Python 3.11+ 和 NumPy。原始 SMPL-H 需要经过坐标、骨架和走位配准才能进入多人编辑。

## 先确认算力和素材范围

首次重推理前先读用户已有约定与可查的本机信息。可只读核对可用 GPU、显存余量、系统、解释器、授权模型文件与其他 GPU 任务。不要为探测而载入模型、启动服务或提交任务。告诉用户哪些已知、哪些缺失。只询问尚未确定的选择，已经确认的同一范围不用再问。

> 这段是固定镜头的三人舞。你想先用本机空闲显卡跑一个短段，还是用已有的云算力？如果用云端，有哪家可用、费用上限是多少、哪些片段可以上传？

没有本机访问权限时再问显卡和显存。可选用户已有的国内平台，例如优云智算 CompShare、AutoDL，或用户指定的其他服务。能登录、曾经租过、知道平台名称，都不代表允许新开实例或上传。先明确平台、区域、预算或最晚关机时间、数据和模型许可、上传片段及保留范围。费用按当前报价和小样耗时估，包含存储及传输。优先传必要的无声片段或已许可特征。交付回读、核对校验值后按约定停止本次计算并确认独立计费的盘、快照与传输状态。保留已有资源。凭据留在本机凭据工具中。缺条件时先做定位、试验计划和已有结果核验。

## 规划与执行

```powershell
$C = '.agents/skills/ho-live-motion/scripts/motion_capture.py'
python -B $C plan video.mp4 --camera fixed --role lead --role partner --frames 3730 3991 --config local.json
python -B $C plan pilot.mp4 --camera moving --role lead --config local.json
```

- `plan` 只读文件、计算视频指纹并构造参数。`--role` 记录期望识别的演员，不执行选人。帧范围是标准化 30 Hz 的零基半开区间。首例共 261 帧，发给上游的结束帧是 3990。变帧率原片要保存映射，不能按原文件帧号截同一范围。固定和运动机位要分清。
- `local.cliFilesPresent` 仅表示这版 CLI 的路径与模型文件存在。即使固定机位，0.5.1 的演示入口也会预检 VGGT。不要将文件存在推断为能在本机跑通。权重下载、运行环境和许可沿用上游工具。`motion_probe.py doctor --config local.json` 也会列出缺项。[配置字段](cli.md)只放在受信的本地配置。不要把任务文件当作工具路径配置。
- **单人本机。** 先确认目标唯一，准备单独的小样视频，不把整首歌当作试跑。用户同意本机推理后，使用同一份 `plan` 的 `sourceSha256` 和相同参数。指纹只用于核对输入，不能代替确认。下例中 `$sha` 来自已经审过的计划，`work/pilot-1` 必须不存在。

```powershell
python -B $C run-local pilot.mp4 --camera moving --role lead --config local.json --confirm-local $sha --out work/pilot-1
```

  仅调用受信的 0.5.1 官方演示入口，重定向输出和特征缓存，保留 `capture.log`、新 NPZ 与成功回执 `capture.json`。默认 20 步、种子 0，可指定 `--steps`、`--seed` 和秒制 `--timeout`。单人 CLI 不支持多人选择或截取区间。失败先查日志和本次生成的文件，不拿同名旧输出顶替，不自动改用云端。
- **多人或选段。** 已有 [FlowHMR MCP](https://github.com/xiaoerofficial021-collab/FlowHMR-Windows/blob/bbaa95cd8c9d88aa6b7f96fb541cd702a4bee652/docs/mcp.md) 时先读 `flowhmr_get_status` 和 `flowhmr_get_parameter_schema`。确认算力后才向 `flowhmr_import_video` 传 `mcpImport`。导入即排队，检查 `mcpSizeOK`、服务器本机路径及参数。用 `flowhmr_get_job` 跟进，必要时 `flowhmr_select_people` 明确候选。记录候选索引、结果 `person_ids` 与实际演员的映射。穿越、转身与遮挡前后按服装、关节和轨迹核实身份，不能用画面从左到右排序。多人先用 `flowhmr_prepare_scene` 完成对齐。用 `flowhmr_export_motion` 和 `flowhmr_get_export` 等到 `done`，核对实际导出人物和文件。NPZ 是全结果导出，按实际容器检查，每人一份的标准结构才交给下面的命令。不要自动注册服务。
- **已授权的独立推理环境。** 复用上游已验证的入口。三人实测用的是同一时间轴的逐人 SAM 特征、可见性和 FlowHMR 推理，手部另做观测。长镜头可用有重叠的窗口复算，比较接缝、根位移、遮挡与支撑脚。不能把某支舞写死的分辨率、人数、转场表、窗口、镜像或骨序带进下一支舞。

## 回读与交接

```powershell
python -B $C inspect --actor lead a.npz --actor partner b.npz
python -B $C inspect --actor lead a.npz --actor partner b.npz --start 2400 --frames 2440 2520 --tracks tracks.npz --columns 2 0 --timing timing.npz
```

每人一份 NPZ，必需 `poses[T,52,3]`、`trans[T,3]`、标量 `mocap_framerate` 和 `num_frames`。检查数值、时长、帧率和文件指纹。示例二的文件第 0 帧对应全片第 2400 帧，只统计全片 [2440, 2520) 的 80 个样本。可选的观测表含全片布尔 `visible[T,N]`、可选布尔 `hidden[T,N]`，`--columns` 依参数次序逐人指定原表零基列。可选时钟表含从零开始的秒值 `t[T]`，到原片的零基整数索引 `ids[T]`，以及原片秒值 `original_pts[K]`。缺少这些表时不推断遮挡或原片时码。输出的 `review` 区间是观测不足的全片帧，逐段核对身份、插值和镜头切换。若有本次追踪的身份置信度判据，用 `--identity-min` 和表内 `identity_conf[T,N]` 另列 `identityReview`。

1. `trans` 和相机空间根轨迹不能直接当作共同舞台坐标。先对齐时钟、单位、朝向、地面及三维走位。明确何处已经包含起点，防止重复加位移。`stage_pelvis` 和 `stage_joints` 齐全时 `stageFields` 为真，仍要用 `motion_probe.py inspect` 检查重建关节和演员表。同帧数无法证明同源时钟。
2. 保留遮挡记录、已知姿势、根轨迹、保护表和支撑脚。手型或上身短缺口可以映射成局部控制层后比较 Ajian 与普通插值。52 个 SMPL-H 关节不能直接当作 Ajian 的 51 个节点。避免让补帧改动队形。
3. 交付完整可回读的绑定、轨道与帧表。VMD 仅在目标流程需要时导出。新 GLB 需要自己的标定和 Humanoid 回导验证。换角色、衣服或走位后进入[最终网格检查](surfaces.md)。
