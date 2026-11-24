# 06 Fabric Lab：查看、制作与验证

更新：2026-11-24，研究包 0.1.0。独立 Shader、静态 Sample、首批参考裁片和可复用绘制输入已落地。这里把使用入口与已实际执行的检查放在一起；原图的具体通道发现见 [05](05-ReferenceFindings.md)。

干净纹样更新：下文的三套旧 smoothness detail 保留为研究记录，包含拼接条带，不作为当前绘制母版。当前使用入口与本轮复验见 [08 干净纹样母版](08-CleanPatternMasters.md)。本页原有 21 项报告对应更新前素材，不能代替新纹理的验证。

![Fabric Lab 四组材质预览](Images/FabricLab.png)

上图只使用程序化原创平纹图、自制弯曲网格和 Unity 球体。它为了读清各组分而放大了纱线起伏，是材质实验场景，不是原角色截图或原游戏画面对照。

## 安装与打开

1. 在 Unity 6000.3 / URP 17.3 项目中，通过 Package Manager 的 Add package from disk 选择包根 package.json。
2. 从包的 Samples 导入 Fabric Lab。
3. 打开导入目录中的 Scenes/FabricLab.unity。常见路径为 Assets/Samples/HoShader ZMD Texture Research/0.1.0/Fabric Lab/Scenes/FabricLab.unity。
4. 宿主项目需要已设置 URP pipeline asset。选中 Materials 下的材质，在 Inspector 中调整参数；运行效果不依赖 ZMD URP、Viewer 或游戏资产。

四列为 Base Color、Normal + analytic weave、Generic dry silk、masked Clear Coat。它们是便于观察的预设，列之间不保证只有一个参数变化；归因使用下面的受控 GPU 检查，而不是仅看四列明暗。

Silk Model 可切换 Generic GGX 与 Source Dry Silk Study。后者只研究原丝光双轴 NDF 结构，使用标准 normalize(L+V) 近似源半向量，未恢复原 CP、相机修正、ramp、天气或反射环境。Source Study View Opacity=1 且 Falloff=1 会让双轴等宽；观察各向异性时可先设 Opacity=0.5。

## 素材入口

| 类别 | 位置 | 如何使用 |
|---|---|---|
| 包内原创程序化纹理 | Samples~/FabricLab/Textures | Base/Normal/Properties 可直接用于本研究 Shader；可在授权的自有模型上继续制作 |
| 原值参考裁片 | 仓库根 Tests~/HoZmdTextureResearch/ReferenceCrops/reference-crops-20261124-final | D/N/P/Coat 同 UV 区域及通道表；保留原值、来源与坐标，原样裁片不保证无缝 |
| 私有干净纹样 | 仓库根 Tests~/HoZmdTextureResearch/PrivateDerivatives/CleanPatterns-20261124 | 网格/蜂窝的规则重建 Mask、16 位细节与平铺预览；使用见 [08](08-CleanPatternMasters.md) |
| 旧处理后参考存档 | 仓库根 Tests~/HoZmdTextureResearch/PrivateDerivatives/weave-studies-20261124 | 三套 128×128 旧 detail；保留噪点和周期条带，供对照研究 |

### 原创平纹素材

make_woven_swatch.py 2.0 生成 32 纱线/UV 的规则纱线轮廓与交织起伏。它只计算一个两纱线周期，再逐字节复制到整张图，去掉旧版随机颗粒和细纤维谐波。Base 保留低对比染色变化；Normal 从同一高度场的周期中央差分生成，起伏强度从 7 降为 3；Properties 负责属性调制。新增 Woven_WeaveMask.png 为无染色、无光照的中性线性遮罩。

| Properties 通道 | Shader 解释 |
|---|---|
| R | 粗糙度乘数：roughness = clamp(BaseRoughness × R, 0.04, 1) |
| G | 各向异性权重：anisotropy = clamp(ScalarAnisotropy × G, -0.85, 0.85) |
| B | 只乘环境项的 AO |
| A | 丝光瓣强度乘数 |

这是一份新布局，不能把原游戏 P 图直接拖入此槽：原 Cloth P.A 是 smoothness，P.R 是 metallic。需要从原数据实验时先显式转换，不能靠槽位名称猜测。

