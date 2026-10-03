# 更新日志 / Changelog

## [Unreleased]

### 研究与设计 / Research and design

- 将曲线/groom/逐束造型对接单列为资产驱动毛发；通用毛发以简单贴图输入和 Shell / Fin / 混合三种模式为基础范围。
- 混合明确为内部 Shell、边缘 Fin；规划自动侧立插片与一张默认 Fin 图片；形态在 Shader 中调参，尚未制作图片。

- 增加 Maya/XGen、Blender/Cycles、Yeti 与 Ornatrix 的 groom/插值/成束/绑定研究，以及专用纤维模型、深阴影、毛间散射和高质量动态的技术边界。
- 为资产驱动类型保留统一 groom、离线参照、高成本曲线/体积与约束求解候选；不作为通用毛发基础实现的前置条件，尚未执行 DCC 或渲染验证。

- 研究 UnityFurURP 的 Shell、Fin、Fur Polygon 与按顶点的阻尼弹簧响应；记录 URP 17.3 迁移检查。
- 对照本机 lilToon 的程序化插片、Poiyomi 的 Shell/lilFur 分支，以及魔改 lilToon 的共享 Inspector。
- 确定绒毛 / 通用毛发两个基础表现入口与简洁共享 UI；通用毛发按三种模式切换，重资产路线独立分类，排除视差毛发。
- 本次仅修改文档，尚未添加 Shader、HLSL、C# 或第三方运行时依赖。

- Studied reference geometry and spring-based motion; documented two public appearance shaders, one shared inspector and optional geometry components. Parallax fur is excluded. No rendering code has been added.
- Added DCC/offline research for a separate asset-driven category. Texture-driven Fur uses Shell, Fin and Hybrid modes with a default Fin image and procedural shape controls; no groom prerequisites.

## [0.1.0] - 2026-10-04

### 新增 / Added

- 初始化 `com.hoshader.fur-urp` 独立 UPM 包，目标 Unity 6000.3 / URP 17.3.0。
- 建立 Runtime/Shaders、Editor 和 Documentation~ 目录，添加包说明与仓库统一许可证。
- 保留独立命名空间约定；尚未添加 Shader、HLSL、C#、材质或场景。
- 开始绒毛和动物体毛技术研究，记录候选方案与后续验证计划。

- Initialized an independent UPM scaffold for Unity 6000.3 / URP 17.3.0.
- Reserved runtime shader and editor directories; added documentation and the repository's custom distribution license.
- No rendering implementation or samples are included in this version.
