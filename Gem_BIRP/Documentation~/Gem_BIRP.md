# HoShader Gem BIRP 用户手册

作者：`Hollow`

`Ho/Gem/BIRP/Crystal Gem Transparent` 是面向 Unity Built-in Render Pipeline 的透明宝石 Shader。它提供折射、固定双面绘制、程序化法线、内部结构、火彩、补光和可选描边。本材质倾向于使用程序化算法模拟宝石切面，尽可能少的使用贴图达到效果，因此参数可能比较难以调整，尽可能使用预设或者在预设的基础上修改。最有价值的贴图输入是使用不同的"光隙"噪声贴图，如果想要更加闪烁的切面可以开启"切面闪烁"

## 1. 开始使用

### 环境要求

- Unity 2021.3.18f1 或更高的 2021.3 版本。
- Built-in Render Pipeline（BIRP）。本包不为 URP 或 HDRP 提供兼容接口。
- Shader Model 4.5 级别的目标平台。

### 创建材质

1. 创建一个 Material。
2. 将 Shader 设置为 `Ho > Gem > BIRP > Crystal Gem Transparent`。
3. 在 Inspector 顶部切换 `中 / EN`。
4. 使用右侧的“预设”菜单选择基础材质，再根据模型和场景微调。

### 导入预设展示场景

在 Package Manager 中选择 `HoShader Gem BIRP`，展开 Samples，然后导入 `Gem Preset Showcase`。Unity 会将展示资源复制到项目的 `Assets/Samples/HoShader Gem BIRP/<版本>/Gem Preset Showcase/`；打开 `Scenes/GemPresetShowcase.unity` 即可查看全部预设的实际效果。展示场景包含 BIRP Post Processing 3.4.0 的 Bloom 配置，可开启 Bloom 预览高亮溢出。

## 2. Inspector 结构

### 表面

表面栏同时包含表面颜色、可见性和基础法线：

| 参数 | 作用 |
| --- | --- |
| 主色 / 主贴图 | 主贴图 RGB 与材质主色相乘，作为基础颜色。|
| 可见性遮罩 (R) | 控制透明覆盖率，也参与背面混合和描边覆盖率。|
| 法线贴图 / 法线强度 | 使用切线空间法线改变折射、反射、高光和光照。|
| 球形法线混合 | 在贴图法线与对象空间球形法线之间插值，适合圆润宝石或缺少法线贴图的模型。|

次级法线是独立的可选组分。它在对象空间生成程序化切面，不改变几何形状、透明度或视差。强度遮罩使用 R 通道；晶胞密度、细节深度、边界柔和度、方向随机度和随机种子共同决定切面法线。

### 透明

#### 屏幕折射

折射从 BIRP 的屏幕背景采样，并根据法线和菲涅尔范围产生屏幕偏移：

| 参数 | 作用 |
| --- | --- |
| 折射率 | 控制折射偏移随材质折射率的变化。|
| 屏幕偏移 | 控制法线造成的屏幕位移。|
| 基础染色 | 将折射画面向主色混合。|
| 折射染色 | 直接乘到采样的背景颜色上。|
| 折射画面对比 | 围绕中灰拉伸折射画面的明暗。1 为中性，较大值增强明暗分离。|
| 色散强度 | 在红、绿、蓝三个屏幕偏移上产生色散。需要先打开“色散”编译开关。|
| 模糊强度 / 模糊半径 | 对折射结果进行固定五点采样模糊。需要先打开“模糊”编译开关。|

折射菲涅尔范围是保留的隐藏材质参数，用于保持既有预设的边缘响应；普通用户不需要调节它。

#### 双面

Shader 始终先绘制正面，再用 `Cull Front` 绘制真实背面。背面复用正面的材质组分，但不重复采样屏幕折射，最后通过 Soft Light 与已绘制的正面合成。

| 参数 | 作用 |
| --- | --- |
| 背面强度 | 控制背面 Soft Light 参与最终画面的比例。|
| 背面明暗分离 | 围绕中灰拉开背面 RGB 的暗部和亮部，决定背面对正面的压暗与提亮力度。|
| 预览背面输入 | 直接查看对比处理后的背面输入，不经过 Soft Light 合成。|