Base 为 sRGB；Normal、Properties、CoatMask 和 WeaveMask 为线性 Default 纹理，研究素材采用 Uncompressed 导入，避免压缩块伪影。Shader 直接读取 Normal.RG 并重建正 Z，因此不要让 Unity NormalMap 导入器再重排数据。PNG 向下行与 Unity 正 V 的方向已用白顶行/黑底行正对照确认，生成器继续沿用该契约。输出尺寸变化时还补偿中央差分幅度，避免 1K 图比 512 图的法线强度减半。

analytic weave 的相位为 uv×scale；幅度乘 1−smoothstep(0.25,0.5,max(fwidth(uv×scale)))。高度与梯度一起渐隐，防止超过像素采样频率的程序化 sin 绕过纹理 mip。此措施不等于所有相机运动与平台上的无闪烁保证。

### 三套旧私有 smoothness detail（研究存档）

已经从确认的 P.A 制作 Seraph_Grid_01、Seraph_Grid_02、Yvonne_Cellular_02。步骤为 sigma=3 高斯低频剥离、X/Y 的 sin² 半块移位交叠、零均值与 0.5 中心归一化。原始裁片不改写，处理后单独保存侧车与 hash。

这些图是光滑度细节绘制输入，**不是高度、法线或绝对粗糙度**。可以在自己的纹理制作中使用：

    smoothness = saturate(baseSmoothness + strength × (D − 0.5) × 2)
    roughness = 1 − smoothness

建议先从较小 strength 开始，只调属性层，再决定是否需要另画更弱的细法线。不要把图直接塞入高度槽，也不要把 16 位处理存储误称为新增了源贴图细节。

本机入口：

- [Seraph 网格绘制图](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/weave-studies-20261124/Seraph_Grid_01/SmoothnessDetail_linear16.png)
- [Yvonne 蜂窝绘制图](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/weave-studies-20261124/Yvonne_Cellular_02/SmoothnessDetail_linear16.png)
- [完整派生物报告](../../Tests~/HoZmdTextureResearch/PrivateDerivatives/weave-studies-20261124/weave-studies-report.json)

平铺预览没有明显硬断边，但仍保留来源及交叠处理产生的周期条带调制。它们适合作为进一步绘制、重建与属性调制的起点；要用于自有资产的公开分发，应另行重绘或程序化重建具有明确来源权利的素材。

## 可重复执行的工作流

从 HoShader 仓库根执行。开发宿主仅含 URP、研究包和 Unity 模块，不复制角色工程：

~~~powershell
& .\HoZmdTextureResearch\Tools~\Initialize-FabricLab.ps1
& .\HoZmdTextureResearch\Tools~\FabricLab.ps1 -Action Build
python HoZmdTextureResearch/Tools~/export_fabric_sample.py
& .\HoZmdTextureResearch\Tools~\FabricLab.ps1 -Action ImportSample
python HoZmdTextureResearch/Tools~/verify_package.py
~~~

Build 写入独立宿主的 Assets/HoZmdFabricLabStaging，并在该专用宿主配置 feature-free URP；不修改普通消费项目的渲染设置。export_fabric_sample.py 只导出程序化场景相关资产，重映射 GUID，使 staging 与导入 Sample 可以共存。

ImportSample 调用 Package Manager 的公开 Sample.Import，再重新打开**实际导入的**场景进行 GPU 检查。Validate 可单独验证已保存的 staging 场景。工具不会关闭或抢占正在使用同一宿主的 Unity 进程；每次输出目录有时间戳，显式给定已存在目录会被拒绝。

原角色来源另用既有 Viewer：

~~~powershell
& .\HoZmdTextureResearch\Tools~\FabricLab.ps1 -Action SourceUvs
~~~

该入口只读导出 UV、Renderer/Material 关联和纹理身份。随后使用 05 中的 extractor/analyzer 命令。私有裁片与报告必须在 UPM 外的 Tests~/HoZmdTextureResearch，不能仅依靠 .gitignore 阻止 Unity 扫描包内游戏资产。

## 重跑私有绘制图检查

先用 make_private_weave_studies.py 生成处理后的绘制输入，再用 prepare_private_gpu_inputs.py 制作显式粗糙度预览图。保留已有目录，使用新的输出名：

