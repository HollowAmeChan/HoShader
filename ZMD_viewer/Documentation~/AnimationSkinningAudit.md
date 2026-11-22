# 动画与蒙皮专项审计

更新于 2026-11-22。十个非基准角色完成正式 Viewer 预制体、可播动画和导入 FBX 的串行对照。女管理员与赛希作为既有基准，另通过 12 角色自然 Animator 场景回归。

## 修复结果

旧动作转换资产曾为原动作没有提供的骨骼通道写入 FBX 静置值。角色静置姿态与动作来源的 bind-rest 存在差异时，这会让头发、脸部和衣物骨骼跳位。转换器现在只转换源动作的实际曲线通道，已有资产原位更新并保留 GUID，动画状态也以同一 clip 引用和名称同步到正式 Controller。

莱万汀的四条坐姿动作省略了部分骨骼的旋转曲线。转换器从已审计的原始模型 Prefab 层级生成 `NativeRestPose.json`，只对源动作静置姿态与导入骨架不同的 Transform 组补曲线。组中 X/Y/Z 或 quaternion 任一成员需要补充时会保持完整 Transform 组，避免 Unity 将缺失分量按零求值。四条坐姿的姿态对照和 23 条动作完整复查均通过。

伊冯的 `A_actor_yvonne_relax_loop` 与 `A_actor_yvonne_relax_sp_02` 使用 Animator Humanoid 肌肉及 root-motion 通道，没有可驱动 Generic 骨架躯干的完整 Transform 曲线。它们当前不属于可播放 Viewer 定义，需经 Avatar 烘焙后再验收。

## 验证结果

`TestResults/AnimationSkinning/FinalPoseAudit/summary.json` 记录十个角色的逐动作结果，合计 190 条动作。每条对照在七个动画时间点比较原始模型层级、正式发布 clip、同骨架即时转换结果和烘焙网格顶点。

十个角色的正式 FBX 对照均验证 `rootBone`、bone palette、bindpose 以及逐顶点 `BoneWeight1` 索引和权重相同。所有 190 条正式动作的最大蒙皮顶点误差低于 **0.011 mm**。莱万汀最大误差约 **0.0106 mm**，最大加权骨骼位置误差约 **0.0015 mm**。其矩阵逐分量差门槛为 `0.003`，来源于坐姿 quaternion 插值的矩阵元素残差；网格顶点和加权骨骼位置仍分别通过 `0.0005 m` 与 `0.0002 m` 门槛。

`TestResults/ViewerActors/natural-animator.json` 记录唯一场景的自然 Animator 回归。12 个角色、238 条当前可播动作全部通过，包含实际 PlayerLoop 姿态和蒙皮变化、12 张 D3D11 角色预览图、摄像机隔离、角色切换、暂停和继续状态恢复。观察到 6193 个 PlayerLoop 帧。

## 角色清单

| Viewer 资产 | 动作数 | 最大网格误差 | FBX 蒙皮对照 |
| --- | ---: | ---: | --- |
| Wulfa / 洛茜 | 20 | 0.0018 mm | 通过 |
| Ardelia / 艾尔黛拉 | 18 | 0.0013 mm | 通过 |
| Pelica / 佩丽卡 | 19 | 0.0011 mm | 通过 |
| Aglina / 洁尔佩塔 | 20 | 0.0012 mm | 通过 |
| Akekuri / 秋栗 | 20 | 0.0017 mm | 通过 |
| Azrila / 余烬 | 19 | 0.0031 mm | 通过 |
| Laevatain / 莱万汀 | 23 | 0.0107 mm | 通过 |
| Yvonne / 伊冯 | 24 | 0.0026 mm | 通过 |
| Jue / 诀 | 20 | 0.0015 mm | 通过 |
| Lifeng / 黎风 | 7 | 0.0009 mm | 通过 |

## 重跑

先保存并关闭唯一 Viewer 工程，再从 HoShader 仓库执行。脚本会同步包内测试源码，在原 Unity 工程串行审计，不建立副本。

```powershell
Set-Location 'D:/Unity_Fork/HoShader'
& ./ZMD_viewer/Tools~/Viewer.ps1 -Action SkinningAudit
```

状态同步在需要修复历史状态名或 clip 引用时执行：

```powershell
& ./ZMD_viewer/Tools~/Viewer.ps1 -Action SyncMotionControllers
```
