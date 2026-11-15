# 查看器来源、舞台依赖与交互参考审计

日期：2026-11-16。审计方式：CLI/只读HTTP、源代码/Unity YAML/资产meta和历史证据检查；未操作桌面、浏览器或游戏，未注入/抓帧。本文把迁移前事实、预期改动与新验收分开，避免只改对象名就声称去除了二次资源依赖。

## 两个包的职责

`ZMD_URP`提供唯一角色材质与专用渲染Feature；`ZMD_viewer`提供数据驱动的角色/动作目录、UI、播放控制、相机及部件交互，依赖前者。真实游戏资源、MC1付费SDK、输出证据与唯一测试工程放在`Tests~`等忽略目录。查看器不复制第二套材质，不把研究native replay做成平行交付渲染器。

## 迁移前正式舞台的实际引用

只读检查原 `Tests~/ZMD_URP/UnityProject/Assets/EndfieldPreview/EndministratorPreview.unity`，scene SHA256为：

`979796747B2C278012CA19D77489D4B4EC0CE6800740A557E25888E60B42062A`。

此hash只标识这次检查的原场景。迁移与新的UI配置会改变scene，不能将新文件强行改回旧hash。

| 场景内容 | 实际资源/生产实现 | 来源结论 |
| --- | --- | --- |
| 女管理员 | `Assets/EndfieldLocal/Original/endminf.fbx`，正式Character材质，部分原切线派生mesh | 原角色与本地导出适配；非Goo角色材质链 |
| 地板 | `NativeStage061736/Meshes/CharFloorEffect.asset` + `OriginalStage/M_CharInfoFloor.mat` | 原CharInfo网格/BC7/SDF与选中原参数，普通URP色彩消费者 |
| 墙 | `NativeStage061736/Meshes/GeoSphere001.asset` + `OriginalStage/M_charInfo_wall.mat` | 原CharInfo网格/BC7/参数，普通URP色彩消费者 |
| 远处图案 | `GridFar/S_GridFar.asset` + `GridFar/M_GridFar.mat` | 原draw102几何/纹理与色彩路径，缺COLOR以白色明确适配 |
| 旧舞台层级 | `Assets/EndfieldLocal/MenuStage/EndfieldUIStage.fbx`，GUID `cedc56e81460cd04eb212ec5fc6fb1a4` | 仍是Goo导出prefab实例；mesh/material override未删除此层级依赖 |
| 旧root名 | `Endfield character menu stage — 新杨XIYAG source` | 已不能准确描述当前floor/wall的实际原资源来源，应按语义纠正 |

原floor材质shader GUID `a43b2c9e262940f0b10ede2f1a1f739a`，wall为`16f28d8d9d7a4b0fb496c3b304daef7e`，GridFar为`51665972133d4a038ffe22c588cf9aab`，对应`ZMD_URP/Runtime/Shaders/EndfieldMenuFloor.shader`、`EndfieldMenuWall.shader`、`EndfieldGridFar.shader`。

`EndfieldOriginalStageIntegration`核验原source DTO与BC7 payload hash，给现有ground/backdrop覆写原mesh/材质/TRS；`EndfieldGridFarStageIntegration`添加原draw102。两者不证明原完整MRT/MV/TAA、所有fog/dissolve/外球或任意自由相机等价。详见shader包[几何与舞台档案](../../../../ZMD_URP/Documentation~/TechnicalAudit/04-StageGeometryAndMotion.md)。

## 场景清理要求与本轮已证实结果

1. 对旧stage FBX prefab实例原地完全unpack，保留当前两个renderer、transform、原mesh/material及camera/feature的object引用；不重新拟合舞台。
2. 按当前真实内容改root语义名；旧作者/研究来源留本档案与历史证据，不能仅删除名字掩饰仍在用的资源。
3. 保存重开后查当前scene dependency闭包，应不再依赖`EndfieldUIStage.fbx`或Goo stage shader/材质/环境贴图。
4. 对比unpack前后同相机/pose的画面与scene对象/feature引用；原floor/wall资源与材质值不因UI工作被重写。
5. 旧Goo/社区研究文件继续在Git忽略目录保存，不删除用户原blend、不清理历史结果。实际生产闭包清理与历史资产留存并不冲突。

### Setup v3 的保存重开与依赖检查