~~~powershell
python HoZmdTextureResearch/Tools~/prepare_private_gpu_inputs.py --studies Tests~/HoZmdTextureResearch/PrivateDerivatives/weave-studies-20261124 --output Tests~/HoZmdTextureResearch/PrivateDerivatives/private-gpu-new
$env:HOZMD_PRIVATE_PROPERTIES = (Resolve-Path Tests~/HoZmdTextureResearch/PrivateDerivatives/private-gpu-new).Path
& .\HoZmdTextureResearch\Tools~\FabricLab.ps1 -Action ImportSample
Remove-Item Env:HOZMD_PRIVATE_PROPERTIES
~~~

验证器会在常规检查之外增加三套图的近、远各一项粗糙度 A/B。没有设置该环境变量时只执行包内原创样例的 15 项检查；含私有素材的本机交付报告为 21 项。私有预览图与原始绘制图都不会写入 Sample。

## 实际验证结果

环境为 Unity 6000.3.15f1、URP 17.3.0、RTX 4060、D3D11；最终独立宿主与 Sample 导入验证未传 -force-d3d11，实际 API 从 SystemInfo 读回。最小宿主没有 ZMD URP/Viewer 包，GPU 验证还临时使用零 Renderer Feature 的 URP renderer。

最终检查共 **21 项通过**，Shader 编译错误=0，所有捕获的 float 分量中 NaN/Inf=0：

| 检查 | 实际范围 |
|---|---|
| UPM/资产 | 原生 Sample.Import、导入场景重开、包内 46 处 GUID 引用闭合 |
| 纹理与框架 | PNG 正 V 契约、Shader 可用、无外部 Renderer Feature |
| 常规分量 | Normal、analytic weave、Properties 的独立 A/B |
| 丝光 | Generic、Source NDF 以及各向异性轴交换的画面差异 |
| 涂层 | Coat 开关与 mask/全覆盖对照 |
| 采样 | 近景、远景、斜视角、旋转光；亚像素 analytic weave 高度确实衰减为平面 |
| 私有图应用 | 三套 detail 先转 R 粗糙度输入，分别做近、远与统一粗糙度的 A/B |

私有 GPU 预览的映射为 R=1−saturate(0.5+0.15×(D−0.5)×2)，G=B=A=1；16 位绘制图为了该测试转成 RGBA8，并在测试中生成 mip。它只证明这些属性输入被研究 Shader 正确消费且在所测距离产生变化，不证明原始 authored mip 或原游戏 BRDF 画面。

三套周期化绘制图的接缝平均一阶差分/内部平均比值上限为 1.30、1.61、1.56，均低于预定 2.25；RMS 比值也低于 2.5。生成器另外检查 512/1024 平纹接缝、确定性编码与数据通道。上述空间采样与静态图检查不能代替全平台、全时相机运动的时域稳定性验收。

完整本机报告：

- [原生导入与 21 项 GPU 检查](../../Tests~/HoZmdTextureResearch/LocalReports/Delivery-20261124/gpu-validation.json)
- [原生导入记录](../../Tests~/HoZmdTextureResearch/LocalReports/Delivery-20261124/sample-import.txt)
- [四片原始通道分析](../../Tests~/HoZmdTextureResearch/LocalReports/reference-crops-20261124-final-analysis.json)
- [公开验证摘要](Validation/20261124-summary.json)

已保留最初的 PackageInfo 重名编译错误、batch 未命名场景错误、相机镜像及 Sample 路径分隔符问题的失败日志；最终报告来自修复后的实际重新导入，不改旧日志或预期数值来消除失败。

女管理员补样的两块 D/N/P 与 RGB 法线绘制参考见[07](07-EndministratorWovenNormal.md)。它们另有资源/像素证明；上述 21 项 GPU 报告的私有测试仅针对三套 smoothness detail，不把新法线笔刷的字节等式冒称为新 GPU 验收。

## 当前实现边界

Shader 是 opaque Forward 材质研究，未承诺额外灯、ShadowCaster/DepthNormals、透明丝袜、雨雪生产者、源 RD/RS、完整环境反射或原游戏整景等价。它把可控表面信号拆出来用于自己的材质体系；原程序函数核对、纹理语义、实际 GPU 消费和游戏同帧匹配是不同层次。

后续可以按新的衣料类型继续扩样，而无需改变这批来源和结果。首批交付的来源、原样参考、处理后私有绘制图与原创可分发程序化图保持各自身份，不合并成一个“复刻完成百分比”。
