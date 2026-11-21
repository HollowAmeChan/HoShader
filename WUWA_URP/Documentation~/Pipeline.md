# 鸣潮渲染流水线

技术 ID：`PIPE-WUWA-001`。本页只描述当前抓帧已观察到的链路；没有 shader 或 resource 证据的阶段保持 `unknown`。

## 总链路

```text
WWMI D3D11 FrameAnalysis
  -> 角色 VS（蒙皮/变形/坐标基）
  -> 角色材质 VS/PS（7 个 MRT surface writers）
  -> 独立 AO producer（draw171-175）
  -> toon-12 deferred consumer（draw197；draw195 对角色 ID 12-15 直接 return）
  -> depth/contact shadow 与 screen-rim 资源
  -> SSR/history
  -> exposure / composite / display
```

角色材质 PS 是 GBuffer writer，不是屏幕颜色 shader。当前 fullbody 的主材质 draw 与 shader hash、MRT 写入和 draw197 的消费关系已由 `work/material-research/lighting-trace`、`work/suoming-capture-analysis/material-handoff.json` 和 `work/shader-reverse-next/native-light-contract.*` 固定。

## Surface writer

六个 Body/Hair/Face 材质使用 `ps-cb4`，Eye 使用 `ps-cb5`；Unity binder 将捕获数组 padding 为 192/64/64 个 `float4`。输出语义按当前 fullbody 证据记录如下：

| 原生资源 | 当前语义 | 消费位置 |
|---|---|---|
| `o0` / MRT0 | 材质 emission 与高于 1 的溢出项 | draw197 前的材质色；当前主路径只保留已证实 emission |
| `o1` / MRT1 | view-space normal、材质 shadow、分类值 | draw197 的 shadow/transition 输入 |
| `o2` / MRT2 | subsurface/ramp 色的 `sqrt` 编码和 toon ID | draw197 读取后平方还原；不是主 BaseColor |
| `o3` / MRT3 | Hair/Face/Body 的干燥材质响应 | draw197 的 `C` |
| `o4` / MRT4 | 变体相关附加输出，需按分支读取 | 当前不伪造未使用项 |
| `o5` / MRT5 | 深度/屏幕空间相关资源 | 后续 screen/depth 阶段 |
| `o6` / MRT6 | rim/AO/classification metadata | draw197 和后续 Feature |

`o6.w` 的当前证据已经闭合到写入位域。原生干燥材质路径先把 `AO` 量化为
`round(saturate(AO)*255)`，再把低四位替换为 FFT 响应 nibble，最后除以 255
写入 MRT。因而读取时 `encoded = round(saturate(o6.w)*255)`，材质 AO 权重是
`(encoded & 0xf0)/255`，FFT nibble 是 `encoded & 0x0f`。`o6.x` 是 ToonRimWidth，
`o6.y` 在当前角色路径为 `240/255`，`o6.z` 为 0。FFT nibble 的具体响应由
`FFT_*` 参数和后续独立效果决定，不能把低四位当作 AO 或直接合成到 Forward 颜色。
Unity 侧提供 `WuwaDecodeMrt6PackedAOFFT` 作为唯一解码入口，AO、FFT producer
和 screen-rim Feature 仍保持关闭。

## Toon consumer

draw197 的当前角色路径使用 `C=o3.rgb`、`B=o2.rgb²`、`S=o1.z`，环境色来自捕获常量 `(.3,.405086,.5)`，并按 `S` 在阴影端和直射端之间过渡。fullbody 捕获中 local-light loop 为零迭代、AO weight 为 0、screen resource 为白色，因此 Forward 移植显式使用这些捕获条件，不把通用 deferred BRDF 套到角色上。

`draw195` 不能作为角色通用光照：其角色 material ID 12–15 分支在 HLSL 122–132 直接返回 0。closeup 的 195/197 只有 binding 证据，不能直接把 fullbody 算法推广到 closeup。

## 坐标与资源域

- 抓帧 VB0 已经是角色 component-local 的 UE 坐标；`cb2` 中用于 native world/camera 的 Rz92° 不再作用到静态网格。导入只使用骨骼 CB/VB6 烘焙，再用 `A=(-x,z,y)` 转为 Unity component-local。
- 静态抓帧使用 `WuwaCapturedPoseBinding` 清空 SMR 的 `rootBone/bones`；FBX 的 `Suoming_Body` X=-90° 只保留给 canonical 动画路径。
- Unity 与原生 view 轴的关系是 `nativeView=(unityView.x, unityView.y,-unityView.z)`，只有在使用相同相机 basis 时成立。
- 主材质纹理的 PNG V 方向按原生 UV 反转一次；原始 UV0/UV1/UV2/UV3 不合并。
- 纹理格式、sRGB、mip 和 sampler 是流水线输入的一部分，不能用一张看起来相同的 PNG 代替原 payload。

## 证据边界

已验证：fullbody surface writers、draw197 角色合成局部公式、Unity Forward 实际运行。待验证：AO producer 的完整重建、shadow atlas/depth 联系、screen-rim、SSR/history、曝光和最终 display。每一项必须先取得 resource writer/consumer epoch，再进入 Renderer Feature。
