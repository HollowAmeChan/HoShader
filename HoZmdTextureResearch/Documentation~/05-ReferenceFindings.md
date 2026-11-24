# 05 首批服装裁片：纹理信号实际分布

日期：2026-11-24。本页分析两份本机 Viewer 材质的四块真实 UV 裁片，回答一个具体问题：看到的细纹究竟画在底色、法线、材质参数还是涂层遮罩里？着色器中的完整通道语义与消费者见 [布料材质叠层](02-MaterialStack.md)。

**这四块里存在不同的分工。** 赛希选区的底色有低对比细条纹，P.A 有清晰的交叉格纹，而法线主要描述更宽缓的形变。伊冯的粉色选区以褶皱法线和宽尺度光滑度变化为主，黑色选区另有细密蜂窝/环状的 P.A 图案。伊冯的两片 Coat.R 分别恒为 1 和 0，说明这里的涂层遮罩负责区域覆盖，没有承担微细织纹。以上观察只适用于下列指定 build、材质和 UV 矩形；不推广到整个角色、所有服装或所有终末地素材。

## 实际来源与绑定

裁片不是按材质/贴图名称相似度配对。来源链依次核验：Prefab Renderer 引用的 mesh GUID/local file ID、实际 Material slot/GUID、Material 绑定的 Texture GUID、该 Texture2D 序列化原始字节 SHA、payload manifest/header/SHA，以及原始 mip0 独立解码后的 PNG 像素。

| 本机 Viewer 材质 | 绑定的源纹理对象 | 资源 build | 固定语义 |
|---|---|---|---|
| `M_actor_seraph_cloth_03` | `T_actor_seraph_cloth_01_D` / `_N` / `_P` | `20261016_66da2b09` | D：RGB 底色及 A；N：切线 XY；P：R metallic / G reflectivity / B shadow-AO / A smoothness |
| `M_actor_yvonne_cloth_03` | `T_actor_yvonne_cloth_01_D` / `_N` / `_P`，另有 `_M` | `20260711_22ed0593` | D/N/P 同上；M 的 R 被 `_ClearCoatMask` 消费为覆盖权重 |

两组材质名均含 `cloth_03`，但绑定的纹理名是 `cloth_01`。这种复用关系来自实际 GUID 与字节核验，不能以编号相同作为配图前提。这里的 build 是这些已核验纹理对象的来源版本，不表示其它捕获报告中的每个角色/材质来自同一版本。

- 赛希关联：`Seraph.prefab` → `Seraph/Mesh_all/lod0/S_actor_seraph_cloth_03_lod0`，Material slot 0。当前材质启用 `_SILK_STOCKINGS`，`_SilkStockingsAdvance=0`，没有高级丝织物遮罩参与这组裁片。
- 伊冯关联：`YvonneFormal.prefab` → `YvonneFormal/Mesh_all/lod0/S_actor_yvonne_cloth_03_lod0`，Material slot 0。当前材质启用 `_CLEARCOAT`，涂层光滑度约 0.85、涂层金属度约 0.517。
- D 为 BC7 sRGB；N 为 BC5 Linear；P 为 BC7 Linear。三者均为 2048×2048。伊冯 M 为 512×512 BC7 Linear。
- 原 PNG 经独立 Pillow BC5/BC7 mip0 解码核对：对应语义通道逐字节相同，最大误差为 0；现 PNG 相对 GPU block 行序翻转 Y。BC5 只有 RG 是 authored 数据，PNG 的 B=0、A=255 不应被误读为额外绘制的法线/遮罩通道。

## 四片位置与本机查看入口

UV 矩形写作 `[u0,v0,u1,v1]`，使用 Unity UV0 的左下原点；像素矩形写作 `[left,top,right-exclusive,bottom-exclusive]`，使用检查 PNG 的左上原点。全部 D/N/P 裁片为 128×128。伊冯 M 的同一归一化 UV 范围映射成 32×32，未把低分辨率遮罩放大后伪称原图细节。

