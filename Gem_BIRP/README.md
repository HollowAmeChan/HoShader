# Gem BIRP

`Gem BIRP` 是 HoShader 下用于存放宝石类材质 Shader 尝试的 UPM 包，目标渲染管线为 Unity Built-in Render Pipeline（内置渲染管线）。

最低支持 Unity 版本为 **2021.3.18f1**。本包不针对 URP 或 HDRP 提供兼容保证。

## 包信息

- UPM 包名：`com.hoshader.gem-birp`
- 当前版本：`0.1.0`
- 最低 Unity：`2021.3.18f1`
- 运行时目录：`Runtime/`

## 安装

在 Unity 的 **Window > Package Manager** 中选择 **+ > Add package from disk...**，然后选中本目录下的 `package.json`。

本包位于 HoShader 中控仓库的子目录。仓库发布到 Git 后，可以使用带路径参数的 Git URL 安装：

```text
https://你的Git地址/HoShader.git?path=/Gem_BIRP
```

## 示例 Shader

当前包提供一个基础示例：

```text
HoShader/Gem/BIRP/Gemstone
```

文件位于 `Runtime/Shaders/Gemstone.shader`。它使用 Built-in Render Pipeline 的 Surface Shader，包含基础颜色、金属度、光滑度、环境反射和菲涅耳边缘光等参数，可作为后续宝石 Shader 实验的起点。

使用方式：

1. 在 Project 窗口中创建 Material。
2. 将 Shader 设置为 **HoShader > Gem > BIRP > Gemstone**。
3. 根据模型、光照和目标平台调整材质参数。

示例 Shader 不代表最终的艺术或技术方案。后续实验可以在 `Runtime/Shaders/` 下按功能拆分文件，并在本 README 或 `CHANGELOG.md` 中记录重要变化。

## 开发约定

- Shader 名称统一使用 `HoShader/<用途>/<管线>/...` 前缀。
- 仅依赖 Built-in Render Pipeline 可用的 ShaderLab、Surface Shader 和内置宏。
- 新增运行时资源放在 `Runtime/`；编辑器脚本放在 `Editor/`。
- 修改包版本时，同时更新 `package.json` 和 `CHANGELOG.md`。

## 已知限制

- 示例依赖场景中的反射探针或天空盒；没有环境反射时，反射效果会比较弱。
- Surface Shader 会由 Unity 针对目标平台生成变体，复杂实验应在实际目标平台上检查编译和性能。

