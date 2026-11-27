# 材质公共底座与 Inspector 语义

本页取代 15 节中关于“关闭后保留另一种漫反射”和 AO Source 仍接收其他 AO 的旧约定。公共组分关闭必须是数学中性值；选择另一个着色模型必须是显式的模式选择。

## 阴影

界面统一叫 Shadow / 阴影。关闭 `_UseShadow` 后，直接漫反射是材质漫反射颜色乘真实光色、距离衰减和灯光强度，不乘 NdotL、Cast 或三段着色。灯光的颜色、Cookie、Rendering Layers 及距离衰减仍是灯光输入。独立高光、纤维和透光保持其自身角向分布，不回退到别的漫反射模型。

Skin、Eye、Commercial 的 Native / ThreeBand 是启用阴影时的模型选择，两个模式都受同一开关控制。新材质保留旧 lilToon 的三段参数和 `_UseShadow=0` 默认值。旧 Native 材质之前的开关只作用于 ThreeBand，升级资产时显式保留其原本隐式启用的 Native 状态。

Cloth、Environment、Skin、Eye 使用旧版 `_HoRPShadowMode` ABI：Main=1，Full=2。主灯自动接收可用的 Ho 发布；Full 另允许附加灯匹配 Ho 发布；Main 仍保留附加灯原有 URP 阴影。没有发布时 receiver 返回原生结果，不需要材质级 Ho 开关，也没有 `_CLOTH_HO_SHADOWS`、`_ENVIRONMENT_HO_SHADOWS`、`_SKIN_HO_CAST_SHADOWS` 变体。全局接收强度和三段各自的 Cast 接收权重仍分层生效。

三段使用网格法线与最终贴图法线的独立混合，遵循旧模型不重新归一化的约定。三段法线强度默认都为 1。附加灯即使由渲染器选择顶点照明，也必须在片元重新逐灯求值；提前汇总的 Lambert 颜色无法保留三段坐标，也不是阴影关闭时的中性值。Effect 没有法线贴图输入，两个法线参数相同是明确的能力子集。

Inspector 将第一、第二、第三段和过渡色分成子折叠。第二、第三段颜色的 A 为零时只保留颜色输入，隐藏该段其余控件，保留所有已保存的参数。条件显示不改变组件复制范围。

## 公共函数归属

权威源码在 `ShaderLibrary~/`，UPM 发布副本位于同名 `ShaderLibrary/` 路径，由 `Tools~/ShaderLibrary/manifest.json` 注册并校验字节和 GUID。各包仍可独立安装，不增加 Common UPM 依赖。

| 路径 | 公共职责 | 适配层保留内容 |
|---|---|---|
| AO/HoAmbientOcclusion.hlsl | 来源判断、可见度组合、等级/对比度、额外压暗 | 烘焙通道、Ho AO/SSAO 可用性和采样坐标 |
| PBR/HoSurfacePBR.hlsl | 标量/贴图选择、金属 F0、漫反射能量、法线方差过滤 | 贴图布局、独立 ST、已分配标记 |
| Specular/HoSpecular.hlsl | FP32 GGX、相关 Smith 可见度、Schlick Fresnel | Hair 各向异性、Cloth Silk、Commercial 双瓣权重、Fur 纤维项 |
| Emission/HoEmission.hlsl | 发光乘色、底色影响和中性关闭 | 各家族贴图 Alpha 的既有含义 |
| MatCap/HoMatCap.hlsl | 遮罩作为混合权重，基础 Add/Multiply | 视图坐标、RGB 遮罩、多种混合模式 |
| Outline/HoOutline.hlsl | 像素投影偏移、乘色、物理宽度位移 | GeometryData、顶点修正、覆盖率和渲染 Pass |
| Environment/HoEnvironmentReflection.hlsl | 场景、后备、覆盖 Cubemap 与 URP 探针混合 | 各家族环境 BRDF、平面反射和强度 |

基础 GGX 返回 URP 无 PI 光照约定下的 `pi * BRDF * NdotL`，调用者不能再乘一次 NdotL。特殊瓣在同一表面定义上扩展，不能在组分关闭时替换为基础瓣。

AO Source 的公共数值为 Off=0、Baked=1、Realtime=2、Mixed=3。Off 返回 1，Baked 不接收实时提供方，Mixed 使用 min 而不是重复相乘。Skin/Eye 保留独立烘焙通道选择；Commercial 使用 URP SSAO 作为实时子集；Effect 只有烘焙纹理能力；Fur 的根部遮蔽属于专有纤维模型。能力子集需要说明，不能把不同来源都叫“源模式”。

## 环境 Cubemap

按漫反射、反射、自定义 Cubemap、平面反射排列子折叠。自定义图有 Scene=0、Fallback=1、Override=2，默认保持场景。未分配自定义纹理时保持场景，不产生黑色覆盖。

Fallback 只替换局部探针未覆盖的天空份额，保留探针重要性、混合、包围盒投影和 Atlas 采样（按各材质声明的 URP 变体）；不按亮度猜测缺失。Unity 给默认天空绑定的无限范围不属于局部探针。Override 则替换整个探针/天空结果。平面反射保持其独立提供方。输入需要带适当 Mip 的 Cubemap，普通 Mip 并不等同于 GGX 预过滤；当前遵循 URP 的 Mip 采样约定。

