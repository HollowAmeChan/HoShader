# 04 当前证据台账

本页只登记已有源码、文档和本机资产目录支持的内容。发现资源存在不等于已经完成视觉裁切或在其它模型上验证。

## 候选素材与当前状态

| 编号 | 目标 | 已确认来源 | 目前能证明什么 | 下一阶段要做什么 |
|---|---|---|---|---|
| S1 | Seraph 干燥丝织物 | Viewer 唯一工程的 Seraph Textures / RawTextures / NativeTextures；TextureRegistry 列出 Seraph cloth D/E/N/P | 该角色 cloth Surface 有 D/N/P 等资源；SURF-021 的 silk shader 路径与三帧原 PS 身份经已有审核确认 | 逐项闭合目标 Material 到每张图，再选 UV 布片；检查 Base 细纹与 N 图方向是否对应。不能把当前观感归到 T23 |
| S2 | Seraph 丝织物通道对照 | EndfieldSilk.hlsl、T23 注册表、赛希 Cloth03 参数记录 | Mask R/G/B/A 的消费语义明确；当前样本的 Advance=0、Mask 槽空，因此 mask 不参与该干燥实例 | 寻找确实绑定并启用 Advanced Mask 的其它材质/build，或在自有测试 shader 独立造四通道 A/B |
| S3 | Yvonne Cloth03 涂层 | Viewer 内 M_actor_yvonne_cloth_03 的 Base/Bump/ClearCoat/P slots 通过 GUID 指向 T_actor_yvonne_cloth_01_D/N/M/P 原始资产，ClearCoatMask 对应 M 图；T25 R 定义为 coat coverage；原图在 Yvonne SourceTextures/OriginalTextures 可查 | 存在一项与丝织物不同的二层高光覆盖机制；SURF-020 记录了原程序与独立预制件测试范围 | 将该 Mask 与同一 UV 的 D/N/P 配对裁切，直观看它覆盖衣料哪些结构，并保留“涂层”命名 |
| S4 | Endministrator 常规衣料 | Viewer 本机 Endministrator 资源及当前 build 导出目录；registry 列有 Cloth01、Cloth03、Cloth04 D/N/P 组合 | 可以用于对照一个普通 cloth 的布面细节、参数分区；Cloth04 额外有 E 发光图 | 选纹理频率清晰且 UV 对应可确认的一件；把 E 单独显示，避免发光误判为表面织纹 |
| S5 | RD/RS 曲线 | Registry 中 Seraph/common Cloth 的 RD/RS 源资源 | 它们是 Linear 响应查找输入，不是 Base/Normal atlas 的局部布纹 | 建立放大/伪彩色 Ramp 可视图，列出 shader 查询坐标，只用来解释照明着色 |

## 已证实的关键结论

- HoShader 将服装分成 Base、Bump、Packed、Diff Ramp、Spec Ramp 等固定槽，并依据材质族与源关键词解释；可见的多张图各有职责，不可都称作纹理装饰。
- Endfield 布料 P 图与毛发 P 图的通道含义不同；先确认材质族再解码。
- 赛希 Silk 路径的基础干燥分支确实有 Base alpha / view tint 与专属各向异性瓣，但当前 Cloth03 的 T23 高级遮罩没有参与。
- 高光强弱/方向并不只来自贴图：mapped normal、mesh tangent、各向异性参数、材质 Roughness、Spec Ramp、主光与环境反射一起决定结果。
- Clear Coat 与 silk mask 是不同层次。Clear Coat mask 可限制第二层反射；丝织物 mask 可控制丝光瓣及 wetness 输入。

来源：[TextureRegistry](../../ZMD_URP/Documentation~/TextureRegistry.md)、[SURF-020/021](../../ZMD_URP/Documentation~/TechnicalAudit/01-SurfaceMaterials.md)、[EndfieldSilk](../../ZMD_URP/Runtime/Shaders/EndfieldSilk.hlsl)、[Yvonne Material Audit](../../ZMD_viewer/Documentation~/YvonneMaterialAudit.json)、本机忽略目录内的 Viewer 材质/纹理。

## 尚未关闭的问题

1. **纹理与衣料面片关联**：当前 docs 提供纹理清单，但选取任意 atlas 方块前仍要由 Material/mesh UV 确定其所属布面；同名文件和材质实例要结合 GUID/source metadata。
2. **实际织纹在哪个通道**：必须同时观察 D、N、P 与受控材质贡献；肉眼看到的条纹可能只出现在高光或 display transform。
3. **T23 真实使用实例**：Shader 和 registry 的消费函数已明确，但当前记录的 Seraph 实例关闭 Advanced mask；需要另一个确实采样该资源的原材质来做真实样本。
4. **导出颜色/解码**：原始 BC bytes 与 PNG 派生图的像素、颜色空间和 mip 不同。每个裁切都应附来源 SHA 与 decode metadata。
5. **可平铺性**：角色 Atlas 的一块 UV patch 往往有绘图边界/阴影/徽记且未周期化；可复用版本需要后续独立处理，不可改名后视为通用纹理。
6. **自有着色器翻译**：HoShader 的 RD/RS 与 silk NDF 不是通用 PBR 资产，需要在你的 renderer 内决定采用专属模型，还是把它们折算成各向异性/clearcoat/roughness 的简化参数。

## 证据限制

现有原程序审计可以支持着色器/通道结构，不能替代目标 UV 区域逐像素分析、完整游戏画面同帧比较，或在你自有模型和渲染器上的 A/B。现有 16,384-float silk kernel 对照是受控函数检查；它不证明 T23 在某一角色实例被采样，也不等于完整 Unity caller 的最终画面。审计范围与边界见 [证据标准](../../ZMD_URP/Documentation~/TechnicalAudit/00-EvidenceAndBaseline.md)。

源游戏资源不随 HoShader 源码许可证再分发。见 [ZMD Viewer License](../../ZMD_viewer/LICENSE.md)。
