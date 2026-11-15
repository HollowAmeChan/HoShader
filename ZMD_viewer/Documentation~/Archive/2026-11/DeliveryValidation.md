# 本轮查看器交付与验证入口

更新于 2026-11-16（本机时间）。**本轮独立 viewer、固定槽贴图中控与长期档案整合已完成验收。**
依据为 v8 Editor 集成，以及 v13 Build、Viewer、既有渲染/MC1 回归和实际 UI 图像。
最终 Player 使用工程保存的 D3D11，无命令行 API override；9 个按钮、24 个动作的采样
检查、viewport 相机比例和当前 native 能力通过，搜索文字可读、白块消失。

历史离体前臂图和搜索白块均保留：前者由同姿态对照定位为旧 target 采样时序问题，
后者为验证 UI target 缺少 stencil 的捕获配置问题；未通过重烘动作或修改物理绕过。
该完成声明只覆盖本轮整合，不是全部角色、原生 VFS 动画或原游戏逐像素还原完成。
数值、有限几何和 UI 回调结果仍分别与图像证据解读，未执行项见文末边界。

## 工程与交付范围

- 唯一原工程：`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`，Unity `6000.3.15f1`，
  工程保存的 Windows 图形 API 为 D3D11。工程位于两个 UPM 根以外，没有新增工程副本。
- 正式场景：`Assets/EndfieldPreview/EndministratorPreview.unity`。编辑状态保留角色预览，
  运行时启用 UI Toolkit 查看器；验证通过 CLI/API 执行，不依赖接管桌面。
- `ZMD_viewer` 提供角色目录、动作与查看器交互；唯一材质/Renderer Feature 实现位于
  `ZMD_URP`。没有第二套查看器材质分支。
- 本地游戏资产、派生动作、MC1 SDK、ShaderCache、图像和 Player 均在忽略目录，
  不包含在可分发 UPM 中。移动、unpack 或改名不改变原游戏及第三方资产的来源。

路径遮蔽、官方 ShaderGraph / SMAA 缓存修复及旧环境绑定清理的详细证据见
[来源与舞台审计](ProvenanceAndStageAudit.md)。固定槽审计见
[Inspector 验证](InspectorValidation.md)，动画来源见[动画流程](AnimationWorkflow.md)。
本轮主要源码提交为 `0844fd8`（原始舞台绑定与迁移构建）及 `beab12b`（相机、截图与搜索）；
测试源码与唯一工程实际 Assets 的 hash 一致性已核对。此处不把后续文档提交伪装成源码快照。

## 验收证据与历史轮次

