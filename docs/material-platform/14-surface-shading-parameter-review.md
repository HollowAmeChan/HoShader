# 表面与着色参数审查

本页覆盖 Cloth、Hair、Skin、Eye、Commercial Skin、Environment、Effect URP/BIRP、Fur 及四个 Sky Shader 的表面、着色、描边和渲染入口。AO、照明和阴影响应另行审查。依据为当前 ShaderLab、HLSL、材质 Utility 和可选 Inspector，历史迁移方案不作为运行能力的证据。

UI 对齐优先保持材质属性 ID、类型、默认值、枚举编码、贴图采样和现有渲染结果。含义不同的参数保留不同契约；只有标签、排列和实际生效条件可以直接统一。不能把同名属性当作跨材质家族的兼容协议。

## 各组分的边界

| 组分 | 负责的输入与参数 | 必须明确的边界 |
|---|---|---|
| 主色与表面 | 基础贴图和颜色、覆盖来源、表面模式、Alpha Cutoff、实际使用的色彩调整 | 覆盖与 AO 不共用含义；不同家族的颜色 A、贴图 A、独立覆盖图不能互相猜测。HSV 调整开关不能只叫“启用”。 |
| PBR / 表面输入 | 法线、法线强度、实际使用的金属度、介质 F0、光滑度/粗糙度及数据贴图 | F0/粗糙度影响直接与环境响应，不能放在只表示直接高光增益的范围中。没有实现的高度、涂层或纤维输入不新增空入口。 |
| 高光 | 直接高光增益、各自的瓣参数、确实实现的形状与法线影响 | 主光、所有实时灯、环境反射分别声明；主瓣/次瓣、GGX/丝绸和皮肤油脂分布不能仅凭“高光”互相套用。 |
| MatCap | 贴图、RGB 色、实际使用的 A 权重、混合强度与模式；特效额外支持采样/遮蔽控制 | MatCap 是艺术叠加，不解释为物理环境反射。光照颜色混合不是灯光能量增益。 |
| 背光 | 已实现的背向光响应、颜色、形状、法线/视角影响及局部遮挡选择 | Cloth 背向漫反射、Environment 主光艺术背光、Fur 纤维透射不是同一套薄片透射模型。 |
| 边缘光 | 颜色、强度、边缘宽度/柔化、光向影响及家族支持的遮蔽 | 普通边缘光与 Ho 后处理边缘光分别标注；相同宽度值不保证不同形状核具有相同外观。 |
| 发光 | 家族实际支持的发光贴图、颜色、权重和主色混合 | 不受直接/环境灯控制；RGBA 权重与仅 RGB 的输入分开声明。Hair、Commercial Skin、Fur 当前没有此模块，不补空折叠。 |
| Tension / 张力 | 管线张力数据上的拉伸/压缩阈值、权重、替换色图和法线 | 贴图生效、UV 归属和无数据时的中性行为明确说明；不重命名历史 `_HoTesion*` 传输 ID。 |
| 描边 | 真正支持的宽度空间、宽度、颜色/覆盖、扩张法线、对应空间的遮罩和偏移 | 像素、米、对象单位不能伪装为同一数值协议；某空间未使用的参数应按模式隐藏。 |
| Ho 集成 | 当前家族写入或接收的 Ho 缓冲数据、语义权重和 ID | 不重复代替材质外观控制。没有功能的家族不保留空组。阴影接收/Cast 归属由阴影响应契约统一。 |
| 高级渲染 | Cull、Stencil、Blend、ZWrite、队列及确实开放的覆盖策略 | 英文渲染术语保留原名。派生状态与可手动覆盖状态明确区分，不让预设模式与手工状态悄悄相互冲突。 |
| Sky 外观 | HDR 或程序天空所使用的颜色、亮度倍率、角度、方向和光盘 | HDR 与程序分支按模式显示；曝光倍率不能标作 EV，弧度/角度必须注明。方向 XYZ 是一个真正的向量，不拆成不相关的通道语义。 |

## 已确认的语义差异

### 基础色与覆盖