Commercial 原先的间接高光辅助函数也返回漫反射 GI，调用处又加一次漫反射 GI；现在该函数只返回环境高光，避免重复计能。

场景探针、天空及自定义 Cube 共用三线性 Clamp 采样器，保留 Mip 之间的插值，并控制张力、裁切与双探针同时启用时的采样器数量。表面贴图保留各自的采样状态；Skin 张力的两张法线共用基础法线采样状态，UV 变换和强度仍独立。

## Inspector 与存储

所有主折叠、子折叠默认关闭，使用 LWGUI 的 Advanced 和 BitMask。子项使用上下文短名称；Stencil 保持 Ref、Read Mask、Write Mask、Comp、Pass、Fail、Z Fail 等术语。Stencil 的数值始终可见，位按钮编辑 0..7。主体与描边各自折叠，Skin 描边新增独立中性 Stencil 状态。

折叠标题右侧菜单支持复制（包含贴图）、复制数值、粘贴及原有复位。复制数值不覆盖纹理及 ST；子折叠也有完整组件范围。显示条件只控制可见性，不删除隐藏参数或改变复制所有权。

描边的物理长度现在实际保存为毫米，Shader 在几何计算边界转换为米；像素模式仍保存像素。局部宽度由旧的局部单位×0.01 改为局部毫米，旧值乘 10；物理宽度及深度偏移的米值乘 1000。Skin 的世界宽度属性名为 `_OutlineWidthMillimeters`。GUI 不再代替存储做单位换算，原生平铺界面、Material API 和 MPB 使用同样的单位。常用上界为 10 mm / 8 px，已有材质保持等效外观。

Effect 每层分 HSV、颜色渐变、坐标、遮罩、混合子折叠。HSV 使用中性参数表示无作用，撤掉多余的启用入口；旧开关原本就是运行时判断，不应声称它曾产生编译变体。AO 压暗、张力拉伸/压缩使用独立子折叠。

## 法线高光抗锯齿

这是用最终法线的屏幕导数估计像素内法线变化，再增加有效粗糙度以抑制尖锐高光闪烁的过滤。适合细密法线、高光较窄、物体远离或运动的情况；代价是高光略宽和导数计算。它不是法线强度、MSAA 或阴影过滤。Cloth 默认强度为 0，放在 PBR 的高级高光过滤折叠中。

参考源：旧 `lilToon/Assets/lilToon/Shader/Includes/lil_common_macro.hlsl` 的 `lilResolveAdditionalLightVisibility`，LWGUI 1.x 的 Advanced/BitMask，URP 17.3 `GlobalIllumination.hlsl` 的探针分配，以及 [Filament 高光抗锯齿参数](https://github.com/google/filament/blob/main/docs/Materials.md.html)。Inspector 控件说明见 [LWGUI 1.x](https://github.com/JasonMa0012/LWGUI/blob/1.x/README_CN.md)，环境照明对照 [Unity Graphics](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/ShaderLibrary/GlobalIllumination.hlsl)。

## 验证责任

静态契约只证明字段、顺序、翻译覆盖和库副本一致。发布前还要运行真实 Inspector、GPU 三段逐段法线/开关/附加灯/Cast、环境 Cubemap 缺失/后备/覆盖/黑色局部探针，以及组件开关和描边回归。一次性资产过渡脚本仅保存在外部临时目录，不能进入 HoUnityTools 或任何产品 Editor 菜单。

2026-11-27 使用 Unity 6000.3.15f1 / D3D12 私有工程完成：10 个 Shader 的 108 个 Pass／变体组合及 8 个高负载组合编译；三段与关闭语义 1557 项、Main／Full 218 项、环境与组件开关 338 项、Effect 782 项、13 个 Inspector 12645 项、复制粘贴 51 项、公共数学 588 项。公共 GGX 与独立 FP64 参考的最大相对误差约为 1.05e-6。描边、Hair 开关／照明和运动回归也通过；这些记录不替代工程画面的人工验收。

BIRP 的四灯分支显式声明片元 `VERTEXLIGHT_ON` 变体，避免仅有顶点阶段关键字时片元分支被预处理移除。相机 ForceVertex 与受控四灯输入均有亮灯／灭灯及阴影关闭对照。旧的导入权重和材质 Ho 开关／Cast floor 测试由当前三段及 Main／Full 检查替代。

现有 Environment 映射器直接复制三段参数、Main／Full 和 AO Source；逐段 Cast 不再被额外乘入全局接收强度。4 个工程材质仅补齐原本隐式启用的 Native 阴影，或把已关闭 HSV 的遗留值恢复为中性；提交后原有工作区修改清单保持一致。

实际毫米存储验收：123 个工程材质与 6 个包内预设完成换算；160 个匹配材质的继承值通过 480 项物理等价检查。独立迁移前／后 GPU 对比覆盖五个物理描边家族及 Environment 像素对照，77 项通过；包含可见颜色、Ho 深度／法线及 owner 输出。单位变更也同步调整零宽裁剪阈值、生成器和示例。
