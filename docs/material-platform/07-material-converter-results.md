# 阶段四 B1：外部材质预览与事务入口

2026-11-26。工具已能生成独立可审阅材质、派生纹理和逐组差异，并通过真实资产克隆的跨进程应用／恢复。生产 BREAK_URP 的原材质、场景、Prefab、meta 和 Packages 配置保持阶段开始状态；旧包仍安装。

## 实际产物

HoUnityTools 的 `Editor/MaterialMigration` 新增：

- `HoMaterialMigrationPlan`：版本化行／槽位计划，明确原 GUID、SHA、家族、复核状态和继承用途。
- `HoLegacyMaterialConverter`：仅读现役源字段，创建干净专职 Material；转换色彩空间、UV 链、旧贴图倍率、实际透明覆盖、发光、Stencil、Tension、SSS 数值、语义和有效元数据。新光照模型的差异单独记录。
- `HoMigrationTextureBaker`：静态 Coverage/HairBase/HSVG、RGBA 发光、SSS 和通道提取，保留源 importer；独立资源及配方具有来源、数据域、参数、采样及输出身份记录。
- `HoMaterialMigration.Preview/Apply/Restore` 及 CLI 入口：重新校验来源、Shader/纹理依赖与载入值、目标提案、资源和槽位；原地应用保留 `.mat.meta`／GUID／fileID，fork 按明确槽位绑定；外部原始字节备份、journal、后续编辑保护及异常回滚。

完整调用和独立复现说明在 HoUnityTools `Tests~/MaterialMigration/README.md`。材质 UPM 没有引用这些工具，不增加公共 UI 程序集或跨族依赖。

## 角色与计划

[计划生成器](migration/build_preview_plan.py) 和 [规则说明](migration/PreviewPlan.md) 从真实引用和现役输入生成 JsonUtility 计划。全部 167 个源行已有明确候选：Cloth 92、Environment 10、Skin 23、Hair 21、Eye 21；暂定选择仍保留依据和差异，不将词名误认为人体用途。

4 个共享源产生 6 个未来 fork 目标、243 条逐槽建议：134 assign-fork、68 retain-anchor、41 model-remap-review。原 GUID 留给明确 anchor。Importer、Prefab 和展开继承实例是不同所有者，当前 Apply 明确拒绝尚未落定的模型 owner 动作。不能删除这些动作然后声称全工程批次已准备好。

默认输出全部 `reviewed=false`，没有自动接受模型差异。API 支持在独立计划中复核具体结果；接受新模型不能绕过无法表达的空间输入、动态图、数值范围或状态不一致 blocker。

## 已执行验证

| 范围 | 结果 |
| --- | --- |
| 计划边界 | 11 项通过，连同原清单共 20 项；涵盖共享角色、所有者、贴图证据与误分类修正 |
| 纯材质转换 | 真实当前 lilToon + 五族专职 Shader，221 项通过；包含属性／HDR、PBR倍率、ST、alpha、Stencil、SSS、发光、元数据及阻断状态 |
| 纹理烘焙 | Linear/D3D11 325 项 + 7 项边界通过，覆盖不可读 BC7 PNG、TGA、HDR EXR、公式与原始来源不变 |
| 旧／新数值表面 GPU 对照 | D3D11 377 项通过；neutral 色彩／发光匹配，HSVG 使用旧可见 Forward 的实际 GPU 主色／发光见证核对 |
| 事务 | Linear/D3D12 72 项通过；包含源图改变后拒绝、共享 Prefab/场景分流及冲突 retain-anchor、Recipe 最终身份、保护磁盘及未保存编辑、祖先文件／fork 路径冲突保护、材质保存后及引用保存后两类故障回滚、整个 Assets 文件／目录集合恢复 |
| 五家族真实资产预览 | 生产资产只读复制到隔离工程，保留原始材质／贴图 GUID；5 个提案及 Markdown 差异清单成功生成，48 个复制源文件均未被预览修改 |
| 三个真实资产跨进程应用／恢复 | 羽啾 Cloth2、沙发 Environment、Hiro Eye：Preview → 新进程 Apply（Verified）→ 新进程 Restore（Restored），48 个源文件字节完全恢复，原 GUID 保留 |
| 生产状态 | 428 个受保护文件哈希无变化，完整 Git status 与阶段四 A 开始时逐字节相同 |

证据根目录 `D:/Temp/ho-specialized-upm-stage4b1-20261126/`：`transaction-guarded-final.log`、`actual-three-preview-v2.json/.md`、`actual-three-apply-v2.log`、`actual-three-restore-v2.log`、`actual-three-backup-v2/journal.json`、`actual-three-verification.json`。转换／烘焙的独立 fixture 已收入 HoUnityTools 的 `Tests~/MaterialMigration`；其原始日志和数据另在阶段四 A 临时目录的交接记录中保存。

真实跨进程测试发现 Unity 材质导入会规范化对象名；Preview 已改为在同步导入后记录最终提案哈希，而不把待导入临时状态作为可应用依据。旧提案哈希变化会在创建备份／写来源之前被拒绝。

另已确认旧 lilToon 的 HoSurfaceBuffer 不执行 Forward 主图 HSVG。新 SB 使用校色后的可见底色，五家族测试中最大 albedo delta 为 0.241531；Skin/Eye 含 MainStrength 的旧／新 SB 发光最大 delta 为 0.00217378。新值与旧可见 Forward 的实际 GPU 见证匹配；这项数值消费者变化已明确写入转换差异，没有修改新 Shader 来复刻旧 SB 的未校色路径。

## 后续具体工作

Hair 代表材质的旧描边颜色图，以及 Skin 代表材质的空间金属输入／物体描边，在真实提案中显示具体阻断。Shared atlas、旧透明壳、F0 范围、OIT 与数值／风格策略需要选定去向或补齐当前专职能力；不是已完成生产批量转换。

当前派生纹理采用未压缩线性浮点格式用于数值复核。生产应用批次还须确定最终纹理格式、压缩与资源预算；烘焙后的非线性过滤／mip 差异已写入配方。进程被强行终止后的未知编辑不自动合并：保留 Prepared/Applied journal 与外部备份审查；普通受控异常及 Verified 事务恢复已经验证。

下一阶段以具体可应用批次推进：先落实共享槽的 authoring owner、代表阻断和 HoURP 默认 Lit 的迁移，再在 BREAK_URP 分批应用／重载／校验导入生成入口，达到退役门槛后卸载旧材质包。