| 检查 | 当前实际结果 | 报告入口与范围 |
| --- | --- | --- |
| v8 Editor 集成 | `passed=true`；3 个官方 SceneTemplate、场景重开、missing scripts 0、render contract、24 动作、环境及 Inspector 均通过 | [归档 Editor 报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/editor-delivery-v8-succeeded.json) / [v8 日志](../../../../Tests~/ZMD_viewer/UnityProject/viewer-delivery-v8-final.log) |
| v8 Windows Player 构建 | `Succeeded`、0 error / 5 warning，628,517,175 bytes，约 225.87 秒 | [归档 Build 报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/player-build-v8-succeeded.json)；5 条 warning 保留，不写为零 warning |
| v8 既有渲染/MC1 回归 | `passed=true`、`runtimeErrors=[]`；当前相机 AO / DoF / Overlay / 原生 role 与 punctual 可见性有效，5 / 5 MC1 组初始化 | [独立回归报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/PlayerRegression-final-v8/player-validation.json)；只覆盖此构建与采样场景，不代替新查看器所有 UI |
| v8 查看器动作与能力 | 24 / 24 动作 `played` / `finiteGeometry` / `correctState`，每条 3 个采样 pose；`allCapabilitiesCurrent=true` | [v8 查看器报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v8/viewer-validation.json)整体 `passed=false`，按钮测试失败保留 |
| v9 真实按钮回调 | 7 个 button proof 均 `passed=true`、`callbackCount=1`；`uiButtonsConnected=true`、`rebuiltButtonsConnected=true` | [v9 查看器报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v9/viewer-validation.json)整体仍 `passed=false`，因为 `cameraReset=false` |
| v10 Windows Player 构建 | `Succeeded`、0 error / 5 warning，628,526,391 bytes，约 151.37 秒 | [v10 归档 Build](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/player-build-v10-succeeded.json)；不冒记为重新执行了整个 v8 Editor 审计 |
| v10 查看器控制 | 报告 `passed=true`、`graphicsApiOverride=false`、`cameraReset=true`；8 / 8 button proof 各 `callbackCount=1`，24 动作的数值/有限性检查通过 | [v10 Viewer](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v10/viewer-validation.json)；覆盖控制门禁，不是动作视觉通过 |
| v10 既有渲染 / MC1 回归 | `passed=true`、`runtimeErrors=[]`；当前 native 能力与 5 / 5 MC1 组通过 | [v10 回归](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/PlayerRegression-final-v10/player-validation.json)；采样与物理边界仍保留 |
| v11 Windows Player 构建 | `Succeeded`、0 error / 5 warning，628,534,483 bytes，约 146.71 秒 | [v11 归档 Build](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/player-build-v11-succeeded.json) |
| v11 查看器控制 | `passed=true`；9 / 9 button proof 各单次回调，含 resize 后 reset；`cameraAspectFollowsViewport=true` | [v11 Viewer](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v11/viewer-validation.json)；保留 v10 已通过的控制与数值检查边界 |
| 动作图像采样诊断 | v8 / v10 旧图确有离体前臂；v11 同帧、同 CPU 骨的 fresh render 正常，定位并修正旧 target 采样时序 | [同帧对照报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MotionVisual-v3-player-sequence/readback-comparison.json) / [v11 motion-16](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v11/motion-16.png)；历史异常图保留，不改写成当时没有问题 |
| v12 Windows Player 构建 | `Succeeded`、0 error / 5 warning，628,534,483 bytes，约 159.40 秒 | [v12 归档 Build](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/player-build-v12-succeeded.json) |
| v12 Viewer 与既有回归 | 两份报告均 `passed=true`；9 个按钮单次回调、24 动作数值/有限几何通过、当前 native 能力与 5 / 5 MC1 组通过，errors 为空 | [v12 Viewer](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v12/viewer-validation.json) / [v12 回归](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/PlayerRegression-final-v12/player-validation.json)；UI 图像门禁单列 |
| 搜索 UI 图像历史失败 | v12 虽显示 Search label，输入区域仍为纯白块，文字不可读 | [v12 搜索图](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v12/viewer-search.png)保留；最终修正与图像在下一行及下节 |
| v13 Windows Player 构建 | `Succeeded`、0 error / 5 warning，628,534,995 bytes，约 145.57 秒 | [v13 归档 Build](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/player-build-v13-succeeded.json)；warning 边界与前轮一致 |
| v13 最终 Viewer | `passed=true`、D3D11、`graphicsApiOverride=false`；9 个按钮各单次回调，24 动作采样通过、`cameraAspectFollowsViewport=true`、`allCapabilitiesCurrent=true`、`errors=[]` | [v13 Viewer](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v13/viewer-validation.json) |
| v13 最终渲染 / MC1 回归 | `passed=true`、`runtimeErrors=[]`；当前 native 能力与 5 / 5 MC1 组、坐标适配通过 | [v13 回归](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/PlayerRegression-final-v13/player-validation.json) |
| v13 实际 UI 图像 | UI target 实际为 `D32_SFloat_S8_UInt`；输入框白块消失，`uiteam` 可读并显示 4 条结果 | [完整界面](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v13/viewer-interface.png) / [搜索图](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v13/viewer-search.png)已实际看图复核 |

这些归档报告的 SHA256：

