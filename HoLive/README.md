# HoLive

[演出手册](Documentation~/index.md) · [器材与摆位](Documentation~/Equipment.md) · [生成 API](Documentation~/Fixtures.md) · [JSON 编排](Documentation~/Cues.md) · [输出与切镜](Documentation~/Rendering.md)

HoLive 为 Unity 演出提供可按时间定位的灯具、吊装结构、应援区和节目画面。场馆可用现成预制件搭建，也可由脚本生成。设备清单和编排文件独立，能按地址接管舞台的一部分，保留现场脚本控制其他设备。

![Unity 实机渲染的灯具、音箱与舞台器材](Documentation~/equipment.png)

| 任务 | 资产或接口 |
| --- | --- |
| 搭建舞台 | 主线库存包含 [21 款灯型](Documentation~/Fixtures.md)、[15 件道具和 6 套组合](Documentation~/Equipment.md)。[七款新增灯型与静置白光](Documentation~/index.md#当前库存与兼容性) |
| 编排灯组与观众 | `HoLiveInventory.Capture` 输出清单，按 [Schema](Documentation~/HoLiveCue.schema.json) 生成编排，`LoadByAddress` 绑定，`SetFrame` 或 `Sample` 采样 |
| 更换应援外观 | [HoAudienceAppearance](Documentation~/Rendering.md#可替换的观众外观) 分配近席、远席网格和持棒位置，用 `HoAudienceSection.SetAppearance` 切换或恢复人形 |
| 分配光束与遮挡 | [HoLive 生成的体积灯](Documentation~/Rendering.md#单灯输出)默认用 SD 显示光束。动态投影用 HD 实时捕获，需要烘焙的背景灯独立放置 |
| 接入项目主时钟 | `HoFixture.Apply`、`HoAudienceSection.Apply` 接绝对时间。`HoLiveProgramFeed` 让舞台屏幕复用 HoUrpExtension 的节目输出 |
| 试演现成布景 | 从 Package Manager 导入 [Programmed performance](Samples~/Automation/README.md)，使用 `Equipment Stage` 或 `HoLiveExample` |

## 接入 Ho 渲

Windows、Unity 6000.3、HoURP 17.3、Direct3D 12、Render Graph、线性颜色空间。先配置 HoUrpConfig17.0.3 与 HoUrp17.3.0，再加载同仓 HoUrpExtension、Effect URP、Environment URP，最后加载 `com.hollow.holive`。使用本地 `package.json` 或[同批安装包](https://github.com/HollowAmeChan/HoShader/releases)。版本与渲染条件见 [包与渲染环境](Documentation~/index.md#包与渲染环境)。

包内 [Fixtures.asset](Runtime/Stock/Fixtures.asset) 已烘焙。仅在修改库存源几何或材质时使用[重建入口](Documentation~/Fixtures.md#库存重建)。[Unity 回归检查](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Tests~/README.md) 随源码提供。
