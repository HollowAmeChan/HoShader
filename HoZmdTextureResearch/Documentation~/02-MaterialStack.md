# 02 布料材质叠层与通道语义

本文只总结已存在于 HoShader 的衣料实现和材质审核。角色画面中看到的“织物感”并非单张材质贴图的同义词；它是纹理、BRDF 参数、着色分支、光照和环境反射叠加后的结果。

相关现有证据：[纹理注册表](../../ZMD_URP/Documentation~/TextureRegistry.md)、[表面材质审核](../../ZMD_URP/Documentation~/TechnicalAudit/01-SurfaceMaterials.md)、[纹理工作流](../../ZMD_URP/Documentation~/TextureWorkflow.md)。关键源码：[EndfieldSilk.hlsl](../../ZMD_URP/Runtime/Shaders/EndfieldSilk.hlsl)、[EndfieldLighting.hlsl](../../ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl)、[EndfieldInput.hlsl](../../ZMD_URP/Runtime/Shaders/EndfieldInput.hlsl)。

## 表现分解

| 层 | 常见信号 | 对“布”的视觉贡献 | 复用时应保留什么 |
|---|---|---|---|
| 表面底色 | T01 BaseMap / D 图 | 染色、图案、边缘绘制、可能的透明信息 | RGB 的 authored 颜色；衣料 A 不能一概视为透明度，必须看材质家族和消费者 |
| 微结构/法线 | T02 BumpMap / N 图 | 织纹起伏、褶皱、细节对高光方向的扰动 | Linear 数据、法线编码、切线空间方向和强度 |
| 打包材质属性 | T03 MetallicGlossMap / P 图 | 高光颜色/强度和阴影/AO区域变化，不是底色纹理 | Cloth 的 R/G/B/A 语义与反相约定 |
| 漫反射响应 | T04 DiffRampMap / RD | 将照明量映射为角色化的颜色响应 | Linear、Clamp；RGB 响应与 A 权重分开 |
| 高光响应 | T05 SpecRampMap / RS | 改变哪些照明状态生成怎样的高光颜色 | Linear、Clamp；RS 是二维响应图，不是织纹平铺图 |
| 丝织物调制 | T23 SilkStockingsMask | 在丝织物高级分支中逐像素控制丝光强度、方向、湿润相关参数 | 四通道独立、Linear、原 UV/ST、只有分支开启才有效 |
| 独立涂层 | T25 ClearCoatMask | 在布料指定区域叠加第二个较光滑的反射瓣 | R 覆盖权重；不要把它误称为丝绸专用纹理 |
| 场景输入 | 主光、角色 shadow、反射 cubemap、当前帧特性 | 决定高光形状与亮暗区域，尤其影响丝光 | 环境/灯光不应烘进静态贴图后再归因给材质 |

T04/RD 的 A 在已审核的路径中有独立视角/辐射权重。衣料 P 图通道为 metallic、reflectivity、shadow/AO、smoothness；启用 P 时源程序直接读取图中 R/A，材质无贴图标量不是再叠乘一次。毛发也用 P，但含义不同，不能跨家族复制解释。

衣料 N 的 XY 从 (R × A, G) 解码再 remap 到 −1…1，并重建 Z；BC5 原始格式没有可用 A，采样时的 A 为 1。它不是 sRGB 彩色图。若导入工具把它当 Unity NormalMap 重排通道，可能破坏源着色器预期。

## ZMD 丝织物分支如何组织

[EndfieldSilk.hlsl](../../ZMD_URP/Runtime/Shaders/EndfieldSilk.hlsl) 对应已审核的 CharacterNPR Silk 路径。概念顺序如下：

1. 用 Base RGB 与材质颜色组成主底色；Base.A × BaseColor.A 参与 view opacity/厚度相关项。
2. 按 dry/wet 参数混合丝织物染色，再用法线与视线夹角及材质 opacity 计算视角覆盖，参与底色/阴影底色混合。
3. 生成各向异性切线：把 mesh tangent 投影到**映射后法线**的切平面并归一化（Gram–Schmidt）。因此同一张法线图会影响底色之外的丝光瓣方向。
4. 在原布料各向同性高光瓣上累加丝织物专属的各向异性瓣。它用切线与副切线构造双轴 NDF，并由 roughness、anisotropy、specular value/intensity 和 view opacity 调整形状；不是简单把 Standard Shader 的 Metallic 拉高。
5. 再由场景主光、阴影、ramp 和反射环境共同塑造最终结果。游戏角色展示图的曝光/色调处理也会改变观感。

