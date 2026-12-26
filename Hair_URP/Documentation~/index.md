# Hair URP · 发束与发片

**`Ho/Hair/URP/Hair`** · `com.hoshader.hair-urp` · [参数清单](MaterialContract.json) · [材质选型](https://github.com/HollowAmeChan/HoShader/blob/main/Documentation~/materials.md)

发丝方向和高光偏移来自贴图，法线与 U/V 轴来自网格切线基。实心发束依赖几何轮廓，薄发片可用颜色遮罩刻出 Alpha 内部的发丝线。

## 发流与高光

**PBR Input** 使用 UV0。以下数据图均按线性导入。独立图各有自己的平铺和偏移，Packed 共用一组变换。

| 含义 | Independent | Packed · `_HairPackedMap` | 调整 |
| --- | --- | --- | --- |
| 发丝方向 | `_HairFlowMap` RG | RG | 解码成有符号 U/V 方向，近中灰回退 `_StrandAxis`（默认 V）。`_HairFlowStrength` 可减弱局部偏转 |
| 高光偏移 | `_HairShiftMap` R | B | 中灰无偏移，偏移乘 `_HairShiftStrength`，默认 0.25 |
| 次瓣遮罩 | `_HairSecondaryMask` R | A | 白色保留次瓣，黑色压低次瓣 |
| 主瓣遮罩 | `_HairPrimaryMask` R | 独立图，仍读 R | 遮罩只影响主瓣，重合区域可能露出次瓣 |

建议以 `(0.5, 0.5, 0.5, 1)` 作打包图的中性底。白图会同时改变方向与偏移。[发流解码](../Runtime/Shaders/HairPbr.hlsl)

- **Specular** 分别设置 Primary 与 Secondary 的强度、色彩、宽度和位置。高光过碎时可降低 `_SpecularNormalStrength`，默认 0.3，保留漫反射法线细节。
- **Flip Backface Normals** 默认翻转背面法线与副切线。双面发片高光断裂时优先核对切线、UV 翻转与此开关。Forward、Ho OIT、MatCap、DepthNormals 及 Ho 几何和表面着色法线共用法线重建。
- **附加光** 以 `_AdditionalLightStrength` 和 `_AdditionalLightSaturation` 调节强度和染色。逐像素光可叠加双瓣高光，需启用高光并调高默认 0 的 `_AdditionalLightSpecular`。顶点光只贡献漫反射。`_AdditionalLightLimit` 为正时限制附加光合计最大 RGB 分量。

## 表面与覆盖

| Surface Mode | 颜色与深度 | 阴影、Ho 与边线 |
| --- | --- | --- |
| Opaque | 不透明，写深度 | 实体发束可直接用几何描边 |
| Cutout | `_BaseMap.a` 对比 `_Cutoff`，默认 0.5 | 裁切边随贴图，深度和投影保留孔隙 |
| Transparent | `saturate(_BaseMap.a × _Opacity)`，常规混合 SrcAlpha / OneMinusSrcAlpha，不写常规深度和运动矢量 | `_TransparentShadows` 与 `_TransparentHoCoverage` 分别控制裁切投影和 Ho 前层，均默认关 |

透明主表面不使用 `_BaseColor.a`。透明投影和 Ho 前层使用 `max(_Cutoff, 0.001)` 比较实际透明度。发片出现整块黑边、眉眼被盖或卡片尖端无描线时，参见[前发覆盖与发片线](FringeOutline.md)及[倒壳、顶点色和模板](OutlineCompatibility.md)。

**Use Ho OIT** 需相机启用 Ho Weighted OIT，材质队列大于 2500 并落入该 Feature 覆盖范围，层和深度也需匹配。普通相机使用 Alpha Blend。脚本改队列后需重新同步，否则 `_HoOITMaterialQueue` 与实际绘制顺序可能不同。

## 阴影和渲染接入

`_UseShadow` 默认关，直接漫反射使用 Lambert。开启后按灯计算三阶颜色、分界、柔化、法线和接收量。Lighting 的接收强度先决定全局可见度。第二、三阶颜色 A 控制层强度，颜色图 A 混合底色与贴图。高光有自己的计算路径。

**AO Source** 默认 Off。Baked 读取 `_AOMap` R，Realtime 需要 Ho AO，Mixed 合并两者。`_ShadowAOInfluence` 作用于明暗分阶，额外压暗由 AO Darkening 单独控制。MatCap 遮罩使用独立 UV0 变换的 R，黑色时 Add 和 Multiply 均保持原输入。普通 Rim 与 Ho Rim 单独开关。

**编辑器**　[`HairMaterialUtility`](../Editor/HairMaterialUtility.cs) 的 `SetSurfaceMode` 切换表面。批量改图或队列后使用 `SyncSurfaceMode`，仅更新屏幕阴影接收状态用 `SyncScreenShadowSurface`。Ho 的前发语义还需要 Renderer 身份与区域登记，给材质命名不会登记对象。

[Hair 验证入口](https://github.com/HollowAmeChan/HoShader/blob/main/Hair_URP/Tests~/README.md) · [Ho 渲染扩展](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/README.md)
