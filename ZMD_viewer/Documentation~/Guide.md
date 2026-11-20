# 查看器使用与扩展

本页记录长期接口和来源边界。当前验收以 [Validation](Validation.md) 为准；
历史搬迁、故障诊断和逐轮报告保存在 [2026-11 归档](Archive/2026-11/DeliveryValidation.md)。

## 包的职责

| 所属 | 负责内容 |
| --- | --- |
| `ZMD_URP` | 唯一角色材质、固定贴图槽、HLSL、舞台 Shader、专用 Renderer Feature |
| `ZMD_viewer` | 角色与动作描述符、UI Toolkit、播放、相机、部件交互和本地导入包装 |
| 本地工程 / 解包工作区 | 游戏资源、骨架转换证据、MC1 SDK、原始导出、图像和构建结果 |

查看器沿用角色现有 Animator、controller、相机和 Feature 链，不维护第二套材质。
运行时 UI 的功能开关用于对照，不把曝光或材质写回用作掩饰渲染差异的校正。
兼容相机与控制脚本保留原 MonoScript GUID 和 namespace，以维持场景序列化引用。

## 工程与操作入口

唯一原工程为 `D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`，
正式场景为 `Assets/EndfieldPreview/EndministratorPreview.unity`。
使用 Unity `6000.3.15f1` 和工程保存的 D3D11，进入 Play 使用查看器。
常用输入见 [README](../README.md#操作)，CLI 与验证约定见 [Validation](Validation.md#复现-cli)。

工程必须位于两个 UPM 根之外：嵌套在自身本地依赖的 viewer 包内会导致 Unity
虚拟包路径遮蔽工程实体资源。包内 `Tests~/Editor`、`Tests~/Runtime` 只放可复用测试源码。
不要恢复旧包内工程、另建副本或把研究脚本搬入可分发 Runtime。
Unity / GPU 验证串行进行，采用 CLI/API，不接管桌面或操作游戏。

## 角色和动作数据

| 类型 | 合同 |
| --- | --- |
| `EndfieldCharacterDefinition` | 角色身份、证据、身高和已验证动作元数据 |
| `EndfieldMotionEntry` | 稳定 ID、显示名、分类、原始来源、绑定状态、clip 和 loop |
| `EndfieldViewerCharacter` | 将定义绑定到场景 actor、Animator 与相机适配器 |
| `EndfieldViewerController` | 统一播放与查看器输入，只播放允许的动作 |
| `EndfieldEffectTimeline` | 可选的独立特效 cue；须有组件、材质、挂接与时间映射证据，拒绝未审核输入 |
| `EndfieldMotionImporter` | Editor 本地导入、转换、验证与发布包装，不包含 VFS 解码器 |

定义资产提供元数据，场景 actor 提供实际绑定，两者不能相互代替。
动作必须具有以 `verified` 开头的绑定状态，并且对应 Animator state 存在，才允许播放。
分类只是导航元数据，不能当作原游戏 Animator / Timeline 状态图。
additive layer 在完整分层状态图实现前，不作为独立姿态加入动作列表。

当前唯一场景含女管理员 `chr_0003_endminf`、赛希 `chr_0011_seraph`、莱万汀
`chr_0016_laevat` 与伊冯 `chr_0017_yvonne`。女管理员和赛希各有 24 个已发布动作，
莱万汀有 23 个，伊冯有 19 个；四者都有自己的 Animator / controller、独立相机和
实际材质预览渲染证明。只有赛希当前登记了完整的捕获 Feature 合同，莱万汀和伊冯
明确保持 `materialPreviewOnly`，不把未验证的原生 Feature 输入写入角色定义。
角色下拉框切换时保留各自的动作、归一化时间、速率、暂停和循环状态；
相机与功能对照保留在各自实例上。重新运行基础 Setup 时保留已注册的其他角色和选择，
不把场景还原成单角色。

赛希身体动作来自 build `20261016_66da2b09` 的原始 VFS；
25 个身体候选中发布 24 个，`A_actor_seraph_ui_relax_react` 的抽象 root-motion
与 Transform 运动策略仍未闭合，暂不进入列表。武器几何、原 IK / LookAt、
表情和 MC1 不随这些身体动作自动恢复。女管理员仍沿用已验证的历史 FBX 派生动作；
不能把赛希原生动作通过推广到女管理员的原生动作支持。

赛希使用本人的捕获机位、17 个 CP、7 个灯光记录、10 个 AO capsule、DoF 及角色阴影输入。
局部灯采用明确的静态捕获顺序适配；不继承女管理员的参数，不宣称已恢复原灯光 follower、
任意机位的 cluster 选择或原生状态机。Capture2 的 1.6 比例用于比较，交互投影跟随实际 viewport。
`Camera.aspect` 不序列化，启动时由保存的 `SourceOverview` 初始化，不能据重开后未初始化的 getter
宣称保存失败或强行锁定用户的 GameView 比例。

伊冯 `chr_0017_yvonne` 已完成当前解包构建的离线 staging 与 Viewer 数据层导入：模型、40 张
导出贴图、首批动作、挂件合同和 326 / 5 个动作审计记录位于唯一工程的
`Assets/EndfieldLocal/Yvonne`，定义与 controller 由 `EndfieldYvonneDefinitionImporter` 生成。
她已作为 `materialPreviewOnly` actor 注册到正式场景，并通过独立相机的 3 动作实际渲染检查；
模型与贴图已由用户确认正确；当前待查的是动作和脚步表现。完整 HGRP 材质 parity、挂件、
MC1、IK / LookAt、Timeline 和特效时序仍是接口；逐轮本地报告已于 2026-11-19 清理。

莱万汀 `chr_0016_laevat` 同时保留两条来源边界：`P_widget_laevat_01` 是 27 个 stage 文件、
23 个动作、三张 widget 贴图的历史 widget 合同；当前正式源集是 build `20261016_66da2b09`
中精确的 `chr_0016_laevat_uimodel`，包含 15 个材质记录、46 张导出贴图和审计通过的模型闭包。
`Stage-CharacterWorkspace.ps1` 将它分发到唯一测试工程，`EndfieldLaevatainFormalImport` 只消费该
合同并映射到唯一的 `ZMD_URP` Character shader，生成本地 prefab、Generic Avatar、controller 和
`Laevatain.asset`；`EndfieldLaevatainSceneSetup` 再把角色以 `materialPreviewOnly` 方式加入同一
正式场景，使用独立相机与真实动作。莱万汀尚未取得自身捕获灯光 / 相机合同，因此 AO、DoF、
Overlay、receiver、role/floor shadow、发影时序、MC1、IK/LookAt、Timeline、后期和整帧 parity
仍保持未验证，不能按赛希的完整 native feature 角色处理。莱万汀模型与贴图已由用户确认正确；
动作朝向和动作中的变形仍待视觉验收。逐轮本地导入与渲染报告已于 2026-11-19 清理，
当前边界以[莱万汀合同](LaevatainAssetContract.md)为准。

展示特效的原状态触发、PPtr、曲线与迁移流程见 [AnimationWorkflow](AnimationWorkflow.md#展示特效序列与原生粒子)。
女管理员的正式场景目前只启用 `A_actor_endminf_ui_overview_start` 下的两个已审核变体：
`P_fxui_endminm003_overview_03` 与 `P_fxui_endminm003_overview_04`。它们共享显式的
actor-local effect container，进入动作时由 `EndfieldEffectTimeline` 选择一个 cue；UI
切换变体失败会恢复上一有效选择，切换角色会清理全部 cue root。overview 之外的
relax、weapon 和 overview_01 状态仍保留为接口，不能按名字自动挂接。
四件 overview 特效是 start 状态的短时对象，不是 loop 永久附件。
四个 overview 根已接入正式 Viewer 的 A_actor_seraph_ui_overview_start，由本地显式 cue 适配器驱动。身体动作长约 6.6 秒、原 FX 曲线长约 4.6667 秒、特效寿命 6 秒，三者分别处理，不拉伸时钟。原始 spawn-frame 挂接、Shader 时钟相位和自定义后处理仍有边界，不能把正常播放通过称为原游戏完整序列等价。派生 prefab、游戏载荷和图像证据均保留本地忽略目录。

## 接入新角色

1. 固定原游戏 build、角色 ID、模型 / 层级闭包、资源来源与允许的使用范围。
2. 独立审核材质、贴图槽与通道、骨架、附件分类和 camera / Feature 输入。
3. 为实际 actor 准备 Animator、controller state 和相机适配器，再注册对应 definition。
4. 建立源 / 目标 rest 证据和角色专用转换；通过绑定、蒙皮和采样画面检查后发布动作。
5. 验证部件开关与 Overlay helper 联动、功能对照、viewport、场景保存重开和 Player。

仅注册名字、复制女管理员的捕获常量或沿用其骨骼别名，不构成新角色支持。
原 IK、LookAt、表情、挂点特效和 Timeline 调度未由动作目录自动恢复。
逐项接入门槛见 Shader 包[扩充清单](../../ZMD_URP/Documentation~/TechnicalAudit/06-ExpansionChecklist.md)；
动画细节见 [AnimationWorkflow](AnimationWorkflow.md)。

## 来源与许可

本节是资源归属入口，不扩张[包许可证](../LICENSE.md)授予的权利。
移动、unpack、改名或转换格式都不改变原游戏、社区或第三方资源的归属。
本地资源与历史来源记录需要保留；是否进入正式场景闭包须单独检查。

### 当前舞台与原资源闭包

正式舞台使用原 CharInfo floor / wall 网格、材质与纹理，以及原 draw102 的 GridFar 资源。
GridFar 缺 COLOR 的部分以白色明确适配；原资源路径和技术边界见
[几何与舞台档案](../../ZMD_URP/Documentation~/TechnicalAudit/04-StageGeometryAndMotion.md)。

旧 Goo 导出 `EndfieldUIStage.fbx` 的 prefab 继承已完全 unpack；
正式场景保存重开后的依赖闭包不再包含旧 `MenuStage` 目录。
原 floor / wall / GridFar 资源继续保留，材质及既有基准动作没有因查看器配置而重写。

另有两处指向旧 `StudioReflection.cubemap` 的绑定已替换为原 CharInfo cubemap：
RenderSettings 和 `Character reflection[0]` 的 ReflectionProbe。
替换前、替换后和保存重开后的固定相机 / pose RGBAFloat 比较均为零差异。
这证明此次绑定清理保持该固定状态输出，不证明原游戏整帧或任意相机等价。

旧社区源文件、用户 Blender 工程和历史研究证据仍保留在本地忽略目录。
清除正式依赖不能被表述为抹去初期 Goo Blender 研究来源或全部历史文件。
正式场景层级见[场景层级说明](SceneHierarchy.md)；来源边界见[历史来源审计](Archive/2026-11/ProvenanceAndStageAudit.md)。

### 游戏资源与 MC1

角色模型、骨架、动画、贴图、原始 Shader 和原舞台资源仍属于各自权利人。
游戏导出和派生动作不随查看器 UPM 发布；源码许可不授予这些资源的再分发权利。

Magica Cloth 1 是本地安装的付费 SDK，不包含在包内，也不由本包授予许可。
MC1 作为独立次级物理层使用；五组初始化通过不等于所有动作的连续物理保真。
相关资源和 SDK 保持在本地忽略目录，不通过样例或测试源码夹带分发。

### Warfarin Studio 参考

用户提供的 Warfarin Studio 角色页仅作为交互概念和行为参考；
查看器的 C#、UI Toolkit 结构与样式独立实现。
截至 **2026-11-16**，尚未确认其查看器本体的公开源码仓库和许可证。
站点第三方依赖的 MIT / ISC 声明不能推定为整个查看器的许可。

不复制其自编 bundle、Shader、图标、字体或游戏资源。历史只读 HTTP 调查记录、
部署模块身份和搜索范围保存在[来源审计](Archive/2026-11/ProvenanceAndStageAudit.md#warfarin-studio-今日交互调查)；
该记录是固定日期快照，不代表后续站点状态。

## 维护约定

长期文档只保留当前合同、可复现流程、最新有效证据与明确边界。
失败轮次、完整 hash 表、库存统计和调查过程进入日期归档，不覆盖原报告。
新增角色优先扩充已有定义、贴图注册表和技术分类，避免再生平行清单或第二套渲染链。