| 报告 | SHA256 |
| --- | --- |
| v8 Editor | `BAC9ADFF9AA00384F514F12188FF1DD216920B9FFB3922106F4E2A74D8E37364` |
| v8 Build | `862BDD17ED275C64EB43E6FE6F2B2C24A1E474DB8FA05DD60764234DE70EA3E6` |
| v8 渲染 / MC1 回归 | `EE8ECF52650EF76C9320C3353EF212149C3036C01C169E8B1B8E0D659FA0907B` |
| v8 Viewer | `FC0C0B2AE2423DA38A9F2E6CCF95751D24AE1C291B86CA1CC9437590D962E21D` |
| v9 Viewer | `9B789183320A9D26E607EA85F8868222C4040B3517D1C4DF0C76E6CE2725A859` |
| v10 Build | `DE4F55B1916C2F485AAFC5994095927F5C2A40EC2B0B56F05EDF035BB688BCE1` |
| v10 Viewer | `90FD2E22E79437AFAC2B28715F0C289D727884E060F1F081B66EEE8827F07BA6` |
| v10 渲染 / MC1 回归 | `C5C8A3C06C1437096BDFDE9A38BE69E0693B4FAA4D2243794384D1EB9BEBDD3A` |
| v11 Build | `476CAFE44AC52CFE70515AE036487F7CF4E9BBE31548E3B6A2FD814932BE2888` |
| v11 Viewer | `066BA66FD2731B98350C7BD3B299934923CD47A1906B9D2E6CBED5D9EAAD69F3` |
| 同帧旧 target / fresh render 对照 | `76AE097028BC089182E89BD82B8F3E5157856B6DF61B1049A0F89608273A4748` |
| v12 Build | `D692BBE3ADA74D6A5BB527E619A7B1CB5000E4F9C1640966732B790C6182949B` |
| v12 Viewer | `0C0F124AA02D42457E22D2C1AE4D1FFFE5024F09067427C974B91C9D91F2560F` |
| v12 渲染 / MC1 回归 | `63EAC3262348435A5E5CFD4A89EB9997FDCC7A23F57620299CDFB788AA55561D` |
| v13 Build | `CAB57AD0F94653136DC6D7792070EB2F3CE22E9D7C47AE8924F7CF9570298660` |
| v13 Viewer | `E2D292173805A9A29E69198A408B7B1205583A91C29EAD3CE228461B301EF802` |
| v13 渲染 / MC1 回归 | `E894FE2435625FAAA313EF46D7471E591202FE118FCBCB6232604D24E165CC53` |

`TestResults/ViewerDelivery/editor-delivery.json`、`TestResults/Player/player-build.json`
是会被后续运行覆盖的当前输出；上表 Build 结论使用各轮归档文件，不把新输出冒记为旧轮次。
报告内 UTC 的 `2026-11-15` 对应本机 2026-11-16，历史绝对路径和时间字段不改写。

## 查看器失败与修复的实际边界

v8 运行检查的动作几何、播放时钟、时间轴、速率、逐帧、单次动作停止/重播、循环、
搜索/分类、隐藏界面与生命周期等子项已有实际结果，但其整体 UI 门禁未通过。
检查发现导航事件未指定目标，不能因该测试缺陷把可视按钮的实际行为直接判坏，
也不能删掉失败记录后宣布整轮通过。

v9 修正导航事件目标后，7 条记录同时包含已挂入 panel、启用、聚焦、导航收到、
target 匹配、预期状态与恰好一次 callback；覆盖初始播放/暂停、动作选择、Document
重建后的播放/暂停与 Controller 重建后的播放/暂停。时间轴与两类重建状态保持也通过。
这证明这些 UI Toolkit 事件链，不等同鼠标手动点选、全部焦点路径或所有界面视觉验收。

