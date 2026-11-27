# 三阶阴影响应契约

本规范对应当前裁剪后的三阶阴影输入和数学模型。字段、默认值、类型及公共内核/参数声明的字节摘要由 shadow-response-contract.json 持有；check_three_band_contracts.py 在源码层检查九个材质 Shader。公共源码由根目录 ShaderLibrary~/Shadow 持有，各家族在 ShaderLibrary/Shadow 发布独立副本，没有运行时公共 UPM 依赖。Tools~/ShaderLibrary/manifest.json 注册副本路径与已有 GUID，sync.py --check/--write 负责只读校验与显式同步。

## 能力边界

保留三阶颜色与颜色贴图、分界、柔化、独立法线影响和阴影接收，以及总体强度、AO 影响、接收/强度遮罩、边界颜色/范围、叠乘底色、环境影响与背面强制阴影。共 28 项输入：23 项统一 float/float4 参数及 5 张共享主贴图 UV 的纹理。

删除公共模型中的颜色 LUT 模式、平面/SDF 遮罩模式、柔化遮罩、两项采样柔化和迁移专用 _ShadowResponse* 运行时状态。Skin 自己的面部 SDF 是独立 Native 能力，仅在 Native 模式使用；ThreeBand 使用真实法线坐标。Skin 的原生 Ramp 和 Commercial 的专用曲线/配色 LUT 仅属于 Native 模式，不能作为公共三阶分支的隐藏依赖。

旧 _AOStrength 在此模型中的名称是 _ShadowAOInfluence，默认 1。各包既有 _AOStrength 或 _OcclusionStrength 保留其 AO 输入权重含义，不得因恢复阴影参数而被覆盖。

## 默认值

| 输入 | 默认值 |
|---|---|
| _UseShadow / _ShadowStrength / _ShadowAOInfluence | 0 / 1 / 1 |
| 一阶颜色 | (0.82, 0.76, 0.85, 1) |
| 二阶颜色 | (0.68, 0.66, 0.79, 1) |
| 三阶颜色 | (0, 0, 0, 0) |
| 三阶分界 | 0.5 / 0.15 / 0.25 |
| 三阶柔化、法线影响、阴影接收 | 分别为 0.1、1、0 |
| 三张颜色贴图 | black |
| 强度遮罩、接收遮罩 | white，使用 R |
| 边界颜色 / 范围 | (1, 0.1, 0, 1) / 0.08 |
| 叠乘底色 / 环境影响 / 背面强制阴影 | 0 / 0 / 0 |

第二、三阶颜色 Alpha 控制各层强度；一阶颜色和边界颜色 Alpha 不参与计算。颜色贴图 Alpha 先在底色与贴图 RGB 之间混合，再乘颜色 RGB，不能把它解释为层强度。默认第三阶关闭，第二阶启用。

## 数学及调用约定

HoThreeBandCoordinates 使用各阶独立的原始/贴图法线混合，再计算 Half Lambert；混合后的法线不重新归一化。当前 Skin 的 SDF 仅属于 Native 模式，不为 ThreeBand 替换坐标。

HoEvaluateThreeBandShadow 接收已经采样的颜色及遮罩、实际 Cast 可见度和公开 AO 聚合值。内核不采样纹理、不请求灯光或管线数据。家族接收开关/强度先决定传给公共模型的 Cast 可见度，再由各阶接收权重应用一次。Cloth、Hair、Fur、Commercial 的全局接收控制和 Skin 的 _ReceiveCastShadows 门控仍由各自 adapter 负责；不能绕过现有开关，也不能再重复应用分阶权重。颜色/距离/家族灯光强度不能在调用方重复乘算。高光、反射和纤维等家族能力保留自身路径。

分界柔化沿用旧模型裁切到 0..1 的线性过渡与边界扩展；Gamma 项目强度转换沿用旧的三次多项式。公共内核和调用层关闭时均返回无阴影漫反射，不回退到 Lambert 或纤维漫反射。Skin / Eye / Commercial 的 Native / ThreeBand 是显式模型，两个模式都受阴影主开关控制。详见 [公共底座约定](18-material-foundation.md)。

## 验证边界

静态检查验证完整字段、类型/默认值、退休运行时标识、纹理/统一参数声明、权威源码及八份内核/参数声明副本字节一致、Native 资源分支及跨材质 UPM 包含边界。专用 Native SDF 不会被公共高级遮罩的退休规则误删。

源码检查不能代替 Unity 编译、实际像素数值对比、资产迁移校验及模式切换回归。修改权威内核或声明后，必须显式同步八份副本、更新契约摘要，并重新运行这些验证；不会自动覆盖家族 Receiver 或管线 RTGI。

## AO 提供方与迁移边界

本节原有“AO Source Off 仍接收 SSAO”的规定已退役。当前公共来源及各家族子集见 [公共底座约定](18-material-foundation.md)。