本轮第 3 次 Setup 执行完成了正式场景配置。本机忽略目录中的报告为
[viewer-setup.json](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerSetup/viewer-setup.json)，
schema 为 `zmd-viewer-setup-v1`，对应执行日志为
[viewer-setup-v3.log](../../../../Tests~/ZMD_viewer/UnityProject/viewer-setup-v3.log)。2026-11-16 复核时报告 SHA256：

`2303ECCD73813213889091F9AB204EA87FF0997BE9EEC45454EF96E25BF555CD`。

`EndfieldViewerSetup.Configure` 在保存正式场景后重新打开同一场景，再读取
`AssetDatabase.GetDependencies(scene, true)` 生成该报告。报告和 v3 日志共同记录：

| 检查 | 本轮结果 | 能证明的范围 |
| --- | --- | --- |
| Unity / 场景 | `6000.3.15f1` / `Assets/EndfieldPreview/EndministratorPreview.unity` | Setup v3 执行时保存并重开正式场景；随后唯一工程再次移动，见下节 |
| 旧舞台 prefab | `unpackedLegacyStages=1` | 完全 unpack 一个旧 `EndfieldUIStage.fbx` 实例，清除其 prefab 继承 |
| 当前依赖闭包 | 共 155 项；`legacyStageAssetDependencyRemoved=true`；`/MenuStage/` 命中 0 项 | 保存重开后的场景不再依赖旧 MenuStage prefab 及该目录内资产 |
| 正式材质 / 既有动画 | `materialsUnchanged=true` / `baselineClipsUnchanged=true` | 配置前后正式 Materials 目录材质与 PreparedOriginal 基准动画文件哈希未变 |
| 兼容脚本身份 | `preservedControlsGuid=true` / `preservedCameraGuid=true` | Controls / SourceOverviewCamera 兼容脚本资源 GUID 保持原值 |
| 角色 / 可用动作 | `characterCount=1` / `playableMotions=24` | 本轮保存的女管理员 descriptor 及已绑定动作数量；不代替逐动作视觉验收 |

当前闭包仍明确包含原舞台 `NativeStage061736/Meshes/CharFloorEffect.asset`、
`GeoSphere001.asset`、`OriginalStage` 的 floor/wall 材质与纹理，以及 `GridFar` 资源。
去掉旧 prefab 继承不改变这些网格、材质、贴图的来源；上表“迁移前实际引用”与
shader 包的[来源与遗留档案](../../../../ZMD_URP/Documentation~/TechnicalAudit/05-ProvenanceAndLegacy.md)
继续保留。原游戏资产、初期 Goo Blender 研究来源和任何仍有权利归属的第三方内容，
都不能因 unpack、改名或移动目录而变成查看器自有资产。

该 Setup 依赖检查只针对 `/MenuStage/` 路径；当轮闭包仍包含 `StudioReflection.cubemap`，
不能把当轮结果扩大为“全部社区或 Goo 来源已消失”。报告未生成 unpack 前后同帧 A/B，
也未证明所有 scene object / Feature 引用或最终画面完全相同。旧反射绑定随后完成了
下节的独立清理与替换 A/B；该后续证据不补写为 Setup v3 自身已有的结果。迁移后
Inspector 集成另有真实审计通过结果，Player 集成结果见下文；原游戏画面对齐仍须另行证明。
上述 JSON / 日志属于本机证据，不随可分发 UPM 包提供；报告被后续 setup 覆盖时，
需用 hash 和对应执行日志区分轮次。

### 旧 StudioReflection 环境绑定清理与同相机 A/B

2026-11-16 本机在唯一外层工程以 Unity `6000.3.15f1` / `Direct3D11` 实际执行了
`EndfieldViewerEnvironmentCleanup`。[独立清理报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerEnvironment/20261115-194314-380/environment-cleanup.json)
schema 为 `zmd-viewer-environment-cleanup-v1`，`passed=true`，SHA256：

`E802646EC8DD65DD4E93BEB8CA5E6DD386FE1717F17EC304D7D8687999F66F53`。

报告目录中的 `20261115` 为 UTC 日期，执行时本机日期为 2026-11-16。本轮只替换精确
指向 `Assets/EndfieldPreview/StudioReflection.cubemap` 的场景绑定：1 个 RenderSettings
绑定与 `Character reflection[0]` 的 1 个 ReflectionProbe 绑定，目标均为原 CharInfo
资源 `Assets/EndfieldLocal/CharInfoCubemap/T_hdri_reflection_char_01.asset`。

