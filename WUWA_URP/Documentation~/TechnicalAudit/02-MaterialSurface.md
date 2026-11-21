# 02 Material Surface

技术 ID：`SURF-WUWA-BODY`、`SURF-WUWA-HAIR`、`SURF-WUWA-FACE`、`SURF-WUWA-EYE`。原始 shader hash、输入和处理顺序见 [材质处理](../Materials.md)。

当前实现：`WuwaBodyRecovered.hlsl`、`WuwaHairFaceRecovered.hlsl`、`WuwaEyeRecovered.hlsl`；入口为 `WuwaCharacterURP.shader`。四个分支已进行 D3DCompile/Unity 编译，Body 还有 captured CB 数值审计。

`o1.xy` 的八面体法线诊断固定取插值后的网格顶点法线（native VS 的 `r7`），不取 Body packed tangent normal 生成的 `s.normal`；后者只用于 Body 的材质光照。这样保留 MRT1 writer 与 Forward lighting 两个不同表示域，避免用材质法线伪装原始中间值。

已验证范围是 fullbody dry path。P1 隔离输出由 `WuwaP1SlotRenderCheck` 生成，报告位于 `D:\\WUWA_unpack\\work\\viewer-validation\\p1-isolated-materials.json`；`p1-approximate-material-report.json` 只对 native JPEG `o1/o3` 做差异排序，状态保持 `approximate-only`。未覆盖 Hair/Face 湿润、Face Sparkle、Cloth Sparkle/SecondColor、Up XingHen，以及 closeup 没有 matched shader code 的差异。下一实验是固定材质输入逐像素比较 o1/o2/o3/o6，并把误差归因到 mip、sRGB、view basis 或算法。
