# 03 Character Lighting

技术 ID：`LIGHT-WUWA-197`。fullbody draw197 `5da634325e406e1a` 是当前角色主 consumer；draw195 对角色 ID 12–15 直接 return，不能复用通用 BRDF。

当前 Forward 使用 `C=o3.rgb`、`B=o2.rgb²`、`S=o1.z`、捕获环境色和 toon transition。fullbody 捕获 local light loop 为零、AO weight 为 0、screen resource 为白，因此这些值被按捕获合同传入，而不是伪造 Feature。

`WuwaRecoveredToonData.subsurfaceColor` 已经是 `B`，即 writer `sqrt` 编码之前的颜色。Hair PS `65e8d9f9fda1f87b` HLSL593、Face PS `ff25136a3f587aef` HLSL598 写出 `sqrt(B)`；draw197 `5da634325e406e1a` 读取 MRT2 后才平方解码。Forward 跳过该存储往返，应直接传 `subsurfaceColor`，不能再次平方。Eye 捕获 `B=(.4,.4,.4)` 是明确的回归样本：二次解码会错误变成 `(.16,.16,.16)`。

`WuwaSubsurfaceContractCheck.Run` 在 GPU 上使用生产 `WuwaNativeLighting.hlsl`，以 4,096 个输入核对直接 `B` 与 `sqrt(B)²` 路径，并对照独立的原生寄存器化简式。结果写入 `D:\\WUWA_unpack\\work\\viewer-validation\\subsurface-contract.json`；该测试覆盖表示域边界，不代表整帧或材质逐像素 parity。

Eye ForwardRecovered 材质保留 native draw 的双面 raster 状态（`_Cull=0`）；保留默认背面剔除时，抓帧 eye shell 在 fullbody 相机下几乎不可见。该修正只改变 raster coverage，不代表 Eye 的完整颜色/高度光照已对齐。

已验证：NativeLighting helper 的受控随机代数、SM5 编译和 Unity 实际 HDR 输出。未知：draw197 后的 screen/depth rim、shadow atlas、AO/SSR/history、exposure/composite。下一实验是先固定 draw197 输入，逐项将原生 MRT 与 Forward 输出配准，再写 Feature。