- Cloth/Environment 的基础色 A 与基础图 A 参与覆盖。
- Hair 忽略 `_BaseColor.a`；透明模式使用基础图 A × `_Opacity`，裁剪模式直接使用基础图 A。`_CardLine*` 只在裁剪/透明发片时生效。
- Skin/Eye 默认用基础图 A × 基础色 A 表示覆盖，也支持显式指定线性 Coverage Map R。AO 读取独立贴图 R。
- Surface 枚举不同：Cloth/Hair 的 0/1/2 是不透明/裁剪/透明；Environment 的 0/1 是不透明/透明，另有 Alpha Clipping；Effect 有六种渲染模式。

依据：[ClothAlpha.hlsl](../../Cloth_URP/Runtime/Shaders/ClothAlpha.hlsl)、[HairInput.hlsl](../../Hair_URP/Runtime/Shaders/HairInput.hlsl)、[HairEffects.hlsl](../../Hair_URP/Runtime/Shaders/HairEffects.hlsl)、[SkinInput.hlsl](../../Skin_URP/Runtime/Shaders/SkinInput.hlsl)、[EyeInput.hlsl](../../Skin_URP/Runtime/Shaders/EyeInput.hlsl)。

### 贴图与标量的组合

| 家族 | 当前计算 | UI 应如何说明 |
|---|---|---|
| Cloth | 未绑图时 `_Metallic` / `_Smoothness`；绑独立或打包图时用对应 Map Multiplier；F0 = 绝对线性 `_Reflectance` × R/G 权重 | “无贴图值”与“贴图倍率”分别显示，不能把前者称为贴图强度。 |
| Environment | 金属度 = `_Metallic` × 图 R；光滑度 = `_Smoothness` × 图 R/打包 A；F0 = `_Reflectance` × 权重 | 两个标量同时充当白图下的数值和有图时的倍率。金属度默认 0，绑图仍为 0；这与 Cloth 不同。若保持算法，应直接说明倍率规则；若改为独立回退/倍率，必须单独迁移现有资产。 |
| Skin/Eye | 光滑度已有“无图值/图倍率”分离；Skin F0 = 0.04 × `_SpecularStrength`，范围 0–0.08；Eye F0 固定 0.04 | Skin F0 Weight 应属于 PBR，说明 1 对应 4% 线性反射率；不叫直接高光强度。Eye 不补无实际用途的金属度输入。 |
| Commercial Skin | 光滑度 = 标量 × 图 R，宽瓣上限 0.95；窄瓣由 Oil Sharpness 向 0.95 插值，Oil Weight ×图 R 混合两分布 | 油脂是同一介质表面的两种分布，权重和为 1，不是独立叠加的涂层。 |
| Hair | RG 有符号发丝方向、B 有符号偏移、A 次瓣遮罩；白色未绑定打包图有特定中性回退 | “PBR 输入”在此是发丝表面数据，不代表金属度/F0/光滑度打包约定。贴图必须标明线性和通道语义。 |
| Fur | 粗糙度 = 标量 ×图 R，内部限制 0.08–1；毛长、密度、透射按各自图 R 相乘 | 粗糙度影响基础与纤维及环境响应；不能因关闭纤维近似而将该输入当作无效。 |

依据：[ClothSurface.hlsl](../../Cloth_URP/Runtime/Shaders/ClothSurface.hlsl)、[EnvironmentInput.hlsl](../../Environment_URP/Runtime/Shaders/EnvironmentInput.hlsl)、[SkinSurface.hlsl](../../Skin_URP/Runtime/Shaders/SkinSurface.hlsl)、[EyeInput.hlsl](../../Skin_URP/Runtime/Shaders/EyeInput.hlsl)、[skin_urp_specular.hlsl](../../Skin_URP_Commercial/Runtime/Shaders/skin_urp_specular.hlsl)、[HairPbr.hlsl](../../Hair_URP/Runtime/Shaders/HairPbr.hlsl)、[fuzz_urp_lighting.hlsl](../../Fur_URP/Runtime/Shaders/fuzz_urp_lighting.hlsl)。

### 高光作用域

