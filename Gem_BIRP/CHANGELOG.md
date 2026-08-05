# 更新日志

本文件记录 `Gem BIRP` 的重要变更。

## [0.3.2] - 2026-08-05

### 修复

- 将共享 Shader 代码块改为与 BIRP Pass 配套的 `CGINCLUDE/ENDCG`，修复找不到顶点和片元入口函数的问题。
- 使用 BIRP 的屏幕空间阴影采样与反射探针采样宏，修复 D3D11 下的兼容层编译错误。
- 添加 `UnpackNormalScale` 到 BIRP `UnpackScaleNormal` 的兼容桥接。
- 显式初始化动态絮状密度，避免部分图形编译器报告潜在未初始化值。
- 统一 Shader 与源码文件的 LF 行尾，消除 Unity 的混合行尾警告。

## [0.3.1] - 2026-08-05

### 修复

- 修正 `HLSLINCLUDE` 被错误使用 `ENDCG` 结束的问题，恢复 ShaderLab 正常导入。
- 使用 Unity 2021.3.45f2 实际验证 Composite Shader，编译消息为 0。

## [0.3.0] - 2026-08-05

### 新增

- 添加独立的中文 Composite ShaderGUI。
- 按原材质模块提供折叠分组、贴图关联参数和高级材质设置。
- 添加 Editor 专用程序集定义，不依赖 lilPBR 编辑器代码。

## [0.2.0] - 2026-08-05

### 新增

- 将原 URP Composite 宝石核心移植到 Built-in Render Pipeline。
- 添加 `HoShader/Gem/BIRP/Crystal Gem Composite` Shader 入口。
- 添加 BIRP 兼容层，提供矩阵、贴图、光照、阴影和反射探针适配。
- 移除 SSAO 依赖；反射改为基础反射探针采样。

### 暂不支持

- Transparent 宝石版本尚未迁移。
