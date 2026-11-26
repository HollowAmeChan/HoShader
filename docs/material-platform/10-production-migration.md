# 阶段四 C：BREAK_URP 生产迁移

2026-11-26，已完成生产迁移和旧包卸载。共享 UI 仍是契约级共享；Hair 独立，Skin／Eye 同包，一般透明件按角色归 Cloth／Environment。`jp.lilxyzw.liltoon` 已从 BREAK_URP 移除，Ho 管线扩展包继续保留。

## 事务次序

通过 Unity Package Manager Client 安装当前 Cloth／Hair／SkinEye／Environment，本地开发路径均来自 HoShader。商业 Skin、Effect、Fur 保留。安装前的 manifest、lock 与完整 Git status 已保存在工程外。

167 个源材质分成 8 批：Environment 10、Hair 21、Skin 20、Eye 21、Cloth 32／32／27、共享源 4。共享批包含全部 243 个展开引用意图，使用原生所有者解析和 4 个模型 wrapper；6 个额外家族材质仅由这一批创建。

先逐批 Preview，再逐条接受具体 `differences`；不打开通用 `acceptFamilyModelChanges`。所有源／依赖哈希、目标 Shader 与资源均按原转换器审查。Apply 为每批建立独立 journal，新的 Editor 进程再核文件哈希、GUID/localID、Shader、实际引用与 wrapper 绑定。多批恢复按应用的反序执行；上层新目录可能由第一批创建，不能先删除它而覆盖后续批次。

源模型默认仍保留原 GUID 的 anchor。wrapper 是与模型相连的新 Prefab Variant；原模型／meta 不变，已有场景按真实可写所有者分流，不自动替换所有模型实例。

## 已完成的生产验证

四个目标 UPM 由 Client 安装成功，经历一次域重载，其他直接依赖全部保留。8 批 Preview 的 173 个提案无阻断，数值与贴图绑定与 B3a 隔离结果逐项相同；透明壳决策仅增加严格混合状态的描述。逐材质具体差异已写进 `acceptedDifferences`，未打开通用接受开关。

8 批 Apply 均完成独立 journal。新 Editor 进程在 PMX／默认 Lit 修改后验证：**167 个原 GUID 材质、6 个 fork、4 个 wrapper、243 个引用意图、29 个 wrapper 分流**通过；检查包含完整材质输入／状态、外部贴图及 Shader 依赖、journal 文件哈希与实际家族绑定。临时 Preview 已通过依赖检查后由 AssetDatabase 删除，不留生产引用。

11 个旧 PMX profile 已按完整原生计划迁到 2，Sour 的 20 个外部 remap 槽按已复核 GUID 家族设置，10 个无材质骨架保持空槽。默认 Lit 已转换到原生 Shader `933532a4fcc9baf4fa0491de14d08ed7`，源 GUID 保持 `31321ba15b8f8eb4c954353edc038b1d`；跨进程只读验证通过，目标文件 SHA 为 `0489127afe4f2e1b7f2e7b92866f18c901fdcb018a2caf0d23ba9c03f7c71f59`。原生 EnvironmentReflections Off 停用探针／天空采样，但 URP 仍可能使用 `_GlossyEnvironmentColor` 常量回退；没有额外改变全局颜色。

卸载前完整输入检查发现 **7 个 Cloth 材质共享旧包内一张 MatCap PNG**。这是独立的后置输入迁移事务，保 PNG 字节、Importer 设置、mip 采样和材质其余保存字段；不改写之前 8 批 journal。回退时先恢复这一后置事务，再按反序恢复材质批次。卸载后须先通过 Client 重装原旧包，才可恢复指向其 PNG／Shader 的原始资产。

## 退役结果

- 生成器缺专职包时明确失败，不再创建旧 lilToon 材质；Environment 透明场景件继续使用 Environment。诊断仍可识别旧名，PMX 显式旧 profile 的迁移兼容代码保留，新导入默认 2。
- 11 个旧 PMX profile 0 已迁到 Specialized 2，外部 remap、模型 GUID 与持久子资产身份通过验证；81 个已有 Environment 1 配置保留。
- HoURP 默认 Lit 已显式迁至 stock URP Lit，保 GUID 和源有效粉色金属输入、直接高光开／环境镜面关；源用户修改精确备份。该原生模型与旧 GGX／Ho 专用 pass 的差异已记录。
- 临时预览已清除；7 个 MatCap 引用转入工程自有 PNG。生产 Apply→新进程 Verify/Restore 演练恢复 14 个原文件精确字节并移除新目录，随后正式重做 Apply／重载，卸载后再验证仍通过。源 PNG 字节、Importer、完整 mip 采样与材质其它序列化字段保持一致。
- 卸载前 fresh 审计：1695 个材质、7384 个槽、7237 个已导入 Assets 文件，无旧 Shader／包依赖，92 个 PMX 中 profile 0 为 0。只移除 `jp.lilxyzw.liltoon`，经过一次域重载，所有其它直接依赖保持原 packageId／路径。
- 卸载后的新 Editor 进程重新编译并验证默认 Lit、保留输入及完整原生图：1695 个材质、7384 个槽、0 个材质对象曲线、0 个旧材质、0 个审计错误。原有 12 个 Missing Shader 的资产 GUID／localID／路径集合与阶段四 A 完全相同，无新增缺失 Shader。
- 旧 `ProjectSettings/lilToonMaterialMigration.asset` 已在卸载后按原 SHA 备份移除；生产 Assets／ProjectSettings 的材质、场景、预制体、动画及 meta 不再引用旧包的 122 个资产 GUID。Ho 管线的历史命名 producer（例如 MaterialGradient Demo）继续保留，识别依据是实际旧 Shader／GUID／包依赖。

派生纹理约 1.2 GiB mip 数据，对应 Unity hex 序列化工作文件约 2.4 GiB；这些像素资产按专用目录规则纳入已有 Git LFS，普通材质、配置和 meta 继续文本管理。没有把大块像素内容当成可读配置 diff。

提交审查还闭合了 HEAD 与工作树的差异：补入迁移直接依赖的 23 张原始输入图及 meta、必要父目录 meta；将工作树在本轮开始前已删除的旧导出测试及唯一引用场景纳入退役提交，清除其中 43 个旧 Shader 材质。未按相似文件内容猜测 GUID 搬迁。提交索引的 1429 个 `.mat` 再次扫描，旧包 8 个真实 Shader GUID 引用为 0；其余原有并行修改继续保留。

BREAK_URP 迁移提交为 `3a46a8b`，HoUnityTools 工具为 `c2bb5fd`，HoURP 默认材质为 `bcc15df`；管线的 Eye 数值输入提交为 `89563aa2`，材质 UPM 的 B3a 输入收口为 `6600122`。完整恢复证据保存在工程外，不包含在临时预览目录中。

验证的是数据、引用、采样、事务恢复与无旧包编译。新家族模型的视觉差异已逐材质记录，最终美术表现由用户在工程中验收；不宣称 167 个材质逐像素复刻旧 toon。

执行证据根目录：`D:/Temp/ho-specialized-upm-stage4c-20261126/`。主要文件为 `production-preview-review.json`、`production-vs-validated-clone.json`、`reload-validation.json`、`pmx-backup/`、`urp-default-migration.json`、`retained-rehearsal-integrity.json`、`retained-inputs.json`、`remove-legacy-v2.json` 及其 fresh sidecars、`final-native-audit.json`、`final-summary.json`。最终原生审计 SHA256：`e0a12f5c121338e490a5bc9ed543a300fb36c367d018141d661588f29b84de43`。
