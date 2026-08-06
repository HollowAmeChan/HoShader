# Gem BIRP

`Gem BIRP` 是 HoShader 下用于存放宝石类材质 Shader 尝试的 UPM 包，目标渲染管线为 Unity Built-in Render Pipeline（内置渲染管线）。

最低支持 Unity 版本为 **2021.3.18f1**。本包不针对 URP 或 HDRP 提供兼容保证。

## 包信息

- UPM 包名：`com.hoshader.gem-birp`
- 当前版本：`0.5.0`
- 最低 Unity：`2021.3.18f1`
- 运行时目录：`Runtime/`

## 安装

在 Unity 的 **Window > Package Manager** 中选择 **+ > Add package from disk...**，然后选中本目录下的 `package.json`。

本包位于 HoShader 中控仓库的子目录。仓库发布到 Git 后，可以使用带路径参数的 Git URL 安装：

```text
https://你的Git地址/HoShader.git?path=/Gem_BIRP
```

## Composite Shader

当前包提供从原 URP 宝石核心移植到 Built-in Render Pipeline 的 Composite Shader：

```text
HoShader/Gem/BIRP/Crystal Gem Composite
```

文件位于 `Runtime/Shaders/CrystalGemComposite.shader`，核心实现位于同目录的 `crystal_gem_composite_core.hlsl`。它保留了原核心中的表面遮罩、法线、内部场、辉光、MatCap、动态絮状、阴影处理、高光和反射等效果。

使用方式：

1. 在 Project 窗口中创建 Material。
2. 将 Shader 设置为 **HoShader > Gem > BIRP > Crystal Gem Composite**。
3. 根据模型、光照和目标平台调整材质参数。

透明版本入口：

```text
HoShader/Gem/BIRP/Crystal Gem Transparent
```

透明版本参考原仓库的屏幕空间折射、RGB 色散、反射、内部场、动态絮状和火彩。BIRP 版本通过 `GrabPass` 采样背景，不依赖 URP 的 `_CameraOpaqueTexture`；透明 Shader 使用单个双面 Pass，并通过 `SV_IsFrontFace` 处理背面贡献。

## 材质面板

Composite Shader 带有独立的中文材质面板，不依赖 lilPBR 编辑器代码。面板沿用原仓库的顶层与二级折叠结构，并参考 HoUnityTools 的中性 `helpBox` 面板格式；强调色只出现在面板标题。参数按表面、表面预处理、内部场与发光、MatCap、动态絮状、环境光、直接光与阴影、高光、反射和高级设置分组。

可选组分标题左侧的复选框是编译开关。当前支持内部场与发光、MatCap、动态絮状；关闭后对应代码不会进入该材质使用的 ForwardLit 片元变体。

公共面板基础位于 `Editor/HoShaderGUI.cs`，提供嵌套折叠、纹理行、Vector3、多材质关键字同步和高级材质设置。具体面板位于 `Editor/GemCompositeShaderGUI.cs`，这些代码仅在 Unity Editor 中编译，不会进入玩家构建。

## 迁移说明

- 不包含 SSAO。相关 URP 接口已移除，环境光不会读取屏幕空间 AO。
- 反射降级为 Built-in 的当前反射探针 `unity_SpecCube0`，不支持 URP 的反射探针 Atlas、混合和盒投影接口。
- 光照使用 Built-in 主光源，并在 `VERTEXLIGHT_ON` 变体中读取顶点附加光。
- ShadowCaster 和基础阴影采样已改为 Built-in 接口，阴影效果需要在目标项目中实际检查。
- 透明版本使用 BIRP `GrabPass`，背景采样会增加一次屏幕拷贝，复杂场景应实际检查性能。

后续实验可以在 `Runtime/Shaders/` 下继续拆分文件，并在本 README 或 `CHANGELOG.md` 中记录重要变化。

## 开发约定

- Shader 名称统一使用 `HoShader/<用途>/<管线>/...` 前缀。
- 仅依赖 Built-in Render Pipeline 可用的 ShaderLab、Surface Shader 和内置宏。
- 新增运行时资源放在 `Runtime/`；编辑器脚本放在 `Editor/`。
- 修改包版本时，同时更新 `package.json` 和 `CHANGELOG.md`。

## 已知限制

- 示例依赖场景中的反射探针或天空盒；没有环境反射时，反射效果会比较弱。
- 当前为手写多 Pass Shader，Unity 会针对目标平台生成较多变体；复杂实验应在实际目标平台上检查编译和性能。

## 开发规划

透明版本的折射与组分拆分规划见 [`Documentation~/TransparentRefractionPlan.md`](Documentation~/TransparentRefractionPlan.md)。
