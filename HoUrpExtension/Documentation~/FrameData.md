# 帧数据、材质通道与脚本接口

[扩展手册](index.md) · [Renderer 配置](Renderer.md) · [后处理](Post.md) · [相机输出](Output.md)

一台相机在剔除前登记对象身份和资源需求，随后生成几何、材质和区域数据。需要参考前帧的效果分别持有自己的历史。本页按数据来源定位面板、Shader Pass 与读取方。渲染事件决定跨阶段顺序，同一事件内才由 Feature 排序控制先后。

## 界面名与脚本类型

显示名来自 [HoVolumeNames](../Runtime/Core/Frame/HoVolumeNames.cs)。菜单名称和脚本类型并不总能直接拼接，例如 Ho Region Mask 对应 `HoObjectBufferVolume`。

| Renderer 与 Volume 菜单名 | Renderer Feature | Volume 组件 |
| --- | --- | --- |
| Ho GeometryData | [HoGeometryDataRendererFeature](../Runtime/Surfaces/GeometryData/HoGeometryDataRendererFeature.cs) | [HoGeometryDataVolume](../Runtime/Surfaces/GeometryData/HoGeometryDataVolume.cs) |
| Ho RT | [HoRTRendererFeature](../Runtime/RayTracing/Scene/HoRTRendererFeature.cs) | [HoRTVolume](../Runtime/RayTracing/Scene/HoRTVolume.cs) |
| Ho Atmosphere | [HoAtmosphereRendererFeature](../Runtime/World/Atmosphere/HoAtmosphereRendererFeature.cs) | [HoAtmosphereVolume](../Runtime/World/Atmosphere/HoAtmosphereVolume.cs) |
| Ho Geometry Buffer | [HoGeometryBufferRendererFeature](../Runtime/Surfaces/GeometryBuffer/HoGeometryBufferRendererFeature.cs) | [HoSurfaceBufferVolume](../Runtime/Surfaces/GeometryBuffer/Material/HoSurfaceBufferVolume.cs) |
| Ho Region Mask | [HoObjectBufferRendererFeature](../Runtime/Surfaces/Regions/HoObjectBufferRendererFeature.cs) | [HoObjectBufferVolume](../Runtime/Surfaces/Regions/HoObjectBufferVolume.cs) |
| Ho GTAO | [HoGTAORendererFeature](../Runtime/Lighting/AO/GTAO/HoGTAORendererFeature.cs) | [HoGTAOVolume](../Runtime/Lighting/AO/GTAO/HoGTAOVolume.cs) |
| Ho RTDI | [HoRTDIRendererFeature](../Runtime/RayTracing/Direct/HoRTDIRendererFeature.cs) | [HoRTDIVolume](../Runtime/RayTracing/Direct/HoRTDIVolume.cs) |
| Ho RTGI | [HoRTGIRendererFeature](../Runtime/RayTracing/Indirect/HoRTGIRendererFeature.cs) | [HoRTGIVolume](../Runtime/RayTracing/Indirect/HoRTGIVolume.cs) |
| Ho SSS | [HoSubsurfaceScatteringRendererFeature](../Runtime/Lighting/Subsurface/HoSubsurfaceScatteringRendererFeature.cs) | [HoSubsurfaceScatteringVolume](../Runtime/Lighting/Subsurface/HoSubsurfaceScatteringVolume.cs) |
| Ho VolumeLight | [HoVolumeLightRendererFeature](../Runtime/World/VolumeLight/HoVolumeLightRendererFeature.cs) | [HoVolumeLightVolume](../Runtime/World/VolumeLight/HoVolumeLightVolume.cs) |
| Ho RTShadow | [HoRTShadowRendererFeature](../Runtime/RayTracing/Shadows/HoRTShadowRendererFeature.cs) | [HoRTShadowVolume](../Runtime/RayTracing/Shadows/HoRTShadowVolume.cs) |
| Ho Shadows | [HoShadowsRendererFeature](../Runtime/Lighting/Shadows/HoShadowsRendererFeature.cs) | [HoShadowsVolume](../Runtime/Lighting/Shadows/HoShadowsVolume.cs) |
| Ho Weighted OIT | [WeightedOITRendererFeature](../Runtime/Transparency/WeightedOIT/WeightedOITRendererFeature.cs) | [HoWeightedOITVolume](../Runtime/Transparency/WeightedOIT/HoWeightedOITVolume.cs) |
| Ho CharacterSpecialization | [HoCharacterSpecializationRendererFeature](../Runtime/Characters/Effects/HoCharacterSpecializationRendererFeature.cs) | [HoCharacterSpecializationVolume](../Runtime/Characters/Effects/HoCharacterSpecializationVolume.cs) |
| Ho 后处理 | [HoPostRendererFeature](../Runtime/Post/HoPostRendererFeature.cs) | [HoPostVolume](../Runtime/Post/HoPostVolume.cs) |

