# 阶段三：契约对齐结果

2026-11-26。共享的是版本化契约，七个材质包分别拥有自己的 UI 和程序集。没有新增 Common UPM，也没有跨材质族 UI 引用。

## 已落实

- Cloth、Hair、Skin、Environment、Effect、Fur、Commercial Skin 均登记包内 `Documentation~/MaterialContract.json`。支持的组按共同相对顺序排列，环境照明紧跟照明设置；不支持的能力省略。天空、分层 Effect、Fur 形态和脸部 SDF 保留各自结构。
- 各包共用语言偏好键、简中默认与 32／28 px 标题规格；紧凑贴图行，ST 按需展开。分组与语言只写编辑器状态，关闭组件的参数可见只读，多选保留 mixed。
- Effect、Fur、Commercial Skin 移除每次绘制的材质同步；Commercial 的曲线 UI 只读取已有子资产，不在绘制时创建／修复曲线。显式编辑、Shader 分配和既有导入初始化继续同步。
- 新 Skin UPM 新增 Eye Shader，覆盖／AO 分离并支持三种表面模式；皮肤保持 opaque，增加默认关闭的 px／m 倒壳与 Ho 附件。修复 Skin ShadowCast 局部边界和透明 Eye 的屏幕阴影路径。Tension、SDF 与已有 Ho 捕获保留。
- Hair、新 Skin、Cloth 纳入发布清单；Cloth 和新 Skin 的 dev 版本元数据与稳定 GUID 已补齐。新旧 Skin 的显示名区分，包 ID 和原 Shader GUID 不变。

## 真实语义差异

| 输入 | 合同 |
| --- | --- |
| Cloth 金属度／光滑度 | 无图标量与贴图倍率分开；新材质倍率 1；旧结果在迁移器中显式转换 |
| Environment 旧 PBR | 保持原有标量乘贴图的协议和默认值；UI 提示乘法，元数据声明例外，不静默将旧 0 改为 1 |
| Skin F0 | `_SpecularStrength` 是基准 F0 0.04 的倍率；`_DirectSpecularStrength` 才是直接高光倍率，二者不能按同名字段混迁 |
| Eye F0／覆盖 | F0 固定 0.04，直接高光有独立强度；覆盖为独立贴图 R 乘主色 Alpha，底图 A 可作 AO |
| Hair 打包图 | RG 方向／B 偏移／A 次瓣遮罩；不是 Cloth PBR 的 RGBA |
| Effect／Fur | Effect 阴影 AO、米制描边和 Fur 粗糙度／绒毛形态均保留专用语义，不预铺物理 PBR 控件 |

## 核查与实际回归

`python docs/material-platform/check_material_contracts.py` 检查七包的身份、版本、语言键、共同顺序、字段／Shader／Pass 绑定、单位、发布清单和跨包依赖，并通过固定数组／源码锚点检查顺序漂移。发布 CI 已加入此入口；四个负向边界测试及九个既有发布测试通过。

| 范围 | 本轮通过项 |
| --- | --- |
| Environment | 21 组 Inspector Layout／Repaint；语言／折叠、混选属性编辑、Undo／Redo，保留 SyncMaterial 和天空入口 |
| Hair | 三种模式、中英、混选、语言／折叠点击、Undo／Redo；关闭参数只读；原生下拉菜单点选未在批处理确认 |
| Skin／Eye | D3D11 代表编译、描边／AOV、非零图集偏移的 45 项阴影与 12 项 AO、HoURP Tension／SSS；Eye 覆盖、预乘、深度与 Eye／Face 捕获；透明＋屏幕阴影的 Forward／Capture 组合 |
| 根目录 GUI 夹具 | D3D12 下 Effect／Fur／Commercial Skin，以及新 Skin／Eye 的中英、混选、实际语言点击、被动序列化／dirty 状态和显式修改 Undo |

根目录 GUI 夹具为 `tests/Editor/MaterialInspectorContracts.cs`，在私有工程安装所测包与其依赖后复制到 `Assets/Editor`，分别运行 `MaterialInspectorContracts.Run` 和 `MaterialInspectorContracts.RunSkin`。私有工程为 `D:/Temp/HoMaterialUiContracts-20261126/Project`；最终日志 `inspector-final.log`、`skin-eye-inspector.log`。Skin 渲染日志在 `D:/Temp/HoSkinStage3-20261126/`，透明阴影复测为 `eye-transparent-screen-shadow.log`。

本轮没有改写 BREAK_URP 资产或包锁定，没有完成 RT／RTGI 次级材质适配，也没有卸载 lilToon。下一阶段按引用图分类和备份资产，补实际消费者需要的差异，再进行可回退迁移。Hiro Body 的独立遮罩裁切、旧 TwoPassTransparent、米制描边和旧多段阴影均须在迁移报告中明确处理。
