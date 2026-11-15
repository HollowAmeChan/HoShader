# 当前集成验收

状态快照：**2026-11-16（本机时间）**。独立 Viewer、固定贴图槽与文档整合的有效证据为
v8 Editor 集成及最终 v13 Build / Viewer / 渲染与 MC1 回归。
本页整理已有证据，**本次文档归档未重新运行 Unity 或重烘动作**。
历史失败、逐轮 hash、捕获问题诊断与完整日志索引见
[交付归档](Archive/2026-11/DeliveryValidation.md)，来源和迁移见
[来源归档](Archive/2026-11/ProvenanceAndStageAudit.md)。

## 环境与范围

唯一原工程：`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。
Unity `6000.3.15f1`；正式场景 `Assets/EndfieldPreview/EndministratorPreview.unity`；
最终 Player 使用工程保存的 D3D11，`graphicsApiOverride=false`。
CLI/API 验证串行运行，不操作桌面、不建立工程副本。
包职责和资源许可见 [Guide](Guide.md)。

## 当前有效证据

以下 JSON / 图像位于本地忽略工程，不随 UPM 分发；归档文档保留报告 hash 和轮次。

| 检查 | 已验证结果 | 证据 |
| --- | --- | --- |
| Editor 集成 v8 | 3 个官方 SceneTemplate 可创建；保存重开、missing scripts 0、render contract、环境和 Inspector 通过 | [Editor 报告](../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/editor-delivery-v8-succeeded.json) |
| Windows Build v13 | `Succeeded`；0 error / **5 warning** | [Build 报告](../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerDelivery/player-build-v13-succeeded.json) |
| Viewer v13 | `passed=true`；9 个按钮均单次回调；24 动作各 3 个约定姿态的状态 / 有限几何检查通过；viewport 与 reset 通过，`errors=[]` | [Viewer 报告](../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v13/viewer-validation.json) |
| 渲染 / MC1 v13 | 当前帧、当前相机 native 能力与 5 / 5 MC1 组及坐标适配通过；`runtimeErrors=[]` | [回归报告](../../Tests~/ZMD_viewer/UnityProject/TestResults/PlayerRegression-final-v13/player-validation.json) |
| 实际 UI 图像 v13 | 搜索文字 `uiteam` 可读，显示 4 / 24；完整界面已看图复核 | [界面](../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v13/viewer-interface.png) / [搜索](../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerPlayer-final-v13/viewer-search.png) |
| 场景来源清理 | 旧 MenuStage prefab 继承及两处 StudioReflection 绑定已清理；固定状态替换前后、保存重开 RGBAFloat 零差异 | [来源与舞台合同](Guide.md#当前舞台与原资源闭包) |

5 条 Build warning 涉及 pipeline 主对象名、MC1 旧 API 和潜在未初始化 Shader 变量；
零错误不能写作零 warning。默认 `editor-delivery.json`、`player-build.json` 会被覆盖，
上表引用各轮留存文件；历史报告内 UTC 日期、绝对路径不随文档整理改写。

## Inspector 与贴图中控

静态入口为 `python ZMD_URP/Tools~/texture_registry.py --check`。
2026-11-16 材质清理后结果：15 个 Character 固定槽、15 个 runtime 输入、39 个原资源，
`passed=true`、0 errors。它检查注册表 / Shader property / 直接消费者与生成表同步，
不运行 HLSL，也不代替完整 mip payload 校验。

本次还删除了 71 个历史适配参数及其 Properties/CBUFFER/近似消费者，保留有真实原生消费者的暗部底色、面部高光、虹膜与 Feature 输入。C# 已对 Unity 6000.3.15f1 安装目录的 263 个托管引用离线编译；展开后的生产 HLSL 在显式 D3D11/min16float 域下完成 40 组顶点/片元编译。该 CLI 检查不是 Unity Shader 导入/变体验收、GPU 回归或 Inspector 实际绘制验收；当前编辑器开启时未另启同工程副本。审核脚本已更新为 15 槽的 v2 合同，清理前冻结报告保留原样。

真实 Editor 审计源码为 `Tests~/Editor/EndfieldViewerInspectorAudit.cs`，
入口 `HoShader.ZMD.Viewer.Tests.Editor.EndfieldViewerInspectorAudit.Run`。
[清理前 Inspector 报告](../../Tests~/ZMD_viewer/UnityProject/TestResults/ViewerInspector/inspector-audit.json)
记录 `passed=true`、0 errors / 0 warnings；下表保留该次 22 槽快照的实际结果，不能作为当前 15 槽面板的新绘制验收：

| 范围 | 结果 |
| --- | --- |
| Registry / ShaderUtil | TextAsset 与磁盘一致；22 / 22 texture property 匹配；原资源和 runtime 身份在册 |
| 真实资源 | 58 个绑定逐项比较尺寸、格式、sRGB、mip；`sourceHeaderMismatches=0` |
| 材质保持 | 枚举 14 份材质，含 10 份主体材质；前后文件 hash 不变 |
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
& $shader -Action CheckPlayer -CaptureOutput (Join-Path $runRoot 'regression')
```

`InspectorAudit -Output` 当前控制日志前缀，JSON 仍写固定 `TestResults/ViewerInspector`，
故示例另复制快照。Build 也使用固定输出；每轮应同时留存日志、报告与对应源码身份。

完整 SceneTemplate / 保存重开 / 环境 / Inspector / Build 组合门禁可在同步验证源码后，
用下列入口替代单独 `BuildPlayer`；此入口本身会构建 Player：

```powershell
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.15f1/Editor/Unity.exe'
& $unity -batchmode -projectPath $project `
  -executeMethod HoShader.ZMD.Viewer.Tests.Editor.EndfieldViewerDeliveryChecks.Run `
  -logFile (Join-Path $runRoot 'editor-delivery.log')
```

如确需官方 SMAA 缓存修复，按[历史修复记录](Archive/2026-11/ProvenanceAndStageAudit.md#官方-smaa-源-shader-旧导入产物的定向修复)
在独立进程完成；构建进程只做 `VerifyCompleted`，不重复清理 Shader 数据。

## 未执行与未证明

- Inspector 的 OnGUI 绘制、完整焦点 / 鼠标路径及排版视觉尚未验收。
- Importer 发布前拒绝门禁仅静态审查，未故障注入；不保证发布开始后的中断事务回滚。
- 24 可播动作来自历史用户 FBX；当前 build 原生 VFS 动作在此 rig 上仍为 0 可播。
- 约定姿态检查不覆盖全部连续帧、全部角色、原 IK / LookAt / 状态机、表情或长时物理。
- 材质、后期、自由相机和整帧原游戏像素等价仍需各自证据，不能由此次集成通过推出。
