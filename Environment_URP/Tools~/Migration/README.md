# Environment 材质清单工具

[迁移与回退](../../Documentation~/Migration.md) · [扫描脚本](inventory.py) · [Unity 入口](../../Editor/Migration/EnvironmentMaterialMigration.cs)

在源码的 `Environment_URP` 目录执行，`$ProjectRoot` 和 `$InventoryOutput` 分别是 Unity 工程与项目外输出目录。脚本按已知源 Shader GUID、内置天空 ID 和环境归属规则筛选。舞台路径条件为 `Assets/00动画` 下的 `MMD场景`、`MMD动画场景` 或 `HO静帧场景`。`--approve-material` 只缩小合格集合，不能让任意工程或 Shader 通过预检。

```powershell
py -3 .\Tools~\Migration\inventory.py "$ProjectRoot" "$InventoryOutput"
```

`environment-materials.json` is the full inventory. `environment-materials.csv` holds the material list for review, with direct references and reasons for withholding or staging each material. The JSON also lists stage model importer remaps. Unity must still check model material subassets, transitive scene and prefab dependencies, animated shader-property bindings, and scripts that generate or mutate materials.

The inventory starts with zero approved rows. Use a separate output directory for each batch.

| Option | Selects |
| --- | --- |
| `--approve-pilot` | Eligible surfaces in the hard-coded pilot directory. |
| `--approve-stage Assets/00动画/MMD场景/<stage>` | Eligible surface materials in the named production stage directory. |
| `--approve-sky` | Gradient, sphere, cubemap and six-sided sky assets in production stages or directly referenced by them. |
| `--approve-water` | Eligible opaque water surfaces for a dedicated visual review. |
| `--approve-material Assets/.../Name.mat` | One eligible exact path. Repeat for multiple paths. |
| `--approve-scene-environment` | Scene-owned floors and skies established by a matching `--role-evidence` file. |
| `--approve-linked-variant Assets/.../Child.mat` | A direct stage variant and its source material in a single backup and apply. |

Use `--role-evidence <evidence.json>` to include reviewed renderer ownership evidence in the inventory. This file stays with the project-specific reports. Each entry identifies the material path, GUID, source SHA-256 and the scene or importer evidence supporting its role. Existing shader compatibility blockers continue to apply. Linked migration retains the child material's parent reference, cull override and DepthOnly state. The editor preflights inherited shader values and rejects distinct overrides that lack a mapped equivalent.

Sky conversion preserves the material asset and its matching shader properties. Built-in sky shader IDs 103 and 104 select the new cubemap and six-sided shaders. The JSON lists scenes that reference Unity's implicit default sky material separately, since these references point to engine resources. Existing Environment URP materials are marked as migrated on subsequent inventories.

With the package installed in a validation project, use **Tools → HoShader → Environment URP → Migration → Preview inventory**. For a command-line Editor run, use these execute methods.

| Action | Execute method | Additional arguments |
| --- | --- | --- |
| Preview | `HoShader.EnvironmentURP.Editor.EnvironmentMaterialMigration.PreviewFromCommandLine` | `-hoEnvironmentPlan <inventory.json>` |
| Apply | `HoShader.EnvironmentURP.Editor.EnvironmentMaterialMigration.ApplyFromCommandLine` | `-hoEnvironmentPlan <approved.json> -hoEnvironmentBackup <empty-external-directory>` |
| Restore | `HoShader.EnvironmentURP.Editor.EnvironmentMaterialMigration.RestoreFromCommandLine` | `-hoEnvironmentBackup <existing-backup-directory>` |

Apply validates every approved row before editing, including raw asset and metadata SHA-256, source shader identity, asset GUID and unsaved changes. It backs up each material and its metadata, updates the existing material asset in place and records the exact saved hash for restore. Restore verifies each file still matches either its original bytes or its saved migration before writing. A renewed inventory is required after intentional changes to the source assets.

The mapping carries texture references and sampled UV placement, tint, render queue, surface and alpha state, cull/depth flags, emission, reflection inputs, AO inputs and outline mask and tint. The outline curve uses a one-pixel starting point for the legacy default width, with scene retuning for other camera distances. The transparent depth and shadow passes use a static threshold in place of source dithering. The preview logs legacy lighting and renderer behaviors that need visual review. Use separate review batches for sky and water. Uncertain character accessories and active legacy-only effects remain blocked in the inventory.