背面强度为零只会让背面视觉不参与，Pass 和屏幕抓取仍然存在。双面结果不会修改正面 Alpha，也不会把颜色强行限制为背面的最小值。

### 宝石光学

#### 内部光隙

内部光隙是对象空间体积步进组分，用主噪声和可选细节噪声生成内部结构、边缘发光和结构颜色。

推荐调参顺序：

1. 在“输出”中调强度遮罩、自发光和结构对比。
2. 在“体积采样”中选择采样空间，调整空间偏移、结构拉伸和结构深度。
3. 在“主光隙”中分配主噪声的密度、对比和强度。
4. 需要细节时打开次级光隙编译开关，再调整细节噪声和细节强度。
5. 最后调整“光路与表面噪声”和辉光遮罩。

采样空间有 `World`、`Local` 和 `LocalOneToOne` 三种模式。冰等具有明显方向性的材质通常适合 LocalOneToOne，并配合结构拉伸 XYZ 形成分层或拉丝。

#### MatCap

MatCap 使用视角相关的 MatCap 贴图补充稳定亮层。强度遮罩读取 R 通道，叠加模式为 Add、Multiply 或 Screen。它不参与内部步进，也不会改变折射背景。

#### 切面闪烁（Flake）

切面闪烁是一个独立的可选编译组分，参考 [Unlit WF Gem 的 Flake 介绍](https://signyamo.blog/unlitwf_gem/) 的思路，用视角空间的双重棋盘格调制当前宝石颜色。它不需要额外贴图；实际模型的硬边/切面法线越清晰，切面分区越明显。正面和背面使用独立尺度，因此背面可以保持更细的细节，并且会在固定双面 Pass 中正常可见。

#### 絮状杂质

絮状杂质沿对象内部射线进行体积采样。当前模式为：

- `Marble`：软性的分层云纹。
- `Veins`：带有条带扰动的脉络结构。

密度、深度、锐度和颜色变化控制形态；流动速度、流动强度和相位控制动画。采样空间决定纹理是否随世界、对象或对象一比一尺度移动。

#### 内部焦散

内部焦散使用对象空间的程序化噪声沿视线步进，在内部累计出焦散信号，再通过渐变和 HDR 颜色输出。它独立于内部光隙、絮状杂质和火彩。

密度、锐度、阈值和流速控制形状；主光方向影响用于让焦散随主光和阴影变化。焦散渐变读取横向 U 坐标，V 坐标固定在中部。

#### 火彩

火彩编译开关控制火彩总组分。它包含四个互相叠加的层：

- 切面火彩：根据逐面随机方向生成表面闪光。
- 高光火彩：根据主光和附加光生成高光响应。
- 折射火彩：额外的高成本内部折返和三色采样，需要单独打开内部折射火彩开关。
- 闪烁：独立的多边形 Voronoi 闪烁层，仍共享火彩总编译开关。

四层共享火彩总强度遮罩、HDR 颜色、饱和度和色相偏移。
内部折返次数、折返法线频率、环境火彩、屏幕透射火彩和内部阈值只影响折射火彩。
闪烁的多边形尺度、密度、间隙、边缘柔和度、颜色变化和速度只影响闪烁层。

### 光照

#### 主体光照与阴影

主体明暗由 BIRP 主光、环境底光和实时阴影共同决定，并同时用于正面和背面。主体明暗强度控制这套光照对基础透射的影响；接收阴影强度控制阴影衰减。

投射阴影开关控制独立的 ShadowCaster Pass。投影裁剪阈值使用可见性遮罩 R 通道裁剪投影边界。

#### 补光 1 / 补光 2

两路补光使用同一套补光模型，但所有材质参数完全独立。补光方向以主光和球谐天光为基础，绕摄像机 Z 轴旋转；视角旋转范围为完整一圈。

#### 反射与高光

反射从 BIRP 环境反射探针采样，粗糙度决定采样 MIP；反射染色和强度遮罩控制输出。高光使用主光、附加光和菲涅尔生成低成本亮层，支持独立强度遮罩。

### 渲染设置

#### 描边
| 参数 | 作用 |
| --- | --- |
| 描边厚度遮罩 (R) | 控制每个顶点或像素的描边宽度。|
| 描边宽度 | 控制外扩距离。|
| 颜色与透明度 | 控制描边 HDR 颜色和 Alpha。|
| 视角厚度修正 | 修正轮廓接近侧面时的视觉厚度。|
| 顶点色用途 | `None` 不读取顶点色；`VertexR` 使用 R 控制宽度；`VertexRGBA` 使用 RGB 作为外扩方向、A 作为宽度。|
| 主色影响 | 将主贴图颜色混入描边。|
| 灯光颜色影响 | 将主光颜色混入描边。|
| 灯光明暗影响 / 阴影影响 | 让描边响应灯光明暗和实时阴影。|

描边修正数据可由 [HoTools 烘焙顶点色](https://github.com/HollowAmeChan/HoTools/blob/main/Documentation~/13-工作流/5-描边与贴图.md)。先确认该通道没有被其他材质数据占用。

## 3. 纹理通道约定
| 输入 | 使用通道 | 说明 |
| --- | --- | --- |
| 主贴图 | RGB | 表面颜色；Alpha 不作为可见性。|
| 可见性遮罩 | R | 表面覆盖率、背面混合和描边覆盖率。|
| 法线贴图 | RGB | Unity 切线空间法线。|
| 各组分强度遮罩 | R | 内部光隙、MatCap、絮状、焦散、火彩、反射和高光分别使用自己的遮罩。|
| 内部主噪声 / 细节噪声 | R | 内部光隙体积采样。|
| 表面噪声 | R | 内部折射扰动。|
| 渐变 | RGB | 火彩和焦散按 U 采样，V 使用中点。|
| MatCap | RGB | 视角相关亮层。|

## 4. 性能与限制
| 功能 | 主要成本 |
| --- | --- |
| 固定双面 | 正面、背面两个透明 Pass，以及两次屏幕抓取流程。 |
| 屏幕折射 | 基础折射 1 次背景采样；色散 3 次；模糊 5 个位置，叠加色散时最多 15 次。 |
| 内部光隙 | 每个像素最多 8 个体积步进；启用细节噪声时每步增加一组三向采样。 |
| 絮状杂质 | 每个像素最多 24 个内部步进。 |
| 内部焦散 | 每个像素 12 个程序化体积步进。 |
| 内部折射火彩 | 多个光谱分支、环境反射和屏幕采样，火彩中最昂贵的层。 |
| 描边 | 一个额外的轮廓 Pass，默认不编译。 |
## 5. 常见问题

### 折射看起来是黑色

这是合法的屏幕折射结果。Shader 不再用环境颜色或最低亮度把黑色背景补亮；请先检查场景背景、GrabPass 排序、摄像机视口和屏幕偏移。

### 双面没有明显效果

提高背面强度，再调整背面明暗分离。对比值接近中性时，Soft Light 的调制会很弱；“预览背面输入”可以确认背面组分本身是否生成。

---

# HoShader Gem BIRP User Guide (English)

Author: `Hollow`

`Ho/Gem/BIRP/Crystal Gem Transparent` is a transparent gemstone Shader for Unity's Built-in Render Pipeline. It provides refraction, fixed double-sided rendering, procedural normals, internal structure, fire, fill lights, and optional outline rendering. The material favors procedural algorithms over texture inputs, so start from a bundled preset whenever possible. The most useful texture input is a custom internal-field noise texture; enable `Facet Flake` when a stronger faceted sparkle is needed.

## 1. Getting Started

### Requirements

- Unity 2021.3.18f1 or a later 2021.3 release.
- Built-in Render Pipeline (BIRP). URP and HDRP are not supported.
- A target platform with Shader Model 4.5 or newer.

### Create a Material

1. Create a Material.
2. Set its Shader to `Ho > Gem > BIRP > Crystal Gem Transparent`.
3. Switch the Inspector language with `中 / EN`.
4. Use the `Presets` menu at the top to apply a base material, then tune it for the model and scene.

### Import the Showcase Scene

In Package Manager, select `HoShader Gem BIRP`, expand **Samples**, and import `Gem Preset Showcase`. Unity copies the sample to `Assets/Samples/HoShader Gem BIRP/<version>/Gem Preset Showcase/`. Open `Scenes/GemPresetShowcase.unity` to view every preset. The scene includes the BIRP Post Processing 3.4.0 Bloom setup; enable Bloom for the intended presentation.

## 2. Inspector Layout

### Surface

The Surface panel contains the base color, visibility, and normal inputs:

| Parameter | Purpose |
| --- | --- |
| Main color / Main texture | Multiplies the texture RGB by the material color to produce the base color. |
| Visibility mask (R) | Controls surface coverage and also participates in backface and outline coverage. |
| Normal map / Normal strength | Changes refraction, reflection, highlights, and lighting through a tangent-space normal. |
| Spherical normal blend | Interpolates between the texture normal and an object-space spherical normal. |


Secondary Normal is an independent optional component. It generates procedural faceted normals in object space without changing geometry, transparency, or parallax. Its strength mask uses the R channel; cell density, detail depth, boundary softness, direction randomness, and seed determine the result.

### Transparency

#### Screen Refraction

Refraction samples the BIRP screen background and offsets it using the normal and Fresnel range:

| Parameter | Purpose |
| --- | --- |
| Index of refraction | Controls the refraction response to the material IOR. |
| Screen offset | Controls the screen displacement caused by the normal. |
| Base tint | Blends the refracted image toward the main color. |
| Refraction tint | Multiplies the sampled background color. |
| Refracted image contrast | Expands or compresses contrast around middle gray. `1` is neutral. |
| Dispersion strength | Uses separate red, green, and blue offsets. Enable the `Dispersion` compile switch first. |
| Blur strength / radius | Applies a fixed five-sample blur. Enable the `Blur` compile switch first. |


The refraction Fresnel range is a hidden compatibility parameter retained for existing presets. It is not intended for normal user adjustment.

#### Double-Sided

The Shader draws the front face first, then draws the real back face with `Cull Front`. The back face reuses the complete front-face component set, skips a second screen-refraction sample, and is finally composited with the front face through Soft Light.

| Parameter | Purpose |
| --- | --- |
| Backface strength | Controls the contribution of the backface Soft Light result. |
| Backface tonal separation | Expands the dark and bright portions of the backface RGB before compositing. |
| Preview backface input | Shows the processed backface before Soft Light compositing. |


Zero backface strength only removes the backface's visual contribution. The pass and screen capture still exist. The result does not modify front-face alpha or clamp the color to the backface minimum.

### Gem Optics

#### Internal Field

Internal Field is an object-space volume-stepping component. It combines a main noise texture and optional detail noise to generate internal structure, edge emission, and structure color.

Recommended order:

1. Set strength mask, emission, and structure contrast in **Output**.
2. Choose the sampling space and adjust offset, stretch, and depth in **Ray Path**.
3. Tune main-noise density, contrast, and strength in **Main Field**.
4. Compile Secondary Field when detail is needed, then tune its noise and strength.
5. Finish with surface noise and the glow controls.

Sampling spaces are `World`, `Local`, and `LocalOneToOne`. Directional materials such as ice usually benefit from `LocalOneToOne` combined with XYZ stretch to create layers or strands.

#### MatCap

MatCap adds a stable view-dependent highlight layer. Its strength mask reads the R channel, and its blend modes are `Add`, `Multiply`, and `Screen`. It does not participate in internal stepping and does not change the refraction background.

#### Facet Flake

Facet Flake is an independent optional compile component inspired by the Flake approach in [Unlit WF Gem](https://signyamo.blog/unlitwf_gem/). It uses view-space dual checker modulation to add faceted sparkle without an extra texture. Clear hard edges and faceted normals produce clearer regions. Front and back scales are independent, so the back face can retain finer detail while remaining visible in the fixed double-sided pass.

#### Inclusions

Inclusions are sampled along an internal object-space ray. The current modes are:

- `Marble`: soft layered cloud patterns.
- `Veins`: banded vein structures with directional distortion.

Density, depth, sharpness, and color variation control the shape. Flow speed, flow strength, and phase animate it. Sampling space controls whether the pattern follows world space, object space, or one-to-one object scale.

#### Internal Caustics

Internal Caustics step procedural object-space noise along the view ray and accumulate a caustic signal. The result is output through a ramp and HDR color and is independent of Internal Field, Inclusions, and Fire.

Density, sharpness, threshold, and flow speed control the shape. Key Light Influence lets the signal respond to the main light and shadows. The ramp is sampled along U with V fixed at the center.

#### Fire

The Fire compile switch controls the fire component. It contains four additive layers:

- Facet Fire: surface flashes from per-facet random directions.
- Highlight Fire: highlight response from the main and additional lights.
- Refraction Fire: high-cost internal spectral bounces and RGB sampling; it requires the Internal Refraction Fire switch.
- Sparkle: an independent polygonal Voronoi sparkle layer that shares the total Fire compile switch.

All four layers share the total strength mask, HDR color, saturation, and hue offset. Bounce count, bounce normal frequency, environment fire, screen-transmission fire, and the internal threshold only affect Refraction Fire. Polygon scale, density, gap, edge softness, color variation, and speed only affect Sparkle.

### Lighting

#### Body Lighting and Shadows

Body lighting combines the BIRP main light, ambient fill, and real-time shadows and is shared by the front and back faces. Body Lighting Strength controls its influence on base transmission; Shadow Receive Strength controls shadow attenuation.

The Cast Shadows switch controls the independent ShadowCaster pass. Caster Cutoff clips the shadow boundary using the visibility-mask R channel.

#### Fill Light 1 / Fill Light 2

The two fill lights use the same model but have completely independent material parameters. Their directions are based on the main light and spherical-harmonic ambient light, then rotate around the camera Z axis. View Rotation covers a full turn.

#### Reflection and Highlight

Reflection samples the BIRP environment probe; roughness selects the mip level. Reflection tint and the strength mask control its output. Highlight uses the main light, fill lights, and Fresnel to produce a low-cost bright layer with its own strength mask.

### Rendering Settings

#### Outline

| Parameter | Purpose |
| --- | --- |
| Thickness mask (R) | Controls outline width per vertex or pixel. |
| Width | Controls the outward offset. |
| Color & opacity | Controls the HDR outline color and alpha. |
| View thickness correction | Corrects apparent thickness near grazing angles. |
| Vertex Color Usage | `None` ignores vertex colors; `Vertex R` controls width with R; `Vertex RGBA` uses RGB for the expansion direction and A for width. |
| Main Color Influence | Mixes the main texture color into the outline. |
| Light Color Influence | Mixes the main-light color into the outline. |
| Light Contrast / Shadow Influence | Makes the outline respond to light contrast and real-time shadows. |


The outline vertex-color correction follows the contract used by lilToon. The required baked vertex colors can be produced with the vertex-color baking tools in [HoTools](https://github.com/HollowAmeChan/HoTools).

## 3. Texture Channel Contract

| Input | Channel | Description |
| --- | --- | --- |
| Main texture | RGB | Surface color; alpha is not used for visibility. |
| Visibility mask | R | Surface coverage, backface compositing, and outline coverage. |
| Normal map | RGB | Unity tangent-space normal. |
| Component strength masks | R | Independent masks for Internal Field, MatCap, Inclusions, Caustics, Fire, Reflection, and Highlight. |
| Internal main/detail noise | R | Internal Field volume sampling. |
| Surface noise | R | Internal refraction perturbation. |
| Ramp | RGB | Fire and Caustics sample U and use the midpoint of V. |
| MatCap | RGB | View-dependent highlight layer. |

## 4. Performance and Limits

| Feature | Main cost |
| --- | --- |
| Fixed double-sided rendering | Two transparent passes and two screen-capture operations. |
| Screen refraction | One background sample for base refraction; three for dispersion; five for blur; up to fifteen when combined. |
| Internal Field | Up to eight volume steps per pixel; detail noise adds a three-axis sample per step. |
| Inclusions | Up to twenty-four internal steps per pixel. |
| Internal Caustics | Twelve procedural volume steps per pixel. |
| Refraction Fire | Multiple spectral branches, environment reflection, and screen sampling; the most expensive Fire layer. |
| Outline | One additional outline pass; disabled at compile time by default. |

## 5. Troubleshooting

### Refraction Looks Black

This is a valid screen-refraction result. The Shader no longer brightens black backgrounds with an environment color or minimum luminance. Check the scene background, GrabPass ordering, camera viewport, and screen offset.

### Double-Sided Rendering Has Little Visible Effect

Increase Backface Strength and then adjust Backface Tonal Separation. Soft Light is subtle near a neutral contrast value. Use Preview Backface Input to verify that the backface component itself is producing a signal.
