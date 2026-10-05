# HoShader

HoShader 是 Shader 实验的中控仓库。仓库根目录不直接作为 Unity Package 使用，而是按渲染管线、用途和项目拆分为多个独立的 UPM 包，便于单独安装、版本管理和复用。

## 当前包

| 包目录 | UPM 包名 | 渲染管线 | 最低 Unity 版本 | 说明 |
| --- | --- | --- | --- | --- |
| [`Gem_BIRP`](./Gem_BIRP) | `com.hoshader.gem-birp` | Built-in Render Pipeline（内置渲染管线） | Unity 2021.3.18f1 | Composite 与 GrabPass Transparent 宝石 Shader |
| [`Skin_URP_Commercial`](./Skin_URP_Commercial) | `com.hoshader.skin-urp` | Universal Render Pipeline（URP 17.3.0） | Unity 6000.3 | 角色皮肤 Shader（两级 LUT 开发原型） |
| [`Fur_URP`](./Fur_URP) | `com.hoshader.fur-urp` | Universal Render Pipeline（URP 17.3.0） | Unity 6000.3 | 程序化短绒毛基础原型与材质面板 |

后续新增包时，请在根目录下创建新的独立文件夹，并为每个包提供自己的 `package.json`、README 和变更记录。包之间应尽量保持独立，避免把某个管线的依赖带入其他包。

## Gem BIRP 当前状态

- 提供 `Crystal Gem Composite` 和 `Crystal Gem Transparent` 两个纯 Built-in RP Shader，不包含 URP/HDRP 兼容层。
- 材质面板由公共 `HoShaderGUI` 驱动，组分标题栏统一提供说明和“默认 / 禁用 / 仅启用此组分”预设。
- “禁用”只把组分主强度或布尔主控归零，仍保留已编译成本；标题栏左侧编译开关关闭后才会移除对应变体代码。
- 可见性、边缘、厚度和视差高度使用独立灰度纹理槽，统一读取 R 通道。
- 透明折射使用 BIRP GrabPass，已修正屏幕坐标、宽高比、边缘采样和预乘透明合成；VR 双眼采样暂未实现。
- 内部裂痕、絮状杂质使用独立主控、强度遮罩和关键词；外部火彩拆为基础 HDR 自发光与默认关闭的高成本光谱折返。

详细设计与使用顺序见 [`Gem_BIRP/Documentation~/Gem_BIRP.md`](./Gem_BIRP/Documentation~/Gem_BIRP.md)。

## Skin URP 当前状态

- 只面向 Universal Render Pipeline，依赖 `com.unity.render-pipelines.universal` `17.3.0`，不承诺 Built-in RP 或 HDRP 兼容性。
- 已完成两级 LUT 原型：255×1 阴影曲线重映射 → 内置 256×64 皮肤响应，接收阴影与 AO 参与输入。
- 材质面板提供内置曲线编辑、独立副本、预设和分项调试；曲线与纹理作为正式资产保存。
- Pass 覆盖 `UniversalForwardOnly`、`ShadowCaster`、`DepthOnly`、`DepthNormalsOnly` 和 `Meta`；标准 URP 多灯与 GI/反射探针分项计算。
- 目标 Unity 6000.3 / URP 17.3.0。Forward、Forward+、Deferred 的基础 GPU 渲染与资产持久化检查通过；不依赖 HoURP/lilToon。
- 双瓣高光/油脂与匹配的环境反射已接入；厚度透射、毛孔、运动矢量和 APV 仍待后续阶段，当前不是成品皮肤商品。

使用见 [`Skin_URP_Commercial/Documentation~/Skin_URP.md`](./Skin_URP_Commercial/Documentation~/Skin_URP.md)，研发计划见 [`docs`](./docs/README.md)。对照场景可从 Unity 的 Tools → HoShader → Skin → Create LUT Comparison Scene 生成。

## Fur URP 当前状态

- 已初始化 `com.hoshader.fur-urp`，版本基线为 Unity 6000.3 / 标准 URP 17.3.0。
- 已实现程序化短绒毛 `HoShader/Fur/URP/Fuzz` 与中英材质面板；目标桌面 SM5 Geometry Shader。
- 提供简单贴图/形态控制、统一几何与覆盖 Pass、可选 bounds 扩展及对照场景菜单。通用毛发 Fin/混合仍待后续实现。
- 安装时在 Package Manager 中选择 `Fur_URP/package.json`。

包说明见 [`Fur_URP/README.md`](./Fur_URP/README.md)，技术研究与后续计划见 [`Fur_URP/Documentation~/Fur_URP_Plan.md`](./Fur_URP/Documentation~/Fur_URP_Plan.md)。

