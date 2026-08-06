# Gem BIRP

`Gem BIRP` 是 HoShader 下用于存放宝石类材质 Shader 尝试的 UPM 包，目标渲染管线为 Unity Built-in Render Pipeline（内置渲染管线）。

最低支持 Unity 版本为 **2021.3.18f1**。本包不针对 URP 或 HDRP 提供兼容保证。

## 包信息

- UPM 包名：`com.hoshader.gem-birp`
- 当前版本：`0.9.0`
- 最低 Unity：`2021.3.18f1`
- 运行时目录：`Runtime/`

## 安装

在 Unity 的 **Window > Package Manager** 中选择 **+ > Add package from disk...**，然后选中本目录下的 `package.json`。

本包位于 HoShader 中控仓库的子目录。仓库发布到 Git 后，可以使用带路径参数的 Git URL 安装：

```text
https://你的Git地址/HoShader.git?path=/Gem_BIRP
```

## Shader 入口

Composite：

```text
HoShader/Gem/BIRP/Crystal Gem Composite
```

Transparent：

```text
HoShader/Gem/BIRP/Crystal Gem Transparent
```

两者都位于 `Runtime/Shaders/`。Composite 使用 Built-in 光照、阴影和反射探针；Transparent 使用命名 GrabPass 提供屏幕折射，不依赖 URP `_CameraOpaqueTexture`。

使用方式：

1. 在 Project 窗口中创建 Material。
2. 将 Shader 设置为 **HoShader > Gem > BIRP > Crystal Gem Composite**。
3. 根据模型、光照和目标平台调整材质参数。

新材质的重型可选组分默认不编译。Transparent 默认使用正面路径；双面透明和 VR 双眼采样仍属于后续验证范围。

## 材质面板

两个 Shader 都使用独立的中文材质面板，不依赖 lilPBR、Poiyomi 或 lilToon 的 Editor 代码。面板采用中性 `helpBox` 外框和普通折叠行，强调色只用于面板标题。

组分标题栏提供：

- 左侧编译开关：关闭后移除对应 Shader 变体代码和采样。
- 说明图标：显示本组分职责、输入和当前编译状态。
- 预设图标：仅提供“默认”“禁用”“仅启用此组分”。

“禁用”只把主强度或布尔主控归零，不等于未编译，材质面板会明确区分两种状态。“仅启用此组分”不会改动任何编译关键词，只用于快速隔离视觉输出。

公共面板基础位于 `Editor/HoShaderGUI.cs`，具体面板位于 `Editor/GemCompositeShaderGUI.cs` 和 `Editor/GemTransparentShaderGUI.cs`。这些代码只在 Unity Editor 中编译，不会进入玩家构建。

## 表面输入

Composite 与 Transparent 使用同名的独立表面纹理：

| 属性 | 数据 |
| --- | --- |
| `_MainTex.rgb` | 表面颜色 |
| `_OpacityMaskTex.r` | 可见性 / Alpha 裁剪 |
| `_EdgeMaskTex.r` | 边缘遮罩 |
| `_ThicknessMaskTex.r` | 厚度遮罩 |
| `_ParallaxHeightTex.r` | 表面视差高度 |
| `_NormalMap` | 切线空间法线 |

灰度纹理固定读取 R 通道，不提供通道选择。组分内部专用遮罩归各组分所有，例如 `_CrackStrengthMask`、`_InclusionStrengthMask`、`_CausticsStrengthMask`、`_FireStrengthMask`、`_MatCapStrengthMask`、`_ReflectionStrengthMask` 和 `_HighlightStrengthMask`。

程序化逐面次级法线使用 `_FacetNormalStrengthMask.r` 作为本组分遮罩；它不需要输入细节法线贴图，细节来自对象空间确定性 Voronoi 晶胞。

## 透明组分