下表链接指向仓库外层 `Tests~` 私有资源区。它们只在具有本机研究资产的 checkout 中可用；UPM 包不复制或携带这些图像。

| 编号 | 材质 / 样本 | UV 矩形 | D/N/P 像素矩形 | M 像素矩形 | 本机图 |
|---|---|---|---|---|---|
| S1 | Seraph Cloth03 / sample01 | `[0.8203125,0.8125,0.8828125,0.875]` | `[1680,256,1808,384]` | 无 | [通道表](../../Tests~/HoZmdTextureResearch/ReferenceCrops/reference-crops-20261124-final/M_actor_seraph_cloth_03/sample-01/channel-contact-sheet.png) |
| S2 | Seraph Cloth03 / sample02 | `[0.8203125,0.7421875,0.8828125,0.8046875]` | `[1680,400,1808,528]` | 无 | [通道表](../../Tests~/HoZmdTextureResearch/ReferenceCrops/reference-crops-20261124-final/M_actor_seraph_cloth_03/sample-02/channel-contact-sheet.png) |
| Y1 | Yvonne Cloth03 / sample01 | `[0.6640625,0.2890625,0.7265625,0.3515625]` | `[1360,1328,1488,1456]` | `[340,332,372,364]` | [通道表](../../Tests~/HoZmdTextureResearch/ReferenceCrops/reference-crops-20261124-final/M_actor_yvonne_cloth_03/sample-01/channel-contact-sheet.png) |
| Y2 | Yvonne Cloth03 / sample02 | `[0.7265625,0.0078125,0.7890625,0.0703125]` | `[1488,1904,1616,2032]` | `[372,476,404,508]` | [通道表](../../Tests~/HoZmdTextureResearch/ReferenceCrops/reference-crops-20261124-final/M_actor_yvonne_cloth_03/sample-02/channel-contact-sheet.png) |

选区图：[Seraph](../../Tests~/HoZmdTextureResearch/ReferenceCrops/reference-crops-20261124-final/M_actor_seraph_cloth_03/uv-crop-locations.png)、[Yvonne](../../Tests~/HoZmdTextureResearch/ReferenceCrops/reference-crops-20261124-final/M_actor_yvonne_cloth_03/uv-crop-locations.png)。选区位于已确认材质的 UV 覆盖内，并排除单侧 UV 边界及四像素保护带。这个检查不独自证明没有重叠岛、没有衣服设计接缝，或选区已经可平铺；参考裁片继续标为 `tileable=false`。

## 统计方法与解读限制

原值图不经过 gamma、归一化拉伸、调色、重采样或重新绘制。每个 RGBA 通道记录 byte min/max，以及归一化到 0…1 后的 mean/std。额外的高通量定义为：

`H = x − Gaussian(x, sigma=2 pixels)`

高斯核使用 float64 可分离卷积、半径 `ceil(3*sigma)`、反射边界。表内 RMS 取去掉六像素外边界后的 `sqrt(mean(H²))`；`H/std` 比较高通幅度与该通道自身总体标准差。低分辨率 Coat 另外记录 sigma=0.5 的结果，使其 UV 尺度对应 128px Base 的 sigma=2；本次两片 Coat 恒值，因此两种尺度结果均为零。

**高通是图像频率统计，不是渲染贡献。** Base 的原始 RGB 数值在 sRGB 编码域，N/P/Mask 是线性数据域，不可直接拿它们的 RMS 大小排序“哪个更影响画面”。N 的宽尺度起伏可能显著移动高光；P.A 的细纹是否可见还取决于 BRDF、光源、视角、纹理尺度和 mip。统计也不能把每个高频分量都判为手绘织纹：压缩与量化残差同样会进入高通。

完整分析还分别给出 Base 的 sRGB 解码后线性亮度统计；本文的 Base.R 数字用于与原图 byte 范围直接核对，不当作线性辐射量。

## 观察一：Seraph 的微细结构不只在法线中

