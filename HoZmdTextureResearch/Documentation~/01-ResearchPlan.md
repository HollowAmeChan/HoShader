# 01 研究计划与阶段门

## 目标与当前状态

目标保持为三类可迁移成果：可见织纹/缝线/褶皱等空间信号；法线、粗糙度、AO、各向异性与涂层等属性信号；以及 Ramp、丝光瓣和光照响应等着色机制。不能只看一张渲染图或一张 Base 图来判断织物感来自哪一层。

2026-11-24：用户已授权持续目标，包骨架已提交为 e1e928e。当前已经实现独立研究 Shader 与程序化素材管线，并取得三组服装共六块真实裁片。具体选区发现见 [05](05-ReferenceFindings.md)；下列阶段继续以实际产物和运行报告分别验收。

同日扩展：干净平纹与网格/蜂窝母版见 [08](08-CleanPatternMasters.md)；新增六材质/17裁片的通道组合调查见 [09](09-SurfaceSourceSurvey.md)；法线驱动人字/斜纹的私有干净母版见 [10](10-NormalDrivenWeave.md)；四类原创结构与独立 Surface Palette 预览见 [11](11-SurfacePaletteAndControls.md)。

## 包与宿主架构

UPM 包为 com.hoshader.zmd-texture-research，目标 Unity 6000.3 / URP 17.3.0。运行时只依赖 URP，不引用 ZMD_URP 或 ZMD_viewer。

| 位置 | 职责与当前状态 |
|---|---|
| Runtime/Shaders | 独立 Fabric Lab Shader，已实现 Base/Normal/Properties、analytic weave、两类丝光与 Clear Coat |
| Editor | staging 场景 Builder、独立 URP GPU 检查、原角色只读 UV/绑定导出器 |
| Tools~ | 原创 swatch 生成、静态 Sample 导出、私有裁片提取与频率分析 |
| Samples~/FabricLab | 只含自制/程序化资产的静态样例，原生 UPM 导入与重开 GPU 复验通过 |
| 仓库根 Tests~/HoZmdTextureResearch/UnityProject | 最小独立预览宿主；没有游戏资产或 ZMD 包，不复制角色工程 |
| 仓库根 Tests~/ZMD_viewer/UnityProject | 既有角色来源宿主，只读导出原 mesh/material/texture 身份和 UV |
| 仓库根 Tests~/HoZmdTextureResearch/ReferenceCrops、LocalReports | 私有裁片、分析与验收报告，不在 UPM 内 |

这次将独立预览从共享 Viewer 改为最小 Fabric Lab 宿主，是为了验证 URP-only 依赖并避免并行研究争用同一 Unity 工程；原 Viewer 仍保持原角色场景职责。源码不因宿主变化而引用角色包。

## 阶段 A：闭合来源和实际绑定

已完成首批 Seraph Cloth03 与 Yvonne Cloth03 的来源核验：

- 精确 Prefab Renderer → mesh GUID/local file ID → Material slot/GUID → Texture GUID。
- 绑定 Texture2D 的原始字节 SHA 与 payload manifest/header/SHA 一致。
- 原始 BC5/BC7 mip0 独立解码后，与现有 PNG 语义通道逐字节一致；记录 Y 翻转。
- 保存实际 build、ST、关键词、源材质主要 Silk/Coat 参数与图像颜色空间。

这只证明首批选择的资源和绑定。其它角色、其它 build 或高级丝织物遮罩仍需各自建立证据，不继承本轮结论。

## 阶段 B：选 UV 区域并建立通道表

已得到四块 128×128 的 D/N/P 私有参考裁片：Seraph 两块、Yvonne 两块；Yvonne 的同 UV Coat mask 为 32×32。每块有 UV/像素矩形、原始值裁图、P 四通道、通道表、UV 覆盖/选区图和 JSON 侧车。

已确认：Seraph 选区的微细条纹/格纹主要出现在 Base 与 P.A；Normal 更偏宽缓起伏。Yvonne 粉色区主要是褶皱，黑色区 P.A 有细图案；两块 Coat.R 分别全 1 与全 0。它们是有限选区观察，高通统计不等于各通道渲染贡献。

选区检查排除单侧 UV 边界及保护带，但 UV0 覆盖本身不能证明没有重叠岛或设计接缝。这些原样参考继续标为不可平铺。

补样已按最初计划加入女管理员 Cloth01：两块 256×256 D/N/P、精确场景 Prefab override 关联和完整字节/像素链均通过，法线中具有清晰的细织纹。见[07](07-EndministratorWovenNormal.md)。

## 阶段 C：分开交付参考与制作素材

- Reference Crop：上述原始值裁片，留在包外私有目录，追溯完整来源。
- Original Procedural Swatch：包内原创、无随机噪波的平纹，以及 Twill/Herringbone/RibKnit/Satin 四类新素材。它们展示规则几何与材质制作方法。
- Private Processed Study：三套旧高通/混合 detail 保留为研究存档；当前绘制用的网格/蜂窝与人字/斜纹改用规则几何重建，来源和边界分别见08与10。

程序化图已通过接缝、尺寸尺度和独立网格的受控 GPU 检查；私有 detail 也完成近、远粗糙度对照。结果见[06](06-FabricLabGuideAndValidation.md)，不外推为全平台时域稳定。

## 阶段 D：独立着色与场景验证

Shader 当前提供普通 cloth lobe、Generic GGX 丝光、Source Dry Silk Study NDF、独立涂层以及多个数据调试视图。Source 分支用标准 normalize(L+V) 近似半向量，没有恢复原 CP/相机/天气/Ramp/环境输入，不能声称整段原 PS 还原。

Fabric Lab Builder 已能生成四组布片/球体材质对照；静态 Sample 已完成导出、原生 UPM 导入和独立宿主 GPU 复验，报告见[06](06-FabricLabGuideAndValidation.md)。检查包括：

1. Base、Normal、Properties、analytic weave、Silk、Coat 分项 A/B。
2. 同材质下改变各向异性符号与观察/光照方向。
3. 近、中、远尺度；检查 mip 与程序化高频是否稳定。
4. 保存、重新导入和打开 Sample 后仍有完整资产引用。
5. 源材质/mesh/importer 在来源导出和裁片分析前后保持不变。

## 交付门

| 成果 | 必须具备的证据 |
|---|---|
| 私有参考裁片 | 确认的实际绑定、payload/PNG 校验、UV/像素矩形与通道说明 |
| 原创可复用素材 | 确定性生成、通道/颜色空间、接缝与目标尺度检查 |
| 独立 Shader | URP-only 依赖、Unity 编译、有限值和可见分项贡献 |
| 可导入 Sample | 静态场景/材质/mesh/纹理引用闭合、原生 UPM 导入复验 |
| 技术结论 | 观察范围、来源和方法明确，不把图像频率等同于 BRDF 贡献或整景等价 |

首批研究交付已按上述门完成，详见公开验证摘要与本机原始报告；后续新衣料、新平台与原游戏同帧匹配另建证据，不改写本批来源。
