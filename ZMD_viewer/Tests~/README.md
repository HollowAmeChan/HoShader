# 本地查看器验证

唯一原工程：`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。
使用 Unity `6000.3.15f1` 与工程保存的 D3D11。
工程位于两个 UPM 根之外；不要在此目录重建工程或另建副本。

本目录维护 `Editor` / `Runtime` 可复用测试源码及离线姿态清单生成器；
`Tools~/Viewer.ps1` 将其同步到唯一工程后执行。
游戏资源、派生动作、MC1 SDK、捕获、Player 和报告均在本地忽略目录，
不随 UPM 分发；Unity 加载包时跳过 `Tests~`。

当前证据、复现 CLI 与未执行项见 [Validation](../Documentation~/Validation.md)。
历史 Shader 研究 fixtures 留在仓库 `Tests~/ZMD_URP`，不是另一份工程。
验证通过 CLI/API 串行执行；不接管桌面，不操作游戏。

## 蒙皮对照

同步本目录的 Editor 源码后，在唯一工程中执行
`HoShader.ZMD.Viewer.Tests.Editor.EndfieldRigCompare.RunBatch`。传入
`--rig-reference Assets/Reference.fbx --rig-candidate Assets/Candidate.prefab --rig-clip Assets/Probe.anim`。
如果 FBX 导入多包了一层，另传 `--rig-reference-root` 或
`--rig-candidate-root`，值为从资产根到动画根的相对 Transform 路径。

比较器要求两边的 Transform 路径、蒙皮网格顶点顺序和索引布局一致，
用同一条 Transform 动画在静止姿态和五个时刻比较根节点空间中的矩阵和烘焙顶点。
结果写入 `TestResults/RigDiagnostics/instance-compare.txt`，不一致返回退出码 1。
该检查覆盖直接采样的骨骼与顶点变形，Animator 状态机、材质和最终图像需要单独验证。

执行同一类的 `RunSelfCheck` 可使用程序生成的三角形验证工具本身。Unity 6000.3.15f1
已验证三种情形：有外层旋转和平移的正确蒙皮通过，错误骨骼权重和缺失路径被拒绝。
输出见本地的 `TestResults/RigDiagnostics/rig-compare-self-check.txt`。

## 预览相机

以 `HoShader.ZMD.Viewer.Tests.Editor.EndfieldPreviewCameraChecks.RunBatch` 验证普通相机保存的
位置、朝向和视野角在启动及重置后保留，检查切入环绕时的视线，以及预览适配器的姿态和固定宽高比恢复。
检查使用临时相机对象，结果写入 `TestResults/RigDiagnostics/preview-camera-check.txt`。

## 抓帧材质姿态

从仓库根执行 `python -B "ZMD_viewer/Tests~/prepare_captured_material_pose.py" --unpack-root D:/ZMD_unpack`。
生成的 `TestResults/CapturedMaterialPose/pose.json` 按抓帧校验原顶点、索引、蒙皮权重、相机和骨骼矩阵，
并标明没有匹配的网格。游戏抓帧和生成清单保留在本机。

同步 Editor 测试脚本后，将 `ENDFIELD_CAPTURED_MATERIAL_POSES` 指向该清单，
在唯一原工程以 D3D11 执行
`HoShader.ZMD.Viewer.Tests.Editor.EndfieldCapturedMaterialPoseChecks.RunBatch`。
检查使用抓帧相机和内存中的冻结头发网格，对比保存姿态与抓帧头发姿态的 HDR 输出。
其它部件使用保存姿态。检查结果与预览 PNG 写入 `TestResults/CapturedMaterialPose`。

`RunMatchedMeshesBatch` 同时冻结清单里的所有已匹配网格，并在对照的两张图里隐藏其余网格。
伊冯可用 `--yvonne-source-meshes` 指定包含两件 10 月衣料的本地合并源清单，
配合 `--output` 写入独立的验证清单。
