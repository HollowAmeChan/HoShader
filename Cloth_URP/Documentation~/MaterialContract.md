# Cloth 贴图、覆盖与渲染通道

[材质入口](index.md) · [参数清单](MaterialContract.json) · [表面计算](../Runtime/Shaders/ClothSurface.hlsl)

## 贴图通道

| 用途 | 分图 | 打包图 `_PBRMap` |
| --- | --- | --- |
| 金属度 | `_MetallicGlossMap.r` | R |
| 介质 F0 权重 | `_ReflectanceTex.r` | G |
| 烘焙 AO | `_AOMap.rgb` | B 复制到 RGB |
| 光滑度 | `_SmoothnessTex.r` | A |

以上数据按线性采样。金属度和光滑度未绑定时取 `_Metallic`、`_Smoothness`，默认 `0`、`0.5`。有图改用独立倍率 `_MetallicMapScale`、`_SmoothnessMapScale`，初值均为 `1`。介质正入射反射率 `_Reflectance` 默认 `0.04`，乘贴图权重，金属的 F0 来自底色。打包模式未绑定时保留标量和独立 AO。

颜色与表面数据复用主色采样状态，法线复用基础法线采样状态。贴图平铺和偏移分别设置，Tension 法线例外。基础法线使用 Normal Map 导入类型。背面法线可翻转，缺少有效切线基时按网格法线计算。

## Alpha 与队列

`_AlphaMaskMode` 从 `_BaseMap.a` 出发，依次提供禁用、替换、乘、加、减。遮罩取 R，先乘 `_AlphaMaskScale` 加 `_AlphaMaskValue` 并限幅。合成结果再限幅后乘 `_BaseColor.a`。

| 模式 | 自动队列 | 颜色、深度与投影 |
| --- | --- | --- |
| Opaque | 2000 | 覆盖、不混合、写深度，投影由 `_CastShadows` 控制 |
| Cutout | 2450 | 同上，按 `_Cutoff` 裁切，默认 `0.5` |
| Transparent | 3000 | 预乘混合，关闭常规深度和运动矢量。投影开启时按 `max(_Cutoff, 0.001)` 裁切。支持独立的[透明倒壳](OutlineCompatibility.md) |

自动模式追加 `_QueueOffset`。手动模式保留材质队列。接入加权 OIT 需要 `_UseHoOIT`、当前相机的 `_HoOITActive` 和有效队列范围同时满足，材质队列须大于 `2500`。不满足时走 Forward。

## Ho 渲染接口

| LightMode | 输出或条件 |
| --- | --- |
| `HoGeometryBuffer` / `HoGeometryCoverage` | 法线、线性眼深度或覆盖 |
| `HoObjectBuffer` | 身份与覆盖，支持多重采样和选择分支 |
| `HoGeometrySurfaceUnified` | 几何、底色、着色法线、网格法线、材质参数、发光与分类。反射 R 为介质 F0、G 为零 |
| `HoSurfaceSemantic` / `HoSurfaceCorrelatedV1` | Owner 与语义权重，后者为 Direct3D 的逐样本关联路径 |
| `HoGeometryBufferOutlineNormalDepth` | 扩边后法线、深度、身份与覆盖 |
| `HoOIT` / `HoOITShadowReceiver` | 透明加权累积与 OIT 阴影接收面 |
| `HoTransparentShadowReceiver` / `HoEarlyTransparentShadowReceiver` | 非 OIT、表面 Stencil Always，按材质队列区分普通和提前接收面，提前路径要求不写深度 |

`_TransparentHoCoverage` 可为透明件发布前层几何身份，不把光学透明度写成不透明 Surface 或语义。Tension 进入前向、深度法线、几何、表面及 Meta 的相关着色。Renderer User Value 高 16 位为数据槽，低 16 位为 Owner。

[透明接收实现](../Runtime/Shaders/ClothTransparentShadowReceiver.hlsl) · [加权 OIT 接收实现](../Runtime/Shaders/ClothOITShadowReceiver.hlsl) · [接收源码清单](ReceiverSources.json)
