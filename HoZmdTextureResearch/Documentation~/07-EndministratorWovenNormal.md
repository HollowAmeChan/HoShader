# 07 常规衣料补样：女管理员 Cloth01 的细织纹法线

日期：2026-11-24。这一组补齐最初计划中的常规衣料对照。与 [05](05-ReferenceFindings.md) 的四块 Seraph/Yvonne 选区不同，女管理员 Cloth01 的两块选区在 Normal.RG 中具有很清晰的人字/斜纹微结构；因此“织纹主要在 P.A”不能外推成整个游戏的统一制作规则。

## 来源与精确绑定

目标为当前 Viewer 中 M_actor_endminf_cloth_01_ZMD，网格为 S_actor_endminf_cloth_01_lod0_NativeTangents.asset，27317 个顶点、一个 submesh。D/N/P 实际绑定到 Original/NativeTextures 下的 T_actor_endminf_cloth_01_D/N/P；来源 build 为 20261016_66da2b09。

这件角色没有与该网格一致的独立角色 Prefab，绑定保存在 EndministratorPreview.unity 的 PrefabInstance override 中。因此，Unity UV 导出器先把候选关联标为 unknown，再由只读场景 YAML 检查补充：

- source renderer GUID/fileID：d414172ad69d76b4cb5626c8101a0e0e / 7228893668240552470；
- class-137 stripped renderer：241578279，PrefabInstance：241578257；
- override m_Mesh：39cfe5e78960ce742ba18d54f14fa7e1 / 4300000；
- override material slot 0：dd5ac9bbe064d754d8509b1af6905e9e / 2100000。

检查的是同一个 source renderer 的 mesh 与材质槽，名称只用于选择候选，不用于证明关联。可追溯的外部场景父层级为 ZMD Viewer/Characters/Endministrator/Preview Controls；stripped imported-model 节点没有序列化源内部 GameObject/Transform 链，所以完整源子层级仍明确标为 unavailable，不把这个父路径伪称为完整 Renderer 路径。

补充报告以场景 SHA、原 UV 报告 SHA、mesh/material 的 GUID/local ID/文件 SHA 记录这一事实。随后仍逐项核验 Texture GUID、native bytes、payload manifest、BC5/BC7 mip0 解码和 PNG 像素。两个裁片及分析均 PASS；分析核对 17 个来源文件且未改变输入。

## 代表区域

UV 为左下原点；像素矩形为 PNG 左上原点、右/下边界不包含。三张 D/N/P 都是 2048×2048，裁片为 256×256。

| 样本 | UV 矩形 | D/N/P 像素矩形 | 本机通道图 |
|---|---|---|---|
| E1 | [0.640625,0.609375,0.765625,0.734375] | [1312,544,1568,800] | [sample01](../../Tests~/HoZmdTextureResearch/ReferenceCrops/endministrator-cloth01-20261124/M_actor_endminf_cloth_01_ZMD/sample-01/channel-contact-sheet.png) |
| E2 | [0.84375,0.71875,0.96875,0.84375] | [1728,320,1984,576] | [sample02](../../Tests~/HoZmdTextureResearch/ReferenceCrops/endministrator-cloth01-20261124/M_actor_endminf_cloth_01_ZMD/sample-02/channel-contact-sheet.png) |

E1 主要是均匀灰色衣料，Base 有弱纹样，Normal 中人字/斜纹非常明确，P.A 则接近黑色。E2 同样有细织纹法线，但包含局部 V 形设计线与宽尺度分区；它适合对照宏观分区与微法线如何共存，不当作已经去设计元素的通用平铺素材。

## 与前两组的差异

沿用 05 的 float64 高斯 sigma=2、去六像素外边界的高通统计。以下数据用于描述图像频率，不跨语义通道估算最终渲染贡献。

| 样本 / 通道 | byte min…max | std（0…1） | 高通 RMS | H/std |
|---|---:|---:|---:|---:|
| E1 Base.R | 124…171 | 0.023281 | 0.012361 | 0.531 |
| E1 Normal.R | 12…243 | 0.162429 | 0.144866 | 0.892 |
| E1 Normal.G | 59…227 | 0.092167 | 0.082282 | 0.893 |
| E1 P.A / smoothness | 0…4 | 0.003135 | 0.002656 | 0.847 |
| E2 Base.R | 135…205 | 0.068337 | 0.011259 | 0.165 |
| E2 Normal.R | 33…224 | 0.128619 | 0.113501 | 0.882 |
| E2 Normal.G | 71…202 | 0.069125 | 0.062863 | 0.909 |
| E2 P.A / smoothness | 0…24 | 0.024376 | 0.009629 | 0.395 |