v9 的 `cameraReset=false` 揭示独立问题：重置会切换到另一个相机 profile，未恢复
启动状态。当前 `EndfieldPreviewControls.RestoreInitialCamera` 改为缓存并恢复启动时
orbit、相机投影与 source/captured-pose 标志；Controller 的实际 `camera-reset` 按钮
调用该路径。v10 实际 `camera-reset` proof 的事件目标、回调次数与预期状态均通过，
`cameraReset=true`；启动 orbit、投影和 flags 的恢复由该轮检查覆盖，不追记为 v9 已通过。
v11 增加 resize 后的实际 reset 按钮检查，9 个 proof 全部通过，
`cameraAspectFollowsViewport=true`，避免把启动时 aspect 固定套用到变化后的 viewport。

### 动作视觉阻塞项

本项保留 v10 时提出的历史阻塞与 v11 后续诊断。实际查看 v8 与 v10 的 `motion-16.png`，动作
`A_actor_endminf_ui_overview_to_weapon` 在最后的 normalized-time `0.85` 采样点，
前臂明显脱离对应袖口并悬在肩部侧方。v10 图像 SHA256：
`5C74B40A3EA610E48CB8247D4669B710D3B280002E3728E29D80913F2013580F`。

同一条 v10 数值记录仍为 `played=true`、`finiteGeometry=true`、`correctState=true`，
`sampledPoses=3`、`largestBounds≈2.24346`。这些指标检查动作状态、有限数值、整体
空间范围与运动存在，没有证明读回 target 对应当前 CPU pose；当时将异常图列为视觉
阻塞是必要的，不能事后把旧图写成没有离体前臂。数值通过仍不等于全部动作视觉通过。

随后在同一 Player 执行
[MotionVisual v3 诊断](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MotionVisual-v3-player-sequence/motion-visual.json)：
两次采样均为 frame `460`、normalized time `0.8500000238418579`，430 条 CPU 骨记录
（含 position、rotation、local TRS）完全相同。旧 target 的
[刷新前图像](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MotionVisual-v3-player-sequence/mc1-on-last-render-before-refresh.png)
有离体前臂；紧接着 fresh `SubmitRenderRequest` 的
[新渲染图像](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/MotionVisual-v3-player-sequence/mc1-on-seek-one-frame.png)
正常。两图变化 212,302 pixels，CPU 骨 canonical SHA256 为
`2a902b598aca74b0342bc5302fc4c397933bb927c246e206b4e29857d5e9c9e2`。
原诊断报告 SHA256 为 `7D8709E0A4FC96E113A4D42274FF83A631E0AADDF615E8B0880B49DF5CBD6532`。

旧检查采用 Seek 后立即 Render，再 yield 后读取此前 target，不能保证读到动画/skin
刷新后的绘制结果。v11 验证改为暂停、等待 2 帧稳定渲染，再请求一次 fresh render
并读回，记录 `screenshotSettledFrames=2`。
[v11 同动作图](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v11/motion-16.png)
已恢复正常，SHA256 为 `0D2358A7CBB06F1278B5276BA374E164F2AD2B09DFF1E18E4E70BA73B0925D67`。

因此该历史阻塞归类为已定位并修正的测试图像采样时序问题；本轮不是动作重烘或 MC1
物理修复。该结论只解释这组有同帧证据的异常，不反推后续动作都不会有骨架/
蒙皮问题。动画子代理另对 v11 的两张联系表（24 图）及原寸 06 / 16 / 22 / 23 进行
初筛，未再现离体前臂或网格爆炸；这是该组截图的目视检查，不涵盖全部连续帧或长时
物理稳定性。该诊断不替代后续 UI 的图像检查；v12 另外暴露下节的搜索区域白块。

### 搜索 UI 白块的最终定位与修正

v12 新增明确的 Search label 与实际搜索文字截图，Viewer 数据状态检查仍通过，
`searchFiltered=true`、`categoryFiltered=true`；但实际查看
[`viewer-search.png`](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v12/viewer-search.png)，
输入区域仍呈纯白块，搜索文字不可读，添加外部 label 没有解决它。该图 SHA256：
`16C25F08EBED8C48F44F2BA45C704132AF2BE07026471F24BC3EB0BF7726BB27`。
因此报告的控制/数据门禁通过不能作为 UI 文字显示正常的证据。

