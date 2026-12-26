# 材质选型与渲染接入

同一模型的不同材质槽可以混用多个包。按**网格数据、透明方式和需要交给渲染器的结果**选材质。各包独立提供 Shader、材质校验与本地着色库。

## 从任务定位 Shader

| 材质包 | Unity Shader 菜单 | 适用输入与输出 |
| --- | --- | --- |
| [Cloth](../Cloth_URP/Documentation~/index.md) · `com.hoshader.cloth-urp` | `Ho/Cloth/URP/Cloth` | 衣物、金属配件、丝绸与薄纱。GGX、丝向高光、背光、张力、透明轮廓和加权 OIT |
| [Hair](../Hair_URP/Documentation~/index.md) · `com.hoshader.hair-urp` | `Ho/Hair/URP/Hair` | 发束、刘海和卡片。方向图、局部偏移、主次瓣遮罩、卡片线、透明前层与 OIT |
| [Skin / Eye](../Skin_URP/Documentation~/index.md) · `com.hoshader.skin-urp-stylized` | `Ho/Skin/URP/Stylized`、`Ho/Skin/URP/Eye` | 身体与面部用 Stylized，支持几何明暗、SDF、RGBA Ramp、张力和 SSS 参数。眼白、眉睫和半透明叠层用 Eye |
| [Fur](../Fur_URP/Documentation~/index.md) · `com.hoshader.fur-urp` | `Ho/Fur/URP/Fuzz` | 普通网格与蒙皮网格的程序化短绒毛，壳层覆盖和运动向量。原型要求 SM5 几何着色器 |
| [Effect](../Effect_URP/Documentation~/index.md) · `com.hoshader.effect-urp` | `Ho/Effect/URP/` 下的 Layered Toon、Stage Screen、Stage Marquee、Stage Signal | 五层投射、遮罩与模板轮廓，或舞台视频、机位回授、灯带与程序画面 |
| [Environment](../Environment_URP/Documentation~/index.md) · `com.hoshader.environment-urp` | `Ho/Environment/URP/` 下的 Lit、Planar Probe Transparent 与 Sky 系列 | 建筑、舞台、道具、镜面和天空。逐灯照明、烘焙、平面反射和五套舞台预设 |

