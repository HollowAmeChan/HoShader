# Transparent Gem 折射与组分规划

> 本文包含早期参数映射和演进记录。当前 Gem BIRP 没有旧材质兼容要求，Shader 与 Inspector 中不再声明历史别名或执行自动迁移；实际输入请以当前 Shader 属性和 GUI 为准。

状态：规划文档。本文描述后续实现顺序和模块边界，不代表所有功能已经完成。

## 目标与边界

- 目标管线：Unity Built-in Render Pipeline，最低 Unity 2021.3.18f1。
- 主要平台：VRC PC。VR 双眼采样暂缓，不进入第一阶段实现，但接口不能设计成以后无法接入。
- 目标风格：优先好看、稳定、可控，不追求完整物理正确的玻璃/宝石模拟。
- 不做 SSAO。反射只保留轻量探针采样，不建立复杂环境控制系统。
- GrabPass 是屏幕空间近似，不提供真实光线追踪、真实厚度求交或真实场景接收焦散。
- 重型组分必须有本地编译开关，并且默认关闭。

## 本机参考实现

后续实现不能只凭当前移植代码继续修补。每个阶段开始前都要重新对照以下两个本机仓库，确认它们已经解决的 BIRP/VRC 问题。

### Poiyomi

仓库：

```text
D:\Unity_Project\BreakWarudo\Assets\_PoiyomiShaders
```

主要入口：

```text
Shaders\9.0\Toon\Poiyomi Toon Grab Pass.shader
ModularShader\Editor\Poi_RenderPresets\VRLM_GrabPassPresets.asset
poiToonPresets.txt
```

重点学习：

- 命名 GrabPass、正确屏幕 UV、投影翻转、宽高比和视距衰减。
- IOR/Fresnel 折射偏移、RGB 色散、线性 Clamp 屏幕采样。
- EarlyZ、透明混合预设和材质 Alpha/Blend Map 的处理方式。
- 色散与模糊使用独立编译开关，并允许在需要时组合启用。
- 属性驱动的折叠、HelpBox、启用状态和预设动作。

明确不引入：

- Thry/Poiyomi 的完整 Inspector、锁定优化器和生成式 Modular Shader 框架。
- 全局 Mask 系统、任意混合模式、AudioLink 和与宝石无关的模块。
- Poiyomi 的高方向数/高质量模糊采样。

本机 Poiyomi 目录受其 EULA 限制。这里只研究公开可见的行为、参数组织和算法思路，重新独立实现所需功能，不复制或再分发它的 Shader、模板、预设或 Editor 代码。

### lilToon

仓库：

```text
D:\Unity_Fork\jp.lilxyzw.liltoon-2.3.4
```

主要入口：

```text
Shader\lts_gem.shader
Shader\lts_ref.shader
Shader\lts_ref_blur.shader
Shader\Includes\lil_pass_forward_gem.hlsl
Shader\Includes\lil_common_frag.hlsl
Shader\Includes\lil_common_input.hlsl
Shader\Includes\lil_common_macro.hlsl
Editor\lilInspector\lilMainInspectorGUI.cs
Editor\lilInspector\lilSettingAndPresetGUI.cs
```

重点学习：

- BIRP 下的 `ComputeGrabScreenPos` 封装和线性 Clamp 背景采样。
- Gem 的 GrabPass 色散、反射色散、环境对比和程序化内部闪光。
- Refraction/Refraction Blur 的颜色染色、粗糙模糊和反射合成顺序。
- Gem 预处理 Pass、正反面处理和透明队列设置。
- VR Parallax 的接口形态先记录，按当前计划暂不实现。
- Inspector 的属性分组、折叠、预设和材质迁移方式。

lilToon 使用 MIT License。如果后续直接或实质复用其代码，必须在包内保留对应版权和许可文本；如果只参考算法，也要在实现记录中注明来源。

### 阶段对照要求

| 我们的阶段 | Poiyomi 必查 | lilToon 必查 |
|---|---|---|
| 公共组分 UI | 属性动作、HelpBox、GrabPass Preset | Inspector 分组、Preset GUI、材质迁移 |
| 稳定折射 | Refraction、`applyGrabEffects`、EarlyZ | `lilTransformCStoSS`、Gem Refraction |
| 色散/模糊 | RGB 抓屏和多方向 Blur | Gem 色散、Refraction Blur |
| 透明合成 | Grab 混合、Alpha、Blend Map | Gem 预处理与反射合成 |
| 火彩 | 只参考通用自发光/高光组织 | Gem Particle、背面反射色散 |
| VR（暂缓） | 单通道立体屏幕纹理 | VR Parallax、立体 UV 处理 |

每阶段需要记录四项结论：参考实现解决了什么、吃什么输入、成本是什么、我们采用或拒绝什么。不能因为参考仓库功能更多就扩大当前组分边界。

## 本机测试工程与资源索引

以下路径是本机开发环境中的验证入口，不属于 `HoShader` 包内容，也不会被复制或提交到本仓库。

### BreakWarudo 测试工程

```text
工程：D:\Unity_Project\BreakWarudo
版本：Unity 2021.3.45f2（满足本包要求的 Unity 2021.3.18 以上）
编辑器：D:\Unity\Unity 2021.3.45f2\Editor\Unity.exe
场景：Assets\Hollow\ho宝石shader测试\Scene.unity
```

`Packages/manifest.json` 通过本地路径引用当前包：

```text
file:D:/Unity_Fork/HoShader/Gem_BIRP
```

每次修改 shader、HLSL 或 Editor UI 后，优先用这个工程进行导入/编译回归；测试工程的 `Library`、导入缓存和材质实例不应提交到 `HoShader`。

### 宝石测试资源

```text
Assets\Hollow\ho宝石shader测试\Scene.unity
Assets\Hollow\ho宝石shader测试\普通.mat
Assets\Hollow\ho宝石shader测试\半透.mat
Assets\Hollow\ho宝石shader测试\lil.mat
Assets\Hollow\ho宝石shader测试\模型资产\DiamondRing.fbx
Assets\Hollow\ho宝石shader测试\模型资产\DiamondRing2.fbx
Assets\Hollow\ho宝石shader测试\模型资产\DiamondRing3.obj
Assets\Hollow\ho宝石shader测试\模型资产\Diamonds.obj
Assets\Hollow\ho宝石shader测试\模型资产\Diamonds2.obj
Assets\Hollow\ho宝石shader测试\模型资产\PearlDiamond.fbx
```

