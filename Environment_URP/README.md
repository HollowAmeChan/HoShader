# HoShader Environment URP

Ho 渲染体系的环境材质包，面向 Unity 6.3 和 URP 17.3.0。

## 舞台材质

在 Package Manager 的 Samples 页导入 **Stage Surfaces**，从五个独立的 Lit 材质开始布置场地。**Black Mirror** 适用于暗色反射地台，**Satin Deck** 适用于柔光台面，**Truss** 用于桁架，**Fixture** 用于灯壳，**Black Drape** 用于吸光幕布。

在 Editor 脚本中引用程序集及命名空间 `HoShader.EnvironmentURP.Editor`，对新建的 `Ho/Environment/URP/Lit` 材质调用 `HoStageSurfacePresets.Apply(material, HoStageSurface.BlackMirror)`。预设同步属性和关键词，保留纹理及表面模式。脚本负责撤销、脏标记及持久化。

黑镜使用金属度 0.865、光滑度 0.917，保留直接高光和少量漫反射。它关闭探针反射并保留环境反射入口。若需要清晰的镜中舞台，请在项目中配置 Ho 平面反射，单独导入材质不会创建反射机位。排查彩灯照不到台面时，先检查光源层和光照强度，再检查直接高光。无金属度贴图且金属度接近 1 时，同时关闭直接高光会让台面几乎没有直接光响应。Inspector 将显示提示，现有材质保持原值。

## 创建材质

在 Unity Package Manager 用 **Install package from tarball** 安装对应日期的 HoShader Environment URP 安装包。开发 Shader 时可通过 **Install package from disk** 安装本目录的 `package.json`。Ho 渲版本信息窗口会显示安装包的日期版本。

创建材质，选择 `Ho/Environment/URP/Lit`，再选 **不透明**、**裁切**或**透明**。裁切使用主色贴图的 Alpha 乘主色透明度。双面模型可单独启用背面法线翻转。相机使用 MSAA 时可启用 Alpha 转覆盖率。

环境表面和四种天空材质使用本仓 `LWGUI` fork（包 ID 为 `com.jasonma.lwgui`，兼容下限 1.41.6，当前验证版本 1.41.6）；未安装兼容版本时使用 Unity 原生材质字段。需要 UV 平铺与偏移的贴图保留原生纹理框与 ST。脚本赋值后调用常驻 `HoShader.EnvironmentURP.Editor` 程序集中的 `EnvironmentMaterialUtility.SyncMaterial`，使关键字、Pass、混合与队列设置保持一致。参见 [材质契约](Documentation~/MaterialContract.json)。

PBR 默认使用独立贴图。Packed 图按 Linear 数据导入，R 是金属度权重，G 是线性介电 F0 权重，B 是烘焙 AO，A 是光滑度权重。法线和自发光各有自己的贴图槽。F0 标量默认是 0.04，图通道对该值做乘法。

在 **描边** 开启倒壳描边，宽度以渲染目标像素为单位。宽度遮罩的 R 通道缩放宽度。已烘焙切线空间平滑法线的网格可以从第三组 UV 读取法线。描边渲染颜色，并为不透明和裁切材质单独写入 Ho 描边附件。原始表面负责常规深度、投影和烘焙。

## 灯光与反射

主光和附加灯沿用 URP 的逐灯阴影、Mixed Lighting、Light Layers 和 Cookies。场景照明从光照贴图和探针取得。接收阴影、投射阴影和直接高光可分别控制。

阴影响应可启用原 lilToon 的三段颜色、分界、柔化、独立法线影响及逐段接收。默认值与其他专职材质包一致；全局接收及灯光阴影强度先作用一次，再由各段接收权重选色。关闭时保持原生 PBR。公共算法位于 `ShaderLibrary/Shadow/`；逐顶点附加灯只替换漫反射，高光、背光和反射保留原有作用域。

启用 Ho GTAO 后，**Darken Accumulated Diffuse with Realtime AO** 可以对实时和间接漫反射一起着色，并调整强度、对比度、明暗偏移和色调。直接光高光和探针／天空反射各有开关。探针／天空反射也支持自定义 Cubemap。

在 Ho 渲染的平面反射探针组件上显式绑定接收网格与材质槽。不透明接收使用普通 **Environment Lit**，透明接收在原材质槽选用 **Planar Probe Transparent**。两种材质都在 Forward 光照中把探针结果与环境反射按权重混合，直接沿用材质的法线、PBR、AO、裁切与混合设置。探针接收项控制反射权重、光滑度门限、色调与淡出。参见 [迁移工作流](Documentation~/Migration.md)。

接收阴影的材质可分别设置主光和附加灯的阴影强度。标准 URP 和透明 Environment 使用原生阴影。支持屏幕阴影 ABI 的 HoURP 中，不透明和裁切 Environment 自动接收当前相机的 Ho Shadows 产物。Cast Scope 的 Main 读取主光，Full 也读取匹配的附加灯。缺少对应产物时保留烘焙阴影和中性实时可见度。后向光在 **背光** 分组中设置。

**Diffuse Light Limit** 限制实时与烘焙光的漫反射总量。设为 0 使用原生 URP 响应。该上限与高光、反射和自发光分别计算。迁移时读取旧材质的漫反射上限。

透明表面可选择写入 **Ho Geometry Buffer** 供景深等效果使用。这里沿用前向裁切阈值区分有效覆盖，普通透明混合、相机深度和投影各自使用其材质设置。

## 天空

Cubemap Sky、6 Sided Sky 和 Gradient Sky 用于场景天空。Sky Sphere 用于包住场景的网格。迁移沿用天空贴图、旋转、曝光和颜色参数。

## BREAK_URP 迁移

转换先生成只读清单，再在 Unity 中预览或应用指定批次。转换以现有材质文件为单位写入，保留其 GUID，并将原文件与校验信息存入项目外的备份目录。参见 [迁移工作流](Documentation~/Migration.md)。

LWGUI is maintained in this repository: [fork, local installation and release packages](../LWGUI/FORK.md).

环境照明与发光标题提供默认启用的组分开关，关闭不重置参数或新增 keyword。环境开关控制材质的烘焙／APV／SH 漫反射、Probe／Sky 反射和阴影环境补偿。F0／金属度保持表面定义，渲染器 RTGI 另行控制。发光开关同时控制 Forward、Meta、Ho Surface Buffer 和 RTGI 次级表面的发光；_EMISSION 仍只由原有颜色策略决定。已有原生 Environment 资产若保留旧 lilToon 的 _UseEmission=0，需一次性设为 1 才能保留添加新开关之前的外观；运行时不会自动覆盖该开关。
