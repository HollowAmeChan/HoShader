# 滤镜时间轴参数速查

[按时间控制 Ho 后处理](PostTimeline.md) · [效果目录与遮罩](Effects.md) · [三层转场样例](PostFilterCue.example.json)

在[实际参与渲染的 Volume 上导出清单](PostTimeline.md#接入已有相机)。用 `layerId` 指向具体图层，或在第 2 版表里用 `bindingKey` 引用该列表的用途备注。把下表的英文枚举填进 `effect`，选一个参数名填进 `field`。同名滤镜可重复挂载。每种内置普通滤镜都有 `intensity`，范围 0 到 1，表中省略。RTDI、RTGI、自定义材质、表面材质和被材质或 Shader 覆盖的层保持只读。

- 下面列出 50 种滤镜默认通道的参数名。`value` 和 `to` 都写数组。×2、×3 表示分量数，° 表示沿短弧插值。这些标记不写入字段名。
- 连续参数的片段可用 `set`、`add`、`subtract` 或 `multiply`。见[跨舞台与相对运算](PostTimeline.md#在不同舞台复用同一张表)。
- 离散参数只写整数 `value`，括号内是范围。开关用 0 或 1。可连续调节的数值范围、初始值和 `activeInMode` 以本次导出的清单为准。一个片段可以切换模式，另一条轨道可同时写入该模式的参数。
- `tintLinear` 只改工作空间 RGB，`tintAlpha` 单独改透明度。多个分量组成一条轨道时，保留不想改的分量要把它们的原值一起填入。
- `SphereFog` 的均匀模式可写 `edgeSoftness`。启用「抛物线密度」后，改用 `depthTint`、`depthDensity`、`depthLimit` 控制远景雾，密度按每米计算。模型在图层中选择，详细定义见[局部球雾和远景雾](Post.md#局部球雾和远景雾)。

## 三秒转场

按顺序添加「渐变」「镜头光晕」「电影黑边」，保留新建时的模式，启用三层并将各自的图层强度设为 0。把[样例](PostFilterCue.example.json)里的 `wash-id`、`flare-id`、`bars-id` 替换为这三层的真实 ID。

使用 30 fps。第 30 帧起渐变与黑边淡入。第 42 帧起光晕从左上向右移动，角度从 165° 经 180° 到 −165°。第 72 帧星芒由 4 条切换到 6 条，黑边从最大裁切量开始回收。第 120 帧三层回到原强度。可直接跳到第 72 帧检查，再退回第 29 帧核对原图。

## 角色边缘与受光

| 滤镜 | 可渐变参数 | 离散参数 |
| --- | --- | --- |
| 边缘光 `EdgeLight` | `tintLinear`×3、`width`、`brightness`、`contrast`、`opacity`、`angle`°、`outerWidthPx`、`outerAmount`、`surfaceWeight`、`depthWeight`、`depthSensitivity`、`directionInfluence` | `mode`（0–3） |
| 轮廓 `Outline` | `tintLinear`×3、`tintAlpha`、`widthPx`、`depthWeight`、`normalWeight`、`threshold`、`softness`、`depthSensitivity`、`normalSensitivity`、`opacity` | — |
| 选区双层轮廓 `RegionOutline` | `tintLinear`×3、`mainWidthPx`、`mainOffsetPx`、`secondaryWidthPx`、`secondaryOffsetPx`、`secondaryColor`×3、`secondaryOpacity` | — |
| 后期打光 `PostLighting` | `brightness`、`opacity`、`angle`°、`gradientWidth`、`gradientOffset`、`normalInfluence`、`center`×2、`radius`、`softness`、`litColor`×3、`unlitColor`×3、`shadowAmount`、`matcapFocus` | `invertMatcap`（0–1） |
| 投影 `DropShadow` | `tintLinear`×3、`distance`、`angle`°、`opacity`、`softnessPx`、`spreadPx` | — |

- `EdgeLight.mode` 的 0 至 3 依次为单向、双向、单向锐化、双向锐化。外扩要同时给 `outerWidthPx` 和 `outerAmount` 正值。`DropShadow` 的 `distance` 是归一化距离。
- `RegionOutline` 需要选区。`PostLighting` 先在图层选平面渐变、径向或 MatCap。角色根节点上的独立补光使用[角色灯光表](PostTimeline.md#按角色调灯)。

## 景深、镜头与空间

「分层圆斑」、前景覆盖率、镜头散焦系数、镜头前景倍率和雾的「在透明物前应用」保存在图层上。它们没有单独的时间表字段。分层时 `foregroundSpreadPx` 不参与合成。手动范围中的镜头散焦系数大于 0 且分层生效时，清晰带、前后过渡、半径比例和 `blurCurve` 暂停生效。可用 `focusDistance` 或跟焦目标配合 `maxRadius` 调焦。

| 滤镜 | 可渐变参数 | 离散参数 |
| --- | --- | --- |
| 速度模糊 `MotionBlur` | `shutterAngle`、`maxLengthPx`、`faceProtection`、`minMotionPx`、`depthTolerance` | `sampleCount`（2–32） |
| 景深 `DepthOfField` | `tintLinear`×3、`gaussianStart`、`gaussianEnd`、`focusDistance`、`focusOffset`、`focalLength`、`aperture`、`maxRadius`、`cocGain`、`foregroundBoost`、`backgroundBoost`、`bladeCurvature`、`bokehThreshold`、`bokehKnee`、`bokehGain`、`bokehExposure`、`bokehHardness`、`bokehDispersion`、`bladeAngle`°、`blurCurve`、`nearClear`、`farClear`、`nearFalloff`、`farFalloff`、`nearLimit`、`farLimit`、`foregroundSpreadPx` | `bladeCount`（3–9） |
| 光斑变焦 `BokehZoomBlur` | `tintLinear`×3、`focusDistance`、`focusOffset`、`focalLength`、`aperture`、`zoom`、`bokehThreshold`、`bokehKnee`、`bokehExposure`、`center`×2、`decay`、`cocGain`、`foregroundBoost`、`backgroundBoost`、`blurCurve`、`bladeCurvature`、`bladeAngle`°、`bokehDispersion`、`bokehGain`、`clearRange` | `focusMode`（0–1）、`bladeCount`（0–12） |
| 光圈模糊 `IrisBlur` | `radius`、`center`×2、`centerSize`、`softness` | — |
| 镜头光晕 `LensFlare` | `tintLinear`×3、`center`×2、`angle`°、`axisLength`、`coreSize`、`haloSize`、`starLength`、`ghostIntensity`、`ghostSpacing`、`ringIntensity`、`dispersion`、`streak`、`exposure` | `starCount`（2–8）、`blendMode`（0–2） |
| 镜头畸变 `Fisheye` | `amount`、`radialCenter`×2、`radialAmount`、`radialZoom` | — |
| 天光丁达尔 `SkyTyndall` | `tintLinear`×3、`radius`、`threshold`、`softKnee`、`skyExposure`、`center`×2、`decay`、`foregroundSuppression`、`normalInfluence`、`skyGain`、`occlusionPower`、`opacity`、`skyAlphaPower`、`jitter`、`angle`°、`sampleWeight`、`blurPx`、`dither` | `fixedDirection`（0–1）、`ditherMode`（0–2） |
| 深度雾 `DepthFog` | `tintLinear`×3、`density`、`maxAmount`、`startDistance`、`endDistance`、`farColor`×3、`farMix`、`desaturation`、`heightBase`、`heightHardness`、`heightAmount`、`heightColor`×3、`skyAmount`、`dither` | `distanceMetric`（0–2） |
| 局部球雾 `SphereFog` | `tintLinear`×3、`centerWS`×3、`radius`、`density`、`maxAmount`、`edgeSoftness`、`skyDistance`、`depthTint`×3、`depthDensity`、`depthLimit` | — |

- `BokehZoomBlur.focusMode` 选 0 用 `focusDistance`，选 1 使用图层预先指定的目标，加上 `focusOffset`。两者单位均为米。找不到目标时回到手动距离。`clearRange` 是对焦带半宽。`bladeCount` 小于 3 时不使用多边形光圈。普通景深有自己的对焦设置。
- `BokehZoomBlur`、`IrisBlur`、`LensFlare` 的中心按面板写，`[-1,-1]` 在左下，`[0,0]` 在正中。`IrisBlur.radius` 写 0 时整层不再降采样。`RGBBlurV2` 可以分别调三色的模糊量。
- `SkyTyndall` 要先在表面缓冲里开启天空采集。`fixedDirection` 设 0 用 `[0,1]` 范围的中心，设 1 用 `angle`，0° 向右，90° 向上。`ditherMode` 的 0、1、2 分别为蓝噪声、半调、关闭。要完全关闭抖动用 2。
- [速度模糊](PostTimeline.md#速度模糊参数)的快门角表示曝光时长。`shutterAngle` 写 0 到 360 会经过 180。

## 调色与混合

「发光」的金字塔叠加模式沿用 `radius` 表示扩散范围，`diffusionEV` 调回加间距，`gain` 是线性强度。「发光类型」和「层数上限」在图层中设置，星芒的数量、方向、长度、衰减和色散仅在星芒模式生效。

| 滤镜 | 可渐变参数 | 离散参数 |
| --- | --- | --- |
| 自动白平衡 `AutoWhiteBalance` | `tintLinear`×3、`temperature`、`tint` | — |
| 舞台调色与双软光 `StageGrade` | `exposureEV`、`contrast`、`saturation`、`edgeEV`、`filter`×3、`shadows`×3、`midtones`×3、`highlights`×3、`shadowRange`×2、`highlightRange`×2、`peakProtection`、`lightACenter`×2、`lightARadius`×2、`lightAAngle`°、`lightAFalloff`、`lightAInner`×3、`lightAOuter`×3、`lightAInnerGain`、`lightAOuterGain`、`lightBCenter`×2、`lightBRadius`×2、`lightBAngle`°、`lightBFalloff`、`lightBInner`×3、`lightBOuter`×3、`lightBInnerGain`、`lightBOuterGain` | — |
| 调色 `ColorGradingCustom` | `lift`×3、`liftLevel`、`gamma`×3、`gammaLevel`、`gain`×3、`gainLevel`、`shadows`×3、`shadowsLevel`、`midtones`×3、`midtonesLevel`、`highlights`×3、`highlightsLevel`、`shadowLimit`、`highlightLimit` | — |
| 色阶 `LevelAdjustment` | `inputBlack`、`inputWhite`、`gamma`、`outputBlack`、`outputWhite`、`channelInputBlack`、`channelInputWhite`、`channelGamma`、`channelOutputBlack`、`channelOutputWhite` | `channel`（0–3） |
| 渐变 `Gradient` | `radius`、`softness`、`opacity`、`offset`×2、`angle`°、`scale`×2、`resolutionScale`、`dither`、`startColor`×3、`startAlpha`、`endColor`×3、`endAlpha`、`endOffset`×2、`ellipseAspect` | `mode`（0–7）、`invert`（0–1）、`curve`（0–4）、`mirror`（0–1）、`linearInterpolation`（0–1）、`aspectCorrection`（0–1） |
| 中心色彩校正 `CenterColorCorrection` | `saturation`、`brightness`、`contrast`、`radius`、`softness`、`center`×2、`opacity`、`hue`° | `invert`（0–1） |
| 发光 `Glow` | `tintLinear`×3、`threshold`、`softKnee`、`radius`、`diffusionEV`、`starLengthPx`、`starAttenuation`、`starDispersion`、`gain`、`saturation`、`opacity`、`starAngle`° | `starCount`（1–6） |
| 色调映射 `ToonMap` | `black`、`toeEnd`、`shoulderStart`、`toePower`、`shoulderPower` | — |
| 暗角 `VignetteCustom` | `center`×2、`radius`、`softness`、`dispersion` | `stretch`（0–1）、`dispersionEnabled`（0–1） |
| 柔焦扩散 `SoftDiffusion` | `radiusPx`、`contrastLimit`、`power`、`mix`、`shadowProtection` | — |
| 锐化 `SharpenBefore` | `sharpen` | — |

- `LevelAdjustment.channel` 的 0 调整 RGB，读 `gamma` 等五项。1、2、3 分别选红、绿、蓝，使用同一套 `channelGamma` 等五项。切换通道后上一套的参数仍保留。需要不同通道同时生效时叠加图层。
- `Gradient.mode` 的 0 至 3 依次为单色、线性、圆形、椭圆，4 至 7 为两点线性、径向、椭圆、锥形。`offset` 以画面中心为原点，两点模式下表示 A 点，`endOffset` 表示 B 点。两点通常取 −2 到 2。`curve` 从 0 到 4 为线性、平滑两端、缓入起点、缓入终点、更平滑。
- `startColor` 和 `endColor` 是显示空间 RGB，各分量 0 到 1。`linearInterpolation` 控制一张画面内两色之间的过渡。两帧之间始终对指定的三个数分别混合。单色模式默认使用终点色，反转后使用起点色。
- `CenterColorCorrection.center` 用 −1 到 1，`VignetteCustom.center` 用 0 到 1。暗角在着色通道还会提供 `tintLinear`。`StageGrade` 的两盏软光各自用 `lightA`、`lightB` 开头的字段。

## 叠图、光束与粒子

| 滤镜 | 可渐变参数 | 离散参数 |
| --- | --- | --- |
| 图标显示 `LogoOverlay` | `tintLinear`×3、`tintAlpha`、`logoNCenter`×2、`logoNSize`、`logoNOpacity` | `logoNOrder`（0–7） |
| 电影黑边 `CinematicBars` | `tintLinear`×3、`tintAlpha`、`aspect`、`crop`、`softnessPx` | — |
| 天气 `Weather` | `tintLinear`×3、`spawnRate`、`opacity`、`focusDistance`、`blurAmount`、`blurSoftness`、`blurCurve`、`speed`、`count`、`size`、`randomness`、`depthSpread`、`verticalVariation`、`shimmer`、`drift` | `type`（0–3）、`blendMode`（0–3） |
| 粒子 `Particle` | `tintLinear`×3、`spawnRate`、`opacity`、`fadeSpeed`、`angle`°、`speed`、`directionStrength`、`center`×2、`drift`、`swayFrequency`、`turbulence`、`randomness`、`size`、`rotation`°、`sizeRandom`、`rotationRandom`、`hueRandom`、`saturation`、`value`、`brightnessRandom`、`motionNoise`、`noiseFrequency`、`rotation3D`、`depthLayers`、`foregroundScale`、`foregroundBlur`、`backgroundBlur`、`fadeSoftness`、`fadeAngle`°、`fadeStrength`、`fadeRange` | `count`（1–32）、`directionMode`（0–1）、`blendMode`（0–3）、`fadeInvert`（0–1）、`fadeMode`（0–1） |
| 集中线 `SpeedLines` | `tintLinear`×3、`tintAlpha`、`centerBlank`、`coverage`、`density`、`width`、`lengthVariation`、`softness`、`speed`、`flicker`、`seed`、`layerAmount`、`backgroundDarken`、`cadence`、`brokenAmount` | — |
| 天空神光 `SkyGodRays` | `tintLinear`×3、`tintAlpha`、`center`×2、`blurAmount`、`exposure`、`width`、`height`、`contrast`、`brightness`、`chromaticStrength`、`falloffPx`、`evolutionSpeed`、`seed`、`maskSoftness`、`colorDodge` | — |

- `LogoOverlay` 中的 `N` 换成 1 到 8，例如 `logo8Center`。槽位先分配贴图。中心坐标 0 到 1 在画面内，可写 −1 到 2 从画外进入。大小按画面高度计算，排序从 0 到 7，小的先画。自动宽高比与贴图继续由图层控制。
- `Weather.type` 的 0 至 3 对应雨、雪、烟雾、灰尘。天气的 `count` 是连续倍数，粒子的 `count` 是整数数量。两者的 `blendMode` 顺序都是正常、加亮、滤色、柔光。
- `Particle.directionMode` 选 0 走直线并使用角度，选 1 用放射中心。`fadeMode` 选 0 为方向渐隐，选 1 为中心渐隐。`SkyGodRays` 是屏幕生成的光束，中心可以写到 −0.25 或 1.25，无需天空采集。
- 天气、粒子等使用绝对时间。改变速度时会用当前时间重新计算位置，可能发生相位跳变。要平滑退场可以改生成率、不透明度或整层强度。

## 成像风格与印刷

| 滤镜 | 可渐变参数 | 离散参数 |
| --- | --- | --- |
| 桑原 `Kuwahara` | `tintLinear`×3、`edgeThreshold`、`edgeStrength`、`noise` | `radius`（1–10）、`posterSteps`（0–32） |
| 视频游戏 `DitheringCustom` | `resolutionScale`、`shadowColor`×3、`midtoneColor`×3、`highlightColor`×3、`mix` | `mode`（0–1）、`grid`（0–1）、`brightnessSteps`（2–16）、`redSteps`（2–32）、`greenSteps`（2–32）、`blueSteps`（2–32） |
| 蓝噪色块 `BlueNoise` | `tintLinear`×3、`mix`、`cellSizePx`、`jitter`、`averaging`、`edgeWidthPx`、`edgeOpacity` | `mode`（0–3）、`posterSteps`（2–32） |
| 渐变映射 `GradientMap` | `blackPoint`、`whitePoint`、`dither` | `inputSource`（0–6）、`invert`（0–1）、`bands`（0–16） |
| 网点 `Halftone` | `tintLinear`×3、`blackPoint`、`whitePoint`、`cellSizePx`、`angle`、`softness`、`paperColor`×3、`inkLimit`、`jitter`、`diamondAspect`、`dither` | `mode`（0–4）、`inputSource`（0–6）、`darkInk`（0–1）、`composite`（0–3）、`bayerSizeIndex`（0–3） |
| 像素化 `Pixelize` | `resolutionScale` | — |

- `Kuwahara` 的有效半径由固定质量限制为 3、6 或 10。`DitheringCustom.mode` 选 0 用亮度阶数和三种明暗色，选 1 用三色阶数与混合量。`BlueNoise.mode` 的 0 至 3 为 Voronoi、柔和马赛克、彩窗、海报，海报会读取 `posterSteps`。
- `GradientMap` 与 `Halftone` 的 `inputSource` 从 0 到 6 为亮度、红、绿、蓝、最大值、平均值、饱和度。渐变映射使用已有色标，`bands` 从 2 开始分段。
- `Halftone.mode` 的 0 至 4 为拜耳、圆点、方点、菱形、线条。`bayerSizeIndex` 的 0 至 3 对应边长 2、3、4、8。`composite` 的 0 至 3 为叠墨、双色、乘算、遮罩原色。网角按 0 到 180 的数值变化。

## 镜头材质、通道与时间

| 滤镜 | 可渐变参数 | 离散参数 |
| --- | --- | --- |
| 棱镜破碎 `PrismFracture` | `center`×2、`radius`、`softness`、`fracture`、`dispersion`、`shardCount`、`rotation`°、`highlight`、`seed` | — |
| 玻璃 `Glass` | `tintLinear`×3、`tintAlpha`、`center`×2、`size`×2、`rotation`°、`cornerRadius`、`blurRadiusPx`、`edgeWidthPx`、`softnessPx`、`displacementPx`、`edgeMultiply`、`opacity` | `shape`（0–2）、`polygonSides`（3–12）、`displacementEnabled`（0–1） |
| 湍流置换 `Distortion` | `edgeFade`、`axisInfluence`×2、`flowStrength`、`tiling`×2、`velocity`×2 | — |
| 通道模糊 `RGBBlurV2` | `redBlur`、`greenBlur`、`blueBlur` | — |
| RGB 分离 `RGBSplit` | `amount`、`angle`°、`redAngle`°、`greenAngle`°、`blueAngle`°、`cadence`、`duty`、`angleJitter`、`distancePx` | `seed`（0–65535） |
| RGB 通道分离 `RGBChannelSeparator` | `redRow`×3、`greenRow`×3、`blueRow`×3 | — |
| 胶片 `FilmBreathGateWeave` | `lutStrength`、`sharpen`、`grain`、`grainSize`、`weave` | — |
| 颗粒 `GrainCustom` | `amount`、`grainSize`、`luminanceContribution` | `colored`（0–1） |
| 电视 `Tube` | `sharpen`、`weave` | `motionTrail`（0–1） |
| VHS `VHS` | `noise`、`sharpen`、`scanlineSize`、`tintLinear`×3、`pitchPx`、`lineWidth`、`speed`、`emission`、`verticalRange`×2、`edgeFade` | — |
| 显示器 `CRTEffects` | `resolutionScale` | — |
| 故障艺术 `GlitchArt` | `shake`、`tear`、`blockShift`、`flicker`、`dispersion`、`speed`、`noise`、`stripeDensity`、`cadence`、`duty`、`waveAmplitudePx`、`waveCycles`、`waveSpeed`、`bandHeightPx`、`blockSizePx`×2、`blockOffsetPx`×2、`decay`、`saturation`、`channelOffset` | `seed`（0–65535） |
| 变更帧率 `ChangeFrameRate` | — | `fps`（1–60） |

- `Glass.shape` 选 0 为矩形，1 为圆角矩形，2 为多边形。`center` 和 `size` 分别控制中心和宽高，按画幅比例计。边缘位移先把 `displacementEnabled` 设为 1。
- `Distortion.axisInfluence`、`tiling`、`velocity` 分别按 X、Y 成对填写。`LensFlare.blendMode` 的 0、1、2 对应相加、滤色、正常。
- `resolutionScale` 控制图案或像素单元的视觉尺寸，不更改相机输出分辨率。画质档、采样分辨率、贴图、色标、LUT、遮罩身份、调试预览和渲染通道由图层设置。