- `普通.mat`：当前场景中已经挂载的 Composite 回归材质，用于检查表面输入、组分开关和 UI 迁移。
- `半透.mat`：Transparent 回归材质，当前各可选重组分默认关闭；后续用于正面 GrabPass 折射、旋转稳定性和透明排序测试。
- `lil.mat`：lilToon Gem 视觉对照材质，只用于观察整体亮度、边缘高光和折射观感，不作为代码依赖。
- `模型资产`：从平面戒指、尖晶体到多实例宝石的几何回归集合，用于覆盖不同法线、厚度和屏幕占比。

### 本机参考资源（只读）

```text
Poiyomi：D:\Unity_Project\BreakWarudo\Assets\_PoiyomiShaders
  Presets\SectionPresets\PBR\SP_Gem.mat
  Presets\SectionPresets\PBR\Gems\SP_Diamond.mat
  Textures\Shapes\Normals\T_crystal_N.jpg
lilToon：D:\Unity_Fork\jp.lilxyzw.liltoon-2.3.4
```

Poiyomi 的 EULA 只允许在本机参考，不能把 shader、preset 或 Editor 代码复制进本包；lilToon 的 MIT 条款允许代码复用，但当前实现仍以独立的 HoShader 组分契约为准。上述资源只记录索引，不能被运行时路径或包内 GUID 依赖。

### 回归顺序

1. 打开 `Scene.unity`，确认三个 shader 均能被 Unity 导入，Console 中没有 ShaderLab、HLSL 或 C# 编译错误。
2. 旋转使用 `普通.mat` 的模型，检查表面输入拆分、组分主强度、禁用预设和“仅启用此组分”是否只改变预期组分。
3. 切换 `半透.mat`，从正面、斜视角和屏幕边缘观察 GrabPass 折射；连续旋转模型时不应出现由屏幕坐标翻转造成的颜色跳变。
4. 使用 `DiamondRing*.fbx`、`Diamonds*.obj` 和 `PearlDiamond.fbx` 交叉检查法线方向、薄片几何和多实例场景。
5. 以 `lil.mat` 做最终观感对照；只比较好看、稳定和成本，不追求逐像素一致。

## 当前问题

当前透明版本把多个效果放在同一个双面透明 Pass 中，主要风险如下：

1. `ComputeScreenPos` 被用于 GrabPass 坐标，应改成 `ComputeGrabScreenPos`。
2. `Cull Off + ZWrite Off` 同时处理正反面，透明面排序会随旋转变化。
3. 折射主方向直接使用 `refract()`，切面法线变化会放大颜色跳变。
4. RGB 折射偏移不以中心通道对称，边缘采样容易突然变色。
5. UV 硬 `saturate` 会把屏幕外样本钉在边界，产生边缘拖色。
6. 已经抓取的背景又通过透明混合回当前背景，可能造成背景重复合成。
7. 火彩内部包含 6 个光谱通道、最多 8 次折返、环境探针和场景抓屏，成本和职责都过重。
8. `_MaskTex.r/g` 同时承载边缘和厚度，G 通道又被复用为视差高度，输入语义耦合且不利于单项调试。
9. `_VolumeNoise.r/g` 同时承载通用体积场的主/次噪声，既无法单独调试，也没有说明它最终应表现为裂隙、云雾还是其他结构。
10. 火彩虽然最终以加法方式输出，但颜色混用了光源、探针、GrabPass 和硬编码光谱权重，不能作为独立自发光效果调色。

现有入口是 `Runtime/Shaders/CrystalGemTransparent.shader`，核心是同目录的
`crystal_gem_transparent_core.hlsl`。当前旧接口 `_GEM_INTERNAL_FIELD`、`_GEM_MATCAP`、
`_GEM_DYNAMIC_FIBERS`、`_GEM_FIRE` 已经可以独立控制部分变体。目标接口会用
`_GEM_INTERNAL_CRACKS` 和 `_GEM_INCLUSIONS` 替换旧的“内部场”和“动态絮状”命名，火彩也会继续拆分。

## 总体分层

所有组分只从一个共享的 `GemSurfaceContext` 读取表面数据，不直接调用其他组分的颜色函数。
最终合成只接收各组分的颜色和权重。

```text
几何与材质输入
    -> 表面上下文和遮罩
    -> 视差上下文（可选）
    -> 独立组分输出
    -> 透射/反射/加法合成
    -> 输出到屏幕
```

共享上下文应包含：

- `positionWS`、`positionOS`、`normalWS`、`tangentWS`、`viewDirWS`。
- `baseColor`、`alpha`、`fresnel`、`edges`、`thickness`。
- 正确的屏幕坐标和屏幕像素尺寸；屏幕坐标由公共工具生成，组分不能自行重复计算。
- 视差后的采样坐标只作为可选输入，不修改世界位置和主法线。

每个组分输出建议统一为：

```text
GemComponentOutput {
    rgb   color;
    half  weight;
}
```

组分可以读取共享上下文和自己的材质输入，但不能读取别的组分的中间颜色。

### 组分主控制契约

每个视觉输出组分在折叠内容最顶部提供一个主控制，但不强求所有组分使用同一种形式：

1. 适合连续混合的组分使用“最终强度”，需要局部控制时再增加独立的单通道强度遮罩。
2. 不适合连续混合或难以定义最终权重的组分使用布尔“启用”。

使用强度遮罩时统一读取 R 通道，默认白色：

```text
componentWeight = max(ComponentStrength, 0)
                * saturate(Sample(ComponentStrengthMask).r);
```

没有强度遮罩时只使用最终强度。布尔组分则在关闭时返回中性结果，不为统一接口额外采样一张遮罩。

基础表面是输入层，不增加主控制；表面视差是坐标工具，使用自己的偏移强度。色散、模糊、细节裂隙等属于父组分的子功能，使用父组分主控制，不再各自增加总强度或强度遮罩。

目标控制形式：

| 组分 | 主控制 | 强度遮罩 |
|---|---|---|
| 屏幕折射 | `_EnableRefraction` / `_GEM_REFRACTION` 编译开关 | 无 |
| 反射 | `_ReflectionStrength` | `_ReflectionStrengthMask` |
| 表面高光 | `_HighlightStrength` | `_HighlightStrengthMask` |
| MatCap | `_MatCapStrength` | 可选 `_MatCapStrengthMask` |
| 内部裂隙 | `_CrackStrength` | `_CrackStrengthMask` |
| 絮状杂质 | `_InclusionStrength` | `_InclusionStrengthMask` |
| 内部焦散 | `_CausticsStrength` | `_CausticsStrengthMask` |
| 外部火彩 | `_FireEmissionStrength` | 可选 `_FireStrengthMask` |

屏幕折射不提供强度遮罩。现有 `_RefractionStrength` 继续表示屏幕偏移含义，但为避免与组分强度混淆，目标名称改为 `_RefractionDistortion`；折射整体是否编译由 `_EnableRefraction` 与 `_GEM_REFRACTION` 控制。

