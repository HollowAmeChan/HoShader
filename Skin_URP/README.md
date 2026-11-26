# HoShader Skin URP

`com.hoshader.skin-urp-stylized` · Unity 6.3 · URP 17.3.0

在 Unity 的 Package Manager 选择 **Install package from disk**，打开本目录的 `package.json`。身体和脸部使用 **Ho/Skin/URP/Stylized**，眼睛、眼周裁切和透明叠层使用 **Ho/Skin/URP/Eye**。标准 URP 可使用皮肤、脸部 SDF、倒壳描边和 Eye。Ho 专用能力在对应 Renderer Feature 发布数据后生效。

安装本仓 `LWGUI` 包（保留 `com.jasonma.lwgui` 1.41.0 身份，兼容 1.x）后，材质 Inspector 直接使用上游 LWGUI 的分组、搜索、贴图和菜单。未安装兼容版本时使用 Unity 原生材质字段；两种入口都保留相同的材质同步规则。需要 UV 平铺与偏移的贴图保留原生纹理框与 ST。脚本赋值后调用 `SkinMaterialUtility.SyncMaterial` 或 `EyeMaterialUtility.SyncMaterial`，入口位于常驻的 `HoShader.SkinStylizedURP.Editor` 程序集。

- [贴图制作与材质用法](Documentation~/TextureAuthoring.md)
- [材质与 Pass 契约](Documentation~/MaterialContract.json)
- [编译 benchmark](Tests~/README.md)

LWGUI is maintained in this repository: [fork, local installation and release packages](../LWGUI/FORK.md).

环境照明与直接高光均有默认启用的组分开关。关闭环境照明时停止材质 SH 漫反射、探头反射及阴影中的环境补偿；关闭高光只停止直接 GGX，保留表面 F0 和 IBL 定义。开关不修改原强度，也不增加 keyword。渲染器 RTGI 另行控制。Skin 与 Eye 的主灯和附加灯接收 Cookie，并使用位置感知的阴影渐隐与 Probe Occlusion。
