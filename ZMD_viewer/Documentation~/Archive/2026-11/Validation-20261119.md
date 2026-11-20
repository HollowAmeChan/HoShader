# 当前集成验收

状态快照：**2026-11-17（本机时间）**。唯一原工程已接入女管理员、赛希、莱万汀和伊冯；
女管理员与赛希各发布 24 个动作，莱万汀发布 23 个，伊冯发布 19 个。下表区分本次四角色
材质预览证据与此前女管理员 / 赛希双角色执行结果及历史基线，
不把导入、有限几何、Feature 执行或非零像素贡献扩大为原游戏整帧等价。
历史失败、逐轮 hash、捕获问题诊断与完整日志索引见
[交付归档](DeliveryValidation.md)，来源和迁移见
[来源归档](ProvenanceAndStageAudit.md)。

## 环境与范围

唯一原工程：`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。
Unity `6000.3.15f1`；正式场景 `Assets/EndfieldPreview/EndministratorPreview.unity`；
最终 Player 使用工程保存的 D3D11，`graphicsApiOverride=false`。
CLI/API 验证串行运行，不操作桌面、不建立工程副本。
包职责和资源许可见 [Guide](../../Guide.md)。

## 当前有效证据

以下路径均相对唯一工程根 `Tests~/ZMD_viewer/UnityProject`，属于本地忽略输出，不随 UPM 分发。
失败轮次保留；修复使用新目录，不覆盖失败证据。

| 检查 | 本次实际结果 | 证据 |
| --- | --- | --- |
| 赛希原生身体动作 | 25 个候选，发布 24 个；每个 9 个约定时刻、412 节点源/目标矩阵与蒙皮检查通过 | `TestResults/SeraphIntegration/Motions/native-motions.json` |
| 莱万汀正式本体材质渲染 | 从 build 锁定 `chr_0016_laevat_uimodel` 导入 15 个源材质、13 个渲染器、23 个动作；独立相机下的画面合同另行验证；保持 `materialPreviewOnly` | `TestResults/LaevatainIntegration/formal-import.json`、`scene-setup.json`、`render-check.json` |
| 伊冯正式本体材质渲染 | 正式导入 14 个源材质、12 个渲染器、19 个动作；独立相机下 3 个代表动作均姿态变化、非黑且无紫色像素；保持 `materialPreviewOnly` | `TestResults/YvonneIntegration/formal-import.json`、`scene-setup.json`、`render-check.json` |
| 双角色正式场景 | 默认 API 为 D3D11；5 张实际渲染与 Receiver / AO / DoF / Overlay / role / Rim / floor 检查通过；保存重开、材质、7 灯输入、女管回归及启动投影恢复通过 | `TestResults/SeraphIntegration/Scene4/scene-integration.json` |
| Editor 集成 / Windows Build | 3 个官方 SceneTemplate、两角色已保存场景重开、missing scripts 0、只读环境绑定、Inspector 通过；Windows Build `Succeeded`，0 error / 4 warning；默认选赛希，两角色各 24 动作 | `TestResults/SeraphIntegration/Delivery2/editor-delivery.json`、`player-build.json` |
| 独立 Windows Player 回归 | `ActorPlayer5` 通过；D3D11、两角色各 24 动作、1,402 个观察帧、角色切换和暂停/播放状态保持通过；Feature 当前帧执行，非空非粉色；`renderResourceWarnings=[]` | `TestResults/SeraphIntegration/ActorPlayer5/two-actor-player.json` |
| 自然 Animator | 两角色各 24 动作，全部通过；1,398 个真实 PlayerLoop 帧；独立几何帧、活动相机隔离、角色下拉、暂停/播放返回状态通过；scene hash 不变 | `TestResults/ViewerActors/natural-animator.json` |
| 特效时间轴接口 | 26 / 26 合成用例通过；首次激活、停用再激活、分数时间采样、倒放重算、独立 Unity 粒子参考、属性块保留 / 拒绝、稀疏 cue、失败变体回滚、未准备 cue 的角色切换清理及非 Legacy 属性 clip 拒绝门禁通过 | `TestResults/SeraphIntegration/EffectTimelineCurrent/effect-timeline-synthetic.json` |
| 女管理员正式特效安装 | 双 overview cue 保存重开通过；`overview_03` / `overview_04` 精确 prefab 均绑定到同一 actor-local container，共 19 个 ParticleSystem / Renderer，Stage 与共享 Effect Feature 持久化通过 | `TestResults/ViewerSetup/EndministratorEffects/scene-effect-setup.json` |
| 女管理员 overview04 实际播放 | `passed=true`；7 个动作时刻、3 个可见粒子时刻、11 份材质消融、源粒子延迟、暂停、回拖、动作切换和角色切换清理全部通过；D3D11 Feature 实际执行 | `TestResults/EndministratorEffects/PlaybackCurrent/endministrator-effect-playback.json` |
| 局部原始展示特效 | 4 roots / 52 ParticleSystem / 46 MeshRenderer，98 个 renderer 完成绑定；67 / 67 材质、71 份原纹理；1 / 3 秒有 125 / 126 个可绘制粒子、有限位置及当前相机执行；总 A/B 变化 119,682 / 135,017 像素，particle-only 为 14,993 / 49,223 | `TestResults/SeraphIntegration/Effects3/effects-report.json` |
| 特效扩展采样 | `Effects5b` 在 1 / 3 / 3.633333 / 3.666667 / 3.8 / 3.933333 秒全部 finite、当前相机执行；6 个新增材质逐一关断对照均有独立非零时刻，native2182 `M_fx_seraph_ui_overview_start_02` 在 3.666667 / 3.8 秒实际贡献 | `TestResults/SeraphIntegration/Effects5b/effects-report.json`；九点 `Effects4` 历史报告仍保留 |
| 特效正式安装 | 四个 overview 根注册到正式 Viewer start 动作；4 cues、52 ParticleSystem、98 Renderer；保存重开、Legacy 曲线、camera stage 与 Feature 持久化通过 | `TestResults/SeraphIntegration/EffectsSceneSetup/scene-effect-setup.json` |
| 特效正式 Editor 播放 | `EffectsPlaybackV6b` 通过；13 组精确组合 × 双 pass 共 26 次同步编译通过；5 个动作时刻，暂停、回拖和动作切换清理通过；合成 beforeDoF / 原 afterDoF 对照分别改变 40,415 / 32,715 像素，双阶段不重复绘制及错误阶段关闭均为零差异 | `TestResults/SeraphIntegration/EffectsPlaybackV6b/seraph-effect-playback.json` |
| 特效独立 Player | `EffectPlayerV6b` 通过；默认 D3D11、487 个自然帧、448 个有粒子帧，循环、暂停、回拖、动作和角色切换清理通过；4 个实际非零时刻，Transform / UV / 透明度曲线原值门禁通过，运行时错误 0；Build 0 error / 4 warning | `TestResults/SeraphIntegration/EffectPlayerV6b/effect-player.json`、`player-build.json` |

自然 Animator 行为来自 **Editor Play Mode**，不能代替独立 Windows Player。
赛希使用自己的捕获 CP、机位、灯、胶囊与阴影合同；灯的捕获顺序、投影与 receiver 等
适配边界保留在报告中。最后重开时 `Camera.aspect` 是瞬态 getter；审核先确认已保存
主体/相机/SourceOverview 图，再执行与正常启动相同的 viewport 投影初始化，FOV 35°、pose 零漂移。

四个赛希 overview 根已注册为正常动作 cue；女管理员 overview03 / overview04 已注册为互斥变体，
当前真实播放审计覆盖 overview04，overview03 已完成安装与保存绑定检查，仍需单独的多时刻播放报告。
未知路径、原后处理、原 spawn-frame 挂接和 Shader 时钟相位仍未完成。
`renderParityVerified / fullSequenceVerified / actorAttachmentBasisVerified` 均保持 false。
Effects1 的网格卡片虽有非零贡献但粒子为 0，保留为未通过粒子验收的前一轮；
Effects2 增加独立粒子图像门禁；Effects3 扩展到观察域的五组变体及全部 67 份材质，
不能用卡片像素数代替粒子结果，也不能把 1 / 3 秒的总贡献当作每份材质均已出现或完整序列通过。
时间轴用例使用合成的本地空间 cue，验证接口的确定性与拒绝边界；不证明原游戏的挂点、
触发、世界空间历史或 Shader 时钟已恢复。Timeline3 / 4 的延迟激活粒子为空失败保留，
修复为真正激活后初始化；Timeline5 以非空粒子和独立引擎参考通过，未降低门槛。
正式动作长 `6.60000038 s`，FX 属性曲线长约 `4.6667 s`，EffectSetting 寿命 `6 s`；
现在用动作的实际秒数采样，不将完整身体动作拉伸为 FX 寿命。PlaybackV1 的归一化重定时已撤销，
保留报告但不作为正确时序证据。PlayerV2 暴露非 Legacy 曲线的运行时错误；
PlayerV3 只在运行时改副本标志，虽无错误但显隐曲线未执行，仍判失败。
现由 Editor 在构建前将派生 FX clip 编译为 Legacy，运行时拒绝非 Legacy clip；
PlayerV4 恢复显隐，V5 进一步核对原 Transform、`_MainTex_ST.w` 与 `_TintColorAlpha`。
五个取样点 `.05/.25/.50/.75/.95` 的活动 Renderer 为 `71/93/98/58/0`，
粒子为 `128/146/142/3/0`；末点实际时间 `6.27 s`，特效贡献为零。
beforeDoF 图像门禁使用临时克隆材质验证共享 stage，不能写作女管理员的特效已接入。
V6b 增加 Sample3 / polar0 / polar0123 / 第二扰动 / soft intersection / Fresnel /
vertex offset 后重新运行赛希 Editor 与 Player；上述正式播放结论仍通过。
女管理员 58 份 VFXBaseV2 的 83 个受控 PS GPU case 与 24 个位移表达式 case
通过，但 7 份 LitEffect、3 份 VFXRefract 仍 withheld；这不是其正常 Viewer 特效
或原画面验收。数值误差、源程序和实验边界见
[特效技术审核](../../../../ZMD_URP/Documentation~/TechnicalAudit/04-StageGeometryAndMotion.md#原展示特效序列fx-001motion-003partial)。
Delivery1 在构建前被旧单角色环境迁移脚本的 active MainCamera 查找拒绝，未保存修改且场景 hash 恢复检查通过。
Delivery2 改为两角色只读环境绑定门禁，不把它记作重新执行过像素迁移。
本次 Build 的 4 条 warning 为两条同源 pipeline 主对象名、MC1 旧 API、MenuFloor 潜在未初始化变量；
不将 0 error 写作 0 warning。

### 女管理员历史基线

下列 v8 / v13 为本次之前的单角色验收。JSON / 图像仍在本地忽略工程，
归档文档保留报告 hash 和轮次；不将它们标作本次双角色构建结果。

| 检查 | 已验证结果 | 证据 |
| --- | --- | --- |
| Editor 集成 v8 | 3 个官方 SceneTemplate 可创建；保存重开、missing scripts 0、render contract、环境和 Inspector 通过 | [Editor 报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/editor-delivery-v8-succeeded.json) |
| Windows Build v13 | `Succeeded`；0 error / **5 warning** | [Build 报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/player-build-v13-succeeded.json) |
| Viewer v13 | `passed=true`；9 个按钮均单次回调；24 动作各 3 个约定姿态的状态 / 有限几何检查通过；viewport 与 reset 通过，`errors=[]` | [Viewer 报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v13/viewer-validation.json) |
| 渲染 / MC1 v13 | 当前帧、当前相机 native 能力与 5 / 5 MC1 组及坐标适配通过；`runtimeErrors=[]` | [回归报告](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/PlayerRegression-final-v13/player-validation.json) |
| 实际 UI 图像 v13 | 搜索文字 `uiteam` 可读，显示 4 / 24；完整界面已看图复核 | [界面](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v13/viewer-interface.png) / [搜索](../../../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v13/viewer-search.png) |
| 场景来源清理 | 旧 MenuStage prefab 继承及两处 StudioReflection 绑定已清理；固定状态替换前后、保存重开 RGBAFloat 零差异 | [来源与舞台合同](../../Guide.md#当前舞台与原资源闭包) |

5 条 Build warning 涉及 pipeline 主对象名、MC1 旧 API 和潜在未初始化 Shader 变量；
零错误不能写作零 warning。默认 `editor-delivery.json`、`player-build.json` 会被覆盖，
上表引用各轮留存文件；历史报告内 UTC 日期、绝对路径不随文档整理改写。

## Inspector 与贴图中控

静态入口为 `python ZMD_URP/Tools~/texture_registry.py --check`。
本次扩展后的静态结果：17 个 Character 固定槽、6 个 Effect 固定槽，共 23 槽；15 个 runtime 输入、170 个去重原资源，
`passed=true`、0 errors。它检查注册表 / Shader property / 直接消费者与生成表同步，
不运行 HLSL，也不代替完整 mip payload 校验。
新增 E05 `_SampleTex3` 与 E06 `_OffsetTex`。女管理员新特效的 45 个精确 Texture2D 对象中，3 个与旧库存完全相同，净增 42 条；102 个消费槽中 100 个绑定原纹理、2 个使用 Shader 白色默认值，后者不伪造原资源。`merge_exact_texture_inventory.py` 可重复合并，第二次运行不改变注册表字节。

真实 Editor 审计源码为 `Tests~/Editor/EndfieldViewerInspectorAudit.cs`，
入口 `HoShader.ZMD.Viewer.Tests.Editor.EndfieldViewerInspectorAudit.Run`。
此前 v5 实际报告为 `TestResults/SeraphIntegration/Inspector3/inspector-audit.json`，
`passed=true`、0 errors / 0 warnings。原有 71 个历史适配参数的清理和早期 22 / 15 槽快照
保留在交付归档，不作为当前面板的绘制验收。

| 范围 | 结果 |
| --- | --- |
| Registry / ShaderUtil | Inspector3 当时的 TextAsset 与磁盘一致，Character 17 / 17 texture property 匹配；当时库存 128 个，后续静态库存已扩展至 170 个 |
| 双角色真实资源 | 两个注册 actor 均覆盖，117 个实际绑定逐项比较来源、尺寸、格式、sRGB、mip；未知来源与 header mismatch 均为 0 |
| 材质输入 | 27 份 Character 材质：24 份源贴图已验证，2 份 HairShadow 原作者没有非空贴图，1 份女管 toppotential 显式 withheld |
| withheld 门禁 | 保留 toppotential 的原始 3 个贴图输入；仅所有引用 Renderer 自身关闭且满足精确来源证据时接受，不计为已还原；仅 actor inactive 不足以通过 |
| 材质保持 | 两角色 27 份材质及女管原有 10 份主体材质的前后文件 hash 不变；原有 39 个基线资源闭包以精确身份锁定 |
| 固定槽 Apply / Undo | 临时混合 Shader 选择只修改匹配目标；外部同名属性、双方 ST / 关键词保持；Undo 恢复 |
| 清理 | 临时 Editor、材质与贴图销毁 |

报告明确 `onGuiExecuted=false`、`gpuOrVisualParityClaim=false`。
生产 ShaderGUI 可加载和真实 Apply / Undo 通过，不等于 Inspector 绘制、鼠标交互或排版视觉验收。
原始 payload hash 是来源记录，不能称此审计重新读取了全部 raw bytes。
`BC7 sRGB` skin LUT 与 `RGBA16F Linear` 后处理 log LUT 合同不同，不能统一设为 Linear。

## 画面与物理解读

v13 当前相机记录 10 个 AO capsule / 1 个 receiver、11 次 DoF dispatch、
3 次 Overlay draw、9 个 role caster / 16 个 punctual caster 与 2 个灯光。
功能关闭对照的变化像素如下，证明当前实现的可见贡献，不能证明游戏像素等价：

| 关闭能力 | v13 变化像素 |
| --- | ---: |
| Contact AO | 39,967 |
| Native DoF | 569,123 |
| Overlay | 129 |
| Role shadow | 16,170 |
| Rim occlusion | 745 |

当前原生链以 `EndfieldCharacterShadow` 的帧 / 相机身份及 role / punctual 有效性判断。
旧分支字段 `currentCameraRimDepth=false` 如实保留，不因整体验收通过改写成 true。
MC1 初始化覆盖 Coat、Hat、Ribbon、Ribbon2、SideHair 五组；
这不是全部动作连续物理稳定性或与原游戏逐帧一致的证明。

验证截图须在暂停后等待动画 / skin 稳定，再 fresh render 并读回；
历史旧 target 采样导致的离体前臂有独立同帧诊断，不是重烘动作或 MC1 修复。
UI 捕获 target 必须有 stencil；v13 实际格式为 `D32_SFloat_S8_UInt`。
请求 depth 24 不等于实际 D24。两次捕获故障的原图、失败报告和诊断均留在交付归档。

## 复现 CLI

先保存并关闭唯一工程和 Player，串行执行。命令是复现入口，不表示归档时额外运行过。
每次使用新输出目录；普通验证无需清 Shader 缓存或重烘动作。

```powershell
Set-Location 'D:/Unity_Fork/HoShader'
$project = 'D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject'
$viewer = 'D:/Unity_Fork/HoShader/ZMD_viewer/Tools~/Viewer.ps1'
$shader = 'D:/Unity_Fork/HoShader/ZMD_URP/Tools~/Preview.ps1'
$runRoot = Join-Path $project ('TestResults/DeliveryRecheck-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $runRoot | Out-Null
python ZMD_URP/Tools~/texture_registry.py --check
& $viewer -Action InspectorAudit -Output (Join-Path $runRoot 'inspector')
Copy-Item -LiteralPath (Join-Path $project 'TestResults/ViewerInspector/inspector-audit.json') -Destination $runRoot
& $viewer -Action BuildPlayer
Copy-Item -LiteralPath (Join-Path $project 'TestResults/Player/player-build.json') -Destination $runRoot
& $viewer -Action CheckPlayer -Output (Join-Path $runRoot 'viewer')
& $viewer -Action CheckEffects -Output (Join-Path $runRoot 'effects')
& $shader -Action CheckPlayer -CaptureOutput (Join-Path $runRoot 'regression')
```

`InspectorAudit -Output` 当前控制日志前缀，JSON 仍写固定 `TestResults/ViewerInspector`，
故示例另复制快照。Build 也使用固定输出；每轮应同时留存日志、报告与对应源码身份。
`CheckPlayer` 先运行女管既有 UI 回归，再运行独立双角色自然播放与渲染检查，后者输出在
`actors` 子目录。仅重跑双角色门禁时可使用 `-Action CheckActors -Output <新的空目录>`。

完整 SceneTemplate / 已保存场景重开 / 环境绑定 / Inspector / Build 组合门禁可在同步验证源码后，
用下列入口替代单独 `BuildPlayer`；此入口本身会构建 Player：

```powershell
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.15f1/Editor/Unity.exe'
& $unity -batchmode -projectPath $project `
  -executeMethod HoShader.ZMD.Viewer.Tests.Editor.EndfieldViewerDeliveryChecks.Run `
  -logFile (Join-Path $runRoot 'editor-delivery.log')
```

如确需官方 SMAA 缓存修复，按[历史修复记录](ProvenanceAndStageAudit.md#官方-smaa-源-shader-旧导入产物的定向修复)
在独立进程完成；构建进程只做 `VerifyCompleted`，不重复清理 Shader 数据。
组合门禁 v2 对全部已注册角色执行只读环境绑定审计，不重新执行历史环境替换的像素迁移。
原 `EndfieldViewerEnvironmentCleanup.Run` 仍是明确的单角色迁移入口；其历史零差异证据独立保留。

## 未执行与未证明

### 后续角色数据层验证

伊冯的离线与 Unity 数据层检查通过：`TestResults/YvonneIntegration/formal-import.json`、
`scene-setup.json` 和 `render-check.json` 记录 19 个实际导入动作、模型 / 贴图审计、独立相机
下的 3 个动作渲染，以及挂件接口、326 个导出动作、5 个特效排除和明确的 MC1 / IK / Timeline
边界。她已注册为正式场景的 `materialPreviewOnly` actor；这些报告仍不构成完整 Feature 或
材质 parity 验收。

莱万汀的早期 widget-only 检查通过：`TestResults/LaevatainIntegration/widget-import.json` 记录
27 个 stage 文件、23 个动作、3 张贴图和独立 widget controller；它不代表当前本体状态。当前
正式证据是 `formal-import.json`、`scene-setup.json` 和 `render-check.json`，覆盖 build 锁定的 15 个源材质、
9 个渲染器、23 个动作和 3 个实际材质渲染。角色仍不宣称完整 HGRP Feature、角色特效、MC1、
IK / LookAt、Timeline 或 root motion。

- Inspector 的 OnGUI 绘制、完整焦点 / 鼠标路径及排版视觉尚未验收。
- Importer 发布前拒绝门禁仅静态审查，未故障注入；不保证发布开始后的中断事务回滚。
- 女管理员的 24 个动作仍来自历史 FBX，不能据赛希通过宣称女管原生动作已转换；赛希另有 24 个当前 build 原生 VFS 身体动作。
- 约定姿态检查不覆盖全部连续帧、全部角色、原 IK / LookAt / 状态机、表情或长时物理。
- 材质、后期、自由相机和整帧原游戏像素等价仍需各自证据，不能由此次集成通过推出。