## 安装 `Skin_URP_Commercial`

1. 打开 Unity 6000.3 或更高版本、并已启用 URP 的项目。
2. 打开 **Window > Package Manager**。
3. 点击左上角的 **+**，选择 **Add package from disk...**。
4. 选择本仓库中的 `Skin_URP_Commercial/package.json`。

`com.unity.render-pipelines.universal` 会在安装时作为依赖自动解析；工程需自行配置 URP Asset 并把渲染管线切到 URP，否则 Shader 不会出现在可用列表中。

从 Git 安装时使用 `https://你的Git地址/HoShader.git?path=/Skin_URP_Commercial`（写法参见下方 Gem BIRP 一节）。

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
├── Gem_BIRP/                 # 独立 UPM 包：Built-in RP 宝石
│   ├── package.json          # UPM 包清单
│   ├── README.md             # 包说明与使用约定
│   ├── CHANGELOG.md          # 包版本变更记录
│   ├── LICENSE.md            # 包许可证
│   ├── Runtime/              # 运行时资源
│   │   └── Shaders/          # ShaderLab Shader
│   └── Documentation~/       # 包文档（可选）
├── Fur_URP/                 # 独立 UPM 包：URP 绒毛与动物体毛
│   ├── package.json          # UPM 包清单
│   ├── Runtime/Shaders/      # 绒毛 Shader/HLSL
│   ├── Editor/               # 材质面板与对照场景
│   └── Documentation~/       # 技术研究与实现计划
└── Skin_URP_Commercial/      # 独立 UPM 包：URP 皮肤
    ├── package.json          # UPM 包清单
    ├── README.md             # 包说明与当前状态
    ├── CHANGELOG.md          # 包版本变更记录（中英双语）
    ├── LICENSE.md            # 包许可证
    ├── Editor/               # 编辑器程序集与材质面板
    ├── Runtime/              # 运行时资源
    │   └── Shaders/          # ShaderLab Shader 与 HLSL 核心
    └── Documentation~/       # 包文档
```

## 开发约定

- `Runtime/` 中只放运行时需要的资源；编辑器工具应放在 `Editor/`。
- Shader 名称使用 `HoShader/<用途>/<管线>/...` 的层级，避免与其他包重名。
- 每次发布版本时同步更新 `package.json` 的 `version` 和 `CHANGELOG.md`。
- `Gem_BIRP` 只面向 Built-in Render Pipeline，`Skin_URP_Commercial` 只面向 URP，两者互不依赖，可以在同一工程内同时安装。
- `Fur_URP` 独立于其他 Shader 包，未来运行时与编辑器类型分别使用 `HoShader.FurURP` 和 `HoShader.FurURP.Editor`。
- 两个包的编辑器类型必须保持命名空间隔离：`Gem_BIRP` 的公共面板基类是扁平的 `HoShader.Editor.HoShaderGUI` / `HoShaderLanguage`，`Skin_URP_Commercial` 因此使用 `HoShader.SkinURP.Editor` 下的 `HoShaderSkinGUI` / `HoShaderSkinLanguage`。**不要**在 Skin 包中定义 `HoShader.Editor` 下的同名类型，否则使用方会出现 CS0433 二义性错误。
- Unity `.meta` 文件属于资源 GUID 契约，必须纳入 Git。仓库本机 `.vscode/settings.json` 会在文件树和搜索中隐藏 `.meta`，但 `.vscode/` 本身按当前 `.gitignore` 不提交。
- 本地 Unity 回归工程统一放在 `_Release/_UnityTest/`，该目录已在 `.gitignore` 中忽略。
- 参考仓库统一拉取到根目录 `research/`，该目录不进入 Git 或任何 UPM 包；既有 `research~/` 解包资料也继续忽略。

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

本仓库使用各包自己的定制许可证，不采用通用开源许可证；具体使用与再分发条件以各包的 `LICENSE.md` 为准。

## 兼容性

| 包 | 最低 Unity | 渲染管线 | 本机验证版本 |
| --- | --- | --- | --- |
| `Gem_BIRP` | 2021.3.18f1 | Built-in Render Pipeline | Unity 2021.3.45f2 |
| `Skin_URP_Commercial` | 6000.3 | URP 17.3.0 | Unity 6000.3.15f1 |
| `Fur_URP` | 6000.3 | URP 17.3.0 | Unity 6000.3.15f1 / D3D11 基础 GPU 检查 |

各包相互独立，应优先在目标项目中进行实际材质和平台验证。
