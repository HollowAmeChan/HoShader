# 表面材质分类审核

技术 ID 对应 [techniques.json](techniques.json)。共同入口是唯一 `HoShader/Endfield/URP/Character`，`_MaterialType` 选择家族；Body/Cloth/Face/Hair/Eye/Overlay 是同一链的不同消费者。2026-11-16 清理已移除无原生依据的历史调参和近似效果；正式导入选中原始输入。

## 基础数据与采样（SURF-001、002）

主要实现：`EndfieldInput.hlsl`、`EndfieldNativeSampling.hlsl`，原始资源 importer 与 `EndfieldExternalInputs`。通道、固定 slot 及压缩流程以 Texture 注册表为准。

- D/Base alpha 按家族参与 AO、散射、alpha clip 或透明，不能统一解释为不透明度。
- Body/Cloth 法线 XY 为 `(R*A,G)*2-1`，先重建 Z，再缩放 XY。raw raster N/T 先组合再归一化，之后施加原 front/back factor；Face 选中无贴图的几何 normal 路径。
- 表面 Base/Bump/Packed/Emotion/Highlight/Emission/MatCap 对应原 SampleBias；SDF/RD/RS/skin LUT 的所选分支使用 LOD0；HairLine 是不带两种 bias 的隐式 Sample。
- 原生 actor profile → 相机 API → URP 的 mip bias 有独立优先级。当前捕获 -1 不写入 URP `_GlobalMipBias`，不用纹理 `mipMapBias` 冒充 runtime 原始输入。
- 显式静态 Repeat/Clamp sampler 保留原 MinMagLinearMipPoint；ForceEnable 各向异性对资产 sampler 的影响已有独立负例和修复，不能只看 `.meta` 的 FilterMode 下结论。

证据：[SurfaceChannelCoverage](../Archive/2026-11/SurfaceChannelCoverage.md)、[NativeNormalAudit](../Archive/2026-11/NativeNormalAudit.md)、[NativeSurfaceMipBiasContract](../Archive/2026-11/NativeSurfaceMipBiasContract.md)、[WholePsSnapshotAudit](../Archive/2026-11/WholePsSnapshotAudit.md)。正常 decode 和原 block 保留不等于屏幕目标尺度下的全部 minification 已同帧对齐。

## Body / Skin（SURF-010）

实现：`EndfieldSkin.hlsl`、`EndfieldLighting.hlsl`、`EndfieldIllumination.hlsl`。女管 Body 不启用 P 图，使用原 body D/N、face RD、skin LUT 以及原始 scalar Specular/Smoothness。

原式保留 shadow-dependent camera-modified H/NDF、`.04*Specular` F0、`.96*(1-metallic)` diffuse energy、CMM 控制的 rim-albedo。RD 的 RGB 色度/亮度恢复与 A 明暗 gate 分开，不能用直接乘 RD.rgb 或普通 GGX 替代。skin LUT 在 Emotion 后、rim tint 前索引。

已通过独立内核、真实 production caller 与选中原完整 PS 对照；开放项为其它皮肤/天气分支、Auto IV、原游戏运行时值和相同原模型变形/镜头的整景比较。额外艺术 SSS 不属于已恢复目标。

## Cloth（SURF-020）

实现：`EndfieldLighting.hlsl`、`EndfieldEnvironment.hlsl`。P.R/G/B/A 分别为 metallic/reflectivity/shadow/smoothness，启用 P 时不额外乘 inactive no-map scalar。RS 是二维线性图：U=`D_raw*(alpha²+.0001)`，V=`(1-metallic)*(1-smoothness)`；保留原半向量、NDF/visibility 与 CP 控制。

当前四件女管 cloth 的 clear coat 都为 0，不能由其通过认定非零分层完成；无依据的通用清漆和额外 broad/aniso 波瓣已删除。Cloth03 alpha test 依真正 keyword，不以 `_AlphaClip` scalar 的历史值替代；Cloth04 发光使用原黄色 `(1,.8947368,0,1)`、brightness3。原 BC6H 反射、CP16 yaw/LOD/rational BRDF 独立于舞台反射。

证据：[WholeClothDxbcParityAudit](../Archive/2026-11/WholeClothDxbcParityAudit.md)、[WholeClothCubemapDxbcParityAudit](../Archive/2026-11/WholeClothCubemapDxbcParityAudit.md)、[Cloth01SurfaceGeometry](../Archive/2026-11/Cloth01SurfaceGeometry.md)、[EnvironmentNativeAudit](../Archive/2026-11/EnvironmentNativeAudit.md)。部分历史 PS fixture 只用 black cube；真实 cubemap 的保真/采样与完整反射图像须分别读证。

## Face（SURF-030、031）

