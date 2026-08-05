# HoShader

HoShader 是 Shader 实验的中控仓库。仓库根目录不直接作为 Unity Package 使用，而是按渲染管线、用途和项目拆分为多个独立的 UPM 包，便于单独安装、版本管理和复用。

## 当前包

| 包目录 | UPM 包名 | 渲染管线 | 最低 Unity 版本 | 说明 |
| --- | --- | --- | --- | --- |
| [`Gem_BIRP`](./Gem_BIRP) | `com.hoshader.gem-birp` | Built-in Render Pipeline（内置渲染管线） | Unity 2021.3.18f1 | Composite 宝石 Shader 已移植；Transparent 暂未迁移 |

后续新增包时，请在根目录下创建新的独立文件夹，并为每个包提供自己的 `package.json`、README 和变更记录。包之间应尽量保持独立，避免把某个管线的依赖带入其他包。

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

## 兼容性

当前包以 Unity 2021.3.18f1 为最低目标版本，使用 Unity 2021.3 LTS 或更高版本时应优先在目标项目中进行实际材质和平台验证。
