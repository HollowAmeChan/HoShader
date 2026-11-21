# 鸣潮角色材质处理

技术 ID：`SURF-WUWA-001`。以下公式来自锁暝 fullbody 捕获；数值和纹理绑定不自动代表其他角色或版本。

## 共同输入

所有材质保留原始 UV、顶点色、法线和切线。Body 使用 `BaseMap/FTM/PackedNormal/RGID`；Hair/Bangs 使用 `BaseMap/FTM/HN/HM/HairNoise/HairRamp`；Face 使用 `BaseMap/FTM/RGID/MaskTex/RampTex`；Eye 使用 `MainTex/HeightLightMap/SecondLight/SDF`。原始 Material CB 由 preshader 绑定，不能用 MI 默认值替代 captured CB。

Body 的 packed normal 是 XY + alpha roughness；RegionID 的低/高 nibble 由 `FTM.a` 选择，metallic/roughness 对低高 nibble 做连续插值，而 skin/spec/ramp 使用离散选中的区域。Body 的 TBN 需要恢复原始 `cross(N,T)*rawSign`；Unity importer 保存的 tangent.w 已做符号转换。

## Body / Up / Down / Cloth

技术 ID：`SURF-WUWA-BODY`。三套 PS 分别为 `9e859bf355d88069`、`9589cc1405d5ae8d`、`fd532c6982c312a9`，实现入口是 `WuwaBodyRecovered.hlsl`。

| 分支 | skin range | metallic 区域 0..4 | roughness 区域 0..4 | ramp row |
|---|---|---|---|---|
| Up | 4..4 | 0,0,0,.17,0 | .3,.3,.17,.31,0 | 2,1,1,2,0 |
| Down | 5..5（当前不命中） | 0,0,0,.2,.5 | .15,.3,.3,.3,.5 | 2,2,2,2,2 |
| Cloth | 5..5（当前不命中） | 0,0,0,.2,.5 | .2,.2,.2,.3,.5 | 2,1,2,2,2 |

处理顺序是：底色/损伤与 dirty tint → packed normal/TBN → RegionID 和 PBR 参数 → toon shadow/spec → native MatCap/EnvBRDF → 区域 ramp → MRT2 subsurface、MRT3 surface、MRT1.z material shadow。MatCap 是 view-position/view-normal 投影并带 native mip/roughness，不是简单 additive normal map。captured preshader 将 MatcapMaxMip 记录为 Up `cb4[120].y`、Down `cb4[112].z`、Cloth `cb4[137].x`，但 native PS 的 LOD 指令消费对应的 `+1` 常量寄存器 `cb4[120].z`、`cb4[112].w`、`cb4[137].y`，随后减一再应用 roughness 项。Forward helper 保留这个编码后的寄存器值，避免丢失 native 的 LOD 偏移语义。

## Hair / Bangs

技术 ID：`SURF-WUWA-HAIR`。PS hash 为 `65e8d9f9fda1f87b`。Hair 与 Bangs 共用算法但参数、HN/HM、noise 不同。三条 HairRamp 行 `.125/.375/.625` 依次组合，`.875` 行提供 NdotV 相关掩码；HueShift 绕灰度轴旋转，低于 .5 的 ramp texel 走乘法，高于 .5 走 screen/add 分支。Hair 不采 packed normal，使用归一化网格法线。

## Face

技术 ID：`SURF-WUWA-FACE`。PS hash 为 `ff25136a3f587aef`。Head basis 将灯光投影到 XY，按水平符号镜像 SDF UV；SDF 与区域 Ramp 生成主表面和 subsurface，材质 shadow 还叠加水平 view/light 因子。Face 的 MRT2 是 subsurface/ramp 色，MRT3 才是含主表面处理的色。

## Eye

技术 ID：`SURF-WUWA-EYE`。PS hash 为 `8d816b58e6790376`。Eye 保留高度图视差、HeightLight、procedural ring、SecondLight 和 SDF shadow；捕获当前 `o0=0`、`o2²=(.4,.4,.4)`。

SecondLight 的 active 旋转使用 `sincos(cb5[114].y)`。虽然 native ASM 读取了全局 `cb0[148].z`，但它只进入当前 capture 中被 `cb5[111].x=0`、`cb5[112].y=0`、`cb5[113].z=0` 门控掉的 scale/jitter 项，因此 Forward 不额外乘全局时间。

| shader slot | 原资源 | Unity 颜色空间 |
|---|---|---|
| native t0 / SecondLight | `T_EyesSecondHeightLight07_EG` | linear |
| native t1 / HeightLightMap | `T_HDMF03_EM` | sRGB |
| native t2 / MainTex | `T_R2T1SuomingMd10011Eye_D` | sRGB |
| native t3 / MaskTex | `T_FemaleMFace_SDF` | 按捕获 sampler 使用 |

## 当前代码与缺口

主入口是 `WuwaCharacterURP.shader`，四类分支调用各自 recovered include，再进入 `WuwaNativeLighting.hlsl` 的 draw197 角色合成。已验证的 dry path 不包含 Hair/Face 湿润、Face Sparkle、Cloth Sparkle/SecondColor、Up XingHen 等 active effects；这些必须按单独资源和 epoch 补齐，不能用发光常量猜测。
