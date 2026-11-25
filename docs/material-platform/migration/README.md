# 迁移清单与原始资产备份

`scan_project.py` 是只读扫描器，不启动 Unity，不改生产材质或导入设置。它读取当前 ShaderLab 属性声明和 Unity 文本资产；通过 Renderer 槽、Prefab 覆盖、模型导入重映射建立引用图，记录原始保存项与当前 Shader 声明的差异。它不是 AssetDatabase 的替代品，也不会仅因文件名含 Hair／Body 就批准迁移。

依赖：Python 3.10+、`rg`、PyYAML。运行示例：

```powershell
python -X utf8 docs/material-platform/migration/scan_project.py --project D:/Unity_Project/BREAK_URP --shader-root D:/Unity_Fork/lilToon/Assets/lilToon --shader-root D:/Unity_Fork/HoShader --output D:/Temp/ho-specialized-upm-stage4a-20261126
python -X utf8 -m unittest discover -s docs/material-platform/migration -v
```

输出必须位于生产工程之外：

- `serialized-material-audit.json`：Shader 来源／默认值、实际 `.mat` GUID、字节哈希、保存的浮点／颜色／贴图／ST、队列／关键字／标签／Pass、仍声明的输入与已退役保存项、引用和暂定目标。
- `serialized-material-audit.md`、`provisional-migration-map.csv`：便于逐项核查的目标、证据、缺口和原始哈希。
- `lil-materials-original.zip`：待迁移 `.mat` 与 `.mat.meta` 的逐字节备份。
- `lil-reference-assets-original.zip`：关联场景／Prefab、模型重映射 meta，以及隐式旧 PMX 导入 meta 的逐字节备份。FBX／PMX 原始模型二进制未修改，未在此重复打包。

备份首次创建后不能被新状态静默覆盖。重复运行会比较所有源文件哈希；资产已变动时必须保留旧备份并选新输出目录。真正执行迁移前，还需再核对映射记录的当前哈希，并由 Unity API 处理变体、Prefab 覆盖和导入结果。原 Shader 的关键字仅保存为恢复信息，不能直接拷贝到新 Shader。

## 明确边界

- Git 忽略不等于 Unity 忽略：工程扫描覆盖实际 Assets 与内嵌 Packages，排除点目录和 `~` 目录；资产数分开登记。工程根目录的 `RetiredShaderMaterials` 不算仍导入的资产。
- 只扫描文本中真实出现的 Renderer 引用、Prefab 材质覆盖和 `ModelImporter.externalObjects`。FBX 内嵌材质、PMX 生成子资产及其 fileID、外部包缓存、动态材质和继承覆盖仍需原生检查。没有发现显式嵌入引用不代表没有嵌入材质。
- 材质角色名称是暂定线索，单槽 Renderer 和 Ho 部件标签可补充证据。多槽 Body 根不使所有槽都变成皮肤。Ho 标签按 Renderer 生效，不是逐材质类别；跨组冲突和 Prefab 继承的最终胜出者仍需 Unity 判定。
- 单个 `.mat` 可能同时供皮肤、眼睫或头发的不同 Renderer 使用。清单会标记 `requiresPerSlotVariantReview`，不能直接全局替换 Shader；必要时保留原资产 GUID，并显式规划派生材质和各槽重绑定。
- 原始存储中 `_UseHair` 等非零项可能已不在当前 Shader 声明中，不能恢复为功能。声明中的布尔值也只是配置，不能替代其强度、关键字及生产者可用性判断。
- 场景的内置材质 GUID 单独识别。无法在 Assets／内嵌 Packages 找到 meta 的引用按缺失记录，不能冒充已解析的二进制模型材质。
- 此扫描不修改任何动画绑定。只在 `.anim` 的材质属性／材质数组绑定声明中报告静态引用；脚本写属性和运行时生成在单独代码审计中处理。

所有暂定目标都为 `readyToApply=false`，须按引用上下文完成角色与差异复核后再形成执行批次。

## 原生核对入口

HoUnityTools 的 `Editor/MaterialMigration/HoNativeMaterialReferenceAudit.cs` 提供原生审计，不要求材质 UPM 互相依赖。独立复核工程可只复制该文件到 `Assets/Editor`；已有 HoUnityTools 的工程直接使用。设置工程外新报告路径环境变量 `HO_NATIVE_MATERIAL_AUDIT_OUTPUT`，通过 Unity CLI 执行 `Hollow.HoUnityTools.Editor.MaterialMigration.HoNativeMaterialReferenceAudit.Run`。它用 AssetDatabase 检查导入材质子资产／fileID、模型外部关联、真实 Prefab 继承和槽位；场景在 PreviewScene 中读取并关闭、不保存。动画同时读取 native float／object-reference 绑定，包括从模型导入的 AnimationClip。报告包含错误与逐文件覆盖清单；有错误时不得视为全工程核对完成。

`Editor/NativeMaterialReferenceAuditChecks.cs` 是一次性 fixture，只能在全新批处理复核工程显式设置 `HO_NATIVE_AUDIT_FIXTURE=1` 后运行。它创建测试资产，因此不能复制后直接在生产工程调用。工具本身不修改材质、Prefab、场景或导入设置；Fixture 验证原始资产与 meta 的字节哈希保持不变。生产工程的原生报告仍是下一阶段入口，当前文本结果不能替代它。

外部 `.mat` 转换器的具体字段决策和事务设计见 [ExternalMaterialConverter.md](ExternalMaterialConverter.md)。当前 PMX `Audit/Apply/Restore` 只升级旧导入生成路径，不转换已经外部关联的 `.mat`；不得把它的验证通过当成 167 个材质已经迁移。