函数轮廓可以概括为：

- 切线方向：T = normalize(tangent − N × dot(tangent, N))；
- 两个高光轴分别受 roughness² × (1 ± anisotropy × falloff) 控制；
- 丝光 NDF 与现有 cloth lobe 相加。

这三项只用于解释结构，不构成一份可直接拷贝到其它管线的完整 shader 公式。要迁移到自有 renderer，需重新确定 tangent handedness、normal convention、smoothness/roughness方向、能量守恒和灯光空间。

## T23 丝织物遮罩：通道和启用条件

注册表记录的 T23 SilkStockingsMask 为 Linear + Repeat：

| 通道 | 现有消费者意义 |
|---|---|
| R | 丝光 specular intensity |
| G | anisotropy 方向；经采样值映射到约 −0.95…0.95 |
| B | wetness 下的 smoothness 输入 |
| A | wetness 下的 thickness/view opacity 输入 |

只有 SilkStockings 分支执行，并且 SilkStockingsAdvance > 0.5 才采样这张图。Advance 关闭时函数不使用该 Mask，走基于材质标量的干燥参数。

当前 Seraph Cloth03 已有强证据支持其“干燥展示”丝织物着色，但现有材料窗口记录 Advance=0 且 Mask 槽为空。因此：

- 不能把这个案例的观感归因于 T23；
- 它能作为 Base/Normal/packed 属性 + 丝织物专用干燥材质函数 + 光照的案例；
- T23 的四通道解释来自 shader 与 registry 的代码/文档证据，仍需找一份实际开启 Advanced Mask 的材质或在自有测试材质中做通道 A/B，才能说它参与了某张游戏服装画面；
- 当前审核的雨雪生产者没有闭合，湿润分支不能用静态 mask 代替天气输入。

## 普通布料与 Clear Coat

衣料 P 图使 metallic/reflection/AO/smoothness 的区域变化进入常规 cloth BRDF。RD/RS 可另外塑造色彩响应。T25 ClearCoatMask 的 R 是涂层覆盖权重；伊冯 Cloth03 是有来源证据的涂层案例，Clear Coat 是独立高光瓣和底层能量减弱，不能混成“丝绸 mask”。

这几类案例可以形成很有用的素材对照：

- 织物 Normal/P：在同一 UV 区域观察细节法线是否和高光条带平行，以及 P.A 如何改变高光宽度。
- 丝织物：观测特殊各向异性瓣，需和材质 scalar、切线、视线方向一起看。
- Clear Coat：观察独立 mask 如何把亮而窄的第二层反射限制到指定区域。
- RD/RS：直接显示 Ramp 值及 UV 查询位置；不把二维响应查找误当平铺图。

## 为自有渲染管线迁移时的最小语义转换

- BaseMap RGB 可作为 Base Color 起点，仍要从自有模型重绘角色图案/颜色分区。
- 原 NormalMap 应按自身法线格式重建和强度缩放；不能只复制像素后假设 tangent basis 一致。
- 如果目标使用标准 PBR roughness，原 cloth P.A 是 smoothness，需计算 roughness = 1 − smoothness。P.G reflectivity 不能无说明地塞进 metallic。
- 若目标 shader 不支持 RD/RS，Ramp 图需要以查表/颜色曲线方式重建；不能把它铺到 UV 上。
- 将 T23 转成自有 shader 时可新建语义清楚的 R=spec strength、G=aniso direction、B=wet smoothness、A=thickness mask；需另外提供 wetness 参数和法线方向，否则这些通道没有同样的结果。
- 高频织纹的尺度由 UV density、tile scale、mip 过滤和各向异性采样一起决定。把一张 2K atlas 按 0…1 填满到自己的袖口，空间频率可能完全错误；应通过参考模型宽度标定 texel density。