## 纹理输入契约

控制数据不再打包到 RGBA 的不同通道。每种语义使用独立的灰度纹理槽，Shader 固定读取 R 通道，UI 不提供通道选择器。

### 表面纹理

| 当前输入 | 目标输入 | 数据 |
|---|---|---|
| `_MainTex.rgb` | `_MainTex.rgb` | 表面颜色 |
| `_MainTex.a` | `_OpacityMaskTex.r` | 可见度 |
| `_MaskTex.r` | `_EdgeMaskTex.r` | 边缘遮罩 |
| `_MaskTex.g` | `_ThicknessMaskTex.r` | 厚度遮罩 |
| `_MaskTex.g` 的复用 | `_ParallaxHeightTex.r` | 表面视差高度 |
| `_NormalMap` | `_NormalMap` | 标准切线空间法线 |
| `_SurfaceNoise.r` | `_SurfaceNoise.r` | 表面噪声，已经是单通道语义 |

`_BaseMap` 和 `_NormalMap` 保留 RGB/法线格式，因为它们本身就是一个完整颜色或方向数据，不属于无关信息的通道打包。

表面遮罩规则：

- 灰度控制纹理统一只读取 `.r`，建议按非颜色数据导入。
- 每张纹理有自己的纹理槽；需要独立缩放偏移时使用自己的 `_ST`。
- 灰度控制纹理保留独立纹理和 `_ST`，但共享 `_OpacityMaskTex` 的采样器状态，以避免全部重型组分开启时超过 D3D11 像素阶段 16 个采样器的限制。
- 缺少纹理时使用明确的默认值：Opacity、Edge、Thickness 默认白色，Parallax Height 默认中灰。
- 不允许厚度遮罩自动兼任高度图，也不允许主纹理 Alpha 暗中控制其他组分。
- Transparent 和 Composite 最终使用同一套表面纹理命名，避免同一资产在两个 Shader 之间重新解释通道。

### 遮罩归属规则

基础表面只保存真正跨组分共享的表面信息。某个组分专用的遮罩必须归该组分所有：

- MatCap 遮罩放在“MatCap”组，只控制 MatCap。
- 裂隙遮罩放在“内部裂隙”组，只控制裂隙。
- 杂质遮罩放在“絮状杂质”组，只控制杂质。
- 焦散遮罩放在“内部焦散”组，只控制焦散。
- 火彩遮罩放在“外部火彩”组，只控制火彩。

不是每个组分都必须提供遮罩；只有确实需要局部控制时才添加。添加后统一使用独立灰度纹理并读取 R 通道，不进入全局 Mask 图集。

强度遮罩只在连续混合和空间局部控制都有明确意义时添加，不是所有组分的固定输入。一个组分仍然可以另有专用形态遮罩，但两者职责不能混用：强度遮罩控制最终影响范围，形态遮罩只参与组分内部生成。

组分未编译时，它的遮罩采样和 UV 计算必须一并从对应变体中消失。视觉禁用只保证最终影响归零，不承诺移除遮罩采样。任何组分不得读取另一个组分的遮罩，即使两张纹理当前看起来相同。

### 内部裂隙纹理

| 当前输入 | 目标输入 | 编译关系 |
|---|---|---|
| `_VolumeNoise.r` | `_CrackMainTex.r` | `_GEM_INTERNAL_CRACKS`（已实现） |
| `_VolumeNoise.g` | `_CrackDetailTex.r` | `_GEM_INTERNAL_CRACKS_DETAIL`（已实现） |

内部裂隙使用三向体积采样，直接拆成两张纹理会增加显著采样成本。因此细节裂隙必须成为独立编译组分：关闭 `_GEM_INTERNAL_CRACKS_DETAIL` 时，不声明其计算路径，也不采样 `_CrackDetailTex`。

裂隙颜色 Ramp、MatCap、颜色贴图和 GrabPass 保持 RGB，它们是颜色数据，不需要拆成三个灰度槽。

### 迁移策略

- 这是早期实验包，优先直接替换旧打包输入，不长期保留 Packed/Unpacked 两套 Shader 路径。
- 如果已有材质需要迁移，只允许提供一次 Editor 迁移工具，把旧纹理引用复制到新属性；工具无法自动把 RG 通道拆成两个新资产时，应明确提示用户重新导出纹理。
- 当前包不保留旧属性兼容层；历史映射仅作为设计记录，避免为了兼容制造额外变体和分支。

## 组分定义

### 1. 表面基础与遮罩

职责：建立所有其他组分使用的几何和遮罩数据。

输入：`_BaseMap`、`_BaseColor`、`_OpacityMask`、`_EdgeMask`、`_ThicknessMask`、`_NormalMap`、模型切线、世界位置、相机位置。

输出：基础颜色、法线、边缘遮罩、厚度遮罩、Fresnel、透明可见度。

编译：始终存在，不能关闭。

说明：这里不做 GrabPass、不做光线步进、不做环境采样。

### 2. 表面视差

职责：为厚度遮罩和表面噪声提供轻量的视角偏移。

输入：表面法线、切线、视线方向、独立的 `_ParallaxHeightMap`。

输出：独立的 UV 偏移/采样上下文。

编译：第一版保留为轻量公共函数，不单独增加重型变体。

边界：视差只改变纹理采样坐标，不参与折射方向，不修改 `GemSurfaceContext.normalWS`。
絮状杂质如果需要自己的视差，使用自己的强度和空间参数，不能反向修改表面视差。

### 3. 程序化逐面次级法线

职责：在不增加几何面的前提下，为切面表面增加稳定的次级细节法线；只改变光照、反射和折射读取的表面法线，不改变位置、视差坐标或透明度。

输入：对象空间表面位置、基础表面法线、`_FacetNormalStrength`、`_FacetNormalStrengthMask.r`、晶胞密度、深度、边界柔和度、方向随机度和种子。

算法：使用对象空间 3D Voronoi 晶胞。对当前点周围的 27 个晶胞计算最近与次近特征点，距离差作为晶胞边界的连续权重；最近晶胞通过确定性 hash 生成特征点和方向，再把方向投影到基础法线的切平面上，形成次级法线扰动。对象空间采样不依赖 UV，因此不会产生 UV 接缝。

编译：`_GEM_FACET_NORMAL`，默认关闭。关闭时不编译 27 晶胞搜索；开启后强度为零仍保留当前变体，但函数会提前返回。

边界：这是风格化的表面细节，不是新增真实切割几何，也不增加内部体积步进；由于结果写入公共表面法线，读取该法线的内部路径会同步看到细节。边界柔和度用于避免 Voronoi 分界处出现硬跳变；想要真实切面轮廓仍应修改网格或烘焙法线贴图。

### 4. 屏幕空间折射

