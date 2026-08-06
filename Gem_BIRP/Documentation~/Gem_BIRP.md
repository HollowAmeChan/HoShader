# Gem BIRP 文档

`Gem BIRP` 面向 Unity Built-in Render Pipeline，集中收录宝石材质的 Shader 实验。

当前已迁移 Composite 和 Transparent 两个版本。

## 资源位置

- Shader：`Runtime/Shaders/`
- Composite 入口：`Runtime/Shaders/CrystalGemComposite.shader`
- Transparent 入口：`Runtime/Shaders/CrystalGemTransparent.shader`
- BIRP 核心实现：`Runtime/Shaders/crystal_gem_composite_core.hlsl`
- 公共材质 UI：`Editor/HoShaderGUI.cs`
- Composite 材质 UI：`Editor/GemCompositeShaderGUI.cs`
- Transparent 材质 UI：`Editor/GemTransparentShaderGUI.cs`
- 包清单：`package.json`
- 变更记录：`CHANGELOG.md`

## 最低版本

Unity 2021.3.18f1。

## 组分编译开关

Composite 材质面板可以独立编译内部场与发光、MatCap、动态絮状。关闭组分后，材质会同步对应的本地 Shader 关键字，从 ForwardLit 片元变体中移除相关实现。

## 专项规划

- [透明折射与组分规划](TransparentRefractionPlan.md)：透明版本的折射、视差、内部絮状、内部场和外部火彩拆分方案。