Normal.RG 的频率与可见织纹一致；Base 更低对比，E2 还叠加宽尺度设计变化。E1 的 smoothness 只有 0…4/255，即使 H/std 比例不低，其绝对幅度仍很低，不能因为比例高就把它称为强高光纹理。若只按普通 roughness=1−smoothness 翻译，E1 对应约 0.984…1.0 的粗糙度；实际游戏亮暗仍要看原 cloth 消费者与灯光。

对照关系现在更清楚：

- 女管理员 E1/E2：微细织纹显著编码在法线里；
- Seraph S1/S2：法线偏宽缓，Base 与 P.A 有明确细纹；
- Yvonne Y1/Y2：褶皱、P.A 微图案和 Coat 覆盖分工各异。

制作自己的服装时，应先决定这块布料的细节希望在受光轮廓、亮斑宽度还是底色中出现，再选择 Normal、roughness 或 Base 层。没有必要把同一个布纹以相同强度同时复制到所有通道。

## 可用于绘制的法线参考

原 BC5 检查 PNG 的 B=0，不是完整 RGB normal。为了方便绘制工具查看，本组另产出两张私有 RGB 法线笔刷参考：

- [E1 线性 RGB normal](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/EndminfNormalBrush-20261124/sample-01/NormalPainting_linearRGB.png)
- [E2 线性 RGB normal](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/EndminfNormalBrush-20261124/sample-02/NormalPainting_linearRGB.png)

处理严格保留裁片 R/G，按 XY=RG×2−1、Z=sqrt(saturate(1−dot(XY,XY))) 重建 B，并令 A=1。两张的 R/G 与原裁片逐字节相同，原始输入 hash 未变。它们是线性正 Z 切线空间法线参考，不是高度图，也不保证无缝；其中 E2 仍包含该部位的设计结构。研究 Shader 消费 RG，因此重建 B 不改变其原有法线输入。

工具为 [prepare_normal_painting.py](../Tools~/prepare_normal_painting.py)。输出继续位于 UPM 外的 PrivateDerivatives，不是原创可再分发图。

## 报告与复现

- [场景绑定补充报告](../../Tests~/HoZmdTextureResearch/LocalReports/SourceUvs-Supplement-20261124/source-uv-bindings-scene-confirmed.json)
- [两块原值裁片](../../Tests~/HoZmdTextureResearch/ReferenceCrops/endministrator-cloth01-20261124/extraction-report.json)
- [完整通道统计](../../Tests~/HoZmdTextureResearch/LocalReports/endministrator-cloth01-20261124-analysis.json)
- [场景绑定检查工具](../Tools~/confirm_scene_mesh_binding.py)

| 文件 | SHA256 |
|---|---|
| source-uv-bindings-scene-confirmed.json | f27c252746be35aa003d1451e6434ddc11f0987e492fb537262e68a91ca668bb |
| Endministrator extraction-report.json | 5b7cdea56c910e178232f8abfd161a49e16b229f2f139f649ee1e6c398e21b5e |
| Endministrator analysis.json | e285e070c5a796e20d87efe4d10174a7ebf3bf264cad0e40a2113ce31c0252cb |

命令中的输出需改成新路径以保留既有报告：

~~~powershell
python HoZmdTextureResearch/Tools~/confirm_scene_mesh_binding.py --bindings Tests~/HoZmdTextureResearch/LocalReports/SourceUvs-Supplement-20261124/source-uv-bindings.json --output Tests~/HoZmdTextureResearch/LocalReports/new-scene-bindings.json
python HoZmdTextureResearch/Tools~/extract_reference_crops.py --bindings Tests~/HoZmdTextureResearch/LocalReports/new-scene-bindings.json --material M_actor_endminf_cloth_01_ZMD --output Tests~/HoZmdTextureResearch/ReferenceCrops/new-endminf
python HoZmdTextureResearch/Tools~/analyze_reference_crops.py --input Tests~/HoZmdTextureResearch/ReferenceCrops/new-endminf --output Tests~/HoZmdTextureResearch/LocalReports/new-endminf-analysis.json
~~~

本组没有覆盖新原游戏同帧视觉或完整衣服频率分布，不能用两张局部图替代全角色普查。它补充的是最初计划的常规布料样本和实际通道证据。
