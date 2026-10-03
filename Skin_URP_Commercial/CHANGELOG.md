# 更新日志

本文件记录 `Skin URP` 的重要变更。

## [Unreleased]

### LUT 色带修正

- 去除每个色点间独立 smoothstep 造成的反复平段，改用保持单调和连续切线的三次插值，保留现有配色色点。
- 九张 PNG 升级为每通道 16-bit，并固定 RGBA64 导入。保持 256×64 尺寸、GUID、冷暖 Y 轴与原生 Gradient 界面。
- 显式管理高精度色表的 sRGB 解码与自定义普通 PNG 的硬件解码；材质导入同步隐藏编码状态。
- Gamma/Linear 连续渐变读回的最长同色区间降到约 2 像素；三条 URP 路径及 Windows D3D11 播放器回归通过。

### 细微配色预设

- 新增六张低饱和的固定 PNG：微红、柔金、冷灰、米棕、灰青、灰紫。保持阴影到亮部的自然变化，各自带冷暖 Y 轴。
- 原三套色点与 GUID 保留；色表下拉菜单改为按目录数量生成，自定义仍位于末项并清空第二层 LUT。
- 添加九套色表、18 个材质球的同灯光对照场景；尺寸、导入、冷暖方向、像素边界和实际 GPU 渲染检查通过。

### Rim 与 RimShade

- 参考 lilToon 的视角边缘、方向背光和乘法暗边，独立实现标准 URP Rim/RimShade；两个本地片元编译开关默认关闭。
- Rim 支持像素主/附加灯、阴影、方向/背光、肤色混合和遮罩；RimShade 只影响 diffuse，高光与 Rim 保持独立。
- 接入可选艺术薄度权重，默认无厚度来源；添加简洁面板、分项调试和四种开关组合的对照场景。
- 修复导入线程中的 ShaderGUI 校验尝试创建材质子资源的问题，资源归属留给主编辑器延迟处理。
- 三条标准 URP 路径通过四种组合、遮罩、无厚度、方向/背光、阴影、多灯及极值检查。
- Windows x64 / D3D11 播放器验证四种变体的分项输出与有限浮点颜色，构建未错误剥离边缘效果。

### 厚度预留

- 保留内部厚度输入接口，区分有效性、艺术薄度和米值；默认不采样、不产生新光照。
- 按用户决定不新增独立透射面板，后续由 Rim/RimShade 或独立 Shader 适配消费。

### 高光与油脂

- 采用共享非金属反射率的 GGX 双瓣加权混合，直接主/附加光与反射探针保持同一套参数。
- 增加光滑度图、油脂遮罩、油脂量/锐度、高光强度及几何高光抗锯齿，界面保持简洁。
- 增加直接/间接高光、油脂与两瓣粗糙度调试，以及双瓣对照场景。
- 三条 URP 路径的瓣权重、遮罩、阴影、多灯和反射 mip 检查通过；人物模型使用本地独立验证工程。

### 阴影模块修订

- 第一层改用 Unity 原生 Gradient 渐变编辑器，保留用户端点；修正自定义模式无法切换，切换后清空第二层且不自动回填。

- 两级 LUT 合并到同一阴影界面，移除展开的灰度纹理预览、独立曲线资源流程和长说明。
- 曲线数据与 255×1 纹理改为 .mat 子资源，材质复制后独立；资源引用按需显示。
- 第二层改为自然/柔和/风格化三张固定 PNG，Y 轴选择冷暖配色，暗端不死黑，亮端不纯白。
- 移除扣除暗端色和阴影 diffuse 硬归零的旧处理；保持灯光驱动的彩色阴影。

### 新增

- 实现两级皮肤明暗：持久化的 255×1 曲线 LUT 和自有预制 256×64 二维响应；接收阴影/AO 图参与第一级输入。
- 材质面板内置曲线编辑、独立副本、线性/柔和/三段近似预设、灰度预览及分项调试。支持共享资产、Undo/Redo 和纹理子资产持久化。
- 接入标准 URP 单 Pass 多灯、Forward+ 附加方向光、分开的直接 diffuse/specular 与 GI/反射探针，以及原生 SSAO 输入。
- 使用 UniversalForwardOnly / DepthNormalsOnly；DepthNormals 写入基础法线贴图；所有材质属性保持固定 CBUFFER 布局。
- 添加只使用 Unity 基本几何体和自有材质的对照场景生成菜单，以及可复制到独立工程的资产/渲染/播放器验证源。

### 验证

