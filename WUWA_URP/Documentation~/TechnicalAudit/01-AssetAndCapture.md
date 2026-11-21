# 01 Asset And Capture

技术 ID：`GEOM-WUWA-CAPTURE`。来源为 WWMI D3D11 FrameAnalysis；原始目录在 `D:\WUWA_unpack\captures\unknown\20261120-character-preview\raw`。

已固定：锁暝 fullbody draw `[134,133,129,136,137,128,127]`、closeup draw `[27,26,22,29,30,21,19]`；主材质 77,701 顶点、7 submesh、4 UV、颜色、切线、骨骼流。Material CB 为 6 个 b4 + Eye b5，padding 后由 `WuwaNativeCapture` 上传 192/64/64 数组。

`WuwaCapturedPoseImport.cs` 按每个 draw 的 VB0–VB4、VS cb4、可用 VB6 变形流和 IB 烘焙静态 mesh。VB0 已经是 component-local UE 坐标，因此不再把 native world/camera 的 cb2 Rz92 旋转应用到网格，随后只应用 `A=(-x,z,y)` 转为 Unity component-local。相机使用捕获的 position/forward/up/FOV，而非 Viewer 猜测 LookAt。

静态抓帧 mesh 通过 `WuwaCapturedPoseBinding` 绑定到 SMR 时会清空 `rootBone/bones` 并使用单位变换；否则 FBX 的 `Suoming_Body` X=-90° 会再次作用到已烘焙的 Y-up 网格。恢复 canonical 动画时完整还原原始 mesh、骨骼和节点变换。

当前状态：S/R/P validated；A 只覆盖已验证的 stream layout；I 通过菜单和生成 asset；P0 已用两份静态 pose 接入固定相机渲染。运行合同见 `D:\\WUWA_unpack\\work\\viewer-validation\\p0-capture-comparison.json`，draw197 资源快照清单见 `p0-reference-manifest.json`。manifest 分别记录 fullbody consumer `1bf99472af1427ba/5da634325e406e1a` 和 closeup consumer `f6743d3285320348/f2325ad189ffb800`；closeup 材质 draw 的 `o1/o2/o3/o6` 快照已存在，但 draw197 MRT 输入仍稀疏。两种姿态都已生成 native draw-order accumulated P1 诊断输出；由于主要参考是 JPEG，V/A 数值状态仍为 `approximate-only`。
