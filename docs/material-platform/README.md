# HoShader 专职材质平台：执行入口

更新：2026-11-26。依据当前源码和 BREAK_URP 的只读资产盘点制定；旧研究文档不作为恢复功能的清单。

当前 Inspector 使用本仓维护的可选 LWGUI 1.41.1；默认关闭折叠栏与曲线编辑入口见 [Shadow Ramp 与旧材质恢复](12-shadow-ramp-recovery.md)。缺包或安装旧版时使用 Unity 原生平铺属性。此前定制面板规则由 [LWGUI 接入记录](11-lwgui-adoption.md) 替代。

## 当前阶段

1. **联合 UPM 规范与现状审计：已完成。** 冻结共享边界、参数语义、UI 顺序、Ho 通道及迁移条件。
2. **Cloth_URP：已完成首版。** 独立布料包、描边／Tension／Ho 接口及隔离代表验证已落地；结果与限制见包内 `Documentation~/Validation.md`。
3. **现有包对齐：已完成。** 七包契约核查、独立 UI、Skin 眼部／描边补齐和发布清单已落地；见 [阶段三结果](05-contract-alignment-results.md)。
4. **BREAK_URP 生产迁移：已完成。** 167 个源材质、6 个家族 fork、4 个模型 wrapper，243 个引用意图与 29 个模型分流均经跨进程验证；原 GUID、必要 Ho pass、描边和 Tension 保留。PMX 生成入口、工程生成器与默认 Lit 已完成迁移。
5. **旧材质包已退役。** 通过 Client 移除 `jp.lilxyzw.liltoon`，无旧包的新进程编译及原生审计通过；Ho 管线扩展继续安装。见 [生产迁移结果](10-production-migration.md)。

阶段四 B1 已实现外部材质 Preview/Apply/Restore，并通过真实三材质克隆的跨进程应用／恢复；详见 [转换器结果](07-material-converter-results.md)。生产批次仍按实际 blocker 与继承所有者推进。

阶段四 B2／B3a 补齐真实消费者需要的最小输入与模型分流事务，阶段四 C 已执行全部 173 个家族提案并卸载旧材质包。原有 12 个缺失 Shader 的资产集合保持起始基线，不算作本轮新增问题。

各阶段单独进入目标模式。阶段完成必须报告实际产物和验证范围，不把计划、静态检查或局部编译算成整套渲染通过。

## 文档

- [联合 UPM、Inspector 与公共模块规范](01-common-contract.md)
- [Cloth_URP 的范围与实现顺序](02-cloth-scope.md)
- [工程迁移与退役条件](03-migration-retirement.md)
- [当前能力与包级复核](04-current-capabilities.md)
- [机器可读规范](contract.json)
- [跨包对齐结果与复测](05-contract-alignment-results.md)
- [迁移前置结果与后续入口](06-migration-preflight-results.md)
- [外部材质转换器结果](07-material-converter-results.md)
- [批次与引用所有者](08-full-preview-owner-results.md)
- [原生输入与共享模型收口](09-native-migration-closure.md)
- [生产迁移与旧包卸载结果](10-production-migration.md)

## 基线事实

- HoShader 是一个 Git 仓库，Hair_URP、Skin_URP、Cloth_URP、Environment_URP 等是其中的独立 UPM 包目录，不嵌套另一个 Git 仓库。
- 当前 Unity 为 6000.3.15f1、HoURP 为 17.3。公共依赖按此版本线验收。
- Hair、Skin、Environment 已参考 Effect 对齐中英界面，但控件和词条仍有多份实现。
- BREAK_URP 已安装新的 Cloth、Hair、Skin／Eye 专职包，商业 Skin `com.hoshader.skin-urp` 同时保留，两者 package ID 与 Shader 名称不同。
- Environment 已从原本锁定的 tgz 更新到当前独立 UPM 源路径；四个目标包均由 Client 安装并核对路径。
- 只读扫描发现 1,415 个 `.mat`，其中 167 个引用当前八种 lilToon Shader：Opaque 31、Outline 95、Transparent 14、TransparentOutline 18、Cutout 5、CutoutOutline 3、TwoPassTransparent 1。包含头发、皮肤、眼部、配件与测试资产，不能全部转入 Cloth。用户已明确：头发迁往 Hair_URP，皮肤和眼部迁往新 Skin_URP，其余透明衣料／配件与环境物件按用途进入 Cloth／Environment；透明发片仍属于 Hair。
- 原始保存项含退役参数和关闭组分的残值，不能只凭字段非零恢复旧功能。迁移前必须按现役 Shader 的声明、默认值和有效开关解析。
- 阶段四 A 已移除 `Runtime/RTGI/Shaders/HoRTGISecondaryMaterial.hlsl` 对 lilToon 材质包的直接 HLSL 引用；RT 裁切和次级材质显式适配五种专职 Shader。迁移期仍可识别旧材质名称；仅清空 `.mat` 引用并不足以卸载旧包。

盘点证据：`D:/Temp/ho-specialized-upm-stage1-20261126/material-inventory.json`。这是文本资产扫描，不包含 FBX 内嵌材质、材质继承、运行时动态创建及实际渲染结论。

退役目标是 `jp.lilxyzw.liltoon` 材质包。`jp.lilxyzw.liltoon.urp.extensions` 当前承载 Ho 管线能力，继续保留；本任务不以改包 ID、命名空间或 Shader 名称的方式扩大重构。

## 用户确定的共享边界

材质语义采用契约级共享，UI 使用工程统一安装的可选 HoShader LWGUI；各包保留独立接入和材质校验，缺包回退原生平铺。规范、字段语义和静态核查集中维护，发布不互相绑定。运行时模块按实际需要使用现有 Ho 接口，不以追求代码去重为理由增加跨包耦合。