- Unity 6000.3.15f1 / 标准 URP 17.3.0：Forward、Forward+、Deferred 的真实 GPU 渲染检查通过，包括曲线、AO 推影、接收阴影、附加灯和无源发光检查。
- 曲线端点/单调性、Undo/Redo、重导入后的纹理引用与数据通过；Shader 编译与面板绑定通过，20 个非纹理材质属性全部位于 UnityPerMaterial。
- Windows x64 开发播放器构建与 D3D11 实际离屏渲染通过，材质引用的 255×1 / 256×64 LUT 均随构建加载。
- GPU/商品外观、移动/XR、APV 和完整皮肤组分仍需后续验证；测试基本几何体不代表人物皮肤质量验收。

### 计划

- 实现正式的皮肤光照模型：次表面散射/透射、多层高光、菲涅尔边缘响应与细节法线。
- 补充预设目录 `Presets/` 与示例目录 `Samples~/`，并在 `package.json` 中登记示例。

## [0.1.0] - 2026-10-01

### 新增

- 从零初始化 `com.hoshader.skin-urp` UPM 包，最低目标版本为 Unity `6000.3`，依赖 Universal Render Pipeline `17.3.0`。
- 添加 `Runtime/Shaders/SkinUrp.shader` 与 `Runtime/Shaders/skin_urp_core.hlsl`，提供 `HoShader/Skin/URP/Skin` 入口。
- Shader 当前为最小可用 URP 光照占位实现：基础贴图、基础颜色、法线贴图、遮蔽贴图、光滑度、Alpha 裁剪，以及一个演示编译开关约定的边缘光组分 `_SKIN_RIM`。
- 包含 `ForwardLit`、`ShadowCaster`、`DepthOnly`、`DepthNormals`、`Meta` 五个 Pass，支持 SRP Batcher、GPU Instancing、光照贴图、阴影与雾。
- 添加 Editor 程序集 `HoShader.SkinURP.Editor`、材质面板入口 `SkinUrpShaderGUI`、面板底座 `HoShaderSkinGUI` 与中英词条 `HoShaderSkinLanguage`。
- 面板沿用 HoShader 现有视觉约定：顶部标题栏（中/EN 切换）、分组标题栏、组标题左侧编译开关。

### 说明

- 编辑器类型统一放在 `HoShader.SkinURP.Editor` 命名空间，且不与 `Gem_BIRP` 的 `HoShader.Editor.HoShaderGUI` / `HoShaderLanguage` 重名，保证两个包可以同时安装在同一工程。
- 尚未提供 `Presets/` 和 `Samples~/`；添加预设或示例时再建立对应目录，并把示例登记进 `package.json` 的 `samples` 字段。

### 验证

- 在本机 Unity `6000.3.15f1` + URP `17.3.0` 的本地回归工程 `_Release/_UnityTest/SkinURPValidation` 中，以 `file:` 方式引用本包完成导入。
- 包解析、依赖声明、编辑器程序集编译、Shader 导入与材质面板绑定全部通过：Shader 无编译错误、无警告，`CustomEditor` 正确绑定到 `SkinUrpShaderGUI`。
- 增加 SRP Batcher 契约检查：`Properties` 中的 10 个非纹理属性全部位于 `UnityPerMaterial`，3 个纹理属性均不在其中。
- 验证中还发现并修复了 Shader 缺少 `CustomEditor` 指令的问题；缺失时材质面板不会被绑定，编辑器代码等于失效。

---

# Changelog (English)

This section is the English counterpart of the Chinese change history above. It records the important changes to `Skin URP`.

## [Unreleased]

### LUT banding

- Replace per-segment smoothstep flats with shape-preserving cubic interpolation and continuous tangents, retaining the authored color stops.
- Upgrade nine fixed PNGs to RGB16/RGBA64 without changing dimensions, GUIDs or the Gradient UI.
- Manage high-precision palette sRGB decoding explicitly; retain hardware decoding for ordinary custom PNGs and migrate imported material state.
- Gamma/Linear GPU ramps reduce the longest constant run to about two output pixels. Three URP paths and the Windows D3D11 player pass regression checks.

### Subtle skin palettes

- Six fixed low-chroma PNGs: Rose, Golden, Pearl, Beige, Sage and Mauve, each with cool/warm Y endpoints.
- Preserve the original three palettes' color stops/GUIDs. Generate the palette dropdown from the catalog and keep Custom as its last entry.
- Add an 18-sphere comparison under identical lighting. PNG/import contracts, Y orientation, bounded pixels and GPU rendering pass.

### Rim and RimShade

- Independent stock URP view/directional rim and multiplicative diffuse shade, informed by lilToon's controls. Two local fragment compile toggles, both off by default.
- Per-pixel main/additional lights, shadow/directional/backlit controls, masks and optional artistic thinness; compact inspector, debug views and a four-state comparison scene.
- Defer material subasset creation to the main editor rather than ShaderGUI validation in import workers.
- Forward, Forward+ and Deferred pass four-state composition, mask, absent-thickness, direction/backlight, shadow, multi-light and boundary checks.
- Windows x64 / D3D11 player checks confirm all four variants' component outputs and finite floating-point colors.

