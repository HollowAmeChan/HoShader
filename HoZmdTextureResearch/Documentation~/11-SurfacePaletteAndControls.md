# 11 更多服装表面表现：结构、纤维方向与表层膜

日期：2026-11-24。此前的干净网格、蜂窝与平纹母版见 [08](08-CleanPatternMasters.md)。本轮扩展为四类原创结构、法线驱动的私有斜纹研究，以及更多源材质的通道普查；各自的来源和证据分开记录。

## 新的源参考

[09 源表面普查](09-SurfaceSourceSurvey.md) 检查更多角色的实际材质、纹理绑定和同 UV 通道。[10 法线驱动织纹](10-NormalDrivenWeave.md) 深入女管理员衣料的斜纹/人字微结构。命名、关键词或单通道纹样只能提供候选，具体表面贡献仍需材质消费者与受控渲染支持。

## 新的原创素材与独立预览

从 Package Manager 的 Samples 导入 **Surface Palette**，打开 Scenes/SurfacePalette.unity。其运行时只依赖 URP 与本包 Shader。

![Surface Palette 三组材质与球体预览](Images/SurfacePalette.png)

| 结构 | 几何特点 | 建议先观察 |
|---|---|---|
| Twill | 2/2 交织，跨相邻纱线偏移形成斜向浮长 | 斜纹起伏如何改变受光 |
| Herringbone | 斜纹镜像形成规律的人字结构 | 相反斜面、独立方向层与边界采样 |
| RibKnit | 规则纵向肋条的简化针织表面 | 大小起伏和沿肋方向的光泽 |
| Satin | 长浮线、较弱几何起伏 | 细法线与较集中的方向高光 |

这些是原创几何制作样例，不是对某个源裁片的像素复原。RibKnit 是表面高度近似，没有完整线圈拓扑、孔洞或纤维散射。Satin 展示长浮线与方向光泽的组合，没有声称还原具体丝绸的测量 BRDF。

每类提供 512×512 的 BaseColor、Normal、Mask、Properties、Direction，另有线性16位 Height。单元先生成，再逐字节复用，无随机纤维噪点、折痕包络或烘焙光照。生成器与 manifest 位于 [Tools~/make_surface_palette.py](../Tools~/make_surface_palette.py) 和 [Sample 纹理目录](../Samples~/SurfacePalette/Textures)。

预览的三行分别是微法线、方向丝光、光滑涂层，底部球体用于观察角度响应。这些是展示预设，行间有多个参数变化。组件归因使用下文的独立 A/B。

## 纤维轴与法线分开

新增 Fiber Axis Rotation 和 Direction Map。前者只旋转丝光的切线框架，后者用独立 UV/ST 控制局部方向，不旋转已经绘制的法线纹样。

方向采用无朝向的轴：θ 与 θ+180° 等价。在线性 RG 中保存双角：

~~~hlsl
RG = 0.5 + 0.5 * float2(cos(2 * theta), sin(2 * theta));
theta = 0.5 * atan2(2 * G - 1, 2 * R - 1);
~~~

0° 沿 mesh tangent +U，90° 沿副切线 +V。轴图在材质的切线基底中解释；改变纹理 ST 会重排方向区域，不会自动补偿重新展开或镜像的 UV 朝向，制作时应保持基底一致。

普通有向向量在相反方向之间插值会抵消；双角表示避免将同一根轴的正反方向当成冲突。两根互相垂直的轴在 mip 中仍会抵消，本 Shader 用轴向量长度降低各向异性强度，趋近各向同性，避免强行选择一个方向。它是受控过滤近似，不是完整的微表面分布积分。

Herringbone 的 ±45° 方向图是人为设计的交替表面整理方向。它与经纬纱的轴、几何斜纹线和原游戏 P.G 的带符号各向异性参数是不同概念。Properties.G 继续只负责强度，不被重新解释成角度。

## 涂层的微法线影响

新增 Coat Micro Normal Influence：

- 0：涂层使用几何法线，布底的微法线仍参与底层着色。
- 1：涂层跟随最终法线，与原版研究 Shader 的处理一致。
- 中间值：在两者间插值并归一化。

