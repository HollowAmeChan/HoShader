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

`EndfieldOriginalStageIntegration`核验原source DTO与BC7 payload hash，给现有ground/backdrop覆写原mesh/材质/TRS；`EndfieldGridFarStageIntegration`添加原draw102。两者不证明原完整MRT/MV/TAA、所有fog/dissolve/外球或任意自由相机等价。详见shader包[几何与舞台档案](../../ZMD_URP/Documentation~/TechnicalAudit/04-StageGeometryAndMotion.md)。

## 场景清理要求与本轮已证实结果

1. 对旧stage FBX prefab实例原地完全unpack，保留当前两个renderer、transform、原mesh/material及camera/feature的object引用；不重新拟合舞台。
2. 按当前真实内容改root语义名；旧作者/研究来源留本档案与历史证据，不能仅删除名字掩饰仍在用的资源。
3. 保存重开后查当前scene dependency闭包，应不再依赖`EndfieldUIStage.fbx`或Goo stage shader/材质/环境贴图。
4. 对比unpack前后同相机/pose的画面与scene对象/feature引用；原floor/wall资源与材质值不因UI工作被重写。
5. 旧Goo/社区研究文件继续在Git忽略目录保存，不删除用户原blend、不清理历史结果。实际生产闭包清理与历史资产留存并不冲突。

### Setup v3 的保存重开与依赖检查

本轮第 3 次 Setup 执行完成了正式场景配置。本机忽略目录中的报告为
[viewer-setup.json](../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerSetup/viewer-setup.json)，
schema 为 `zmd-viewer-setup-v1`，对应执行日志为
[viewer-setup-v3.log](../../Tests~/ZMD_viewer/UnityProject/viewer-setup-v3.log)。2026-11-16 复核时报告 SHA256：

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
shader 包的[来源与遗留档案](../../ZMD_URP/Documentation~/TechnicalAudit/05-ProvenanceAndLegacy.md)
继续保留。原游戏资产、初期 Goo Blender 研究来源和任何仍有权利归属的第三方内容，
都不能因 unpack、改名或移动目录而变成查看器自有资产。

该依赖检查只针对 `/MenuStage/` 路径。闭包中还存在 `StudioReflection.cubemap` 等
其它来源需逐项追溯的资源，不能把本轮结果扩大为“全部社区或 Goo 来源已消失”。
报告未生成 unpack 前后同帧 A/B，也未证明所有 scene object / Feature 引用或最终画面
完全相同。迁移后最终 Player、Inspector 集成和画面结果仍须各自验收，本节不提前宣称通过。
上述 JSON / 日志属于本机证据，不随可分发 UPM 包提供；报告被后续 setup 覆盖时，
需用 hash 和对应执行日志区分轮次。

## 唯一测试工程的路径与脚本身份问题

现行工程路径为仓库根下的 `Tests~/ZMD_viewer/UnityProject`，绝对路径是
`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。它位于两个可分发 UPM 包根
`ZMD_viewer` / `ZMD_URP` 之外。包内 `ZMD_viewer/Tests~/Editor` 保留测试源码，
运行时由工具同步到这一唯一工程；不在包内另建工程副本。

此前工程一度位于 `ZMD_viewer/Tests~/UnityProject`，同时又通过本地 UPM 依赖引用
其外层 `ZMD_viewer` 包。完整重建 Library 后仍发生官方 ShaderGraph metadata
导入失败与 SceneTemplate `CreatePipeline` 的空类型异常，因此再次清缓存不能解释或
解决这一现象。2026-11-16 的
[移动前脚本身份快照](../../Tests~/ZMD_URP/Research/ViewerMigration_20261116/nested-path-identity-before.json)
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
哈希核对、Inspector 和 Player 运行结果仍待分别记录，不能仅凭移动完成就宣称修复通过。

## 材质遗留参数审计

当前正式Face保存`_FaceSDFChannelMode=3`（NativeWrapped）、`_SkinNative=1`。shader仍保留GooAngle、`_FaceSDFGooCenter`与`_FaceSDFGooSharpness`，但该face路径不执行GooAngle；序列化中有值不代表画面在使用它。

这些属性应放Inspector“历史比较/兼容”区域，准确标注非当前原生默认，而非简单换掉名称后继续呈现成正式参数。删除属性需要先确认历史fixtures和导入兼容；不为清理UI修改已验证算法或材质值。Cloth额外艺术波瓣、旧Kajiya与LUT BRG/Y-flip同理。技术细节见[来源与遗留档案](../../ZMD_URP/Documentation~/TechnicalAudit/05-ProvenanceAndLegacy.md)。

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

因此只借鉴交互概念和行为要求，独立编写C#/UI Toolkit结构与样式；不复制其bundle中的自编代码、shader、图标、字体或游戏资源，也不从第三方MIT/ISC声明反推整个站点许可。未向站点作者发送任何消息。前次材质/舞台只读调查仍保留在shader包[WarfarinStudioReference](../../ZMD_URP/Documentation~/WarfarinStudioReference.md)，当时的模块身份明确属于历史快照。