职责：从 GrabPass 背景得到主透射颜色。

输入：GrabPass 纹理、表面法线、视线方向、Fresnel、厚度、`_IOR`、`_RefractionDistortion`、折射染色和对比度。折射不读取强度遮罩。

输出：透射颜色和透射权重。

实现原则：

- 使用 `ComputeGrabScreenPos` 和线性 Clamp 采样器。
- 第一版只绘制正面，使用 `Cull Back`，先保证旋转稳定。
- 偏移以视空间法线 xy 为主，乘 Fresnel、透视衰减和厚度权重。
- 用像素上限和屏幕边缘淡出限制偏移，不使用硬边界 `saturate`。
- 主 Pass 采用背景替换式合成，避免抓屏背景二次透明混合。
- 折射自身不能调用内部裂隙、絮状杂质或火彩函数。

编译：核心折射默认存在；GrabPass 仍然是本 Shader 的主要固定成本。

### 5. RGB 色散

职责：对折射颜色做有限的光谱偏移。

输入：折射屏幕坐标、主折射偏移、色散强度。

输出：RGB 分通道透射颜色。

编译开关：`_GEM_REFRACTION_DISPERSION`，默认关闭。

实现：以 G 通道为中心，R/B 向两侧偏移；色散随 Fresnel 增强，并限制最大像素距离。
关闭时只进行一次背景采样。

### 6. 轻量反射与表面高光

职责：给宝石提供即使没有复杂内部效果也能独立成立的表面亮点。

输入：`unity_SpecCube0`、表面法线、视线方向、Fresnel、平滑度和主光源。

输出：反射加法颜色、高光加法颜色。

编译：反射保持轻量，不提供复杂环境参数，不依赖折射结果。

说明：反射是折射的并列组分，不做物理能量守恒求解，只以 Fresnel 和艺术参数控制视觉权重。

### 7. MatCap 风格层

职责：在缺少合适反射探针时，提供稳定、可控的风格化表面反射。

输入：`_MatCapTex`、MatCap 颜色、视空间法线、Fresnel、混合模式，以及可选的 MatCap 专用遮罩。

输出：MatCap 颜色和混合权重。

编译开关：`_GEM_MATCAP`，默认关闭。

成本：低。MatCap 不读取 GrabPass、内部裂隙、絮状杂质或火彩结果，也不属于环境控制系统。

### 8. 内部裂隙

职责：表现宝石内部静态、尖锐、分叉的裂隙结构，以及裂隙自身的可选辉光。

输入：`_CrackMainTex`、可选的 `_CrackDetailTex`、裂隙空间/偏移、采样深度、宽度、锐度、扰动、裂隙颜色、裂隙自发光，以及裂隙专用遮罩。

输出：裂隙结构颜色、裂隙自发光颜色和裂隙自己的混合权重；该权重不写回共享表面上下文。

编译开关：`_GEM_INTERNAL_CRACKS`，默认关闭。

细节裂隙开关：`_GEM_INTERNAL_CRACKS_DETAIL`，默认关闭，并要求 `_GEM_INTERNAL_CRACKS`。

成本：三向体积采样/步进，属于重型组分。关闭后不应计算裂隙坐标、纹理采样或步进循环。

视觉边界：

- 裂隙默认静态，不提供持续流动动画。
- 裂隙形状偏细、硬、分叉；现有絮状模块中的 `Veins` 密度逻辑应迁移到这里。
- 裂隙结构色与裂隙自发光分开控制；辉光是裂隙的输出方式，不再作为并列组分命名。
- 裂隙可以读取共享厚度、边缘和 Fresnel，但不读取折射、絮状杂质、焦散或火彩颜色。

参数迁移建议：

| 当前参数 | 目标参数 | 新职责 |
|---|---|---|
| `_EnableInternalField` | `_EnableInternalCracks` | 编译内部裂隙 |
| `_FieldStrength` | `_CrackColorStrength` | 裂隙结构颜色强度 |
| `_GlowStrength` | `_CrackEmissionStrength` | 裂隙自发光强度 |
| `_GlowColor0/1/2` | `_CrackColor0/1/2` | 三段 HDR 裂隙结构颜色 |
| `_GlowThreshold1/2` | `_CrackColorThreshold1/2` | 三段颜色过渡位置 |
| `_VolumeSpace` / `_VolumeOffset` | `_CrackSpace` / `_CrackOffset` | 裂隙采样空间 |
| `_StepLength` / `_FieldStepFade` | `_CrackDepth` / `_CrackDepthFade` | 裂隙内部采样范围 |
| `_FieldShapePower` | `_CrackSharpness` | 光隙结构收窄与锐化 |
| `_InternalRayBend` | `_CrackDistortion` | 裂隙方向扰动，不模拟真实折射 |

### 9. 絮状杂质

职责：表现宝石内部柔软、连续、可选择流动的云絮、云石和纤维状杂质。

输入：杂质专用空间、偏移、模式、密度、深度、柔度/锐度、流动速度/强度/相位、两种颜色，以及可选的杂质专用遮罩。

输出：絮状杂质加法颜色。

编译开关：`_GEM_INCLUSIONS`，默认关闭。

成本：当前实现包含体积采样循环，属于重型组分。

视觉边界：

- 流动只是可选行为，不进入组分名称；流动强度为零时就是静态杂质。
- 模式保留 Cloud/Marble/Fibrous 一类软结构；现有 `Veins` 模式移交内部裂隙，不在两组重复实现。
- 只读取共享的基础几何、厚度和 Fresnel。时间、空间和视差完全由杂质参数控制，不能依赖内部裂隙开关。

接口迁移建议：`_EnableDynamicFibers` 改为 `_EnableInclusions`，`_Fiber*` 参数统一改为 `_Inclusion*`，`CrystalDynamicFibers` 改为 `CrystalInclusions`。

### 10. 内部焦散

职责：在宝石内部生成宽而连续的聚光纹理，让折射单独使用时也具有层次。

输入：对象/世界采样坐标、厚度、主光方向、Fresnel、焦散纹理或程序噪声、颜色、强度，以及可选的焦散专用遮罩。

输出：内部焦散加法颜色。

编译开关：`_GEM_INTERNAL_CAUSTICS`，默认关闭。

成本：中。首版只使用少量纹理/程序采样，不做光线步进，不读取 GrabPass，不依赖内部裂隙或絮状杂质。

边界：内部焦散表现低频、连续的聚光带；外部火彩表现高频、锐利的切面闪光。两者不共用颜色输出和动画参数。

### 11. 外部火彩

职责：提供可独立成立的自发光切面闪光、彩色高光和外部火彩。

当前实现 `CrystalFire` 混合了以下内容：