- 屏幕折射：布尔主控，不使用强度遮罩；基础/色散/固定五采样模糊分别为 1/3/5 次 GrabPass 采样，色散与模糊关键词互斥且默认关闭。环境回退只响应屏幕边缘与连续的代理全反射风险，不再给普通透射设置最低混合比例；强度设为 0 时跳过代理与探针计算。默认未编译的“折射诊断视图”可单独查看可信度、全反射风险、回退权重和回退前后颜色。
- 正背面合成：`正面优先` 会关闭背面 Pass 并保持单层输出；`艺术双面` 使用先背面、后正面的两个透明 Pass。背面拥有独立颜色、强度、透射、粗糙度和正面压背参数，只输出内部类组分，不重复主反射、主高光、表面切面火彩或微型闪烁。诊断可查看仅正面、仅背面和正背面分色。
- 内部裂痕：`_GEM_INTERNAL_CRACKS` 负责主裂痕三向体积采样；默认关闭的 `_GEM_INTERNAL_CRACKS_DETAIL` 负责次级裂痕采样。
- 絮状杂质：`_GEM_INCLUSIONS`，独立体积采样重型组分。
- 内部焦散：`_GEM_CAUSTICS`，对象空间的低成本风格化聚光，不依赖其他内部组分。
- MatCap：`_GEM_MATCAP`。
- 火彩：`_GEM_FIRE_EMISSION` 统一编译表面切面、高光区域和微型闪烁，三层分别用强度控制且共享一张 `_FireStrengthMask`；表面层保留随机逐面显现、随机方向和独立逐面颜色，但 Seed 来自顶点阶段输出的 `nointerpolation` 面锚点/面法线，同一三角形内严格恒定。只有内部折射火彩使用额外 `_GEM_FIRE_INTERNAL` 高成本开关，它负责三色折返、反射探针和经过平滑的 GrabPass 激发。
- 程序化逐面次级法线：`_GEM_FACET_NORMAL` 默认关闭。使用对象空间 3D Voronoi 的最近/次近晶胞差值生成平滑边界，再以每个晶胞的稳定随机切向方向扰动表面法线；只影响光照、反射和折射使用的法线，不改动几何位置和视差坐标。

## 迁移说明

- 不包含 SSAO。相关 URP 接口已移除，环境光不会读取屏幕空间 AO。
- 反射降级为 Built-in 的当前反射探针 `unity_SpecCube0`，不支持 URP 的反射探针 Atlas、混合和盒投影接口。
- 光照使用 Built-in 主光源，并在 `VERTEXLIGHT_ON` 变体中读取顶点附加光。
- ShadowCaster 和基础阴影采样已改为 Built-in 接口，阴影效果需要在目标项目中实际检查。
- 透明版本使用 BIRP `GrabPass`，背景采样会增加一次屏幕拷贝，复杂场景应实际检查性能。
- 旧 `_MaskTex`、`_RefractionStrength`、内部场、动态絮状和火彩参数由材质面板迁移到新契约；旧 `_GEM_FIRE_SPECTRAL` 会迁移为 `_GEM_FIRE_INTERNAL`，并保留原火彩阈值作为内部亮度阈值。旧 `_UseDoubleSidedPass` / `_BackfaceWeight` 会迁移到新的双面模式与背面强度。旧隐藏属性只用于迁移，不参与 HLSL 计算。
- 旧 `_VolumeNoise.r` 的纹理引用会迁移到 `_CrackMainTex.r`。原 G 通道无法自动生成独立资源，需导出为灰度图后赋给 `_CrackDetailTex.r`，再开启“次级裂痕”编译开关。

后续实验可以在 `Runtime/Shaders/` 下继续拆分文件，并在本 README 或 `CHANGELOG.md` 中记录重要变化。

## 开发约定

- Shader 名称统一使用 `HoShader/<用途>/<管线>/...` 前缀。
- 仅依赖 Built-in Render Pipeline 可用的 ShaderLab、Surface Shader 和内置宏。
- 新增运行时资源放在 `Runtime/`；编辑器脚本放在 `Editor/`。
- 修改包版本时，同时更新 `package.json` 和 `CHANGELOG.md`。

## 已知限制

- 示例依赖场景中的反射探针或天空盒；没有环境反射时，反射效果会比较弱。
- 当前为手写多 Pass Shader，Unity 会针对目标平台生成较多变体；复杂实验应在实际目标平台上检查编译和性能。
- GrabPass 是屏幕空间近似，不提供真实厚度求交、真实多次折射或投射到其他物体的焦散。
- 透明版的代理出口假定模型枢轴位于宝石附近，并以当前表面点到枢轴的距离构造切点球；枢轴严重偏移时应关闭环境支撑或修正模型枢轴。
- 当前以 VRC PC/BIRP 为主，VR 双眼 GrabPass 与单通道立体纹理尚未验证。

## 开发规划

透明版本的折射与组分拆分规划见 [`Documentation~/TransparentRefractionPlan.md`](Documentation~/TransparentRefractionPlan.md)。

透射发黑的原因、当前回退链和后续双界面方案见 [`Documentation~/TransmissionBlackFallback.md`](Documentation~/TransmissionBlackFallback.md)。

透明正反面分离的 BIRP 低成本/高成本改造方案见 [`Documentation~/TransparentDoubleSidedPlan.md`](Documentation~/TransparentDoubleSidedPlan.md)。
