# 独立渲染扩展接入表

调研日期：2026-11-14。本文用于选择后续接入方案；“本机有实现”仅表示读到相应生产者、消费者或契约源码，**不表示 ZMD 材质已接入或通过视觉验证**。

## 当前边界

基础材质应独立运行于 URP 17.3，不要求安装 Ho 的 Renderer Feature。基础色、法线、打包材质参数、漫反射色带、材质高光、面部 SDF、头发各向异性、眼部 MatCap/视差、自发光、材质空间 Rim，以及标准 URP 主光/附加光阴影均可在材质 pass 内完成。这里的 SDF 是美术控制的明暗分区，不能视为来自真实发束遮挡的阴影。

场景深度、对象语义、多对象遮挡、跨像素滤波、独立阴影图、屏幕空间间接光或透明排序，需要额外渲染阶段。基础包只为这些效果留下接口，不自行生成对应纹理，也不默认安装 Feature。

## 仓库归属与证据版本

| 代号 | 本机仓库 | 调研时提交 | 角色 |
| --- | --- | --- | --- |
| U | `D:/Unity_Fork/HoUrp17.3.0` | `df159689e0636c9fa71725e932f2609e844f506c` | URP 基座，包名仍是 `com.unity.render-pipelines.universal` |
| E | `D:/Unity_Fork/lilToon-URP-Extensions` | `380c6310907ec4d7eee906d3c04e9c3283e04f5a` | Ho 专用效果、GB/OB/SB/AC 数据体系，包名 `jp.lilxyzw.liltoon.urp.extensions` |
| L | `D:/Unity_Fork/lilToon` | 本机工作树 | 已有 Ho 材质消费者，可核对语义，不应将其中接口视为自动适用于本包 |

下表源码路径以对应代号的仓库根目录为起点。E 大部分代码位于 `lilToon.URP.Extensions.*` 命名空间。不要把 HoURP 基座和 Ho 扩展包混为一个依赖项。

## 效果选择表