两片 Base 的低对比条纹肉眼可见，P.A 的交叉格纹更明确；Normal.RG 显示的是宽缓凹凸，没有与 P.A 同等显眼的密集格纹。两个相邻选区给出相似的频率分布。

| 样本 / 通道 | byte min…max | std（0…1） | 高通 RMS | H/std |
|---|---:|---:|---:|---:|
| S1 Base.R | 128…146 | 0.012929 | 0.010479 | 0.811 |
| S1 Normal.R | 86…179 | 0.068280 | 0.004362 | 0.064 |
| S1 Normal.G | 100…144 | 0.038907 | 0.003051 | 0.078 |
| S1 P.A / smoothness | 40…166 | 0.084180 | 0.073011 | 0.867 |
| S2 Base.R | 129…146 | 0.012420 | 0.010050 | 0.809 |
| S2 Normal.R | 98…153 | 0.045823 | 0.002771 | 0.060 |
| S2 Normal.G | 120…140 | 0.014202 | 0.002495 | 0.176 |
| S2 P.A / smoothness | 44…160 | 0.085005 | 0.074172 | 0.873 |

这里“Normal 总标准差较大而 H/std 较小”表明它主要在更宽尺度上变化，不等于法线不重要。相反，P.A 的高通占自身总体变化的约 87%，与通道表中观察到的细格纹相符。把角色材质导入普通 PBR 时，P.A 要先按 `roughness = 1 − smoothness` 转换；不能直接把它作为 roughness 使用。

Base.A 的本次范围为 S1 的 17…64、S2 的 33…74，变化主要更宽缓；结合已审核的丝织物消费者，它还参与 opacity/厚度相关视角响应。因此裁切 Base 时需要保留 A，不能只保存肉眼可见的 RGB。高级 Silk mask 未启用，这些可见条纹不能归因于那张空遮罩。

## 观察二：Yvonne 的褶皱、微图案与涂层覆盖彼此独立

Y1 是粉色区域。Base 只有较轻的颜色起伏，Normal 显示明显褶皱，P.B 与 P.A 也随宽尺度结构变化；32×32 的 Coat.R 全为 255，覆盖该整片。

Y2 是黑色区域。Normal 有较窄的折线/缝线形状，P.A 另有细密蜂窝/环状图案；本片 Coat.R 全为 0。这一对选区尤其适合说明：同一份材质和同一张 atlas 中，微图案可以在光滑度里，涂层遮罩只决定第二层反射是否覆盖该区域。

| 样本 / 通道 | byte min…max | std（0…1） | 高通 RMS | H/std |
|---|---:|---:|---:|---:|
| Y1 Base.R | 218…231 | 0.012617 | 0.001731 | 0.137 |
| Y1 Normal.R | 53…215 | 0.071749 | 0.010357 | 0.144 |
| Y1 Normal.G | 40…229 | 0.149780 | 0.014760 | 0.099 |
| Y1 P.A / smoothness | 104…255 | 0.138867 | 0.014747 | 0.106 |
| Y1 Coat.R | 255…255 | 0 | 0 | 0 |
| Y2 Base.R | 28…48 | 0.015452 | 0.003405 | 0.220 |
| Y2 Normal.R | 46…189 | 0.063059 | 0.021551 | 0.342 |
| Y2 Normal.G | 99…155 | 0.025069 | 0.006833 | 0.273 |
| Y2 P.A / smoothness | 88…178 | 0.079612 | 0.056516 | 0.710 |
| Y2 Coat.R | 0…0 | 0 | 0 | 0 |

不能由 Y1 外推“伊冯的法线全是低频”，也不能由 Y2 外推“所有黑布都把蜂窝图案画在 P.A”。这些是四块指定 UV 区域的图像证据，尚不是整角色材质频率分布的普查。四片中 P.R 基本为 0…1、P.G 为 254…255；这种极低幅残差也不应被过度解释成刻意绘制的金属度/反射率纹理。

## 对自有模型绘制的具体用法

