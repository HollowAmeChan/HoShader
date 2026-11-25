# 描边几何兼容与模板状态

2026-11-26。Cloth 的本地实现不依赖 lilToon 或其它材质包。新材质继续默认使用屏幕像素描边；仅显式选择物体模式时采用旧材质的几何单位。

## 输入与迁移语义

| 输入 | 语义 |
| --- | --- |
| `_OutlineWidthMode` | 0：屏幕像素；1：物体空间。切换模式不自动改写宽度。 |
| `_OutlineWidth` | 像素模式为 px；物体模式的保存值每单位为 `0.01` 物体单位。旧值可原值保留，不能折算成某个固定 px。 |
| `_OutlineFixWidth` | 物体模式的近距离因子：`lerp(1, saturate(cameraDistance), value)`。距离取扩边前世界位置至相机的长度。 |
| `_OutlineWidthMask` | 物体模式宽度乘 R。固定线性重复、LOD0，使用主色 `_BaseMap_ST` 转换后的 UV0；源图自身 ST 不生效。 |
| `_OutlineVertexR2Width` | 0：网格法线；1：顶点 R 乘宽度；2：顶点 RGB 编码切线空间方向，A 乘宽度；3：GeometryData 提供相同 RGBA。默认黑／白 RGB 回退网格法线。 |
| `_OutlineZBias` / `_OutlineZBiasMask` | 物体模式沿物体空间视线远离相机的偏移及 R 遮罩。它与像素模式已有的 `_OutlineDepthBias`（视深米制偏移）分别保存，不能互换。 |
| `_OutlineDeleteMesh` | 裁掉插值宽度绝对值小于 `1e-6` 的片元。旧 Shader 使用无效顶点删除三角形，本实现不生成无效顶点；局部零宽边界仍需逐网格比对。 |
| `_OutlineMask` / `_OutlineDepthBias` | 原有像素模式的 RG 宽度／视深输入继续保留，物体模式不读取。 |

物体扩边在 object→world 变换之前完成，保留物体缩放关系。可见 Outline 与 `HoGeometryBufferOutlineNormalDepth` 使用同一个顶点入口，输出扩边后的实际视深。

GeometryData 使用本地 `_HO_GD_OUTLINE` 顶点变体，读取 `_HoGDOutlineEntries`、`_HoGDOutlineValues`、count、available；RendererUserValue 高 16 位为槽，低 16 位 Owner 不改。缺生产者、槽 0、越界槽或无效条目均回退网格法线／完整宽度。两个结构化元素均为 16 字节，保留非 rendering-layer 实例化的安全回退。此处只实现数据消费，不提供生产者。

## Stencil

高级渲染中有“表面模板”和“描边模板”两个折叠，每组独立保存 Ref / ReadMask / WriteMask / Comp / Pass / Fail / ZFail，沿用 `_Stencil*` / `_OutlineStencil*`。默认 Ref 0、两掩码 255、Always / Keep，不改变新材质表现。

Forward、OIT、DepthOnly、DepthNormals、MotionVectors 和所有 Ho 基底几何／对象／表面／语义 Pass 使用表面模板。可见 Outline 和 Ho Outline 使用描边模板。ShadowCaster、Meta 不使用材质模板。这是相机附件上的状态，生产场景仍须核对各 Feature 的附件和清屏顺序。

## 已执行验证

Stock URP 17.3.0、Unity 6000.3.15f1、只安装 Cloth/Hair 两个材质 UPM，没有 lilToon。私有工程为 `D:/Temp/HoClothHairStage4A-20261126/Stock`。

- D3D11 / D3D12：257×257、球体物体宽度 10 / 5 的壳覆盖分别为 5646 / 2702；顶点 A=0.5 与宽度减半均得到 2702。
- 近距宽度 5：补偿关闭／全开覆盖 2702 / 2082；默认白 RGB 回退、RGB 方向、顶点／GD 方向一致、无生产者与无效槽、零宽遮罩均通过。
- 可见 Outline 与 Ho Outline 覆盖一致。DepthOnly 实际 Replace 写入 42，Forward / Ho Geometry 的 Equal42 有覆盖、Equal43 无覆盖；独立 Outline Ref0 可见、Ref42 无覆盖；Never 比较也通过。
- 原有像素模式仍可用，透明模式的壳仍明确关闭。原生 GPU 入口为 `ClothOutlineCompatibilityChecks.Run`。日志为隔离目录的 `stock-d3d11-verified.log` 与 `stock-d3d12-verified.log`。
- `Cloth_URP/Tests~/test_outline_contract.py` 的 4 项检查保护两个包的 Pass 模板作用域、中性默认值、两个 GD 顶点变体及逐字段双语词条对应；联合材质契约检查通过。Unity 实际 Inspector 语言入口另核对 Cloth 29 项、Hair 28 项中英词条，均通过。

每个读回 case 在 capture graph 外独立清零目标，防止把上一项附件内容当成本项结果。早期 D3D12 夹具因此读到旧覆盖数；修正后保留全部断言，两个 API 均通过。未宣称穷举所有 Stencil 操作、实例化／XR 或生产资产逐项视觉等价。

## 生产迁移尚需处理

BREAK_URP 文本清单的 116 个 Outline Shader 中，103 个宽度非零（88 不透明、3 裁切、12 透明）；其中 25 个顶点 RGBA、16 个 GD，31 个宽度图、4 个偏移图、7 个非零偏移。当前消费者没有分配 Outline Vector Tex，因此没有预铺向量贴图参数。

本项补齐几何与模板输入，**不代表这些材质已经可自动替换**。全体旧描边样本仍有以下明确阻断：12 个有效透明描边；62 个有效描边颜色贴图及旧描边照明混合；26 个 DeleteMesh 材质的局部零宽三角形边界。上述数量覆盖所有旧角色类别，不等于全部归属 Cloth。颜色校正、背面强制阴影、TwoPassTransparent 等其它旧行为由迁移审计另列，未为其临时加入功能。原始材质和 GUID 本轮均未修改。
