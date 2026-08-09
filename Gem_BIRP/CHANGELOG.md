# 更新日志

本文件记录 `Gem BIRP` 的重要变更。

## [Unreleased]

### 参数精简

- 删除始终解析为白色的边缘遮罩、厚度遮罩及其曲线参数，并移除仅服务于这两组遮罩的表面视差输入。
- 删除内部光隙、焦散、火彩、MatCap 和反射中对当前预设无效或恒定的重复边缘、厚度与 Fresnel 权重；反射 Fresnel 固定为当前全部预设使用的 `0.31`。
- 保留现有预设确实使用的全局 Fresnel、折射分布、内部光隙和杂质边缘值，但从 Inspector 隐藏，避免破坏预设外观。
- 删除组分标题栏的提示按钮与内嵌说明，组分说明统一由文档维护。

### Shader 入口与描边

- 移除不透明 `Crystal Gem Composite` 入口、核心实现和专用 ShaderGUI，统一使用 `Crystal Gem Transparent`。
- Transparent 新增默认关闭的独立描边 Pass 和“描边”组分，提供编译开关、RGBA 颜色、宽度遮罩、视角厚度修正、顶点色 R 宽度或 lilToon 兼容的 RGBA 方向与宽度、主色/灯光颜色/明暗/阴影影响；关闭编译时同步移除描边 Pass。

### Inspector 文案与折射组合

- Transparent Inspector 根据折叠栏目显示短参数名，移除“内部焦散”“补光1”“折射”等已经由父栏目表达的重复前缀；Shader 属性自身仍保留完整名称。
- 折射色散与折射模糊保留各自独立编译开关，删除 UI 和材质验证中的互斥修正；组合变体对五个模糊采样点分别计算 RGB 色散，共使用 15 次背景采样。
- 屏幕折射本身改为组件标题编译开关；关闭时移除折射采样和数学，透射使用基础宝石颜色。

### 参数软范围

- Composite 与 Transparent 的全部 `Range` 属性改用统一软范围控件：滑条保留推荐上下界，右侧数值框允许输入范围外数值，且不会截断已有材质值。

### 固定双面重构

- 删除“正背面分离”属性及其正面 Alpha 缩放逻辑；双面不再通过降低整颗宝石的正面覆盖率来显示背面。
- 删除“仅正面”“仅背面”“正背面分色”材质诊断输入及前后 Pass 的诊断分支。
- 删除背面颜色、透射、粗糙度以及反射、MatCap、高光、火彩和两路补光倍率；背面改为复用正面的完整材质组分。
- 调整为先绘制完整正面、逐对象抓取正面结果，再以真实背面切面的有色完整组分响应执行 Soft Light，并保持正面 Alpha。
- 双面 UI 的视觉调节只保留“背面强度”和“背面对比”；背面不使用加法增益、灰度乘数或逐像素最小值，Soft Light 结果受当前正面像素的 HDR 峰值约束。
- 新增不生成关键字变体的“预览背面输入”，直接显示背面对比之后、Soft Light 之前的有色背面结果，并绕过背面强度。
- 删除单双面模式与可变剔除设置；Transparent 固定执行 `Cull Back` 正面、逐对象 GrabPass 和 `Cull Front` 背面，ShadowCaster 固定背面剔除。
- 正面后的逐对象 GrabPass 和背面几何 Pass 现在是固定成本；材质验证会确保背面 Pass 始终开启。

### 主体光照与阴影

- 新增正背面共用的主体明暗模型，以环境底光、主光 Lambert 响应和实时阴影调制基础透射，为背面 Soft Light 输入补充真实暗部。
- 主光高光、高光火彩和焦散主光响应接入同一阴影衰减；反射与两路艺术补光保持独立亮层。
- 光照面板新增独立“主体光照”和“阴影”栏目；阴影栏目提供接收强度、材质级投射开关和可见性遮罩裁剪阈值。
- Transparent 新增标准 BIRP `ShadowCaster` Pass，投射开关会直接同步材质 Pass 状态。

### 屏幕折射清理