脚本编辑 Profile 时设置所需参数的覆盖与值。读取当前相机结果时，[HoVolumeActivation](../Runtime/Core/Frame/HoVolumeActivation.cs) 依据组件 `active` 和参数值判断开关。管线默认 Profile 的值进入混合栈后可能不再有覆盖标记。多数组件开关为 `enable`，`HoPostVolume` 使用大写 `Enable` 并要求存在活动层。Ho Shadows 还要求常规或角色子开关至少一项为真。

## 材质通道

| 生产者或入口 | Shader 识别项 | 使用范围 |
| --- | --- | --- |
| 几何与表面 | `HoGeometryBuffer`、`HoSurfaceBuffer`、`HoGeometryBufferOutlineNormalDepth` | 几何深度、法线、材质表面及描边法线与深度 |
| 合并路径 | `HoGeometrySurfaceUnified`、`HoGeometryCoverage` | 由材质声明派生合并写入或仅覆盖的通道开关 |
| 表面身份 | `HoObjectBuffer` | 登记对象的遮罩 ID 与表面槽位。裁切材质需执行原有裁切逻辑 |
| 材质语义 | `HoSurfaceSemantic`、`HoSurfaceCorrelatedV1` | 单采样语义与关联采样。后者要求名为 `HO_SURFACE_CORRELATED_V1` 的 Pass，另核对 LightMode |
| 角色捕获 | `HoCharacterCaptureInput`、`HoCharacterCapture` | 角色专用输入与颜色捕获 |
| 透明阴影接收 | `HoEarlyTransparentShadowReceiver`、`HoTransparentShadowReceiver`、`HoEyeShadowReceiver`、`HoOITShadowReceiver` | 不同接收路径由常规阴影设置和材质共同决定 |
| 加权透明 | `HoOIT` | [累积与合成](../Runtime/Transparency/WeightedOIT/WeightedOITShaderConstants.cs) 使用累积色与透射率纹理，普通透明材质不会自动加入 |

**运行时变更材质。** 对 [HoGeometryMaterialPasses](../Runtime/Surfaces/GeometryBuffer/HoGeometryMaterialPasses.cs) 所识别的材质，创建或修改表面模式、覆盖、绘制队列、原始几何和表面开关后调用 `HoUrpExtension.GeometryBuffer.HoGeometryMaterialPasses.Synchronize(material)`。返回值表示派生开关是否有变化。它不会向第三方 Shader 添加不存在的 Pass。

不透明队列中满足写入几何、表面且非透明的材质可走 Unified。仍写几何但不满足合并条件时走 Coverage。透明衣料、头发和环境材质是否写几何还取决于 `_TransparentHoCoverage`。对象颜色正常但选区、散射或光追材质输入为空时，分别检查身份和材质通道。

### 读取本相机的几何深度

在 Ho Geometry Buffer 已记录之后调用 [HoGeometryBufferRendererFeature.TryGetDepth](../Runtime/Surfaces/GeometryBuffer/HoGeometryBufferRendererFeature.cs) 取得当前 `ContextContainer` 的单采样硬件深度。成功后在本次 Render Graph 内声明 `builder.UseTexture(depth, AccessFlags.Read)`。不要跨帧或跨相机缓存句柄。未启用、尚未产出或无有效句柄时返回 false，调用方应跳过相关绘制。深度的远近方向取决于图形 API。需要轮廓覆盖或线性眼空间距离时仍走原有几何和描边接口。

