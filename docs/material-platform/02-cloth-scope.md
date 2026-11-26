# Cloth_URP

Cloth 持有服装与配件的表面定义和材质响应。金属配件可以使用同一 PBR 输入，头发与皮肤/眼部仍由各自专职包负责。

| 模块 | 范围 |
| --- | --- |
| 表面 | 主色、透明、独立覆盖与基础色调整 |
| PBR | 常驻法线、金属度、介质 F0、光滑度；独立或打包输入 |
| AO | 烘焙与实时遮蔽接收、直接光暗化 |
| 照明/环境 | 逐灯照明、Ho 阴影、SH/APV、探头/天空与 Planar Reflection |
| 阴影 | 可编辑 Ramp；已有资源的空间颜色、遮罩和独立受光保持原输入 |
| 高光 | GGX 与可选丝向响应；PBR 输入共用，直接高光和环境反射分开 |
| 辅助 | MatCap、薄布背光、常规 Rim、Ho Rim 和发光 |
| 描边 | 倒壳与 Ho 附件，宽度单位、覆盖、平滑法线和深度偏移明确 |
| Tension | 拉伸/压缩底色及法线响应，阈值通道分别编辑 |
| Ho pass | Geometry/Object/Surface、Semantic/Correlated、Outline AOV 与透明 OIT |

具体属性、单位、UI 顺序与 pass 绑定见包内 MaterialContract.json。未被实际消费者使用的输入不预先加入。
