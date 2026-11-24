# 13 原始数值的语义与源消费者

日期：2026-11-24。本页解释已经解包的衣料数据如何进入原着色计算；各 UV 裁片原值见 [12](12-PracticalMaterialValues.md)。按用户本轮要求，不做目标 Shader 适配。P 等数据图保持线性数据域，0–1 只表示 `byte/255`，不进行 sRGB 解码。D.RGB 的颜色合同另论。

## P 的四通道及有效标量

| 输入 | 选定原衣料语义 | 当前实现的可复查消费者 |
|---|---|---|
| P.R | metallic；介电质与有色金属 F0 的混合权重 | [EndfieldLighting.hlsl:379](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl#L379)、[164](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl#L164) |
| P.G | reflectivity；介电底层 `F0 = .04 × G` | [EndfieldLighting.hlsl:164](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl#L164) |
| P.B | 原衣料 shadow/AO 输入，参与原光照门控 | [EndfieldLighting.hlsl:386](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl#L386)、[EndfieldIlluminationBinding.hlsl:251](../../ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl#L251) |
| P.A | smoothness；`perceptualRoughness = 1 − A` | [EndfieldLighting.hlsl:380](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl#L380) |

原 `_METALLICSPECGLOSSMAP` 变体直接使用 P.R/A，原无图分支的 Metallic/Smoothness 不再乘一次。当前适配器在 `nativeIllumination && Cloth && UsePackedMap` 时保留这个选择（375–380）；其它预览路径先做 `_Metallic × P.R`、`_Roughness × (1−P.A)`，并可能施加法线方差过滤（371–384）。不能用预览路径的乘法解释原生变体，也不能把保存的 `_Metallic=1` 当作整片布是金属。

P.B 在原实现中参与直接光的阴影/ramp 门控；通常只作用于环境光的目标 PBR AO 槽不能保留同一效果。把 P.B 搬入该 AO 槽只是一种自行选择的环境压暗，需要单独比较，不是源阴影响应的等价转换。

本机原始 Cloth01 exact-symbol 反编译文件为 `D:/ZMD_unpack/work/secondary_specular_validation/ExactSymbolHLSL/M_actor_endminf_cloth_01.pixel.symbols.hlsl`，SHA256 `4E4F022EFF57BA670BA7F5F7B11561DD428EEAF2AD61FF4A636E1B88DFB0C0DC`：302–307 直接取 P.R/G/B/A 并反相 A；1073–1085 给出 `.96×(1−metallic)` 漫反射能量、`.04×G` F0 及 roughness² 下限。其 native666 / parameter113 的身份与完整 DXBC 对照边界见 [WholeClothDxbcParityAudit](../../ZMD_URP/Documentation~/Archive/2026-11/WholeClothDxbcParityAudit.md)。反编译文本是算术解释，原始 DXBC 才是该历史测试的执行 oracle。

## Smoothness、roughness 和高光宽度

原程序内部的 roughness 是感知粗糙度 `r`，微表面分布宽度另为 `α = max(r², 1/128)`；NDF 又使用 `α²`。下面是源着色计算量的解释，原贴图读数仍是 P.A，不把计算量当成另一套贴图原值。[底层消费者](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl#L153) 和 [丝光消费者](../../ZMD_URP/Runtime/Shaders/EndfieldSilk.hlsl#L55) 使用同一 α 下限。

| P.A byte | smoothness | 感知 roughness `1−A` | 原衣料 αNDF |
|---:|---:|---:|---:|
| 51 | .200000 | .800000 | .64000000 |
| 102 | .400000 | .600000 | .36000000 |
| 128 | .501961 | .498039 | .24804306 |
| 153 | .600000 | .400000 | .16000000 |
| 179 | .701961 | .298039 | .08882737 |
| 204 | .800000 | .200000 | .04000000 |
| 230 | .901961 | .098039 | .00961169 |
| 232 | .909804 | .090196 | .00813533 |
| 233 | .913725 | .086275 | .00781250 |
| 238–239 | .933333–.937255 | .066667–.062745 | .00781250 |

连续 smoothness 达到 `.91161165` 后，底层与丝光的 α 不再随 smoothness 变窄；8 bit 原值的第一个饱和档为 233。该结论只针对所示 NDF 宽度。RS 的 V 仍为 `(1−metallic)×r`，原环境反射的 mip 仍为 `5 + 1.2×log2(max(r,.001))`，所以高端 A 值不是全面等价：[RS 查询](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl#L172)、[环境查询](../../ZMD_URP/Runtime/Shaders/EndfieldEnvironment.hlsl#L40)。

更窄与更亮也须分开。当前原生底层主光是 `F0 × RS × clothLobe`，lobe 有 20 上限；半向量受视线、相机和 shadow 控制（148–179），不是普通 `normalize(L+V)`。相同 smoothness 能给出不同位置、宽度和强度的高光。

## 原生消费者中的 reflectivity

源底层的完整式为 `lerp(.04×P.G, albedo, P.R)`。例如 `R=0,G=255` 得到介电 F0=.04；`R=0,G=254` 为 .039843。不能把 G=1 填成 metallic=1 或直接 F0=1。R 在 0…1 byte 的裁片可作为自有非金属布料的 metallic=0 起点，保留这些压缩后极小非零值通常不具有材质分类意义。

原生环境底层同样使用 `.04×G`（[EndfieldIlluminationBinding.hlsl:393](../../ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl#L393)）。当前 generic helper 与非原生环境中的 `.08×reflectivity`（Lighting137、523）不定义这条原生衣料路径。原环境还有独立 rational BRDF、cubemap、mip、阴影和 CP 输入；匹配 F0 只匹配一个切点。

本页仅解释原程序如何消费原值，不提供 lilToon 或其它目标 Shader 的参数适配。源 P.G 的实测数据仍按 G 原值报告；源消费者中的 F0 是后续计算量，不能反过来替换原贴图读数。

## 法线、Silk 与 Coat 的数值门控

原法线的 `xy=2×(R×A,G)−1`，先重建 Z，后乘 XY strength，组合原插值 TBN 后归一化。BC5 的采样 A=1，故其 authored 输入为 RG；不要从解码 PNG 的 B=0/A=255 推断额外 authored 通道。[EndfieldNativeNormalCore.hlsl:6](../../ZMD_URP/Runtime/Shaders/EndfieldNativeNormalCore.hlsl#L6) 与原 Cloth01 exact-symbol322–341 相符。原 G 没有额外反相；目标法线若采用相反副切线约定，需要随其约定转换，不能凭预览亮暗任意翻 G。`(127,127)` 也不是精确零：解码 XY≈(-.003922,-.003922)，在单位正交 TBN、strength1 时只约 .318° 偏斜。

Silk 必须启用 `_SILK_STOCKINGS`；Advance>.5 才读取高级 mask。[基本分支](../../ZMD_URP/Runtime/Shaders/EndfieldSilk.hlsl#L21) 的 thickness=`D.A×BaseColor.A`，再推导 viewOpacity 与 anisotropy。基本分支最终 `a=−lerp(AnisoDirection,.5,saturate(thickness×.5))`，所以 scalar AnisoDirection 不是最终瓣参数或任意旋转角。高级 mask.R 乘丝光强度，G 给带符号的双轴偏好；B/A 只在非零 wetness 时改变 roughness/thickness。当前实际 caller 将 wetness 固定为0（[Lighting419](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl#L419)）。Base.A 的这项用途也不等于普通混合透明度。

| 冻结材质记录 | 有效值与数值推导 |
|---|---|
| Seraph Cloth03 | Silk on；Advance0；Int=.2、MinAtMinWetness1、Falloff0、Value1.7、AnisoDirection−.04、Min/MaxAffect0/.9；故 dry intensity=.2。S1 的 D.A=17…64 byte、BaseColor.A=1，最终 a≈−.027765…+.022；S2 的 D.A=33…74，最终 a≈−.038353…+.005059。SilkMask 未绑定。 |
| Ardelia Cloth04 | Silk on；Advance0；Int0、MinAtMinWetness1、Falloff0、Value−1.39、AnisoDirection−.658、Min/MaxAffect0/.9；新增丝光瓣强度=0，视角染色仍可执行；若 thickness1，a=.079。BumpScale1.29。 |
| Yvonne Cloth03 | 两块选区的底层 P.R=0…1 byte，接近非金属；独立 Coat on，Coat Smoothness.85→roughness.15、α=.0225；CoatMetallic.517、白 CoatColor→涂层 pre-RS F0=.53632。NormalMode1；独立 Mask.R 控制覆盖。强反光表层不要求布底 metallic=1。 |
| Ardelia Cloth05 | Coat on；Smoothness.908→roughness.092、α=.008464；CoatMetallic1、有色 CoatColor；无 P，底层 Metallic.768、Roughness.595；未绑定 CoatMask，当前 shader 默认白，不能据此宣称源 authored 微涂层。 |
| Lifeng01/02、Ardelia02、Karin01 | Packed/Bump on；无 Silk/Coat keyword。保存 Silk Int5、Coat Smoothness.95（Karin为0）都不能让关闭的分支参与。 |

Coat 的[实现](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl#L182)为 `F0coat=(.04+.96×CoatMetallic)×CoatColor`，然后可乘 RS；它与普通底层 P.R 不同。Mask.R 是覆盖，保存的 `_ClearCoat` 主要驱动启用关键词，当前采样值没有再乘这个 float。Yvonne .517 是偏金属涂层的实际参数，不能当作普通无色介电保护膜的默认值。CoatColor 要经过对应颜色上传合同，表中的彩色属性记录不是可随意当作线性 F0 的 RGB。

表中当前导入材质记录来自冻结 [material-inventory.json](../../Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/source-survey-final/material-inventory.json)，SHA256 `ecf421e10a134974b28667e16236b66d9dad74326dc5bd397d776bc01692d3c2`；S/Y 的更早裁片参数同时保存在各自 sample.json，来源见 [05](05-ReferenceFindings.md)。这些记录证明保存值与绑定关系，不等于已确定源游戏每帧选择的 variant。Seraph 的原精确 PS 与三帧 dry 参数证据另见 [表面审核](../../ZMD_URP/Documentation~/TechnicalAudit/01-SurfaceMaterials.md)。

还原结果须分别检查：纹样与频率、法线形状、高光宽度、高光幅度/颜色、灯光/ramp/环境，以及最终显示。上述转换能确定前三者的一部分输入，不能单靠几组 slider 宣告原游戏画面等价。