Face 固定使用恢复的皮肤公式与原生 wrapped SDF；GooAngle 等历史解法及其选择参数已删除。SDF 从动画头部 frame 计算投影/左右镜像，保留 camera/light wrap、平均 RG 阈值和 CMM.G 与几何 NoL 的混合。不能用 SDF 来消除真实头发/面罩遮挡。

CMM 是一份原 linear-clamp implicit-mip 样本，R/G/B 分别参与原 rim/geometry/specular 门控；不另造全局脸部阴影开关。Highlight 保留 XY 偏移和 RGB，只进主光；Emotion 是 `_EMOTION_MAP` 真 keyword 下的 2×2 atlas 替换/alpha blend，不能以绑定贴图自动启用。Face 额外 CP14/15/16.z Rim 与 CP8/9 AutoRim 不合并。

证据：[SkinNativeAudit](../Archive/2026-11/SkinNativeAudit.md)、[WholeFaceDxbcParityAudit](../Archive/2026-11/WholeFaceDxbcParityAudit.md)、[SecondarySpecularNativeAudit](../Archive/2026-11/SecondarySpecularNativeAudit.md)。运行时 expression 索引/混合、原游戏相同 pose 与机位仍未闭合；constructor fallback CP14=0 不代表所有时刻无 Face Rim。

## Hair / HairT（SURF-040、041）

实现：`EndfieldHair.hlsl`、`EndfieldHairCore.hlsl`。HN.RG diffuse normal、BA specular normal，P.R 选择各向异性参考 frame，P.G reflectivity，P.A 次瓣。原主瓣 200-power RS 坐标、strict ToH>0 gate、次瓣 exponent/抑制、2^-14 主 half guard、Line 乘性压暗/饱和度与 Stroke signed R shift 均分开。贴图存在不自动打开 `_STROKE_ON`；女管 Line 开启、Stroke 关闭。

HairT 使用自己的已经 directional-strengthened scene R/role G，不能读 opaque raw RG 或重复应用 role strength。其独立 receiver pass 和原 alpha/深度状态不能由普通 Transparent 模式推断。split BA specular normal 不随 diffuse normal 做 backface flip。

证据：[HairCoreNativeAudit](../Archive/2026-11/HairCoreNativeAudit.md)、[WholeHairDxbcParityAudit](../Archive/2026-11/WholeHairDxbcParityAudit.md)、[WholeHairTDxbcParityAudit](../Archive/2026-11/WholeHairTDxbcParityAudit.md)、[HairTShadowInputsAudit](../Archive/2026-11/HairTShadowInputsAudit.md)。已知 dry 程序没有独立 height-darkening 证据，不能补自创高度渐变并称原生。原完整 pre-depth/眉眼穿发、所有材质 variant 和原 GPU palette 仍未整体复现。

## Iris / Brow（SURF-050）

实现：`EndfieldEye.hlsl`。Iris 保留 UV 圆盘、视差 Y×.25、两套伪球 normal、RGBA MatCap 交叉混合、原 highlight 与 alpha scattering。Eye 家族不叠通用 GGX；Brow 是 Eye 家族但没有 iris/MatCap/highlight keyword，不是 Overlay，也不强制 alpha clip。

证据：[WholeIrisDxbcParityAudit](../Archive/2026-11/WholeIrisDxbcParityAudit.md)、[WholeBrowDxbcParityAudit](../Archive/2026-11/WholeBrowDxbcParityAudit.md)。虹膜局部公式不能自动产生“眼睛在头发前显示”，此项取决于深度/身份/调度。

## Overlay / VFX / Outline（SURF-060、070、080）

眼影/眼白影/影卡继续用上述 Character 材质的专用 passes，由专用 Feature 执行原乘法及 PreDepth，详见 [渲染阶段档案](03-RenderFeatures.md)。toppotential VFX 只有原输入闭包与诊断路径，不能把被禁用对象计作完整 VFX 已还原。

CharacterOutline 是反向 hull、FOV/投影宽度、可选 smooth normal/宽度-Z mask、alpha clip 的普通材质 pass，无须新 Feature；它不等于原内部深度边线或所有屏幕描边。

材质无旧资产兼容负担：Body/Face/Hair 由材质家族固定选择原生局部公式，移除历史公式切换；历史角度 SDF、旧 Kajiya/第二发束高光、通用 MatCap/虹彩、艺术 SSS、额外几何 Rim、清漆近似及 LUT BRG/Y-flip 已从 Properties/CBUFFER/消费者删除，研究证据保留在归档。暗部底色亮度/饱和度、面部高光强度、虹膜与 Feature 输入仍有实际消费者，按所属正式分组维护。当前保留 15 个贴图槽，稳定 ID 不因删除而重排。