它用于观察薄膜填平微结构后，高光更连续的趋势。这里没有薄膜干涉、折射路径、体散射或测量膜厚。默认值为1；方向图默认关闭、全局角度默认0，已有材质可沿用原行为。

## 复现与验证入口

从仓库根执行；输出目录放在包外，以免 Unity 将报告当成包资产：

~~~powershell
python HoZmdTextureResearch/Tools~/make_surface_palette.py
$env:HOZMD_SURFACE_OUTPUT = "$PWD/Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/new-build"
New-Item -ItemType Directory -Path $env:HOZMD_SURFACE_OUTPUT
unity run "$PWD/Tests~/HoZmdTextureResearch/UnityProject" --log-file "$env:HOZMD_SURFACE_OUTPUT/unity.log" --no-tail -- -executeMethod HoShader.ZMDTextureResearch.Editor.HoZmdSurfacePalette.BuildAndValidate
python HoZmdTextureResearch/Tools~/export_fabric_sample.py --sample SurfacePalette
$env:HOZMD_SURFACE_OUTPUT = "$PWD/Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/new-import"
New-Item -ItemType Directory -Path $env:HOZMD_SURFACE_OUTPUT
unity run "$PWD/Tests~/HoZmdTextureResearch/UnityProject" --log-file "$env:HOZMD_SURFACE_OUTPUT/unity.log" --no-tail -- -executeMethod HoShader.ZMDTextureResearch.Editor.HoZmdSurfacePalette.ImportAndValidateSample
Remove-Item Env:HOZMD_SURFACE_OUTPUT
~~~

静态 Sample 导出时重映射 GUID，Height 和绘制 Mask 仍作为素材保留。原游戏裁片和私有重建图不会写入 Sample。已有 Fabric Lab 的组件检查也需在本轮 Shader 修改后回归验证。

需要复验六张私有 RGB normal 时，在运行前将 HOZMD_PRIVATE_NORMAL_STUDIES 指向包外 PrivateDerivatives/NormalWeaveStudies-20261124。验证器先按 RGBNormalRenderInputs.json 校验 SHA 与尺寸，再运行每张近/远法线 A/B；不修改或导入这些私有图。

## 本轮实际结果

Unity 6000.3.15f1、URP 17.3.0、RTX 4060、自然选择的 Direct3D11。Surface Palette 原生 Sample.Import 后 **36项通过**：24项常规/方向/涂层检查，加六张私有法线的近远各一项。已有 Fabric Lab 原生导入后 **23项回归通过**。两份报告的 Shader 错误和 NaN/Inf 都为0。

轴向检查实际对照了0°/90°、0°/180°、负各向异性与90°换轴、方向图独立 offset、正负45°轴在粗 mip 中的抵消；涂层检查对照跟随/不跟随微法线，并确认关闭涂层时该控制不影响底层。四类素材分别运行 Normal、Properties 与 Silk 的独立开关 A/B。Properties 的本轮 A/B 是整张图的组合变化，没有逐通道量化 G/A 的单独贡献。

Sample 的42个非meta文件与实际导入文件逐字节一致，41条 provenance hash 一致；24张数据图的导入设置核验通过，4张 Height 保持16位 PNG。材质的60个纹理绑定和 Sample 的122处 GUID 引用均闭合。整包两份 Sample 共168处引用闭合。

首轮原生导入在收尾恢复空场景时抛出异常；已收紧“存在已加载且有唯一活动场景”的恢复条件，失败日志保留，最终报告来自修复后的重新导入。报告边界是所测 URP 材质的独立响应，未宣称原游戏整景或运动稳定性等价。

- [公开验证摘要](Validation/20261124-surface-studies-summary.json)
- [新 Sample 原生导入和36项 GPU 报告](../../Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/NativeSurfaceGPU-Final/gpu-validation.json)
- [已有 Sample 的23项回归](../../Tests~/HoZmdTextureResearch/LocalReports/SurfaceStudies-20261124/LegacyFabricGPU-Final/gpu-validation.json)
