# 01 Asset And Capture

技术 ID：`GEOM-WUWA-CAPTURE`。来源为 WWMI D3D11 FrameAnalysis；原始目录在 `D:\WUWA_unpack\captures\unknown\20261120-character-preview\raw`。

已固定：锁暝 fullbody draw `[134,133,129,136,137,128,127]`、closeup draw `[27,26,22,29,30,21,19]`；主材质 77,701 顶点、7 submesh、4 UV、颜色、切线、骨骼流。Material CB 为 6 个 b4 + Eye b5，padding 后由 `WuwaNativeCapture` 上传 192/64/64 数组。

`WuwaCapturedPoseImport.cs` 按每个 draw 的 VB0–VB4、VS cb4、可用 VB6 变形流和 IB 烘焙 component-local 静态 mesh；Rz92 使用 `R^T` 逆变换，随后应用 `A=(-x,z,y)`。相机使用捕获的 position/forward/up/FOV，而非 Viewer 猜测 LookAt。

当前状态：S/R/P validated；A 只覆盖已验证的 stream layout；I 通过菜单和生成 asset；V 需把两份静态 pose 接入 MRT 对照实验。下一实验是固定 fullbody camera 导出每个 surface writer 的原生中间图。
