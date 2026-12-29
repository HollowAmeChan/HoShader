# HoLive 演出与舞台

**[器材与挂点](Equipment.md) · [灯具规格与生成 API](Fixtures.md) · [编排协议](Cues.md) · [照明、观众与节目画面](Rendering.md) · [可运行的样例](../Samples~/Automation/README.md)**

HoLive 将舞台绑定和演出时间分开。设备清单描述现场有哪些灯、哪些应援区和哪些输出可用。编排指定由谁接管这些设备，`HoLiveRig` 用绝对时间求出本次状态。舞台屏幕另外订阅相机画面。场馆、演员动画、音乐时钟和导播切镜由宿主提供。

## 按交付目标查入口

| 目标 | 上游 | 接口和产物 |
| --- | --- | --- |
| 编辑演员手型、补帧和局部动作 | FBX 动画或 AnimationClip，预览角色 | [动作处理](Motion.md) 在副本上编辑，导出新 `.anim`、方案或纯骨架 FBX |
| 让节目相机跟随现场灯组 | 在透视 Base 相机上添加 HoLive → Lens Glare，指定 Rig、组名或单灯 | [相机灯面星芒](CameraGlare.md) 说明自动采样、定向柔光和近景补偿 |
| 给指定灯头添加光刺或柔光 | 灯组采样后的镜片位置、灯面颜色与节目相机 | [灯面取样与镜头光效](Lens.md) 说明 `HoFixtureLens` 和镜片朝向响应 |
| 做固定舞台或可复用灯架 | [基础库存](../Runtime/Stock/Prefabs) 或 [按灯面出光的变体](../Runtime/Stock/Prefabs/Aperture) | 21 款灯具、42 个落地或吊装基础预制件、15 件道具、6 套嵌套组合。另有 42 个单灯和 3 套组合的有限口径变体。[安装点与拼接尺寸](Equipment.md) |
| 按需生成器材 | [Fixtures.asset](../Runtime/Stock/Fixtures.asset) 和父级局部坐标 | `HoFixtureLibrary.Create` 按灯面设置体积光，`CreateLegacy` 保留原版默认值，`HoStructureBuilder.Build` 返回网格与材质槽。[规格、口径和挂点](Fixtures.md) |
| 外部程序或 AI 编排 | `HoLiveInventory.Capture(stageRoot)` 输出的场馆清单 + [JSON Schema](HoLiveCue.schema.json) | `LoadByAddress` 按精确地址绑定局部设备，`Controls` 判断某台设备是否已被接管。[字段、校验与换表](Cues.md) |
| 复用项目内分组 | `HoGroup[]`、跟随目标和 [Performance.json](../Samples~/Automation/Performance.json) | `Load` 按组名绑定。`SetFrame` 按表内帧率定位，`Sample` 接受秒数 |
| 同步观众与灯光 | 一个主时钟、灯具与应援区 | `HoFixture.Apply`、`HoAudienceSection.Apply` 更新灯光、材质参数与观众姿态。[输出条件与历史](Rendering.md) |
| LED 屏幕显示节目机位 | Effect URP 的 `HoStageScreen` 与单视图 Base 相机 | `HoLiveProgramFeed` 接通 HoUrpExtension 共享输出。[节目回授和切镜](Rendering.md#节目回授) |

## 包与渲染环境

[HoLive 清单](../package.json) 使用 `com.hollow.holive`。本地接入从 [HoUrpConfig17.0.3](https://github.com/HollowAmeChan/HoUrpConfig17.0.3) 和 [HoUrp17.3.0](https://github.com/HollowAmeChan/HoUrp17.3.0) 开始。其余包均在 HoShader 仓库内，使用各自的 `package.json` 或[同批安装包](https://github.com/HollowAmeChan/HoShader/releases)。

| 包 ID | 工作范围 |
| --- | --- |
| `com.hoshader.urp-extension` | 体积灯组件、大气介质、相机输出和历史重置。[渲染扩展手册](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/Documentation~/index.md) |
| `com.hoshader.effect-urp` | Stage Marquee 读取灯珠位图，Stage Screen 接收节目画面 |
| `com.hoshader.environment-urp` | 器材外壳的 Lit 材质和编辑器表面预设 |
| `com.hollow.holive` | 设备、编排、应援区与回授适配。编辑器和运行时程序集独立 |

Windows、Unity 6000.3、Direct3D 12、Render Graph、线性颜色空间。场景照明需逐像素附加光，密集灯组优先检查 Forward+ 和光源可见范围。灯面、场景照明、空气光束拥有独立开关，屏幕订阅不会触发相机渲染。即使位置固定，带 HoLive 脚本的灯具也不参与空气遮挡烘焙。[舞台灯与固定背景灯](Rendering.md#单灯输出)分开配置。

## 当前库存与兼容性

- 主线在 PixelTube 之后新增七款灯具，分别为 **Bank8、Marquee8、Halo12、FresnelDoor、Dome、Lantern、Petal7**。灯型与静置状态详见 [更新记录](../CHANGELOG.md)。已安装包以其 [HoFixtureModel](../Runtime/Fixtures/Geometry/HoFixtureGeometry.cs) 和库存资产为准，项目内曾导入的样例副本不会自动更新。
- 单灯与带灯组合使用中性白静置镜片。演出开始后由编排覆盖，已有场景的手工覆盖仍有效。矩阵灯最后一格需要支持 `_CellMapHigh` 的 Stage Marquee。
- 包带可直接使用的烘焙资源。生成器只供修改库存的源码工作流使用。[库存重建范围](Fixtures.md#库存重建) 与运行时采样分开。

## 已配好的两类场景

[Equipment Stage](../Samples~/Automation/Equipment%20Stage.prefab) 含 18 台灯，`KitLighting.json` 控制 14 台，`HoKitExample` 另管 4 台后排灯。导入 **Programmed performance** 样例时保留其包内依赖。`HoLiveExample` 则生成 6 台摇头灯和 1 个应援区，可直接切换到 [ByAddress.json](../Samples~/Automation/ByAddress.json) 测试局部接管。两者的驱动入口见 [样例说明](../Samples~/Automation/README.md)。
