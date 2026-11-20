# Viewer 历史归档

更新于 2026-11-19。按原记录的日期与测试范围阅读。当前入口见[文档导航](../README.md)。

文件迁移、来源 commit 和 SHA256 见[迁移目录](catalog.json)。归档保留原文结论，仅调整相对导航。
原始逐轮 Unity 输出已于 2026-11-19 清理，所以下列历史页中的本机 `TestResults` 路径是当时记录，
不保证仍有对应文件。可恢复 ZIP 仅包含六个退役的 ZMD_URP Unity 试验工程，不包含唯一 Viewer 工程；
清理范围和文件清单保存在本机 `Tests~/Maintenance/2026-11-19/`。

| 历史记录 | 类型 |
| --- | --- |
| [Architecture.md](2026-11/Architecture.md) | delivery |
| [InspectorValidation.md](2026-11/InspectorValidation.md) | delivery |
| [ProvenanceAndStageAudit.md](2026-11/ProvenanceAndStageAudit.md) | sources |
| [DeliveryValidation.md](2026-11/DeliveryValidation.md) | delivery |
| [AnimationWorkflow.md](2026-11/AnimationWorkflow.md) | stage-motion |
| [PackageREADME.md](2026-11/PackageREADME.md) | delivery |
| [Validation-20261119.md](2026-11/Validation-20261119.md) | delivery |
| [AnimationWorkflow-20261119.md](2026-11/AnimationWorkflow-20261119.md) | stage-motion |
| [EndministratorEffectAudit.md](2026-11/EndministratorEffectAudit.md) | sources |
| [SeraphHairParity.md](2026-11/SeraphHairParity.md) | sources |

离线校验命令为 `python ZMD_URP/Tools~/documentation.py --check`。
