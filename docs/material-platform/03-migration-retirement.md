# BREAK_URP 迁移与 lilToon 退役

本阶段在 Cloth 和现有包契约对齐完成后开展。用户已授权迁移；先做可回退的具体结果，再执行卸载。

## 1. 迁移前恢复点

记录 HoShader、Ho 管线包、HoUnityTools、BREAK_URP 的提交、工作区差异、实际 UPM 解析路径及版本。项目当前存在用户修改和删除的渲染输出，不能用整个工作区回滚来恢复材质。

为将修改的资产逐文件保存原始内容、meta、GUID、子资源与必要导入设置；保存绑定／队列／关键字／ST／颜色空间和场景摄像机参考。迁移备份进入 Git 忽略目录，报告进入版本控制。

## 2. 引用图与分类

以 Renderer／材质槽和 Shader GUID 为依据，覆盖外部 `.mat`、FBX 内嵌材质／重映射、材质继承、Prefab／场景、动画属性、运行时代码、预设、PMX 导入规则、Demo／Editor 测试资产。文件名只能辅助分类，不能作为批量自动迁移依据。

目标按实际能力分为 Cloth、Hair、Skin、Environment、Effect、Fur。商业 Skin 和风格化 Skin 的 ID／Shader 路径必须分清。用户确定头发（包括透明发片）迁入 Hair_URP，皮肤及眼部迁入新 Skin_URP；其余透明衣料／配件迁入 Cloth，环境透明物件迁入 Environment。透明是表面模式，不另建通用透明包。未知或测试资产仍需逐项归属。

清单逐项记录：源 GUID 与 Shader、材质族依据、目标包／Shader、表面模式、属性映射、纹理 ST、Ho 身份、Tension、描边单位、可保留功能、转换近似和阻断原因。

## 3. 实际迁移

- 复用并扩展已验证的 Environment 映射经验，执行入口集中管理，包内保留专用规则。
- 读取原始保存项防止 API 补默认值污染版本判断，同时按现役源 Shader 解析有效功能；不把历史残留开关误判为在用能力。
- 默认原地转换材质，保留 `.mat.meta`、GUID 和外部引用；新增派生 Ramp／必要资源需记录来源、GUID 与回退映射。
- 转换颜色、范围、UV 链、透明、队列与局部关键字，而非只替换 Shader GUID。描边世界单位和 px 必须转换／标注校准依据。
- 先少量代表对象，再按族批量。主色、正常材质边界、SSS／脸部、头发遮眉眼、透明层叠、描边、Tension 与 Ho 数据通道分别对照。
- 原动画／脚本里的 `_Color`、`_MainTex` 等绑定需要显式适配为目标字段；不能为了兼容保留没有实际消费者的死属性。
- PMX、FBX 和材质生成工具的默认 Shader 与分类规则同步升级，重新导入后不得回生 lilToon。
- 生产工程由 Unity API 执行资产与 UPM 变更，保留 Undo／序列化行为。只读 YAML 盘点不能替代 Unity 的最终依赖检查。

## 4. 先解除运行时依赖

原硬依赖是 `HoRTGISecondaryMaterial.hlsl` 对 lilToon 的三处直接 include，及仅识别旧材质的次级表面／裁切假设。阶段四 A 已删除这些 HLSL include，增加 Cloth/Hair/Skin/Eye/Environment 的数值与覆盖适配；旧四种不透明／裁切名称识别仅作为迁移期输入保留，不要求安装旧材质包。

专职材质适配显式处理 alpha／法线／PBR／发光求值和不支持回退，已用无旧包的物理 D3D12 工程验证，详见 Ho 管线 `Documentation~/SpecializedMaterialConsumers.md`。不是让所有新材质落入 unsupported opaque。必要的 Shader.Find、验证夹具与默认生产工具仍须按其实际职责逐项改造，不能把隔离运行成功直接当成生产退役完成。

Ho 管线内部仍叫 `Hidden/lilToon/URP/...` 的 Shader 或命名空间不自动构成材质包依赖；它们由 Ho 管线包自己持有，不在本任务中机械改名。

## 5. 卸载门槛

只有以下全部满足，才从 BREAK_URP 卸载 `jp.lilxyzw.liltoon`：

1. 项目内所有相关材质、嵌入材质、导入重映射和动态创建路径均有明确去向。
2. 代码／Shader／程序集没有指向该包的活动依赖，RT/RTGI 相关消费者已完成适配。
3. 专职包只依赖 URP 和声明的必要能力，不读取原 lilToon 源目录，不增加跨包 UI 依赖。
4. 在没有 lilToon 的隔离物理工程通过编译、关键场景加载和必要通道检查。
5. 生产工程代表场景保存重载／重新导入正确，迁移报告可回退。

通过 Package Manager 卸载并核对实际解析依赖。旧仓库提交与迁移备份保留作参考，不递归删除用户源码目录。最终以新 UPM 包、公共合同和导入默认值作为生产入口。

## Skin 的迁移前补齐项

阶段三已在同一 Skin UPM 内提供 `HoShader/Eye URP`，支持不透明、裁切和预乘透明，覆盖图 R 与底图 A 的 AO 分开。阶段四 A 按 Hiro Body 等实际消费者给皮肤主 Shader 增加独立 R 裁切和光滑度图，给 Skin/Eye 增加最小 RGBA 发光与必要 Stencil。描边已有 px／m 与 Ho 附件。保留相应默认值，不能把原来作为 AO 的底图 A 静默改成可见透明度。原物体空间描边、MSAA alpha-to-coverage、F0 范围及旧光照风格仍需逐项映射／标明差异，不因新增输入就宣称生产材质已经等价转换。
