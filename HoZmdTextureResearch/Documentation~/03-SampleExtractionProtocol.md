# 03 样本选择与贴图提取协议

本页定义后续实际裁切时的可复核做法。研究文件夹可以存方法和 metadata；原图、完整 payload、抓帧及从原图直接裁出的 reference crop 必须留在本机忽略资源区。

## 输入来源顺序

1. 先用现有材质审计、材质文件和 registry 确认角色、材质槽与贴图对象，不从截图里猜文件名。
2. 优先从当前唯一 Viewer 工程或 ZMD_unpack 已导出的原始 payload 读取贴图身份、格式、颜色空间和 mip；查看图只能作为派生检查图。
3. 读取纹理文件/对象 SHA 与 mip 信息，选定 mip0 作为 UV 像素位置参考。若视觉目标是远距离微细结构，再单独比较 authored mips，不把它和 mip0 crop 混在一起。
4. 保存源材质的 UV/ST、Filter/Wrap、关键字、参数和 mesh/子网格身份。必要时通过 UV 预览确认目标布片所在岛。

现有本机来源例子：

- Seraph 检查图与 payload：Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Seraph/Textures、RawTextures、NativeTextures。
- Yvonne 材质与来源图：Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Yvonne/Materials、Textures、SourceTextures、OriginalTextures/RawTextures。
- Endministrator 当前 build 导出：D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/models/endminf_uimodel_original。

原始 payload 保持不可变。PNG/EXR 是检查或制作图，不是 BC5/BC7 原始 block，也不代表完整 authored mip 链。详见 [纹理工作流](../../ZMD_URP/Documentation~/TextureWorkflow.md)。

## 选区

### 选区原则

- 选择清晰归属目标布料、面积足够、没有 UV overlap 且没有明显图案/角色标识干扰的区域。
- 为观察微结构，先用 mesh UV island 对应的三角形覆盖图确认位置；仅看 atlas 纹理不能知道某块区域实际用在什么衣服部位。
- 记录 UV 矩形 u0,v0,u1,v1，再根据各贴图的真实宽高映射成像素矩形。Base/Normal/P 分辨率不同时使用同一归一化 UV 范围，不能直接复制同一像素坐标。
- 图像数组的 V 原点和行方向要显式记录。UV 通常以模型坐标表达，PNG 通常以左上为原点；不要默认为一致。
- 避开 seam、岛边、不同布料共用 atlas 的交界和非织物元素。若为了保留真实褶皱或衣料磨损而选择非周期区域，标记为 Reference Crop。

### 计划输出

| 资产 | 用途 | 编码约定 |
|---|---|---|
| Reference Base crop | 看绘制色、印花及其它 Base RGB/A 细节 | 保持源数值；sRGB/Linear 标记继承真实槽 |
| Reference Normal crop | 检查织纹/褶皱方向如何改变法线 | Linear 数据；记录 XY 解码和重建约定 |
| Reference P crop | 对比材质属性区，知道高光为何在某处变窄/变强 | Linear 数据；同时导出 R/G/B/A 灰度视图 |
| Reference silk/coat crop | 展示 T23 四通道或 T25 R 覆盖范围 | Linear 数据；标注实际消费者和是否启用 |
| Tileable derivative | 供自有模型绘制/铺贴的无角色标识微结构 | 与 Reference 分离；标明频率、tile scale、处理/重绘步骤 |
| Channel contact sheet | 快速比较同一 UV 区域的所有输入 | 每格有材质槽、通道、颜色空间、UV 和像素矩形 |

T23 和 T25 的语义完全不同，不应仅为了方便塞成一张“万能布料纹理”。如果制作整合后的自有材质贴图，必须写新的通道布局，并保留分通道原始派生图用于核验。

## 色彩/数据和方向要求

- 颜色贴图才按正确色彩空间显示；Normal、P、silk mask、coat mask 和 Ramp 都是数据或明确的线性响应资产。
- 不能对 Normal/P/AO/Mask 做 sRGB gamma；不能因查看时灰得不明显就自动拉伸并覆盖原值。
- 法线 PNG 的 R/G 是纹理数值，不是“红绿越亮越强”的灰度强度图。任何调整都要按源法线重建和缩放。
- 一般 PBR roughness 与 HoShader source Cloth P.A 方向相反：roughness = 1 − smoothness。
- 材质裁切与独立 Ramp 需要分类存档；RD 256×1 与 RS 2D 纹理按数据曲线读取，不能做成可平铺织纹。
- Normal 方向需和自己的 tangent UV 方向一致。方向图转置、旋转 90 度或镜像后，都应相应变换 tangent-space normal X/Y 和 anisotropy direction，不能只旋颜色图。
- BC 解码后的 reference crop 保存为无损容器可以保留派生像素，但不能称为原始 BC bytes。压缩成新 BC7 又会成为二次有损产物。

## 建议的逐样本 metadata 字段

后续在本机样本目录为每个区域保留一个 JSON sidecar，至少包含：

- sampleId：稳定编号。
- character、materialName、renderer、mesh、submesh。
- sourceBuild、sourceAssetPath、textureName、materialSlot。
- sourcePayloadSha256、format、formatId、srgb、width、height、mipCount、selectedMip。
- uvRect、pixelRect、uvOrigin、textureOrigin、transformST。
- channels：输出文件、每通道含义、是否反相、数据/颜色类型。
- decodeTool、toolVersion、outputFormat、derivedFrom、processingSteps。
- licenseScope、privateOnly、mayRedistribute；源游戏资源关联的 crop 默认 privateOnly=true / mayRedistribute=false。
- tileable、tileValidation、renderProbe、notes、status。

metadata 只描述资源身份与处理过程，不写入任何源纹理像素。建议命名格式：

character_material_slot_sampleNN_uv-rect_kind.ext

后续需要统一多个图时，以 metadata 的 UV Rect 和 Source Hash 为准，不用肉眼估计图像裁切对应关系。

## 可复用性检查

每张 Reusable Derivative 做如下检查：

1. 平铺接缝：四边像素和局部梯度连续；若做了 offset/seam repair，记录修补范围。
2. 正交通道：Normal/P/Masks 没被 gamma、调色、alpha 预乘或图像查看器色彩管理改写。
3. 方向稳定：变换 UV 方向后预期的经纬方向仍正确。
4. 尺度合适：目标模型尺寸下至少在近、中、远三档查看，排查闪烁与摩尔纹。
5. 着色器贡献：在自有 renderer 的 A/B 材质中依次对比 Base、Normal、参数图和 anisotropic/coat 分支。
6. 归因清楚：把更换灯光/曝光造成的变化与贴图差异分开登记。

本轮只确定协议；没有运行新的解码、切片或素材生成工具。