- 光谱通道循环。
- 内部法线扰动和折返方向。
- 环境探针采样。
- GrabPass 场景闪光。
- 直射光和附加光高光。

颜色输出重新定义为自发光模型：

```text
FireSignal {
    half intensity;   // 哪里亮、亮多少
    half spectrumT;   // 在彩色 Ramp 上的位置
}

FireEmission = FireSignal.intensity
             * Sample(_FireColorRamp, FireSignal.spectrumT)
             * _FireEmissionColor
             * lerp(1, ProceduralSpectrum(FlatFacetSeed), _FireFacetColorVariation)
             * _FireEmissionStrength;
```

其中：

- `_FireEmissionColor` 是 HDR 自发光主色。
- `_FireEmissionStrength` 只控制最终自发光亮度。
- `_FireColorRamp` 是 RGB 彩色 Ramp，属于完整颜色数据，不需要拆成单通道纹理。
- 程序化光谱色是无需用户贴图的默认输入；它由 `nointerpolation` 面锚点/面法线生成三角形内恒定的随机 Seed，并与 Ramp/HDR 颜色混合。
- 光谱折返只生成 `spectrumT` 和强度，不再直接返回硬编码 RGB 权重。
- 主光方向可以决定切面是否被触发，但主光颜色不直接染色火彩。
- 反射探针和 GrabPass 只取亮度作为可选激发信号，不把环境 RGB 写入火彩。
- 基础切面火花必须有纯视角驱动路径；没有灯光、探针或 GrabPass 激发时仍能显示。

现有参数建议重命名：

| 当前参数 | 目标参数 | 新职责 |
|---|---|---|
| `_FireTint` | `_FireEmissionColor` | HDR 自发光主色 |
| `_FireStrength` | `_FireEmissionStrength` | 最终自发光强度 |
| `_FireSaturation` | `_FireColorSaturation` | Ramp 输出的艺术饱和度，可选 |
| `_FireLightStrength` | `_FireLightResponse` | 光向触发权重，不控制颜色 |
| `_FireEnvironmentStrength` | `_FireEnvironmentResponse` | 环境亮度触发权重，不控制颜色 |
| 硬编码 `FireSpectralWeight` | `_FireColorRamp` | 用户可定义的光谱颜色 |

目标拆为四个火彩层级：

1. **表面切面火彩**：用真实几何面法线、视线和三角形内恒定的随机 Seed 生成宽瓣/针瓣与独立逐面颜色，低成本。
2. **内部折射火彩**：消费折射阶段输出的厚度、出射方向、色散和 TIR 上下文，不重复运行折射。
3. **高光区域火彩**：在主光高光附近生成紧凑的彩色细闪，只读取光照上下文，不读取普通高光最终颜色。
4. **微型闪烁**：使用抗锯齿的窄视角响应，不与表面切面形状共用密度参数；默认强度为 0。

编译开关建议：

- `_GEM_FIRE_EMISSION`：火彩总开关，编译表面切面、高光区域和微型闪烁，默认关闭。
- `_GEM_FIRE_INTERNAL`：内部折射火彩的唯一子级编译开关，默认关闭，由旧 `_GEM_FIRE_SPECTRAL` 迁移。
- 微型闪烁不单独增加关键字；把强度设为 0 即可禁用，避免扩大火彩变体组合。

这样可以让用户只开启便宜的外部火花，而不被迫启用内部折返和额外抓屏采样。

## 合成规则

推荐的颜色流：

```text
透射背景 = Refraction
表面颜色 = 透射背景与 BaseColor 的艺术混合
最终颜色 = 表面颜色
         + 轻量反射
         + 表面高光
         + MatCap 风格层
         + 内部裂隙
         + 絮状杂质
         + 内部焦散
         + 外部火彩
```

组分不互相调用。每组只返回颜色，最终函数负责统一乘以显示可见度、组分权重和必要的 HDR 限制。

第一版不做严格物理 Fresnel 能量守恒，避免反射、折射和火彩互相压制；只使用 Fresnel 作为统一的艺术遮罩。

## 编译开关与成本

| 组分 | 关键词 | 默认 | 成本 |
|---|---|---:|---|
| 表面基础 | 无 | 开 | 低 |
| 屏幕折射 | 无或核心路径 | 开 | 中，固定 GrabPass |
| 程序化逐面次级法线 | `_GEM_FACET_NORMAL` | 关 | 中，27 晶胞确定性搜索 |
| RGB 色散 | `_GEM_REFRACTION_DISPERSION` | 关 | 中，增加背景采样 |
| 折射模糊 | `_GEM_REFRACTION_BLUR` | 关 | 高，多次背景采样 |
| 轻量反射 | 无 | 开 | 低，中等探针采样 |
| MatCap | `_GEM_MATCAP` | 关 | 低，一次纹理采样 |
| 内部裂隙 | `_GEM_INTERNAL_CRACKS` | 关 | 很高，三向采样/步进 |
| 细节裂隙 | `_GEM_INTERNAL_CRACKS_DETAIL` | 关 | 很高，每步增加三向纹理采样 |
| 絮状杂质 | `_GEM_INCLUSIONS` | 关 | 很高，体积采样 |
| 内部焦散 | `_GEM_CAUSTICS` | 关 | 中，少量纹理/程序采样 |
| 表面/高光/微闪火彩 | `_GEM_FIRE_EMISSION` | 关 | 低到中，微闪强度默认 0 |
| 内部折射火彩 | `_GEM_FIRE_INTERNAL` | 关 | 很高，三色折返、探针和五点 GrabPass 采样 |

注意：关键词数量不能无限拆分。只有会移除大量循环、GrabPass 采样或大型函数的组分才使用编译开关；普通强度为零的轻量计算可以用运行时分支处理。

强度为零只表示视觉上禁用，不表示零成本。只要编译关键词仍然开启，相关代码、纹理和循环就仍属于当前 Shader 变体；实现可以使用早退减少部分运行时工作，但 UI 和文档不能把它等同于“未编译”。

## UI 规划

透明 Shader 的顶层面板调整为以下顺序，默认全部折叠；带编译开关的组分默认关闭：

1. **基础表面**：颜色、可见度、边缘、厚度和法线各自使用独立纹理行。
2. **表面视差**：显示独立高度图和强度，提示“只影响纹理采样”。
3. **程序化逐面次级法线**：编译开关、强度和遮罩，再显示晶胞密度、深度、边界柔和度和方向随机度。
4. **屏幕折射**：启用开关、IOR、折射偏移、Fresnel、折射染色、对比度，不显示强度遮罩。
5. **色散**：单独的编译开关，提示“增加背景采样”。
6. **反射与高光**：平滑度、探针反射、主光高光。
7. **MatCap**：编译开关，提示“稳定风格层，不依赖环境”。
8. **内部裂隙**：编译开关，内部再分裂隙形态、结构颜色和裂隙自发光。
9. **絮状杂质**：编译开关，内部再分杂质输出、流动、采样、形态和颜色。
10. **内部焦散**：编译开关，提示“低频内部聚光，不投射到场景”。
11. **外部火彩**：先显示 HDR 自发光输出，再将切面火花、环境触发、光谱折返分开显示。
12. **高级性能**：模糊、场景闪光、双面 Pass 等高风险选项。