- 删除环境支撑与失败回退的五项材质参数、代理出口/TIR 风险计算、环境替换和最低亮度逻辑；黑色 GrabPass 样本现在始终作为合法透射结果保留。
- 删除仅服务于回退调试的 `_GEM_REFRACTION_DEBUG` 关键字、隐藏属性、两个 Pass 的 Shader 变体、诊断输出与 Inspector 控件。
- 保留屏幕坐标有效性和安全偏移收缩用于处理视口边界；环境反射继续由独立反射组件负责。

### 当前材质契约清理

- Gem BIRP 当前没有需要兼容的旧材质，因此移除 Transparent 与 Composite 的旧属性别名、材质契约版本字段和编辑器迁移代码。
- 保留现行编译开关、诊断输入、关键字同步和运行时状态校正；当前 Shader 属性即为唯一输入契约。
- UPM 包版本更新为 `0.10.0`，后续新增输入直接修改当前契约，不再在 Shader 中堆积历史隐藏属性。

### 火彩微型闪烁

- 微型闪烁恢复原有逐面随机反射方向、逐面颜色和动态明灭，只用对象空间 Voronoi 多边形裁切亮区，不再继承大平面的细长三角轮廓。
- 移除 v14 的连续值噪声斑点和 Fresnel 边缘门控；多边形尺度、密度、间隙和边缘柔和度分别控制尖锐不规则单元的形状。
- Transparent 材质契约版本升级到 v15，旧闪烁尺寸会迁移为方向显现范围，v14 参数会迁移到新的多边形默认值。

### 背面与补光

- 新增前后面共享的稳定补光组分。它根据 BIRP 主光与球谐天光方向、视线方向计算背光，不依赖固定角度输入，不增加 Pass、不进行纹理采样或光线步进。
- 修正稳定补光落在主光同侧的问题：补光方向改为主光/天光反方向，再沿视线切向偏转；形状参数精简为视角偏转、显现阈值和边界锐度。
- Transparent 材质契约版本升级到 v12；当前输入语义、成本边界和调试顺序统一收录在 [`Gem_BIRP.md`](Documentation~/Gem_BIRP.md)。
- Transparent 材质契约版本升级到 v13，旧补光视线影响、集中度和包裹参数会迁移到新的方向与形状参数。

### 新增

- Transparent 新增独立背面几何 Pass。

### 修复

- 背面 Pass 改用 BIRP 会实际调度的 `ForwardBase` LightMode，并补齐前向基础变体。此前使用 `Always` 导致普通前向渲染只执行正面 Pass，表现为背面强度无效。

### UI

- “双面透明”整理为“正背面合成”组件并移动到“表面与透明”面板，复用组分说明和默认/禁用/仅启用此组分预设。
- 无独立编译开关的组分改为显示“已启用/当前禁用”，不再误报为“已编译”。

### 文档

- 新增 BIRP 双面透明的输入/UI 契约，并规划可选的屏幕编码修正层与相机级深度辅助路径。

### 验证

- BreakWarudo / Unity 2021.3.45f2 中面板程序集编译成功；Transparent D3D11 探针最后结果为 4 个变体、0 消息、0 错误。

## [0.9.0] - 2026-08-07

### 新增

- 新增“程序化逐面次级法线”组分，Composite 与 Transparent 共用同一套对象空间 3D Voronoi 晶胞算法。
- 每个晶胞使用确定性 hash 生成特征点和切向方向，以最近/次近距离差值柔化晶胞边界；不依赖 UV 细节贴图，不产生片元随机 Seed 跳变。
- 新增 `_GEM_FACET_NORMAL` 编译开关，默认关闭；关闭时不保留 27 晶胞搜索。运行时强度 `_FacetNormalStrength` 与 `_FacetNormalStrengthMask.r` 独立控制可见影响。
- 新增密度、深度、边界柔和度、方向随机度和种子参数，便于单独调试切面细节。

### 迁移

- Transparent 材质契约升级到 v10，Composite 材质契约升级到 v4；旧材质默认关闭程序化逐面次级法线。

