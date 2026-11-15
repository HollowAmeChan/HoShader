# 当前实施目标：独立查看器与长期材质资产体系

更新于2026-11-16。外部目标模式已开启。唯一Unity工程：
`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。
它是原工程的移动，非副本。Unity6000.3.15f1，API/CLI操作，根代理独占Unity/GPU。

## 本轮范围

1. `ZMD_viewer` 独立UPM：动作分类/搜索、时间轴、速率、循环、逐帧，相机/部件/功能对照；角色/动作定义可维护，独立依赖唯一的 `ZMD_URP`。
2. 复用旧unpack正式工具真实提取原动作；源动作与通过当前骨架/精度/蒙皮验证的可播放动作分别登记。禁止凭文件数声称可播。
3. 整理Shader Inspector与固定slot贴图中控；22个表面固定槽、15个runtime输入与39张原资源元数据已有统一注册表。
4. 维护贴图表、压缩/解压/导入/使用流程和按技术归类的审核总档案。
5. 审核旧Goo来源实现与舞台依赖，替换实际依赖、保留来源/许可，不通过换名伪装原生资源。
6. 迁移后重新验证保存重开、普通启动、所有可播动作与交互、Windows Player；保护既有AO/DoF/Overlay/角色阴影/Rim与MC1。

## 当前事实

- 原工程已移至上述位置；127个场景/材质/controller/meta文件迁移前后hash全一致。
- 两个旧scene adapter带原MonoScript GUID移入viewer Runtime；没有复制材质实现。
- 贴图注册表静态覆盖校验0错误；技术档案有36个稳定技术ID。
- 24条真实动作已通过Editor重定向/蒙皮检查，21条新增；原三条与主体材质不变。原生解包的28条与中断批次562条仍未通过Unity绑定，不计入可播数。
- Stage已原地去除1个旧二次prefab继承，保存重开依赖中无MenuStage；原网格/材质/场景绑定保持，来源声明保留。
- 自引用UPM内部工程会使官方脚本物理路径被误解析。只读探针已确认；同一个原工程已整体移动到外层Tests~，170文件hash全一致，未创建副本。移动后的类型与构建修复尚待运行验证。
- 当前查看器新交互、普通Player与完整新动作尚待本轮运行验收，不能使用历史报告替代。

## 文档入口

- [Viewer](../../ZMD_viewer/README.md)
- [固定槽/原纹理注册表](TextureRegistry.md)
- [贴图流程](TextureWorkflow.md)
- [材质技术总档案](MaterialTechnicalArchive.md)
- [来源与舞台审计](../../ZMD_viewer/Documentation~/ProvenanceAndStageAudit.md)
- [此前能力集成目标与基线](Goals/Capabilities-20261116.md)

当前不是“所有角色已经还原”的完成声明；原游戏整帧像素等价、完整Bloom/352、动态表情及原状态机/VFX等边界继续保留在各技术条目中。