组分专用遮罩显示在对应折叠内部，紧跟该组分的主纹理或强度；基础表面不集中展示这些遮罩。关闭带关键词的组分时，其整个内容区（包括遮罩）置灰或隐藏。

每个视觉输出组分展开后的第一项固定为它的主控制：连续组分显示“组分强度”，离散组分显示“启用”。只有确实适合空间混合的组分才在下一行显示“强度遮罩”，再显示形态、颜色、自发光、动画等内部参数。

### 组分标题栏工具区

每个独立组分的标题栏右侧不再显示无操作价值的简短文字，改为统一的功能区。按钮从左到右为：

```text
[说明开关] [预设下拉框]
```

预设下拉框固定在最右侧，并直接承担原重置按钮的职责，不再保留独立重置按钮。

公共 `HoShaderGUI` 提供以下能力，具体 ShaderGUI 只声明元数据：

- 组分唯一 ID、显示名称、默认折叠状态。
- 组分属性列表和默认值，用于应用“默认”。
- 组分编译属性和关键词。
- 固定的三项组分预设行为。
- 说明文本。

预设操作必须使用 Unity Undo，并支持多材质编辑。除明确的“仅启用此组分”外，预设不能改动其他组分。

### 组分说明框

说明开关只影响 Editor UI，不进入 Shader 关键字和运行时变体。打开后在组分内容顶部显示一个简短说明框，固定包含：

- 这个组分负责什么视觉结果。
- 它读取哪些纹理、几何数据、光源或屏幕数据。
- 它会影响哪些最终输出。
- 是否包含 GrabPass、探针采样、体积步进或额外采样。
- 视觉禁用会隐藏什么、未编译才会移除什么计算。
- 与其他组分明确不共享什么数据。

说明框默认关闭，并记住每个组分自己的 Editor 展开状态。说明文字由 `HoShaderGUI` 的组分元数据提供，不在 Shader 属性名称中重复塞入长描述。

### 调试友好的参数与预设

视觉组分不增加运行时调试模式、额外片元分支或专用调试输出，调试主要依靠组分预设和清晰的默认参数。屏幕折射也遵守此约定；其坐标有效性只用于内部安全偏移，不暴露专用诊断变体。

每个视觉输出组分只提供三项：

- `默认`：恢复当前组分的默认参数，不改变当前编译开关，不影响其他组分。
- `禁用`：把当前组分的主控制设为中性值，即强度设为 0 或布尔设为 false；保留所有内部参数和编译状态。
- `仅启用此组分`：当前主控制处于中性值时恢复为声明的默认值，并把其他视觉输出组分的主控制设为中性值；不修改任何组分的编译开关。

“仅启用此组分”是 Editor 中的一次性材质操作，不是 Shader 调试模式。它可以修改其他组分的强度或布尔主控制，因此必须支持完整 Undo，并且不能修改基础表面、编译关键词或其他内部参数。当前组分如果处于“未编译”状态，该菜单项应不可用，并提示用户先打开编译开关。

UI 必须明确区分三个状态：

- `启用`：组分已编译，且强度大于 0 或布尔主控制为 true。
- `禁用（仍已编译）`：组分已编译，但强度为 0 或布尔主控制为 false；仍可能产生运行成本。
- `未编译`：对带编译开关的组分，关键词关闭，相关代码不进入当前变体。始终编译的轻量核心组分没有这一状态。

编译开关仍位于标题左侧。主控制处于中性值且关键词开启时，在组分内容顶部显示简短提示：“当前仅隐藏效果，组分仍已编译”；不能把这条状态塞回标题栏右侧工具区。

参数设计本身也要利于调试：

- 默认纹理和默认强度必须让组分启用后就能得到清楚、可辨认的效果。
- 强度组分的默认强度必须是明确的非零值，布尔组分默认值必须能形成可辨认结果；存在强度遮罩时默认白色。
- 形态、颜色、自发光和动画参数分开，能够逐层加回效果。
- 随机、流动、环境触发和细节层默认可以单独归零。
- 重型子组分有独立编译开关，可以从最小实现逐项开启。
- 不再增加“清晰展示”“低成本”等额外预设；调试友好性由默认参数和参数分层本身保证。

组分说明框关闭时，标题栏只保留折叠箭头、编译开关和功能区；说明框打开时再显示完整输入/影响描述。例如：

- `屏幕折射  | 输入：背景 + 法线 + 厚度 | 成本：中`
- `表面输入  | 独立灰度图：可见度/边缘/厚度/高度`
- `内部裂隙  | 输入：裂隙图 + 厚度 | 输出：结构色/自发光`
- `絮状杂质  | 输入：杂质参数 + 可选时间 | 成本：很高`
- `内部焦散  | 输入：厚度 + 光向 | 成本：中`
- `外部火彩  | 输出：HDR 自发光 | 输入：视角/可选激发`

UI 不显示每个内部函数的技术细节，不把环境控制做成大型面板，也不把所有参数染成彩色。公共折叠、标题栏功能区、三项预设、说明框和编译状态应由 `HoShaderGUI` 提供，具体 ShaderGUI 只声明组分和参数顺序。

## 实施顺序与验收

### 阶段 0：文档和接口

状态：已完成。Transparent 与 Composite 已统一表面输入，内部裂隙/絮状杂质的新主控、强度遮罩和编译关键词已经落地；旧属性已从当前 Shader 删除。`_VolumeNoise.rg` 已拆为 `_CrackMainTex.r` 与 `_CrackDetailTex.r`，次级裂痕由独立关键词控制。

- 固定 `GemSurfaceContext` 和 `GemComponentOutput` 的职责。
- 为每个视觉输出组分声明强度或布尔主控制，仅在有意义时提供单通道强度遮罩。
- 将 `_MaskTex`、主纹理 Alpha 和旧 `_VolumeNoise.rg` 拆成独立纹理输入。（已完成）
- 用 `_GEM_INTERNAL_CRACKS`、`_GEM_INCLUSIONS` 替换旧组分关键词和参数前缀。
- Transparent 与 Composite 统一表面纹理命名和默认值。
- 把屏幕坐标、视差坐标、遮罩和组分输出定义成公共层。
- 不改视觉效果，只为后续拆分确定命名。