## [0.8.2] - 2026-08-07

### 修复

- 恢复 0.7.2 表面火彩的随机逐面显现、随机方向、宽瓣/针瓣组合与独立逐面颜色，只替换不稳定的 Seed 来源。
- 顶点阶段新增 `nointerpolation` 面锚点和面法线；片元阶段以这两个三角形内严格恒定的输入生成 Seed，硬哈希和显现阈值不再把导数误差切成像素斑点。
- Fresnel 从加法边缘瓣恢复为火彩信号的乘法调制，正视时不再无条件形成一圈发光边缘。
- 移除连续多瓣模型的主瓣/交叉瓣叠加，恢复原有稀疏能量分布，降低大面积饱和导致的亮度敏感。

### UI

- 恢复“逐面颜色混合”和“切面边缘权重”语义，移除临时加入的“主瓣强度/交叉瓣强度”。

### 迁移

- 材质契约升级到 v9；0.8.1 的临时主瓣/交叉瓣属性不再参与 Shader，现有火彩强度、锐度、阈值和逐面颜色值继续沿用。

## [0.8.1] - 2026-08-07

### 修复

- 删除表面切面火彩的逐面 Seed、概率门控和随机方向。此前即使降低哈希增益，导数几何法线的微小面内差异仍会被显现阈值切成二值像素斑点。
- 表面切面火彩改为切线主瓣、副切线交叉瓣和 Fresnel 边缘瓣连续叠加；显现阈值使用 `fwidth` 扩宽后再 `smoothstep`，避免阈值边界退化成单像素噪声。
- 程序火彩颜色改由视空间几何法线角度、法线深度和少量屏幕坐标连续生成，不再由随机颜色 Seed 选择。

### UI

- “逐面颜色混合”改名为“法线颜色混合”，表面切面火彩增加“主瓣强度”和“交叉瓣强度”；原边缘权重明确为“边缘瓣强度”。

### 迁移

- 材质契约升级到 v8；现有表面强度、锐度、显现阈值和颜色混合值继续沿用，新主瓣与交叉瓣读取 Shader 默认值。

## [0.8.0] - 2026-08-07

### 修复

- 表面切面火彩移除 `floor` 量化和高增益正弦哈希，改用低频连续逐面相位；面内浮点误差不再被放大成椒盐状像素点。
- 表面火彩不再混入针状高次幂响应；有意的小型亮点统一归入默认强度为 0 的“微型闪烁”层。
- 内部折射火彩将逐像素多次非线性折返改为稳定逐面扰动与最多四次风格化折返，并使用五点屏幕滤波、导数软阈值抑制离散噪点。
- 旧材质迁移会把原火彩阈值复制到内部亮度阈值，高光区域火彩和微型闪烁默认归零，避免新增层在极高 HDR 材质上整体过曝。

### 结构

- 火彩面板拆为“公共参数、表面切面火彩、内部折射火彩、高光区域火彩、微型闪烁”。四层共享总强度、总遮罩、颜色渐变、HDR 颜色、饱和度和色相。
- 仅内部折射火彩保留额外 `_GEM_FIRE_INTERNAL` 编译开关；另外三层由 `_GEM_FIRE_EMISSION` 总开关控制，通过各自强度调整影响，不增加额外 Shader 变体。
- 内部折射与高光灯光响应彻底分开；关闭内部折射时不会编译屏幕采样、反射探针和折返代码。

### 迁移

- 材质契约升级到 v7。旧 `_EnableSpectralFire` / `_GEM_FIRE_SPECTRAL` 自动迁移为 `_EnableFireInternal` / `_GEM_FIRE_INTERNAL`，旧关键字随后清除。

### 验证

- BreakWarudo / Unity 2021.3.45f2 中普通火彩与内部折射火彩两个 D3D11 变体预热通过，0 消息、0 错误。

## [0.7.2] - 2026-08-06

### 修复

- 基础表面火彩移除对象空间 `floor()` 立方格哈希，改用几何面法线和面平面位置生成稳定的逐面 Seed，消除大块方格和提高密度后的白噪点外观。
- 切面响应改为宽光斑与细闪双层形状，亮区由模型真实三角面/共面切面裁切。

