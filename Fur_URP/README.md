# HoShader Fur URP

**[功能与参数](Documentation~/index.md)** · [材质选型](https://github.com/HollowAmeChan/HoShader/blob/main/Documentation~/materials.md) · [安装包](https://github.com/HollowAmeChan/HoShader/releases)

`Ho/Fur/URP/Fuzz` 以普通网格和程序化 Shell 生成短绒毛。材质控制密度、毛长、流向、弯曲、根尖色及纤维受光。当前版本为桌面几何着色器原型，需要 Shader Model 5 与 Geometry Shader 支持。

[DCC 输入与调试](Documentation~/Fuzz_URP.md) · [对照场景生成器](Editor/FuzzDemoScene.cs) · [材质参数](Documentation~/MaterialContract.json)

**环境**　Unity 6000.3，URP 17.3.0。可选 [HoShader LWGUI](https://github.com/HollowAmeChan/HoShader/blob/main/LWGUI/Documentation~/index.md) 1.41.6 至 2.0 前的版本。没有兼容版时，主材质使用原生属性面板，保留编辑器状态同步。
