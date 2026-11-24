# 08 干净纹样母版

更新：2026-11-24。当前绘制素材以本页为入口。旧裁片和旧处理结果保留来源与研究记录，不再把带噪点的高通结果当成完成的纹样。

## 什么被去掉，什么被保留

旧版原创平纹叠加了随机低幅颗粒与细纤维谐波。旧私有 detail 则使用高通及半块移位混合，保留了压缩残差，并产生宽条带包络。即使边缘差分通过接缝检查，图内部仍可能有这些瑕疵；接缝合格不能证明纹样干净。

本轮保留经纬交叉、蜂窝单元和纱线圆肩这些有意设计的结构，移除随机颗粒、原裁片的褶皱明暗和混合包络。参考纹样先测量周期，再用规则几何重建；它们是理想化制作母版，不是恢复了原作者未提供的平铺源文件。

## 包内原创平纹

位置：[Samples~/FabricLab/Textures](../Samples~/FabricLab/Textures)。512×512，32 纱线/UV，16×16 个两纱线单元；所有重复单元逐字节一致。

| 文件 | 用途 | 导入 |
|---|---|---|
| Woven_WeaveMask.png | 无染色、无光照的中性绘制遮罩；RGB 相同，白色纱线、黑色间隙 | Linear / Default |
| Woven_BaseColor.png | 低对比灰蓝染色示例 | sRGB / Default |
| Woven_Normal.png | 同一规则几何生成的 RGB 切线法线；研究 Shader 读取 RG 并重建正 Z | Linear / Default |
| Woven_Properties.png | 研究 Shader 的粗糙度、各向异性权重、AO、丝光权重 | Linear / Default |

这些纹理采用 Uncompressed、Repeat、Mipmaps、Trilinear。无压缩用于排除研究过程中的压缩块干扰；制作最终资产时可按目标平台另选压缩。WeaveMask 不自动接入示例材质，可以直接作为绘制层遮罩。

生成器：[make_woven_swatch.py](../Tools~/make_woven_swatch.py)，版本 2.0.0。已移除所有随机项，旧 --seed 参数仅兼容旧命令，不再影响像素。法线生成增益由 7 降为 3，Base 染色起伏也减半，避免过强凹凸掩盖纹样。数据布局与旧 Shader 保持兼容。

![干净平纹的遮罩、法线与粗糙度，原像素局部](Images/CleanWovenMaps.png)

支持 512、1024、2048、4096 输出；更低分辨率会欠采样 32 根纱线，已禁止生成。

~~~powershell
python HoZmdTextureResearch/Tools~/make_woven_swatch.py
~~~

## 参考纹样的干净重建

本机输出位于仓库根 [Tests~/HoZmdTextureResearch/PrivateDerivatives/CleanPatterns-20261124](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/CleanPatterns-20261124)。原始来源裁片和旧派生物保持原值；新输出单独保存测量方法、来源 hash、UV、参数和图像 hash。

| 文件夹 | 纹样 | 绘制入口 |
|---|---|---|
| [Seraph_Grid](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/CleanPatterns-20261124/Seraph_Grid) | 规则经纬网格 | Mask_BW_antialiased_linear8.png |
| [Yvonne_Honeycomb](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/CleanPatterns-20261124/Yvonne_Honeycomb) | 错列蜂窝边线 | Mask_BW_antialiased_linear8.png |

每套包含抗锯齿灰度 Mask、纯 0/255 二值 Mask、16 位单元母版，以及 Subtle / Strong 两种 16 位线性 smoothness detail 和 3×3 预览。二值图方便硬边选择；抗锯齿图适合缩放与叠加，软边是规则几何的采样结果。Subtle / Strong 是新制作的相对对比度，不是从源图恢复的绝对材质数值。

Seraph 母版为 576×456，单元 96×76；Yvonne 母版为 640×576，单元 160×96。导入 Unity 时设置 sRGB=false、NPOT Scale=None、Repeat，并启用 mip。不要强制改为正方形或自动缩到二次幂，以免拉伸纹样。Seraph 的硬边 Mask 按两方向的几何线分别阈值并取并集，保留连续网格；灰度版保留不同方向的相对强弱，两者用途不同。

Seraph 裁片中有约 0.195 / 0.403 cycles/pixel 两组明显频率，受细线采样与混叠影响，不能据此认定原作者的物理基本周期。母版选取较细的可见线载波作为比例参考，并明确理想化线宽；完整歧义和拟合记录在 pattern.json 中。

生成器：[make_clean_reference_patterns.py](../Tools~/make_clean_reference_patterns.py)，需要 NumPy、Pillow、SciPy。默认输出到上述包外目录。重新核验已有输出时使用 --verify，它只在内存中重建并逐文件比较，不改写原图：

~~~powershell
python HoZmdTextureResearch/Tools~/make_clean_reference_patterns.py --verify
~~~

参考图的 P.A 记录的是光滑度信号。单元的黑白形状可以抽出来作为绘制遮罩，但不能据此认定白处凸起、黑处凹下。需要法线时，应另外指定高度形状、方向与强度。

## 应用到自己的服装

先用中性 Mask 控制染色或属性层；在自己的 UV 上调到合适的物理尺度，再按布料区域与褶皱流向制作独立遮罩。不要把原角色的褶皱明暗烘进重复单元。

对以 0.5 为中心的 detail D，可以从小幅度的光滑度调制开始：

~~~hlsl
smoothness = saturate(baseSmoothness + strength * (D - 0.5) * 2.0);
roughness = 1.0 - smoothness;
~~~

这定义的是新材质的制作范围，不代表原游戏的绝对 smoothness。清晰的纹样形状、粗糙度对比、细法线起伏和丝光瓣强度应分别调整。旧参考刷子仍可能有原图颗粒；需要干净平铺时使用本页的母版。

## 检查范围

图像检查包含重复单元的一致性、边界连续性和 3×3 平铺目视检查。包内四张图的 32×32 单元重复字节误差为 0；无额外低频明暗包络。两套私有母版的单元复用、对边和单元均值差均为 0，频率格外能量约 10⁻³²。25 个私有输出重新生成逐字节一致，来源裁片保持原值。

Unity 6000.3.15f1 / URP 17.3.0 / RTX 4060 / Direct3D11 实测：原生 Sample.Import 后，15 项常规检查和 4 张私有粗糙度探针的近/远各一项，共 **23 项通过**，Shader 错误=0，NaN/Inf=0。本轮私有探针采用 R=1−D、G=B=A=1，与旧报告的对比度映射不同。最终检查使用固定 hash 的探针副本；它证明输入被消费与所测视距的响应，不能证明原游戏画面等价。

- [本轮公开验证摘要](Validation/20261124-clean-patterns-summary.json)
- [本机最终 GPU 报告](../../Tests~/HoZmdTextureResearch/LocalReports/CleanPatterns-20261124/NativeSampleGPU-Canonical/gpu-validation.json)
- [私有输出与来源核验报告](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/CleanPatterns-20261124/clean-patterns-report.json)
