# ZMD Shader 文档

更新：2026-11-16。当前接入、长期合同与历史研究分开维护；历史报告的通过范围不能直接当作当前整景验收结果。

| 要做什么 | 入口 |
|---|---|
| 安装、能力依赖与支持范围 | [集成指南](FeatureIntegration.md) |
| 查固定贴图槽、通道、消费者与证据 | [贴图注册表](TextureRegistry.md) |
| 解包、压缩、解码、导入与扩展 | [纹理流程](TextureWorkflow.md) |
| 查技术分类、实现状态与后续验证 | [材质技术档案](MaterialTechnicalArchive.md) |
| 打开场景、切角色、播动作与验证 | [Viewer 使用入口](../../ZMD_viewer/README.md) |
| 追溯单次实验、旧目标、失败记录与来源 | [历史归档](Archive/README.md) |

## 维护方式

- 当前行为只更新上表的长期文档；具体技术按[材质技术档案](MaterialTechnicalArchive.md)归类。注册表 JSON 是贴图表和固定槽的唯一维护源，不直接手改生成表。
- 单次实验和阶段报告放入 `Archive/YYYY-MM/`，保留原结论、日期、hash 与失败结果。查旧文件名用[迁移目录](Archive/catalog.json)，不新增分散的当前状态入口。
- 新技术沿用技术档案的稳定 ID；“已有源码”“受控回放通过”“实时输入接通”“整帧视觉一致”分别记录。
- 游戏资产、捕获和本地生成报告保留在 Git 忽略目录。归档索引保存证据导航，不分发资源。

从仓库根离线检查：

```powershell
python ZMD_URP/Tools~/texture_registry.py --check
python ZMD_URP/Tools~/documentation.py --check
```

后者检查两包的文档链接、锚点、证据索引与归档 hash；本机绝对路径和被忽略的运行证据单列，不作为可分发文档的死链。需要时加 `--check-local-evidence` 检查本机证据。