验收：材质面板中每种表面信息都有独立纹理行；代码中不存在 `_MaskTex.r/g` 或主纹理 Alpha 的隐藏复用；关闭细节裂隙时不采样细节纹理；代码和 UI 不再出现含义不清的“内部场”或“动态絮状”。

已实现的迁移规则：

- `_FieldStrength` / `_GlowStrength` 迁移到 `_CrackStrength` / `_CrackEmissionStrength`。
- `_FiberStrength` 迁移到 `_InclusionStrength`。
- `_EnableInternalField` / `_EnableDynamicFibers` 迁移到 `_EnableInternalCracks` / `_EnableInclusions`。
- `_GEM_INTERNAL_FIELD` / `_GEM_DYNAMIC_FIBERS` 被 `_GEM_INTERNAL_CRACKS` / `_GEM_INCLUSIONS` 取代。
- 两个组分分别新增 `_CrackStrengthMask.r` 和 `_InclusionStrengthMask.r`；遮罩采样位于各自编译分支内。

本机用原始 `普通.mat` 副本验证迁移：内部裂隙与絮状杂质的启用状态、关键词和原强度值均被保留，并实际渲染了两个新关键词变体。

### 阶段 1：公共组分 UI

状态：已完成第一版，并已接入 Composite 与 Transparent。

- 扩展 `HoShaderGUI` 的组分元数据和统一标题栏。
- 将标题栏右侧摘要替换为说明按钮和最右侧预设下拉框，不保留重置按钮。
- 完成“默认”“禁用”“仅启用此组分”三项操作、Undo 和多材质编辑。
- 在 UI 中明确显示“禁用（仍已编译）”与“未编译”的区别。
- 先给现有组分接入同一框架，再开始重写 Shader 逻辑。

验收：每个视觉输出组分都只有三项预设，能够恢复默认、视觉禁用和隔离展示；“默认”“禁用”不会误改其他组分；“仅启用此组分”只修改强度/布尔主控制并支持完整 Undo；用户能明确判断当前组分是视觉禁用还是未编译；折射没有无意义的强度遮罩，也不存在专用诊断输出或诊断强制采样。

### 阶段 2：稳定折射

状态：核心实现已完成，已通过 Unity 2021.3.45f2 导入和本机模型离屏渲染；仍需在 BreakWarudo 场景中做交互旋转复核。

- 修正 GrabPass 坐标和 Clamp 采样。
- 先使用正面 Pass，屏幕背景偏移不再直接依赖 `refract()` 全向量。
- 修正背景替换合成，消除透明背景二次混合。
- 默认关闭 RGB 色散，确认模型旋转时颜色稳定。

验收：旋转模型时无整块颜色跳变；屏幕边缘不出现明显拖色；无色散时背景采样次数固定。

#### 当前实现记录

参考结论：

- lilToon 证明 BIRP GrabPass 坐标必须在仍持有裁剪空间位置的阶段通过 `ComputeGrabScreenPos` 生成，不能在片元阶段把 `SV_POSITION` 再当裁剪坐标使用。
- Poiyomi 的实现确认了投影翻转、屏幕宽高比、视角衰减和围绕中心通道分离 RGB 的必要性。
- 两者都提供了更多模糊、混合和 VR 分支；本阶段没有引入这些框架，只保留稳定折射需要的最小数据链。

HoShader 采用：

- 顶点阶段生成 `grabPosition`，片元阶段只做透视除法。
- 使用面向相机的视空间法线近似屏幕偏移；`_IOR` 对屏幕偏移只提供温和的艺术权重。
- 绿色通道使用中心偏移，红蓝通道按 `1 - dispersion` / `1 + dispersion` 对称采样。
- 使用 Grab 纹理像素尺寸修正横向宽高比，并在接近屏幕边缘时连续衰减偏移，再做一个像素级安全 Clamp。
- 按预乘透明的规则，用 `opticalBlend` 同时缩放抓屏透射颜色和输出 Alpha，避免抓取背景与真实背景重复叠加变亮。
- `_GEM_REFRACTION` 未编译时跳过折射背景采样和折射数学，透射退回基础宝石颜色。
- 外部火彩不再读取 `_RefractionDistortion`，只使用自己的色散参数。

成本：基础、色散和模糊分别使用 1/3/5 次 GrabPass 采样；色散与模糊组合时为 15 次采样。透射结果在片元中只计算一次，并同时供背景替换和最终组分合成使用；折射路径不采样反射探针，也不生成专用诊断变体。

本机验证：临时工程使用 Unity 2021.3.45f2、`Diamonds.obj` 和 `半透.mat`，在 D3D11 下以 `-35/0/35` 度旋转并用放大的色散参数生成同屏压力测试图。Shader/C# 导入无错误，三个角度未观察到整块颜色翻转或屏幕边缘拖色。测试工程和图片位于 `C:\tmp`，不属于仓库内容。

### 阶段 3：透射、反射和高光分离

状态：第一版已完成。

- 折射只输出透射颜色。
- 反射只读取探针和表面上下文。
- 高光只读取光源和表面上下文。
- 建立统一的艺术混合参数。

验收：关闭内部组分后，单独的折射、反射、高光仍然好看。

当前 MatCap、反射和高光分别读取 `_MatCapStrengthMask.r`、`_ReflectionStrengthMask.r` 和 `_HighlightStrengthMask.r`。三个遮罩不进入基础表面上下文，也不互相复用；主强度为 0 时会先返回，避免继续执行后续纹理/探针/灯光采样。

本机使用 Composite 材质将三个遮罩从白切换到黑进行 D3D11 对比，平均画面亮度从 `0.1795` 降至 `0.1649`，确认实际片元输出受独立遮罩控制。

完整组合验证曾触发 `maximum ps_5_0 sampler register index (16) exceeded`。改为共享灰度遮罩采样器后，内部裂痕、MatCap、絮状杂质、内部焦散、基础火彩、高成本光谱和折射色散同时开启的 D3D11 变体已无错误执行；复跑白/黑遮罩对比的亮度结果保持不变。

### 阶段 4：色散和固定采样模糊

状态：第一版已完成。

- 加入 `_GEM_REFRACTION_DISPERSION`。
- 只提供固定少量采样的模糊版本。
- 色散和模糊使用独立编译开关，可单独或组合启用。

验收：色散不会引起边缘闪烁；模糊不会明显拖慢普通材质预览。

当前实现：

- 基础折射不启用额外关键词，只进行 1 次 GrabPass 采样。
- `_GEM_REFRACTION_DISPERSION` 使用围绕绿色通道对称的 3 次采样。
- `_GEM_REFRACTION_BLUR` 使用中心加四方向的固定 5 次采样，半径按 Grab 纹理像素尺寸计算。
- 两个关键词同时启用时，每个模糊采样点分别保留 RGB 色散，共使用 15 次背景采样；材质面板和验证逻辑不再自动关闭任一功能。
- 色散与模糊两个关键词默认关闭；屏幕折射由 `_GEM_REFRACTION` 编译开关主控，不增加强度遮罩。

