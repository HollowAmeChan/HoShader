# 当前状态与验证入口

更新于 2026-11-19。角色渲染还原工作已暂停，当前在清理本地工程与整理文档。

## 环境与范围

唯一预览工程为 `D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`，
场景为 `Assets/EndfieldPreview/EndministratorPreview.unity`。Unity 使用 `6000.3.15f1`，
工程保存的 Windows API 为 D3D11。GPU 验证串行运行。
唯一 Viewer Unity 工程内只保留 `Player` 构建和 `Maintenance` 报告；
该工程的逐轮 Unity 输出已于 2026-11-19 清理。
六个退役 shader 试验工程的可恢复压缩包及清理回执见[工作区说明](../../docs/README.md)。

## 角色状态

| 角色 | 已有资料 | 恢复工作时需要核实 |
| --- | --- | --- |
| 女管理员 | 历史 FBX 派生动作、材质与场景基线 | 原生动作、特效和连续物理仍有未完成项 |
| 赛希 | 原生动作转换、材质、相机与 Feature 的历史验证记录 | 用当前源码和同姿态画面复核，作为后续角色对照 |
| 莱万汀 | 用户已确认模型与贴图正确 | 恢复角色工作后检查动作方向、动作中的蒙皮表现和正式场景画面 |
| 伊冯 | 用户已确认模型与贴图正确 | 恢复角色工作后检查脚步动作、动作中的蒙皮表现和正式场景画面 |

详细来源分别见[角色源库存](CharacterSourceInventory.md)、[莱万汀合同](LaevatainAssetContract.md)
和[伊冯合同](YvonneAssetContract.md)。恢复时从实际 definition 读取动作清单。

## 最近的验证边界

以下路径相对唯一预览工程：

| 证据 | 覆盖范围 |
| --- | --- |
| `TestResults/Maintenance/scene-hierarchy.json` | Unity `6000.3.15f1` 保存重开检查通过；四个角色分组齐全，`remainingRoots` 为空 |
| `TestResults/Player/player-build.json` | 保留的 Windows Player 构建记录；不是本次清理后的重建结果 |

逐轮导入、蒙皮和渲染报告已清理，不能再从这些本机路径复查。角色视觉结论恢复后仍须以当前源码、
资产、姿态和实际图像共同验收；历史数字与测试范围摘要保留在
[2026-11-19 验证快照](Archive/2026-11/Validation-20261119.md)及[交付归档](Archive/2026-11/DeliveryValidation.md)。

## 复现 CLI

文档与注册表检查可离线运行。

```powershell
Set-Location 'D:/Unity_Fork/HoShader'
python ZMD_URP/Tools~/documentation.py --check
python ZMD_URP/Tools~/texture_registry.py --check
```

Unity 检查须先保存并关闭唯一工程与 Player。

```powershell
& ./ZMD_viewer/Tools~/Viewer.ps1 -Action InspectorAudit
& ./ZMD_viewer/Tools~/Viewer.ps1 -Action BuildPlayer
& ./ZMD_viewer/Tools~/Viewer.ps1 -Action CheckPlayer -Output '<新的输出目录>'
```

通用蒙皮和机位检查入口见[测试说明](../Tests~/README.md)。完整历史命令、已知 warning、
固定输出路径和逐轮报告见[整理前验证页](Archive/2026-11/Validation-20261119.md#复现-cli)。

## 待办

- 复核莱万汀动作方向、伊冯脚步动作及两者动作中的蒙皮表现。
- 使用唯一场景保存重开和同姿态渲染验证，确认角色显示与动作结果。
- 特效、IK / LookAt、表情、连续物理和后处理差异按角色登记。
- 角色导入相关本地改动仍待审；恢复角色任务后再结合实际结果决定是否提交。
