# BIRP 双面透明改造方案

状态：方案 A 已实现；方案 A+ / B 规划中

本文只讨论 Unity Built-in Render Pipeline（BIRP）下，宝石 Transparent Shader 的正面/背面显示。目标是优先得到稳定、好看的视觉结果，不追求完整物理正确，也不把通用透明排序问题引入本包。

## 约束

- 目标版本：Unity 2021.3.18f1 及以上。
- 目标平台：VRC PC/BIRP。VR 双眼采样暂不纳入本阶段。
- 保留当前 `GrabPass` 屏幕折射近似。
- 不采用 OIT、Weighted Blended OIT、A-Buffer 或 Dual Depth Peeling。
- 不引入真实光线追踪、真实多次折返或场景级焦散。
- 所有重型路径必须有编译开关或明确的运行时模式。

## 改造前问题定位

改造前的 Transparent 版本只有一个 `ForwardTransparent` Pass，状态是 `Cull Off + ZWrite Off`，片元函数通过 `SV_IsFrontFace` 判断正反面。`_BackfaceWeight` 会同时缩放背面透射、颜色和透明度。

这会产生三个直接问题：

1. 正反面在同一个透明 Pass 中竞争，无法保证背面先于正面合成。
2. `SV_IsFrontFace` 只说明三角形朝向摄像机，不说明它是不是最近的正面或最远的背面。
3. `GrabPass` 只包含绘制宝石之前的背景，不包含宝石自身的出口面，因此不能凭它恢复真实厚度。

