# 终末地角色材质研究记录

调查日期：2026-11-14。目标是女管理员（`endminf`）的材质与动画预览；本文区分原始属性证据、公开复刻算法和本包工作假设，不将近似实现称为游戏源码移植。

2026-11-15 新增用户提供的 Warfarin Studio 查看器实际部署代码对照，见 [WarfarinStudioReference](WarfarinStudioReference.md)。已对应脸部接收遮罩、Rim 资源门控及原展示舞台；查看器本体开源身份尚未确认。本轮交付方向统一为一套正式材质与渲染链，需要的 Feature 直接依赖，不继续维护零 Feature 与研究回放两套交付方案。

## 当前原始数据优先级（修正早期结论）

2026-11-14 已继续推进 `D:/ZMD_unpack`，真实恢复了**当前安装版本女管理员**的模型闭包、14 个原始材质、38 张导出纹理，以及与十个实际材质关键词相匹配的原始 D3D11 像素程序和可读反编译 HLSL。原始资源位于 `output/endfield/builds/20261016_66da2b09/models/endminf_uimodel_original/`，程序位于同 build 的 `work/shader_inline_recovery_v1/SelectedHLSL/`。这不再只是 Yvonne sibling 迁移证据。

此前 `metadata_only`/`m_UseExternalBlobs=true` 的判断是**解析器版本结构错配**：实际 Shader 尾段是 `m_EnableShaderLODStreaming` 和内联 `subShaderBlobs`，不能按旧 CB3 的 external PPtr 结构读取。独立恢复器对旧闭包七个 Shader 全部消费到对象末尾，D3D11/Vulkan 的 LZ4 chunk 完整解压，并从原始 DXBC 容器按 Shader 子程序条目/关键词选择变体。原始程序恢复与最终 URP 画质等价是两项不同的验收条件；后者尚未完成。

原始 Texture2D header 也已逐对象完整回放：**RD、RS 是 Linear + Clamp，不是 sRGB**；Skin LUT 与 MatCap 是 sRGB。旧用户包的 `.meta` 不具有原始真值优先级。`unity_material_inputs.json` 无损保留原始 float/color/texture ST/keywords；`unity_resource_settings.json` 保留 sRGB/filter/wrap/mipmap、renderQueue/disabledPasses。隔离测试导入器据此覆盖社区材质残留，输出映射与未实现项审计。

高价值修正：原生头发 HN.RG 是漫反射法线、HN.BA 是高光法线；P.R 混合各向异性切线来源，不是球形法线混合。原生眼睛使用中心圆遮罩、只在虹膜内渐变的视差，Y 位移额外乘 0.25，以及分开的受光/MatCap 伪球面法线。相关式子已和当前女管原生 HLSL 交叉核对，社区球形法线/普通眼睛 GGX 路径仅作为显式旧兼容模式保留。

## 本轮结论

1. 现成 Unity URP 项目、MME 项目、Blender 工具和近期 HGRP 属性/反编译归档均可访问。并非只有数月前的旧解包结论。
2. 最直接的宽松许可算法参考是 `congyuxiaoyoudao/Endfield_Character_Rendering`（MIT）、`qiudashu233/MyZmdShaders`（公开 Unity URP 复刻，仓库未声明根许可证）和 2026-09-22 更新的 `chris0214/Arknights-Endfield-MME-Shader`（自创代码 MIT，附资产许可边界）。本包独立实现，默认不携带这些项目的模型、贴图或源码。
3. **服装属性图不能按普通 ORM 猜通道：R = Metallic，G = Specular/Reflectivity，B = Shadow/AO，A = Smoothness，Roughness = 1 - A。** 公开 HGRP 属性标题与两个独立复刻实现互相支持。
4. 女管头发 HN 不是普通 RGB 法线。当前原生程序已明确 RG 漫反射、BA 高光，以及 P.R 的各向异性 frame 混合；社区“细节/平滑法线、球形法线”的实现保留为研究对照，不再作为原生语义。
5. 本机用户动作包已经有女管 FBX、动画 FBX、11 个预配置材质和 35 张 PNG。**这些 `.mat` 是前人配置的复刻材质，不能当作原始 HGRP 材质参数。** 当前已另外恢复同名女管原始数据；用户包继续提供经过验证的动画源，不能覆盖原始材质参数与纹理设置。
6. SDF、彩色 RD/RS、金属/粗糙度、法线、MatCap、环境反射、头发双瓣各向异性、眼睛视差与材质自身透明均可在普通 URP 物体着色中实现。基础 inverted-hull 轮廓已实现；屏幕空间轮廓、头发投影/飘眉排序、专属角色屏幕阴影、屏幕 SSS/SSR/景深另列 Feature 接口和接入表。

## 公开仓库快照

日期是本轮 GitHub REST API 读取到的默认分支最后一个 commit 的 UTC 日期；`pushed_at` 另有差异时明确说明。仓库网页和 API 可继续变动，下面固定 commit 便于复核。

2026-11-14 又以 `git ls-remote origin HEAD` 直接复核 MyZmdShaders、Endfield_Character_Rendering、MME、Perlica 和 FractalMiner，五个远端 HEAD 均仍等于下表固定快照。另隔离克隆 FractalMiner 当前快照，确认当前 EndField 目录只有七个归档；本机用于公式 A/B 的 `HGRP/*_Fix.shader` 来自另一个已存在的历史检出 `64598e12dfdf7587e0669f9d96fda42a445dbda4`，不能误称为当前 HEAD 文件。

