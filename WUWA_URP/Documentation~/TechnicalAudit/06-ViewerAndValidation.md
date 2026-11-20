# 06 Viewer And Validation

技术 ID：`PIPE-WUWA-VIEWER`。唯一 Unity 工程是 `Tests~/WUWA_URP/UnityProject`，目标 Unity 6000.3.15f1、URP 17.3.0、D3D11；不构建独立 Player。

当前验证包括：第 0 项为 `Full recovered` 且 11 个诊断项仍可切换；7 个 native CB 恢复；Viewer disable/enable 后重新上传数组；21 条动作、Stand1 时间线和 Body 诊断；7 组 HDR intermediate 输出无 NaN/Inf；fullbody/closeup static mesh batch import 成功。

下一验收命令由 Unity 菜单执行：`HoShader/WUWA/Update Native Materials`、`Import WWMI Captured Poses`、`WuwaNativeRenderCheck.Run` 对应的批处理入口。每次报告要保留 scene、shader、资源版本、相机、姿态和输出路径；截图只作 V 证据，不能代替 A/P。
