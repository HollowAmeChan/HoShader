# HoShader Skin URP：两级 LUT 原型

目标 Unity 6000.3 / 标准 URP 17.3.0。Shader `HoShader/Skin/URP/Skin`。当前实现的是美术可控皮肤明暗，尚非完整皮肤商品。

## 当前实现

```text
Ndiff·L → 0–1 受光等级
  × 接收阴影可见性 × AO 推影
  → 255×1 Curve LUT
  → 256×64 Skin Response LUT
  → 分项直接 diffuse / specular + GI / reflection probe
  → 雾
```

每盏逐像素灯独立使用方向、距离衰减和阴影。Forward+ 另处理附加方向光；Deferred 使用 forward-only 路径。没有 GBuffer Pass 和 Ho 全局纹理采样。

Skin LUT 的 X 是曲线后的阴影等级，Y 为 `Skin Response Weight`。当前内置色表的 Y 增加连续柔化和明暗交界暖色，是自有艺术响应，不是测量的散射半径或真实扩散 Profile。主贴图控制肤色；灯光亮度不改变 LUT 坐标形状。

最暗色表端点被从每盏直接光的响应中扣除，防止一个自定义色表的非零暗色随附加光反复加亮。间接照明可以承载该暗色，但没有无源照明底色。高光不经过阴影曲线。

## 使用顺序

1. 用本 Shader 创建材质，指定 Base Map 和切线空间 Normal Map。
2. 调 Smoothness 和 Diffuse Normal Strength，得到合适的表面与低频漫反射法线。
3. 展开阴影曲线，点击“创建独立可编辑曲线”，保存到项目 `Assets`。
4. 在同一材质面板编辑曲线，或者选 Linear / Soft / Three Bands 预设。
5. 调 Skin Response Weight 改变暖色响应；默认第二级 LUT 已内置。
6. 添加灰度 AO 图，通过 AO → Shadow Grade 调阴影分布，通过 Occlusion Strength 单独调 GI 遮蔽。
7. 用 Debug View 确认 AO、阴影、曲线输入/输出与 diffuse 的关系。

直接拖入外部 LUT 也可使用，但只有由 Skin Shadow Curve 资产生成的曲线纹理才能在面板编辑曲线。没有 LUT 资源时有保守的自有解析回退；它不是新增第三层效果。

## 对照场景

Tools → HoShader → Skin → Create LUT Comparison Scene 可在项目 Assets 中生成三颗基础球体，分别使用 Linear、Soft、Three Bands 曲线，材质/曲线也生成到同一个独立文件夹。它使用当前项目的 URP 配置，不改全局 Renderer。保存当前场景后再创建，文件夹名称自动避免覆盖。

此场景方便验证明暗分布与编辑曲线，不是商业角色模型或最终人物画面。

## 曲线资产的持久化与共享

`SkinShadowCurve` 是纯数据 ScriptableObject，不进行运行时更新。资产中保存曲线和 255×1 RHalf 纹理子资产，材质直接引用纹理。构建不需要编辑器生成代码，纹理随材质依赖进入构建。

可以通过 Assets → Create → HoShader → Skin Shadow Curve 创建资产，或从材质面板复制当前曲线。包内默认曲线只读，Project 内曲线可共享；编辑共享曲线会影响所有引用它的材质，面板有说明。创建副本后引用新纹理即可独立控制。

烘焙采样为 `i/254`，端点固定 0/1；采样值 Clamp 到 0–1 并限制单调递增。越界/非单调曲线的烘焙结果会被约束，以灰度预览为准。纹理线性、Clamp、Bilinear、无 mip；Shader 使用 texel-center 坐标。Undo/Redo 会根据恢复后的曲线重建纹理。

曲线和纹理生成后标记为待保存资产；正常保存项目资产即可持久化。材质改变不会每帧烘焙。

## 参数职责

| 属性 | 作用 |
| --- | --- |
| `_OcclusionMap` R | AO 可见性，白/1 无遮蔽，黑/0 完全遮蔽；sRGB Off |
| `_OcclusionStrength` | GI AO，独立于推影强度 |
| `_AOToShadowStrength` | 将 AO 图并入第一级 LUT 之前的等级 |
| `_SSAOToShadowStrength` | 可选把原生 URP SSAO 并入等级，默认 0 |
| `_ReceiveShadows` | 接收阴影影响，0 为美术禁用阴影，1 为完整接收 |
| `_DiffuseNormalStrength` | 在几何与贴图法线间调整 diffuse 法线，高光保留完整法线 |
| `_ShadowCurveLUT` | 255×1 的综合等级重映射 |
| `_SkinResponseLUT` | 内置二维皮肤明暗响应 |
| `_SkinResponseWeight` | 选择第二层 Y 轴，范围 0–1 |
| `_SkinDebugMode` | Lit / AO / Shadow / Input / Curve / Response / Direct Diffuse / Indirect Diffuse / Specular |

