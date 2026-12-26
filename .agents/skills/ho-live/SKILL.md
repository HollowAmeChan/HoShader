---
name: ho-live
description: 在 HoShader 的 HoLive 包内编排或排查 Unity 演出，处理设备清单、JSON 帧表、灯格与挂点、应援区运动历史和节目回授。适用于接入场馆、修改库存器材或验证演出脚本。
---

# HoLive 演出与设备

[演出手册](../../../HoLive/Documentation~/index.md) 与 [包清单](../../../HoLive/package.json) 是用户侧入口。以下路径相对 HoShader 仓库。区分“为一个场馆生成演出”和“修改所有用户共享的器材库”。既有舞台的灯光、节目画面和摄像机分别有写入方。

## 按任务读取

- **编排、追逐、跳帧。** 对照 [协议与字段](../../../HoLive/Documentation~/Cues.md)、[Schema](../../../HoLive/Documentation~/HoLiveCue.schema.json) 与 `HoLive/Runtime/Control`。`HoLiveInventory.Capture` 生成清单，`HoCueSheet.Parse/Validate` 解析键值，`HoLiveRig.BindTo` 提交绑定，`Sample` 求绝对时间。扫光方向查 `Runtime/Fixtures/HoSweep.cs`，节拍查 `Runtime/HoLiveTime.cs`。
- **灯型、安装、组合。** 按 [灯具规格](../../../HoLive/Documentation~/Fixtures.md) 和 [设备原点](../../../HoLive/Documentation~/Equipment.md) 定位 `HoLive/Runtime/Fixtures/Geometry`、`Structures` 和 `HoLive/Editor` 的构建器。灯面显示查 `HoFixture.PaintLens` 和 Effect URP 的 Stage Marquee，现场亮度查 `HoFixture.Apply`。
- **灯面亮但光束不投影。** 查[单灯输出](../../../HoLive/Documentation~/Rendering.md#单灯输出)和 [HoFixtureLibrary](../../../HoLive/Runtime/Fixtures/HoFixtureLibrary.cs)。`Volume` 灯创建时是 SD、48 步，Light 阴影关闭。动态遮挡改 HD 与实时，启用 Light 阴影并核对双方阴影强度。所有加载场景只允许一个有效大气区域。固定布景烘焙会[排除自身或父级带 HoLive 脚本的灯与网格](../../../HoUrpExtension/Editor/World/Spatial/HoVisibilityPlan.cs)，固定的背景灯应放在独立层级。
- **观众、节目屏、离线出图。** 对照 [机位与运动历史](../../../HoLive/Documentation~/Rendering.md)。观众采样在 `HoAudienceSection.Apply` 和 `BeforeRendering`。`HoLiveProgramFeed.Install` 只为 `HoStageScreen.ProgramFeedFactory` 补缺省值。场景级空气遮挡、相机输出或渲染历史问题转到 [HoUrpExtension](../../../HoUrpExtension/Documentation~/index.md)。

## 交付编排

优先用用户场馆的清单匹配地址、输出档位、灯珠数和观众区。没有清单时可交付带前提的样例或沿用已有手动组，明确采用的地址、目标、帧率和时钟。`ByAddress.json` 的 `front-01` 等属于 `HoLiveExample`，不能直接用于 `Equipment Stage`。

- 手动组用 `Load`。按地址时每个通道都给有序地址，用 `LoadByAddress` 并保持 `cues` 为空。名称与大小写必须对应。`Controls` 对停用设备也生效。热换表先构造新对象，避免直接改现用 `Sheet` 而失去失败回滚能力。
- 按 JSON Schema 2020-12 验证，另查首帧 0、递增且不重叠的 `fade`、跨通道重复设备、实际 Gobo 库和跟随目标。每键独立取默认值。单灯按主副色中点取色。位图使用十进制，25 号灯格取第 24 位。
- 保留一个主时钟。异帧率取 `Sample(seconds)`，同帧率可用 `SetFrame`。验收比较首帧、换键、过渡结束和倒序重取。需要复现时说明场馆跟随目标也必须定位到同一时刻。

## 修改库存与验证

`HoFixtureLibrary.Index` 前 16 个槽有稳定序列化顺序，新增灯型向末尾追加。检查 `CellCount`、网格灯格索引、发光材质的 `_CellMapHigh`、落地与吊装、完整与紧凑模型。单场演出仅需调整实例和编排。`HoStockBuilder.Bake` 与测试参数 `-bakeStock` 会写入共享库存，修改器材源数据时按[重建范围](../../../HoLive/Documentation~/Fixtures.md#库存重建)选择入口。

运行条件允许时按 [Unity 验证说明](../../../HoLive/Tests~/README.md) 在独立 GPU 工程选择相应检查。灯面与单灯用 `HoFixtureChecks`，桁架与挂点用 `HoStructureChecks`，嵌套预制件及 14 地址联动用 `HoPropChecks`，编排回滚、目标销毁和切镜用 `HoLiveControlChecks`。暂停与多机位走 `RunHold`，由测试退出，勿加 `-quit`。缺少宿主时可核对 JSON、库存资产及调用关系，明确未验证的 GPU 输出。
