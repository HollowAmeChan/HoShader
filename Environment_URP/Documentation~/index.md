# Environment URP · 场景表面、平面反射与天空

**`Ho/Environment/URP/Lit`** · `com.hoshader.environment-urp` · [参数清单](MaterialContract.json) · [材质选型](https://github.com/HollowAmeChan/HoShader/blob/main/Documentation~/materials.md)

Lit 支持不透明、裁切与普通透明表面。需要接收 Ho 平面反射的透明材质使用同包的 **`Ho/Environment/URP/Planar Probe Transparent`**。两者共享贴图与光照定义，透明探针接收额外受 Shader 标签和队列限制。

## 贴图通道

PBR Input 默认 Independent。数据按线性导入，独立图各用自己的 UV0 变换。Packed 共用 `_PBRMap` 的平铺与偏移。标量作为贴图倍率保留，白图沿用标量。

| 参数 | Independent | Packed | 计算 |
| --- | --- | --- | --- |
| 金属度 | `_MetallicGlossMap` R | R | 乘 `_Metallic`，默认 0 |
| 介质 F0 | `_ReflectanceTex` R | G | 乘 `_Reflectance`，默认 0.04 |
| 烘焙 AO | `_AOMap` **RGB** | B 复制到 RGB | `_AOStrength` 在白色与可见度之间插值 |
| 光滑度 | `_SmoothnessTex` R | A | 乘 `_Smoothness`，默认 0.5 |

`_BaseMap` RGB 与 `_BaseColor` 相乘，A 同样相乘用于覆盖。`_BumpMap` 使用切线空间法线。`_FlipNormal` 可调整背面响应。`_EmissionMap` RGB 与 HDR 颜色相乘。[输入实现](../Runtime/Shaders/EnvironmentInput.hlsl)

## 表面、深度与轮廓

| 表面 | 常规路径 | Ho 与运动 |
| --- | --- | --- |
| Opaque | `_Surface = 0`，默认队列 2000 | 本体可写运动、几何和轮廓附件 |
| Cutout | 在不透明基础上启用 `_AlphaClip`，默认队列 2450。`_Cutoff` 初值 0.5，MSAA 可用 Alpha to Coverage | 裁切边界沿用主色覆盖 |
| Transparent | `_Surface = 1`，队列 3000，可选 Alpha / Premultiply | 不写物体运动和 Ho 轮廓附件。`_TransparentHoCoverage` 可另写 Ho 几何供景深等使用 |

**阈值**　透明表面另启裁切时，深度与投影可单设 `_SubpassCutoff`，负值继承 `_Cutoff`。透明 Ho 几何按主表面 `_Cutoff` 判断有效覆盖。写入 Ho 几何不会启用常规深度写入。这里没有 Ho OIT Pass。

**轮廓**　`_OutlineEnabled` 控制可见倒壳与合格的 Ho 轮廓。`_OutlineWidth` 按渲染目标像素，默认 1。`_OutlineWidthMask` 的线性 R 独立缩放。`_OutlineUseSmoothNormals` 从第三组 UV（`TEXCOORD2`）读取切线空间 XY。该模式不读顶点色 RGBA。[轮廓采样](../Runtime/Shaders/EnvironmentOutline.hlsl)

**脚本**　[`EnvironmentMaterialUtility.SyncMaterial`](../Editor/EnvironmentMaterialUtility.cs) 同步混合、关键字、投影和运动等 Pass。`_QueueControl` 为 Automatic 时按基准队列加 `_QueueOffset`，Manual 保持自定义队列。希望复用 Inspector 透明切换的深度与投影默认值时，改 `_Surface` 后先调 `ApplySurfaceTransition(material, wasTransparent)` 再同步。仅同步会保留已写入的 `_ZWrite` 与 `_CastShadows`。

## 平面探针与镜面地台

[Rendering → Ho Planar Reflection Probe](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/Runtime/World/PlanarReflection/HoPlanarReflectionProbe.cs) 在接收列表指定 Renderer、材质槽与对应子网格。仅分配镜面材质不会创建反射机位。探针按当前相机向指定槽位提供捕获纹理和投影矩阵。

- **不透明与裁切**　使用 Lit，实际队列不超过 2500。**透明**　使用 Planar Probe Transparent，开启透明，实际队列至少 3000。普通 Lit 即便切到透明，也缺少所需的透明探针标签。[槽位检查](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/Runtime/World/PlanarReflection/HoPlanarReflectionReceiver.cs)
- **反射总量**　Environment Lighting 和 Environment Reflections 需启用，`_EnvironmentReflectionStrength` 应大于 0。平面反射按权重混入普通环境反射。`_ProbeReflections` 单独控制常规反射探针和天空来源。
- **空间与阈值**　先核对接收槽、捕获有效性、光滑度门限、探针影响盒、网格法线与平面朝向。再检查投影区域、边缘和距离淡出、色调与翻转。普通探针关闭时，平面反射权重以外的区域可能显暗。[平面采样](../Runtime/Shaders/EnvironmentPlanarProbe.hlsl)

## Stage Surfaces

Package Manager → Samples → **Stage Surfaces** 提供五个 Lit 材质。[`HoStageSurfacePresets.Apply`](../Editor/HoStageSurfacePresets.cs) 位于 `HoShader.EnvironmentURP.Editor`，只接受 Lit。预设会同步状态，保留贴图与表面模式，撤销、脏标记和持久化由调用方处理。

| 样例 | `HoStageSurface` | 金属度 / 光滑度 | 环境漫反射 / 反射倍率 |
| --- | --- | --- | --- |
| Black Mirror | `BlackMirror` | 0.865 / 0.917 | 0.83 / 0.64 |
| Satin Deck | `SatinDeck` | 0.38 / 0.68 | 0.8 / 0.35 |
| Truss | `Truss` | 0.81 / 0.73 | 1 / 0.82 |
| Fixture | `Fixture` | 0.19 / 0.55 | 0.82 / 0.38 |
| Black Drape | `BlackDrape` | 0 / 0.08 | 0.65 / 0 |

Black Mirror 关闭普通探针与阴影接收，保留直接高光和平面反射入口。Black Drape 关闭直接高光与环境反射。[HoLive 灯具生成器](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Editor/HoStockBuilder.cs) 用 Fixture 处理灯壳，发光面另接 [Stage Marquee](https://github.com/HollowAmeChan/HoShader/blob/main/Effect_URP/Documentation~/StageLighting.md)。

## 光照与阴影

- **彩灯照不亮**　先查 Light Layers、灯光强度和 `_AdditionalLightIntensity`。无有效金属度图、金属度至少 0.98 且关闭直接高光时，几乎没有直射响应。Inspector 会提示。
- **漫反射过曝**　`_DiffuseLightLimit` 为正时将实时与烘焙漫反射之和逐通道限制到 `albedo × limit`。0 关闭上限。高光、反射和发光分开计算。
- **投影接收**　Shadow 与 Receive Shadows 共同控制接收，主灯和附加灯可单设强度。每阶还有独立 Cast 权重，默认 0。标准 URP 和透明材质使用原生阴影。Ho 屏幕阴影适用于不透明和裁切，Main 读取主灯，Full 可加匹配的附加灯。投射由 Cast Shadows 控制。
- **AO**　`_AOSource` 默认 Mixed。启用实时来源并有有效 Ho AO 时，`_RealtimeAODiffuse` 可对累计漫反射压暗和染色，额外调节强度、对比和偏移。三阶分界另受 `_ShadowAOInfluence` 影响。
- **环境与发光**　`_UseEnvironmentLighting` 控制材质烘焙、APV / SH、探针反射与阴影环境补偿，RTGI 独立设置。`_UseEmission` 控制发光输出，`_EMISSION` 关键字仍从发光色派生。迁移后发光消失时同时检查开关、贴图和 HDR 色。

## 天空

| `Ho/Environment/URP/Sky/` | 使用方式 |
| --- | --- |
| [Cubemap](../Runtime/Sky/EnvironmentCubemapSky.shader) | 天空盒，`_Tex`、Tint、Exposure 与 Rotation |
| [6 Sided](../Runtime/Sky/EnvironmentSixSidedSky.shader) | 天空盒，前后左右上下六张图，共用染色、曝光和旋转 |
| [Gradient](../Runtime/Sky/EnvironmentGradientSky.shader) | 天空盒，Top / Bottom 和曝光 |
| [Sphere](../Runtime/Sky/EnvironmentSkySphere.shader) | 使用包围场景的网格。渐变、星点与日月方向可调，`_UseHdr` 切换到 HDR Cubemap 分支 |

[环境迁移与回退](Migration.md) · [材质验证入口](https://github.com/HollowAmeChan/HoShader/blob/main/Environment_URP/Tests~/README.md)
