# HoShader Fur URP

Fuzz 的 `_AdditionalLightStrength`、`_AdditionalLightSaturation`、`_AdditionalLightSpecular` 分别控制附加灯强度、染色和基础或纤维高光，默认均为 1。Sheen 和透射保持各自参数。`_AdditionalLightLimit` 默认 0，正值限制附加光总贡献的最大 RGB 分量。顶点模式沿用原有漫反射路径。

Inspector now uses the optional **HoShader LWGUI 1.41.0** package. Install once in the Unity project through Package Manager > Add package from disk (select HoShader/LWGUI/package.json), or Client.Add with:

```text
file:D:/Unity_Fork/HoShader/LWGUI
```

Without a compatible LWGUI package, the Inspector falls back to Unity native flat properties. Material validation remains in the package's core Editor assembly in both modes. Grouping and controls are declared in ShaderLab; no custom HEX/ST/clipboard framework is included in this first pass. See [the repository adoption record](../docs/material-platform/11-lwgui-adoption.md).


作者：Hollow · 包名：`com.hoshader.fur-urp` · 版本：`0.1.0`

目标 **Unity 6000.3 / 标准 URP 17.3.0**。优先开发绒毛与动物体毛，当前以画质和可控性为主，性能优化留待效果方案验证后进行。

基础产品分为“绒毛 / 通用毛发”，共享简洁材质面板。通用毛发计划输入普通网格与简单贴图，提供 Shell / Fin / 混合三种模式；混合为内部 Shell、边缘 Fin，计划提供默认 Fin 图片。曲线/groom/逐束造型对接单列为资产驱动类型。视差毛发排除。

当前已实现 **绒毛基础原型** `Ho/Fur/URP/Fuzz`：程序化短毛 Shell、基础贴图与形态/光照控制、共享材质面板，以及对照场景生成菜单。使用见 [绒毛原型](Documentation~/Fuzz_URP.md)。通用毛发 Fin/混合和资产驱动类型仍在规划中。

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
│   └── Shaders/       # 绒毛 Shader/HLSL
├── Editor/            # 共享面板、材质校验与对照场景
└── Documentation~/   # Unity 不导入的技术文档
```

- 包独立于 Gem、Skin、HoURP 和 lilToon，仅声明标准 URP 依赖。
- 运行时命名空间使用 `HoShader.FurURP`，编辑器使用 `HoShader.FurURP.Editor`，各自使用独立 asmdef。
- 未来 Shader 名称使用 `HoShader/Fur/URP/...`；具体实现入口待技术验证后确定。
- `.meta` 文件随资产提交；空目录由 `.gitkeep` 保留。
- 有实际可用的示例后再添加 `Samples~/` 并登记 `samples`，有预设后再添加 `Presets/`。

技术研究与分阶段计划见 [Fur 技术规划](Documentation~/Fur_URP_Plan.md)、[参考实现研究](Documentation~/Reference_Implementations.md)、[类型与共享 UI](Documentation~/Shader_and_UI_Architecture.md) 和 [Shell/Fin 混合与默认插片图片](Documentation~/Shell_Fin_Hybrid_Assets.md)。许可证见 [LICENSE.md](LICENSE.md)，版本记录见 [CHANGELOG.md](CHANGELOG.md)。

[DCC 与离线毛发研究](Documentation~/DCC_and_Offline_Fur.md) 补充 Maya/XGen、Blender/Cycles、Yeti 与 Ornatrix 的 groom、纤维光传输和高质量动态。这些系统级资产对接属于资产驱动类型；基础三模式实现不依赖 DCC 导入或 groom 系统。

---

Targets Unity 6000.3 and stock URP 17.3.0. A procedural short-fuzz prototype and shared inspector are implemented. It currently requires desktop geometry shader support. Install this folder's `package.json` through Package Manager → Add package from disk. Fin/Hybrid Fur and groom workflows are still planned.

The planned texture-driven Fur has Shell, Fin and Hybrid modes with a default Fin image. Curve/groom workflows are a separate asset-driven category. Parallax fur is excluded.

LWGUI is maintained in this repository: [fork, local installation and release packages](../LWGUI/FORK.md).

## 阴影响应

新增独立三段阴影参数，默认关闭。关闭时保留原有 Lambert/圆柱纤维漫反射；启用后仅替换基础漫反射，保持纤维高光、Sheen、透射和环境光。三段形状使用实时计算，不烘焙 LUT；公共根部遮蔽与屏幕 AO 可驱动分区，Cast 接收分别控制。所有默认颜色、分界、柔化和接收权重与共同三段契约一致。

## 运动向量

MotionVectors 使用与可见／深度相同的壳层与覆盖求值，按前一帧物体矩阵重新计算方向和世界重力偏移，并消费蒙皮旧位置流。标准 Unity 旧顶点流不提供前帧平滑法线／切线，因此用旧三角形方向传输当前平滑帧：刚体与局部刚性骨骼旋转可保持壳运动；一般非刚性蒙皮的旧平滑帧为近似。运行时更改长度、方向、弯曲、密度或贴图的参数历史不在此流中，本实现针对固定形态参数下的物体与蒙皮运动。回归入口见 [专用材质 MotionVectors 检查](../Skin_URP/Tests~/README.md)。
