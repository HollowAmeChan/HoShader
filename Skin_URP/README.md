# HoShader Skin URP

Stylized 与 Eye 可分别调整附加光。用 `_AdditionalLightStrength` 控制总强度，用 `_AdditionalLightSaturation` 减少彩灯对肤色或眼白的染色，用 `_AdditionalLightSpecular` 控制附加光高光。三个默认值均为 1。`_AdditionalLightLimit` 默认 0，正值限制附加光总贡献的最大 RGB 分量。主光和环境光保持独立。顶点光合并为漫反射时没有逐灯高光。

`com.hoshader.skin-urp-stylized` · Unity 6.3 · URP 17.3.0

在 Unity 的 Package Manager 选择 **Install package from disk**，打开本目录的 `package.json`。身体和脸部使用 **Ho/Skin/URP/Stylized**，眼睛、眼周裁切和透明叠层使用 **Ho/Skin/URP/Eye**。标准 URP 可使用皮肤、脸部 SDF、倒壳描边和 Eye。Ho 专用能力在对应 Renderer Feature 发布数据后生效。

标准 URP 使用原生主灯和逐灯阴影。支持 Ho 屏幕阴影的 HoURP 中，Skin、不透明或裁切 Eye、合格透明 Eye 及 Capture 自动读取各自的 Renderer Feature 产物。Cast Scope 的 **Main** 接收主光，**Full** 还接收匹配的附加灯。对应产物缺失或身份不匹配时，保留烘焙阴影和中性实时可见度。普通透明 Eye 按实际 Render Queue 区分早、晚阶段。使用自定义 Stencil 的早阶段 Eye 保留原生阴影。

安装本仓 `LWGUI` 包（保留 `com.jasonma.lwgui` 1.41.0 身份，兼容 1.x）后，材质 Inspector 直接使用上游 LWGUI 的分组、搜索、贴图和菜单。未安装兼容版本时使用 Unity 原生材质字段；两种入口都保留相同的材质同步规则。需要 UV 平铺与偏移的贴图保留原生纹理框与 ST。脚本赋值后调用 `SkinMaterialUtility.SyncMaterial` 或 `EyeMaterialUtility.SyncMaterial`，入口位于常驻的 `HoShader.SkinStylizedURP.Editor` 程序集。

编辑器脚本直接修改 Eye 的实际 Render Queue 或 Stencil 后，可调用 `EyeMaterialUtility.SyncScreenShadowSurface` 更新接收阶段关键字，保留已设置的队列、深度写入及混合状态。

- [贴图制作与材质用法](Documentation~/TextureAuthoring.md)
- [材质与 Pass 契约](Documentation~/MaterialContract.json)
- [编译 benchmark](Tests~/README.md)

LWGUI is maintained in this repository: [fork, local installation and release packages](../LWGUI/FORK.md).

环境照明与直接高光均有默认启用的组分开关。关闭环境照明时停止材质 SH 漫反射、探头反射及阴影中的环境补偿；关闭高光只停止直接 GGX，保留表面 F0 和 IBL 定义。开关不修改原强度，也不增加 keyword。渲染器 RTGI 另行控制。Skin 与 Eye 的主灯和附加灯接收 Cookie，并使用位置感知的阴影渐隐与 Probe Occlusion。
