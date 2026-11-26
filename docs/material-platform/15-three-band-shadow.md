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

分界柔化沿用旧模型裁切到 0..1 的线性过渡与边界扩展；Gamma 项目强度转换沿用旧的三次多项式。公共内核关闭时保留旧模型的平色返回，调用方的原生关闭路径由家族定义：

| 家族 | 未启用公共三阶着色时 |
|---|---|
| Cloth / Environment | 原生 PBR 漫反射 |
| Hair | Lambert 漫反射、SH 与原有头发高光 |
| Effect URP/BIRP | 原生特效照明，不叠加三阶颜色 |
| Fur | 原生纤维漫反射；高光、绒光和透光独立 |
| Skin / Eye / Commercial | _ShadowMode=0 保留专用 Native 响应，1 使用公共 ThreeBand |

因此不能将所有关闭路径改成平色，也不能把 Native 专用 LUT 当成应全部删除的旧三段运行时状态。材质迁移按原资产语义显式选择模式与三阶开关，不由 Inspector 被动绘制或纹理名称决定。

## 验证边界

静态检查验证完整字段、类型/默认值、退休运行时标识、纹理/统一参数声明、权威源码及八份内核/参数声明副本字节一致、Native 资源分支及跨材质 UPM 包含边界。专用 Native SDF 不会被公共高级遮罩的退休规则误删。

源码检查不能代替 Unity 编译、实际像素数值对比、资产迁移校验及模式切换回归。修改权威内核或声明后，必须显式同步八份副本、更新契约摘要，并重新运行这些验证；不会自动覆盖家族 Receiver 或管线 RTGI。

## AO 提供方与迁移边界

公共参数 _ShadowAOInfluence 只控制传入 AO 对三阶坐标的影响，不统一各家族如何取得 AO。材质的 AO Source 选择器通常选择烘焙/Ho 提供方；家族原有 URP SSAO 路径仍属于管线策略，不能把 Source Off 描述为全局关闭 SSAO。

| 家族 | 进入三阶坐标的 AO | SSAO 和公开输入范围 |
|---|---|---|
| Cloth | min(ClothAO, SSAO.indirectAmbientOcclusion) | SSAO 关键字启用时仍进入坐标；_AOSource Off/Baked/Realtime/Mixed 只选择材质烘焙/Ho 来源，Off/Baked 不排除这一路 SSAO |
| Hair | HairAOVisibility，Mixed 为烘焙 R 与 Ho AO 相乘 | 此路径没有 SSAO；_AOInput Off 对压暗和三阶坐标都返回 1 |
| Stylized Skin | surface.ao × SkinRealtimeAO | SSAO 在三阶漫反射之后作用于最终直接/间接光，不移动三阶坐标；公开烘焙与 Ho 强度/遮罩/等级/对比度，没有统一 Source 枚举 |
| Eye | 烘焙遮蔽 × Ho AO | 当前三阶输入没有 SSAO；保留底色 Alpha/遮蔽贴图选择与烘焙/实时强度，没有统一 Source 枚举 |
| Environment | min(surface.occlusion, SSAO.indirectAmbientOcclusion)，再按既有策略接入 Ho AO | SSAO 独立于 _UseRealtimeAO；该开关只控制 Ho AO |
| Commercial Skin | ThreeBand 使用 CreateAmbientOcclusionFactor 的 indirectAmbientOcclusion | 包含加权烘焙遮蔽和引擎 SSAO；Native 的 _AOToShadowStrength/_SSAOToShadowStrength 是独立 Native 响应权重，不冒充公共三阶权重 |
| Effect URP/BIRP | AOMap.R，经 _AOStrength 加权 | 三阶输入没有 SSAO/Ho AO；_AOStrength 是输入权重，_ShadowAOInfluence 是独立输出权重 |
| Fur | CreateAmbientOcclusionFactor 的 indirectAmbientOcclusion | 使用原生遮蔽/SSAO 聚合值，保留根部遮蔽和绒毛控制，没有材质 Source 枚举 |

迁移保留公开 AO 来源、贴图、遮罩、强度、明确 Off 和明确零值；旧隐藏 _ShadowResponseMaskParams.w 仅映射到 _ShadowAOInfluence。退休的隐藏 AO 副本不再构成一条不可见运行路径，也不为没有某个来源选择器的家族补造字段。这是材质数据保留，不表示不同家族或旧隐藏路径能得到相同像素。

Native Skin/Eye 和 Commercial 保留专用配色与 LUT；Commercial Native 的 AOToShadow/SSAOToShadow 仍只支配 Native。由旧曲线拟合到当前线性三阶时，旧 Effect 的 smoothstep、SoftLight 与部分配色/端点也可能有模型差异。应按材质检查结果，不能宣称这次恢复已经达到渲染图像完全一致。严格统一 AO 提供方或 Source Off 的范围属于后续运行时改造，需要单独图像回归。

Unity 6000.3/D3D12 实测未绑定的 ShaderLab black 采样值为 RGBA(0,0,0,0)，Texture2D.blackTexture 的 Alpha 也为 0，因此保留三张颜色贴图的旧 black 默认值，无需增加贴图存在性 uniform。旧 Int 属性仍由 float 存储，资产迁移应保留对应存储语义。
