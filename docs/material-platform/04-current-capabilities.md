# 当前能力与包级复核

日期：2026-11-26。这里只记录现役源码与本轮只读协商结论，不以历史测试替代新实现验收。

| 包 | 当前表面模式 | 可见倒壳 | Tension | 特别边界 |
| --- | --- | --- | --- | --- |
| Hair_URP | Opaque / Cutout / Transparent，HoOIT | 有，像素宽度；透明模式关闭倒壳；另有发片内线 | 尚未接入 | Hair 打包 RG 方向／B 偏移／A 次瓣遮罩，不能当通用 PBR 图 |
| Skin_URP | 当前仅 Opaque | 尚无可见倒壳及 Outline AOV | 有 | Face SDF、底图 A 可作 AO；Correlated V1 仅 D3D11，Capture 仅 Face |
| Environment_URP | Opaque / Cutout / Transparent；四种天空 | 有，独立 Outline AOV | 尚未声明为其能力 | Surface 七目标；透明几何覆盖按需写；Forward 消费 PLR 一次 |
| Effect_URP | 既有特效模式 | 既有特效描边 | 按实际现有消费者审计 | 图层与投射是其专职能力，不能为了 UI 整齐塞进通用 PBR 模型 |
| Fur_URP | 既有短绒毛原型 | 按既有几何／Bounds 合同 | 按实际现有消费者审计 | 几何与专职参数继续包内维护，不把 Cloth 丝光当成 Fur 模型 |
| Cloth_URP | 规划中三个表面模式 | **第一版必须有** | **第一版必须有** | 布料、丝绸与服装配件；独立实现，契约对齐 |

## 已确认的差异与阻断项

1. **Skin 的 ShadowCast 副本存在漂移。** Skin 仍按图集坐标判断切片内 UV，而 Environment／生产者使用切片局部 `[0,1]`。后续单独修正并验证，不把不同坐标语义封进统一函数。
2. **皮肤／眼部归属已确定，但能力尚须补齐。** 新 Skin 需要根据实际资产补裁切／透明眼部覆盖；若迁入的身体材质需要可见描边，也必须先补齐其描边能力。可以在同一 UPM 内分 Shader，避免万能材质分支。
3. **发片与透明壳覆盖不同。** Hair 的透明 Geometry／Object 前层覆盖是显式选择；Surface／Semantic 仍按现有不透明／裁切规则。不能把这些规则通过同一个“透明开关”覆写成 Cloth 规则。
4. **描边单位不同。** Hair 是 px，Effect 的同名宽度以米计，旧 GeometryData 还有单独顶点输入。契约要求标单位和转换依据，不强行把原数值复制过去。
5. **包识别不能只看显示名。** Commercial ID 为 `com.hoshader.skin-urp`，Shader 为 `HoShader/Skin/URP/Skin`；新包 ID 为 `com.hoshader.skin-urp-stylized`，Shader 为 `HoShader/Skin URP`。两包现在显示名相同，后续应区分显示名，保留各自 ID／GUID。
6. **公开同步入口需要保留。** PMX 与舞台工具通过反射调用 `EnvironmentShaderGUI.SyncMaterial(Material)`。契约对齐不改变此入口，也不顺手更名 Shader、枚举值、属性和 GUID。
7. **发布清单未覆盖新包。** `.github/release-config.json` 尚需纳入 Hair、新 Skin 和 Cloth。契约检查可以联动 CI，但发布包彼此不增加 UI 代码依赖。Environment 工程锁定包的升级要单独执行，保留旧 tgz。
8. **RT/RTGI 硬依赖是最终卸载阻断。** 只迁 Raster Pass 不足以退役 lilToon；数据适配、裁切域、次级表面及原有验证夹具需要明确替代。

## 协商记录

用户明确授权与现有包对话协商；本轮请求均为只读复核，不修改其它包、不驱动生产 Editor。

- Hair：`01a21256-620e-7c52-8707-a13c135d9a9e`，确认图通道、透明覆盖、像素描边、当前无 Tension 和迁移样本边界。
- Skin：`01a21264-5e15-7851-88cf-ad759ea6314c`，确认 opaque 限制、Tension、Face Capture、两种 Skin 包共存和字段语义。
- Environment：`01a212b1-0e8f-72e0-a1e0-8d6ae8528281`，确认公共外观已对齐、ShadowCast 副本差异、同步入口、锁定发布包与发布清单缺口。

随后用户决定 UI 仅做契约级共享，本计划已删除新增 Common_URP／公共 GUI 程序集的提议。各包独立实现是最终边界。
