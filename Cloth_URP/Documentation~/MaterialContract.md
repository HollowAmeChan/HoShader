# Cloth URP 材质合同 v1

Cloth 使用原版 LWGUI 1.x 绘制材质面板，ShaderLab 内声明分组、条件显示和提示。LWGUI 是可选编辑器包；缺失或版本不匹配时仅绘制 Unity 原生平铺属性，仍保留材质校验。稳定入口是 `ClothMaterialUtility.SyncMaterial`；脚本创建、导入和迁移工具分配贴图后，应显式调用此方法派生贴图标志、关键字、队列和 Pass 状态。

## 输入与着色

- 法线常驻，无 PBR 总开关或法线开关。无有效切线坐标系时使用网格法线，丝向瓣回退为零；基础 GGX 继续生效。
- 无图时金属度默认 0、光滑度默认 0.5；有图时使用独立倍率，默认 1。清空贴图恢复保留的无图标量。
- 独立图读取金属度 R、F0 权重 R、光滑度 R。打包图为 RGBA = 金属度 / 非金属 F0 权重 / AO / 光滑度；均为线性数据。打包模式无图时回退标量，不读取其它模式残留的贴图。
- F0 是非金属正入射反射率的线性绝对值，默认 0.04，乘以权重图 R。金属 F0 来自底色；金属度不是亮度滑条。没有 RGB F0 输入。
- 所有颜色与表面数据输入共用主色贴图的采样状态，法线输入共用基础法线的采样状态，减少与 Ho 阴影组合时的采样器数量。各贴图 ST 独立；Tension 法线使用对应 Tension 底色图的 ST。Ramp / MatCap 使用线性 Clamp。
- 基础高光是逐灯 FP32 GGX，丝向高光是可叠加的方向瓣。直接高光总开关与强度仅影响直接高光；SH / 静态光照贴图 / APV 漫反射、探针 / 天空反射分别控制。丝向瓣不额外生成一套 IBL。
- 不预置高度、POM、涂层、第二组输入、皮肤或头发模型。薄布背光、单组 MatCap、Rim、发光按需启用。

## 覆盖与渲染

| 表面模式 | 主渲染 | 深度 / 运动 / Surface / Semantic | 描边 | 阴影 |
| --- | --- | --- | --- | --- |
| 不透明 | One / Zero，写深度 | 启用 | 按材质开关 | 按投影开关 |
| 裁切 | 同上，共用 alpha 阈值 | 同一裁切 | 同一裁切 | 同一裁切 |
| 透明 | 预乘，一次 alpha，One / OneMinusSrcAlpha | 不写 | 不绘制倒壳 | 按投影开关，以阈值裁切 |

透明 Geometry / Object 默认不发布，可显式选择前层覆盖；这不是光学不透明度。透明 OIT 仅在材质开关、Ho 相机能力与队列均满足时接管，否则使用常规透明混合。相机层掩码与深度有效性由生产者的 `_HoOITActive` 合同保证。

自动队列为 2000 / 2450 / 3000 加偏移；手动模式保留艺术家队列。描边宽度为屏幕 px，深度偏移为视空间米；平滑描边法线读取 UV2 的有符号切线空间 XY。

## Ho ABI

| LightMode | 写入 |
| --- | --- |
| HoGeometryBuffer | 最终法线 RGB 编码、线性眼深度 A |
| HoObjectBuffer | 既有身份 / 覆盖布局；支持 MSAA / Selection 分支 |
| HoGeometrySurfaceUnified | 七个颜色输出包含几何、底色、着色法线与网格法线、材质参数、分类和发光。反射率、表面归属与设备深度共用一个输出。 |
| HoSurfaceSemantic | Owner 与八个语义通道 |
| HoSurfaceCorrelatedV1 | 逐采样 Owner / 权重包，Direct3D 专用 |
| HoGeometryBufferOutlineNormalDepth | 描边法线深度与 Owner / 权重 / 覆盖 |
| HoOIT | 加权颜色累积与 revealage |

Cloth 的 SurfaceBuffer 在 Reflection.r 发布介质 F0，Reflection.g 的接收权重为零。Tension 的底色和法线进入 Forward、DepthNormals、Geometry、Surface 和 Meta；几何未变形，因此身份与 alpha 不受 Tension 着色影响。

保留 `_HoTesion*`、`_HO_GD_TENSION` 拼写；Renderer User Value 高 16 位是 Tension 槽，低 16 位是 Owner。Ho Rim 使用生产者既有 `_HO_HAIR_RIM_AVAILABLE` 全局关键字，名称不构成 Hair 包依赖。阴影接收源码快照与适配记录见 `ReceiverSources.json`。

## 迁移边界

本包不在选择 Shader 或打开 Inspector 时自动解释 lilToon 旧属性。工程迁移另行执行：保留旧倍率结果、换算描边单位、报告多段阴影与 TwoPassTransparent 差异。头发归 Hair，皮肤与眼部归 Skin，其余透明件按服装或场景职责归 Cloth / Environment。