### 新增

- 火彩颜色改为“颜色渐变 × HDR 颜色 × 程序化逐面光谱色”，默认白色渐变无需外部贴图也能产生彩色火彩。
- 增加“逐面颜色混合”和“火彩色相偏移”；程序化颜色经过亮度补偿，避免红蓝色相比白色输入明显变暗。

### UI

- “切面密度”不再控制基础表面火彩，改名为“折返法线频率”并移动到高成本光谱折返折叠。
- “火彩饱和度”移动到基础火彩参数区，统一影响程序化切面颜色与光谱输出。

### 验证

- BreakWarudo / Unity 2021.3.45f2 中 Shader 与面板脚本导入通过；测试宝石上的轴对齐方格已被模型切面形状取代。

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

---

# Changelog (English)

This section is the English counterpart of the Chinese change history above. It records the important changes to `Gem BIRP`.

## [Unreleased]

### Parameter Simplification

- Removed edge, thickness, and their curve parameters that always evaluated to white, together with the surface parallax input used only by those masks.
- Removed unused repeated edge, thickness, and Fresnel weights from Internal Field, Caustics, Fire, MatCap, and Reflection. Reflection Fresnel is fixed to the `0.31` value used by the current presets.
- Kept the global Fresnel, refraction distribution, Internal Field, and inclusion edge values used by existing presets, but hid them from the Inspector to preserve appearance.
- Removed component-header help buttons and embedded explanations; component documentation now lives in the user guide.

### Shader Entry and Outline

- Removed the opaque `Crystal Gem Composite` entry, core implementation, and dedicated ShaderGUI. `Crystal Gem Transparent` is now the single entry point.
- Added an outline pass and Outline component, disabled by default, with a compile switch, RGBA color, width mask, view-thickness correction, vertex-color R width or lilToon-compatible RGBA direction and width, and main/light color, contrast, and shadow influence. Disabling compilation also disables the outline pass.

### Inspector Text and Refraction Composition

- Shortened parameter names inside folded sections so parent sections no longer repeat their own names.
- Dispersion and blur retain independent compile switches; UI and material validation no longer force them to be mutually exclusive. The combined variant evaluates RGB dispersion at each of five blur positions, using up to fifteen background samples.
- Screen Refraction itself is controlled by the component-header compile switch. When disabled, refraction sampling and math are removed and transmission falls back to the base gem color.

### Soft Ranges

- All Composite and Transparent `Range` properties use a shared soft-range control. Sliders keep recommended limits while the numeric field accepts values outside those limits without clamping existing materials.

### Fixed Double-Sided Rendering

- Removed the front/back separation property and its front-alpha scaling logic. Double-sided rendering no longer exposes the back face by reducing front coverage.
- Removed front-only, back-only, and front/back color diagnostic inputs and their pass branches.
- Removed backface color, transmission, roughness, reflection, MatCap, highlight, Fire, and fill-light multipliers. The back face now reuses the complete front-face component set.
- The shader draws the complete front face, captures it per object, and applies Soft Light using the real colored backface response while preserving front alpha.
- Double-sided UI now exposes only Backface Strength and Backface Contrast. It does not use additive gain, grayscale multiplication, or per-pixel minimum clamping; the Soft Light result is constrained by the front pixel's HDR peak.
- Added Preview Backface Input, which shows the colored backface before Soft Light and bypasses backface strength.
- Removed double-sided mode and variable culling settings. Transparent always uses `Cull Back` for the front pass, a per-object GrabPass, and `Cull Front` for the back pass. ShadowCaster always culls back faces.
- The front GrabPass and back geometry pass are fixed costs; material validation keeps the back pass enabled.

### Body Lighting and Shadows

