# Crystal Gem Transparent · Built-in

[中英参数手册](Gem_BIRP.md) · [纹理通道](Gem_BIRP.md#3-纹理通道约定) · [开销与限制](Gem_BIRP.md#4-性能与限制) · [Shader](../Runtime/Shaders/CrystalGemTransparent.shader)

Unity 2021.3.18f1 起，Built-in 渲染管线。包提供 `Ho/Gem/BIRP/Crystal Gem Transparent`。固定双面绘制，使用屏幕背景折射。适合需要在镜头距离内读出切面、内部光隙和火彩的饰品。

[![同一光照下的预设展示场景，点击查看原图](GemPresetShowcase.png)](GemPresetShowcase.png)

## 材质与数据

| 画面目标 | 主要输入 | 判断依据 |
| --- | --- | --- |
| 表面与轮廓 | 主贴图 RGB、可见性遮罩 R、切线空间法线和球形法线混合 | 可见性同时影响透明覆盖、背面混合与描边。次级法线改变切面明暗，几何轮廓保持原状。 |
| 折射与厚度感 | 屏幕偏移、折射率、背景与视口 | `ForwardTransparent` 前捕获 `_GemBackgroundTexture`。检查背景内容、透明物排序与偏移，背景全黑会产生黑色折射。 |
| 背面层次 | 第二次抓屏、背面强度与明暗分离 | `BackfaceTransparent` 读取此前合成结果。先用背面输入预览确认信号，再判断混合强度。 |
| 镜头运动下的细闪 | 切面法线、正背面尺度、Flake、光隙噪声与火彩 | Flake 自身无需额外纹理。要区分高光、内部焦散和色散，逐项关闭贡献对照。 |
| 描边与投影 | `Outline`、`ShadowCaster`、描边修正顶点色 | 可从 [HoTools](https://github.com/HollowAmeChan/HoTools) 准备描边数据。额外描边增加绘制。 |

## 预设与对照

Package Manager 的 **Gem Preset Showcase** 样例包含[对照场景](../Samples~/Gem%20Preset%20Showcase/Scenes/GemPresetShowcase.unity)。导入样例会将资源复制到 `Assets/Samples`。展示场景附有 BIRP Post Processing 的 Bloom 设置，比较材质本身时保持曝光、背景与 Bloom 一致。

[English reference](Gem_BIRP.md#hoshader-gem-birp-user-guide-english) · [Texture channels](Gem_BIRP.md#3-texture-channel-contract) · [Troubleshooting](Gem_BIRP.md#5-troubleshooting)