默认原生 SSAO 的照明强度按 URP 设置消费。额外开启 SSAO 推影，会同时有分区与照明遮蔽两种作用，应主动调强度。默认 Rim 关闭，仅保留骨架材质兼容；它不属于两级 diffuse。

附加灯为 per-vertex 时仅提供顶点 diffuse 降级，不对这些灯逐像素查表或做高光；完整效果建议 per-pixel。

## 文件组织

- `Runtime/Shaders/SkinUrp.shader`：入口、关键词、固定 Pass。
- `skin_urp_input.hlsl`：共享固定 UnityPerMaterial 与纹理声明。
- `skin_urp_core.hlsl`：Forward 输入、法线和片元入口。
- `skin_urp_lighting.hlsl`：两级 LUT、原生 URP 多灯、GI/AO、分项输出。
- `Runtime/SkinShadowCurve.cs`：曲线数据，无更新函数。
- `Runtime/Luts`：自有默认曲线与预制二维色表。
- `Editor/SkinLutAssets.cs`：资产烘焙、独立副本、默认资源开发生成入口。
- `SkinShadowCurveEditor.cs`：曲线与灰度预览；`SkinMaterialUtility.cs`：默认图与关键词同步。
- `Tests~/Editor`：可复制到一次性验证工程的真实资产/渲染检查，不随包自动导入。

默认图生成菜单 Tools → HoShader → Skin → Generate Package Default LUTs 仅供维护包时使用；用户安装后已有预制资源。Editor 类型保持 `HoShader.SkinURP.Editor`，Runtime 数据位于 `HoShader.SkinURP`，不与 Gem 包冲突。

## Pass 与兼容边界

| Pass | LightMode |
| --- | --- |
| ForwardLit | UniversalForwardOnly |
| ShadowCaster | ShadowCaster |
| DepthOnly | DepthOnly |
| DepthNormals | DepthNormalsOnly |
| Meta | Meta |

DepthNormals 使用基础法线贴图，与 Forward 高光法线一致；Meta 不把 LUT 阴影或透射烘成 Emission。SRP Batcher 材质常量缓冲固定，各 Pass 布局一致。

当前目标支持实时主/附加光、阴影、Lightmap/Shadowmask、SH、反射探针、雾、原生 SSAO 输入和 Light Layers/Cookies 的原生入口。实际验证范围按测试记录，不以声明关键词替代平台验证。

尚未实现：双瓣高光、Thinness 透射、微法线/毛孔、Wetness、MotionVectors、APV 和 HoURP 扩展。DOTS/XR/移动/其他图形 API 未完成验收。2D Renderer、透明皮肤与 DBuffer Decal 不在当前范围。

两级 LUT 重映射已存在的阴影软边，不进行空间模糊。写实皮肤效果还需要实际人物模型、纹理和后续组分对比。

## 验证方法

本地工程 `_Release/_UnityTest/SkinURPValidation` 以 file 路径引用包。将 `Tests~/Editor` 两个脚本复制到工程 `Assets/Editor`，用 Unity batchmode `-executeMethod SkinLutValidation.Run` 启动。

检查包括曲线格式/端点/单调性、Undo/Redo、资产重导入、渲染中的 AO 推影和曲线变化、原生接收阴影、附加光贡献、关灯无 LUT 发光，以及 Shader/面板/SRP Batcher 声明契约。渲染目标分别配置 Forward、Forward+、Deferred。检查日志与 GPU 图片必须共同确认，不能只看一个 PASS 字符串。

### 本轮记录（2026-10-01）

Unity 6000.3.15f1 / 标准 URP 17.3.0 / Windows 编辑器 GPU：Forward、Forward+、Deferred 的渲染检查通过；曲线、AO 推影、接收阴影、附加灯、无源发光、Undo/Redo、资产重导入通过。Shader 编译无错误，面板绑定与 20 个非纹理属性的 SRP Batcher 声明检查通过。Windows x64 开发播放器构建与 D3D11 实际离屏渲染也通过，材质的 255×1 曲线与 256×64 响应纹理均随构建加载。检查源见 Tests~，研发记录见仓库 docs/skin-urp/05-两级LUT原型与验证.md。