| 项目 | 最后 commit / 固定快照 | 许可核对 | 内容与本轮用途 |
|---|---|---|---|
| [Endfield_Character_Rendering](https://github.com/congyuxiaoyoudao/Endfield_Character_Rendering) | 2025-11-24，`2634c570011f0dd2c9199dc0e719136c69ca933e` | `LICENSE.txt` 为 MIT，版权 TheOnlyProblem 2025 | Unity URP，自定义 Lit/材质编辑器、PBR+NPR、视差眼睛、前发透明/飘眉、平滑轮廓法线。源码的屏幕深度 Rim 和头发阴影依赖相应相机纹理/绘制顺序，不能直接当作不需要额外上下文的材质。用于通道与分层思路交叉验证。 |
| [Arknights-Endfield-MME-Shader](https://github.com/chris0214/Arknights-Endfield-MME-Shader) | 2026-09-22，`f9e90932a25678101e3e28a8d91663fa0706a4ed` | 实读根 `LICENSE`：项目自创代码与文档 MIT；第三方资产不自动授权。GitHub API 的 `NOASSERTION` 不代表没有许可证。 | 新近完整参考，含服装、头发、皮肤、脸、眼睛与材质 GUI。MME/DX9 专用，不能直接放入 URP；用于 P 通道、HN 双法线、RD alpha、SDF 多种响应和光照约定核对。FaceDepth、ZMDshadow、屏幕 Rim 为跨物体/屏幕效果。 |
| [MyZmdShaders](https://github.com/qiudashu233/MyZmdShaders) | 2026-04-20，`650745732f8251db150744eab60eb01613d1ecc8` | 未发现 LICENSE | Unity URP 复刻，`ZmdHairToonMain.hlsl` 明确 Kajiya RS：U=`200*log2(sqrt(1-ToH^2))*reflectivity`、V=`pow(dot(view/HN camera-plane),LutVPow)^2*step(ToH)`，P/ORM 的 R/G/B/A 与 HN 双法线混合可直接核对；Face/ Eye 也有 SDF、圆盘视差和角膜球面法线。仅登记公开研究入口，不复制源码入本包。 |
| [Perlica Character Shader](https://github.com/Morgana-lgtm/Arknights-Endfield-Inspired-Perlica-Character-Shader) | 2026-07-15，`40c92292eb49ecadb3a2ad4159176f0ec47e436a` | 未发现 LICENSE | Unity 佩丽卡复刻，含 NPR 各材质和自定义后处理。不复制源码入本包；其角色定制值不能直接套到女管。 |
| [FractalMiner](https://github.com/ShiyumeMeguri/FractalMiner) | 2026-11-06，`d43df7d7ad69379e6523ae7634d6d86ab8dc239a` | 根 AGPL-3.0；归档内游戏反编译物的权利不能由根许可证推导 | 当前 `Assets/Project/EndField/` 提供 `AllShader_0.5.27/1.1.9/1.2.4/1.3.3/1.4.4/1.5.3/1.6.3.7z`。本轮仅将 1.6.3 存入隔离研究目录，核对 HGRP 属性契约，不将归档/游戏 shader 复制进可分发 UPM。 |
| [endfield-godot](https://github.com/EvanLuo42/endfield-godot) | 2026-09-17，`251e35cc599e1adda3680e22a5411b1dd553e4e9` | 未发现 LICENSE | 新近 Godot 复刻，树内有 surface/skin/face/hair/eye/outline 与深度 Rim/Bloom/Tonemap。跨引擎视觉参考，不能直接重用。 |
| [endfieldtools](https://github.com/ijbolnation/endfieldtools) | 2026-06-01，`c072fd80af0cdd0234057186c8481c26bdae5b54` | GPL-3.0 | Blender/Goo Engine 自动导入和专用材质；作者说明对 1.1 版本更新过，含官方 MMD 表情到原模型的迁移工作流。本轮不改用 Blender 完成 Unity 预览。 |
| [gacha-setup](https://github.com/PaoloESAN/gacha-setup) | commit 2026-11-09，`8a18b2c8b7e61891dd58502fb40b3f238a161f40`；推送 2026-11-13 | GPL-3.0 | 近期 Blender 5.2+ 工具；README 明列 AKE、Xiyang/Endfield PBRToon。可用来后续检查 Blender 工作流，本轮 Unity 模型动画已现成，不引入此依赖。 |
| [Vector-WHite/EndfieldShader_-shader-](https://github.com/Vector-WHite/EndfieldShader_-shader-) | 2026-10-12 创建/推送 | 无许可、仓库大小 0 | 实测 Git tree 返回 HTTP 409 空仓库。虽搜索命中且日期新，不能算可用的新实现。 |

搜索实际使用 GitHub REST `search/repositories` 的 `Endfield shader`、`终末地 shader`、`Endfield URP`、`Endfield Rendering`，再对候选调用 repository/commits/tree 和 raw 文件；没有把搜索摘要当作已验证代码。

## 贴图语义与证据位置

| 输入 | 当前可靠契约 | 直接证据 / 限制 |
|---|---|---|
| 服装 P / `_MetallicGlossMap` | R 金属，G 高光反射系数，B 阴影/AO，A 光滑度；roughness 使用 `1-A` | FractalMiner 1.6.3 `characternpr.shader` 第 31 行属性标题；MIT MME `internal/endfield_cloth.hlsl` 1842–1851；MIT URP `EndfieldLitInput.hlsl` 的 `_RENDERTYPE_CLOTH` 分支。P 图本机 meta 为 `sRGBTexture: 0`。 |
| 服装 N | RG 解包 XY，重建 Z | MIT MME `EfClothSampleBaseNormalTS`。应按线性数据导入，避免 Unity 普通 NormalMap 重排/压缩破坏自定义 RG 契约。 |
| 头发 HN | 原生 RG 漫反射、BA 高光，P.R 选择各向异性 frame；Z 在 XY scale 前重建 | 当前女管原生 Hair PS；MME/MyZmd 的“常规/平滑层混合”另作社区对照，不能覆盖原生程序证据。 |
| RD / Diffuse Ramp | RGB 参与色度校正和保亮度组合，A 为明暗混合权重 | 当前原始 Texture2D header 证明 Linear、Clamp、单 mip。旧用户包 face RD meta 的 sRGB 设置错误，已以原始 sidecar 为准。 |
| RS / Spec Ramp | 彩色高光响应图；可用二维采样，不能只当灰度强度 | HGRP `_SpecRampMap`、MIT MME 头发 RS 的视向/高光范围二维坐标。需要单独强度控制；不能从文件名推断统一的取样方向。 |
| SDF | 左右光向决定 U 镜像；RG 含两个作者绘制响应 | MIT URP 使用 `(R+G)/2` 与角度阈值；MIT MME 同时保留 front-G/back-R 的阈值方案及均值 RG 的连续角度方案。两者都是复刻约定，需角色脸部转灯验证。只用 R+任意线性阈值应标为简化。 |
| cm_M / `_SDFMask` | 多通道脸部控制，不能当作一张全局 SDF 开关 | HGRP skin 属性标题为 `RimMask/SDFMask/FlatSHMask`；MIT URP `faceAreaMask.g` 控制下巴几何法线过渡；MIT MME `CMM.G` 为 SDF/几何混合，R 用于皮肤散射区域，A 参与面部色彩过渡。 |
| D alpha | 不一定是透明度，脸/身体常参与 AO | MIT URP skin `occlusion=albedoAlpha.a`；MIT MME face AO。透明/裁切必须按材质类型显式设置，不能因为 D 有 alpha 就统一 Transparent。 |
| Stroke/Line/RS | Stroke R 各向异性、G 高光偏移；Line 可控制细发丝；RS 是二维彩色高光查找 | HGRP hair 属性标题 `Stroke Map(R:anisotropy G:specular offset)`；本机女管 HairLineTex 的 ST 为 `(9.3,1,-0.32,0)`，不要丢失平铺/偏移。公开 MME `EfHairKajiyaKayF0` 的 U/V 分别由 half-vector 圆柱角与 view/HN 投影构成，当前 URP 已作为可调 Kajiya adapter 接入。 |
| Shadow LUT | 根据底色生成美术暗部色，与最终色调映射 LUT 不同 | HGRP skin/hair 的 `_ShadowLutTex`；本机存在 `femaleskincolor02_lut_D`。`ReverseToneMappingLUT` 是用户包的复刻参数，不能自动视为本游戏原始槽。 |

### SDF 最小验证要求

将角色头骨局部前/右/上方向显式绑定，不能用模型根节点朝向代替动画中的头部朝向。光源应测试正面、左右侧面、背面和近乎垂直五种姿态，检查左右镜像、鼻影、下巴和头发遮盖。垂直光投影长度接近零时给稳定退化值，避免除零/NaN。材质参数保留 SDF 强度、软边、阈值偏移和调试视图；最终选择应由本机预览截图决定。

## 本机资源结论

源目录：`D:\BaiduNetdiskDownload\女管42和伊冯解包动画\ENDMINF`。只读使用，测试副本与研究下载放到 `Tests~/ZMD_URP/`；不向 UPM 提交模型、动作、贴图和归档。

| 女管材质 | 精确槽引用 / 已知内容 |
|---|---|
| cloth_01、cloth_02 | 共用 cloth_01_D / N / P；cloth_04_RD / RS。`_BumpMap` 为空而 `_NormalMap` 有值，导入器须显式兼容此别名。 |
| cloth_03、cloth_04 | 独立 D/N/P，同样使用 cloth_04_RD / RS；cloth_04_E 存在，应只在显式启用并确认用途时接发光。 |
| body_01 | body_01_D / N，body RD GUID 可从用户包 YF/Texture 补齐。 |
| face_01、brow_01 | face_01_D、female_face_01_SDF、female_face_01_cm_M、face_01_RD，face_01_hl_M 为 `_HighLightRangeTex`。眉毛沿用脸部图应保留网格自己的 UV 与裁切策略。 |
| hair_01 | hair_01_D/HN/P、hair_01_RD、hair_09_RS、hairline_03_M；双瓣高光、球形切线等前人参数有值，但不应照搬其极端强度而跳过光照校准。 |
| iris_01 | 记录的 `_BaseMap` 指向 iris_02_D（本角色目录内其 GUID 未闭合），需要跨 YF/LVT 或显式名称修复审计；不能静默空材质。 |
| hairshadow / eyeshadow | 专用遮盖网格和 Mask，材质独立处理。跨眼/头发排序或真正投影阴影的最终效果应走 Feature 表，不能为了遮盖把整个角色深度/透明队列改坏。 |

完整用户包参数与跨目录 GUID 审计见隔离报告 `Tests~/ZMD_URP/Reports/endminf_source_audit.json`。本轮研究的仅 ENDMINF 子目录 GUID 表位于 `Tests~/ZMD_URP/Research/endminf_material_texture_slots.json`，后者保留空值用于显露子目录外引用，不当作已闭合结果。

原 `D:\ZMD_unpack\目录.md` 第 930–973 行证明早前伊冯已恢复原始 HGRP 材质槽、元数据和动画闭包，但 GPU shader 尾段仍是 metadata-only。其第 976–999 行主动收缩成 Base Color-only 是当时动画验证目标，不是这次材质复刻应遵守的上限。本次独立推进法线、P/RD/RS/SDF 是新任务授权范围。

## 实施边界与下一阶段证据

普通前向材质先闭合角色主体：服装 PBR/NPR 混合、分层彩色阴影、可选清漆高光、皮肤/脸 SDF、头发双法线/双瓣高光、眼睛视差/高光、发光、透明/裁切、真实场景阴影接收与投射、URP 深度/法线 pass。跨屏幕效果只留明确默认关闭的输入接口。

预览验收应同时包含全身与脸部特写、正面/侧面/背光以及两个不同时刻的骨骼姿态。仅 Shader 编译成功、材质球或 T pose 截图不足以宣称角色预览完成。最终视觉一致性仍需要同镜头、同姿势、同曝光的游戏参考对照；本轮公共算法与属性证据不能替代这个对照。

### 可复核主来源

- MIT URP [贴图/材质输入](https://github.com/congyuxiaoyoudao/Endfield_Character_Rendering/blob/2634c570011f0dd2c9199dc0e719136c69ca933e/Assets/Shaders/Library/EndfieldLitInput.hlsl)、[光照](https://github.com/congyuxiaoyoudao/Endfield_Character_Rendering/blob/2634c570011f0dd2c9199dc0e719136c69ca933e/Assets/Shaders/Library/EndfieldLighting.hlsl)、[许可](https://github.com/congyuxiaoyoudao/Endfield_Character_Rendering/blob/2634c570011f0dd2c9199dc0e719136c69ca933e/LICENSE.txt)。
- MIT MME [服装](https://github.com/chris0214/Arknights-Endfield-MME-Shader/blob/f9e90932a25678101e3e28a8d91663fa0706a4ed/EndfieldMME/internal/endfield_cloth.hlsl)、[头发](https://github.com/chris0214/Arknights-Endfield-MME-Shader/blob/f9e90932a25678101e3e28a8d91663fa0706a4ed/EndfieldMME/internal/endfield_shader.hlsl)、[脸部](https://github.com/chris0214/Arknights-Endfield-MME-Shader/blob/f9e90932a25678101e3e28a8d91663fa0706a4ed/EndfieldMME/internal/endfield_face.hlsl)、[许可与资产边界](https://github.com/chris0214/Arknights-Endfield-MME-Shader/blob/f9e90932a25678101e3e28a8d91663fa0706a4ed/LICENSE)。
- [FractalMiner 固定 EndField 目录](https://github.com/ShiyumeMeguri/FractalMiner/tree/d43df7d7ad69379e6523ae7634d6d86ab8dc239a/Assets/Project/EndField)。归档仅供本机研究，不随包分发。

## 首轮材质表现 Review：无需独立 Feature 的优先补项

以下是对首轮 `Runtime/Shaders` 的只读 review，记录建议与证据，**不是最终实现完成清单**。行号指上述固定 1.6.3 隔离元数据，不能据此推断游戏 GPU 运算的完整顺序。

| 优先级 | 首轮差距 / 预期画面症状 | 建议的最小实现 | 1.6.3 元数据位置 |
|---|---|---|---|
| P0 | 皮肤与脸只乘 `RD.rgb`，暗区容易黑、棕或橙，缺少底色相关的美术暗色 | 增加可选 Shadow LUT：由 D 的显示颜色查询暗部色，用 RD.a/SDF/场景阴影选择暗色与亮色。D.a 可作为可调 AO 限制明部权重；RD.rgb 单独控制色调强度，避免黑 RD 把肤色直接乘黑。先做 Base/LUT/RD.a 三个 debug，再看整脸。 | skin `characternpr_skin.shader` 22–25：LUT、暗色亮度 0.55、饱和度 1.2；普通/hair 22–25：暗色亮度 0.5、饱和度 1。默认值仅是回退起点。 |
| P1 | 头发只有一个 KK 波瓣，亮带像均匀塑料；细法线容易将亮带撕碎 | 双瓣拥有独立宽度/偏移/强度/颜色；先让第二瓣强度为 0，再按女管侧光加宽而低能量的第二瓣。RG 细法线、BA 平滑法线和 P.R 内外层混合都保留，选择稳定平滑法线产生主亮带。发丝图恢复独立 ST，不用 BaseMap 的 ST 代替。 | hair 41–44 分离法线；54–60 第一瓣宽度 0.35、第二瓣宽度 0.4、第二色默认黑；62 Stroke RG；66–71 Line（默认数量 300，强度 0）。 |
| P1 | 金属/涂层材质环境反射发黑，容易误判为粗糙度或金属图错误 | 首先在隔离场景加入有效的反射探针/天空环境并确认 mip。若需要美术固定环境，再加可选材质 MatCap，受 P.G 与 P.R/roughness 调制，保留单独强度和色彩。不要用不受遮蔽的常量白色直接填亮所有金属。 | 普通 `characternpr.shader` 143–145、hair 72–74：材质 MatCap 有独立开关、贴图、HDR 颜色；P 通道普通 31/hair 34。 |
| P1 | 身体/脸继承同一 GGX 响应，肤色可能油亮或像普通 Lit | 将 Body/Face 的高光作为单独宽而弱的可调响应，保留 roughness/specular 独立参数；先将肤色亮度、LUT和直接光校准，再加皮肤高光。需要真正屏幕散射的部分另列 Feature，不阻塞材质层近似。 | skin 39–41：金属 0、高光系数 1、光滑度 0.5；它证明材质响应可调，不能据默认值直接得出女管最终反射强度。 |
| P2 | 眼睛叠通用 GGX 强高光，原画虹膜被白点盖住；侧视视差偏弱 | Eye 的通用 specular 先设为 0 或很低，独立 Eye MatCap/Highlight 负责可控亮点，保留颜色与 normal scale。视差使用有下限的切线视向投影并限幅 UV，避免掠射角发散。 | eye 30：Specular 默认 0；43–49：MatCap normal scale 1、HDR颜色 1、Parallax范围 0–0.15/默认0.1、Highlight色默认2、Scattering色默认1。默认0.1并非此女管网格的推荐起始值。 |
| P2 | Spec Ramp 当前以 `(NdotH, roughness)` 一种坐标用于所有材质，衣服/头发彩色高光可能方向不对 | 分开 Cloth/Hair 的采样契约，至少增加 Ramp Strength 与二维 debug。服装以实际高光响应/粗糙度或美术坐标驱动，头发则由视角/条带位置驱动；先验证贴图视觉方向，再校正坐标。不要为掩盖坐标错误只抬高 SpecularStrength。 | 普通 48–50：SpecRamp与可选彩虹模式；hair 47–48：SpecRamp；元数据不包含完整取样公式。公开 MIT MME cloth RS 在 `EfClothRsF0`，hair 在 `endfield_hair_specular.hlsl`，应作为独立近似而非原始实现宣称。 |

### 本机图像抽样支持的判断

通过 Windows `System.Drawing.Bitmap.GetPixel` 读取用户包原 PNG（8-bit 文件值），不是按文件名猜测：

| 图像 | 尺寸 | u=0.05,v=0.5 | u=0.5,v=0.5 | u=0.95,v=0.5 | 含义 |
|---|---|---|---|---|---|
| face_01_RD | 256×1 | `(0,0,0,0)` | `(183,121,94,124)` | `(255,255,255,255)` | RGB 色度和 A 响应都显著变化。低端直接乘 RGB 会消失，必须明确暗部底色策略。 |
| hair_01_RD | 256×1 | `(0,0,0,0)` | `(32,32,32,0)` | `(255,255,255,229)` | A 与 RGB 明显不是同一个灰度函数。 |
| cloth_04_RD | 256×1 | `(75,74,107,0)` | `(54,58,94,7)` | `(252,249,246,230)` | 暗区保留蓝紫色，不能用纯黑硬阴影代替。 |
| hair_09_RS | 256×256 | `(6,3,3,255)` | `(66,56,48,255)` | `(184,128,122,255)` | 真正二维彩色查找；固定 u 时 v=.1 与 .9 的值不同。 |
| cloth_04_RS | 256×256 | `(250,173,181,255)` | `(241,199,188,255)` | `(231,226,195,255)` | 纵向也从暖色变化到偏蓝；坐标不正确会给五金错误色调。 |

`femaleskincolor02_lut_D` 实测为 **1024×32**，本机 meta：sRGB 开、mipmap 关。其布局可按 32 个水平 32×32 色片验证；蓝通道决定色片，R/G 为片内坐标，跨片插值。公开 MIT MME 的 BRG swizzle 选项默认开启，且该导出纹理的纵向取样使用翻转。Unity 中务必用已知测试色块确认采样方向和输入/输出颜色空间：线性渲染里 D 已被自动解码，LUT 索引需要显式约定是否回到 sRGB，不能无意将线性底色当显示编码查询。LUT 是材质暗色查询，不是整个画面的 tonemapping，不能放在最终颜色上无差别执行。

### 校准顺序

先固定中性白方向光、曝光、环境和头部方向；按 Base → P/HN → SDF → LUT/RD.a → 高光 → 反射 → 小幅几何 Rim 顺序逐项开启。全身和脸部特写同时保留，因为衣服偏色、眼高光与肤色问题在不同取景尺度下显著程度不同。此过程只处理无需新 Feature 的材质范围，不扩展到天气、完整头发投影或后期管线复刻。

## 角色界面式预览场景调查

本节回应“简单的终末地角色界面预览环境”这一目标。应将角色摆在有明确灰白界面视觉语言的背景中，保留全身与脸部材质检视能力。本轮发现的是可复核的社区复刻场景，并未获得原游戏角色界面环境的完整资源闭包，因此不将其称为原版场景还原。

### 可用的公开场景与视觉基线

MIT 项目 `congyuxiaoyoudao/Endfield_Character_Rendering` 的固定快照 `2634c570011f0dd2c9199dc0e719136c69ca933e` 确实包含 `Assets/Scenes/SampleScene.unity`、`Assets/Arts/Materials/Scene/` 和 `Floor/Ring/Skybox/Sillouette` 四个背景 shader。仓库没有独立环境 FBX；场景采用 Unity 内置 Cylinder 和 Plane，角色模型另有 Laevat FBX。其 `banner.png` 已实际下载并查看，呈现灰白渐变背景、低对比地面曲线、左后方的大型角色剪影/细人字纹、细白导线、少量黄色条形与大字标识。这些元素足以区分于默认 Unity 天空与测试地面。

需要区别宣传图和实际场景：`SampleScene.unity` 中没有 Canvas/UI 文本对象，banner 的标志、大字与黄条不在该场景对象中；不能声称打开仓库场景即可自动得到完整宣传图。`Sillouette.shader` 采样 `_SilhouluetteMask`，该遮罩由项目的专用渲染 Pass 产生，动态角色轮廓背景不属于纯普通材质能力。当前预览可自建静态抽象轮廓、线条与黄条；若后续要求实时轮廓背景，再列入 Feature 表。

| 项目 | 固定场景中的实际设置 | 本轮可采用的方式 |
|---|---|---|
| 全身镜头 | `Main Camera`：位置 `(-0.075, 0.877, -4.748)`、旋转 0、垂直 FOV 35°、透视、Display 0 | 按角色真实世界身高归一距离和构图；采用约 30–35° 竖直 FOV，避免广角夸大鞋和手。原值只适用于该仓库模型尺度。 |
| 近景镜头 | 第二台 `Camera`：位置 `(-0.023, 1.305, -2.056)`、旋转 0、FOV 43.94°、Display 1 | 保留独立脸部镜头作为检查入口；Display 1 是作者的双显示输出设置，不必照搬到普通单显示预览。 |
| 主光 | Directional Light：Euler `(41.101, 33, -18.19)`、强度 2、白色、启用 5000 K 色温 | 给出从镜头上方偏侧射入的暖白主光；强度受当前 shader 能量和曝光影响，应固定曝光后校准。 |
| 补光 | 场景虽有 Fill Light，但强度是 **0** | 不应因对象名称推断作者使用了双灯。需要补光时以低强度环境/反射控制，防止削平脸部 SDF 与黑衣材质。 |
| 地面 | Cylinder：位置 `(0,-0.01,0)`、Scale `(30,0.01,30)`；灰纹理材质 `_Color1≈0.514`、`_Color2≈0.608`，由径向渐变调节亮度 | 使用接收普通角色阴影的灰地面，叠低对比环纹/细线；远处向背景灰色过渡，避免明显平台边缘抢走注意力。 |
| 小环标 | Plane：位置 `(-0.038,0.01,-0.639)`、Scale `(.08,.08,.08)`、Y 旋转 `-22.22°` | 标记线只作细弱空间参照，不用高发光圆台包围角色。 |
| 天空/背景 | 自定义渐变，材质 `_Bottom≈0.817`、`_Top=0.18`、`_mult=2.33`、`_pwer=1.89` | 优先实现屏幕或天空渐变；其明暗方向需按实际镜头验收，不能只据 `Top/Bottom` 名称推断最终像素。 |
| 后期 | ACES；曝光 `+0.38`、对比 `11.4`、饱和 `15`；Bloom阈值 `.92`/强度1；暗角 `.25` | 这组值用于 Laevat 的作者画面，不能直接用来掩盖女管肤色或黑衣过暗。材质校准阶段先用稳定、较克制的预览参数。 |

本轮建议的最小环境是灰白竖向渐变、灰色接影地面、极细低对比曲线和少量黄条，角色为画面主焦点；全身构图留出头顶和鞋底，面部构图保证眼睛、鼻影、发丝高光可看清。背景纹理和线条可以在隔离预览工程中程序化创建，不需要把游戏专有界面素材放入可分发 UPM。检视材料所需的平稳动画、镜头切换与 UI 场景外观可以并存，不扩展到原游戏完整菜单系统。

### 本机已抽取环境的检索结果与限制

对 `D:/ZMD_unpack/output/endfield`、其 manifest 路径报告、Yvonne workspace 的命名表以及 `目录.md` 进行了有界检索，未发现已经验证的角色界面背景场景/环境模型闭包。`chr_0017_yvonne_uimodel_9040000568069456470.fbx` 与 `.../prefabs/uimodels/chr_XXXX_<name>_uimodel.prefab` 是角色自身的 UI 模型入口，**不等于**界面背景环境。VFS bundle 清单大量采用散列名，此次名称检索未命中不能证明安装内容中不存在该场景，也不足以授权宣称已还原原场景。

本机另有 `output/endfield/reference/fluorite_gooblender_2_0/textures/` 下的 `T_reflectionprobe_envdefault4_Front_equi`、`T_reflectionprobe_envdefault0_4_Front_equi`、`T_hdri_003_Front_equi` 环境图。这些是已有参考项目的环境贴图，可供本机反射研究；没有证据将它们指认为女管角色界面的原始环境照明。无需为本轮灰白预览重新推进整场景解包。

### 场景来源与隔离证据

- [固定版 SampleScene](https://github.com/congyuxiaoyoudao/Endfield_Character_Rendering/blob/2634c570011f0dd2c9199dc0e719136c69ca933e/Assets/Scenes/SampleScene.unity)：RenderSettings 约 15–40 行；Main Camera 约 250–345 行；主光约 445–525 行；第二相机约 3045–3170 行。
- [固定版 banner](https://github.com/congyuxiaoyoudao/Endfield_Character_Rendering/blob/2634c570011f0dd2c9199dc0e719136c69ca933e/banner.png)、[背景 shader 目录](https://github.com/congyuxiaoyoudao/Endfield_Character_Rendering/tree/2634c570011f0dd2c9199dc0e719136c69ca933e/Assets/Shaders)、[MIT 许可](https://github.com/congyuxiaoyoudao/Endfield_Character_Rendering/blob/2634c570011f0dd2c9199dc0e719136c69ca933e/LICENSE.txt)。MIT 适用于该项目软件，不从中推导游戏角色模型/商标的再分发权利。
- 本轮下载和只读研究文件保存于隔离目录 `Tests~/ZMD_URP/Research/MenuSceneReference/`，包括 banner、固定场景、四种背景 shader、材质参数和 Volume profile。仅作为研究证据，不导入或提交 UPM。

## 早期 Yvonne 闭包研究记录（历史）

本节保留早期仅恢复 Yvonne sibling Unity Material 与跨 Bundle PPtr 时的调查经过。它用于锁定 HGRP 家族契约，不是当前女管的同一实例。当前状态以本文开头女管真实闭包和 `MaterialParityLedger.md` 为准；历史 `metadata_only` 结果不再代表原始程序恢复现状。所有输出仍只在隔离测试目录保存。

### 1.6.3 Shader 归档的实际能力边界

隔离归档 `Tests~/ZMD_URP/Research/AllShader_1.6.3.7z` 的 SHA-256 为 `ec0e8a90b4f1bed5100827a285783976a35cc6cf6be6ca84f6bc00a32bd14db8`，大小 18,722,474 字节，7z LZMA2 solid。`characternpr` 树有 5,641 条记录、340,995,737 字节解压数据（4,860 `.hlsl`、756 `.glsl`、8 `.shader`、8 `.meta`，另有 9 个无扩展名记录）。四个族的直接生成变体为：ordinary 3,084 文件/184,481,199 字节；skin 902/57,824,316；hair 1,286/78,041,734；eye 188/10,160,574。

归档中的 GPU 代码不是空 metadata：主 ShaderLab 包装器和生成变体确实带完整的 cbuffer、寄存器、Texture/ByteAddressBuffer、采样、分支、常量和输出数学。固定主文件 hash 为：ordinary `cf599dc0c91916a38814eeae4ee84d83698d8419effd6961445eab801a17e715`（2,811,184 B），skin `f59aa04ab6908a60a5c1354ad3e39839ecf33e1b5f56662f20674e334f1a7d38`（463,924 B），hair `b357c99127c7095f2e144ef0d5edaaf33c0c9a28ba0710ddc03e40db533f564b`（736,191 B），eye `a9f8406e7e59fecab7b4c8d4a23161b3172a99eb0ff0ef20b349a24c2ab85c68`（83,836 B）。

但它**没有**原始 DXBC、DXIL、SPIR-V、Metal 或其他 GPU 二进制 blob；HLSL/GLSL 是可读的生成/反编译文本。GLSL 中的 `spv...`/`spirv_instruction` 是生成源码辅助函数，不是可直接交给二进制反汇编器的 SPIR-V。因而当前证据能锁定 source-level GPU 数学和 keyword variants，不能声称已经取得原始平台机器码；要在 Unity URP 中重编译，还需要 HGRenderPipeline 的 include、全局光照资源和平台宏契约。完整说明及每个样本字节/hash见隔离 `Tests~/ZMD_URP/Research/Fractal163_samples/archive_163_gpu_evidence.json` 与同目录 `README.md`。

可直接审计的生成 HLSL 位置（均为隔离样本，不复制进 UPM）：

| 族/文件 | 可复核的 GPU 数学证据 |
|---|---|
| `characternpr_skin/Sub0_Pass0_Fragment_b122.hlsl` | cbuffer `_Smoothness`/`_Specular` 约 275–276 行，`_SDFRimColor` 约 309 行；`1-_Smoothness` 约 424 行；SDF rim 与 `_SDFRimColor` 混合约 611 行；高光响应约 959 行。 |
| `characternpr_hair/Sub0_Pass0_Fragment_b154.hlsl` | `_Specular` 约 277 行；`_AnisotropyValue`/`_AnisotropyIntensity`/`_AnisotropyEdgeFade`/`_AnisotropyDirX` 约 310–315 行；切线方向和各向异性 `pow(dot(...), _AnisotropyEdgeFade)` 约 448–450 行；各向异性 lobe 约 1,018–1,022 行。 |
| `characternpr_eye/Sub0_Pass0_Fragment_b26.hlsl` | `_BaseMap` 绑定约 343 行、`SampleBias` 约 416 行；其它眼睛变体 `Sub0_Pass2_Fragment_b100.glsl` 绑定 `_DiffRampMap`/`_EmissionMap` 并有 `_EYE_HIGHLIGHT`/`_MATCAP_ON` 关键词。 |

这些文件仍依赖 HGRP 的全局阴影、光照、irradiance 和 punctual 数据；只把它们改写成一个 URP 主光函数会丢失资源约定，必须把缺失部分标成实现边界。

### 原始 sibling Material/Shader/Texture 结果

已对 Yvonne 精确 172 Bundle model closure 运行现有 `D:/ZMD_unpack/tools/EndfieldShaderProbe`（172 assets files、7 Shader 对象）。`HGRP/CharacterNPR`、`HGRP/CharacterNPR_Skin`、`HGRP/CharacterNPR_Hair`、`HGRP/CharacterNPR_Eye` 均能从真实 Shader PPtr 恢复名称和属性（各 254、131、115、78 属性），replay 成功；当前解析器在对象尾部停止，全部标记 `metadata_only`，原因是 GPU 平台尾段出现 `Unable to read beyond the end of the stream`。这项结果证明 Shader PPtr 和属性契约是真实对象，不能伪称为已完整反序列化机器码。可复核报告：`Tests~/ZMD_URP/Research/yvonne_model_closure_shader_probe.json`，SHA-256 `91AC4EB7C7E566E1F4EA67F5CBA4F0CA0348189FB541FB38734F004CDA9ED1C8`。

上述旧 probe 的 `m_UseExternalBlobs=true` 解释现已撤回，详见本文开头的解析修正。新 `work/shader_inline_recovery_v1/inline_shader_report.json` 才是完整 GPU 程序恢复证据。原先的属性/pass 清单仍可作为历史记录，但尾段错误不证明资源缺失。Eye 有 `ForwardCharacterOnly/DepthCharacterOnly/RayTracingReflection/SHADOWCASTER/TextureStreamingFeedback`，Hair/Skin/CharacterNPR 另有 `CharacterOutline` 与 `DepthOnly`，OverlayShadow 是独立 PreDepth+OverlayShadow pass。

模型导出器产生的原始 Material JSON `D:/ZMD_unpack/output/endfield/builds/20260711_22ed0593/character_workspaces/yvonne_v1/assets/model/material_properties.json` SHA-256 为 `556602B9069DE9692F07BE1D0150F9AEEAA93EF4DFE6111F1DA94C760AEB989C`；其 14 个 Material 保留原始 path ID、来源 CAB、Shader PPtr/名称、全部 `m_TexEnvs`（scale/offset/PPtr）、float/color/int。隔离复制的可审计 manifest `Tests~/ZMD_URP/Research/yvonne_original_material_manifest.json` SHA-256 为 `43CDC1C6CF24EACE8763F8DFE7DB91819F0BF8051739A318814CF0C0BFD45050`。这两个 JSON 是 Yvonne sibling 的真值源；用户包下的 `.mat` 仅作为早期复刻/对照，不能覆盖它们，也不能直接套给 `endminf`。

为补上导出器旧报告没有写出的关键词，我直接对同一 172 Bundle 闭包按真实 serialized Material 字节读取了 Shader PPtr 后的关键词数组。隔离报告 `Tests~/ZMD_URP/Research/yvonne_original_material_keywords.json` SHA-256 `B5485C9F47D98D2C361A0990A00ED581DF46D3B92D2345008F5B1E287DBBE95B`，10 个 `M_actor_yvonne_*` 材质均带来源 CAB/path ID。实测关键词如下：

| Material | 真实 serialized keywords |
|---|---|
| body_01 | `_DIFF_RAMP_ON`, `_NORMALMAP`, `_SHADOW_LUT_TEX` |
| face_01 | `_DIFF_RAMP_ON`, `_EMOTION_MAP`, `_HIGHLIGHT_MAP`, `_OUTLINE_MASK`, `_SDFLIGHTMAP`, `_SHADOW_LUT_TEX` |
| brow_01 | `_DIFF_RAMP_ON`, `_SHADOW_LUT_TEX` |
| hair_01 | `_DIFF_RAMP_ON`, `_DRAW_UNDER_BROW`, `_METALLICSPECGLOSSMAP`, `_NORMALMAP`, `_OUTLINE_MASK`, `_SHADOW_LUT_TEX`, `_SPECULAR_LINE`, `_SPECULAR_NORMALMAP`, `_SPEC_RAMP_ON` |
| hairt_01 | `_ALPHABLEND_ON`, `_DIFF_RAMP_ON`, `_METALLICSPECGLOSSMAP`, `_NORMALMAP`, `_OUTLINE_MASK`, `_SHADOW_LUT_TEX`, `_SPECULAR_LINE`, `_SPECULAR_NORMALMAP`, `_SPEC_RAMP_ON` |
| iris_01 | `_DIFF_RAMP_ON`, `_EYE_HIGHLIGHT`, `_MATCAP_ON` |
| cloth_01 | `_DIFF_RAMP_ON`, `_METALLICSPECGLOSSMAP`, `_NORMALMAP`, `_SHADOW_LUT_TEX`, `_SPEC_RAMP_ON` |
| cloth_02 | `_DIFF_RAMP_ON`, `_METALLICSPECGLOSSMAP`, `_NORMALMAP`, `_OUTLINE_MASK`, `_SHADOW_LUT_TEX`, `_SPEC_RAMP_ON` |
| cloth_03 | `_ALPHABLEND_ON`, `_CLEARCOAT`, `_DIFF_RAMP_ON`, `_METALLICSPECGLOSSMAP`, `_NORMALMAP`, `_SHADOW_LUT_TEX`, `_SPEC_RAMP_ON` |
| cloth_04 | `_METALLICSPECGLOSSMAP`, `_NORMALMAP`, `_SPEC_RAMP_ON` |

“Keyword”在这个 Endfield 2021.3 serialized layout 中是 Material 内紧随 Shader PPtr 的字符串数组；后续 Unity 兼容字段含自定义布局，不能把普通 Unity 2021.3 valid/invalid keyword 数组位置硬套到 Endfield。材质 float 开关与关键词需同时读取：例如 body/face 的 `_UseDiffRampMap=1`、`_UseShadowLutTex=1`，hair 的 `_UseSpecRampMap`/`_UseBumpMap` 等，完整原值仍以 `material_properties.json` 为准。

最重要的女管原始数值示例（来自 `material_properties.json`，不是社区 mat）：body 的 `_Smoothness=0.258`、`_Specular=0.454`、`_ShadowColorBrightness=0.55`、`_ShadowColorSaturation=1.4`、`_UseDiffRampMap=1`、`_UseShadowLutTex=1`；face 保留 97 float/18 color；cloth 每件 188 float/45 color；hair 每件 93 float/10 color；iris 59 float/11 color。不要用这些值推导原始 GPU 分支顺序，分支仍应由归档 variant 的关键词、资源寄存器和数学验证。

### 结论与实施约束

当前证据闭包已经提高为：女管理员自身的真实 Material 参数、完整纹理引用/设置、实际关键词/队列、原始 DXBC、匹配 forward 变体的可读 HLSL 与逐文件证据记录。仍未取得同帧游戏捕获、运行时 CharacterParams/IV/全局曝光的实际值；原始程序的存在也不意味着这些上下文自动可在 URP 使用。包内独立数学需要继续逐式移植和同镜头核对，跨屏幕资源则按 Feature 表单独接入，不以猜测控制器值宣布完成。


## 2026-11-14 公开完整工程复核（独立增量审查）

本轮逐项检查固定 commit 的真实代码、scene、renderer、material，而非仅按 README 功能表判断。完整报告与证据放在隔离 `Tests~/ZMD_URP/Research/PublicProjectsReview_20261114/Review.md`、`review-evidence.json`。457 研究文件共 13,544,064 字节均通过 Git blob SHA-1 复核；报告完成时五个仓库的 `ls-remote HEAD` 均与固定对象相同。

| 项目 / 固定 commit | 已证实内容 | 对当前严格复刻的边界 |
|---|---|---|
| An1X3R/Endfield-map-extractor / `a29f2afd8bba039eac5d925f630779901acb6b27`（2026-11-13） | 真实 source-bound Blender 角色构建、分部位 compiled 算式、材质/纹理身份校验与动作工具 | Face 使用显式 head-bone anchor；Hair 是 armature object 的 EMPTY proxy；native uniforms 指 Blender driver/attribute 传递；仍无已证明的 native palette/light-record/screen-RG producer |
| Morgana-lgtm/Arknights-Endfield-Inspired-Perlica-Character-Shader / `40c92292eb49ecadb3a2ad4159176f0ec47e436a`（2026-07-15） | 真实 Unity 6000.3.11f1 / URP 17.3.0；scene、分部位 shader、active ScreenSpaceShadows/SSAO、自定义 RenderGraph post、实际 Material 值 | 晴阴 `_DayStrength`、Sigmoid、顶光保底、背光补偿属于社区方案；不能拿来覆盖已确定的原式；根 tree 未见 LICENSE，不复制进包 |
| PaoloESAN/gacha-setup / `8a18b2c8b7e61891dd58502fb40b3f238a161f40` | 真实 AKE.blend 材质库，已用本机 Blender 5.2 与 Goo 4.4.3 只读打开 | 普通 Blender 缺 Shader Info/Screenspace Info 节点；Goo 全部存在；库中无角色骨架/动作，不能称完整女管工程 |
| ijbolnation/endfieldtools / `c072fd80af0cdd0234057186c8481c26bdae5b54` | 实际 Git tree 仅 LICENSE、README.md | README 中声称的 addon 功能不等于已发布实际代码 |
| clshortfuse/renodx / `bfdb52d3c75a943690ab8eb9e6716bc2ed509492` | Endfield 目录有 28 个寄存器式 uberpost 变体、bloom compute/LUT builder/TAA/UI 等一手游戏 shader 线索 | 已有 HDR/tonemap/vignette 改写；需与本地原始 GPU 程序按 hash/variant 比对，不能照抄 MOD 默认值 |

尤其注意：map-extractor 的 `character_skin_shadow.py` 明确只消费显式 Raw Screen Shadow R/G，默认 1；`character_hgrp_light_adapter.py` 明说非 native atlas/light-loop；`review_character_hgrp.py` 的 face/hair binding 都声明并非捕获的 native matrix；`attach_skin_special_lights.py` / `attach_skin_specular_light.py` 明说参数是 preview overrides。其 `character_postprocess.py` 的 native 标记指 Blender 原生节点，不是原游戏 post 已恢复。公开实现中尚未找到可直接补齐本地 native producer 缺口的证据。

Perlica 实际 camera 开启 URP post，scene 的 global volume GUID 与 SampleSceneProfile 匹配；既有 URP bloom 0.25 / vignette 0.2，又在 AfterRenderingPostProcessing 执行自定义 LUT/bloom。自定义 LUT 的曝光 0.09、对比度 1.12、强度 0.61、LUT contribution 0.2 是社区预览值。对比截图时应记录这些展示条件，不能把差异全部归于材质。

本机用户 Xiyang 原 blend 也完成只读 inventory：75 对象、32 材质、72 node group、64 图、224 骨骼、14 action；无缺失 FILE 图。与 AKE 材质库有 58 个同名 group；均为 AgX / Medium High Contrast，用户工程曝光 0.1，AKE 曝光 0。Goo 4.4.3 对用户 blend 有较新文件版本 warning，本轮未重保存，原文件前后 SHA-256 相同。它们可作社区画面对照，不能视为两份独立原版真值。

后续优先推进 `VertexSkinMatrices` / header frame / `LightDataBuffer` packing-order-visibility 的原生生产者，与已恢复的 CharInfo 灯光及 cubemap 组合；post 则优先比对本地原程序与 RenoDX 的原寄存器式消费证据。Blender/Perlica 的近似补光与调色只保留作研究对照。本轮没有启动 Unity、没有改 Runtime/Editor，也没有作渲染完成验收。
同日后续补充：本地解包仓库随后提交 `cdac423`，已恢复 palette header 的 CPU producer：有效 rootBone 的正向 localToWorld 前三行位于 palette base+0..2；rootBone 无效才回落 renderer Transform。6 个实际参考 ancestry、68 synthetic 与原机器码重放通过，source-rest 最大差 `9.776e-8`、3x4 packing exact。详见 `D:/ZMD_unpack/docs/NativePaletteFrameEvidence_20261114.md`；逐骨 source/rest correction 在 `work/cp_palette_recovery/`。这比公开项目的显式 anchor 证据更强，后续应据此接入并验证动画 frame；它仍不是 live frame，也不表示灯光/屏幕资源/最终视觉已完成。
