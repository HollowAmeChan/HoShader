# 本轮实施记录：独立查看器与长期材质资产体系

更新于2026-11-16。**本轮viewer、固定槽与长期档案整合已完成约定验收**；
完成范围及未包含的保真边界分别列于下文，外部任务状态由执行器维护。唯一Unity工程：
`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。
它是原工程的移动，非副本。Unity6000.3.15f1，API/CLI操作，根代理独占Unity/GPU。
本轮工作分支为 HoShader 仓库的 `main`。

## 本轮范围

1. `ZMD_viewer` 独立UPM：动作分类/搜索、时间轴、速率、循环、逐帧，相机/部件/功能对照；角色/动作定义可维护，独立依赖唯一的 `ZMD_URP`。
2. 复用旧unpack正式工具真实提取原动作；源动作与通过当前骨架/精度/蒙皮验证的可播放动作分别登记。禁止凭文件数声称可播。
3. 整理Shader Inspector与固定slot贴图中控；22个表面固定槽、15个runtime输入与39张原资源元数据已有统一注册表。
4. 维护贴图表、压缩/解压/导入/使用流程和按技术归类的审核总档案。
5. 审核旧Goo来源实现与舞台依赖，替换实际依赖、保留来源/许可，不通过换名伪装原生资源。
6. 迁移后重新验证保存重开、普通启动、目录24动作的约定采样与核心交互、Windows Player；保护既有AO/DoF/Overlay/角色阴影/Rim与MC1。

## 当前事实

- 首次查看器迁移的127个场景/材质/controller/meta文件hash全一致；随后将同一工程移出自引用UPM包根时，另核对170文件hash全部一致。
- 两个旧scene adapter带原MonoScript GUID移入viewer Runtime；没有复制材质实现。
- 贴图注册表静态覆盖校验0错误；技术档案有36个稳定技术ID。
- 24条用户FBX派生真实动作已通过Editor重定向/绑定/蒙皮检查，21条新增；原三条与主体材质不变。原生解包的28条与中断批次562条仍未通过当前Unity骨架绑定，原生导出可播数为0，不并入24条。
- 动作Importer新增整批验证后才写clip/profile/controller的拒绝门禁，失败尝试另存`Rejected`且保留成功catalog；当前只完成静态检查，尚未故障注入实跑，本轮未重烘。详见[动画流程](../../../../ZMD_viewer/Documentation~/Archive/2026-11/AnimationWorkflow.md)。
- Stage已原地去除1个旧二次prefab继承，保存重开依赖中无MenuStage；原网格/材质/场景绑定保持，来源声明保留。
- 自引用UPM内部工程会使官方脚本物理路径被误解析。已整体移动同一原工程到外层Tests~，无副本；移动后探针6/6脚本class非空。旧坏导入产物经显式重导确认：42个官方SubGraph与33个Graph全部通过，0失败/0错误日志，历史失败证据保留。
- v5/v6构建另暴露官方SMAA旧variant缓存；前次仅源重导初检不足。强化后3 preset×3 pass实际同步编译通过，官方源hash保持；v7同进程BuildPlayer在StripPasses原生崩溃，证据保留，不认定单独由ClearCachedData导致。v8新进程VerifyCompleted结合CleanBuildCache成功构建，SMAA实际18 program序列化通过。详见[路径迁移修复记录](../../../../ZMD_viewer/Documentation~/Archive/2026-11/ProvenanceAndStageAudit.md#官方-smaa-源-shader-旧导入产物的定向修复)。
- 新位置Editor已通过三SceneTemplate、正式场景重开、missing scripts为0、角色render contract与24动作登记、无旧MenuStage依赖。真实Inspector审计14份材质/10份主体材质hash保持，58项header比较零mismatch，混合Shader固定槽Apply/Undo通过；见[实际审计](../../../../ZMD_viewer/Documentation~/Archive/2026-11/InspectorValidation.md)。
- v8 Editor Delivery真实通过；v10 Windows Player构建Succeeded、0错误/5 warning，628,526,391 bytes。v10 Viewer控制及既有渲染/MC1回归实际passed，8个真实按钮proof含camera-reset均单次回调，24动作数值/finite/state检查通过；不据此宣称动作视觉通过。
- v11构建与Viewer控制passed，9个真实按钮proof含resize后reset均单次回调，`cameraAspectFollowsViewport=true`。历史`overview_to_weapon`离体前臂图已由同frame460、同normalizedTime、430条CPU骨完全相同的旧target/fresh render对照定位为测试采样时序问题；稳定暂停2帧后fresh图正常，不是重烘或物理修复。v8/v10异常证据保留，详见[交付验收入口](../../../../ZMD_viewer/Documentation~/Archive/2026-11/DeliveryValidation.md#动作视觉阻塞项)。
- 最终v13 Build/Viewer/既有回归及实际UI图像通过：Build为Succeeded、0错误/5 warning、628,534,995 bytes；D3D11无API override，9按钮各单次回调、24动作数值/finite/state与viewport比例、当前native能力、5组MC1通过，runtimeErrors为空。搜索白块定位为验证UI target缺stencil，实际D32_SFloat_S8_UInt下消失，`uiteam`可读且4条结果；v12故障图保留，未把生产输入功能误判成坏掉。
- `StudioReflection`旧环境绑定已在唯一工程的D3D11实际清理：精确替换1个RenderSettings与1个ReflectionProbe绑定为原CharInfo cubemap，保存重开后不再依赖旧cubemap；同pose/默认相机1280×720 RGBAFloat替换前后与保存重开后两次比较均零差异。20项受保护文件hash保持，`runtimeErrors=[]`；首次同步Editor捕获记录2次temporary RT warning。v8复核alreadyClean仍零差异，不冒记为再次替换。详见[独立环境清理报告与边界](../../../../ZMD_viewer/Documentation~/Archive/2026-11/ProvenanceAndStageAudit.md#旧-studioreflection-环境绑定清理与同相机-ab)。此结果不等于原游戏像素对齐。

## 文档入口

- [Viewer](../../../../ZMD_viewer/Documentation~/Archive/2026-11/PackageREADME.md)
- [固定槽/原纹理注册表](../../TextureRegistry.md)
- [贴图流程](../../TextureWorkflow.md)
- [材质技术总档案](../../MaterialTechnicalArchive.md)
- [来源与舞台审计](../../../../ZMD_viewer/Documentation~/Archive/2026-11/ProvenanceAndStageAudit.md)
- [本轮交付验收入口](../../../../ZMD_viewer/Documentation~/Archive/2026-11/DeliveryValidation.md)
- [此前能力集成目标与基线](Capabilities-20261116.md)

本轮完成声明不包含“所有角色已经还原”、原生VFS动作可播、原游戏整帧像素等价或全时物理一致；
完整Bloom/352、动态表情及原状态机/VFX等边界继续保留在各技术条目中。Inspector OnGUI
与Importer故障注入未执行，未因整合完成而改记通过。主要源码快照为`0844fd8`、`beab12b`。
