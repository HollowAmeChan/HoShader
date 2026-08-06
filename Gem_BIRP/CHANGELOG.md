# 更新日志

本文件记录 `Gem BIRP` 的重要变更。

## [Unreleased]

## [0.7.0] - 2026-08-06

### 新增

- 透明折射增加环境支撑、环境粗糙度/染色和可控内部最低亮度，避免暗背景把透射直接压成纯黑。
- 使用当前切面法线进入、切点代理球退出的解析式路径估算出口方向；代理全反射时改走一次内部反射后的环境回退。
- 屏幕边缘会根据折射偏移的剩余空间连续降低 GrabPass 可信度，并平滑切换到反射探针。

### 优化

- 同一像素的透射结果改为单次计算后复用，避免 GrabPass、代理出口和环境采样被重复执行。

### 修复

- 平铺/偏移开关改为纹理行右侧的独立图标，修复自定义折叠箭头与纹理缩略图重叠的问题。

### 验证

- 使用 Unity 2021.3.45f2 预热基础、色散、模糊、裂痕、光谱火彩和完整重型六组 D3D11 变体，Shader 与编辑器脚本均为 0 错误、0 警告。

## [0.6.1] - 2026-08-06

### 新增

- 添加默认未编译的 `_GEM_CAUSTICS` 内部焦散组分，提供独立强度遮罩、HDR 颜色、渐变、对象空间密度和可选主光方向权重。
- 添加互斥的 `_GEM_REFRACTION_DISPERSION` 与 `_GEM_REFRACTION_BLUR`，将基础、色散和固定四方向模糊拆为 1/3/5 次 GrabPass 采样变体。
- 为 Composite 与 Transparent 的 MatCap、反射和高光添加各自独立的 R 通道强度遮罩。
- 将 `_VolumeNoise.r/g` 拆为 `_CrackMainTex.r` 与 `_CrackDetailTex.r`，并为次级裂痕添加默认关闭的 `_GEM_INTERNAL_CRACKS_DETAIL` 编译开关。

### 修复

- 灰度控制纹理共享采样器状态，修复全部透明重型组分同时开启时超过 D3D11 像素阶段 16 个采样器上限的问题。
- 材质面板的说明与预设按钮改为紧凑图标工具条，修复二级编译开关覆盖标题及面板状态文字被裁切的问题。

### 迁移

- 旧 `_VolumeNoise.r` 纹理引用迁移到 `_CrackMainTex.r`；原 G 通道需另行导出为灰度图并赋给 `_CrackDetailTex.r`。

## [0.6.0] - 2026-08-06

### 新增

- 公共组分标题栏增加说明与“默认 / 禁用 / 仅启用此组分”预设，并明确区分视觉禁用和未编译。
- Composite 与 Transparent 增加独立的可见性、边缘、厚度和视差高度 R 通道纹理。
- 内部裂痕、絮状杂质和外部火彩增加独立主控、强度遮罩与新编译关键词。
- 外部火彩拆为基础 HDR 自发光和默认关闭的高成本光谱折返变体。

### 修复

- GrabPass 屏幕坐标改为顶点阶段通过 `ComputeGrabScreenPos` 生成，修复模型旋转时的折射颜色跳变。
- RGB 色散改为围绕绿色通道对称采样，并增加宽高比修正与屏幕边缘连续衰减。
- 修正预乘透明背景替换合成，避免抓取背景与真实背景重复叠加变亮。

### 迁移

- 材质面板会迁移旧折射、内部场、动态絮状和火彩属性与关键词。
- 旧火彩已启用时会同时启用新的高成本光谱变体，以保留原材质外观和成本选择。

### 验证

- 使用 Unity 2021.3.45f2 完成 Shader/C# 导入、旧材质迁移、D3D11 折射三角度回归及重型关键词变体渲染。

## [0.5.0] - 2026-08-06

### 新增

- 添加 `HoShader/Gem/BIRP/Crystal Gem Transparent` 透明宝石 Shader。
- 使用 BIRP `GrabPass` 实现背景折射和 RGB 色散，保留反射、内部场、动态絮状、火彩和简单高光。
- 添加透明版中文材质面板及内部场、MatCap、动态絮状、火彩四组本地编译开关，默认全部关闭。

### 限制

- 透明版不依赖 URP `_CameraOpaqueTexture`，`GrabPass` 会带来额外屏幕拷贝开销。

## [0.4.1] - 2026-08-06

### 重构

- 移除独立的 `Gem_BIRP_Compat.cginc`，将 Built-in 光照、阴影、坐标转换和纹理采样实现直接收敛到 Composite 核心。
- Shader 入口直接使用 `UnityCG.cginc`、`Lighting.cginc`、`AutoLight.cginc` 和 `UnityStandardUtils.cginc`。

## [0.4.0] - 2026-08-06

### 新增

- 添加可复用的 `HoShaderGUI` 公共材质面板基础。
- Composite 面板改为与原仓库一致的顶层和二级折叠结构，并采用 HoUnityTools 风格的中性 `helpBox` 面板；强调色仅用于三个面板标题。
- 为内部场与发光、MatCap、动态絮状添加材质级本地编译开关。
- 三个可选组分在新建材质时默认关闭。

### 优化

- 关闭组分时通过预处理移除对应 ForwardLit 片元代码。
- 修正动态絮状模式会无条件先计算 Vein 密度的问题。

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