- Added a shared front/back body-lighting model using ambient fill, main-light Lambert response, and real-time shadows to provide genuine dark regions to the backface Soft Light input.
- Main-light highlights, Highlight Fire, and Caustics main-light response now use the same shadow attenuation. Reflection and the two artistic fill lights remain independent bright layers.
- Added Body Lighting and Shadows sections to the Lighting panel. Shadows expose receive strength, a material-level cast-shadow switch, and a visibility-mask cutoff.
- Added a standard BIRP `ShadowCaster` pass to Transparent; its pass state follows the cast-shadow switch.

### Screen Refraction Cleanup

- Removed the five environment-support and failure-fallback parameters, proxy exit/TIR calculation, environment replacement, and minimum-luminance logic. A black GrabPass sample is now kept as a valid transmission result.
- Removed the `_GEM_REFRACTION_DEBUG` keyword, hidden properties, pass variants, diagnostic output, and Inspector controls used only by fallback debugging.
- Kept screen-coordinate validity and safe offset shrinkage for viewport edges; environment reflection remains the responsibility of the separate Reflection component.

### Current Material Contract Cleanup

- Gem BIRP has no old materials requiring compatibility, so Transparent and Composite aliases, contract-version fields, and editor migration code were removed.
- Current compile switches, diagnostic inputs, keyword synchronization, and runtime state correction remain. Current Shader properties are the only input contract.
- The UPM package version is `0.10.0`; future inputs modify the current contract instead of accumulating hidden historical properties.

### Facet Sparkle

- Restored per-facet random reflection direction, per-facet color, and animated visibility using object-space Voronoi polygon clipping instead of elongated triangle silhouettes.
- Removed continuous noise spots and Fresnel edge gating from v14. Polygon scale, density, gap, and edge softness now control the irregular cells independently.
- Transparent material contract upgraded to v15; old sparkle size migrates to the visibility range and v14 values migrate to the new polygon defaults.

### Backface and Fill Lights

- Added stable fill-light components shared by front and back faces. They use BIRP main-light and spherical-harmonic ambient directions plus the view direction, without fixed-angle input, additional passes, texture samples, or ray marching.
- Corrected the fill light from landing on the main-light side: the direction now starts from the opposite main-light/ambient direction and rotates along the view tangent. The shape controls are View Rotation, Visibility Threshold, and Boundary Sharpness.
- Transparent contract upgraded to v12; current input semantics, cost boundaries, and debugging order are documented in [`Gem_BIRP.md`](Documentation~/Gem_BIRP.md).
- Transparent contract upgraded to v13; old fill-light view influence, concentration, and wrap parameters migrate to the new direction and shape controls.

### Added

- Added an independent backface geometry pass to Transparent.

### Fixed

- Backface now uses the `ForwardBase` LightMode dispatched by BIRP and includes the required forward-base variants. The previous `Always` pass was skipped by normal forward rendering, making backface strength appear ineffective.

### UI

- Renamed and moved the double-sided transparent component into the surface/transparency organization and reused the component presets.
- Components without independent compile switches now show their actual enabled/disabled state instead of incorrectly reporting compilation status.

### Documentation

- Added the BIRP double-sided transparency input and UI contract, including a plan for optional screen-encoding correction and camera-level depth assistance.

### Validation

- Panel assemblies compiled successfully in BreakWarudo / Unity 2021.3.45f2; the final Transparent D3D11 probe reported four variants, zero messages, and zero errors.

## [0.9.0] - 2026-08-07

### Added

- Added the procedural faceted Secondary Normal component, sharing one object-space 3D Voronoi cell algorithm between Composite and Transparent.
- Each cell uses deterministic hashes for feature points and tangent directions. Nearest/second-nearest distance blending softens cell boundaries without UV detail textures or fragment Seed jumps.
- Added the `_GEM_FACET_NORMAL` compile switch, disabled by default. Runtime strength and `_FacetNormalStrengthMask.r` control visible influence independently.
- Added density, depth, boundary softness, direction randomness, and seed controls.

### Migration

- Transparent contract upgraded to v10 and Composite to v4. Existing materials keep procedural Secondary Normal disabled by default.

## [0.8.2] - 2026-08-07

### Fixed

