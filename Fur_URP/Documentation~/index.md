# Fur URP · 程序化短绒毛

**`Ho/Fur/URP/Fuzz`** · `com.hoshader.fur-urp` · [参数清单](MaterialContract.json) · [材质选型](https://github.com/HollowAmeChan/HoShader/blob/main/Documentation~/materials.md)

Fuzz 在几何阶段扩张普通网格，在 UV 空间生成连续毛根和根尖覆盖。适合短绒面、毛绒道具和短体毛。长发束或有明确尖端形状的发片可选 [Hair URP](https://github.com/HollowAmeChan/HoShader/blob/main/Hair_URP/Documentation~/index.md)。

**运行条件**　Unity 6000.3、URP 17.3.0、支持 Shader Model 5 几何着色器的设备。当前公开实现为 Fuzz 原型，输入 MeshRenderer 或 SkinnedMeshRenderer。需要 UV0、法线和切线。没有独立导向曲线、逐束 groom、Fin 资产或碰撞求解器入口。

| 控制组 | 输入或作用 | 适合观察的 Debug 视图 |
| --- | --- | --- |
| Surface | 基底 RGB、法线、绒尖颜色与混合量 | Direct、Indirect |
| Fuzz Shape | 毛长默认 0.004 m，疏密 0.8，毛根频率 180，宽度 0.32 | Density、Length、LayerHeight |
| Flow | 切线空间生长方向、方向图、随机扰动、弯曲与世界重力 | Flow |
| Lighting | 粗糙度、基础和纤维高光、Sheen、透光、根部遮蔽 | Roughness、Transmission |
| Shadow | 可选三阶分界、法线影响、投影与 AO | Direct |
| Rendering | Shell 层数、覆盖阈值、Alpha to Coverage、剔除与调试 | LayerHeight |

[输入格式、覆盖和剔除](Fuzz_URP.md)包含贴图通道、层数上限、Bounds 和运动矢量边界。

## 对照场景

**Tools → HoShader → Fur → Create Fuzz Comparison Scene** 会切换到新场景，并在 `Assets/HoShaderFuzzDemo/` 下生成独立 Comparison 目录、材质与 `FuzzComparison.unity`。交互模式会先询问是否保存当前已修改场景。[生成器](../Editor/FuzzDemoScene.cs)

四个球依次为无绒基底、3 mm、8 mm、16 mm，示例材质均设置 24 层。对照时锁定相机与曝光。把一块长度图或密度图刷黑应露出基底，关闭 Fuzz Lighting 后壳层仍在，关闭 Fuzz Shape 才应恢复基底轮廓。

## 光照与 Pass

- **直接光**　Shadow 默认关，逐像素基础漫反射使用中性明暗响应。开启后按灯计算三阶颜色。纤维方向参与高光、Sheen 和背光透射。`_RootOcclusion` 压低根部贡献。粗糙度来自线性 R，合成后限于 0.08–1。
- **附加光**　`_AdditionalLightStrength`、`_AdditionalLightSaturation`、`_AdditionalLightSpecular` 均默认 1，依次控制总强度、染色与基础或纤维高光。`_AdditionalLightLimit` 为正时限制合计最大 RGB 分量。顶点模式无逐灯纤维高光。
- **覆盖**　AlphaTest 队列，`UniversalForwardOnly` 绘制基底与程序壳。ShadowCaster、DepthOnly、DepthNormalsOnly、MotionVectors 复用几何和覆盖逻辑，Meta 只烘焙基底。该 Shader 使用 URP 通道，没有 Ho Geometry、Object、Surface 或 Ho OIT 专用 Pass。
- **脚本**　编辑器批量赋值后调用 [`FurMaterialUtility.Validate`](../Editor/FurMaterialUtility.cs)，同步 `_FUZZ_SHELLS_OFF` 和 `_FUZZ_LIGHTING_OFF`，同时规范层数与形态范围。运行时只改浮点值无法重建被裁掉的变体。

[ShaderLab Pass](../Runtime/Shaders/FuzzUrp.shader) · [受光计算](../Runtime/Shaders/fuzz_urp_lighting.hlsl) · [专用材质运动验证](https://github.com/HollowAmeChan/HoShader/blob/main/Skin_URP/Tests~/README.md)