| 目标效果 | 已有实现 / 真实源码入口 | 接入所需输入与约定 | 建议 | ZMD 状态 |
| --- | --- | --- | --- | --- |
| 主光、附加光与标准级联阴影 | U `ShaderLibrary/Lighting.hlsl`、`RealtimeLights.hlsl`、`Shadows.hlsl` | 标准 URP 灯光、阴影宏与 ShadowCaster/Depth pass | 保持基础路径，无需 ZMD 独立 Feature | 基础实现范围 |
| 角色高分辨率自阴影、软阴影 | E `Runtime/CharacterShadow/HoCharacterShadowRendererFeature.cs`、`HoCharacterShadow.cs`、`Shaders/HoCharacterShadowSampling.hlsl` | `HoCharacterShadow` 登记角色；OB Renderer 身份；`_HoCSAtlas`、`_HoCSActive`、组/部件表；采样文件也依赖 RTShadow 采样契约 | 优先接现有 Ho-CharacterShadow；不要另建功能重叠的 ZMD shadow atlas | `_ExternalSelfShadow` 接口；适配未完成 |
| 独立附加灯、第二方向光阴影 | E `Runtime/ShadowCast/HoShadowCastRendererFeature.cs`、`Shaders/HoShadowCastSampling.hlsl`、`HoShadowCastShaderContract.cs` | `_HoShadowCastAtlas`；`HoShadowCastMainAttenuation` / `HoShadowCastTryGetAdditionalLightAttenuation`；容量 keywords `HO_SHADOW_CAST_CAPACITY_MEDIUM/HIGH` 与 CPU 档位一致 | 角色确有多灯投影需求再接，避免同一灯重复乘两份 shadow attenuation | 仅调研 |
| 发束对脸的屏幕空间投影 | E `Runtime/CharacterSpecialization/HoCharacterSpecializationRendererFeature.cs`、`HoCharacterSpecializationSettings.cs`、`HoCharacterSpecializationShaderConstants.cs` | OB 的 Face/Hair 标签与角色组；`_HoCharacterHairShadowParams*`、颜色；Feature 的语义、捕获和合成链 | 优先复用现有 hair shadow，针对 ZMD 的脸/发子网格补语义适配；这是屏幕空间近似，不能标为游戏原算法 | `_ExternalHairShadow` 接口；适配未完成 |
| 被头发遮挡的眼睛可读性 | E 同上；`Shaders/HoCharacterCaptureCommon.hlsl` | `LightMode=HoCharacterCapture`；`LilHoCharacterBuildCaptureOutput` 双 MRT；OB Eye/Face 标签，角色 ID；`_lilHoCharacterEyeColorTexture` / `EyeDataTexture` | 使用既有 eye reveal；需要真实材质 capture pass，不以透明混合代替 | 基础包不启用；capture pass 待接 |
| 屏幕空间亮边 / 深度边缘光 | E `Runtime/ScreenProcess/ScreenProcessShaderConstants.cs` 的 `EdgeLightShaderName`；`Runtime/CharacterSpecialization/HoCharacterSpecializationSettings.cs` 的主体 / 增强轮廓 | GB 法线深度、AC/OB 角色覆盖与选择；Feature 后处理参数；与材质 Fresnel Rim 的算法和输入不同 | 先比较 ScreenProcess EdgeLight 与 CharacterSpecialization 主体轮廓，选一条适合参考画面的链；都不是只加一张 Ramp 就可完成 | `_ExternalScreenRim` 接口；适配未完成 |
| 屏幕描边、内轮廓与外扩场 | E `Runtime/CharacterSpecialization/Shaders/HoCharacterSubjectOutline.shader`；`Runtime/GeometryBuffer/HoGeometryBufferShaderConstants.cs`；`Runtime/GeometryData/HoGeometryDataRendererFeature.cs` | `HoGeometryBuffer` / `HoGeometryBufferOutlineNormalDepth` pass；OB owner；修正后的几何法线，角色语义，像素宽度 | 优先已有 GB/GD + CharacterSpecialization；需要与基础包轮廓需求单独验收 | 仅调研 |
| GTAO / 接触遮蔽 | E `Runtime/GTAO/HoGTAORendererFeature.cs`、`HoGTAOShaderConstants.cs` | GB normal-depth、运动/历史数据；公共 `_HoAOTexture.r` 是可见度，1 为无遮挡；它不是金属度或“阴影比例” | 后续桥接到间接/直接明暗响应时分别控制，不将 AO 重复相乘 | 无默认依赖；尚无专用 AO 权重属性 |
| SSGI / 彩色反弹光 | E `Runtime/SSGI/HoSSGIRendererFeature.cs`、`HoSSGIShaderConstants.cs` | `_HoGITexture`；GB 几何和屏幕历史；输入源、时间滤波与曝光域需要核对 | `_ExternalGI` 作为线性间接光输入的权重接口；接入时确认其添加位置，避免同一 GI 既材质采样又屏幕合成 | 接口；适配未完成 |
| Ray-traced 软阴影 | E `Runtime/RTShadow/HoRTShadowRendererFeature.cs`、`HoRTShadowReceiver.cs`、`Shaders/HoRTShadowSampling.hlsl` | DXR/RT 配置、OB 接收组；`HoRTShadowTryMainVisibility(positionWS, owner, out visibility)`；有效生产者、owner 和深度关联检查缺一不可 | 性能与平台允许时作为高质量可选方案；不要绕过 owner/depth 验证直接采 `_HoRTShadowVisibilityTexture` | 仅调研 |
| 屏幕 SSS / 透射扩散 | E `Runtime/SubsurfaceScattering/HoSubsurfaceScatteringRendererFeature.cs`、`HoSubsurfaceScatteringShaderConstants.cs` | AC 覆盖率与 SB 表面参数；profile ID、厚度、透射；`_lilHoSSSDiffusedTexture` 等是屏幕合成资源 | 女管皮肤先用材质色带建立基准；确需空间扩散时再接 Ho-SSS，不重复开发 blur feature | 无默认依赖；材质厚度语义 pass 待补 |
| 透明层次 / OIT | E `Runtime/OIT/WeightedOITRendererFeature.cs`、`WeightedOITShaderConstants.cs` | 自定义 `LightMode=lilToonOIT`，accumulation/revealage MRT；不是标准 Forward pass 的直接替代 | 角色透明遮罩优先 alpha clip；有真实多层透明排序问题时再加通用 Ho OIT 材质适配 | 标准透明基础路径；OIT 未接 |
| 地面反射 / 平面反射 | E `Runtime/PlanarReflection/HoPlanarReflectionSurface.cs`、`HoPlanarReflectionRendererFeature.cs` | 镜面平面组件、SB 反射参数、GB/OB/AC；`_HoPlanarReflectionProcessedTexture` | 属于预览环境可选效果，不是女管角色材质复刻的阻塞项 | 仅调研 |
| 氛围、体积光、镜头与调色 | U 标准 Volume 后处理；E `Runtime/Atmosphere/HoAtmosphereRendererFeature.cs`、`Runtime/VolumeLight/HoVolumeLightRendererFeature.cs`、`Runtime/ScreenProcess/ScreenProcessRendererFeature.cs` | 相机、光照/深度、Volume、颜色空间和曝光策略 | 先用中性材质预览，再根据参考添加；不以强后期掩盖材质错误 | 环境可选，不是基础包依赖 |