本机已同屏渲染基础、色散、模糊三个 `Diamonds.obj` 变体。色散与模糊组合重构后，使用临时 ShaderVariantCollection 明确预热双关键字 ForwardBase 变体，并确认材质验证不会关闭任一关键字；Unity 2021.3.45f2 D3D11 编译通过。

### 阶段 5：内部结构重排

状态：接口与关键词已完成，内部算法职责仍待重排。

- 内部裂隙、絮状杂质完全独立。
- 两者可以读取相同的表面上下文，但不读取对方颜色。
- 各自保留独立的时间、空间和视差参数。
- 将现有 `Veins` 形态从絮状逻辑迁移到内部裂隙；絮状杂质只保留软结构模式。

验收：关闭任何一个组分后，另一个组分的结果和编译成本不发生异常变化。

### 阶段 6：内部焦散

状态：低成本第一版已完成。

- 先实现独立于内部裂隙和火彩的低成本聚光纹理。
- 使用对象/世界坐标保持旋转稳定，主光只作为可选方向输入。
- 不做场景接收焦散，不增加额外 Pass。

验收：只开启折射和内部焦散时，材质已经具有完整的宝石观感；关闭主光影响后仍能作为纯风格效果使用。

当前实现使用 `_GEM_CAUSTICS` 独立编译关键词。对象空间沿视线反向步进，累计时间扭曲的多频平滑噪声脊线，形成体积内的聚光结构；深度剖面让光量在宝石内部聚集，而不是只贴在表面。最终由 `_CausticsStrength`、`_CausticsStrengthMask.r`、`_CausticsRamp` 和 `_CausticsColor` 输出；厚度、视角和主光方向只作为权重。`_CausticsLightInfluence` 默认 0，焦散不依赖裂痕、絮状杂质、外部火彩、反射探针或 GrabPass 激发。该算法只在 `_GEM_CAUSTICS` 编译开启时进入，关闭时不会增加基础变体成本。

本机已在只开启折射与焦散关键词的情况下渲染 `Diamonds.obj`，Unity 2021.3.45f2 D3D11 编译和执行通过。

### 阶段 7：外部火彩重排

状态：四层火彩已经拆开。公共参数统一提供总强度、总遮罩、渐变、HDR 颜色、饱和度和色相；只有内部折射层使用额外编译开关。

- 先把火彩拆成 `FireSignal` 和 `FireEmission`，统一由 HDR 自发光颜色/Ramp 着色。
- 先实现低成本切面火花。
- 再加入只读取亮度的环境触发火彩。
- 最后把现有 `CrystalFire` 的光谱折返和场景闪光移入高成本关键词。
- 删除火彩对旧折射偏移参数的隐式依赖，不读取 `_RefractionDistortion`，只消费自己的屏幕/切面上下文。
- 删除火彩对旧内部场 `fieldMask` 的依赖；火彩只读取共享边缘/厚度/Fresnel 和自己的遮罩。
- 删除光源、探针和 GrabPass RGB 对最终火彩颜色的直接影响。

验收：用户可以只开启外部火花；更换灯光颜色或反射探针不会覆盖用户设置的火彩色；没有环境激发时仍有基础自发光火花；开启光谱折返时才增加明显编译和运行成本。

当前实现：

- `_GEM_FIRE_EMISSION` 使用 `ddx/ddy(positionWS)` 获取真实几何面法线用于连续反射响应，但随机 Seed 不再读取片元导数。
- 顶点阶段输出 `nointerpolation facetAnchorOS/facetNormalOS`；GPU 在整个三角形内提供完全一致的值，片元哈希、显现门控、随机方向和颜色选择只能整面变化。
- 表面亮度恢复宽瓣与针瓣取最大值的稀疏响应；Fresnel/边缘只作为乘法权重，不再无条件叠加边缘亮圈。
- 基础颜色由 `_FireEmissionRamp × _FireEmissionColor` 定义，再按 `_FireFacetColorVariation` 混入稳定的独立逐面光谱色；默认白色 Ramp 也能输出彩色结果。
- 基础火彩不读取主光、反射探针、GrabPass 或内部裂隙结果，单独启用也能产生自发光闪点。
- `_GEM_FIRE_INTERNAL` 是唯一嵌套的高成本开关；只有它开启时才编译三色折返、环境探针和五点平滑 GrabPass 激发。
- 内部路径使用稳定逐面扰动和最多四次风格化折返；亮度门限使用导数宽度软化，不再把临界值截成离散像素点。
- 高光区域火彩只读取 Built-in 灯光，微型闪烁只读取视角和逐面相位；二者不读取内部折射结果。
- 旧 `_EnableFire`、`_FireStrength`、`_FireTint` 会迁移到公共接口；旧 `_EnableSpectralFire` 会迁移到内部折射开关，同时继承旧火彩阈值。

程序化逐面次级法线当前实现：

- `_GEM_FACET_NORMAL` 只包住 Voronoi 晶胞搜索和法线扰动；Composite 与 Transparent 的对象空间采样、hash 和边界权重保持一致。
- `_FacetNormalStrength` 是本组分的顶层影响强度，乘以 `_FacetNormalStrengthMask.r`；它不会复用火彩、裂痕或絮状遮罩。
- 最近/次近晶胞差值只负责边界柔化，晶胞方向由稳定 hash 和最近点径向方向混合得到；因此相机旋转不会重新随机，晶胞也不会出现片元级椒盐噪声。
- 该模块不新增光线步进或 GrabPass，也不修改 `GemSurface` 的位置和厚度；它的中等成本只在用户开启编译开关时存在。

本机已分别用火彩总开关与内部折射火彩关键词渲染 `Diamonds.obj`。两个变体均通过 Unity 2021.3.45f2 D3D11 编译和执行，基础版本不依赖内部折射路径也能输出火彩。

### 阶段 8：可选双面和 VR

- 双面 Pass 只在基础折射稳定后加入。
- VR 双眼采样和视差补偿暂缓，单独建立验证场景后再接入。

## 明确不纳入首轮

- 真实厚度求交和多次内部光线追踪。
- 真实投射到地面/其他模型的场景焦散。
- 复杂环境颜色、反射探针管理和物理材质参数。
- Poiyomi 级别的任意混合模式、全局遮罩系统和高质量多方向模糊。

这些功能不是不能做，而是会破坏当前“单独拿出来也好看、组分互不绑死、VRC 成本可控”的目标。
