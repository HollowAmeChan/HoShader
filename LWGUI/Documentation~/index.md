# LWGUI · 材质面板与曲线

[HoShader LWGUI](../FORK.md) · [材质选型](https://github.com/HollowAmeChan/HoShader/blob/main/Documentation~/materials.md) · [上游中文控件参考](../README_CN.md)

**`com.jasonma.lwgui`** 是可选 Inspector。HoShader 材质使用 `[1.41.6, 2.0.0)` 的程序集版本条件。框架自身的 [package.json](../package.json) 标记 Unity 2021.3，本文配套的 URP 材质按 Unity 6000.3、URP 17.3.0 使用。

## 材质编辑

| 操作 | 实际影响 |
| --- | --- |
| 中 / EN、搜索 | 默认中文，支持中英文搜索。切换保留材质值、关键字与组分展开状态 |
| 组分菜单复制与粘贴 | 按相同属性 ID 和兼容类型匹配。组内顺序、隐藏字段与其他 Shader 的额外字段不影响公共项 |
| 单行复制 | 可贴到不同名字的兼容属性。颜色、向量、精确整数和纹理维度仍依赖目标类型 |
| 仅复制数值 | 保留目标纹理引用、平铺和偏移。普通贴图复制将引用与 ST 作为整体 |
| 还原、预设和 Undo | 贴图的 ST 参与还原与修改检测。新预设可以保留 ST，旧预设缺少该记录时沿用目标 UV |
| 多材质分量编辑 | PackedVector 逐分量读写，只改变正在编辑的通道，各材质其余分量与混合值保持原样 |

菜单粘贴后会调用目标材质的校验，更新派生贴图标志、关键字与 Pass。直接在脚本里 SetFloat、SetTexture 或修改队列时，仍需调用材质族的同步入口。[复制与粘贴实现](../Editor/Helper/ContextMenuHelper.cs)

**面板变为平铺**　检查 Package Manager 解析到的来源和 SemVer。框架沿用上游 ID、程序集和命名空间，不应再把另一份 LWGUI 导入 Assets。材质的 `Editor/LWGUI` 和 `Editor/Fallback` 通过 `HO_HAS_LWGUI` 互斥，缺少兼容包时由原生字段和常驻 Editor 校验继续工作。面板增强不改变运行时 Shader 的采样能力。

## 阴影曲线

[ShadowRamp](../Editor/ShaderDrawers/ExtraDrawers/Ramp/ShadowRampDrawer.cs) 在原有 Ramp 编辑窗上增加 HDR 资产与外部曲线来源。实际使用例见 [Skin Native](https://github.com/HollowAmeChan/HoShader/blob/main/Skin_URP/Documentation~/TextureAuthoring.md)。该材质以 `[ShadowRamp(SkinShadow, RGBA, Centers, Skin)]` 声明 `_RampMap`。图层和三阶阴影是否采样资源，取决于具体 Shader。

| 来源 | 编辑、保存与复制 |
| --- | --- |
| 可写 `LwguiShadowRampAsset` | 保存工作曲线与已接受曲线。Save 接受，Discard 恢复。选用可写的 Assets 下资产 |
| 包内预设、无可写曲线的一维纹理 | 使用 Edit a Copy，显式选择新的 `Assets/Curves/Copy.asset` 路径后建立可写副本并赋给材质。取消保留原绑定。多选存在混合值时先统一来源 |
| 外部曲线资产 | 通过 `IShadowRampSource` 提供曲线与重烘能力。外部烘焙器可能立即写盘，Save / Discard 的接受基线只在当前编辑器会话有效 |

新建 [曲线资产](../Editor/ScriptableObject/LwguiShadowRampAsset.cs) 以线性 RGBAHalf、单行、无 mip、Clamp、Bilinear 保存纹理子资源，宽度受限于 2–16384。普通纹理转曲线要求宽度至少 2、高度不超过 16，多行图对应像素须一致。二维调色盘无法直接作为一维响应曲线重建。选择器按注册的材质族目录和当前纹理所在的 Assets 目录搜索。

**采样约定**　设宽度 W、纹素编号 i。Centers 在 `(i + 0.5) / W` 烘焙，适合直接按等级采样。Endpoints 在 `i / (W − 1)` 烘焙，需要严格对齐端点时由 Shader 将等级映射至首尾纹素中心。R、RGB、RGBA 参数决定面板显示通道。

- [`ShadowRampStorage.Create`](../Editor/Helper/ShadowRampStorage.cs) 创建颜色曲线。`CreateWeighted` 标记为 Weights，纹理名 `HoShadowResponse.Weights`，始终以 Endpoints 烘焙四通道。Clone 保留编码，不能把权重直接当最终颜色。
- [HoUnityTools](https://github.com/HollowAmeChan/HoUnityTools) 的可选适配器可登记 `HoShadowResponseAsset` 原资产。该烘焙器输出 1024 × 1 线性 RGBAHalf，按端点采样。登记只提供编辑通路，使用前还要核对目标材质通道和采样位置。Skin Native 使用 Centers，Eye Native 采用解析响应，三阶参数由 HLSL 直接计算。

## ShaderLab 接入

```shaderlab
[Main(GSurface, _, off, off)] _GUI_Surface ("Surface", Float) = 1
[PackedVector(GSurface, Scale_U, Neg4, 4, Scale_V, Neg4, 4,
    Offset_U, Neg1, 1, Offset_V, Neg1, 1)]
_UV ("Scale and Offset", Vector) = (1,1,0,0)
```

[PackedVector](../Editor/ShaderDrawers/ExtraDrawers/Vector/PackedVectorDrawer.cs) 每个分量接受一组标签、建议下界和上界。下划线显示为空格，单独的 `_` 跳过分量。负数写作 `Neg1` 或 `Neg0_5`。上下界相同仅显示数值框，手输值可以超过滑条建议区间。参数仍为原 Vector，不改变 CBUFFER。

- [ShowIf](../Editor/ShaderDrawers/ExtraDecorators/Condition/ShowIfDecorator.cs) 支持颜色 `.rgba` 和向量 `.xyzw` 中的单个分量，例如 `[ShowIf(_Shadow2ndColor.a, Greater, 0)]`。显示条件不会自动关闭着色逻辑。
- [OutlineWidth](../Editor/ShaderDrawers/ExtraDrawers/Numeric/OutlineWidthDrawer.cs) 的三参数形式 `OutlineWidth(group, mode, 1)` 直接编辑像素或局部毫米。两参数形式对非像素值显示时乘 10，写入时除以 10。混合单位的多选会禁用该行。实际单位以 Shader 顶点计算为准。
- [SurfaceBlendMode](../Editor/ShaderDrawers/ExtraDrawers/Enum/SurfaceBlendModeDrawer.cs) 将 Effect 的 0–5 模式显示为三类表面，再为透明表面提供 Alpha、Premultiplied、Additive、Custom。保存值不变，真正的混合和深度同步归材质包。
- Timeline 可用时，[MaterialKeywordToggleTrack](../Runtime/Timeline/MaterialKeywordToggle/MaterialKeywordToggleTrack.cs) 面向带关键字的 Toggle。独立浮点开关、材质队列、Pass 和构建时被剔除的变体需分别处理。

## 本地化

语言偏好为 `HoShader.GUI.Language.English`。每个包在 `Editor/Localization/HoShader.zh-CN.json` 维护自己的词表。按 Shader 所属目录查找最近的词表，缓存随项目导入变化清理。

```json
{"entries":[{"source":"Base Map","translation":"主贴图"},{"source":"描边颜色","translation":"描边颜色","english":"Outline Color"}]}
```

先解析原始属性、提示和按钮，再翻译显示内容。未命中返回原文。属性 ID、枚举值、关键字和曲线数据保持原样。Unity 自带渲染枚举、队列、GPU Instancing 与 GI 控件使用原生行为。

[语言实现](../UnityEditorExtension/Localization.cs) · [面板与曲线验证](https://github.com/HollowAmeChan/HoShader/blob/main/LWGUI/Tests~/README.md) · [来源与授权](../FORK.md)