| 检查 | 实际结果 | 证据边界 |
| --- | --- | --- |
| 保存与重开 | `saved=true`、`reopened=true`、`legacyDependencyRemoved=true`；重开依赖中旧 cubemap 命中 0 项 | 当前正式场景不再依赖该旧环境资源；不表示删除历史来源文件 |
| 替换前 / 替换后 / 保存重开后 | 同一保存 pose、默认相机、1280×720；每次 4 次 warmup 后读取 RGBAFloat | [before.png](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerEnvironment/20261115-194314-380/before.png)、[after.png](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerEnvironment/20261115-194314-380/after.png)、[reopened.png](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerEnvironment/20261115-194314-380/reopened.png) 为该次图像 |
| 两次浮点差异比较 | `replacementDifference` / `persistedDifference` 均 `exactMatch=true`，`differingPixels=0`、`differingChannels=0`、`maximumAbsoluteDifference=0` | 证明这次环境绑定替换及保存重开没有改变该固定状态输出；不是原游戏像素等价 |
| 图像有效性 | 三次均非有限像素 0、magenta 像素 0；平均亮度约 0.490821，非黑帧 | 通过本次捕获有效性门禁，不代替动态动作或自由相机验收 |
| pose / 舞台引用 / 受保护文件 | `poseUnchanged=true`、`stageBindingsUnchanged=true`、`protectedFilesUnchanged=true`；20 项文件 hash 不变 | 覆盖正式角色材质、原舞台材质、原 CharInfo cubemap、旧 cubemap 与 `StudioVolume.asset` 等登记对象 |
| 错误与 warning | `runtimeErrors=[]`；执行日志在同步 Editor `SingleCameraRequest` 捕获处有 2 次 temporary render texture warning | 本轮为零记录错误，不是零 warning；warning 及其调用栈保留在 [v5 执行日志](../../../../Tests~/ZMD_viewer/UnityProject/viewer-delivery-v5-final.log) |

旧 `StudioReflection.cubemap` 源文件与 `StudioVolume.asset` 均保留，hash 未变。
这次精确绑定清理不删除历史研究资料，不重命名第三方来源为自有，也不宣称所有后期、
光照或任意相机结果都与游戏一致。Player 构建与运行时交互仍按独立交付门禁登记。

后续 v8 的[环境复核报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerEnvironment/20261115-200334-169/environment-cleanup.json)
为 `alreadyClean=true`、`passed=true`，本轮替换数量为 0；两次浮点比较仍为零差异，
pose / 舞台引用 / 保护文件不变，`runtimeErrors=[]`。其 SHA256 为
`CF28BFA31D387D811E14CAD8748722B38A6B519F6B54D95C1525419393DB63B0`。
它证明已清理场景的复核与保存重开，不替代上文 `20261115-194314-380` 首次实际替换证据。

## 唯一测试工程的路径与脚本身份问题

