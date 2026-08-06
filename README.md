# HoShader

HoShader 是 Shader 实验的中控仓库。仓库根目录不直接作为 Unity Package 使用，而是按渲染管线、用途和项目拆分为多个独立的 UPM 包，便于单独安装、版本管理和复用。

## 当前包

| 包目录 | UPM 包名 | 渲染管线 | 最低 Unity 版本 | 说明 |
| --- | --- | --- | --- | --- |
| [`Gem_BIRP`](./Gem_BIRP) | `com.hoshader.gem-birp` | Built-in Render Pipeline（内置渲染管线） | Unity 2021.3.18f1 | Composite 与 GrabPass Transparent 宝石 Shader |

后续新增包时，请在根目录下创建新的独立文件夹，并为每个包提供自己的 `package.json`、README 和变更记录。包之间应尽量保持独立，避免把某个管线的依赖带入其他包。

## Gem BIRP 当前状态

- 提供 `Crystal Gem Composite` 和 `Crystal Gem Transparent` 两个纯 Built-in RP Shader，不包含 URP/HDRP 兼容层。
- 材质面板由公共 `HoShaderGUI` 驱动，组分标题栏统一提供说明和“默认 / 禁用 / 仅启用此组分”预设。
- “禁用”只把组分主强度或布尔主控归零，仍保留已编译成本；标题栏左侧编译开关关闭后才会移除对应变体代码。
- 可见性、边缘、厚度和视差高度使用独立灰度纹理槽，统一读取 R 通道。
- 透明折射使用 BIRP GrabPass，已修正屏幕坐标、宽高比、边缘采样和预乘透明合成；VR 双眼采样暂未实现。
- 内部裂痕、絮状杂质使用独立主控、强度遮罩和关键词；外部火彩拆为基础 HDR 自发光与默认关闭的高成本光谱折返。

详细设计与后续顺序见 [`Gem_BIRP/Documentation~/TransparentRefractionPlan.md`](./Gem_BIRP/Documentation~/TransparentRefractionPlan.md)。

## 安装 `Gem_BIRP`

### 从本地安装

1. 打开 Unity 2021.3.18f1 或更高版本的项目。
2. 打开 **Window > Package Manager**。
3. 点击左上角的 **+**，选择 **Add package from disk...**。
4. 选择本仓库中的 `Gem_BIRP/package.json`。

### 从 Git 安装

当本仓库推送到 Git 远程仓库后，可在 Package Manager 中使用以下地址。请将地址替换为实际仓库地址：

```text
https://你的Git地址/HoShader.git?path=/Gem_BIRP
```

也可以在项目的 `Packages/manifest.json` 中加入：

```json
{
  "dependencies": {
    "com.hoshader.gem-birp": "https://你的Git地址/HoShader.git?path=/Gem_BIRP"
  }
}
```

## 目录约定

```text
HoShader/
├── README.md                 # 中控仓库说明
└── Gem_BIRP/                 # 一个独立的 UPM 包
    ├── package.json          # UPM 包清单
    ├── README.md             # 包说明与使用约定
    ├── CHANGELOG.md          # 包版本变更记录
    ├── LICENSE.md            # 包许可证
    ├── Runtime/              # 运行时资源
    │   └── Shaders/          # ShaderLab Shader
    └── Documentation~/       # 包文档（可选）
```

## 开发约定

- `Runtime/` 中只放运行时需要的资源；编辑器工具应放在 `Editor/`。
- Shader 名称使用 `HoShader/<用途>/<管线>/...` 的层级，避免与其他包重名。
- 每次发布版本时同步更新 `package.json` 的 `version` 和 `CHANGELOG.md`。
- `Gem_BIRP` 只面向 Built-in Render Pipeline，不承诺 URP 或 HDRP 兼容性。
- Unity `.meta` 文件属于资源 GUID 契约，必须纳入 Git。仓库本机 `.vscode/settings.json` 会在文件树和搜索中隐藏 `.meta`，但 `.vscode/` 本身按当前 `.gitignore` 不提交。

## 本机验证与参考边界

主要验证工程：

```text
D:\Unity_Project\BreakWarudo
Unity 2021.3.45f2
Assets\Hollow\ho宝石shader测试\Scene.unity
```

该工程通过 `file:D:/Unity_Fork/HoShader/Gem_BIRP` 引用本包。当前回归材料为 `普通.mat`、`半透.mat` 和 `lil.mat`，模型集合位于同目录的 `模型资产`。测试工程与资源不属于本仓库，不会随 UPM 包分发。

实现过程对照了以下本机资源：

- 原始 URP 实验：`D:\Unity_Fork\lilPBR\Shaders\crystal_gem_composite_core.hlsl` 与 `crystal_gem_transparent_core.hlsl`。
- Poiyomi：只研究 BIRP GrabPass、折射和面板组织；其本机目录受 Poiyomi EULA 约束，未复制或分发 Shader、预设、纹理和 Editor 代码。
- lilToon 2.3.4：只对照 BIRP 屏幕坐标、Gem 折射和材质组织。当前 HoShader 实现按自身组分契约独立编写。

本仓库当前没有声明通用开源许可证，具体使用与再分发条件以各包的 `LICENSE.md` 为准。

## 兼容性

当前包以 Unity 2021.3.18f1 为最低目标版本，使用 Unity 2021.3 LTS 或更高版本时应优先在目标项目中进行实际材质和平台验证。
