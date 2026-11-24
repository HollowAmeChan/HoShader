# HoShader ZMD Texture Research

独立 UPM：com.hoshader.zmd-texture-research。Unity 6000.3 / URP 17.3.0。

这个包把终末地服装渲染中可迁移的纹理信号和着色机制拆开研究。运行时 Shader 只依赖 URP，不引用 ZMD_URP 或 ZMD_viewer；原角色资源只用于包外的来源和 UV 对照。

## 当前内容

2026-11-24：用户已授权目标推进，包已从文档骨架进入实现阶段。

- 独立 Shader：HoShader/Research/Fabric Lab。可单独控制 Base、切线法线、程序化织纹、Properties 图、丝光模型和局部 Clear Coat。
- 两种丝光模型：Generic GGX 与 Source Dry Silk Study。后者研究原各向异性 NDF 的组织方式，使用标准 normalize(L+V) 近似半向量，不是整段原 PS 或游戏画面的还原。
- 原创程序化素材：512×512 干净平纹 Base Color、Normal、Properties 和中性绘制 Mask。生成器 2.0 不含随机颗粒或纤维噪波，按相同单元重复，带 hash 与逐单元一致性检查。
- Fabric Lab Builder：生成四组布片/球体和材质的 staging 对照场景。静态 Sample 已导出，并通过独立宿主中的原生 UPM 导入与重开渲染检查。
- Surface Palette：新增斜纹、人字纹、肋状针织、缎面浮线四类原创结构，24张干净数据贴图、12个材质和独立 Sample；可分别调整纤维轴与涂层的微法线影响。
- 私有研究结果：Seraph、Yvonne 与女管理员三组共六块 UV 裁片，已建立实际绑定、payload 与 PNG 像素校验链。图像在包外保存，分析见 [首批裁片发现](Documentation~/05-ReferenceFindings.md)。

## 安装与查看

在 Unity Package Manager 选择 Add package from disk，打开本目录的 package.json。从包的 Samples 区导入 Fabric Lab，再打开其 Scenes/FabricLab.unity。Sample 使用自制/程序化素材；原游戏贴图与裁片不随包导入。

本机独立验证宿主为 HoShader/Tests~/HoZmdTextureResearch/UnityProject，只安装研究包、URP 与必要 Unity 模块，不克隆原角色工程。原 Viewer 工程保留给只读来源 UV 导出。

从 HoShader 仓库根目录执行：

~~~powershell
& .\HoZmdTextureResearch\Tools~\Initialize-FabricLab.ps1
& .\HoZmdTextureResearch\Tools~\FabricLab.ps1 -Action Build
& .\HoZmdTextureResearch\Tools~\FabricLab.ps1 -Action Validate
~~~

Build 写入独立宿主的 Assets/HoZmdFabricLabStaging；Validate 输出带时间戳的 GPU 报告与图像。请等相关宿主退出后再运行下一次 Unity 操作。SourceUvs 是另一条只读来源流程，使用原 Viewer，详见 [提取协议](Documentation~/03-SampleExtractionProtocol.md)。

- [研究文档入口](Documentation~/README.md)
- [当前证据台账](Documentation~/04-EvidenceLedger.md)
- [真实裁片发现](Documentation~/05-ReferenceFindings.md)
- [Fabric Lab 使用、素材与验证](Documentation~/06-FabricLabGuideAndValidation.md)
- [女管理员细织纹法线补样](Documentation~/07-EndministratorWovenNormal.md)
- [干净纹样母版与使用方法](Documentation~/08-CleanPatternMasters.md)
- [新表面来源普查](Documentation~/09-SurfaceSourceSurvey.md)
- [法线驱动的人字纹与斜纹母版](Documentation~/10-NormalDrivenWeave.md)
- [Surface Palette 与纤维轴、涂层控制](Documentation~/11-SurfacePaletteAndControls.md)
- [服装区域的实际贴图数值](Documentation~/12-PracticalMaterialValues.md)
- [HoShader ZMD URP](../ZMD_URP/README.md)
- [HoShader ZMD Viewer](../ZMD_viewer/README.md)

干净纹样更新已通过独立宿主原生导入与 23 项 GPU 检查，编译错误和非有限值均为零；素材入口和本轮范围见[干净纹样母版](Documentation~/08-CleanPatternMasters.md)。它们不代表原游戏整景匹配。

Surface Palette 扩展已通过36项原生导入 GPU 检查，已有 Fabric Lab 的23项回归通过；新增来源普查为六材质/17裁片，见[更多表面表现](Documentation~/11-SurfacePaletteAndControls.md)。
