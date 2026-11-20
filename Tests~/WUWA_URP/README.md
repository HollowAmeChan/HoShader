# WUWA URP Unity 预览工程

正式交互场景为 `Assets/WuwaPreview/Scenes/SuomingViewer.unity`。
从 `D:\WUWA_unpack` 双击 `open_wuwa_viewer.bat` 打开唯一工程与场景，进入 Play 使用。
完整操作、复建和当前边界见 `D:\WUWA_unpack\docs\Viewer.md`。
Viewer 交付与调试以本 Unity 工程为准，无需构建独立程序。

正式包：`../../WUWA_URP`。唯一 Unity 工程：`UnityProject`。
该工程位于带 `~` 的测试根目录内，并在 UPM 根目录之外。

初始基线为 Unity `6000.3.15f1` / 官方 URP `17.3.0`。
`ProjectTemplate~` 保存可提交的最小工程清单；忽略的
`UnityProject` 已创建并实际启动，官方 URP 已解析。

锁暝主模型、82 张纹理与 21 条站立/UI 动作已接入本地验证工程。
FBX 会在 Unity 中拆分顶点且独立动作根路径不同；构建流程已使用 canonical mesh
与精确曲线重映射修复，验收以最新 `import-render-report.json` 为准。
编辑器构建脚本为 `Editor/WuwaSuomingPreview.cs`。
`Build` 保留为可复建的输入诊断入口，生成
`Assets/WuwaPreview/Scenes/SuomingInputs.unity`；它不是交互 Viewer 的验收入口。
当前是资产/表面输入诊断阶段，最终光照、阴影、描边和整帧合成还原另行验收。
每次运行的实际模型统计、动画绑定和画面回执保存在
`D:\WUWA_unpack\work\unity-validation`；失败文件不代表后续运行通过。

相对本地包路径以工程的 `Packages` 目录为基准：

```json
{
  "dependencies": {
    "com.hoshader.wuwa-urp": "file:../../../../WUWA_URP",
    "com.unity.render-pipelines.universal": "17.3.0",
    "com.unity.modules.animation": "1.0.0"
  }
}
```

工程没有自定义 registry 或 fork URL。实际解析后再次核对使用官方 URP，
不要直接复用终末地工程的 PackageCache、Renderer、材质或项目设置。

2026-11-20 已实际建立 `Assets/WuwaPreview/Scenes/SuomingInputs.unity`，
使用官方 URP 17.3.0（BuiltIn）并通过 D3D11 输入诊断渲染。
原始 FBX 的拆点保留为审核证据；诊断场景使用从 PSKX 构建的
77,701 点 canonical mesh、343 骨、161 morph、4 UV 和原始顶点色/切线。
21 个站立/UI 动作绑定检查无缺失；默认 Stand1 controller 已在真实 Play Mode
推进并验证第 72 帧 `E_Close=100`。报告在本机
`D:\WUWA_unpack\work\unity-validation`，不属于 UPM 分发内容。

诊断入口可在 Unity 菜单 `HoShader > WUWA > Build Suoming Input Preview` 调用。
批处理复建与已保存场景的真实 Play Mode 验证分别为：

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe' `
  -batchmode -force-d3d11 -projectPath '<本目录>\UnityProject' `
  -executeMethod WuwaSuomingPreview.Build -logFile '<独立日志路径>'

& 'C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe' `
  -batchmode -force-d3d11 -projectPath '<本目录>\UnityProject' `
  -executeMethod WuwaSuomingPreview.ValidateSavedAnimator -logFile '<独立日志路径>'
```

运行前关闭这一份工程的编辑器。脚本在 batch 结束时自行退出，
不要给需要进入 Play Mode 的验证命令添加 `-quit`。
`AuditBridge` 与 `AuditVertexSplit` 保留为原始 FBX 层级/拆点问题的定向复核入口；
常规使用不需要重复执行它们。

当前成功记录是输入诊断及默认 Animator 播放：
`import-render-report.json`、`saved-animator-validation.json` 和
`canonical-preview-summary.json`。两张已验证诊断图为 `suoming-inputs.png`、
`suoming-body-normal.png`，保存后的诊断场景为 basecolor 模式。
Unity 当前从 PNG 基 mip 生成后续 mip，尚未证明与原游戏整条 mip 链逐位一致。

交互 Viewer 通过 `WuwaViewerSetup.BuildViewer` 入口保存为
`Assets/WuwaPreview/Scenes/SuomingViewer.unity`。
该场景同时生成并保存 `Environment/SkySphere`、`Environment/MilkyWay` 和
`Environment/Floor` 三个原始角色预览台网格；环境导入器会在本机从
`D:\WUWA_unpack\extracted\3.8.0-resource3.8.12\environment` 读取来源并写入忽略的
`Assets/WuwaPreview/Geometry/Environment`。
它的 UI、相机和运行验收单独记录在 `D:\WUWA_unpack\work\viewer-validation`；
上述输入诊断报告不扩大为新功能的验收。打开工程后直接进入 Play Mode 调试。

本地游戏模型、贴图、动作、Unity 生成数据、对照图与历史 Player 全部留在忽略的
`UnityProject`，可复用的检查脚本后续单独保存到本目录并按需放行 Git。
