# HoShader Fur URP

作者：Hollow · 包名：`com.hoshader.fur-urp` · 版本：`0.1.0`

目标 **Unity 6000.3 / 标准 URP 17.3.0**。优先开发绒毛与动物体毛，当前以画质和可控性为主，性能优化留待效果方案验证后进行。

基础产品分为“绒毛 / 通用毛发”，共享简洁材质面板。通用毛发输入普通网格与颜色、疏密、长度、方向、粗糙度、透光度等简单贴图，提供 Shell / Fin / 混合三种模式；混合为内部 Shell、边缘 Fin，并提供默认 Fin 插片图片，形态由 Shader 参数程序化控制。曲线/groom/逐束造型对接单列为“资产驱动毛发”（暂名），独立规划。视差毛发排除，所有效果尚未实现。

当前仅完成 UPM 包初始化，尚无 Shader、运行时组件、材质面板、预设或演示场景。安装包不会产生毛发效果，也不代表已验证渲染兼容性。

## 安装

在 Unity 的 **Window → Package Manager → + → Add package from disk...** 中选择本目录的 `package.json`。

也可在目标项目的 `Packages/manifest.json` 的 `dependencies` 中添加本地引用：

```json
"com.hoshader.fur-urp": "file:D:/Unity_Fork/HoShader/Fur_URP"
```

UPM 会解析声明的 URP 依赖；目标工程需要自行启用 URP Asset。版本基线与仓库的 Skin URP 包一致，其他 Unity/URP 版本尚未验证。

## 目录与开发约定

```text
Fur_URP/
├── package.json
├── README.md
├── CHANGELOG.md
├── LICENSE.md
├── Runtime/
│   └── Shaders/       # 预留；尚无 Shader/HLSL
├── Editor/            # 预留；尚无编辑器代码
└── Documentation~/   # Unity 不导入的技术文档
```

- 包独立于 Gem、Skin、HoURP 和 lilToon，仅声明标准 URP 依赖。
- 未来运行时命名空间使用 `HoShader.FurURP`，编辑器使用 `HoShader.FurURP.Editor`；首次添加 C# 时再建立对应 Runtime/Editor asmdef，避免空程序集。
- 未来 Shader 名称使用 `HoShader/Fur/URP/...`；具体实现入口待技术验证后确定。
- `.meta` 文件随资产提交；空目录由 `.gitkeep` 保留。
- 有实际可用的示例后再添加 `Samples~/` 并登记 `samples`，有预设后再添加 `Presets/`。

技术研究与分阶段计划见 [Fur 技术规划](Documentation~/Fur_URP_Plan.md)、[参考实现研究](Documentation~/Reference_Implementations.md)、[类型与共享 UI](Documentation~/Shader_and_UI_Architecture.md) 和 [Shell/Fin 混合与默认插片图片](Documentation~/Shell_Fin_Hybrid_Assets.md)。许可证见 [LICENSE.md](LICENSE.md)，版本记录见 [CHANGELOG.md](CHANGELOG.md)。

[DCC 与离线毛发研究](Documentation~/DCC_and_Offline_Fur.md) 补充 Maya/XGen、Blender/Cycles、Yeti 与 Ornatrix 的 groom、纤维光传输和高质量动态。这些系统级资产对接属于资产驱动类型；基础三模式实现不依赖 DCC 导入或 groom 系统。

---

Targets Unity 6000.3 and stock URP 17.3.0. This package currently contains only the UPM scaffold. Fuzz and animal body fur rendering, runtime components, inspectors and samples are not implemented. Quality is the initial priority. Install this folder's `package.json` through Package Manager → Add package from disk.

Fuzz and texture-driven Fur share a simple inspector. Fur has Shell, Fin and Hybrid modes, with a default Fin image and procedural shape controls. Curve/groom workflows are a separate asset-driven category. Parallax fur is excluded.