| 家族 | 当前高光参数的真实作用域 | 建议的显示边界 |
|---|---|---|
| Cloth | `_SpecularStrength` 只缩放实时直接 GGX + 额外丝绸瓣；环境仍为各向同性响应。GGX 与丝绸可以同时启用。 | 直接高光强度、GGX、丝绸瓣分别表达；不能改成互斥模式而丢掉可叠加能力。 |
| Hair | 主光使用主、次瓣。逐像素附加光默认仅计算漫反射，可通过 `_AdditionalLightSpecular` 复用两瓣。主瓣强度还会抑制次瓣的权重。 | 明确逐像素附加高光、宽度定义及次瓣抑制。顶点附加光仍只有漫反射。 |
| Stylized Skin | `_SpecularStrength` 改介质 F0，影响直接和环境；`_DirectSpecularStrength` 才是直接增益。 | F0 移到 PBR；直接增益留在高光。保留属性 ID 和数值。 |
| Eye | `_SpecularStrength` 仅缩放直接高光；环境反射单独控制。 | 直接高光强度。 |
| Commercial Skin | `_SpecularStrength` 同时缩放直接与环境的双分布响应。 | 高光总增益，Tooltip 明确直接 + 环境；不能直接套用 Eye/Cloth 的“直接强度”标题。 |
| Environment | `_SpecularHighlights` 为实时高光开关；环境反射另有独立控制。 | 直接高光开关。 |
| Fur | `_SpecularStrength` 缩放直接基础/纤维高光，Sheen 是直接纤维项；`_EnableFuzzLighting` 只关闭纤维近似，基础 Lambert/GGX/IBL 仍存在。 | 主开关应表示纤维响应，不能叫照明总开关；基础粗糙度/高光强度不应被误归为只在此开关启用时有效。 |

依据：[ClothLighting.hlsl](../../Cloth_URP/Runtime/Shaders/ClothLighting.hlsl)、[ClothSpecular.hlsl](../../Cloth_URP/Runtime/Shaders/ClothSpecular.hlsl)、[HairLighting.hlsl](../../Hair_URP/Runtime/Shaders/HairLighting.hlsl)、[SkinForward.hlsl](../../Skin_URP/Runtime/Shaders/SkinForward.hlsl)、[EyeForward.hlsl](../../Skin_URP/Runtime/Shaders/EyeForward.hlsl)、[skin_urp_specular.hlsl](../../Skin_URP_Commercial/Runtime/Shaders/skin_urp_specular.hlsl)、[EnvironmentBRDF.hlsl](../../Environment_URP/Runtime/Shaders/EnvironmentBRDF.hlsl)、[fuzz_urp_lighting.hlsl](../../Fur_URP/Runtime/Shaders/fuzz_urp_lighting.hlsl)。

Hair Width 是发丝/半向量点积在半强度时的绝对值，范围 0.02–0.6，不是粗糙度或角度。Hair Shift 是对发丝方向加入法线分量的偏移，不能标作度数。Cloth Silk 使用额外艺术瓣，依赖有效切线框架；不是完整的物理各向异性 IBL 模型。上述缺失能力只作为能力边界记录，不因此新增未实现的参数。

### 颜色 A、叠加与发光

- Cloth/Hair MatCap 的贴图 A 和颜色 A 参与强度；Effect 还支持独立遮罩、混合模式、UV/视差与局部灯色/阴影影响。
- Effect `_MatCapEnableLighting` / `_RimEnableLighting` 做 `lerp(white, lightColor, weight)`，应表述为“光照颜色影响”，不是“光照强度”。
- Cloth 普通 Rim 忽略 `_RimColor.a`，Hair Rim 使用它乘强度；Environment Rim 使用颜色图 A 作为覆盖。不能只凭同名颜色属性复制 A 的语义。
- Skin/Eye 发光使用图与颜色的 RGBA，A 为发光权重；Cloth/Environment 发光只使用 RGB。当前行为可保留，但标签/Tooltip 应明确 RGB 或 RGB+A 权重。
- Ho Rim 是依赖管线的响应，不等同于局部 Fresnel Rim。Hair 当前入口位于 Ho Integration，Cloth 位于 Rim；建议按能力将接收开关和增益放在 Rim 内，并说明管线依赖。