**安装基线**　Unity 6000.3，六包均声明 `com.unity.render-pipelines.universal` 17.3.0。Effect 另依赖内置 Video 1.0.0。可从 [HoShader Releases](https://github.com/HollowAmeChan/HoShader/releases) 选择同批次 tarball，开发环境从各包的 `package.json` 加载。标准 URP 可直接使用基础材质。

**可选面板**　[HoShader LWGUI](../LWGUI/Documentation~/index.md) 的包 ID 为 `com.jasonma.lwgui`。六包按 `[1.41.6, 2.0.0)` 选择面板。可用双语搜索、分组、贴图与 ST 复制、分量编辑、曲线和组分菜单。缺少兼容包时，原生字段和材质校验仍可用。

**Ho 渲染**　需要角色身份、表面语义、GeometryData、屏幕阴影、加权 OIT 或平面探针时，按 [HoURP 17.3.0](https://github.com/HollowAmeChan/HoUrp17.3.0/blob/main/Documentation~/index.md)、[Config 17.0.3](https://github.com/HollowAmeChan/HoUrpConfig17.0.3/blob/main/Documentation~/index.md) 与 [HoUrpExtension](../HoUrpExtension/Documentation~/index.md) 的配套说明配置 Windows / DX12 工程。HoURP 沿用 URP 的包 ID，项目只解析一个来源。实际输出取决于当前相机使用的 Renderer、启用的 Feature、对象登记和材质 Pass。

## 导入与材质数据

### PMX 材质槽

[HoUnityTools 的 PMX 导入器](https://github.com/HollowAmeChan/HoUnityTools/blob/master/Documentation~/materials.md) 新建导入设置默认选择 Ho Specialized URP。可按槽位指定材质族，或在材质名中使用 `[ho:Cloth]`、`[ho:Hair]`、`[ho:Skin]`、`[ho:Eye]`、`[ho:Environment]`。槽位覆盖优先于显式标记，其次是名称推断。舞台可统一选 Environment URP。Fur 与 Effect 需另行指定。只安装实际命中的材质族，并检查外部材质关联是否复用上次结果。

### 同名通道的差异

| 资产 | 读取方式 | 容易误判的条件 |
| --- | --- | --- |
| [Cloth PBR](../Cloth_URP/Documentation~/MaterialContract.md) 与 [Environment PBR](../Environment_URP/Documentation~/index.md) | 线性 RGBA 依次为金属度、介质 F0 权重、AO、光滑度 | Cloth 有图使用独立 Map Scale。Environment 用原标量作倍率，默认金属度 0 会乘掉 R |
| [Hair Packed](../Hair_URP/Documentation~/index.md) | RG 发流，B 偏移，A 次瓣权重 | 主瓣遮罩独立读 R，打包图中性起点为 (0.5, 0.5, 0.5, 1) |
| [Skin / Eye](../Skin_URP/Documentation~/TextureAuthoring.md) | 光滑度独立 R。覆盖取底图 A 或独立 R，再乘主色 A | Skin SDF 是线性 RGB，结合头部坐标系。Eye 另支持预乘透明 |
| [Fuzz](../Fur_URP/Documentation~/Fuzz_URP.md) | 长度、疏密、粗糙度和透光各读 R。方向图按 Normal map 导入 | 方向控制生长，基础法线控制着色。长度以世界米计 |
| [Layered Toon](../Effect_URP/Documentation~/LayeredToon.md) | 五层按顺序混合，独立遮罩可读 RGBA 或亮度 | 第 2–5 层默认保留已有透明度。改变轮廓需检查 Alpha Mode 与表面模式 |

### FBX 描边与 GeometryData

[HoTools 顶点色导出](https://github.com/HollowAmeChan/HoTools/blob/main/Documentation~/13-工作流/5-描边与贴图.md)可把切线空间方向编码到 RGB、宽度修正写到 A。[HoUnityTools 的 FBX 描边烘焙](https://github.com/HollowAmeChan/HoUnityTools/blob/master/Documentation~/materials.md)启用后重写整组顶点色。选择一处作数据来源，保留三角划分、UV、网格法线与切线。A 通常直接乘宽度，0.5 即半宽。

| 材质 | 宽度空间 | 方向与厚度来源 |
| --- | --- | --- |
| [Cloth](../Cloth_URP/Documentation~/OutlineCompatibility.md)、[Hair](../Hair_URP/Documentation~/OutlineCompatibility.md) | Pixels 或 Local Millimeters | `_OutlineVertexR2Width` 为 2 读顶点色 RGBA，为 3 读 GD。另有第三组 UV 平滑方向 |
| [Skin](../Skin_URP/Documentation~/TextureAuthoring.md) | Pixels、Millimeters、Local Millimeters | 只有局部毫米读取 `_OutlineVertexR2Width`。像素和世界毫米使用 `_OutlineNormalSource`，可读第三组 UV 或 GD |
| [Effect · Layered Toon](../Effect_URP/Documentation~/LayeredToon.md) | 世界毫米，可随视深调整 | `_OutlineVertexColorMode` 为 1 读 RGB、2 读 RGBA、3 读 GD。模板预设可组合内外壳 |
| [Environment Lit](../Environment_URP/Documentation~/index.md) | Pixels | 宽度遮罩 R。方向可读第三组 UV，不使用 RGBA 修正 |

第三组 UV 指 `TEXCOORD2` 中的切线空间有符号 XY。DCC 对象空间的 `smoothnormalOS` 属性需要先按目标格式转换。GD 则由 Ho GeometryData 按 Renderer 槽与顶点编号供数，要求缓冲实际绑定。静态合批、换网格和子网格重排后要核对身份及索引。

## 表面与渲染器如何配合

| 需求 | 材质端 | 渲染端与边界 |
| --- | --- | --- |
| 透明交叠 | Cloth、Hair 的 Use Ho OIT | Ho Weighted OIT 需满足相机、层、深度与队列。仅 Cloth 另有 `HoOITShadowReceiver`，Hair 不声明该 Pass |
| 透明件进入前层 | Cloth、Hair、Environment 的 `_TransparentHoCoverage` | 以覆盖阈值参与对应几何数据。不会变成相机常规深度或完整不透明表面 |
| 张力与散射 | Cloth、Skin 的 `_HoTesionEnabled`，Skin 的 SSS Profile 和薄度 | GeometryData 提供张力。SSS 还需对应表面、对象、区域与 Profile |
| 眉眼与脸部捕获 | Skin、Eye 的 `HoCharacterCaptureInput` 和 `HoCharacterCapture` | 必须匹配角色登记与捕获区域。Eye 捕获权重独立于表面覆盖 |
| 表面语义 | Cloth、Hair、Skin、Layered Toon 的 `HoSurfaceSemantic` | 标签和语义权重决定写入通道。普通颜色可见不代表已有身份 |
| 明暗分界 | 各包的三阶颜色、分界、柔化、逐阶 Cast 与 AO | 三阶着色直接按灯计算。仅本文中的 Skin Native 另采样 `_RampMap`。Eye Native 采用解析响应 |
| 舞台与节目 | [Stage Screen](../Effect_URP/Documentation~/StageScreen.md)、[灯带和程序画面](../Effect_URP/Documentation~/StageLighting.md)、[Environment](../Environment_URP/Documentation~/index.md) | [HoLive](../HoLive/Documentation~/index.md) 控制灯珠与多屏节目源。镜面地台还需绑定平面探针与正确材质槽 |

## 编辑器批量赋值

改图、模式或队列后使用各包常驻 Editor 程序集的同步方法。缺少同步时，材质浮点值、隐藏贴图标志、关键字、队列和 Pass 可能不一致。

| 材质 | 调用 |
| --- | --- |
| Cloth | [`ClothMaterialUtility.SyncMaterial`](../Cloth_URP/Editor/ClothMaterialUtility.cs) |
| Hair | [`HairMaterialUtility.SetSurfaceMode`、`SyncSurfaceMode`](../Hair_URP/Editor/HairMaterialUtility.cs) |
| Skin、Eye | [`SkinMaterialUtility.SyncMaterial`](../Skin_URP/Editor/SkinMaterialUtility.cs)、[`EyeMaterialUtility.SyncMaterial`](../Skin_URP/Editor/EyeMaterialUtility.cs)。Eye 只改实际队列时用 `SyncScreenShadowSurface` |
| Fuzz | [`FurMaterialUtility.Validate`](../Fur_URP/Editor/FurMaterialUtility.cs) |
| Layered Toon | [`EffectMaterialUtility.ApplyRenderMode`、`Sync`](../Effect_URP/Editor/EffectMaterialUtility.cs)。舞台屏与灯带使用 [`HoStagePresets`](../Effect_URP/Runtime/HoStagePresets.cs) |
| Environment | [`EnvironmentMaterialUtility.SyncMaterial`](../Environment_URP/Editor/EnvironmentMaterialUtility.cs)。需要表面切换默认值时先调 `ApplySurfaceTransition` |

多材质批量操作应分别保留原引用、ST 和渲染状态，处理 Undo 与持久化。运行时可使用材质实例或 MaterialPropertyBlock 驱动已支持的参数。Editor 方法无法在 Player 中重建未进入构建的 Shader 变体。
