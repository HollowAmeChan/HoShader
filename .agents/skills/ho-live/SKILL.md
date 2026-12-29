---
name: ho-live
description: 在 HoShader 的 HoLive 包内编排或排查 Unity 演出，处理设备清单、JSON 帧表、灯格与挂点、逐灯光学、应援区运动历史和节目回授。适用于接入场馆、批量导入可编辑舞台、校光、同机位跨版本回归、修改库存器材或验证演出脚本。
---

# HoLive 演出与设备

[演出手册](../../../HoLive/Documentation~/index.md) 与 [包清单](../../../HoLive/package.json) 是用户侧入口。以下路径相对 HoShader 仓库。区分“为一个场馆生成演出”和“修改所有用户共享的器材库”。既有舞台的灯光、节目画面和摄像机分别有写入方。

## 按任务读取

- **角色动作与视频动捕。** 使用同一发布包内的 [HoLive 动作处理](../ho-live-motion/SKILL.md)。从视频取动作走 FlowHMR。重模型先核对可用设备，确认本机或云端算力、费用和可上传素材。补关键姿势走 Ajian，摆幅与打点走 HoDynamics。改动某次出场或换人换装后，按该技能复核实际角色与邻人。场地、镜头与演出时钟仍由宿主管理。

- **多场导入、同镜校光与复验。** 先看[批量舞台第二轮](references/stage-batch.md)，用[场次预检](scripts/scan_stage_inputs.py)查空混合段、同名挂点、粒子网格和独立导演。用[采样核对脚本](scripts/check_stage_pairs.py)分开统计机位已对齐、被覆盖和证据不完整的样本。
- **编排、追逐、跳帧。** 对照 [协议与字段](../../../HoLive/Documentation~/Cues.md)、[Schema](../../../HoLive/Documentation~/HoLiveCue.schema.json) 与 `HoLive/Runtime/Control`。`HoLiveInventory.Capture` 生成清单，`HoCueSheet.Parse/Validate` 解析键值，`HoLiveRig.BindTo` 提交绑定，`Sample` 求绝对时间。扫光方向查 `Runtime/Fixtures/HoSweep.cs`，节拍查 `Runtime/HoLiveTime.cs`。
- **灯型、安装、组合。** 按 [灯具规格](../../../HoLive/Documentation~/Fixtures.md) 和 [设备原点](../../../HoLive/Documentation~/Equipment.md) 定位 `HoLive/Runtime/Fixtures/Geometry`、`Structures` 和 `HoLive/Editor` 的构建器。灯面显示查 `HoFixture.PaintLens` 和 Effect URP 的 Stage Marquee，现场亮度查 `HoFixture.Apply`。
- **灯面亮但光束不投影。** 查[单灯输出](../../../HoLive/Documentation~/Rendering.md#单灯输出)和 [HoFixtureLibrary](../../../HoLive/Runtime/Fixtures/HoFixtureLibrary.cs)。`Volume` 灯创建时是 SD、48 步，Light 阴影关闭。动态遮挡改 HD 与实时，启用 Light 阴影并核对双方阴影强度。所有加载场景只允许一个有效大气区域。固定布景烘焙会[排除自身或父级带 HoLive 脚本的灯与网格](../../../HoUrpExtension/Editor/World/Spatial/HoVisibilityPlan.cs)，固定的背景灯应放在独立层级。
- **观众、节目屏、离线出图。** 对照 [机位与运动历史](../../../HoLive/Documentation~/Rendering.md)。观众采样在 `HoAudienceSection.Apply` 和 `BeforeRendering`。`HoLiveProgramFeed.Install` 只为 `HoStageScreen.ProgramFeedFactory` 补缺省值。场景级空气遮挡、相机输出或渲染历史问题转到 [HoUrpExtension](../../../HoUrpExtension/Documentation~/index.md)。

## 交付编排

优先用用户场馆的清单匹配地址、输出档位、灯珠数和观众区。没有清单时可交付带前提的样例或沿用已有手动组，明确采用的地址、目标、帧率和时钟。`ByAddress.json` 的 `front-01` 等属于 `HoLiveExample`，不能直接用于 `Equipment Stage`。

- 手动组用 `Load`。按地址时每个通道都给有序地址，用 `LoadByAddress` 并保持 `cues` 为空。名称与大小写必须对应。`Controls` 对停用设备也生效。热换表先构造新对象，避免直接改现用 `Sheet` 而失去失败回滚能力。
- 按 JSON Schema 2020-12 验证，另查首帧 0、递增且不重叠的 `fade`、跨通道重复设备、实际 Gobo 库和跟随目标。每键独立取默认值。单灯按主副色中点取色。位图使用十进制，25 号灯格取第 24 位。
- 保留一个主时钟。异帧率取 `Sample(seconds)`，同帧率可用 `SetFrame`。验收比较首帧、换键、过渡结束和倒序重取。需要复现时说明场馆跟随目标也必须定位到同一时刻。

## 接入或批量重建舞台

1. 分开存放可共享的网格贴图、场地实例和每场演出的时间线。用来源 ID、节点实例、Renderer 和材质槽建立稳定对应关系，保留层级、LOD、停用状态和原字段。单独记录缺失、显式零、静态值与时间线覆盖。场地清单和演出实际接收清单分开验收。
2. 说明哪些资产由生成器写入。检查是否替换共享材质、Renderer Data、Volume 或节目相机输出。按图层 ID 或唯一 `bindingKey` 绑定，重复或缺失先诊断。用运行时实例取样，退出还原原有引用。加一层同类效果后再重导，核对 GUID、手调和用户层。
3. 对照[第一轮校光](../../../HoLive/Documentation~/Rendering.md#新舞台的第一轮校光)与[灯面星芒](../../../HoLive/Documentation~/CameraGlare.md)。逐项检查镜片、落地光、空气束、逐灯光斑、镜头轨与全屏发光。保留单灯例外，先用组和机位控制。核对 `Create`、`CreateLegacy` 与编排默认值。
4. 用实际可选择、可换材质的场景进行重开、播放、切镜和回跳验证。确认手动控灯时节目相机仍能出图。图像差异先定位到相同输入、时刻和历史条件下的最早阶段。涉及共享管线时转到[兼容性评审](../../../docs/HoUrpExtension/README.md#舞台能力的兼容性评审)。
5. 采用[节目画幅和临时参数](../../../HoLive/Documentation~/Rendering.md#节目画幅和临时参数)时，固定节目源后分别关场景适配器、体积光和后处理，检查显示机的实际输出。给节目机预设外部纹理、为 Volume 预装实例，验证驱动退出后仍归原持有者。测试用户新增图层、重名备注和手动轨，不能只验证初次导入。
6. 重拍同一镜头时核对源机位、节目时间、屏幕帧、角色可见性、实际绘制次数和 TAA 状态。改前与当前用同一采样脚本，连续采样保持探针。另做探针重建实验，在同镜短间隔、硬切和回跳时检查历史失效。参考回放的来源和分辨率随对比页交付。

## 演出回归怎么选样

- **先固定节目源**　记录实际命中的机位与切镜号、主时钟秒数、屏幕媒体帧或时间戳、跟随目标和运行时覆盖。核对节目纹理和最终屏幕的画幅、裁切与输出目标，分开读回。只隐藏角色绘制时保留时间线和跟随变换。隐藏配件、停用光效等定位用的镜头单列。
- **先测重启，再比版本**　同版两次独立进入播放，选开场、强逆光、切镜前后与回跳。核对视图、非抖动投影、TAA 采样相位和节目机实际完成的绘制次数。稳定后再同脚本比较新旧版。冷启动独有的反射机位异常，记录首次回调前后的 Renderer 实例及两台相机各自输出。
- **旧舞台交叉验证**　覆盖默认继承和显式覆盖，保留一组没有新编排的旧场。每场记录启用的器材数、实际光源、镜头读回、单灯接管和恢复、日志与进程退出。跨机位怀疑间接光时按[RTGI 取证步骤](../ho-urp-extension/references/rtgi-regression.md)比对有效命中。场内时间表、逐灯特例和角色排除规则留在演出资产里。

## 修改库存与验证

`HoFixtureLibrary.Index` 前 16 个槽有稳定序列化顺序，新增灯型向末尾追加。检查 `CellCount`、网格灯格索引、发光材质的 `_CellMapHigh`、落地与吊装、完整与紧凑模型。单场演出仅需调整实例和编排。`HoStockBuilder.Bake` 与测试参数 `-bakeStock` 会写入共享库存，修改器材源数据时按[重建范围](../../../HoLive/Documentation~/Fixtures.md#库存重建)选择入口。

运行条件允许时按 [Unity 验证说明](../../../HoLive/Tests~/README.md) 在独立 GPU 工程选择相应检查。灯面与单灯用 `HoFixtureChecks`，桁架与挂点用 `HoStructureChecks`，嵌套预制件及 14 地址联动用 `HoPropChecks`，编排回滚、目标销毁和切镜用 `HoLiveControlChecks`。暂停与多机位走 `RunHold`，由测试退出，勿加 `-quit`。缺少宿主时可核对 JSON、库存资产及调用关系，明确未验证的 GPU 输出。

## 验收后清理

- 需要临时产物时，新建本任务独占的目录，登记路径和借用方，交付另存。只读排查不删文件。
- 有校对页或成片时从交付位置复开或解码。保留节目源、首录和补拍母带、时钟记录、最终同镜样本与回退版。仍被场次借用的舞台或媒体都算在用。
- 只按登记清单逐项核对真实绝对路径、目录内容、跨对话交接、任务队列、进程和锁。路径越界、涉及符号链接或目录联接、混有外来文件或未交付改动、仍在用或归属不清时跳过。进程退出不代表借用结束。不要停其他任务或清扫共享目录。
- 验收通过、确认交付不依赖临时目录且所有借用方已释放后，直接删除本轮独占且不再需要的临时工程及缓存、逐帧图和验证视频。保留正式工程、源文件、恢复备份和用户指定内容。待复核或验收未过时保留现场。清后复查交付引用，简述结果及跳过原因。