### Specular and oil

- Weighted dielectric GGX lobes with consistent direct-light/probe parameters.
- Smoothness/oil masks, lobe weight/sharpness, strength and geometric specular filtering; compact inspector.
- Direct/indirect specular, oil and roughness debug views plus a comparison scene.
- Three URP paths pass lobe-weight, mask, shadow, multi-light and reflection-mip checks. Character references remain in the local validation project.

### Shadow module revision

- Use Unity's native Gradient editor for the first lookup, preserving authored endpoints. Custom mode clears the second lookup and survives validation/reimport without preset rebinding.

- Unified both lookups in a compact Shadows panel. Removed expanded generated-texture previews and standalone curve authoring.
- Curve data and baked texture are .mat subassets with independent duplicated-material ownership; resource references are opt-in.
- Three fixed PNG palettes replace the generated response asset. Y blends cool/warm colors, with colored shadow/highlight endpoints.
- Removed dark-endpoint subtraction and hard-zero shadow diffuse; shadow colors remain driven by scene lighting.

### Added

- Two-stage artistic skin diffuse: persistent 255×1 shadow curves and our own bundled 256×64 response LUT. Received shadows and AO influence the grade before lookup.
- Inline curve editing, independent copies, presets, grayscale previews and debug views; shared assets, Undo/Redo and baked texture persistence.
- Standard URP per-pixel light loops, clustered additional directional lights, separate diffuse/specular/GI/probe contributions, and native SSAO inputs.
- UniversalForwardOnly and DepthNormalsOnly; normal-map-aware depth normals and fixed material CBUFFER layout.
- Primitive-only comparison scene generator and reproducible asset/render/player validation sources.

### Validation

- Unity 6000.3.15f1 / stock URP 17.3.0: actual GPU render checks pass for Forward, Forward+ and Deferred, including curve mapping, AO, received shadows, additional lights and no-light behavior.
- Curve bounds/monotonicity, Undo/Redo, reimported data/references, shader compilation and inspector binding pass. All 20 non-texture material properties are in UnityPerMaterial.
- Windows x64 development build and actual D3D11 player rendering pass; both LUT assets survive the build.
- Primitive tests do not constitute final character-skin quality or mobile/XR/APV validation.

### Planned

- Implement the real skin shading model: subsurface scattering/transmission, a multi-lobe specular response, a Fresnel rim response, and detail normals.
- Add the `Presets/` and `Samples~/` directories and register samples in `package.json`.

## [0.1.0] - 2026-10-01

### Added

- Initialized the `com.hoshader.skin-urp` UPM package from scratch, targeting a minimum of Unity `6000.3` and depending on Universal Render Pipeline `17.3.0`.
- Added `Runtime/Shaders/SkinUrp.shader` and `Runtime/Shaders/skin_urp_core.hlsl`, providing the `HoShader/Skin/URP/Skin` entry point.
- The Shader is currently a minimal working URP lit placeholder: base map, base color, normal map, occlusion map, smoothness, alpha clipping, and one Rim component (`_SKIN_RIM`) that demonstrates the compile-switch convention.
- Includes the `ForwardLit`, `ShadowCaster`, `DepthOnly`, `DepthNormals`, and `Meta` passes, with SRP Batcher, GPU instancing, lightmaps, shadows, and fog support.
- Added the `HoShader.SkinURP.Editor` assembly, the `SkinUrpShaderGUI` material panel entry, the `HoShaderSkinGUI` panel base, and the `HoShaderSkinLanguage` bilingual catalog.
- The panel follows the existing HoShader visual conventions: header bar with a Chinese/English switch, grouped section headers, and a compile toggle at the left of each section header.

### Notes

- Editor types live in the `HoShader.SkinURP.Editor` namespace and deliberately avoid the names `HoShader.Editor.HoShaderGUI` and `HoShader.Editor.HoShaderLanguage` used by `Gem_BIRP`, so both packages can be installed in one project.
- `Presets/` and `Samples~/` are not provided yet. Create them when presets or samples exist, and register samples in the `samples` field of `package.json`.

### Validation

- Imported this package as a `file:` reference into the local regression project `_Release/_UnityTest/SkinURPValidation` on Unity `6000.3.15f1` with URP `17.3.0`.
- Package resolution, dependency declaration, editor assembly compilation, Shader import, and material panel binding all pass: the Shader reports no compile errors and no warnings, and `CustomEditor` binds to `SkinUrpShaderGUI`.
- Added an SRP Batcher contract check: all 10 non-texture properties in `Properties` sit in `UnityPerMaterial`, and none of the 3 texture properties do.
- Validation also caught and fixed a missing `CustomEditor` directive. Without it the material panel is never bound and the editor code is effectively dead.
