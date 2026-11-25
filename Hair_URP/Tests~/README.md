# Hair URP 编译基准

使用 Unity 6000.3 和 URP 17.3 的独立验证项目，将 `Hair_URP` 作为本地 UPM 包导入。把 `Editor/HoHairShaderBenchmark.cs` 复制到该项目的 `Assets/Editor/`，关闭验证项目的 Editor，再从 PowerShell 运行。保留图形设备以便 Unity 编译当前 API 的 Shader 变体。

```powershell
unity run '<验证项目路径>' --editor-version 6000.3.15f1 --log-file '<日志路径>' -- `
  -force-d3d11 -executeMethod HoHairShaderBenchmark.Run -hoHairBenchmarkOutput '<JSON 路径>'
```

日志中的 `HO_HAIR_BENCHMARK_JSON` 记录完整结果。可以省略 `-hoHairBenchmarkOutput`。默认只测不透明，加 `-hoHairBenchmarkAlpha` 测裁切，加 `-hoHairBenchmarkTransparent` 测常规半透明及 `HoOIT`。比较 Hair 自身的迭代时，固定项目、Unity 版本、图形 API、目标平台与缓存条件，保留每次 JSON 的依赖哈希和设备信息。

基准显式导入并编译的目标只有包内 `Hair.shader`。`reimportMs` 是同步强制重新导入的墙钟时间。每行的 `firstRequestMs` 是某个 Pass 与指定 keyword 组合首次同步调用 `ShaderUtil.CompilePass` 的墙钟时间，`warmRequestMs` 是随后三次相同请求的耗时。`compiledBeforeFirstRequest` 和 `compiledAfterFirstRequest` 记录 Unity 当时报告的编译状态。首次请求也可能命中磁盘缓存或复用前一组变体的编译结果。`editorUptimeAtStartMs` 记录进入方法时的 Editor 启动时长，包含项目和 URP 初始化，可以用来区分启动开销与 Shader 单项耗时。

基准覆盖主光／附加灯光／Rim 的代表性组合，URP 深度、运动向量与 Meta，以及 Ho Geometry／Object／Surface、语义、轮廓和 OIT。逐 Pass 组合以脚本中的 `Variants` 为准。GPU 像素、Player 构建和帧渲染另行验证。

## 画面与材质复测

下面的夹具只在隔离验证项目运行。将所需的 C# 文件复制到 `Assets/Editor/`，用上面的命令替换 `-executeMethod`。建议附加 `--burst-disable-compilation`，使用带图形设备的 D3D11 或 D3D12。

| 方法 | 样本与验收 |
| --- | --- |
| `HairLightingSmoke.Run` | 相机读回阴影 Ramp、双瓣高光、AO、MatCap、普通 Rim 和附加照明。 |
| `HairPbrSmoke.Run` | 独立／打包等价、逐通道改动、UV 单独设置与切回。 |
| `HairSurfaceModeSmoke.Run` | 材质状态、旧裁切标志迁移、自定义队列、Undo／Redo 和保存重读。 |
| `HairOutlineCameraSmoke.Run` | 实际相机的发束倒壳像素宽度、零宽、零遮罩与裁切。预览图输出到验证项目的 `Temp/HairOutlineEvidence`。 |
| `HairAlphaForwardSmoke.Run` | GPU Forward 和 DepthOnly 的裁切、普通半透明及卡片内线。 |

验证 Windows Player 时，将 `Player/` 内的文件按目录复制到验证项目的 `Assets/`。执行 `HairPlayerBuild.Run`，再用 `-batchmode -force-d3d11` 或 `-batchmode -force-d3d12` 启动验证项目 `Temp/HairPlayer` 下的 Player。成功时日志包含 `HAIR_PLAYER_PIXELS_OK`。

[当前验证边界](../Documentation~/Validation.md)

## 物体描边与 Stencil

复制 `Editor/HairOutlineCompatibilityChecks.cs` 到私有标准 URP 工程，以 `-executeMethod HairOutlineCompatibilityChecks.Run` 在 D3D11 或 D3D12 运行。夹具自行建立相机与目标，验证物体宽度、近距因子、顶点／GD 修正和安全回退、可见／Ho 壳覆盖一致，以及真实 DepthOnly 写入、Forward／Geometry 比较与独立 Outline Stencil。结果与未决项见 [兼容记录](../Documentation~/OutlineCompatibility.md)。
