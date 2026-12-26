# 环境材质迁移与回退

[Environment URP](index.md) · [清单工具](https://github.com/HollowAmeChan/HoShader/blob/main/Environment_URP/Tools~/Migration/README.md) · [编辑器入口](../Editor/Migration/EnvironmentMaterialMigration.cs) · [映射规则](../Editor/Migration/EnvironmentMaterialMapping.cs)

迁移按独立 `.mat` 文件原位改写并保留 GUID。工具只处理映射表内的 Shader 与可确认用途的环境材质。项目使用其他目录体系、源 Shader 或程序化材质时，先对照本页的映射和检查项。

> **写入范围**　Apply 会修改清单里已批准的材质。场景内的探针绑定、模型内嵌子材质、脚本和动画属性不随之自动迁移。生产批次前留存固定灯光、曝光、相机和烘焙状态的画面对照，备份目录位于项目外。

## 清单与编辑器

仓库的 `Tools~/Migration/inventory.py` 读取文本资产与元文件，输出 `environment-materials.json` 和 `environment-materials.csv`。CSV 供审阅，Unity 读取 JSON。清单脚本随源码提供，需保留相对 Runtime 目录结构。默认批准数为零。场景、天空、水面、变体的筛选条件见[工具参数](https://github.com/HollowAmeChan/HoShader/blob/main/Environment_URP/Tools~/Migration/README.md)。

| Tools → HoShader → Environment URP → Migration | 行为 |
| --- | --- |
| Preview inventory | 只预检。有批准行时检查批准集合，否则检查符合范围且无阻断项的行 |
| Apply approved inventory | 要求明确批准的清单和空的项目外备份目录。逐项核对路径、GUID、文件与元数据摘要、Shader 身份和未保存改动。先备份，再原位写入 |
| Restore material backup | 从原备份目录读取 `environment-backup.json`。文件需仍匹配原始或迁移时保存的内容。后续人工修改会阻止直接恢复 |

应用后刻意编辑过资产时，重新生成清单。直接变体与其父材质需同批处理。独立覆盖无法映射时会阻断，不能通过修改 approved 字段消除兼容问题。

## 视觉与数据差异

| 数据 | 需要核对的结果 |
| --- | --- |
| 表面 | 保留纹理引用、UV 变换、色调、队列、剔除与深度状态。检查透明、裁切、阴影和物体运动矢量 |
| 透明与投影 | 子通道采用静态阈值。检查近远景边缘、发光和遮片 |
| 描边 | 映射以旧宽度 0.08 对应 1 px 为起点。着色使用目标像素宽度，远近镜头都需复核 |
| 平面反射 | 显式开启反射的透明源走 Planar Probe Transparent，其余普通场景表面走 Lit。另在场景内恢复探针的 Renderer、子网格、槽、强度、光滑度门限、色调、翻转、边缘与距离淡出 |
| 光照 | 核对主灯和附加灯接收强度、各阶 Cast、漫反射上限、实时 AO、直接高光和环境反射。投影分界可对照单灯与多灯 |
| 天空 | Cubemap、6 Sided、Gradient 和 Sphere 分别映射到对应 Shader，保留可匹配参数。隐式默认天空是引擎资源，需单独处理 |
| 外部引用 | 复核模型导入器材质重映射、场景和 Prefab 的实际 Renderer、脚本生成或修改的材质以及动画绑定 |

[平面反射、天空与材质参数](index.md)
