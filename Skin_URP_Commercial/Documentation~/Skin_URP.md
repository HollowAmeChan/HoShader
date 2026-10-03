# HoShader Skin URP：阴影模块

目标 Unity 6000.3 / 标准 URP 17.3.0。Shader：`HoShader/Skin/URP/Skin`。当前已实现阴影模块、双瓣高光/油脂和可选 Rim/RimShade，仍是开发原型；透射、毛孔等组分尚未完成。

## 使用

材质面板的“阴影”是一块固定模块：

- 阴影渐变：使用 Unity 原生 Gradient 颜色条编辑器改变明暗分布。
- 色表：自然 / 柔和 / 风格化，以及六套低饱和的微红、柔金、冷灰、米棕、灰青、灰紫；也可使用自定义 PNG。
- 冷暖配色：选择色表 Y 轴，0 冷、1 暖；不改变柔化程度。
- AO 与接收阴影：进入曲线前的受光等级。

渐变直接编辑，无需另建或指定资产。生成的 255×1 纹理默认隐藏，点击“资源”才显示引用；那里也可以指定自定义第二层色表。选择“自定义”会清空第二层 LUT，空槽经过校验、保存和重导入也不会回填预设；未指定图时只保留第一层灰度变化。“高级”只收纳漫反射法线与可选 SSAO 推影参数，没有默认展开的解释框或生成纹理预览。

## 两层资源

第一层为材质自己的隐式资源：Gradient 设置和 RHalf 纹理都挂在 `.mat` 内，材质仍是主资产。保存、重导入、复制和构建都会带上资源；复制材质后独立编辑。编辑器会处理之前原型的独立曲线引用，迁移时复制曲线数据到材质，不修改原来的项目曲线文件。

第二层为共享的预制图片：

- `Runtime/Luts/SkinShadow_Natural.png`
- `Runtime/Luts/SkinShadow_Soft.png`
- `Runtime/Luts/SkinShadow_Stylized.png`
- `Runtime/Luts/SkinShadow_Rose.png`（微红）
- `Runtime/Luts/SkinShadow_Golden.png`（柔金）
- `Runtime/Luts/SkinShadow_Pearl.png`（冷灰）
- `Runtime/Luts/SkinShadow_Beige.png`（米棕）
- `Runtime/Luts/SkinShadow_Sage.png`（灰青）
- `Runtime/Luts/SkinShadow_Mauve.png`（灰紫）

每张 256×64、RGB 每通道 16-bit；横轴从深影到亮部，纵轴从冷到暖。图片没有死黑或纯白区，暗端保留颜色。色点之间使用保持单调的连续三次插值，避免在每个色点反复变平。图片是固定文件，用户操作不会重新生成它们；维护脚本在 Tools~ 中。

预制 PNG 保留 sRGB 编码数值，导入格式固定为 RGBA64、sRGB Off、Clamp、Bilinear、无 mip、无压缩。RGBA64 无硬件 sRGB 采样格式，因此 Linear 项目由 Shader 显式转换，Gamma 项目直接使用数值。编码由 .meta 标记和材质隐藏属性自动管理，不增加面板选项。普通自定义 sRGB PNG 继续走硬件转换，避免重复解码；运行时直接替换纹理时也需同步 `_SkinResponseManualSRGB`（预制色表为 1，普通 sRGB RGB8 为 0）。

新增六套以自然肤色的细微变化为目标：阴影仅轻微偏红/金/灰/青/紫，中间调与亮部保持低饱和。原三张资源保持原样。Tools → HoShader → Skin → Create Palette Comparison Scene 可生成九套色表的同灯光冷暖对照，每组左冷右暖。

第一层按渐变颜色的亮度生成 255×1 等级数据，第二层负责最终阴影配色；透明度不作为裁剪输入。渐变端点按用户编辑值保存，不强制黑白或强制单调。第一层纹理为线性数据，sRGB 不参与曲线等级。LUT 尺寸与采样参数显式存入固定 UnityPerMaterial。

两层均使用显式线性 Clamp 采样与像素中心坐标，256 宽不会把阴影限制为 256 个离散输出等级。该轮色带修正保持第一层 255×1 RHalf 与第二层宽度不变。

## 光照职责

```text
Ndiff·L + 接收阴影 + AO
  → 材质内阴影曲线
  → PNG 色表（X 阴影等级，Y 冷暖配色）
  → 受场景灯光颜色/距离影响的 diffuse
```

暗端不再被从色表响应中扣除，也不再把完全遮挡的 diffuse 硬截为死黑。这是美术控制的阴影配色，与 UTS/lilToon 的彩色暗部用途接近；高光仍独立接收实际阴影。没有灯光能量时不会出现 LUT 自发光。

