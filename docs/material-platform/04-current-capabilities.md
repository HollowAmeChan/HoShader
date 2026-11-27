# 材质职责

| 包 | 职责 |
| --- | --- |
| Cloth_URP | 服装、配件、PBR、GGX/丝向高光、Tension、描边与 Ho 接收 |
| Hair_URP | 发片、各向异性高光、覆盖、透明与描边 |
| Skin_URP | 风格化皮肤、可搭配 Native 或 ThreeBand 的面部 SDF、独立 Eye、Tension 与 Ho pass |
| Skin_URP_Commercial | 独立商业皮肤模型，Native 自有标量曲线／二维 Palette 与 ThreeBand 模式 |
| Environment_URP | 场景 PBR、覆盖、Ho 接收和天空 |
| Effect_URP / Effect_BIRP | 分层效果、遮罩、三段阴影响应与专用空间输入 |
| Fur_URP | 绒毛形态、流向和专用响应 |

各包的具体实现边界以当前源码和包内 MaterialContract.json 为准。Debug/研究输入不自动成为通用材质参数。已完成的外部材质转换不再提供常驻转换工具。
