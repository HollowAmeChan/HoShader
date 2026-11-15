# ZMD 材质技术审核总档案

审核日期：2026-11-16。范围：`com.hoshader.zmd-urp` 的角色材质、专用 Renderer Feature、原角色界面舞台，以及独立 `com.hoshader.zmd-viewer` 的消费边界。当前有完整集成证据的角色是女管理员；“架构可扩展”不等于其它角色已还原。

本档案是持续维护入口。较早单项报告保存当时的输入、失败和结论，不回写历史。发生状态冲突时，先核对报告日期、生产源码 hash、输入/输出身份与测试范围，不能以标题里的 Native 或 PASS 判断完成。当前有效结果见[查看器验收](../../ZMD_viewer/Documentation~/Validation.md)：2026-11-16 v13 已完成本轮 Build、Viewer、既有渲染与五组 MC1 回归。本次归档只整理既有证据，没有重新运行 Unity。

## 阅读与维护入口

| 档案 | 负责的问题 |
| --- | --- |
| [证据标准与当前基线](TechnicalAudit/00-EvidenceAndBaseline.md) | 何种“通过”证明什么、历史报告迁移映射、普通启动/Player 的约束 |
| [表面材质](TechnicalAudit/01-SurfaceMaterials.md) | Body、Cloth、Face、Hair/HairT、Iris/Brow、Overlay 的局部算法与边界 |
| [光照与环境](TechnicalAudit/02-LightingAndEnvironment.md) | CP、骨架参考帧、主光/局部灯、环境反射、Rim、颜色域 |
| [渲染阶段与专用 Feature](TechnicalAudit/03-RenderFeatures.md) | receiver、Overlay、角色/逐灯阴影、脚 AO、DoF、透明深度与寿命 |
| [几何、舞台、动作与物理](TechnicalAudit/04-StageGeometryAndMotion.md) | 原网格/切线、MenuFloor/MenuWall/GridFar、动画绑定、MC1 |
| [来源、遗留实现与替换规则](TechnicalAudit/05-ProvenanceAndLegacy.md) | 原始证据、社区实现、Goo 残留、许可边界、哪些可移除 |
| [新角色/场景扩充检查单](TechnicalAudit/06-ExpansionChecklist.md) | 从资源闭包到逐项生产验证的固定流程 |
| [机器可读技术索引](TechnicalAudit/techniques.json) | 稳定技术 ID、所属层、现状、证据与开放项；不存专有 payload |
| [查看器指南与来源](../../ZMD_viewer/Documentation~/Guide.md#来源与许可) | 唯一工程、交互、当前来源与许可边界；详细阶段证据留在归档 |

贴图的固定 slot、通道和原资源库存由[贴图注册表](TextureRegistry.md)统一维护；压缩、解压、导入与消费流程见[贴图处理流程](TextureWorkflow.md)。技术档案引用该注册表的贴图语义，不另建一套会漂移的资源映射表。

## 当前技术全景

| 分类 | 已落实能力 | 仍须保留的边界 |
| --- | --- | --- |
| 资源输入 | 原材质 DTO、sampler/keyword/render-state sidecar；39 张原纹理/324 mips/56,188,400 bytes 的本地 payload 保留 | 贴图字节正确不证明 variant、实际采样、材质实例化或画面一致 |
| 角色表面 | 六类材质的原生表面/光照消费者；完整 PS 的受控原 DXBC 对照；固定 slot 可追踪 | 所选 dry 程序不代表天气、全部皮肤/衣料变体或所有角色 |
| 运行时输入 | source-static CP、12 条 Overview 灯记录、6 组骨架参考帧、独立原生 mip bias | 当前不是完整游戏运行时状态机、IV、cluster/culling 或同帧 GPU palette |
| 屏幕与阴影 | 同一材质链的实时 receiver、Overlay、role/逐灯 caster、HairT 独立接收、Rim 遮挡 | 当前 D3D11 非 XR/非 MSAA Game 相机；静态捕获阴影矩阵和本地 receiver writer 是显式适配 |
| AO/DoF | 活动骨骼 10 胶囊、原 SH/AB 核心；107–117 共 11 阶 DoF；透明衣摆补深度 | AO 只收地板；DoF 每帧 reset、对齐与 focus 适配，未恢复游戏历史/运动生产 |
| 角色界面舞台 | 原 CharFloorEffect / GeoSphere001 / GridFar 与独立地板投影；旧 stage prefab 已 unpack，旧环境精确绑定已清理并保存重开 | 当前引用闭包清理已有证据，原外球、完整舞台与同帧游戏画面仍未闭合；改名不改变来源 |
| 预览设施 | 独立 UPM 查看器、24 条动作、控制与采样画面、五组 MC1 均有 v13 回归；唯一工程为仓库根 Tests~/ZMD_viewer/UnityProject | 24 条为 3 基准 + 21 用户 FBX 派生，原生 VFS 可播仍为 0；其它角色与全时物理不由此覆盖 |
| 后期 | 正式 Display 消费者；原 Bloom/352 研究回放通过各自 raw 对照 | 完整 Bloom/352 未合入正式链；LUT winner、live exposure、同帧调色继续开放 |

## 不合并成一个“还原百分比”

每项至少分别记录 **来源身份、资源保真、算法对照、真实生产接入、保存重开/Player、游戏同帧视觉** 六个结论。受控公式通过不能替代其输入生产者；实际 draw 数不能替代可见贡献；一段自然动作不能替代所有动作、所有机位或物理行为。当前没有证据支持“所有 ZMD 角色完全还原”或“原游戏整帧逐像素等价”。

新改动只提升它实际验证的那一项。失败报告、未支持分支、原始输入和原 oracle 不被覆盖；不能通过更改 expected、提高容差、改灯/曝光或删除差异区来完成验收。Inspector 报告明确 onGuiExecuted=false，Importer 故障注入尚未实跑；本轮整合完成不消除这些未执行项。
