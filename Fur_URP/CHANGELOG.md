# 更新日志 / Changelog

## [Unreleased]

### 研究与设计 / Research and design

- 研究 UnityFurURP 的 Shell、Fin、Fur Polygon 与按顶点的阻尼弹簧响应；记录 URP 17.3 迁移检查。
- 对照本机 lilToon 的程序化插片、Poiyomi 的 Shell/lilFur 分支，以及魔改 lilToon 的共享 Inspector。
- 确定绒毛 / 通用毛发两个公开表现入口与简洁共享 UI；保留不同几何组分的开关和组合，排除视差毛发。
- 本次仅修改文档，尚未添加 Shader、HLSL、C# 或第三方运行时依赖。

- Studied reference geometry and spring-based motion; documented two public appearance shaders, one shared inspector and optional geometry components. Parallax fur is excluded. No rendering code has been added.

## [0.1.0] - 2026-10-04

### 新增 / Added

- 初始化 `com.hoshader.fur-urp` 独立 UPM 包，目标 Unity 6000.3 / URP 17.3.0。
- 建立 Runtime/Shaders、Editor 和 Documentation~ 目录，添加包说明与仓库统一许可证。
- 保留独立命名空间约定；尚未添加 Shader、HLSL、C#、材质或场景。
- 开始绒毛和动物体毛技术研究，记录候选方案与后续验证计划。

- Initialized an independent UPM scaffold for Unity 6000.3 / URP 17.3.0.
- Reserved runtime shader and editor directories; added documentation and the repository's custom distribution license.
- No rendering implementation or samples are included in this version.
