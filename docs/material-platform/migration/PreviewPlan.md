# 材质预览计划与引用所有者

`build_preview_plan.py` 读取原始文本清单、原生 v2 审计及其角色复核，生成 JsonUtility 可读取的 `{ rows: [], slotActions: [] }` 计划。不启动 Unity，不修改生产资产、UPM 或原始备份。

```powershell
python -X utf8 docs/material-platform/migration/build_preview_plan.py `
  --inventory D:/Temp/ho-specialized-upm-stage4a-20261126/serialized-material-audit.json `
  --native-audit D:/Temp/ho-specialized-upm-stage4a-20261126/native-production-audit-v2.json `
  --role-review D:/Temp/ho-specialized-upm-stage4a-20261126/native-role-review.json `
  --output D:/Temp/ho-specialized-upm-stage4b1-20261126/preview-plan.json `
  --batch-id stage4b1-all-20261126
```

`--include-guid GUID1 GUID2` 可生成小批次，也支持重复参数或逗号分隔。输入必须是原始 167 个外部 Assets 材质中的 GUID。HoURP 默认材质不进入原地应用行。生成前核对全部原始材质、meta 和源 Shader 字节哈希；原生角色报告必须绑定对应 v2 审计及文本清单的哈希。输出只能是生产工程外的独立 JSON。

B2 共享槽计划须显式增加 `--resolve-reference-owners --retain-mixed-model-anchors`，并使用新的输出文件与 batch ID。这两个策略默认均关闭；第二项不能单独启用。生成器只保存全部展开意图和原生 v2 的 `GetExternalObjectMap` 键证据，不在 Python 中凭名称折叠继承对象。`modelOwnerEvidence` 保留每个类型／源名称键与混合家族要求；唯一键也不能把同一模型的 Skin／Eye 等不同槽全局分开。v2 没有未显式映射的 `ModelImporter.sourceMaterials`，这一点不作推断。

B3a 可另加 `--create-model-wrappers`，要求上述两个 owner 策略同时开启。此项默认关闭；开启后 Unity Preview 冻结模型结构和逐槽绑定 recipe，Apply 创建连接源模型的 Prefab Variant，复核全部家族分流并将新资产纳入 journal。原模型与 meta 保持只读，既有场景不会自动改为引用 wrapper。`NotCreated` 与实际生成并验证的 wrapper 必须分别计数。

Unity 中的 `HoMigrationReferenceOwners.Resolve` 读取真实 prefab 继承链与逐槽 override，折叠到已计划的相同目标所有者；相反的 retain-anchor 意图保留为精确场景／prefab override。每条展开意图、容器 asset/meta 哈希、策略与 plan fingerprint 均进入报告。Apply 前重算，写入后逐条验证；被折叠的只读容器同样受 Restore 哈希保护。

FBX／OBJ 导入键来自完整 `SourceAssetIdentifier(type,name)`，显式项取 `GetExternalObjectMap`；未显式项仅在可用的 `ModelImporter.sourceMaterials` 与原嵌入材质 GUID/localID 唯一对应时使用。多个键指向同一外部材质时不任选其一。PMX 可通过可选 importer 的权威 report index/identifier、持久 mesh GUID/localID 及实际 Renderer 单槽对应来区分。持久报告不使用 instanceID。

混合模型默认策略明确保留原 GUID 的 anchor，全部旧 shader 仍需退役；无法在导入器中证明逐槽细分时，报告记录每条未满足家族要求及待建 wrapper。`NotCreated` 的 wrapper 是后续工作，不能计作已完成。首个可写 prefab／scene 的家族仍按精确意图执行；这项模型默认例外不能吞掉 retain-anchor 或场景覆盖。精确 remap 事务仅备份／写入 importer meta，重导入并验证全部实际槽；原始模型字节作为只读依赖。

## 分配依据

实际 Renderer／模型默认材质槽优先，结合部位贴图与当前声明且有门控的 `_UseSSS`、`_UseReflection`、`_UseSilk`。退役的 `_UseHair`、`_UseSkinSSS` 不作为依据。没有引用的副本仅能借助相同贴图 GUID 的已用材质提出候选；多个家族共用同张图时不会任取其一。

这次逐项复核修正了沙发被“发”字误归 Hair、发圈被 Hairtie 名称误归 Hair，以及马尾宇宙猫装饰被 Body/Eye 词误归人物皮肤/眼部的情况。Sour 的 W.png 已目视确认服饰褶皱／缝线等图集内容；005_HL 则实际引用与眼／瞳材质相同的 eye2 图。通用与无引用材质允许明确标注 `PROVISIONAL CLOTH FALLBACK`，不冒充已证实的服装用途。

`targetFamily=Eye` 既包括眼部，也包括当前 Skin 不支持的透明面部覆盖近似，如腮红。`proposedDifferences` 会列出新模型、旧 SSS、描边等变化。它不等于用户接受：每行 `reviewed=false`、`acceptFamilyModelChanges=false`、`acceptedDifferences=[]`。

## 共享材质与原 GUID

- WTD Head：原 GUID 留给 Skin 的 Body／鼻尖，单独眉／睫毛／瞳孔槽提出 Eye 覆盖近似。
- 羽啾 Head：原 GUID 留给 Skin，模型默认槽中仍使用同一材质的眼部／眉睫提出 Eye 分流。已有单独眼材质仍有自己的行。
- 未命名原型材质：当前 SSS 启用，原 GUID 留给 Body2／head／鼻尖的 Skin；发束为 Hair，眼／睫毛为 Eye，发绳／结／裙鞋为 Cloth。
- UV7：原 GUID 留给服装／装饰 Cloth，耳朵槽明确提出**暂定** Skin 表面近似；原生耳部角色不能证明皮肤／绒毛／服饰，其复核要求保留在动作中。

同一源 GUID 与目标家族共用一个未来 fork 路径。只有确实需要分流的源材质产生逐槽动作。保留原 GUID 的动作不重新绑定；模型默认槽一律 `model-remap-review`，需要选择 importer remap、Prefab 或场景覆盖的实际所有者。展开出来的继承实例不能当成独立的批量改写指令。

如果皮肤与眼等内容在同一个 Renderer 的同一个材质槽里混合，材质计划不能把它按三角形／UV 岛分开；行中会记录整槽近似及后续几何／资产分割需求。

## 检查

```powershell
python -X utf8 -m unittest discover -s docs/material-platform/migration -p test_build_preview_plan.py -v
```

边界检查覆盖原 GUID anchor、四家族原型分流、UV7 的暂定耳部选择、模型键完整性／混合意图、显式 owner／wrapper 策略、未来 fork 路径复用、沙发／发圈纠错、词名与退役旗标不作证据、当前丝光门控、贴图 GUID 佐证与歧义回退、小批次及原始容器哈希。
