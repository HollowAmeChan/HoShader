# Shadow Ramp 资产与编辑

ShadowRamp 使用 LWGUI 的预览、选择、Create、Clone、Edit、Save 和 Discard。新建曲线为四条 Unity AnimationCurve，烘焙为线性 RGBAHalf Texture2D 子资产；材质只引用纹理。编辑、保存和 Undo 保持同一个纹理 GUID/localID，不转存为 PNG8。

## 格式

- Color：各 Shader 原生颜色/可见度 Ramp。原生 Cloth、Hair、Skin 的采样约定保留。
- Weights：R/G/B 为三路受光权重，A 为边界权重。独立法线、Receive、AO 和空间贴图决定各路坐标，颜色继续由材质输入组合。没有旧的三段 border/blur 面板。
- Commercial Skin：二维颜色 Palette 与材质自有的 RHalf 标量曲线。二维色板不能当作一维曲线处理。

Weights 使用端点烘焙和采样，Clone 保持格式；Create 默认原生 Color。Response Enabled 只在权重模式出现，不增加 Shader keyword。关闭的中性响应可在编辑后显式启用。

纹理内部的 `HoShadowResponse.Weights` 是跨包格式标记；可移动或重命名曲线的外层资产，不修改内部纹理标记。包内 PNG 预设保持只读，克隆到 Assets 后编辑。

## 目录与共享

选择器收录家族预设目录和当前 Ramp 所在目录，包括已注册提供器的曲线子资产。Clone 默认放在当前可写资源旁，保存对话框允许选择其他 Assets 目录。

角色专用曲线位于原 Tex/TEX/Textures 归属下的 ShadowRamps，相同形状在同一归属下共享。旁边的 `.asset.recipe.json` 记录初始来源与使用者；后续编辑以曲线资产为准。空间颜色、SDF 和遮罩继续引用原文件及原导入编码。

已有 66 份角色曲线、3 份共享中性预设和 17 份 Effect 曲线。Effect 位于 `Assets/HoShadowCurves/Effect/Tex`。Hair 三张、Skin 两张原生 Ramp 与 Commercial Skin 九张色板继续保留。

## 持久依赖

LWGUI 的原生曲线资产/存储和 HoUnityTools 的 HoShadowResponseAsset、Baker、资产 Inspector 及可选提供器仍是日常编辑功能。Effect 既有资产引用这些脚本 GUID，不能随一次性工具一起删除。没有 GUI 框架时，原生 Texture2D 子资产仍供材质渲染。

旧材质换代与 Ramp 恢复已经完成。专用执行器、计划生成、批次切换与历史数据恢复测试已删除；旧代码保存在 Git 历史，工程曲线、来源配方和外部备份保留。

极窄过渡和硬阶跃受双线性 LUT 分辨率限制。曲线保存原始关键点，有限纹理采样的局部边界误差不等于整个旧照明管线逐像素等价。
