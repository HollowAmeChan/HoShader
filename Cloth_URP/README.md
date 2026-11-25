# HoShader Cloth URP

专职角色布料、丝绸和服装配件材质。UPM：`com.hoshader.cloth-urp`；Shader：`HoShader/Cloth URP`。

首版已完成 Unity 6000.3.15f1 / HoURP 17.3 的隔离编译及代表性 GPU、Inspector 验证；BREAK_URP 材质迁移尚未执行。

保留常驻 PBR／法线、独立 AO、真实逐灯 GGX、可选丝向高光、服装辅助、描边、Tension 与必要 Ho 数据通道。独立实现 Inspector，按 HoShader 仓库的联合契约对齐简中／英文术语、分组顺序和编辑行为；不依赖其它材质包或共享 GUI 程序集。

公共约定与迁移路线见仓库的 `docs/material-platform/`。UPM 包只依赖 URP；Ho 功能需要工程提供相应生产者，无生产者时使用标准路径或中性回退。头发使用 Hair_URP，皮肤与眼部使用 Skin_URP，环境物件使用 Environment_URP。

本包不读取魔改 lilToon 源目录。派生／参考来源见第三方声明。

- [输入、Pass、透明与迁移合同](Documentation~/MaterialContract.md)
- [机器可读参数登记](Documentation~/MaterialContract.json)
- [物体描边、GD 与 Stencil 兼容](Documentation~/OutlineCompatibility.md)
- [验证范围和实际结果](Documentation~/Validation.md)
- [可复现的隔离检查](Tests~/README.md)
