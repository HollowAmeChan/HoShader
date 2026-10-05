# 更新日志 / Changelog

## [Unreleased]

### 稳定性与滑条修复 — 2026-10-05

- 修复随机朝向驱动查询半径、导致像素工作量平方增长的问题；采用归一化扰动与固定邻域查询预算。
- 对高密度采用频率加密，对极粗重叠毛丝采用统计覆盖近似，保持艺术参数扩展能力并避免无界采样循环。
- 恢复主要参数的滑条，配合独立数值框支持超过参考范围的输入；贴图关联标量也显示完整滑条。
- 三条路径新增大随机值与组合极值检查，总计 68 项 Unity/GPU 检查通过。

### 绒毛基础原型 / Fuzz foundation

- 添加 `HoShader/Fur/URP/Fuzz`：基底 + 1–255 层短绒毛，稳定程序化覆盖，无绒毛纹理资产依赖。
- 密度 1 对应三组毛根覆盖，更大值继续加密；新增逐毛根的稳定随机朝向，同时影响覆盖轨迹与纤维光照。
- 主要艺术参数使用 Float 存储与软范围滑条/数值框，去除任意上限；保留有效比例范围与真实几何容量。
- 接入颜色、疏密、长度、方向、粗糙度、透光度贴图，提供粗细、弯曲、下垂、根尖与近似绒毛光照控制。
- 颜色、阴影、深度和深度法线共享几何/覆盖；Meta 烘焙基底。材质 CBUFFER 固定布局，采用桌面 SM5 Geometry Shader。
- 完成中英材质面板、分组开关/重置、分项调试、材质校验及可选剔除范围组件。
- 添加 Tools → HoShader → Fur → Create Fuzz Comparison Scene；尚未实现通用毛发 Fin/混合、惯性、运动矢量或重资产系统。
- Unity 6000.3.15f1 / URP 17.3.0 / D3D11 独立工程通过 68 项检查，含三条路径的覆盖加密、随机朝向/极值/种子/稳定性、高层数输出及原有基础 GPU、面板与材质检查。

- Added procedural short fuzz with three root sets at density 1, bounded direction sampling, expanded shell capacity and extensible sliders. Sixty-eight checks pass on desktop D3D11; Fin/Hybrid and groom workflows are not implemented.

### 研究与设计 / Research and design

- 将曲线/groom/逐束造型对接单列为资产驱动毛发；通用毛发以简单贴图输入和 Shell / Fin / 混合三种模式为基础范围。
- 混合明确为内部 Shell、边缘 Fin；规划自动侧立插片与一张默认 Fin 图片；形态在 Shader 中调参，尚未制作图片。

- 增加 Maya/XGen、Blender/Cycles、Yeti 与 Ornatrix 的 groom/插值/成束/绑定研究，以及专用纤维模型、深阴影、毛间散射和高质量动态的技术边界。
- 为资产驱动类型保留统一 groom、离线参照、高成本曲线/体积与约束求解候选；不作为通用毛发基础实现的前置条件，尚未执行 DCC 或渲染验证。

- 研究 UnityFurURP 的 Shell、Fin、Fur Polygon 与按顶点的阻尼弹簧响应；记录 URP 17.3 迁移检查。
- 对照本机 lilToon 的程序化插片、Poiyomi 的 Shell/lilFur 分支，以及魔改 lilToon 的共享 Inspector。
- 确定绒毛 / 通用毛发两个基础表现入口与简洁共享 UI；通用毛发按三种模式切换，重资产路线独立分类，排除视差毛发。
- 上述研究阶段只修改文档；后续绒毛原型实现见本节上方，仍无第三方毛发运行时依赖。

- Studied reference geometry and spring-based motion; documented appearance categories and a shared inspector. Parallax fur is excluded. The research phase preceded the fuzz implementation above.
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