依据：[HairEffects.hlsl](../../Hair_URP/Runtime/Shaders/HairEffects.hlsl)、[ClothLighting.hlsl](../../Cloth_URP/Runtime/Shaders/ClothLighting.hlsl)、[EnvironmentRim.hlsl](../../Environment_URP/Runtime/Shaders/EnvironmentRim.hlsl)、[effect_surface_effects.hlsl](../../Effect_URP/Runtime/Shaders/effect_surface_effects.hlsl)、[SkinInput.hlsl](../../Skin_URP/Runtime/Shaders/SkinInput.hlsl)。

### Tension 的输入约定

Cloth/Skin 的张力只使用当前已实现的拉伸与压缩分支；0.02/0.2 等阈值是管线应变响应值，不是米。没有有效 GeometryData 张力时返回中性。颜色分支需要实际绑定目标颜色图，颜色为目标替换色的乘色；法线分支单独检查目标法线是否绑定，并使用对应目标颜色图的 ST。法线图本身没有独立 ST，不应显示一个无效的 ST 控件。应在目标法线的 Tooltip 说明 UV 归属。

依据：[ClothTension.hlsl](../../Cloth_URP/Runtime/Shaders/ClothTension.hlsl)、[ClothMaterialUtility.cs](../../Cloth_URP/Editor/ClothMaterialUtility.cs)、[SkinHoTension.hlsl](../../Skin_URP/Runtime/Shaders/SkinHoTension.hlsl)。

## 描边单位与可见性

| 家族/模式 | 数值含义 | 生效的空间专用输入 |
|---|---|---|
| Cloth/Hair Pixels=0 | 实际缩放渲染像素 | 合并宽度/深度 RG 遮罩、View Depth Bias；像素扩张路径。 |
| Cloth/Hair Object=1 | `_OutlineWidth` 实际保存局部毫米；对象缩放仍影响外观 | 对象宽度 R 遮罩、对象视向偏移及 R 遮罩、顶点/GeometryData 修正、近距离补偿、零宽裁剪。 |
| Stylized Skin Pixels=0 | `_OutlineWidth`，像素 | RG 遮罩、扩张法线来源、深度偏移。 |
| Stylized Skin Millimeters=1 | `_OutlineWidthMillimeters`，世界毫米 | RG 遮罩、扩张法线来源、深度偏移。 |
| Stylized Skin Object=2 | 复用 `_OutlineWidth`，实际保存局部毫米 | 对象模式专用修正、R 遮罩、视向偏移；不使用像素/毫米模式的 RG 遮罩和 Depth Bias。 |
| Environment | 像素 | 仅现有宽度遮罩及 Mesh/UV2 法线能力，不补其他家族的对象模式空项。 |
| Effect URP/BIRP | 世界毫米；`_OutlineFixedWidth` 按视深作距离补偿 | 宽度遮罩、顶点/GeometryData 修正、毫米 View Bias、独立描边渲染状态。距离补偿不等于精确像素宽度。 |

依据：[ClothOutline.hlsl](../../Cloth_URP/Runtime/Shaders/ClothOutline.hlsl)、[HairOutline.hlsl](../../Hair_URP/Runtime/Shaders/HairOutline.hlsl)、[SkinOutline.hlsl](../../Skin_URP/Runtime/Shaders/SkinOutline.hlsl)、[EnvironmentOutline.hlsl](../../Environment_URP/Runtime/Shaders/EnvironmentOutline.hlsl)、[effect_forward.hlsl](../../Effect_URP/Runtime/Shaders/effect_forward.hlsl)。

当前 UI 应按选定空间显示对应遮罩和偏移。Skin 不能在 Object 模式仍把复用的 `_OutlineWidth` 固定标作 px；可使用无单位短标题“宽度”，在模式与 Tooltip 中明示单位，避免给同一存储属性新增别名字段。跨模式切换不做隐式数值转换或保存。

可用的原生条件示例（仅改变显示）：

```shaderlab
// Cloth/Hair 对象模式专用属性。
[ShowIf(_OutlineWidthMode, Greater, 0.5)]
// Cloth/Hair 像素模式专用属性。
[ShowIf(_OutlineWidthMode, Less, 0.5)]
// Skin 对象模式专用属性。
[ShowIf(_OutlineWidthMode, Greater, 1.5)]
// Skin 像素/毫米模式共用属性。
[ShowIf(_OutlineWidthMode, Less, 1.5)]
```

