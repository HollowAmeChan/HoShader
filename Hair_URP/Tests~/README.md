# Hair URP 编译基准

## 组分开关回归

将 `HairComponentToggleChecks.cs` 复制到安装了本地 Hair、Ho URP 和 LWGUI 的私有 `D:/Temp/` 验证项目的 `Assets/Editor`。设置 `HO_HAIR_COMPONENT_TOGGLE_REPORT` 为 Assets 外尚不存在的绝对 JSON 路径，调用 `HairComponentToggleChecks.Run`，保留 D3D12 图形设备。

夹具验证七个开关的默认值兼容、五个实际 LWGUI MainDrawer 的可见 checkbox／默认折叠／无 keyword 配置，以及环境照明、双瓣高光、MatCap Add/Multiply、Rim、AO 压暗、Ho Rim 的真实像素。关闭结果与原有零强度路径对照，开启必须有正向贡献，关闭不改已创作强度。AO 压暗关闭时，烘焙 AO 仍可独立推动三段阴影。

描边覆盖普通相机、直接颜色 Pass 与双附件 Ho Pass：不透明／透明覆盖均检查材质开关、MaterialPropertyBlock 覆盖、运行时重新启用和零宽参考，不通过重新同步 Utility 或关闭 Shader pass 伪造成功。Ho Rim 使用一份有明确身份分组和方向的最小生产者 buffer，正向像素对照确保开关测试不是空路径。

此入口仅允许私有项目，创建的材质、灯光、网格与 GPU 资源均为临时对象，不保存资产或场景；不在生产工程运行。源码和独立 C# 编译通过不代表 GPU 已通过，以实际 Unity JSON 为准。

2026-11-26 实测：Unity 6000.3.15f1／D3D12，605 项断言通过；七条功能路径关闭后均与零强度参考一致，普通相机与不透明／透明 Ho 描边的运行时、MPB 开关均通过。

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

## 不透明与裁切的历史预览基线

此节的同材质关键字对照使用 HoShader `a6a1699` 及同期支持预览的 HoURP、Extensions。请从该版本复制夹具到隔离工程。

`HoHairScreenPreviewProbe.Run` 在运行时用真实 Ho Shadows Renderer Feature 和原生硬方向灯检查不透明、裁切孔、缺少屏幕产品，以及关闭预览后的原生裁切阴影。它也用 `ShaderData.Pass.CompileVariant` 检查 Windows D3D 片元的实际资源。预览不透明和裁切应读 `HoShadows` 屏幕纹理。此基准中的无资格普通透明和 Weighted OIT 使用原生 atlas。新材质的预览关键字保持关闭，显式预览时 Cast Scope 默认 Full。

在安装当前 Hair_URP、HoURP 17.3 和 Extensions 的独立 Linear 工程中，将 `Editor/HoHairScreenPreviewProbe.cs` 复制到 `Assets/Editor`。每次使用新的输出目录。

```powershell
$env:HO_HAIR_SCREEN_OUTPUT = 'D:/Temp/HoHairScreenPreviewP5/repro-d3d11'
New-Item -ItemType Directory -Path $env:HO_HAIR_SCREEN_OUTPUT | Out-Null
unity run $project --editor-version 6000.3.15f1 --timeout 360 --no-tail --no-accelerator `
  --log-file "$env:HO_HAIR_SCREEN_OUTPUT/unity.log" -- `
  -force-d3d11 --burst-disable-compilation -executeMethod HoHairScreenPreviewProbe.Run
```

通过时 `hair-screen-preview.json` 的 `passed` 为 `true`，输出包含各片元的 DXBC 和每个相机样本的 EXR。2026-11-27 在 RTX 4060／D3D11 验证了 7 个片元组合和 5 个相机样本。代表性旧变体使用 15 个 sampler，预览不透明、裁切和 Forward+ 裁切使用 14 个，主光与逐灯 atlas 的直接绑定由 2 个减到 0。实测是单采样正交相机和主方向光，记录早于 Cast Scope 的序列化默认值改为 Full。

## 透明屏幕阴影

HoURP 的屏幕阴影 ABI 自动接入合格 Hair。材质必须为普通透明、关闭 Ho OIT 且 Stencil 比较为 Always。Inspector 验证会重新计算资格。脚本直接设置完队列、深度写入及 Stencil 后可调用 `HairMaterialUtility.SyncScreenShadowSurface`。

- 队列 `2501–5000` 的合格 Hair 与 Eye 在标准透明阶段共用两层容量。
- 队列 `0–2500` 的合格 Hair 必须关闭深度写入。Early Transparent Shadows 独立启用，在 Forward 或 Forward+ 且关闭 Depth Priming 的受支持相机中使用仅供不透明绘制阶段读取的两层数据。Hair 保留原有队列、混合和深度写入状态。

两个阶段按覆盖有效性、完整 owner 和设备深度匹配。没有 Ho 组的普通透明材质按深度接收原生灯光的屏幕阴影，渲染器身份保持原值。标准 URP、Ho OIT 和无资格普通透明保留原生阴影。合格材质缺少屏幕产物时使用中性实时可见度，并保留烘焙阴影。

在独立 Linear Unity 6000.3.15f1 工程中安装当前 Hair_URP、Skin_URP、HoURP 和 Extensions。将 `ScreenShadowPreview/HairTransparentScreenShadowSmoke.cs` 复制到 `Assets/Editor` 后运行。

```powershell
$env:HO_HAIR_STANDARD_TRANSPARENT_OUTPUT = 'D:/Temp/HoHairScreenPreviewP5/repro-transparent-d3d11'
New-Item -ItemType Directory -Path $env:HO_HAIR_STANDARD_TRANSPARENT_OUTPUT | Out-Null
unity run $project --editor-version 6000.3.15f1 --timeout 280 --no-tail --no-accelerator `
  --log-file "$env:HO_HAIR_STANDARD_TRANSPARENT_OUTPUT/unity.log" -- `
  -force-d3d11 --burst-disable-compilation -executeMethod HairTransparentScreenShadowSmoke.Run
```

夹具在首次提交相机前给临时 Hair 材质设置接收强度 1，连续提交三次相机，中间没有材质写入。它验证早、晚队列共享像素和 owner 时各自匹配接收面、无组的标准透明 Hair、`opaqueLayerMask` 排除的物件、关闭早阶段后的下一帧、Eye 同相机接收，以及无阴影时与原生分支的整帧混合对照。编译检查核对两阶段实际绑定，验证合格变体只绑定本阶段的分层产品。通过时日志包含 `HO_HAIR_TRANSPARENT_PREVIEW_OK`，输出 `report.json` 和线性 EXR。夹具使用原生硬方向灯、全视口、单采样正交 Base Camera 和默认 stencil。

登记 owner 的 RTX 4060／D3D11 基线覆盖 12 个相机样本。早、晚 Hair 共用同像素和 owner 时可独立失去匹配。停用早阶段后，下一次相机提交仍保留标准 Hair 和 Eye 阴影。关闭 Hair 阴影后，原生与预览的整帧 RGB 最大差为 0。

## 物体描边与 Stencil

复制 `Editor/HairOutlineCompatibilityChecks.cs` 到私有标准 URP 工程，以 `-executeMethod HairOutlineCompatibilityChecks.Run` 在 D3D11 或 D3D12 运行。夹具自行建立相机与目标，验证物体宽度、近距因子、顶点／GD 修正和安全回退、可见／Ho 壳覆盖一致，以及真实 DepthOnly 写入、Forward／Geometry 比较与独立 Outline Stencil。结果与未决项见 [兼容记录](../Documentation~/OutlineCompatibility.md)。
