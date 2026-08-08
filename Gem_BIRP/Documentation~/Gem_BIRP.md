# Gem BIRP 文档

`Gem BIRP` 面向 Unity Built-in Render Pipeline，集中收录宝石材质的 Shader 实验。

当前已迁移 Composite 和 Transparent 两个版本。

## 资源位置

- Shader：`Runtime/Shaders/`
- Composite 入口：`Runtime/Shaders/CrystalGemComposite.shader`
- Transparent 入口：`Runtime/Shaders/CrystalGemTransparent.shader`
- BIRP 核心实现：`Runtime/Shaders/crystal_gem_composite_core.hlsl`
- 公共材质 UI：`Editor/HoShaderGUI.cs`
- 语言目录：`Editor/HoShaderLanguage.cs`
- Composite 材质 UI：`Editor/GemCompositeShaderGUI.cs`
- Transparent 材质 UI：`Editor/GemTransparentShaderGUI.cs`
- 包清单：`package.json`
- 变更记录：`CHANGELOG.md`

## 本机参考源码

- lilToon 2.3.4：`D:\Unity_Fork\jp.lilxyzw.liltoon-2.3.4`
  - 折射核心：`Shader/Includes/lil_common_frag.hlsl`
- Poiyomi Pro 9.3.37：`D:\Unity_Project\BreakWarudo\Assets\_PoiyomiShaders`
  - 包版本：`package.json`
  - 旧版 GrabPass 折射参考：`Shaders/7.3/Pro/Includes/CGI_PoiGrab.cginc`

引用这些源码时应记录具体版本和文件，不把包内保留的旧版实现当作当前版本设计。

## 最低版本

Unity 2021.3.18f1。

## 组分编译开关

Composite 材质面板可以独立编译内部场与发光、MatCap、动态絮状。关闭组分后，材质会同步对应的本地 Shader 关键字，从 ForwardLit 片元变体中移除相关实现。

## UI 多语言

UI 文本使用稳定 key 访问 `HoShaderLanguage` 的中英文词条。分组、组分说明和属性标签不允许再以另一种语言的显示文本作为字典 key；新增 UI 文本时先在语言目录登记 key，再在 ShaderGUI 中引用。Inspector 顶部的 `中` / `EN` 切换保存在 `EditorPrefs`，两个 ShaderGUI 共用同一语言设置。

## Transparent UI 结构

Transparent 材质 Inspector 按以下五个顶层面板组织：

- 表面：表面、法线、次级法线。
- 透明：屏幕折射、双面。
- 光照：主体光照、阴影、补光1、补光2、反射、高光。
- 宝石光学：MatCap、絮状杂质、内部焦散、内部光隙、火彩、闪烁。
- 渲染设置：剔除和标准材质设置。

补光2使用与补光1相同的补光算法，但拥有独立参数；它不读取或插值补光1的运行时参数。两者只在 Shader 默认值上有所区别。

## 专项规划

- [透明折射与组分规划](TransparentRefractionPlan.md)：透明版本的折射、视差、内部絮状、内部场和外部火彩拆分方案。
