# Cloth 描边、覆盖与模板

[Cloth 材质](index.md) · [描边实现](../Runtime/Shaders/ClothOutline.hlsl) · [HoTools 顶点色烘焙](https://github.com/HollowAmeChan/HoTools/blob/main/Documentation~/02-顶点色/法线与属性.md)

可见轮廓由 `SRPDefaultUnlit` 倒壳绘制。Ho 的 `HoGeometryBufferOutlineNormalDepth` 复用顶点扩张与覆盖判定，单独发布轮廓法线、深度和身份。`_OutlineEnabled`、`_OutlineWidth` 可通过材质或 MaterialPropertyBlock 驱动。新材质默认关闭，宽度为 1。

## 宽度、遮罩和偏移

| Width Space | 宽度与位移 | 顶点遮罩 |
| --- | --- | --- |
| Pixels · `_OutlineWidthMode = 0` | `_OutlineWidth` 按当前渲染目标像素，`_OutlineDepthBias` 对应视深毫米偏移 | `_OutlineMask` 的 R 控宽度、G 控偏移，`_OutlineMaskStrength` 默认 0，使用独立 UV0 变换 |
| Local Millimeters · `1` | 物体变换前沿法线扩张，局部毫米 × `0.001`。`_OutlineZBias` 沿观察方向偏移，同用局部毫米 | `_OutlineWidthMask` 和 `_OutlineZBiasMask` 读取各自的 R，沿用 `_BaseMap_ST`，LOD 0 线性重复采样 |

模式切换不会自动换算宽度。局部模式受模型缩放影响，近距乘数为 `lerp(1, saturate(相机距离), _OutlineFixWidth)`。从使用 `width × 0.01` 的物体空间材质迁移时，等距初值取旧宽度 × 10。像素宽度保持原值。`_OutlineDeleteMesh` 按插值后宽度裁切近零片元，局部零宽区域需检查边界过渡。

## 方向与厚度

两种宽度模式都能读取 `_OutlineVertexR2Width`。导出前后保持法线、UV、三角形拆分和切线基一致。

| 值 | 数据源 | 宽度 |
| --- | --- | --- |
| 0 · None | 网格法线，可另启平滑法线 | 原宽 |
| 1 · VertexRed | 保留原方向 | 乘顶点色 R |
| 2 · VertexRGBA | `COLOR.rgb × 2 − 1` 还原切线空间方向，按 TBN 转为物体方向。近纯黑或纯白 RGB 回退网格法线 | 直接乘 A，`0.5` 对应半宽 |
| 3 · GeometryData | 从有效的 Ho 几何数据槽读取 RGBA | 同上，要求实际绑定资源 |

`_OutlineUseSmoothNormals` 使用第三组 UV（`TEXCOORD2`）存储的有符号切线空间 XY，重建正半球 Z。VertexRGBA 会自行解析方向。对象空间向量不能原样写入该 UV 通道。

**GeometryData**　`_HO_GD_OUTLINE` 读取 `_HoGDOutlineEntries` 与 `_HoGDOutlineValues`。Renderer User Value 高 16 位为槽、低 16 位为 Owner。已绑定中性资源但槽无效时可回退至网格法线与完整宽度。完全缺少结构化缓冲绑定时，D3D12 可能直接跳过绘制。普通 URP 项目使用网格或顶点色路径。

## Alpha 覆盖

- `_OutlineColorMap` 使用独立 UV0 变换，只乘 RGB。`_OutlineBaseColorWeight` 引入底色。可见壳参与场景雾。
- 裁切和透明壳计算 `saturate(覆盖 × _OutlineColor.a)`。绑定 `_OutlineCoverageMap` 后，线性 R **替换**表面覆盖，使用自己的平铺和偏移。未绑定时采用底图 A、Alpha Mask 与主色 A 的合成结果。脚本改图后调用 `ClothMaterialUtility.SyncMaterial` 更新绑定标记。
- 透明壳按 `max(_OutlineCutoff, 0.001)` 裁切，输出预乘颜色，`One / OneMinusSrcAlpha` 混合，不写深度。裁切壳有独立覆盖图时使用 `_OutlineCutoff`，否则用表面 `_Cutoff`。不透明壳输出全覆盖。
- 透明材质必须额外打开 `_TransparentHoCoverage` 才发布 Ho 轮廓数据。该开关不控制可见壳，Ho 的前层身份也不代表透过率。

## Stencil

表面 `_Stencil*` 和描边 `_OutlineStencil*` 分别设置 Ref、ReadMask、WriteMask、Comp、Pass、Fail、ZFail。默认 Ref 为 0，两掩码 255，Always / Keep。

Forward、HoOIT、DepthOnly、DepthNormals、MotionVectors 和 Ho 基底几何等使用表面模板。可见与 Ho 轮廓使用描边模板。ShadowCaster 与 Meta 不使用这两组模板。遮挡异常时对照同一相机深度模板附件的写入方、读取方及清屏顺序。

[Cloth 材质验证入口](https://github.com/HollowAmeChan/HoShader/blob/main/Cloth_URP/Tests~/README.md)