最终排查与 v13 实跑确认该白块来自验证脚本自建 UI RenderTexture 缺少 depth/stencil，
不是生产 TextField 的搜索输入失效。验证 UI target 改为请求 depth 24，并要求实际格式
带 S8；D3D11 最终报告的实际格式为 `D32_SFloat_S8_UInt`，不能把请求的 24 当作实际 D24。
生产搜索框保留明确 Search label，无需用白背景掩饰或关闭输入行为。

机制解释使用 Unity 官方源码的固定快照 `efa8fffa1235e83ebc71a52b49887135e2aa5602`：
[PanelSettings.cs L547–562](https://github.com/Unity-Technologies/UnityCsReference/blob/efa8fffa1235e83ebc71a52b49887135e2aa5602/Modules/UIElements/Core/GameObjects/PanelSettings.cs#L547-L562)
说明 UI masking 使用 depth/stencil，清理不当可使 masking shape 本身可见；
[UIRElementBuilder.cs L414–471](https://github.com/Unity-Technologies/UnityCsReference/blob/efa8fffa1235e83ebc71a52b49887135e2aa5602/Modules/UIElements/Core/Renderer/UIRElementBuilder.cs#L414-L471)
展示 rounded-rect stencil mask 的绘制与白色 mask 几何。该固定源码用于解释机制，
本机结果仍由报告与前后实际图像证明，不以仓库当前 HEAD 代替运行证据。

v13 Build、Viewer 与既有渲染回归串行完成。实际查看完整界面与搜索图，输入框白块已消失，
查询文字 `uiteam` 可读，列表为 4 / 24。完整界面 SHA256 为
`72AD7832B11AF3C6175FEC8746246E7F17CD439BE4C1B8BD28D08F3FA4CB1206`；
搜索图 SHA256 为 `E691BB7FABAEC7818DE33D7FFD110C9F213E48E6C81ED1991821B0FFFED6712A`。
这次修正仅补足验证渲染目标的 stencil 合同，不改写 v12 图像或它已有的控制通过结果。

## 渲染与 MC1 回归如何解读

v8 既有回归记录当前相机 10 个 AO capsule / 1 个 receiver、11 次 DoF dispatch、
3 次 Overlay draw（含 1 次 predepth 与 1 次 iris），以及 9 个 role caster、
16 个 punctual caster 和 2 个已解析灯光。最终 v13 再次满足相同当前帧/相机门槛。
五种关闭对照实际变化像素分别为：

| 关闭能力 | v8 变化像素 | v13 变化像素 |
| --- | ---: | ---: |
| Contact AO | 39,971 | 39,967 |
| Native DoF | 569,045 | 569,123 |
| Overlay | 128 | 129 |
| Role shadow | 16,146 | 16,170 |
| Rim occlusion | 751 | 745 |

这些 A/B 证明当前实现的可见贡献，未证明原游戏像素等价。旧报告的
`currentCameraRimDepth=false` 来自对旧 `EndfieldPunctualVisibilityRendererFeature`
分支的查询，不能改写为 true；当前原生链使用 `EndfieldCharacterShadow` 的当前帧/
相机身份、`LastRoleMaskValid` 与 `LastPunctualVisibilityValid` 门槛，
`currentCameraCharacterShadow=true`，并另有上述 Rim 开关 A/B。

MC1 在该轮成功初始化 Coat、Hat、Ribbon、Ribbon2 与 SideHair 五组，坐标适配证据通过，
未跳过组。该结果不是所有动作的长时物理稳定性或与游戏原物理逐帧一致的证明。
v10 独立回归再次得到当前 native 能力、五组初始化与零 runtimeErrors 的通过结果；
旧 `currentCameraRimDepth` 字段仍为 false，解释与上文一致，不因整体验证 `passed` 改写它。
v12 独立回归再次通过：10 capsule / 1 AO receiver、11 DoF dispatch、3 Overlay draw、
9 role / 16 punctual caster、2 lights，五组 MC1 初始化与坐标适配通过，`runtimeErrors=[]`。
最终 v13 回归同样通过这些门槛；旧 `currentCameraRimDepth=false` 仍如实保留为旧分支字段。

## 可复现 CLI

下例只使用唯一原工程与已保存 D3D11，不添加 `-force-d3d11`。先保存并关闭该工程与
Player，串行执行；每次使用新的输出目录，保留旧证据。命令是复现入口，不代表本档案
已额外执行了这些命令。正常验证无需重复清 shader 缓存或重烘动作。

```powershell
Set-Location 'D:\Unity_Fork\HoShader'
$project = 'D:\Unity_Fork\HoShader\Tests~\ZMD_viewer\UnityProject'
$viewer = 'D:\Unity_Fork\HoShader\ZMD_viewer\Tools~\Viewer.ps1'
$shader = 'D:\Unity_Fork\HoShader\ZMD_URP\Tools~\Preview.ps1'
$runRoot = Join-Path $project ('TestResults\DeliveryRecheck-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $runRoot | Out-Null

# 同步可复用验证源码，并实际执行 Inspector 资产/Undo 审计。
& $viewer -Action InspectorAudit -Output (Join-Path $runRoot 'inspector')

# 仅重建已保存的正式场景，不运行 Motions，不创建工程副本。
& $viewer -Action BuildPlayer

# 新查看器动作、播放时钟、UI Toolkit 与当前相机能力检查。
& $viewer -Action CheckPlayer -Output (Join-Path $runRoot 'viewer')

# 独立的既有材质/动画/MC1/能力回归。
& $shader -Action CheckPlayer -CaptureOutput (Join-Path $runRoot 'regression')
```

若需完整复现 SceneTemplate / 保存重开 / 环境 / Inspector / Build 组合门禁，先通过
上述 `InspectorAudit` 同步测试源码，再以如下入口替代单独 `BuildPlayer`；它本身会构建
Player。官方 SMAA 的强化修复如确有需要，须先在独立进程完成，详见
[缓存修复记录](ProvenanceAndStageAudit.md#官方-smaa-源-shader-旧导入产物的定向修复)。
本轮复现保留修复与构建两个进程，构建进程只做 `VerifyCompleted`；该流程与
`CleanBuildCache` 共同成功，不把其中一项单独解释为已证实的崩溃原因或充分修复条件。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe'
& $unity -batchmode -projectPath $project `
  -executeMethod HoShader.ZMD.Viewer.Tests.Editor.EndfieldViewerDeliveryChecks.Run `
  -logFile (Join-Path $runRoot 'editor-delivery.log')
```

## 不随集成通过扩大的结论

- 24 个可播放动作为用户历史 FBX 派生并通过绑定/蒙皮检查的 3 个既有基准加 21 个新增。
  当前 build 的原生 VFS 动画成功导出 28 个，另有中断批次 562 文件；二者在当前骨架上的
  **可播数量仍为 0**，不并入 24。原 IK / LookAt / 状态机 / 表情等未由此恢复。
- Shader Inspector 审计实际调用 registry、固定槽 Apply / Undo，保持 14 份材质及
  10 份主体材质 hash、58 次 source-header 对比无 mismatch；明确
  `onGuiExecuted=false`、`gpuOrVisualParityClaim=false`。没有执行 OnGUI 就不宣称
  Inspector 的视觉排版已由该报告验收。
- 本轮环境证据证明精确绑定清理前后及保存重开一致；原游戏整帧像素等价、完整后期、
  任意相机或全部角色的材质还原不因此成立。技术与来源边界继续以
  [技术审核总档案](../../../../ZMD_URP/Documentation~/MaterialTechnicalArchive.md)各条目为准。
- v13 已完成本轮 Build、查看器控制、采样画面与既有渲染/MC1 回归；历史异常图和失败报告
  保留，两个测试捕获问题均有独立诊断。Importer 新拒绝门禁只有静态审查，尚未故障注入
  实跑，仍作为明确未执行项保留；不把这次整合完成写成整个 shader 逆向 100% 完成。