- Restored random per-facet visibility, direction, wide/narrow lobe response, and independent facet color from 0.7.2 while replacing the unstable Seed source.
- Added a `nointerpolation` face anchor and face normal at the vertex stage. Fragment seeds now use triangle-constant inputs, preventing derivative errors from becoming pixel spots.
- Restored Fresnel as multiplicative signal modulation instead of an additive edge lobe.
- Removed continuous multi-lobe accumulation and restored sparse energy distribution to reduce large saturated regions.

### UI

- Restored the Facet Color Mix and Facet Edge Weight semantics and removed temporary Main Lobe Strength and Cross Lobe Strength controls.

### Migration

- Contract upgraded to v9. Existing fire strength, sharpness, threshold, and facet color values remain valid.

## [0.8.1] - 2026-08-07

### Fixed

- Removed surface-fire per-facet Seed, probability gating, and random direction. Tiny within-face normal differences could no longer become binary pixel spots through the threshold.
- Surface Facet Fire now combines continuous tangent main, cross, and Fresnel edge lobes. Derivative-expanded `smoothstep` thresholds prevent single-pixel edges.
- Procedural fire color now comes from view-space geometric-normal angle, normal depth, and limited screen coordinates instead of random color Seeds.

### UI and Migration

- Renamed Facet Color Mix to Normal Color Mix and added Main Lobe Strength and Cross Lobe Strength. The contract was upgraded to v8; existing fire values remain and new controls use Shader defaults.

## [0.8.0] - 2026-08-07

### Fixed

- Removed `floor` quantization and high-gain sine hashes from surface fire and used a low-frequency continuous per-facet phase.
- Removed needle-like higher-power response from surface fire; intentional small bright points are now part of the default-zero Sparkle layer.
- Replaced per-pixel nonlinear internal refraction bounces with stable facet perturbation and up to four stylized bounces, using five-sample screen filtering and derivative-softened thresholds.
- Old-material migration copies the old Fire Threshold to the Internal Luminance Threshold and defaults Highlight Fire and Sparkle to zero.

### Structure and Migration

- Split Fire into Common, Facet Fire, Internal Refraction Fire, Highlight Fire, and Sparkle. All layers share total strength, mask, ramp, HDR color, saturation, and hue.
- Only Internal Refraction Fire has the additional `_GEM_FIRE_INTERNAL` switch; the other three use the total `_GEM_FIRE_EMISSION` switch.
- Contract upgraded to v7. Old spectral-fire properties and keywords migrate to the new internal-fire names and are then cleared.

### Validation

- Basic Fire and Internal Refraction Fire D3D11 variants warmed successfully in BreakWarudo / Unity 2021.3.45f2 with zero messages and errors.

## [0.7.2] - 2026-08-06

### Fixed and Added

- Replaced object-space `floor()` cube hashing with stable per-facet Seeds from geometric face normals and face-plane positions.
- Facet response now uses wide sparkle and fine-flash layers clipped by real triangle and coplanar facet shapes.
- Fire color now combines ramp, HDR color, and procedural per-facet spectral color. Added Facet Color Mix and Fire Hue Offset with luminance compensation.

### UI and Validation

- Facet Density was renamed to Bounce Normal Frequency and moved to the expensive spectral-bounce foldout. Saturation moved to the common Fire section.
- BreakWarudo / Unity 2021.3.45f2 validation replaced axis-aligned squares with model facet shapes.

## [0.7.0] - 2026-08-06

### Added and Optimized

- Added environment support, environment roughness/tint, and controllable internal minimum luminance for transparent refraction.
- Added analytic exit-direction estimation through a proxy sphere and an internal-reflection environment fallback for total internal reflection.
- GrabPass confidence now decreases continuously near screen edges and transitions smoothly to the reflection probe.
- Reused one computed transmission result per pixel instead of repeating GrabPass, proxy-exit, and environment work.

### Fixed

- Moved tiling/offset to an independent texture-row icon and fixed overlap with custom foldout arrows and thumbnails.

### Validation

- Warmed six D3D11 variant groups in Unity 2021.3.45f2 with zero Shader and editor-script errors or warnings.

