# HoShader Gem BIRP

HoShader Gem BIRP is a transparent gemstone Shader package for Unity Built-in Render Pipeline.

Author: `Hollow`

![Gem preset overview](Documentation~/GemPresetShowcase.png)

- Package: `com.hoshader.gem-birp`
- Version: `0.10.0`
- Minimum Unity: `2021.3.18f1`
- Shader: `Ho/Gem/BIRP/Crystal Gem Transparent`

Install it from Unity Package Manager with **Add package from disk...**, then select this folder's `package.json`.

The complete user guide is in [`Documentation~/Gem_BIRP.md`](Documentation~/Gem_BIRP.md). 

The Package Manager also provides a **Gem Preset Showcase** sample scene containing every bundled preset.

---

# HoShader Gem BIRP（中文）

HoShader Gem BIRP 是面向 Unity Built-in Render Pipeline 的透明宝石 Shader 包。

作者：`Hollow`

- 包名：`com.hoshader.gem-birp`
- 版本：`0.10.0`
- 最低 Unity：`2021.3.18f1`
- Shader：`Ho/Gem/BIRP/Crystal Gem Transparent`

在 Unity Package Manager 中选择 **Add package from disk...**，然后选择本目录的 `package.json` 即可安装。

完整用户手册位于 [`Documentation~/Gem_BIRP.md`](Documentation~/Gem_BIRP.md)

Package Manager 同时提供 **Gem Preset Showcase** 示例场景，其中包含包内的全部宝石预设。

MatCap 强度遮罩的 R 通道控制混合贡献，Add／Multiply／Screen 均以黑色为无贡献、白色为完整原效果，支持独立 ST。隔离 GPU 回归见 `Tests~/GemMatCapMaskChecks.cs`（6000.3.15f1／D3D12，30 项断言）。