Skin 的模式编码与 Cloth/Hair 不相同，不能复用错误的阈值。真正影响所有空间的覆盖、颜色或模块主开关保持可见。

## 按能力组织条件参数

- Effect 各层的 UV0–3、Window、Triplanar、Planar、Decal，以及 URP 层 MatCap 的参数按各模式的真实读取显示。UV 映射时不铺开投射原点/旋转/尺寸、贴花深度和 MatCap VR 等无关参数。原有属性和数值均保留，不删除当前已实现的采样能力。
- Effect 1–5 层的 HSV 开关明确写作“HSV 调整”，其“流动速度”说明是 Hue 每秒变化，而 UV Scroll 的速度单位是 UV/秒。
- Environment PBR 的 Separate/Packed 与表面 Opaque/Transparent/Alpha Clip 条件目前不完整；应隐藏当前分支未采样的数据图和无效的透明混合/裁剪输入。
- SkySphere 的 HDR 分支与程序分支互斥；程序模式显示天顶/地平线/星空/光盘，HDR 模式显示 Cubemap/亮度倍率/旋转。Sun Direction 为一个 XYZ 世界方向；Disc Radius 是弧度；Rotation 是度。Exposure 是乘数，不是 EV。Cubemap/SixSided 的 `[Gamma]` 显示方式保留其现有数据约定。
- BIRP Effect 没有实际 Ho Integration 子参数或 Ho 缓冲能力，不显示只含 `_GUI_Ho` 的空折叠栏。Fur 的专用形态/毛流和 Commercial 的 Rim Shade 保留家族专属能力，不为了统一总目录补同名空项。

依据：[EffectToon.shader](../../Effect_URP/Runtime/Shaders/EffectToon.shader)、[EffectMaterialUtility.cs](../../Effect_URP/Editor/EffectMaterialUtility.cs)、[BIRP EffectToon.shader](../../Effect_BIRP/Runtime/Shaders/EffectToon.shader)、[Environment.shader](../../Environment_URP/Runtime/Shaders/Environment.shader)、[EnvironmentSkySphere.shader](../../Environment_URP/Runtime/Sky/EnvironmentSkySphere.shader)。

## 复制粘贴与升级边界

同属性 ID 当前存在不兼容含义：

- `_SpecularStrength`：Skin F0 权重、Eye/Cloth 直接增益、Commercial 直接+环境增益。
- `_OutlineWidthMode=1`：Cloth/Hair 对象空间、Skin 米制。
- `_OutlineWidth`：不同模式下的像素、对象单位或 Effect 米。
- `_BaseColor.a`、`_EmissionColor.a`：参与覆盖、忽略、发光权重等家族差异。

因此现有通用剪贴板不应作为跨家族材质迁移协议。逐组分复制先保证同 Shader/同版本正确；跨家族复用必须由明确的语义兼容声明或转换完成，不能只对同名属性批量粘贴。此处记录为契约债务，本轮不扩展通用 LWGUI 剪贴板或恢复已退役的迁移工具。

## 修订优先级

1. 先修不会改变外观的错误表述、空组和条件可见性：Effect HSV/灯色影响、Fur 开关范围、描边单位及空间专用参数、Sky 单位、Environment 输入分支。
2. 与 Skin 维护方对齐 F0 所属 PBR、描边三种空间和颜色/发光 A 的说明；不与阴影 Cast 改造同时覆盖其源码。
3. 单独决定 Environment 贴图倍率是否迁移到 Cloth 风格的独立回退/倍率。批准行为变更前只澄清当前组合规则。
4. 标明发丝附加高光的逐像素条件、Cloth 无丝绸 IBL 和 Fur 纤维近似的适用范围。见[附加光控制](20-additional-light-response.md)。

本次静态读取扫描未确认有其他完全不被运行代码或材质 Utility 使用的可见数值参数。派生队列、关键词和 pass 控制由 Editor 同步属于有效参数；Effect Layer2–5 经通用字符串循环同步关键词，不因缺少逐字属性引用判作死参数。纯 `_GUI_*` 布局占位与实际功能开关始终分别判断。