## 跨 Shader 适配的基础数据

下列 Pass 并非已经加入 ZMD shader；它们是复用现有 Ho 效果前需要实现并验证的数据契约：

| 数据 | 生产 / 消费入口 | 必须保持的语义 |
| --- | --- | --- |
| Object Buffer / 稳定身份 | E `Runtime/ObjectBuffer/HoObjectBufferShaderConstants.cs`、`Shaders/HoRendererIdentity.hlsl`、`HoObjectBufferGroup.cs` | `LightMode=HoObjectBuffer`；Renderer Shader User Value 的低 16 位是 OB partId，高 16 位给 GD；Face/Hair/Eye 标签在 OB 部件表中。缺失 OB 时角色捕获不应伪造身份。 |
| Geometry Buffer | E `Runtime/GeometryBuffer/HoGeometryBufferShaderConstants.cs` | `HoGeometryBuffer` 与可选 `HoGeometryBufferOutlineNormalDepth`。深度、normal、coverage、owner 必须匹配实际 alpha clip、蒙皮与双面规则。 |
| Surface Buffer | E `Runtime/SurfaceBuffer/HoSurfaceBufferShaderConstants.cs`、`Shaders/HoSurfaceBufferCommon.hlsl` | `HoSurfaceBuffer`、`HoSurfaceSemantic`；使用共享 octa 法线与 owner 两字节编解码。颜色、发光、材质参数、反射、分类、owner 应由真实材质输出。 |
| Attribute Composite | E `Runtime/AttributeComposite` | 合成 OB 与 SB 的归属和语义，不能通过“材质名包含 hair”代替每像素身份。当前 Ho-SSS 等消费者以 AC 为门面。 |
| Eye / Face capture | E `Runtime/CharacterSpecialization/Shaders/HoCharacterCaptureCommon.hlsl` | `HoCharacterCapture` 双目标输出、捕获覆盖率和线性深度；复用 `LilHoCharacterBuildCaptureOutput`，裁剪规则与主 pass 相同。 |

### 建议的接入次序

1. 固定中性光照，先完成女管理员真实贴图、脸/发/衣/眼分类与骨架动画预览，保存基准截图。
2. 为基础材质增加可选 Ho 适配 include / companion shader；只在安装 E 时编译，避免基础 UPM 包产生硬依赖。
3. 先做 OB/GB/SB/AC 的数据输出与调试视图，验证轮廓、蒙皮、裁剪、owner、法线的一致性。
4. 接 CharacterShadow 与 CharacterSpecialization 的头发投影/眼睛可读性，每次只开一个效果作 A/B 对比。
5. 再选择屏幕 Rim、AO、GI 或 SSS。对于已作为屏幕合成的效果，基础材质接口应保持中性，不能又在主 pass 加一次相同贡献。

## 基础包已保留的材质入口

