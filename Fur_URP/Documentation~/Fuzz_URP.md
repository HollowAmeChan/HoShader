# Fuzz · DCC 输入、壳层与剔除

[材质与对照场景](index.md) · [程序覆盖](../Runtime/Shaders/fuzz_urp_input.hlsl) · [壳层几何](../Runtime/Shaders/fuzz_urp_geometry.hlsl)

## 网格与贴图

导出普通三角网格或蒙皮网格，保留 UV0、法线、切线与切线手性。固定频率下毛根间距随 UV 密度变化，镜像或重叠 UV 会复用根部分布。不同尺寸的 UV 岛交界处应对照相同世界长度的区域。流向和长度会在顶点阶段取样，轮廓转折需要足够的网格细分。

所有输入沿用 `_BaseMap_ST`。颜色图按 sRGB 导入，数据图关闭 sRGB，两类法线均按 Unity Normal map 导入。

| 资产 | 格式 | 解释 |
| --- | --- | --- |
| `_BaseMap` | RGB | 颜色乘 `_BaseColor`，`_TipColor` 随高度参与染色。底图 A 不控制基底透明 |
| `_DensityMap` | R，默认白 | 乘 `_FurDensity`。黑色区域只显示基底 |
| `_LengthMap` | R，默认白 | 乘以世界米单位的 `_FurLength`。几何以 LOD 0 采样，片元也按局部长短裁切 |
| `_DirectionMap` | 切线空间法线图 | 控制生长方向。默认 `_FurDirection = (0,0,1)` 配中性图时沿表面法线生长 |
| `_NormalMap` | 切线空间法线图 | 基础着色与深度法线，由 `_NormalScale` 控制细节 |
| `_RoughnessMap` | R，默认白 | 乘粗糙度系数，白色保留设定值 |
| `_TransmissionMap` | R，默认白 | 乘透光度，作用于光照，覆盖阈值独立 |

若已有离线毛发数据，可在 DCC 按附着表面的 UV0 另行烘焙长度、密度和根部方向。例如以设定的最大毛长作分母，将相对长度归一化到 R，再把该最大值按米写入材质。方向图需按输出网格的切线基编码。逐束曲线、分叉和沿曲线的动态形态不会通过这些贴图重建。

## 采样预算和形态

`_LayerCount` 默认 20，允许 1–255 个壳层，另保留基底。上限来自 32 次几何阶段调用、每次最多 8 份采样。较长的毛或近景轮廓分层时可增加层数。增加密度主要改变横向覆盖，不能代替高度采样。

- `_FurTiling` 为每 UV 单位的毛根频率，最低 1。`_FurWidth` 是网格单元内的相对粗细。底图重复倍率也会改变毛根间距。
- 密度为 1 时使用三组稳定的毛根。直接查询最多十二组、每组最多 5 × 5 邻域。更高密度按空间频率扩展，极粗且重叠的毛丝使用统计近似。
- `_LengthVariation`、`_TipTaper` 与 `_Seed` 控制毛长随机、收尖和分布。`_DirectionRandom` 默认 0.35，取 0 关闭毛丝间的随机侧移。固定种子和参数便于检查帧间一致性。
- `_Bend` 沿生长方向的切向分量弯曲，正 `_Gravity` 向世界负 Y 下垂，偏移量随高度平方增加。两者都是形态参数。
- `_CoverageCutoff` 默认 0.1，最低有效值 0.001。Alpha to Coverage 默认开启，需 MSAA 渲染目标才有多采样效果。透明纹理不会把底层变成透明材质。

## Renderer 边界

镜头边缘整块毛发提前消失时，检查 Renderer 的局部包围盒。**Tools → HoShader → Fur → Pad Bounds on Selected Objects** 给选中对象及子级 Renderer 添加 [`FuzzBounds`](../Runtime/FuzzBounds.cs)，包含未激活子级，操作范围不限于绒毛材质。

组件记录启用时的 `localBounds`，按已启用的 Fuzz 共享材质取最大 `length × (1 + abs(bend) + abs(gravity))`。每轴除以相应世界缩放绝对值后扩展局部半径。组件持续在 LateUpdate 更新，停用时恢复原始边界。其他脚本也在管理边界时需明确写入顺序。仅靠 MaterialPropertyBlock 抬高毛长时，共享材质读数可能不足。

## 运动与分层检查

MotionVectors 使用当前覆盖形态与上一帧物体矩阵重算世界位移，支持读取蒙皮旧位置流。旧平滑法线与切线依靠三角形旋转近似，非刚性变形可能留下差异。材质没有保存前帧毛长、流向、弯曲、密度和贴图历史，参数动画要单独检查拖影。

Debug 的 Length 显示长度图 R，Density 显示乘系数后的饱和值，Flow 显示纤维方向，LayerHeight 显示归一化高度。排查缺毛时对照这四项，再核对几何着色器支持、`_FurLength`、`_FurWidth` 和 `_FUZZ_SHELLS_OFF`。
