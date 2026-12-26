# Commercial 皮肤资源验证

[材质契约](../../../Skin_URP_Commercial/Documentation~/index.md) · [验证入口](../../../Skin_URP_Commercial/Tests~/ThreeBandNativeLifecycleChecks.cs)

## Native 资源生命周期回归

将 `Tests~/ThreeBandNativeLifecycleChecks.cs` 复制到独立 `D:/Temp/` Unity 宿主的 `Assets/Editor`，设置 `HO_SKIN_NATIVE_LIFECYCLE_REPORT` 为不存在的外部 JSON 文件，运行 `ThreeBandNativeLifecycleChecks.Run`。宿主需安装本包与其正常 URP 依赖，不需要 LWGUI。

该检查先以 ThreeBand 模式和空原生纹理槽保存材质，确认校验不创建曲线或 LUT；切到 Native 后确认正常初始化，再切回 ThreeBand，检查材质 GUID、所有子资产 localID、曲线内容、LUT 像素和纹理引用均保留。只删除测试自行创建的随机私有目录；拒绝在生产工程运行。
