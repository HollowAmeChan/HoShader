# HoShader Endfield URP

终末地角色材质复刻 UPM 包，目标为 Unity 6000.3 / URP 17.3.0。以女管理员的真实模型、贴图和原动作进行本机验证；包内不包含游戏资产。

## 安装与材质

在 Package Manager 中选择 **Add package from disk**，选本目录的 `package.json`。Shader 为 `HoShader/Endfield/URP/Character`。材质面板沿用 HoShader 的中英切换、分组折叠、分组重置和渲染队列约定。

材质类型包括 Body / Cloth / Face / Hair / Eye / Overlay。基础路径不要求安装任何自定义 Renderer Feature，使用标准 URP 主光、附加光、级联阴影、SH 环境光及反射探针。

- P 图：**R 金属 / G 反射率 / B Shadow-AO / A 光滑度**，粗糙度取 `1-A`。Hair 的 P.R 改为软法线混合。
- N 图按线性 Default 导入并选 `RawRG`，不要让 Unity 的 Normal Map 导入器重排原始 RG/BA 数据。
- HN 图保留 RG 常规法线和 BA 平滑法线；头发具有方向高光。
- RD / RS 是彩色响应图，按 sRGB + Clamp 导入；数据遮罩和 SDF 使用 Linear。
- Face SDF 需要 `EndfieldHeadBasis`，在绑定姿态指定头骨后执行 **Calibrate head axes from character root**。模型应朝根节点 +Z；不同模型请调整轴向。
- Eye 支持材质内视差和 MatCap。Body/Cloth 支持自发光、实时阴影和材质边缘光。

`Debug` 可检查 Base / Normal / Packed / Diffuse / Specular / FaceSDF / AO / External。

## 真实角色预览

预览源代码与所有生成工程均在仓库根的 `Tests~/ZMD_URP`，`~` 目录不会被 Unity 自动扫描。模型、贴图、动画、第三方研究归档、Library、Player 和截图均不提交。

```powershell
# 第一次复制本机资产并创建/验证场景
& .\Tools~\Preview.ps1 -Action Build
# 打开生成工程
& .\Tools~\Preview.ps1 -Action Open
# 在真实 GPU 上运行材质通道/透明/阴影/脸部 SDF 回归
& .\Tools~\Preview.ps1 -Action MaterialChecks
# 构建与运行 Windows 图形自检
& .\Tools~\Preview.ps1 -Action Player
& .\Tools~\Preview.ps1 -Action CheckPlayer
```

默认资产来源是用户提供的 `ENDMINF` 目录，可通过 `-Source` 覆盖。`-Unity` / `-Project` 可指定编辑器和隔离工程路径。不要把本机游戏资产复制到本 UPM 包。

三个预览动作取自提供的 FBX：overview loop、relax special、team idle。制备工具根据真实 FBX take 范围修复原 meta 的片段尾帧，匹配骨路径并验证实际蒙皮顶点运动。预览支持动画切换、暂停、进度拖动、速度、轨道相机及灯光旋转。

## 独立渲染效果

基础包为外部自阴影、屏幕 Rim、发影和线性间接光预留显式关闭的采样接口及 `EndfieldExternalInputs` 生产者 API。它不把其他 Shader 的 Ho 数据纹理直接当成兼容输入。

[FeatureIntegration.md](Documentation~/FeatureIntegration.md) 汇总 HoURP 与 Ho 扩展包已有功能、真实源码入口、OB/GB/SB/AC/capture 契约及需要新增/适配的内容。

## 证据与边界

[Research.md](Documentation~/Research.md) 固定公开参考提交、许可证与贴图语义证据。用户提供的 `.mat` 属于前人复刻配置，存在其他角色残留引用，不能视为原始 HGRP 参数。

本包是独立近似实现，尚无同一帧原游戏捕获与逐像素匹配基准。实时角色预览使用 SH；Lightmap/APV、MotionVectors、Ho 语义 pass 和完整游戏后处理不在当前基础路径中。IK、LookAt 与布料动力学也没有被虚构成已经恢复的原运行时效果。