| 属性 | 默认值要求 | 物理量 / 用途 | 接入时注意 |
| --- | --- | --- | --- |
| `_ExternalSelfShadow` | 0 | 外部自阴影贡献权重 | 生产者输出必须定义为可见度（1=无遮挡）或阴影量（1=遮挡），适配器只转换一次。必须有逐相机有效性。 |
| `_ExternalHairShadow` | 0 | 头发对脸的独立遮蔽权重 | 只作用于真实 Face 语义；若由 Ho Feature 后合成，不得再次乘基础颜色。 |
| `_ExternalScreenRim` | 0 | 屏幕空间边缘亮度贡献权重 | 外部纹理的曝光域、线性色域与像素宽度须明确定义；与材质 Rim 可独立开关。 |
| `_ExternalGI` | 0 | 外部线性间接辐照贡献权重 | 黑为中性输入；避免屏幕合成和材质消费双重添加。 |

`Runtime/Shaders/EndfieldInput.hlsl` 定义了以下独立全局输入。它们不是 Ho 内部资源的别名；适配器必须显式发布。上述四个 float 只是材质消费契约，不承诺任何现有 Ho Feature 会自动向它们发布资源。

| 全局输入 | 内容 | 有效性 / 中性值 |
| --- | --- | --- |
| `_EndfieldExternalFlags` | x=自阴影，y=屏幕 Rim，z=头发投影，w=GI；分量大于 0.5 表示对应纹理对当前相机有效 | 默认全 0；每个相机开始必须清零。不可沿用上一相机/帧的有效标记。 |
| `_EndfieldSelfShadowTexture` | R=线性可见度，0 全遮挡、1 无遮挡 | 无效时 flags.x=0；有效中性纹理是白色 |
| `_EndfieldHairShadowTexture` | R=Face 专用可见度，0 全遮挡、1 无遮挡 | 无效时 flags.z=0；有效中性纹理是白色 |
| `_EndfieldScreenRimTexture` | RGB=线性加法光照贡献 | 无效时 flags.y=0；有效中性纹理是黑色 |
| `_EndfieldGITexture` | RGB=线性间接光贡献，在 albedo 调制之前消费 | 无效时 flags.w=0；有效中性纹理是黑色 |

所有纹理使用当前相机归一化屏幕 UV，XR 通过 `TEXTURE2D_X` 对应数组切片。Ho 的 raw RTShadow 包含 owner/depth 验证等额外契约，不能直接绑定到这个简化 visibility 输入；必须在适配阶段完成表面关联与拒绝策略。屏幕空间 Feature 在透明物体后执行时，也不能将它尚未产生的结果倒接给同一帧的早期材质 pass。

## 可能需要新增的内容（尚未实现）

| 候选内容 | 为什么可能需要 | 建议落点 | 优先级 |
| --- | --- | --- | --- |
| ZMD ↔ Ho 通用材质 pass adapter | Ho 现有生产链主要已有 lilToon pass 消费者；ZMD shader 需要正确输出相同 GB/OB/SB/capture 数据 | 单独可选适配模块，依赖 E，基础包不强依赖 | 高，选择 Ho Feature 后实施 |
| 具有线性中性值与逐相机 valid mask 的外部输入桥 | 防止上帧/其他相机资源残留及未运行的 Feature 产生假阴影 | 小型桥接 pass，发布颜色/可见度和有效标记，不重做 AO/GI 算法 | 高，实际接接口时实施 |
| 若现有 Ho 屏幕亮边无法达到参考效果，再加专用 ZMD 屏幕 Rim | 需要原画面 / 抓帧证明其深度步进、半径和合成与现有 EdgeLight 不同 | 在既有 ScreenProcess/CharacterSpecialization 增加可配置算法；避免先另建一套 | 待 A/B 结论 |
| 基于光空间头发深度的脸部阴影 | 仅当屏幕近似在侧面/遮挡/镜头旋转时明显不够，且高精角色自阴影仍无法满足美术目标 | 角色专化中可选光空间发束遮挡，复用角色登记与 atlas 生命周期 | 低，需参考与性能证据 |

验收须同时看最终画面与数据消费者调试：生产者纹理“有内容”并不证明正确的角色/部件/深度样本被材质消费。当前表仅完成本机源码审阅，适配条目在编译、运行和视觉 A/B 通过之前均保持“未完成”。
