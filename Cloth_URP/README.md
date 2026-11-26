# HoShader Cloth URP

专职角色布料、丝绸和服装配件材质。UPM：`com.hoshader.cloth-urp`；Shader：`Ho/Cloth/URP/Cloth`。

材质面板使用未经修改的 LWGUI 1.x（当前固定验证基线为 1.41.0）。通过 Package Manager 的 Git URL 安装 `file:D:/Unity_Fork/HoShader/LWGUI`；工程只需安装一份。未安装或版本不在 `[1.41.0,2.0.0)` 时，回退到 Unity 原生平铺属性，材质状态校验继续工作。有 ST 的贴图保留原生纹理与 ST 控件；无 ST 的贴图可使用 LWGUI 的 Tex 同行附属参数。


首版已完成 Unity 6000.3.15f1 / HoURP 17.3 的隔离编译及代表性 GPU、Inspector 验证；BREAK_URP 材质迁移尚未执行。

保留常驻 PBR／法线、独立 AO、真实逐灯 GGX、可选丝向高光、服装辅助、描边、Tension 与必要 Ho 数据通道。Inspector 按 HoShader 联合契约使用HoShader 维护的 LWGUI（界面暂保持上游默认） 1.x；分组顺序、显示条件与提示直接声明于 ShaderLab，未安装 LWGUI 时使用原生平铺回退。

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
