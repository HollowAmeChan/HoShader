# HoShader Cloth URP

附加光沿用 `_AdditionalLightIntensity`。调低 `_AdditionalLightSaturation` 可减少灯色染色。`_AdditionalLightSpecular` 同时缩放附加灯的 GGX 和丝绸高光。两者默认均为 1。`_AdditionalLightLimit` 默认 0，设为正值时限制附加光总贡献的最大 RGB 分量。主光和环境反射保持独立。

专职角色布料、丝绸和服装配件材质。UPM：`com.hoshader.cloth-urp`；Shader：`Ho/Cloth/URP/Cloth`。

材质面板使用本仓 HoShader LWGUI 1.x fork（最低 1.41.6），支持中英切换、默认关闭的分级折叠和组分复制。通过 Package Manager 的 **Add package from disk** 选择 `LWGUI/package.json`；未安装兼容版本时使用 Unity 原生平铺属性，材质状态校验继续工作。

保留常驻 PBR／法线、独立 AO、三段阴影、逐灯 GGX、可选丝向高光、环境照明、服装辅助、描边、Tension 与必要 Ho 数据通道。公共数学与接收函数位于包内 `ShaderLibrary/`，由仓库同步器维护；各专职 UPM 仍可独立安装。

公共约定与迁移路线见仓库的 `docs/material-platform/`。UPM 包只依赖 URP；Ho 功能需要工程提供相应生产者，无生产者时使用标准路径或中性回退。头发使用 Hair_URP，皮肤与眼部使用 Skin_URP，环境物件使用 Environment_URP。

本包不读取魔改 lilToon 源目录。派生／参考来源见第三方声明。

- [输入、Pass、透明与迁移合同](Documentation~/MaterialContract.md)
- [机器可读参数登记](Documentation~/MaterialContract.json)
- [物体描边、GD 与 Stencil 兼容](Documentation~/OutlineCompatibility.md)
- [验证范围和实际结果](Documentation~/Validation.md)
- [可复现的隔离检查](Tests~/README.md)

LWGUI is maintained in this repository: [fork, local installation and release packages](../LWGUI/FORK.md).

阴影响应使用包内 HoThreeBandShadow.hlsl 契约副本，共 28 项运行时输入。_ShadowAOInfluence 只影响阴影等级，原生 AO 输入和额外压暗保持独立。第二、三阶颜色 Alpha 是层强度；颜色贴图 Alpha 在底色与贴图颜色间混合。移除颜色 LUT、SDF/平面遮罩、柔化遮罩与采样 LOD，不新增材质关键词。顶点附加光模式在三阶开启时逐光重算，关闭时保留原生顶点照明。

MatCap 提供独立 UV0/ST 的 R 遮罩，默认为白；黑色关闭贡献，Add 与 Multiply 均保持原始输入颜色。普通及 Ho 描边支持材质或 MaterialPropertyBlock 的运行时开关与宽度动画；描边颜色参与 URP 场景雾。
