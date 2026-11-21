# 鸣潮还原推进路线

更新：2026-11-21。目标是每一步都能产生可复核的 GPU 证据，避免在未闭合的后处理上继续调材质颜色。

## 阶段总表

| 阶段 | 目标 | 状态 | 进入条件 | 退出验收 |
|---|---|---|---|---|
| P0 | 固定姿态/相机并建立 MRT 对照 | harness 完成，参考为 approximate-only | fullbody/closeup draw、资源 SHA、相机和 component basis | lossless 资源可用后再做严格差异图/MSE；当前保留 JPEG 资源合同和 Unity intermediate |
| P1 | 四类 dry 材质数值/像素对齐 | 已实现，待逐像素对照 | P0 固定输入 | Body/Hair/Face/Eye 各自材质输出与原生 writer 对照，分支误差可解释 |
| P2 | AO producer 与屏幕遮蔽 | 未开始 | draw171-175 writer/consumer 和 RT 格式闭合 | Renderer Feature A/B 只改变 AO 影响区域，保存重开后仍生效 |
| P3 | shadow atlas、contact/depth shadow、screen rim | 未开始 | shadow/depth producer 的矩阵、资源和 draw 顺序 | 固定相机下阴影/rim 差异图；无 shadow resource 时明确禁用 |
| P4 | local lights 与材质变体 | 未开始 | local-light loop、cb1/cb2 override、variant 资源 | 零灯/单灯/多灯控制实验和 material branch 对照 |
| P5 | SSR/history、曝光与 composite | 未开始 | history 读写、曝光输入、颜色空间和 post order | linear/HDR/最终 display 三层对照，不把截图亮度当曝光公式 |
| P6 | 湿润、Sparkle、XingHen 与 closeup | 未开始 | 额外 texture/CB、closeup shader code 或新 capture | 每种 effect 独立 A/B；closeup 不复用 fullbody 未证实算法 |

## 每阶段固定验收轴

每个阶段的报告必须有：

1. **S 来源**：游戏 build、角色、capture、draw、shader/resource hash。
2. **R 资源**：原始格式、mip、sRGB、sampler、CB/RT layout、SHA256。
3. **A 算法**：固定输入、原始 ASM/DXBC、控制组、数值容差和负例。
4. **I 集成**：真实 Unity 相机/当前帧实际执行；Feature 有可见 A/B 贡献。
5. **P 持久**：保存重开、普通 Editor 启动、自然 Animator/暂停/seek/loop。
6. **V 视觉**：同姿态、同镜头、同分辨率、同曝光的原图/Unity 图/差异图。

## 下一条最小实验

`WuwaNativeRenderCheck.RunBoth` 已完成 fullbody/closeup 的固定静态 pose、相机和 7 组中间输出；每组同时保存线性 `RGBAFloat` EXR、PNG 和 `.linear.json` readback 摘要。`D:\\WUWA_unpack\\work\\viewer-validation\\p0-capture-comparison.json` 记录运行合同，`p0-reference-manifest.json` 记录 draw197 资源 SHA256。WWMI 审计确认这些 draw 没有 native EXR/PNG/float MRT，原生 `o0/o1/o2/o3/o5/o6` 主要是 JPEG，`o4` 是 DDS，因此当前仍是 `approximate-only`，不能升级为 lossless MRT parity。下一步是重新抓一帧并在 `d3dx.ini` 的 `analyse_options` 中显式启用 lossless RT/DDS 或 RenderDoc float readback；在此之前只推进有 ASM/CB 证据的局部 shader 修正，不按 JPEG 数字调色。closeup 继续保持独立 consumer 合同。

## 完成定义

“材质已还原”只表示指定角色/版本/固定 capture 在 S/R/A/I/P/V 范围内通过；“整帧已还原”还必须完成 P2–P5。任何缺失资源、closeup 无 shader、曝光未知或屏幕空间 pass 未验证，都要在状态表中保持 `unknown` 或 `blocked`，不能用近似色调覆盖。
