# Skin URP 编译 benchmark

把 [SkinShaderCompileBenchmark.cs](SkinShaderCompileBenchmark.cs) 复制到装有目标包的隔离 Unity 工程 `Assets/Editor`。用与目标一致的 Renderer 和图形 API，以 batch mode 运行。以下示例从 Unity CLI 启动 D3D11，D3D12 改用 `-force-d3d12` 和独立输出文件。

```powershell
unity run 'D:/Temp/HoSkinCompileBench' --editor-version 6000.3.15f1 --timeout 140 --no-tail -- `
  -force-d3d11 --burst-disable-compilation -executeMethod SkinShaderCompileBenchmark.Run `
  -skinBenchmarkCases 'UniversalForwardOnly,UniversalForwardOnly=_MAIN_LIGHT_SHADOWS,UniversalForwardOnly=_SKIN_FACE_SDF,ShadowCaster,DepthOnly,DepthNormalsOnly' `
  -skinBenchmarkOutput 'D:/Temp/HoSkinCompileBench/d3d11.json'
```

`-skinBenchmarkShader` 省略时默认 `Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/Skin.shader`。测眼部时将文件名换成 `Eye.shader`。`-skinBenchmarkCases` 默认测四个 URP 基础 Pass。每项使用 ShaderLab 的 `LightMode`，用 `=` 指定关键字，多关键字用 `+` 连接。可添加 `UniversalForwardOnly=_MAIN_LIGHT_SHADOWS+_HO_GD_TENSION`，或用 `SRPDefaultUnlit=_HO_GD_OUTLINE,HoGeometryBufferOutlineNormalDepth=_HO_GD_OUTLINE` 测描边变体。工具会检查关键字是否确实存在于目标 Pass，失败时记录错误并让 batch 退出失败。输出目录须已存在。

## 比较同一版本的两次改动

1. 记录同一项目配置、Unity 版本、图形 API、硬件与样本矩阵。两组分别从独立工程缓存起，确保加速器设置一致。需要测一次 HLSL 修改的成本时，在隔离工程中应用实际改动并再运行。
2. 分别看 `reimportMs`、`firstRequestMs` 和三次 `warmRequestMs`。`compiledBeforeFirstRequest=true` 表示本次已有编译结果。该字段为 `false` 时，首次请求仍可能命中 Unity 的磁盘缓存。每组跑三轮后比较中位数，报告 `dependencyHash` 作为输入标识。
3. 至少比较基础矩阵、Face 变体以及 Ho Tension 开关。在 Ho Pass 加入后，按实际 `LightMode` 增加样本。逐 Pass 的完整变体数量与剥离结果从同配置的 Player 构建日志读取。这个工具计时范围是单个 Shader 强制导入与显式请求的样本，Unity 启动、UPM 解析和玩家构建用时单独计量。

[同步编译请求](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ShaderUtil.CompilePass.html) · [查询 Pass 变体状态](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ShaderUtil.IsPassCompiled.html)

## GPU 回归入口

把对应的 `.cs` 复制到隔离工程 `Assets/Editor`。运行描边检查时一并复制 `SkinHoBufferReadback.cs`。将上面的 `-executeMethod` 改为对应入口并去掉 benchmark 专用参数。

| 入口 | 环境与覆盖 |
| --- | --- |
| `SkinMigrationSurfaceChecks.Run` | Linear 标准 URP。复制此脚本、`SkinHoBufferReadback.cs` 和 `SkinMigrationDepthProbe.shader`。真实 RendererList 检查 Skin 独立 R 裁切在所有相关 Pass/倒壳中的一致性、ShadowCaster 原生深度、光滑度贴图标量与独立 ST、Skin/Eye 自发光 RGBA 权重和主色影响、Forward/Ho Surface/Capture 数值，以及默认值与公开同步入口。 |
| `SkinStencilChecks.Run` | 复制此脚本与 `SkinStencilProbe.shader`。使用真实 RendererList 与 D24S8 附件验证 Skin/Eye 原生 Pass 的模板写入/排除、Hiro 42→Invert213 合成、Alue51，以及比较、读写掩码、Fail/ZFail。 |
| `SkinMaterialChecks.Run` | 标准 URP。检查 Ramp 导入、原生／三段切换后的 SDF 关键字、Tension、Ho Main／Full 模式与多材质 Undo/Redo。 |
| `SkinFaceRenderChecks.Run` | 标准 URP。读回原生与三段的几何／SDF 响应，以及左右镜像、头部旋转、RGB 通道语义、第三段颜色和几何回退。 |
| `SkinHoBufferReadback.Run` | 标准 URP 的真实 RendererList 与受控资源。读回几何、身份、表面 MRT、薄度、Profile、张力槽和缺资源回退。 |
| `SkinHoFeatureChecks.Run` | HoURP 与 `lilToon-URP-Extensions`。实际 GeometryData、Ho 缓冲与 SSS Feature，从蒙皮顶点到相机颜色进行读回。 |
| `SkinOutlineChecks.Run` | 标准 URP。读回可见倒壳和 Ho AOV，检查像素／米制宽度、owner、语义及 GeometryData 有效数据与回退。 |
| `EyeRenderChecks.Run` | Linear 标准 URP。检查三种表面模式、覆盖与 AO 分离、预乘混合和透明深度写入。定向编译 Forward 和 Ho Capture 的透明＋屏幕阴影组合。通过 RendererList 读回 Ho Eye／Face 捕获的颜色、辅助 MRT 和私有深度。另检查 A2C 的材质状态。 |

## 2026-11-25 验收记录

Unity 6000.3.15f1、RTX 4060，标准 URP 与 HoURP 使用相同的 Skin 依赖哈希 `eed38f7f74a4882925eb892b89501b13`。每个 D3D11 工程通过 19 个编译案例，每个 D3D12 工程通过 18 个案例。逐样本 `HoSurfaceCorrelatedV1` 随现有 Ho 路径在 D3D11 编译。标准 URP 两个 API 通过 RendererList 缓冲读回，并分别通过 Ho 阴影及 AO 的 45 项受控相机对照。HoURP 两个 API 通过原生 Tension 与 SSS 相机读回。Windows D3D11 的标准 URP Player 通过 Face 明暗换边与回退，构建保留一个 Forward 顶点变体和四个片元变体。

同组记录中的基础 Forward 首次请求为 1.6–3.3 ms，强制重导入为 307–394 ms。可选的 `UniversalForwardOnly=_SKIN_HO_CAST_SHADOWS` 在两个 D3D11 工程的首次请求为 55.9 和 58.5 秒，后续 D3D12 请求可能复用了磁盘缓存。把 `Forward+` 与 Ho 阴影组合单独计时，使用相同缓存策略，并保留各样本的编译前状态。

标准 URP D3D11 工程同装了 Commercial 包。渲染后 Unity 报告标准 Skin SubShader 的 SRP Batcher 兼容，两个材质入口可分别解析。脸部使用逐 Renderer 的 Material Property Block，脸部实例的批处理由实际 Renderer 状态决定。

## 2026-11-26 定向回归

Unity 6000.3.15f1、RTX 4060、D3D11。标准 URP 验证 Eye 三种表面模式、透明深度及 Ho Eye／Face 捕获，读回 Skin 倒壳和描边 AOV，并通过 45 组阴影、12 组 AO 相机对照。HoURP 通过原生 Tension、SSS 相机读回。小 benchmark 编译了 Eye 的 8 个 Pass 与 Skin 的 5 个描边样本，包含 GeometryData、Tension 和组合关键字。


## 2026-11-26 实际材质入口补齐

Unity 6000.3.15f1、RTX 4060、Linear 标准 URP、无 lilToon 依赖的隔离工程。新 `SkinMigrationSurfaceChecks` 在 D3D11 通过 216 项检查，在 D3D12 通过 214 项检查（D3D11 专用 correlated pass 不在 D3D12 编译）。覆盖独立 R 裁切及原生 ShadowCaster 深度、各 Ho 通道与倒壳、光滑度图倍率/移除/独立 ST，以及 Skin/Eye 自发光 RGBA 权重、动态主色影响、独立 ST、Forward/Surface/Capture 一致性。D3D11 另通过原有材质默认/Undo、Eye 透明与捕获、Skin 描边检查，并编译五组裁切叠加 Tension/Face/Ho 阴影/Forward+ 的相关变体。

D3D12 的原有 Eye 透明及 Forward 检查通过，但旧 `EyeRenderChecks` 在“不匹配标签时辅助捕获目标应清零”断言读到前次 Eye 辅助值。将 Eye 四个 Shader 文件恢复至基线 `4e2f0a8` 后独立复测得到相同失败，因此这不是本次发光/裁切改动引入的回归；该既存 D3D12 MRT 清理路径仍需独立定位。不得把该整套 D3D12 捕获检查报告为通过。

## 专用材质 MotionVectors 回归

将 `SpecializedMotionChecks.cs` 与 `SpecializedMotionProbes.shader` 复制到安装 Skin（含 Eye）、Commercial、Fur、Effect URP 的私有 `D:/Temp/` 工程 `Assets/Editor`。设置 `HO_SPECIALIZED_MOTION_REPORT` 为 Assets 外尚不存在的绝对 JSON 路径，通过 Unity CLI 的 `-executeMethod SpecializedMotionChecks.Run` 运行，保留 D3D11 或 D3D12 图形设备。

使用实际 RendererList 验证各材质 MotionVectors 的静止零值、受控前帧相机运动、独立覆盖裁切和 Eye／Effect 透明排除；Fur 额外在根网格轮廓之外验证真实毛壳输出，并用关闭毛壳作负向对照。测试 Shader 直接包含产品 Motion 头，仅替换前后帧相机矩阵和引擎旧顶点流选择，用 GPU 检查 TEXCOORD4 的启用／停用及 Fur 前帧壳方向旋转。夹具不保存材质或场景。

2026-11-26 实测：Unity 6000.3.15f1／D3D12，统一夹具通过 56 项断言；五个实际材质的 RendererList、四个产品头的旧位置流、Fur 壳层独立覆盖和旧方向旋转均通过。Fur 针对固定形态参数；一般非刚性蒙皮的前帧平滑法线／切线由旧三角形帧近似，材质参数或贴图的运行时动画不含前帧历史。

旧 Ho 材质开关及 0.35 Cast floor 的测试已退役。当前 Main／Full、三段逐段接收、法线和中性关闭验证使用仓库 `Tests~/MaterialInspector/CastScopeChecks.cs` 与 `ThreeBandShadowChecks.cs`，AO 数学约定由 `MaterialMathChecks` 检查。
