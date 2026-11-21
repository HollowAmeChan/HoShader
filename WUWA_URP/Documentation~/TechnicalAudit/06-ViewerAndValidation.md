# 06 Viewer And Validation

技术 ID：`PIPE-WUWA-VIEWER`。唯一 Unity 工程是 `Tests~/WUWA_URP/UnityProject`，目标 Unity 6000.3.15f1、URP 17.3.0、D3D11；不构建独立 Player。

当前验证包括：第 0 项为 `Full recovered` 且 11 个诊断项仍可切换；7 个 native CB 恢复；Viewer disable/enable 后重新上传数组；21 条动作、Stand1 时间线和 Body 诊断；7 组 HDR intermediate 输出无 NaN/Inf；fullbody/closeup static mesh batch import 成功。P0 harness `WuwaNativeRenderCheck.RunBoth` 以捕获姿态/相机输出 fullbody 和 closeup 各 7 组 1920×1080 线性 `RGBAFloat` EXR/PNG，并为每张输出写入 `.linear.json` 的通道范围、均值、原始 readback SHA256；入口结果写入 `D:\\WUWA_unpack\\work\\viewer-validation\\p0-capture-comparison.json`。这些线性输出是 Unity candidate evidence，不能替代当前缺失的 native float MRT。

Viewer 构建后默认保存 WWMI fullbody 捕获姿态。`WuwaCapturedPoseBinding` 清空 `rootBone/bones` 并将 `Suoming_Body` 变换锁为单位变换，`WuwaViewerController` 在该状态下禁用 Animator，绑定组件还会在 `LateUpdate` 重新断开遗留的 FBX X=-90° 根基。`Restore Animated Canonical Reference` 会恢复原 mesh、骨骼、rootBone 和动画旋转，重新进入动作预览路径。姿态证据由 `WuwaPoseBasisCheck.Run` 写入 `pose-basis-check.txt`，其中必须包含静态单位变换、rootBone 为空和 rigid comparison 通过项。

下一验收命令由 Unity 菜单执行：`HoShader/WUWA/Update Native Materials`、`Import WWMI Captured Poses`、`Render P0 Capture Comparisons`。每次报告要保留 scene、shader、资源版本、相机、姿态和输出路径；截图只作 V 证据，不能代替 A/P。closeup 当前只作为 geometry/camera reference，直到匹配的 consumer shader code 补齐。