1. **把大尺度形变与微结构分层。** 褶皱、缝线和宏观起伏先放在模型/烘焙法线层。微细经纬结构另作细节层，避免把所有纹理强度都塞入法线，导致高光碎裂或远处闪烁。
2. **给 Base 保留低对比度。** 这批 Seraph 底色的细纹幅度很小。需要自然的织物底色时，先使用低对比染色/纱线变化，再由材质响应显露结构，不必把布纹涂成强烈黑白格。
3. **独立绘制 smoothness/roughness 微图案。** S1/S2 和 Y2 都证明这里存在可供研究的 P.A 微结构。自己的资产可重绘为可平铺属性图，让纹样主要在光照变化中显现；配色、法线和粗糙度无需使用同样幅度。
4. **Coat 负责覆盖，不能代替织纹。** 本次 M.R 的全 1/全 0 区域适合指导自己的涂层分区；具体纤维结构仍需在 Normal 或属性图中表达。不要把这个遮罩误当成 T23 丝织物高级遮罩。
5. **保留方向、UV 尺度和绘制出处。** 原始裁片是角色 atlas 的一小部分，带有该位置的褶皱和材质分区，不是可直接重复铺满任意模型的无缝素材。复用时优先据其结构重新制作原创 tileable 图，再在 Fabric Lab 中逐项开关验证。

这些建议来自纹理证据与既有消费者语义的组合；光照/相机/BRDF 对照才能进一步确认各层对最终渲染的实际贡献。

## 复查与报告

- [Unity UV/实际绑定报告](../../Tests~/ZMD_viewer/UnityProject/TestResults/HoZmdTextureResearch/SourceUvs/20261124-125104/source-uv-bindings.json)
- [最终裁片提取报告](../../Tests~/HoZmdTextureResearch/ReferenceCrops/reference-crops-20261124-final/extraction-report.json)
- [四片完整统计](../../Tests~/HoZmdTextureResearch/LocalReports/reference-crops-20261124-final-analysis.json)
- 工具：[extract_reference_crops.py](../Tools~/extract_reference_crops.py)、[analyze_reference_crops.py](../Tools~/analyze_reference_crops.py)

本次统计重新核对了 38 个来源文件的 hash，逐图验证 crop 与其 source PNG 矩形像素相同，并在分析结束后复核全部 crop PNG 和 metadata 未变化。输入不被滤波覆盖；所有滤波结果只用于内存中的统计。输出位于 UPM 根目录之外的 `HoShader/Tests~/HoZmdTextureResearch/{ReferenceCrops,LocalReports}`；Git 忽略本身不代表 Unity 忽略，所以不再向包根的 `derived_assets` 或 `local_reports` 写私有资产。

| 证据文件 | SHA256 |
|---|---|
| `source-uv-bindings.json` | `13639f9ed0146a2ee2c2376ca3e53ddc932e9d1bc61422c1f66ca8bede533be9` |
| `reference-crops-20261124-final/extraction-report.json` | `3d4488b91846a8024a69949773f2e92d26c08e9e83c21560109f6899a6035a34` |
| `reference-crops-20261124-final-analysis.json` | `6c4d5e397bc581f523df322e56508ff72d93d712d4c095b80e45a68816089e4e` |

复现时使用新的输出目录，保留已有证据：

```powershell
python HoZmdTextureResearch/Tools~/extract_reference_crops.py --bindings Tests~/ZMD_viewer/UnityProject/TestResults/HoZmdTextureResearch/SourceUvs/20261124-125104/source-uv-bindings.json --output Tests~/HoZmdTextureResearch/ReferenceCrops/new-run
python HoZmdTextureResearch/Tools~/analyze_reference_crops.py --input Tests~/HoZmdTextureResearch/ReferenceCrops/new-run --output Tests~/HoZmdTextureResearch/LocalReports/new-run-analysis.json
```

四片原图及其派生检查图仍为私有研究参考，不作为可再分发资产，也不因分析或裁切改变来源许可。