AO 推动阴影等级和 AO 遮蔽 GI 保留不同控制。原生 SSAO 推影默认关闭。Y 轴不表示曲率、扩散半径或法线模糊，整套模块不进行屏幕空间扩散。

## 实现与验证

`SkinLutAssets.MaterialCurve` 管理材质子资源，`SkinMaterialPostprocessor` 处理导入/复制后的资源归属，`SkinShadowCurveEditor` 内联编辑曲线，`SkinUrpShaderGUI` 绘制单一阴影界面。

Pass 为 UniversalForwardOnly、ShadowCaster、DepthOnly、DepthNormalsOnly、Meta。标准 URP 光照、GI/反射探针、基础法线和雾仍独立接入，不依赖 HoURP/lilToon。

Tools → HoShader → Skin → Create LUT Comparison Scene 生成对照场景：自然暖色、自然冷色、柔和暖色使用相同阴影曲线。场景仅含 Unity 基本几何体和自有材质。

独立验证工程检查材质子资源归属、复制独立性、Undo/Redo、重导入、PNG 颜色/导入设置、Forward/Forward+/Deferred、AO/阴影、多灯和播放器。具体记录见仓库 docs/skin-urp。

当前高光使用双瓣；厚度透射、毛孔、Wetness、MotionVectors、APV 和专用扩展适配仍待后续。基本几何体不代表人物效果或性能验收。

## 高光与油脂

“高光与油脂”面板提供皮肤光滑度、油脂量、油脂锐度。光滑度图和油脂图均读取 R 通道，作为标量的乘法遮罩，按线性数据导入（sRGB Off）；缺图为白色。额头/鼻尖等局部可增加油脂权重，脸颊可保持宽瓣为主。

两瓣使用同一非金属 F0 和同一着色法线，按 `(1-w)*wide + w*narrow` 混合，权重总和为 1。它们不是额外 clear coat。宽瓣光滑度由现有 `_Smoothness` 保留；油脂锐度在宽瓣基础上提高窄瓣光滑度，最高限制 0.95，避免零粗糙度奇点。零油脂或零锐度可回到单瓣。

直接光和反射探针使用相同权重、光滑度与高光强度；高光不经过皮肤阴影色表。基础 diffuse 的能量缩减只进行一次，不因第二瓣重复扣减。

高级折叠中有高光强度和高光抗锯齿。抗锯齿复用 Unity Core 的几何法线方差过滤，随屏幕法线变化增加有效粗糙度；它不是未来毛孔贴图的完整 Toksvig/方差 mip 工作流。Debug 新增 DirectSpecular、IndirectSpecular、OilMask、Roughness（R 宽瓣/G 窄瓣）。

Tools → HoShader → Skin → Create Specular Comparison Scene 生成单宽瓣、平衡、油脂较强三个材质球。人物参考只用于本地验证工程，不作为样例资产分发。

## 厚度预留

`skin_urp_thickness.hlsl` 保留类型与 provider 宏。输入区分艺术薄度、真实米值、有效性；默认无输入。Rim/RimShade 可选择使用有效的艺术薄度，基础版本不新增厚度采样或透射。安装 Ho Feature 不会自动接通接口。

## 边缘光与暗边

“边缘效果”中 Rim、RimShade 各有独立编译开关，默认都关闭。关闭后对应片元运算和遮罩采样从变体中移除；材质常量布局保持固定。常用界面只展示遮罩/强度、颜色、范围和柔化，高级参数折叠。

Rim 根据视线与法线的夹角形成边缘带，按每盏 URP 像素灯的颜色、距离衰减、方向和阴影累加。高级设置可控制法线影响、肤色混合、受光侧和背光侧；背光颜色/范围独立，背光强度默认为零。方向影响为零时只剩视角边缘，背光侧也关闭。受光影响为 1 时无灯不会发光；降低受光影响会加入一次不受灯光的边缘分量，附加灯不会重复添加它。顶点附加灯仍只贡献基础 diffuse，不计算方向 Rim。

RimShade 使用同类视角边缘带，只乘到直接与间接 diffuse，随后再合成高光和 Rim。颜色 Alpha 控制暗边权重，Rim 颜色 Alpha 控制边缘光强度。两张遮罩都读取 R，线性导入（sRGB Off）、缺图白色，并沿用基础 UV。

薄度影响默认零。将来 provider 返回有效输入时，薄度越高可增强 Rim 的保留权重、削弱暗边；未接入 provider 时，即使影响设为 1 也保持原效果。米值暂不参与扩散计算，背光是美术近似。

Tools → HoShader → Skin → Create Rim Comparison Scene 生成 Off、Rim、RimShade、Both 四个材质球。分项调试增加 Rim（最终边缘光贡献）、RimShadeMask（暗边权重）。
