# HoShader Skin URP

Inspector now uses the optional **HoShader LWGUI 1.41.0** package. Install once in the Unity project through Package Manager > Add package from disk (select HoShader/LWGUI/package.json), or Client.Add with:

```text
file:D:/Unity_Fork/HoShader/LWGUI
```

Without a compatible LWGUI package, the Inspector falls back to Unity native flat properties. Material validation remains in the package's core Editor assembly in both modes. Grouping and controls are declared in ShaderLab; no custom HEX/ST/clipboard framework is included in this first pass. See [the repository adoption record](../docs/material-platform/11-lwgui-adoption.md).


Author: Hollow · Package: `com.hoshader.skin-urp` · Shader: `Ho/Skin/URP/Commercial`

Requires Unity 6000.3 and **standard URP 17.3.0**. Install this folder's `package.json` using Package Manager → Add package from disk.

**Development prototype:** the two-stage artistic skin diffuse model is implemented: a material-embedded 255×1 curve LUT followed by a fixed 256×64 PNG shadow palette. Received shadows and AO textures affect the grade before lookup. Standard URP specular, GI, reflection probes and fog remain separate. No HoURP or lilToon dependency.

The single Shadows panel edits a material-owned curve and selects one of nine fixed PNG palettes, including six subtle low-saturation skin variants. Its Y axis blends cool/warm colors. Curve settings and the hidden 255×1 texture are subassets of the .mat file; duplicated materials edit independently.

Dual-lobe specular and matched reflection probes are implemented. Rim and RimShade have independent compile toggles, both off by default. Thickness transmission, pores, motion vectors and APV are still planned. This prototype is not a finished commercial skin solution or physical subsurface diffusion.

See [usage and current implementation](Documentation~/Skin_URP.md), [changelog](CHANGELOG.md), and [license](LICENSE.md).

---

# HoShader Skin URP（中文）

作者：Hollow · 包名：`com.hoshader.skin-urp` · Shader：`Ho/Skin/URP/Commercial`

目标 Unity 6000.3 / **标准 URP 17.3.0**。在 Package Manager 中使用 Add package from disk 安装本目录 `package.json`。

**当前为开发原型：**已实现“255×1 阴影曲线 → 预制 256×64 PNG 阴影配色”两级查表。接收阴影和 AO 图参与查表前的明暗等级；高光、GI、探针和雾分开计算，不依赖 HoURP、lilToon 或专用 Renderer Feature。

两层在同一“阴影”模块中。曲线和隐式 255×1 纹理保存在材质子资源内；第二层提供九张固定 PNG 色表，包括六套低饱和的细微肤色变化，Y 轴仅调冷暖。界面默认隐藏生成资源，复制材质后可独立编辑。

双瓣高光与对应环境反射已实现；Rim 与 RimShade 使用独立编译开关，默认均关闭。厚度透射、毛孔、运动矢量和 APV 仍待后续阶段；本原型不代表商用品质成品或物理次表面扩散。

使用、输入契约和当前限制见 [包文档](Documentation~/Skin_URP.md)。

LWGUI is maintained in this repository: [fork, local installation and release packages](../LWGUI/FORK.md).

The second-stage palette field now shows the full 2D lookup and opens LWGUI's stock Ramp Selector with all nine existing palette textures. Selecting a stock palette uses its original 16-bit PNG and encoding; a custom texture or None remains an explicit custom choice. This selector does not convert the 256×64 palette into an editable 1D ramp. Without LWGUI, the native texture and Custom Palette fields remain editable.