## [0.6.1] - 2026-08-06

### Added

- Added default-off `_GEM_CAUSTICS` Internal Caustics with strength mask, HDR color, ramp, object-space density, and optional main-light weighting.
- Added mutually exclusive dispersion and blur variants with 1/3/5 GrabPass samples.
- Added independent R-channel masks for MatCap, Reflection, and Highlight.
- Split `_VolumeNoise.r/g` into `_CrackMainTex.r` and `_CrackDetailTex.r`, with a default-off internal-detail keyword.

### Fixed and Migration

- Shared grayscale masks now share sampler state, fixing the D3D11 16-sampler limit when all heavy Transparent components are enabled.
- Moved texture tiling/offset to compact icon toolbars. Old `_VolumeNoise.r` references migrate to `_CrackMainTex.r`; the old G channel must be exported as a grayscale `_CrackDetailTex.r` texture.

## [0.6.0] - 2026-08-06

### Added

- Added component-header explanations and default/disable/enable-only-this-component presets, distinguishing visual disable from uncompiled state.
- Added independent visibility, edge, thickness, and parallax-height R-channel textures.
- Added independent controls, strength masks, and compile keywords for Internal Field, Inclusions, and external Fire.
- Split external Fire into basic HDR emission and a default-off high-cost spectral variant.

### Fixed and Migration

- GrabPass screen coordinates are generated with `ComputeGrabScreenPos` at the vertex stage. RGB dispersion is symmetric around green and includes aspect-ratio and edge attenuation fixes.
- Fixed premultiplied transparency background composition. Old refraction, internal-field, inclusion, and Fire properties and keywords are migrated; enabled old Fire also enables the new high-cost spectral variant.

## [0.5.0] - 2026-08-06

### Added

- Added `HoShader/Gem/BIRP/Crystal Gem Transparent`.
- Added BIRP `GrabPass` background refraction and RGB dispersion while retaining reflection, Internal Field, Inclusions, Fire, and basic Highlight.
- Added the Chinese Transparent material panel and four local compile switches, all disabled by default for new materials.

### Limitation

- Transparent does not use URP `_CameraOpaqueTexture`; `GrabPass` adds a screen-copy cost.

## [0.4.1] - 2026-08-06

### Refactor

- Removed `Gem_BIRP_Compat.cginc` and consolidated Built-in lighting, shadows, coordinate transforms, and texture sampling in the Composite core.
- Shader entry points now use `UnityCG.cginc`, `Lighting.cginc`, `AutoLight.cginc`, and `UnityStandardUtils.cginc` directly.

## [0.4.0] - 2026-08-06

### Added and Optimized

- Added the reusable `HoShaderGUI` material-panel base.
- Reorganized Composite into top-level and nested foldouts with neutral `helpBox` panels and three accent colors.
- Added material-level compile switches for Internal Field/Glow, MatCap, and Inclusions; all three optional components default to off.
- Disabled components now remove their ForwardLit fragment code through preprocessing. Fixed Inclusions from calculating Vein density unconditionally.

## [0.3.2] - 2026-08-05

### Fixed

- Matched shared Shader blocks to BIRP passes with `CGINCLUDE/ENDCG`, fixed screen-space shadow and reflection-probe macros, added the BIRP normal-scale bridge, initialized inclusion density, and normalized LF line endings.

## [0.3.1] - 2026-08-05

### Fixed

- Fixed the incorrect `HLSLINCLUDE`/`ENDCG` pairing and validated Composite in Unity 2021.3.45f2 with zero compile messages.

## [0.3.0] - 2026-08-05

### Added

- Added the independent Chinese Composite ShaderGUI, module foldouts, texture-linked parameters, advanced material settings, and an Editor-only assembly definition without lilPBR editor dependencies.

## [0.2.0] - 2026-08-05

### Added and Unsupported

- Ported the original URP Composite gemstone core to Built-in Render Pipeline, added the Composite entry and BIRP compatibility layer, and removed the SSAO dependency in favor of basic reflection-probe sampling.
- The Transparent gemstone version had not yet been migrated in this release.
