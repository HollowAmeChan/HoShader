# 已有真实帧的输入核验

2026-11-15。使用用户已经取得的 `FrameAnalysis-2026-11-15-014558` 和 `014649` 离线分析。后续游戏抓帧由用户自行完成；本轮只读取现有文件，并在隔离 Unity 工程执行 GPU 材质验证。

## 已确认的范围

| 项目 | 当前证据 | 不能扩展为 |
|---|---|---|
| 原程序身份 | 10个所选材质的实际 VS+PS FNV64 pair 与恢复原始 DXBC 计算值匹配，保留共享 nativeEntry 候选 | 独立取得 live DXBC 后的完整 SHA256 逐字节证明 |
| 输入几何身份 | 双帧20个 draw 的全部 IB / POSITION 与当前恢复 FBX 对应；统一三角形角点反转和坐标轴变换后逐float32相等 | 动画蒙皮矩阵、post-VS 或最终像素相等 |
| 常量窗口 | 1,934个绑定窗口与原始 pool 切片逐字节匹配；重点原始文本交叉验证 | 把4MB共享池的开头直接当作任意draw的c0 |
| 字段语义 | 原符号HLSL/字节码关联SHA核验后，20个draw共1,484个明确命名字段 | 给未命名、padding或混合整数位型猜字段含义 |
| 静态光照候选 | 环境因子、曝光XY、主方向光CustomData1与先前恢复值在1e-6内一致 | 实际附加光剔除、全部曝光状态或整景光照闭合 |
| 颜色传输 | 真实保存材质与fresh importer在GPU上分别读回，修正两个缺失转换；六个关联字段fresh-after误差0 | 仅凭这六个字段验收完整材质或整景 |

根目录大量零字节条目是 NTFS 符号链接，实际 CB/VB/IB 载荷在 `deduped`。两份目录没有损坏链接；它们是有效的 EFMI 状态和buffer数据，并不是完整 `.rdc`。

shader pair 同时关联了真实 ForwardLit、PreGBuffer、DepthOnlyOutline、CharacterOutline、ShadowCaster、OverlayShadow 和 OverlayShadowPreDepth。这些 pass 的执行身份已观察到，资源内容和UPM消费者仍需分别核验。

## 不同展示状态不能混用

`014558` 的 CP4 与源 `volume_overview` 逐float32位相等，61个已有固定CP候选都在1e-6内匹配。`014649` 只有 CP4.y/z 相对该静态候选改变，改后的CP4与源 `volume_document` 逐位相等，其余59个固定候选匹配。每帧内部10个所选ForwardLit draw的CP0..16整块逐位一致。

这是两个序列化候选的源值指纹，尚未单独观察到live volume栈对象。隔离Overview预览保留原静态值；不把另一展示页的CP4覆盖进去。CP11.xyz是相机相关值，CP10存在混合位型，二者没有混入固定候选计数。

## 已定位的实际缺口

2026-11-15 后续面罩调查已将一项缺口收窄：实际普通/Character Resolve 的 PS b3 row35 均为 `(0,0,1,1)`，它们将场景 R 强制为1，角色 G 仍独立计算。包新增显式、默认关闭的 forced-scene profile 合同，隔离 importer 将实际四个 Resolve draw 的来源/日志/池/窗口逐项关联验证；原生有效 RG 优先。见 [CapturedMenuShadowAudit](CapturedMenuShadowAudit.md)。这没有完成角色 G、atlas 或完整屏幕 producer。

- 两帧主材质的原 `_GlobalMipBias=-1`。UPM独立native采样输入已完成100 draw/400观测的多mip GPU对照。实际预览由隔离导入器核验20条真实draw和两份实际CB窗口后，通过profile/renderer MPB发布-1；另6次GPU绘制和生命周期检查证明profile优先级、默认回退与清理，不覆盖URP全局量。Hair/HairT LineMap仍不加bias。这不构成目标镜头或完整画面等价，见 [NativeSurfaceMipBiasContract](NativeSurfaceMipBiasContract.md)。
- 原HairT ForwardLit和Outline在帧中执行；当前生成预览还没有独立实例化原HairT材质。完整数学fixture通过不能代替场景实例化、真实透明顺序和深度/阴影输入。
- 当前捕获缺少纹理像素、原屏幕阴影/深度内容及post-VS输出。原始本地纹理闭包可以与descriptor对应，但还不能称为运行时纹理逐字节核验。
- 整景后处理、附加光实际剔除、屏幕效果producer及动画后的同帧视觉仍未完成验收。

## 可复跑来源

离线工具和审计在本机解包仓库的提交 `31992bb`，没有将捕获、模型、纹理或原始shader资产提交到Git：

```text
D:/ZMD_unpack/scripts/audit_frame_analysis_linkaware.py
D:/ZMD_unpack/scripts/map_frame_analysis_shader_identity.py
D:/ZMD_unpack/scripts/compare_frame_analysis_endminf_geometry.py
D:/ZMD_unpack/scripts/extract_frame_analysis_cb_windows.py
D:/ZMD_unpack/scripts/map_frame_analysis_character_cb.py
D:/ZMD_unpack/scripts/compare_live_character_profiles.py
D:/ZMD_unpack/docs/LiveCharacterShaderIdentity_20261115.md
D:/ZMD_unpack/docs/LiveCharacterConstantBuffers_20261115.md
D:/ZMD_unpack/docs/LiveCharacterProfileComparison_20261115.md
```

完整输入路径、SHA、命令、逐draw对照和失败边界在这些文档及忽略的研究输出中；[ColorTransportAudit](ColorTransportAudit.md) 单独记录本轮GPU颜色验证与最小导入修复。
