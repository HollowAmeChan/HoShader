# Gem BIRP 文档

`Gem BIRP` 面向 Unity Built-in Render Pipeline，集中收录宝石材质的 Shader 实验。

当前已迁移 Composite 版本；Transparent 版本暂未加入。

## 资源位置

- Shader：`Runtime/Shaders/`
- Composite 入口：`Runtime/Shaders/CrystalGemComposite.shader`
- BIRP 兼容层：`Runtime/Shaders/Gem_BIRP_Compat.cginc`
- 公共材质 UI：`Editor/HoShaderGUI.cs`
- Composite 材质 UI：`Editor/GemCompositeShaderGUI.cs`
- 包清单：`package.json`
- 变更记录：`CHANGELOG.md`

## 最低版本

Unity 2021.3.18f1。

## 组分编译开关

Composite 材质面板可以独立编译内部场与发光、MatCap、动态絮状。关闭组分后，材质会同步对应的本地 Shader 关键字，从 ForwardLit 片元变体中移除相关实现。
