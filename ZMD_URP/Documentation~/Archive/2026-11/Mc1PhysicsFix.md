# 女管理员 MC1 头发与外套修复

2026-11-15。针对用户指出的头发物理错误及裙摆差异，在隔离工程 `Tests~/ZMD_URP/UnityProject` 完成修复，Unity固定 **6000.3.15f1**。本轮通过CLI执行，没有控制桌面或游戏，也没有改动角色材质、灯光和渲染链。

## 头发根因与修复

原 MC1 baked rest / constraint 坐标不能直接用于当前导出的FBX骨架。两者相差 proper rotation `S = diag(-1, 1, -1)`，即Y180；原来直接拷贝会使帽子和侧发接近180°翻折，初始化成功也无法发现这个错误。

新增 `Tests~/ZMD_URP/Editor/EndfieldMc1ExportSpaceAdapter.cs`，在**独立派生资产**中统一转换：

- `useTransformPositionList / useTransformRotationList`。
- Composite/Line rotation的 `localPos / localRot`。
- 组件host的local position / rotation。
- Capsule中心；X/Z轴胶囊交换start/end半径以保持端点形状。

点/方向为 `(-x,y,-z)`，四元数为 `(-qx,qy,-qz,qw)`。不叠加单边host旋转，不改scale、距离标量、物理系数、拓扑、selection及原hash/version，也不Build或重烘焙。

对**新实例化的未动画FBX**核对全部rest数据，最大位置残差约 **0.00001795m**，角度残差 **0.00878°**。17份原资产/输入文件SHA在转换前后相同。当前场景引用 `Assets/EndfieldPreview/MC1ExportSpaceDataV2`，原 `MC1Data` 保留。

头部自然播放采样中，帽子最大局部回写角约 `179.99° → 6.10°`，侧发约 `179.74° → 15.53°`；2秒头部图的动画相位残差约-0.6ms，明显翻折消失。指标是本次故障修复证据，不是原游戏摆幅标准。

`EndfieldMc1Preview` 要求精确的坐标adapter ID与证据TextAsset才可启用。重新导入raw数据会清空证据并关闭opt-in；正式升级入口不能自动开启未适配数据。

## 外套此前未模拟

原Coat有70个Transform槽，槽38为null，且selection为Invalid。本机MC1原验证器整体拒绝null，导致此前只启用了其余4组；视觉上并非完整外套物理。

审计确认44个实际粒子仅引用非空有效槽，槽38不参与runtime粒子/约束。新增自编工具 `Tests~/ZMD_URP/Tools/patch_mc1_unused_slot.py`，对**隔离工程内本地SDK副本**加入严格兼容：核验确切metadata、70槽/唯一空槽38、精确selection/root/44粒子映射、已知非空约束的数量及索引范围；未知非空collection拒绝。ReplaceBone保留并跳过空槽。没有删槽、重建geometry或伪造hash。

这是**明确的本地SDK定制**，不再称SDK unchanged。Warudo中的原SDK未修改；付费SDK、游戏资产和证据图仍在Git忽略目录，不随包分发。

工具默认只读计划；安装命令为：

```powershell
python "Tests~/ZMD_URP/Tools/patch_mc1_unused_slot.py" --install
```

它只接受当前隔离工程、指定Unity版本及精确原SDK SHA；不覆盖未知本地修改。原SHA `6797A791ABD04F68978C347BD47B3BD4F2AC0C8E0C1F1FC1E3033BF3C0B2F0D6`，补丁后 `9FC4249BB0A2B442E70A32520FB17CAA17170F45BFE3B0DBEDE09D86A27CF0BD`。

## 实际验收与证据

以下路径均相对 `Tests~/ZMD_URP/UnityProject`，历史结果不覆盖：

| 证据 | 结果 / 范围 |
| --- | --- |
| `TestResults/MC1ExportSpace-20261115-v2/mc1-export-space-adapter.json` | 空间适配通过、原文件不变、非空间字段相同。生成时SDK补丁尚未安装，历史4组状态保留 |
| `TestResults/MC1Pose-20261115-v1-vs-v2/pair-04-head.png` | 原错误坐标 / 修正坐标的真实头部对照 |
| `TestResults/MC1Pose-20261115-v3-five-groups/mc1-pose-diagnostics.json` | 约4秒自然播放、9个时刻、200次同帧Pre/Post事件；5组初始化且无运行错误 |
| `TestResults/MC1Pose-20261115-v2-vs-v3/` | 外套关闭/开启的头部、全身、裙摆对照及GIF；头发修复未退化 |
| `TestResults/MC1Activation-20261115-v2-five-groups/mc1-activation-checks.json` | 五组均真实solver/物理offset变化/骨回写通过，原数据文件与hash保持；2.201秒自然动画 |
| `TestResults/Player/player-build.json` | 新正式Player构建Succeeded，0 errors / 5既有warnings |
| `TestResults/PlayerValidation-20261115-v10-mc1-fixed/` | 新Player约4.215秒自然播放，12张不同动画PNG和`preview-animation.gif`；5组初始化/坐标证据通过，0运行错误/非有限顶点/不支持材质 |

Player中Coat/Hat/Ribbon/Ribbon2/SideHair粒子数分别为 **44 / 4 / 10 / 6 / 35**。验证仅在`--endfield-check`下限制目标60fps，实测228个动画采样帧、平均delta18.49ms、最大62.71ms；截图读回会影响帧时间，不称固定步长。普通启动不创建验证对象。

已看过实际头部前后对比、0/2/4秒裙摆及新Player全身画面：当前视角未见此前头发翻折，也未见明显裙摆爆炸、反折或穿腿。当前只覆盖overview动作和正面采样；原HG的poseBlend同步/close threshold、更多动作/角度/连续碰撞和原游戏同相位摆幅仍需对照，不以初始化或一段GIF宣称完全还原。

重建与验证仍使用原入口：

```powershell
& ./ZMD_URP/Tools~/Preview.ps1 -Action Player
& ./ZMD_URP/Tools~/Preview.ps1 -Action CheckPlayer -CaptureOutput '<新的绝对输出目录>'
```

独立坐标/姿态诊断入口分别为 `HoShader.ZMD.Tests.EndfieldMc1ExportSpaceAdapter.Run` 与 `HoShader.ZMD.Tests.EndfieldMc1PoseDiagnostics.Run`。转换必须使用新派生asset目录及新输出目录，不能覆盖历史结果；姿态比较工具 `compare_mc1_pose_diagnostics.py` 保留实际动画相位误差，不将像素差全归因于物理。