现行工程路径为仓库根下的 `Tests~/ZMD_viewer/UnityProject`，绝对路径是
`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。它位于两个可分发 UPM 包根
`ZMD_viewer` / `ZMD_URP` 之外。包内 `ZMD_viewer/Tests~/Editor` 保留测试源码，
运行时由工具同步到这一唯一工程；不在包内另建工程副本。

此前工程一度位于 `ZMD_viewer/Tests~/UnityProject`，同时又通过本地 UPM 依赖引用
其外层 `ZMD_viewer` 包。完整重建 Library 后仍发生官方 ShaderGraph metadata
导入失败与 SceneTemplate `CreatePipeline` 的空类型异常，因此再次清缓存不能解释或
解决这一现象。2026-11-16 的
[移动前脚本身份快照](../../../../Tests~/ZMD_URP/Research/ViewerMigration_20261116/nested-path-identity-before.json)
记录了具体的路径遮蔽：

| 探针观测 | 移动前结果 |
| --- | --- |
| 取样与编译类型 | 6 个 MonoScript 均可加载，6 个对应编译 Type 均存在 |
| Assets 与本地 viewer | Assets 的 `EndfieldMc1Preview`、viewer 的 Controller / CharacterDefinition 均能取得 `GetClass` |
| 官方包脚本 | `URPBasicScenePipeline`、`UniversalMetadata`、`RenderPipelineResources` 的 `GetClass` 与脚本 assembly name 均为空 |
| `FileUtil.GetLogicalPath` | 官方 URP / Core 的物理 PackageCache 脚本错误映射为 `Packages/com.hoshader.zmd-viewer/Tests~/UnityProject/Library/PackageCache/...`；Assets 脚本也被映射到 viewer 包的 Tests~ 路径 |
| `PackageInfo.FindForAssetPath` | 官方 URP 的绝对路径仍可返回 URP 包，而 Core 资源基类的绝对路径返回 viewer 包；不同路径解析结果不一致 |

快照 schema 为 `zmd-package-identity-probe-v1`，SHA256：
`42278568371B35361306AA936703E68C0973E5950284DA7BC261C0F8FC9A9050`。
它是问题证据，报告没有健康检查的 `passed` 结论。

随后将同一个工程完整移动到当前仓库 `Tests~/ZMD_viewer/UnityProject`，未创建工程
副本；旧包内 `ZMD_viewer/Tests~/UnityProject` 目录已不存在。移动保留原 Assets、meta、
ProjectSettings 及本地证据；既有 Setup v3 报告和移动前快照的 `project` 字段仍记录
它们执行时的旧路径，不为配合新目录而改写历史报告。当前新位置的路径对照、资源
哈希核对与实际 Editor 审计结果如下。

### 移动后的对照证据

[移动后哈希记录](../../../../Tests~/ZMD_URP/Research/ViewerMigration_20261116/nested-path-move-after.json)
记录 `verifiedFiles=170`、`hashMismatches=0`、`oldNestedProjectExists=false`。
[移动前清单](../../../../Tests~/ZMD_URP/Research/ViewerMigration_20261116/nested-path-move-before.json)
保留了对应 170 项文件身份。
[移动后脚本身份快照](../../../../Tests~/ZMD_URP/Research/ViewerMigration_20261116/nested-path-identity-after.json)
记录 `loadedScripts=6`、`unresolvedScriptClasses=0`，三个抽查官方包脚本的
`FileUtil.GetLogicalPath` 均恢复为其官方包逻辑路径。移动后身份快照 SHA256：

`bf9cebee54ddee7b3c27d8b7c15dace081f21096aaf85392c964fffe80f74517`。

修正工程位置后，旧错误根目录期间已经生成的 ShaderGraph / SubGraph 导入产物仍需
显式重导。`EndfieldMovedPackageRepair.RunShaderGraphRepair` 先校验三个关键官方
MonoScript 的真实类身份，再按 AssetDatabase 依赖与源 GUID 依赖的并集，按依赖在先顺序
重导两个官方包中的 SubGraph，最后重导 ShaderGraph；它不请求模型、动画或材质重导。
每项加载子资源的类型和状态都写入报告，任何 Error / Exception / Assert 均阻止通过。

| 执行证据 | 报告结果 |
| --- | --- |
| [v1 失败报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MovedPackageRepair/shadergraph-repair-v1-failed.json) / [日志](../../../../Tests~/ZMD_viewer/UnityProject/viewer-shadergraph-repair-v1.log) | 只重导 33 个 Graph 时，8 个依赖坏 SubGraph 的 Graph 失败，24 条错误日志 |
| [v2 首轮报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MovedPackageRepair/shadergraph-repair-v2-first-pass.json) / [日志](../../../../Tests~/ZMD_viewer/UnityProject/viewer-shadergraph-repair-v2-subgraphs.log) | 42 个 SubGraph 首次重导时仍记录 10 项失败、39 条错误；33 个 Graph 已无失败，整体仍按严格门禁判失败 |
| [v3 确认报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MovedPackageRepair/shadergraph-repair.json) / [日志](../../../../Tests~/ZMD_viewer/UnityProject/viewer-shadergraph-repair-v3-confirm.log) | 42 / 42 SubGraph 与 33 / 33 Graph 导入完成，`failedSubGraphs=0`、`failedGraphs=0`、`loggedErrors=0`、`passed=true` |

v3 确认报告 schema 为 `zmd-official-shadergraph-repair-v2`，SHA256：
`51aeddaacd44dbe44d3b50f4c1813db185a7ed0d17a1aadb4f8472a1ba9ed9e8`。
上述失败记录与日志已保留，不能以最后一次通过抹去故障过程或将前次失败冒记为通过。

### 官方 SMAA 源 shader 旧导入产物的定向修复

Graph / SubGraph 重导通过后，[Delivery v5 构建日志](../../../../Tests~/ZMD_viewer/UnityProject/viewer-delivery-v5-final.log)
仍在官方 `Hidden/Universal Render Pipeline/SubpixelMorphologicalAntialiasing` shader
构建处失败：3 个错误均为无法打开 `SubpixelMorphologicalAntialiasingBridge.hlsl`，
错误位置仍带旧的 `Packages/com.hoshader.zmd-viewer/Tests~/UnityProject/Library/PackageCache/...`
前缀。失败的 [v5 Player 报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/player-build-v5-failed.json)
与 [v5 Delivery 报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/editor-delivery-v5-failed.json)
分别保留；这是同一路径迁移留下的源 shader import artifact，不能用前面的 Graph
通过结果覆盖，也没有通过删除 SMAA 或改写官方 shader 源文件绕过。

首次定向重导只检查源 hash、逻辑路径与 `GetShaderMessages`，其
[v6 前置初检报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MovedPackageRepair/shader-source-repair-v6-incomplete.json)
虽为 `passed=true`，后续 v6 仍因同一旧路径 shader variant 缓存构建失败。
[v6 Delivery](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/editor-delivery-v6-failed.json)
与 [v6 Player](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/player-build-v6-failed.json)
失败报告已保留。该初检只证明当时的路径与源检查，不能作为修复成功或所有 pass 已编译的证据。

随后将唯一工程的 `Library/ShaderCache` 移到外层隔离目录
`Tests~/ZMD_viewer/ShaderCacheBeforeSmaaRepair-v6~`，保留旧缓存；未据此重建其余 Library
或重烘动画。[显式修复工具](../../../Tests~/Editor/EndfieldMovedShaderSourceRepair.cs)的 `Audit`
改为先校验官方路径及 bridge 存在，再只对官方 SMAA bridge 和 shader 强制同步重导、
清理该 shader 的缓存，并对 Low / Medium / High 三个 preset 的 3 个 pass 分别实际同步
`CompilePass`，合计 9 次，逐项确认 `IsPassCompiled`。

强化后的[实际编译修复报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MovedPackageRepair/shader-source-repair.json)
记录 Unity `6000.3.15f1`、当前唯一外层工程、正确官方 `logicalPath`、
`compiledPasses=9`、`sourceUnchanged=true`、`shaderMessages=[]`、`error=""`、`passed=true`。
报告 SHA256 为 `8DDCF27721C3D815210D5D75CF926BE1D8D05DD8680ACBBEA29DA0B67C090DA1`；
重导前后官方 shader 源 SHA256 均为
`84D602C0D79ABAADDA480AB88B28B324529D50C8BD1D02D80F9FA1FB25DA6372`。

| 轮次 | 实际结果 | 留存与边界 |
| --- | --- | --- |
| v6 | 源重导初检通过，完整 Player 构建仍失败 | 上述初检与失败报告分开保留；前检查不足，不能以 `shaderMessages=[]` 替代 variant 编译 |
| v7 | 强化 Audit 后同一 Editor 进程的 BuildPlayer 在 `ShaderCompilation::TransientData::StripPasses` 原生崩溃 | [崩溃日志](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MovedPackageRepair/v7-native-crash/viewer-delivery-v7-final.log)与[crash.dmp](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MovedPackageRepair/v7-native-crash/crash.dmp)保留；该先后关系不能证明 `ClearCachedData` 单独导致崩溃 |
| v8 | 新 Editor 进程只执行 `VerifyCompleted`，不重复清理 shader 缓存；BuildPlayer 使用 `CleanBuildCache`，整体构建成功 | [v8 日志](../../../../Tests~/ZMD_viewer/UnityProject/viewer-delivery-v8-final.log)实际记录官方 SMAA 的 18 个内部 GPU program 成功序列化；分离进程与 CleanBuildCache 共同成功，不拆成单因素因果结论 |

`VerifyCompleted` 校验前次 9-pass 报告、Unity / 工程 / 官方 logicalPath 与当前物理源
hash，避免在构建进程再次清理 shader 数据；它不是重新执行 Audit。本轮没有删除 SMAA、
改写官方 shader 源或通过关闭渲染能力绕过编译问题。

### Editor 子项与 Player 验收状态

[Editor Delivery v8 归档报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/editor-delivery-v8-succeeded.json)
及[对应日志](../../../../Tests~/ZMD_viewer/UnityProject/viewer-delivery-v8-final.log)记录了新位置的实际 Editor 与构建子项：

- URP Basic / Indoors / Standard 三个 SceneTemplate pipeline 可创建。
- 正式场景重新打开成功，`missingScripts=0`；角色 render contract 有效。
- 24 个已绑定动作在册，场景没有旧 MenuStage 依赖。
- 真实 Inspector 审计通过：14 份材质 / 10 份主体材质哈希保持，58 个源 header
  比较无 mismatch，混合 Shader 选择的固定槽 Apply 与 Undo 都通过。详见
  [Inspector 实际审计](InspectorValidation.md#新位置的实际审计结果)。
- `shaderSourceRepairPassed=true`、`environmentCleanupPassed=true`、`inspectorPassed=true`；
  `playerBuildSucceeded=true`，Delivery 整体 `passed=true`。

Delivery v8 报告 SHA256 为
`BAC9ADFF9AA00384F514F12188FF1DD216920B9FFB3922106F4E2A74D8E37364`。
[Player v8 归档构建报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/player-build-v8-succeeded.json)
为 `result=Succeeded`、`errors=0`、`warnings=5`，输出 628,517,175 bytes，耗时约 225.87 秒；
SHA256 为 `862BDD17ED275C64EB43E6FE6F2B2C24A1E474DB8FA05DD60764234DE70EA3E6`。
5 条 warning 分别为两次 pipeline 主对象名与文件名不一致、一次 MC1 旧 API，以及
MenuFloor / Character 两处潜在未初始化变量 shader warning；零错误不写为零 warning。

此前 [v4 日志](../../../../Tests~/ZMD_viewer/UnityProject/viewer-delivery-v4-outside-upm.log)、
v5 / v6 失败报告与 v7 crash 继续保留。v8 构建通过不覆盖这些历史结果；后续 v10 构建、
查看器控制及既有 Player 回归已通过，v9 相机重置失败保留为历史结果。
v10 `overview_to_weapon` 的异常图保留；v11 同帧同 CPU 骨的旧 target / fresh render
对照已定位为测试采样时序问题，稳定暂停后的新图正常，未重烘动作或修改 MC1。
v13 Build / Viewer / 既有回归及实际 UI 图像已通过；最终 UI target 实际使用
`D32_SFloat_S8_UInt`，补足验证 target 的 stencil 后，搜索白块消失、文字可读。
v12 白块图保留为测试捕获配置故障证据，不归因为生产搜索输入坏，也不改写历史失败。
运行证据与复现命令集中见[本轮交付验收入口](DeliveryValidation.md)，不据构建结果宣称原游戏画面等价。

## 材质遗留参数审计

当前正式Face保存`_FaceSDFChannelMode=3`（NativeWrapped）、`_SkinNative=1`。shader仍保留GooAngle、`_FaceSDFGooCenter`与`_FaceSDFGooSharpness`，但该face路径不执行GooAngle；序列化中有值不代表画面在使用它。

这些属性应放Inspector“历史比较/兼容”区域，准确标注非当前原生默认，而非简单换掉名称后继续呈现成正式参数。删除属性需要先确认历史fixtures和导入兼容；不为清理UI修改已验证算法或材质值。Cloth额外艺术波瓣、旧Kajiya与LUT BRG/Y-flip同理。技术细节见[来源与遗留档案](../../../../ZMD_URP/Documentation~/TechnicalAudit/05-ProvenanceAndLegacy.md)。

## Warfarin Studio 今日交互调查

用户提供页面：[女管理员查看页](https://studio.warfarin.wiki/char?id=chr_0003_endminf)。本次在2026-11-16实际读取部署HTML/JS/CSS，并重新构建公开模块图；没有沿用昨日已过期的入口当作当前证据。

| 身份 | 本次HTTP结果 |
| --- | --- |
| entry | `/_app/immutable/entry/app.1ObM7dVD.js` |
| char route | app dictionary的`/char:[4]` → `nodes/4.DmkW9Ysg.js` → `chunks/BlOf_LED.js`与共享Studio模块 |
| 共享UI/控制 | `chunks/CkwrAsRK.js` |
| 英文交互标签 | `chunks/CkNgks95.js` |
| 公开模块图 | 43个JS/CSS文件，合计1,876,391 bytes；无模型/贴图完整下载 |
| 隔离manifest | `research~/WarfarinStudioReference_20261116/public-module-manifest.json` |
| manifest SHA256 | `D6E66E63F8E9F4861B4724A6CA8B2B30EA7CE0348D967CA18BFB478499BE969F` |

manifest记录逐URL/hash/byte length。部署键不是已确认的Git commit；后续页面更新时重新记录，不覆盖本次模块证据。本次只验证HTTP可见代码与标签，没有运行网页WebGL，以下不作为它实际画面的验收声明。

### 可借鉴的具体设计

| 功能 | 当前部署中观察到的结构 | 本查看器的实现方向 |
| --- | --- | --- |
| 角色选择 | Models独立入口、kind分类、loading/not-found/load-error反馈 | Character descriptor目录，缺本地资产明确提示，切换时清旧actor inputs |
| 动作浏览 | Featured / All；Menu moments、Battle、Movement、Skills、States分组，loop/pose标识 | 按原动作元数据分类和搜索，保留原clip名、时长/循环来源、加载状态 |
| 播放transport | Play/Pause、时间轴seek、Previous/Next frame、speed、loop；可隐藏bar | 底部紧凑常驻transport；滑块与当前自然播放时钟同步，暂停与seek不重复推进Animator |
| 相机 | reset camera+model(F)、lock/unlock(C)、FOV、orthographic、front/back/left等视图、轨道中心 | 首先reset到保存原机位，独立viewer orbit；不能把自由机位覆盖原Overview证据 |
| 部件与表情 | props开关、unmasked入口、Expressions面板、pose分类 | 部件开关保留Overlay helper联动；表情仅对有真实atlas/曲线绑定的角色启用 |
| 普通观看与调试 | Display/Shading、Lighting、Camera、Backdrop、Playback、Resolution分组 | 普通播放与材质/feature诊断分开，不让大量技术参数盖住角色 |
| 背景 | Light menu / Dark menu / Grid / Black / White / Gray / Custom | 本轮优先使用原CharInfo舞台；测试纯色可做明确调试视图，不当原场景替代 |
| 非阻塞可视空间 | 工具窗口/面板独立开关，Hide UI(H)，playback bar可单独隐藏 | 面板紧凑、可收起，保留观测渲染区域；隐藏UI不影响动作时钟和Feature |
| 后续设施 | screenshot、透明背景/尺寸、骨架/wireframe、声音/foley、cutscene demo | 非本轮必要项；等基础真实动作与材质链稳定后逐项独立验收 |

不能只因为标签里有功能就承诺本轮全部移植。root主线本轮确定范围是独立角色目录、动作分类搜索、播放/暂停/循环/时间轴/速率、相机reset及部件开关；已做功能与未来项应在UI/报告中区分。

### 仓库与许可核查结果

部署About的“Open-source software”明确列第三方：three.js、camera-controls、Svelte/SvelteKit、Tailwind CSS、Bits UI为MIT；Lucide为ISC。其自编查看器没有在所查About/模块链接中提供已确认的源码仓库或本体license。字体另有HarmonyOS Sans许可入口，也不能移用为查看器代码许可。

2026-11-16读取GitHub公开repository search，查询`"studio.warfarin.wiki"`、`"warfarin studio"`、`warfarin-viewer`均为0个结果。该有限搜索不能证明源码一定不存在；准确结论是**当前尚未确认公开源码仓库及查看器本体许可证**，不能声称已确认开源。

因此只借鉴交互概念和行为要求，独立编写C#/UI Toolkit结构与样式；不复制其bundle中的自编代码、shader、图标、字体或游戏资源，也不从第三方MIT/ISC声明反推整个站点许可。未向站点作者发送任何消息。前次材质/舞台只读调查仍保留在shader包[WarfarinStudioReference](../../../../ZMD_URP/Documentation~/Archive/2026-11/WarfarinStudioReference.md)，当时的模块身份明确属于历史快照。
