# ZMD_viewer 历史归档

归档日期：2026-11-16。这里保存原单项报告、阶段目标和旧入口快照；正文时间与当时测试范围优先，文中的“当前”“待做”“通过”不代表今天的生产状态。

日常使用请返回[当前文档](../Guide.md)。需要查旧文件名、来源 commit 或 SHA256，使用[机器可读迁移目录](catalog.json)。

## 保留规则

- 原结论、失败过程、来源与 hash 不回写；本次只迁移相对导航链接。目录同时保存迁移前和迁移后的 SHA256。
- `retired=true` 表示原位置已退役；`false` 表示保留旧快照，原位置已改为持续维护指南。
- 本机报告、游戏资产和完整运行日志仍在 Git 忽略目录；本目录只归档文字证据。
- 检查命令：从仓库根运行 `python ZMD_URP/Tools~/documentation.py --check`。

## 舞台、相机、动画与物理（1）

- [AnimationWorkflow.md](2026-11/AnimationWorkflow.md) — Original motion extraction and viewer playback

## 旧目标与阶段集成（4）

- [Architecture.md](2026-11/Architecture.md) — Viewer / Shader responsibility boundary
- [DeliveryValidation.md](2026-11/DeliveryValidation.md) — 本轮查看器交付与验证入口
- [InspectorValidation.md](2026-11/InspectorValidation.md) — 材质 Inspector 与贴图注册表验收
- [PackageREADME.md](2026-11/PackageREADME.md) — HoShader Endfield Viewer

## 来源与研究依据（1）

- [ProvenanceAndStageAudit.md](2026-11/ProvenanceAndStageAudit.md) — 查看器来源、舞台依赖与交互参考审计
