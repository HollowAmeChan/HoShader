# Commercial 皮肤响应 · URP

[包入口](../README.md) · [参数与色彩空间](Skin_URP.md) · [材质契约](MaterialContract.json) · [Shader](../Runtime/Shaders/SkinUrp.shader)

**`com.hoshader.skin-urp`**　Unity 6000.3 与标准 URP 17.3.0。`Ho/Skin/URP/Commercial` 是皮肤漫反射与高光模型原型，独立于 [Stylized / Eye](https://github.com/HollowAmeChan/HoShader/blob/main/Skin_URP/Documentation~/index.md)。可选 [HoShader LWGUI](https://github.com/HollowAmeChan/HoShader/blob/main/LWGUI/Documentation~/index.md) 提供分组和专用控件。缺少兼容版本时使用原生属性，仍执行材质校验。

## 两种阴影响应

| `_ShadowMode` | 受光如何变成颜色 | 材质资源与边界 |
| --- | --- | --- |
| Native · 0，默认 | 法线与光方向、接收阴影和 AO 先映射到 255×1 线性曲线，再查 256×64 预设色表。横轴为阴影等级，纵轴为冷暖。 | 渐变与 RHalf 曲线挂在各自的 `.mat`，色表可共享。复制后曲线独立。自定义色表留空时保留灰度曲线。 |
| ThreeBand · 1 | 三阶颜色与贴图、分界、柔化、法线影响和 Cast 接收直接参与漫反射。AO 仍可用。 | 切入该模式保留已有曲线与 LUT。空原生槽不会仅因 ThreeBand 校验而创建纹理。切回 Native 后再核对曲线与配色。 |

`_SkinResponseWeight` 默认 0.75，控制冷暖取样。切换预设与自定义贴图时核对 [LUT 颜色解码](Skin_URP.md#两层资源)。运行时直接换图需同步 `_SkinResponseManualSRGB`，防止重复或漏做颜色转换。

## 光照拆分

- **直接高光**　`_UseSpecular` 默认开启，只切换直接 GGX 的宽窄两瓣。关闭时保留高光强度、油脂与环境反射。用 DirectSpecular、IndirectSpecular、OilMask 和 Roughness 对照。
- **边缘**　Rim 与 RimShade 有独立变体，默认关闭。前者叠加亮部，后者先作用于漫反射。薄度接口预留，默认没有输入。色表与边缘响应不能代替实际厚度透射。
- **Pass**　`UniversalForwardOnly`、`ShadowCaster`、`DepthOnly`、`DepthNormalsOnly`、`MotionVectors`、`Meta`。检查目标相机需要的 Pass 与材质变体。

## 对照资产

`Tools → HoShader → Skin` 下的 `Create LUT / Palette / Specular / Rim Comparison Scene` 分别生成曲线、配色、高光与边缘对照。菜单会请求保存当前改动，以 Single 模式新建场景，在 `Assets` 下写入独立目录。生成逻辑见 [SkinLutDemoScene](../Editor/SkinLutDemoScene.cs)。
