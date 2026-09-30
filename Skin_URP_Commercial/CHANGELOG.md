# 更新日志

本文件记录 `Skin URP` 的重要变更。

## [Unreleased]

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