## 区域查询与作用域

[HoACQueryKind](../Runtime/Surfaces/Queries/HoAttributeCompositeQuery.cs) 指定取什么数据，`HoACMaskDomain` 限制查找与反选范围。以下是底层查询类型，各效果只显示自己支持的选项。

| 类型 | 选择依据 | 缺失时检查 |
| --- | --- | --- |
| `TotalCoverage`、`Group`、`Identity` | 登记总覆盖、组 ID 1–255、完整身份 256–65535 | Ho Region Mask 表面登记。完整身份为 `组 ID × 256 + 表面槽位`，槽位可以为 0 |
| `SelectionGroup` | 具名选区的共享名称 | 本地选区名与共享名分开。跨组重名会共同被选中 |
| `Semantic` | 材质语义的名称和已解析通道 | [语义表](../Runtime/Surfaces/Identity/HoSemanticSchema.cs)、材质表面和匹配的写入通道 |
| `SelectionWithMaterial` | 在具名选区内进一步按材质语义限定 | 同时满足身份、共享选区、材质语义。权重 0 不参与 |
| `Geometry`、`Outline`、`Screen` | 场景几何、描边视觉壳或整屏 | 几何或描边的来源与有效性 |

范围可取全屏、已登记物体、场景几何或描边视觉壳。反选可能额外要求这些缓冲。请求不存在的遮罩时，缺失输入不会通过反选变成整屏。对高亮 RTDI / RTGI 层，可用「严格排除边缘」保留任何含排除区覆盖的像素，减少发丝边缘渗光。

`HoMaterialRegionFrame` 是供自定义生产者发布 Tag 或 Weight 的接口。未提供发布者时，声明请求本身不会让现有材质新增区域输出。

## 遮蔽与散射

[GTAO 质量预设](../Runtime/Lighting/AO/GTAO/HoGTAOQualityPresets.cs) 一次写入采样与去噪值，不会改参数覆盖标志、世界半径或厚度。默认世界半径 5，屏幕半径 25，厚度 0.2。对照时保持半径和场景比例一致。

| 档位 | 分辨率枚举 | 切片 × 步数 | 时域帧数 | Box 遍数 |
| --- | --- | --- | --- | --- |
| Low | Quarter | 2 × 8 | 0 | 1 |
| Medium | Half | 2 × 12 | 4 | 2 |
| High | Full | 4 × 32 | 12 | 3 |

**Ho SSS** 默认半分辨率、Medium、强度 0.45、半径 8，透射强度 0.18、透射半径 5、采样数 16。先检查材质 Profile 与接收身份、薄度及深度，再比较散射和透射。角色胶囊 AO 另外重绘接收面并叠加颜色，不依赖这里的 GTAO 输出。

## 角色受光

需要在暗场提亮一位演员时，使用 [Ho Character Lighting](../Runtime/Characters/Effects/ActorLighting/HoCharacterLighting.cs)。它在角色合成前增加 RGB，保留原画面的透明度。舞台灯、材质明暗分界、脸部 SDF、投影贴图和光追沿用原设置。补光不查 Cast，在实投阴影里仍然有效。

