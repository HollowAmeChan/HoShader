# 独立 Hair Shader 研究边界与终末地 Rim 线索

2026-11-24 · 研究资料交接

头发专用高光、Rim、方向法线、深度与透明处理属于独立 Hair Shader。当前包设计和阶段安排见 [Hair URP 执行与验收](../../Hair_URP/Documentation~/ExecutionPlan.md)。

## 头发 Rim 的已有证据

终末地已审计的不透明 Hair 与 HairT 不能合并为同一条 Rim 判定。不透明 Hair 沿视空间漫反射法线 XY 偏移后读取当前相机深度；HairT 的已选 NPR3 程序使用 Body 与 Cloth 的视角边缘门控。

不透明 Hair 的偏移大意为 `normalize(diffuseNormalVS.xy) × width × 0.006`，X 轴另乘画幅高宽比。读得的线性眼深与当前片元眼深之差，经 `saturate((gap−0.1)×10)` 和三次平滑形成门控。应保留当前相机、深度生产时序、采样边界及源 ZBufferParams 的关联；不能用静态白图代表有效深度。

这里的深度偏移沿法线，而 Rim 着色方向来自灯光向的相机平面投影。二者是不同职责。Rim 法线读取 diffuseNormal，不能默认与头发镜面法线合并。

参考：[NPR3 头发深度查询](../../../HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldPunctual.hlsl#L158)、[材质家族分派](../../../HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldPunctualBinding.hlsl#L174)、[AutoRim 与深度门控](../../../HoShaderResearch/ZMD_URP/Runtime/Shaders/EndfieldSecondarySpecular.hlsl#L98)。

## 高光与透明技术入口

- [Hair 核心审计](../../../HoShaderResearch/ZMD_URP/Documentation~/Archive/2026-11/HairCoreNativeAudit.md)：方向框架、发丝反射及源程序输入。
- [不透明 Hair 完整程序审计](../../../HoShaderResearch/ZMD_URP/Documentation~/Archive/2026-11/WholeHairDxbcParityAudit.md)：分离的漫反射与镜面法线、双瓣高光、颜色合成及受控验证范围。
- [HairT 完整程序审计](../../../HoShaderResearch/ZMD_URP/Documentation~/Archive/2026-11/WholeHairTDxbcParityAudit.md)：透明路径与已有验证边界。
- [HairT 阴影输入](../../../HoShaderResearch/ZMD_URP/Documentation~/Archive/2026-11/HairTShadowInputsAudit.md)：角色与场景阴影的独立输入，不能用普通主光阴影互换。
- [原始切线与 HairT](../../../HoShaderResearch/ZMD_URP/Documentation~/Archive/2026-11/OriginalTangentsAndHairT.md)：模型切线、透明及对应消费者线索。

这些入口用于后续独立头发材质研究，不表示应原样复制终末地全部角色系统。数值夹具一致也不等于原游戏动画帧、透明混合或完整场景已还原。

## 与通用 Rim Feature 的关系

角色特化 Feature 可收集专用 Rim 光源并生成阴影。Hair 对这些光源的接收在独立包内实现。头发也可用标准 ShadowCaster 为衣料提供 Rim 遮挡。
