# HoShader Skin URP

Author: Hollow · Package: `com.hoshader.skin-urp` · Shader: `HoShader/Skin/URP/Skin`

Requires Unity 6000.3 and **standard URP 17.3.0**. Install this folder's `package.json` using Package Manager → Add package from disk.

**Development prototype:** the two-stage artistic skin diffuse model is implemented: a persistent 255×1 curve LUT followed by a bundled 256×64 skin response LUT. Received shadows and AO textures affect the grade before lookup. Standard URP specular, GI, reflection probes and fog remain separate. No HoURP or lilToon dependency.

The material inspector provides curve editing, an editable-copy action, curve presets and debug views. Package defaults are shared and read-only; create a project-local curve copy for independent edits.

Multi-lobe specular, thickness transmission, pores, motion vectors and APV are still planned. This prototype is not a finished commercial skin solution or physical subsurface diffusion.

See [usage and current implementation](Documentation~/Skin_URP.md), [changelog](CHANGELOG.md), and [license](LICENSE.md).

---

# HoShader Skin URP（中文）

作者：Hollow · 包名：`com.hoshader.skin-urp` · Shader：`HoShader/Skin/URP/Skin`

目标 Unity 6000.3 / **标准 URP 17.3.0**。在 Package Manager 中使用 Add package from disk 安装本目录 `package.json`。

**当前为开发原型：**已实现“255×1 阴影曲线 → 内置 256×64 皮肤响应”两级查表。接收阴影和 AO 图参与查表前的明暗等级；高光、GI、探针和雾分开计算，不依赖 HoURP、lilToon 或专用 Renderer Feature。

面板提供曲线编辑、独立副本、曲线预设和分项调试。包内默认曲线共享且只读，需要独立调节时创建项目内副本。

双瓣高光、厚度透射、毛孔、运动矢量和 APV 仍待后续阶段；本原型不代表商用品质成品或物理次表面扩散。

使用、输入契约和当前限制见 [包文档](Documentation~/Skin_URP.md)。
