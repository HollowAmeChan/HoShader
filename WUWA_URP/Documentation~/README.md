# WUWA URP 技术文档

更新：2026-11-21。这里维护可分发的鸣潮逆向渲染合同、流水线边界和推进路线；本机原始抓帧、解包文件与大体量报告保留在 `D:\WUWA_unpack`，不复制进 UPM。

| 目标 | 当前入口 |
|---|---|
| 先理解整条渲染链 | [渲染流水线](Pipeline.md) |
| 查四类角色材质与纹理处理 | [材质处理](Materials.md) |
| 查下一步做什么、如何验收 | [还原路线](Roadmap.md) |
| 查证据等级、hash 和负例 | [TechnicalAudit/00](TechnicalAudit/00-EvidenceAndBaseline.md) |
| 查抓帧与资产闭包 | [TechnicalAudit/01](TechnicalAudit/01-AssetAndCapture.md) |
| 查当前材质实现 | [TechnicalAudit/02](TechnicalAudit/02-MaterialSurface.md) |
| 查角色光照消费者 | [TechnicalAudit/03](TechnicalAudit/03-CharacterLighting.md) |
| 查舞台和后续 pass | [TechnicalAudit/04](TechnicalAudit/04-StageAndPipeline.md) |
| 查 AO、阴影、SSR、曝光 Feature 边界 | [TechnicalAudit/05](TechnicalAudit/05-RendererFeatures.md) |
| 查 Unity Viewer 验证 | [TechnicalAudit/06](TechnicalAudit/06-ViewerAndValidation.md) |
| 扩展到其他角色 | [TechnicalAudit/07](TechnicalAudit/07-ExpansionChecklist.md) |
| 查 P0/P1 对照合同与指标 | [TechnicalAudit/08](TechnicalAudit/08-ComparisonContract.md) |
| 查看旧结论 | [历史归档](Archive/README.md) |

## 当前状态

锁暝的 Body、Hair/Bangs、Face、Eye dry material 分支已经依据 WWMI D3D11 抓帧中的 DXBC、ASM、preshader 和 Material CB 接入 `ForwardRecovered`。第 0 项现在消费原生材质输出和 draw197 toon-12 主合成式；Viewer 仍保留原有 11 个输入/法线/区域诊断项。

当前已通过的是原生输入、局部方程、Unity Shader 编译、Viewer 状态和有限 HDR 输出。它不等于整帧游戏画面一致：屏幕空间 rim、AO、shadow atlas、SSR/history、曝光合成及若干湿润/特效分支仍未闭合。

## 维护规则

- 当前事实只写本页、`Pipeline.md`、`Materials.md`、`Roadmap.md` 和 TechnicalAudit；旧报告不回写。
- 每条技术记录使用稳定 ID（如 `SURF-WUWA-BODY`、`LIGHT-WUWA-197`），并明确 `observed`、`validated`、`hypothesis` 或 `unknown`。
- 每个阶段同时记录 S/R/A/I/P/V 六个证据轴：来源、资源保真、算法、实时集成、持久运行、游戏视觉。未达到的轴写明缺口。
- 只在相同游戏 build、draw、姿态、相机、分辨率和曝光下比较图像；单张好看的截图不能升级为视觉通过。
- 本机原始资源和报告只作为证据索引，不进入 UPM 包；详细操作见 `D:\WUWA_unpack\docs`。

## Unity 边界

目标环境是 Unity 6000.3.15f1、官方 URP 17.3.0、D3D11。Viewer 只需要打开 Unity 工程，不构建独立程序。AO、shadow atlas、SSR、曝光等独立 Renderer Feature 必须在资源生产/消费合同闭合后再启用。
