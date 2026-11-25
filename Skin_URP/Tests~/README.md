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
| `SkinMaterialChecks.Run` | 标准 URP。检查 Ramp 真实导入、Face／Tension／Ho 阴影开关与多材质 Undo/Redo。 |
| `SkinFaceRenderChecks.Run` | 标准 URP。读回 SDF 左右镜像、头部旋转、R/G 交换、B 漫反射方向和回退。 |
| `SkinHoBufferReadback.Run` | 标准 URP 的真实 RendererList 与受控资源。读回几何、身份、表面 MRT、薄度、Profile、张力槽和缺资源回退。 |
| `SkinHoShadowChecks.Run` | Linear 标准 URP 的 Forward 和 Forward+。检查灯光切片局部边界、非零 atlas 偏移、对象与灯光索引、强度和回退。 |
| `SkinHoFeatureChecks.Run` | HoURP 与 `lilToon-URP-Extensions`。实际 GeometryData、Ho 缓冲与 SSS Feature，从蒙皮顶点到相机颜色进行读回。 |
| `SkinOutlineChecks.Run` | 标准 URP。读回可见倒壳和 Ho AOV，检查像素／米制宽度、owner、语义及 GeometryData 有效数据与回退。 |
| `EyeRenderChecks.Run` | Linear 标准 URP。检查三种表面模式、覆盖与 AO 分离、预乘混合和透明深度写入。定向编译 Forward 和 Ho Capture 的透明＋屏幕阴影组合。通过 RendererList 读回 Ho Eye／Face 捕获的颜色、辅助 MRT 和私有深度。另检查 A2C 的材质状态。 |

## 2026-11-25 验收记录

Unity 6000.3.15f1、RTX 4060，标准 URP 与 HoURP 使用相同的 Skin 依赖哈希 `eed38f7f74a4882925eb892b89501b13`。每个 D3D11 工程通过 19 个编译案例，每个 D3D12 工程通过 18 个案例。逐样本 `HoSurfaceCorrelatedV1` 随现有 Ho 路径在 D3D11 编译。标准 URP 两个 API 通过 RendererList 缓冲读回，并分别通过 Ho 阴影及 AO 的 45 项受控相机对照。HoURP 两个 API 通过原生 Tension 与 SSS 相机读回。Windows D3D11 的标准 URP Player 通过 Face 明暗换边与回退，构建保留一个 Forward 顶点变体和四个片元变体。

同组记录中的基础 Forward 首次请求为 1.6–3.3 ms，强制重导入为 307–394 ms。可选的 `UniversalForwardOnly=_SKIN_HO_CAST_SHADOWS` 在两个 D3D11 工程的首次请求为 55.9 和 58.5 秒，后续 D3D12 请求可能复用了磁盘缓存。把 `Forward+` 与 Ho 阴影组合单独计时，使用相同缓存策略，并保留各样本的编译前状态。

标准 URP D3D11 工程同装了 Commercial 包。渲染后 Unity 报告标准 Skin SubShader 的 SRP Batcher 兼容，两个材质入口可分别解析。脸部使用逐 Renderer 的 Material Property Block，脸部实例的批处理由实际 Renderer 状态决定。

## 2026-11-26 定向回归

Unity 6000.3.15f1、RTX 4060、D3D11。标准 URP 验证 Eye 三种表面模式、透明深度及 Ho Eye／Face 捕获，读回 Skin 倒壳和描边 AOV，并通过 45 组阴影、12 组 AO 相机对照。HoURP 通过原生 Tension、SSS 相机读回。小 benchmark 编译了 Eye 的 8 个 Pass 与 Skin 的 5 个描边样本，包含 GeometryData、Tension 和组合关键字。
