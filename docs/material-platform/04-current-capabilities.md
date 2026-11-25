# 当前能力与包级复核

日期：2026-11-26。阶段一盘点经阶段二／三实现更新；不以历史测试替代本轮变更验收。

| 包 | 当前表面模式 | 可见倒壳 | Tension | 特别边界 |
| --- | --- | --- | --- | --- |
| Hair_URP | Opaque / Cutout / Transparent，HoOIT | 有，像素宽度；透明模式关闭倒壳；另有发片内线 | 尚未接入 | Hair 打包 RG 方向／B 偏移／A 次瓣遮罩，不能当通用 PBR 图 |
| Skin_URP | Skin 为 Opaque；同包 Eye 为 Opaque / Cutout / Transparent | Skin 有 px／m 倒壳与 Outline AOV，默认关闭 | Skin 有 | Face SDF、底图 A 可作 AO；Eye 独立覆盖 R，支持 Eye／Face 捕获 |
| Environment_URP | Opaque / Cutout / Transparent；四种天空 | 有，独立 Outline AOV | 尚未声明为其能力 | Surface 七目标；透明几何覆盖按需写；Forward 消费 PLR 一次 |
| Effect_URP | 既有特效模式 | 既有特效描边 | 按实际现有消费者审计 | 图层与投射是其专职能力，不能为了 UI 整齐塞进通用 PBR 模型 |
| Fur_URP | 既有短绒毛原型 | 按既有几何／Bounds 合同 | 按实际现有消费者审计 | 几何与专职参数继续包内维护，不把 Cloth 丝光当成 Fur 模型 |
| Cloth_URP | Opaque / Cutout / Transparent，HoOIT | 有，px 宽度及 Outline AOV | 有 | 布料、丝绸与服装配件；独立实现，隔离编译与代表读回通过 |

## 已确认的差异与阻断项

1. **Skin 的 ShadowCast 漂移已修复。** 先判断局部 `[0,1]`，再换算图集 UV，非零图集偏移夹具通过；没有抽取跨包公共函数。
2. **眼部与 Skin 描边入口已补齐。** Eye 位于同一 UPM 的独立 Shader。身体裁切等资产特定差异仍需迁移时逐项处理。
3. **发片与透明壳覆盖不同。** Hair 的透明 Geometry／Object 前层覆盖是显式选择；Surface／Semantic 仍按现有不透明／裁切规则。不能把这些规则通过同一个“透明开关”覆写成 Cloth 规则。
4. **描边单位不同。** Hair 是 px，Effect 的同名宽度以米计，旧 GeometryData 还有单独顶点输入。契约要求标单位和转换依据，不强行把原数值复制过去。
5. **包识别不能只看显示名。** Commercial ID 为 `com.hoshader.skin-urp`，Shader 为 `HoShader/Skin/URP/Skin`；新包 ID 为 `com.hoshader.skin-urp-stylized`，Shader 为 `HoShader/Skin URP`。显示名已区分，ID／GUID 保留。
6. **公开同步入口需要保留。** PMX 与舞台工具通过反射调用 `EnvironmentShaderGUI.SyncMaterial(Material)`。契约对齐不改变此入口，也不顺手更名 Shader、枚举值、属性和 GUID。
7. **发布清单已补齐。** Hair、新 Skin 和 Cloth 已纳入，版本资产 GUID 齐备；契约检查已接入发布 CI。尚未推送发布或升级生产锁定的 Environment tgz。
8. **RT/RTGI 硬依赖是最终卸载阻断。** 只迁 Raster Pass 不足以退役 lilToon；数据适配、裁切域、次级表面及原有验证夹具需要明确替代。

## 协商记录

用户明确授权与现有包对话协商；阶段一为只读复核，阶段三分别授权各包原对话在自己的目录落实契约与必要补齐，不驱动生产 Editor。

- Hair：`01a21256-620e-7c52-8707-a13c135d9a9e`，确认图通道、透明覆盖、像素描边、当前无 Tension 和迁移样本边界。
- Skin：`01a21264-5e15-7851-88cf-ad759ea6314c`，确认 opaque 限制、Tension、Face Capture、两种 Skin 包共存和字段语义。
- Environment：`01a212b1-0e8f-72e0-a1e0-8d6ae8528281`，确认公共外观已对齐、ShadowCast 副本差异、同步入口、锁定发布包与发布清单缺口。

随后用户决定 UI 仅做契约级共享，本计划已删除新增 Common_URP／公共 GUI 程序集的提议。各包独立实现是最终边界。
