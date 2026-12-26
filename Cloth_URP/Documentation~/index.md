# Cloth URP · 衣物、丝绸与配件

**`Ho/Cloth/URP/Cloth`** · `com.hoshader.cloth-urp` · [参数清单](MaterialContract.json) · [材质选型](https://github.com/HollowAmeChan/HoShader/blob/main/Documentation~/materials.md)

衣物的底色、微表面、AO 和法线常驻。缎面沿切线方向叠加高光，半透明纱层可独立控制透光、投影和描边。拉伸与压缩细节由 Ho 的运行时几何数据驱动。

## 按需求定位

| 目标 | 关键输入 | 判断依据 |
| --- | --- | --- |
| 布料与金属配件共图 | `_PBRInputMode`、`_PBRMap` | 线性 RGBA 依次为金属度、介质 F0 权重、AO、光滑度。各通道倍率见[贴图与渲染通道](MaterialContract.md) |
| 缎面高光 | `_UseSpecular`、`_UseSilk`、`_SilkStrength`、`_SilkAnisotropy`、`_SilkViewShift` | 旋转灯光观察丝向瓣。切线退化时只保留基础 GGX |
| 薄布透光 | Backlight、Flip Normal、Cull | 背光作用于明暗。实际透明度由表面模式和 Alpha 决定 |
| 受力褶皱 | Tension 的 Stretch / Compression 两套底色与法线 | 需要 Ho GeometryData，检查已登记的渲染器和拉伸或挤压响应 |
| 外轮廓、透明边、局部遮挡 | Outline 和两组 Stencil | [几何描边、顶点色与覆盖](OutlineCompatibility.md) |
| 半透明交叠 | Transparent、Use Ho OIT | 普通相机走预乘混合，匹配的 Ho 相机可加权合成 |

## 光照与纹理

**逐灯高光**　基础 GGX 和丝向瓣共用直接高光控制。`_AdditionalLightIntensity` 管附加光总强度，`_AdditionalLightSaturation` 控制染色，`_AdditionalLightSpecular` 同时作用于两个高光瓣。`_AdditionalLightLimit` 为正时限制附加光合计的最大 RGB 分量。环境漫反射、探针和天空反射独立控制，丝向瓣不再生成额外环境反射。

**三阶阴影**　`_UseShadow` 默认关，启用后可分别控制三个分界、柔化、法线影响、接收量与颜色。第二、三阶颜色的 A 是层强度，颜色贴图的 A 控制底色与贴图颜色混合。`_ShadowAOInfluence` 调整 AO 对阶级的影响，额外压暗使用 `_UseAODarkening`。AO 默认 Baked，Realtime 需要有效的 Ho AO 输入。

**局部效果**　MatCap 通过独立 UV0 变换的 R 遮罩选择区域，黑色保持输入，白色允许 Add 或 Multiply。Rim 与 Ho 灯光边缘贡献分开控制。发光使用 `_EmissionMap` 与 `_EmissionColor`。

## Tension 的输入边界

对接 Ho GeometryData 时保留属性的实际拼写 `_HoTesionEnabled`。两路响应使用各自 Range 与 Strength，默认范围均为 `0.02–0.2`。缺失的目标图不参与对应项混合，法线沿用同路 Tension 底色图的 UV 变换。

拉伸、压缩改变颜色和着色法线，不移动顶点或更改覆盖。只有受力时才希望出现纹理变化的材质，要分别对照静置、伸展和压缩姿态，避免把模型变形本身归因于 Tension。

## 编辑器接入

批量分配材质后调用 [`ClothMaterialUtility.SyncMaterial`](../Editor/ClothMaterialUtility.cs)，同步贴图存在标记、表面模式、关键字、渲染队列、深度和相关 Pass。单独更新屏幕阴影接收状态可调用 `SyncScreenShadowSurface`。仅改 `_SurfaceMode` 浮点值不会同步整组渲染状态。

[材质验证入口](https://github.com/HollowAmeChan/HoShader/blob/main/Cloth_URP/Tests~/README.md) · [Ho 渲染扩展](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/README.md)