1. 确保当前相机依次有 Ho Geometry Buffer、Ho Region Mask 和 Ho CharacterSpecialization。打开各自的 Volume 总开关，再勾选角色特化里的「角色受光」。它默认关闭，单用补光可关掉眼透和前发投影。
2. 在角色根节点的 **Ho Region Mask** 登记表面，同一个物体上添加 **Rendering → Ho Character Lighting**。同名的本地选区分别属于各自角色。每盏灯的「接收选区」默认是整个角色。只补脸时可单独选脸。删除已选的选区会停用对应灯，重新选「整个角色」才会作用于全身。
3. 「方向来源」可拖入空物体，蓝轴朝向角色。只读旋转，无需 Light。留空时按当前镜头计算，角度 X 正值把光源放到画面右侧，Y 正值向上。用「添加补光」叠加多盏灯，各灯独立设置 HDR 光色、强度、法线影响和渐变。
4. 按[角色合成](#角色合成)绑定脸和前发，开启「前发投影」，保留主光下的「前发投影跟随」。只有角色主光能接管方向。已有 **Ho Reference Frame** 时按头部朝向计算，背光时偏移收回。没有头部参考系时按镜头平面近似。主光停用、强度归零或关闭跟随后，恢复原来的固定角度和「场景主光方向影响度」。投影仍由已有合成产生，移动投影时局部可能变暗。
5. 「角色轮廓光」可以定位或添加已有的 Ho Character Rim Light。它仍由专用 Rim 开关控制，保留自己的投影选项。[按角色调灯](PostTimeline.md#按角色调灯) 可用脚本在镜头间切换参数。

**受光渐变**　左端背光、右端迎光。法线影响为 0 时统一取右端，1 时按表面法线与光源的夹角采样。颜色和透明度都作为光量乘数，黑色或透明只会收掉当前灯。渐变按 32 点采样，极窄的硬边可能对齐到相邻采样点。

**画面边界**　[角色受光通道](../Runtime/Characters/Effects/ActorLighting/HoCharacterLightingPass.cs) 使用已有表面身份、覆盖率和世界法线。每个像素按身份权重叠加所属角色的光，本地选区再核对成员。所有角色共享一次加色绘制，不为每盏灯复制画面。没有有效身份或法线的像素不补光。多层透明物和几何边缘仍受现有表面登记及单份法线的精度限制。

## 角色合成

[Ho Character Specialization Regions](../Runtime/Characters/Effects/HoCharacterSpecializationRegions.cs) 引用角色的区域登记，将具体选区分配给主体轮廓、脸、前发、眼睛、眼透范围和增强轮廓。前发投影从前发写向脸，脸色扩散的方向相反。眼透区限制透出范围，角度修正另需 **Ho Reference Frame**。跨角色串色时核对「仅同角色」与所属登记。

[默认合成顺序](../Runtime/Characters/Effects/HoCharacterCompositionOrder.cs) 为前发投影、脸色扩散、增强轮廓、主体轮廓、眼睛透过、胶囊 AO、专用 Rim。顺序不代表各项都已启用。胶囊 AO 需 Emitter 与 Receiver，默认相机胶囊预算 32。专用 Rim 有独立接收范围和投影，默认每角色 8 个活动光源、每相机 16 个阴影、图集 2048。相关开关和预算见 [HoCharacterSpecializationEffects](../Runtime/Characters/Effects/HoCharacterSpecializationEffects.cs)。

## 光照产品和叠加

Ho RT 为当前镜头准备场景。RTDI 与 RTGI 分别负责直接和间接光照，独立控制采样与历史，结果借给本帧的 [HoLightingProducts](../Runtime/Core/Frame/HoLightingProducts.cs)。在渲染图外取成片使用 [HoCameraOutput](Output.md)，不能跨帧保存图内 `TextureHandle`。

| 入口 | 写出和消费 | 关键判断 |
| --- | --- | --- |
| Ho RTDI | 直接漫反射与直接高光，两者都有效才发布。由 `RTDI 直接光` 混合 | 默认时域历史上限 4，初始样本 8，空间样本 4。仅一盏解析灯且无环境采样时走单灯路径 |
| Ho RTGI | 间接漫反射，由 `RTGI 间接光` 混合 | Renderer 设置中默认历史上限 20、二次灯光样本 8。按需排除射线材质 |
| Ho RTShadow | 逐灯可见度，由阴影接收路径使用 | 方向灯支持角直径，点光与聚光使用硬阴影。原始参考样本 1–4096，SIGMA 无历史按同帧估计次数控制 |

Renderer 的「仅在混合或调试时计算」按相机分别判断。有效的 [HoLightingMix](../Runtime/Post/Lighting/HoLightingMix.cs) 请求需要本视图和图层启用、强度大于 0，且该层不在单独预览遮罩。切换到遮罩调试不会自动请求对应光照。需要保留历史或从别处消费结果时，参阅 [按需计算与预热](Renderer.md#按相机和混合层决定是否计算)。
