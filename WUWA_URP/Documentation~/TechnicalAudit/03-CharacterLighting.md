# 03 Character Lighting

技术 ID：`LIGHT-WUWA-197`。fullbody draw197 `5da634325e406e1a` 是当前角色主 consumer；draw195 对角色 ID 12–15 直接 return，不能复用通用 BRDF。

当前 Forward 使用 `C=o3.rgb`、`B=o2.rgb²`、`S=o1.z`、捕获环境色和 toon transition。fullbody 捕获 local light loop 为零、AO weight 为 0、screen resource 为白，因此这些值被按捕获合同传入，而不是伪造 Feature。

已验证：NativeLighting helper 的受控随机代数、SM5 编译和 Unity 实际 HDR 输出。未知：draw197 后的 screen/depth rim、shadow atlas、AO/SSR/history、exposure/composite。下一实验是先固定 draw197 输入，逐项将原生 MRT 与 Forward 输出配准，再写 Feature。