Unity BIRP 的透明排序主要排序 Renderer，而不是同一个 Mesh 内的三角形或片元；透明材质关闭 ZWrite 也可能产生错误深度顺序。[BIRP 渲染顺序](https://docs.unity.cn/Manual/built-in-rendering-order.html)、[ZWrite](https://docs.unity.cn/6000.3/Documentation/Manual/SL-ZWrite.html)、[透明混合](https://docs.unity.cn/550/Documentation/Manual/SL-Blend.html)

## 视觉目标

双面模式不是为了让用户看到“每一层真实光线”，而是为了让肉眼能稳定区分：

- 正面：承担表面颜色、折射、反射、表面火彩和主要高光。
- 背面：承担可控的内部支撑、较暗或带色的背面轮廓、少量内部火彩。
- 正面和背面叠加后，画面应有明确的前后关系，不出现旋转时突然变亮、整块发灰或背面完全消失。

因此，背面颜色和背面透射必须是独立语义，不能继续用一个总权重包住所有输出。

## 输入与 Inspector 契约

这一部分先固定材质输入和面板职责，再开始改 Shader。原则是：普通用户只需要调一套“正背面分层”参数；重型数据路径有单独的编译开关；诊断只显示当前组分的结果，不建立额外的运行时调试系统。

### 参数分层

#### 1. 基础运行时参数（方案 A）

这些参数始终存在，不申请额外 RenderTexture，也不需要新的关键字：

| 属性 | 类型 | 语义 | 默认值建议 |
|---|---|---|---:|
| `_DoubleSidedMode` | Enum | `正面优先` / `艺术双面` | 正面优先 |
| `_BackfaceColor` | HDR Color | 背面内部支撑和背面边缘的染色 | 白色 |
| `_BackfaceStrength` | Range 0..1 | 背面颜色、内部支撑和允许参与的背面组分总强度 | 0.35 |
| `_BackfaceTransmission` | Range 0..1 | 背面参与屏幕折射的比例，独立于背面颜色 | 0.15 |
| `_BackfaceRoughness` | Range 0..1 | 背面环境支撑的柔化量，不改正面高光 | 0.65 |
| `_FrontBackSeparation` | Range 0..1 | 正面出现时压低背面贡献的艺术强度 | 0.45 |
| `_DoubleSidedDebug` | Enum | `正常` / `仅正面` / `仅背面` / `正背面分色` | 正常 |

早期实验曾使用 `_BackfaceWeight` 和 `_UseDoubleSidedPass`，当前包不再声明这两个属性；现行输入直接使用 `_BackfaceStrength` 和 `_DoubleSidedMode`。新的 HLSL 必须把背面透射、背面加法颜色和背面透明度拆开处理，不能再用一个权重包住完整输出。

这些参数不使用用户贴图遮罩。背面可见度由表面 Alpha、正面层的遮挡估计和 `_FrontBackSeparation` 自动决定；这样避免给难以稳定遮罩的折射出口再增加一张输入图。

#### 2. 背面数据修正（方案 A+，可选编译）

这是独立的重型组分，默认不编译。只有 `_EnableDoubleSidedData` 为 1 时才生成 `_GEM_DOUBLE_SIDED_DATA` 变体并显示以下输入：

| 属性 | 类型 | 语义 | 默认值建议 |
|---|---|---|---:|
| `_EnableDoubleSidedData` | Toggle/Keyword | 是否把背面编码数据接入正面合成 | 关闭 |
| `_BackfaceDataStrength` | Range 0..1 | 数据修正整体影响 | 0.5 |
| `_BackfaceThicknessInfluence` | Range 0..1 | 深度差对折射距离和内部颜色的影响 | 0.35 |
| `_BackfaceExitNormalInfluence` | Range 0..1 | 背面法线对出口折射方向的影响 | 0.25 |
| `_BackfaceDataFallback` | Range 0..1 | 数据无效、屏幕外或精度不足时回退到方案 A 的比例 | 1 |

该组分不增加单独的颜色、火彩或遮罩输入。它只修正厚度、出口方向和背面可见度，输入仍来自当前材质的表面法线、IOR、折射颜色和表面 Alpha。`_DoubleSidedDebug` 在此模式下额外提供 `数据有效性`，用于确认编码是否可采样。第一阶段只在 Inspector 暴露已经接通的方案 A；A+ 的 Shader 路径完成后才显示这一子组分，避免出现无效开关。

#### 3. 深度辅助（方案 B，预留）

方案 B 的 `CommandBuffer + RenderTexture` 不是普通材质输入，不能伪装成一个贴图属性。等运行时辅助模块存在后，再以独立的 `_EnableDoubleSidedDepth` 编译开关接入；材质仍复用 `_BackfaceThicknessInfluence`、`_BackfaceExitNormalInfluence` 和 `_BackfaceDataFallback`，避免为 A+ 和 B 各造一套参数。

### Inspector 布局

双面功能移动到“表面与透明”面板，紧跟“屏幕折射”，因为它改变折射的正背面合成；“反射与高光”只保留反射和高光。

```text
表面与透明
  表面
  表面法线
  屏幕折射
  正背面合成                         [说明] [预设]
    双面模式                         [正面优先 ▼]
    背面颜色                         [HDR]
    背面强度                         [滑条] [数值]
    背面透射                         [滑条] [数值]
    背面粗糙度                       [滑条] [数值]
    正背面分离                       [滑条] [数值]
    背面数据修正                     [未编译/已编译] [?] [预设]
      启用背面数据修正               [勾选]
      数据修正强度                   [滑条] [数值]
      厚度影响                       [滑条] [数值]
      出口法线影响                   [滑条] [数值]
      数据失效回退                   [滑条] [数值]
    正背面诊断                       [正常 ▼]
```

面板行为约定：

- `正背面合成` 是普通组分，标题栏提供说明按钮和三项预设：`默认`、`禁用`、`仅启用此组分`。这里的 `禁用` 只把 `_DoubleSidedMode` 设为 `正面优先`，保留用户调好的背面参数，也不改变任何编译状态。
- `背面数据修正` 是重型子组分，标题栏显示 `未编译` 或 `已编译`。未编译时只显示说明和编译状态；已编译后才显示启用勾选及四个修正参数。编译开关关闭不会影响方案 A。
- 组分说明使用现有的简短信息框，只说明“本组分做什么、受哪些现有输入影响、是否有额外成本”。不加入逐像素统计、GPU 计时或复杂调试窗口。
- 诊断下拉只改变当前材质输出：仅正面、仅背面、正背面分色和数据有效性，不写入额外缓冲，也不改变编译变体数量。
- 每个行标题和控件使用固定的标签列、控件列、动作列宽度；动作列只放 `?` 和 `预设`，不再把状态文字、说明文字和按钮挤在同一行，避免窄 Inspector 重叠。

### 预设语义

预设只负责快速进入可比较的状态，不保存一套隐藏的“调试配置”：

| 预设 | 基础双面组分 | 背面数据修正 |
|---|---|---|
| 默认 | 使用当前默认值，模式为正面优先 | 编译关闭、未启用 |
| 禁用 | 正面优先，保留背面参数以便重新启用 | 保持原编译状态，不强制卸载变体 |
| 仅启用此组分 | 艺术双面，背面强度恢复默认值 | 若已编译则只启用数据修正，否则保持未编译 |

这样可以独立比较“双面 Pass 本身”和“背面数据修正”的收益，同时不把其他内部组分的编译开关偷偷改掉。

## 方案 A：低成本艺术化双面方案

### 目标

只修改 ShaderLab Pass 和组分合成，不申请额外屏幕纹理。适合作为默认方案，成本可预测，适合 VRC PC。

### Pass 顺序

```text
GrabPass（抓取绘制宝石之前的背景）
    -> Backface Pass：Cull Front，先画背面
    -> Frontface Pass：Cull Back，再画正面
```

两个 Pass 使用同一套顶点输入和材质输入，但使用不同的输出职责：

| Pass | Cull | 主要职责 | 不负责 |
|---|---|---|---|
| Backface | `Front` | 背面颜色、内部支撑、低强度背面火彩 | 主折射、主反射、主要高光 |
| Frontface | `Back` | 表面颜色、屏幕折射、反射、高光、表面火彩 | 再次计算完整背面贡献 |

两个 Pass 均保持 `ZWrite Off`，背面先以预乘 Alpha 混合到当前目标，正面随后覆盖和调制背面。不能依赖同一个 Pass 中的片元顺序。

### 建议参数

第一版只增加必要参数，避免再造一个复杂调试系统：

- `双面模式`：关闭、艺术双面。
- `背面颜色`：HDR 颜色。
- `背面强度`：背面颜色和内部支撑的总强度。
- `背面透射`：背面参与屏幕折射的比例，默认低于正面。
- `背面粗糙度`：让背面环境支撑更柔和，避免与正面高光混在一起。
- `正背面诊断`：正常、仅正面、仅背面、正背面分色。

当前实现已经删除 `_BackfaceWeight`，背面强度只由 `_BackfaceStrength` 控制；新的 HLSL 不用一个权重同时缩放完整透射和所有加法项。

### 低成本方案的视觉处理

- 背面法线翻转只用于背面光照和 Fresnel，不把它当作出口面法线。
- 背面折射只使用低强度背景扰动或代理环境色，避免把同一张 GrabPass 背景重复染亮。
- 正面折射优先使用当前稳定的屏幕采样；遇到屏幕边缘或全反射时使用现有环境回退。
- 背面内部颜色可以使用视线夹角、厚度遮罩和对象空间渐变，但不使用随机像素噪声制造前后关系。
- 高光和表面火彩只在正面 Pass 输出；内部火彩才允许按背面比例参与。

### 成本和限制

- 成本：透明对象增加一次几何绘制，片元组分计算可能执行两次。
- 不需要额外 RenderTexture，不需要 CommandBuffer，不改变测试工程结构。
- 对凸形、切面明确的宝石会明显改善正背面层次。
- 对凹形、互相穿插或同一像素有很多内部切面的模型，仍不能保证任意内部层排序。
- 不能得到真实的出口面深度和出口面法线；因此它是视觉分层方案，不是真实厚度方案。

### 适用判断

只要问题主要是“背面完全和正面混在一起”，优先使用方案 A。它的收益来自确定的绘制顺序和独立的背面语义，不来自增加光线步进。

## 方案 A+：屏幕编码的背面数据修正层

你的思路有明确先例：实时折射通常先得到前/后界面的深度，再在最终正面片元中用深度差估算厚度，并用背面法线修正出口方向。[Real-Time Rough Refraction](https://homepages.inf.ed.ac.uk/ksubr/Files/Papers/RealTimeRoughRefr_I3D_Final.pdf) 和一个现代的多 Pass 折射实现都采用了“背景 + 背面深度 + 正面深度 + 最终合成”的结构。[示例实现](https://blog.lbproject.dev/creating-a-refractive-material-with-chromatic-aberration-in-three-js)

在 BIRP 中，普通 Pass 不能直接把上一 Pass 的颜色当作输入；深度缓冲也不会自动变成可采样的 `_CameraDepthTexture`。常见的旧管线折中是：把背面深度先写到颜色，再通过 GrabPass 采样；更稳妥的方式是用 CommandBuffer 写入独立 RenderTexture。[Unity 讨论中的 BIRP 方案](https://discussions.unity.com/t/does-depth-buffer-update-between-passes/730318)

### 候选结构

```text
GrabPass _GemBackground
    -> BackfaceData Pass：Cull Front，输出编码的背面深度/角度/有效性
    -> GrabPass _GemBackfaceData：抓取临时屏幕数据
    -> Frontface Pass：Cull Back，读取 _GemBackground 与 _GemBackfaceData
    -> Front Correction：逻辑修正层，调整折射距离、出口角度和背面可见度
```

这里的“第三层”建议先实现为正面合成中的逻辑层，而不是再增加一个独立透明绘制。它的职责是：

- 用 `背面深度 - 正面深度` 得到近似厚度。
- 用正面法线、背面法线和 IOR 得到更稳定的折射偏移方向。
- 用正面 Fresnel、前表面 Alpha 和背面有效性，压低被正面遮挡的背面贡献。
- 在厚度无效、屏幕外或背面数据缺失时回退到方案 A。

### 为什么不直接把它做成第三个透明 Pass

如果第三个 Pass 只是再次以 Alpha 混合绘制，它仍然不能读取前两个 Pass 的目标颜色，也无法知道哪个背面片元被正面覆盖。这样只会增加过绘制，不能获得新的几何信息。

真正的第三层应当是“数据修正层”：它读取前/后界面数据后，改变正面最终折射和背面混合，而不是把同一套完整材质再画一遍。

### 屏幕编码版的限制

- `GrabPass` 只能抓取帧缓冲，不能抓取深度缓冲；额外的命名 GrabPass 会增加屏幕拷贝成本。[Unity GrabPass](https://docs.unity.cn/Manual/SL-GrabPass.html)
- 固定名称的 GrabPass 纹理在多个对象使用时可能按帧共享第一次抓取的结果；若改用未命名 GrabPass 以保证逐对象数据，屏幕拷贝成本会明显增加。
- 颜色编码深度会受到目标颜色格式、色彩空间和精度影响，不能把它当作高精度深度纹理。
- 背面数据 Pass 临时覆盖了宝石区域的屏幕颜色，最终正面 Pass 必须始终从 `_GemBackground` 重建背景。
- 同一像素存在多个背面切面时，屏幕编码只能得到一个近似结果；它不是多层排序。
- 因此 A+ 首次只针对单个主宝石或少量回归对象验证，不作为多宝石场景的默认路径。
- 这条路线适合作为实验性增强模式，不能默认开启。

因此，A+ 的定位是“比纯两 Pass 更有内部空间感的 BIRP Shader-only 实验”，不是高质量通用透明方案。

## 方案 B：BIRP 背面深度/法线辅助方案

### 目标

在方案 A 的基础上，为当前摄像机下的宝石记录一组背面界面数据，使正面片元可以获得近似的出口深度、厚度和背面法线。它仍然是艺术化近似，不是多层透明或光线追踪。

### 推荐流程

```text
背景/场景绘制
    -> Backface Depth Pass：Cull Front，写入背面深度
    -> Backface Normal Pass：Cull Front，可选写入背面法线
    -> Frontface Pass：Cull Back，读取背面数据并合成
```

最低实现可以把深度和必要的法线编码到一张屏幕尺寸 RenderTexture；质量更高时再拆成深度纹理和法线纹理。正面片元使用：

```text
近似厚度 = 背面深度 - 正面深度
出口方向 = 背面法线或稳定的代理方向
折射偏移 = 正面法线、出口方向、厚度和艺术强度的组合
```

前后深度差用于折射厚度是实时透明材质中常见的工程化方法；GPU Gems 也采用分层的正面/背面距离和法线来追踪后续反射与折射。[GPU Gems 3：Multiple Reflections and Refractions](https://developer.nvidia.com/gpugems/gpugems3/part-iii-rendering/chapter-17-robust-multiple-specular-reflections-and-refractions)

### BIRP 实现边界

这条路线不能只靠一个普通材质 Shader 完成，需要一个可选的 BIRP 相机级辅助：

- `CommandBuffer` 或等价的相机事件，在透明宝石绘制前建立辅助纹理。
- 明确哪些 Renderer 进入背面深度/法线 Pass，避免把场景其他透明物体混进来。
- 处理多相机、SceneView、后处理和 RenderTexture 尺寸变化。
- 在 Shader 中提供“辅助纹理不可用时回退到方案 A”的路径。

因此，这个方案的代码归属应是独立的 BIRP Runtime 辅助模块，而不是把纹理创建逻辑塞进材质 Editor。

### 建议参数

- `背面深度辅助`：未编译、已编译但关闭、启用。
- `厚度影响`：控制深度差对折射和内部颜色的影响。
- `出口法线影响`：控制背面法线对折射方向的影响。
- `深度失效回退`：回退到方案 A 的强度。
- `辅助纹理降采样`：高成本模式下允许半分辨率或四分之一分辨率。

高成本模式不再增加多个独立的“背面调试系统”；只保留深度、厚度和回退三种诊断输出即可。

### 成本和限制

- 成本：至少增加一次背面几何绘制和一张屏幕纹理；法线辅助会再增加纹理带宽。
- 需要管理相机事件和 RenderTexture 生命周期，测试复杂度明显高于方案 A。
- 只能稳定获得当前视角下的一组近似背面界面，不能解决任意数量内部层。
- 多个透明对象之间仍受 BIRP 透明 Renderer 排序影响。
- VR 双眼需要每眼独立辅助纹理，本阶段明确不支持。

### 适用判断

当方案 A 已经能稳定分离正背面，但折射仍缺少厚度变化、出口方向或切面深度感时，再启用方案 B。它的价值是改善宝石的“内部空间感”，不是替代所有透明排序。

## 明确放弃的方向

- OIT：需要额外合成目标和管线级改造，不符合当前 BIRP 包的边界。
- Dual Depth Peeling：虽然可以处理更多透明层，但需要多轮绘制和深度缓冲 ping-pong，成本与 VRC 目标不匹配。
- 通过 `ZWrite On` 解决透明排序：会遮挡后续透明层，不能作为通用方案。
- 通过增加 `_BackfaceWeight`、Fresnel 或随机噪声继续硬调：只能改变亮度，无法恢复缺失的深度关系。
- 把所有内部切面拆成多个 Renderer：会把模型制作和材质使用成本转嫁给用户。

## 推荐实施顺序

1. 先实现方案 A 的真实背面 Pass 和正面 Pass。
2. 拆分背面颜色、背面强度和背面透射语义，当前契约不保留旧属性迁移。
3. 加入四种最小诊断视图，验证旋转、正视、斜视和屏幕边缘。
4. 在 `DiamondRing*.fbx`、`Diamonds*.obj`、`PearlDiamond.fbx` 上比较方案 A 与当前单 Pass。
5. 如果只需要增强凸形宝石的厚度感，先验证方案 A+ 的屏幕编码数据路径。
6. 如果 A+ 的精度和稳定性不够，再实现方案 B 的可选背面深度/法线辅助。
7. 方案 A+ 和方案 B 默认关闭，辅助数据不可用时必须无缝回退到方案 A。

## 回归标准

- 正视宝石时，背面不再形成一层均匀灰白雾。
- 连续旋转时，正背面亮度变化连续，不出现 Pass 顺序跳变。
- 背面可以通过颜色和强度单独压暗或染色，不影响正面主折射的基本亮度。
- 关闭双面模式后，结果接近现有正面路径。
- 关闭方案 B 后，不产生额外 RenderTexture 或 CommandBuffer 开销。
- 编译开关关闭时，不引入对应的采样、Pass 逻辑和材质 UI。

## 参考实现索引

- 本包当前入口：`Runtime/Shaders/CrystalGemTransparent.shader`。
- 当前透明核心：`Runtime/Shaders/crystal_gem_transparent_core.hlsl`。
- 本机 Poiyomi：`D:\Unity_Project\BreakWarudo\Assets\_PoiyomiShaders`，重点观察背面颜色和 `isFrontFace` 的艺术控制。
- 本机 lilToon：`D:\Unity_Fork\jp.lilxyzw.liltoon-2.3.4`，重点观察 `ltspass_lite_transparent.shader` 的 `FORWARD_BACK`/`FORWARD` 结构和 `lts_gem.shader` 的 BIRP GrabPass。
