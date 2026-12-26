# Skin URP · 皮肤、面部与眼睛

**`Ho/Skin/URP/Stylized`** · `com.hoshader.skin-urp-stylized` · [参数清单](MaterialContract.json) · [材质选型](https://github.com/HollowAmeChan/HoShader/blob/main/Documentation~/materials.md)

同包提供 **`Ho/Skin/URP/Eye`**。Skin 为不透明与二值裁切表面，Eye 增加 MSAA 裁切边缘、预乘透明和眼部捕获权重。两者都支持标准 URP 的法线、直接光、环境反射、自发光和三阶阴影。

| 需求 | 材质与入口 | 关键数据 |
| --- | --- | --- |
| 身体、脸部、带孔皮肤 | Stylized → Surface | `_AlphaClip` 可选。与倒壳、深度、投影和 Ho 通道共用覆盖阈值 |
| 脸部明暗设计 | Stylized → Shadow → Lighting Model = SDF | [`SkinFaceFrame`](../Runtime/SkinFaceFrame.cs) 的头部坐标系和线性 RGB 阈值图。Native 与 ThreeBand 均可用 |
| 低角度色调 | Stylized → Shadow → Native | `_RampMap` RGB 染色，A 控制过渡。Eye 的 Native 使用解析响应 |
| 眼白、眉睫、眼妆 | Eye → Surface Mode | Opaque、Cutout、Transparent。半透明前发另见 [Hair](https://github.com/HollowAmeChan/HoShader/blob/main/Hair_URP/Documentation~/FringeOutline.md) |
| 表情轮廓 | Stylized → Outline | 像素、世界毫米、局部毫米三种宽度。顶点色 RGBA 仅用于局部模式 |
| 关节拉伸、薄耳透光 | Stylized → Tension、Ho Integration | 分别依赖 Ho GeometryData 与 Ho SSS。张力只影响着色，薄度是无量纲权重 |
| 眼球反射和环境遮蔽 | Eye → Surface Inputs、AO | [独立光滑度图](EyeSmoothness.md)与[实时 AO](EyeRealtimeAO.md)，不占用底图覆盖通道 |

[贴图规格与原创示例](TextureAuthoring.md)收录 SDF 通道、RGBA Ramp、眼部覆盖、投影遮罩、张力、描边、AO 和薄度原图。

## 光照与接收

**Shadow** 默认为关。开启后 `_ShadowMode` 选择 Native 或 ThreeBand，Skin 的 `_UseFaceSdf` 独立决定主灯分界坐标。三阶分界、法线影响和投影接收按灯处理。每阶 Cast 默认 0，启用屏幕阴影后仍需检查对应接收权重。`_ShadowAOInfluence` 控制 AO 对三阶的贡献。

**Environment 与 Specular** 分组独立。关闭环境光停用材质 SH、探针反射与阴影环境补偿。关闭高光仅停用直接 GGX，保留表面 F0 和 IBL。Skin 的 Dielectric F0 Weight 同时影响直接高光和反射，Direct Specular Strength 只管直射。RTGI 由渲染器另行配置。

**附加光**　`_AdditionalLightStrength`、`_AdditionalLightSaturation`、`_AdditionalLightSpecular` 默认均为 1，分别控制强度、染色和高光。`_AdditionalLightLimit` 为正时限制附加光合计的最大 RGB 分量。顶点光合并成漫反射时无逐灯高光。主灯与附加灯可使用 Cookie。

**Ho 屏幕阴影**　标准 URP 使用原生逐灯阴影。接入 Ho Shadows 后，Main 接收主灯，Full 可再接收匹配附加灯。相应的屏幕产物缺失或身份不匹配时，保留烘焙阴影与中性实时可见度。透明 Eye 按实际渲染队列区分早晚接收阶段。早阶段要求 `_StencilComp = Always`。

## 眼部透明、捕获与队列

透明 Eye 采用预乘混合。`_TransparentZWrite` 只控制该 Forward 绘制的深度写入。透明模式同步会关闭 ShadowCaster、DepthOnly、DepthNormalsOnly 及常规 Ho Geometry、Object、Surface Pass。眼部区域捕获走独立通道，需有对应区域登记。

- **Face Capture**　通过覆盖裁切后按全覆盖写入。
- **Eye Capture**　`_HoCharacterCaptureOpacity` 控制眼部合成权重，覆盖图仍决定裁切范围。[Eye 捕获实现](../Runtime/Shaders/EyeHoBuffers.hlsl)

## 脚本与批量导入

| 编辑器入口 | 状态变化 |
| --- | --- |
| [`SkinMaterialUtility.SyncMaterial`](../Editor/SkinMaterialUtility.cs) | 同步裁切、默认队列、贴图指派、SDF 与描边来源，保留自定义队列 |
| [`EyeMaterialUtility.SyncMaterial`](../Editor/EyeMaterialUtility.cs) | 根据 Surface Mode 和 `_QueueOffset` 重建队列、混合、深度、Pass、接收阶段及贴图标记 |
| `EyeMaterialUtility.SyncScreenShadowSurface` | 手调实际队列或模板后仅更新接收关键字，保留现有队列和混合、深度 |

[材质与缓冲验证入口](https://github.com/HollowAmeChan/HoShader/blob/main/Skin_URP/Tests~/README.md) · [Ho 渲染扩展](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/README.md)
