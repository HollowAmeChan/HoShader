# HoShader Effect BIRP

Inspector now uses the optional **HoShader LWGUI 1.41.5** package. Install once in the Unity project through Package Manager > Add package from disk (select HoShader/LWGUI/package.json), or Client.Add with:

```text
file:D:/Unity_Fork/HoShader/LWGUI
```

Without a compatible LWGUI package, the Inspector falls back to Unity native flat properties. Material validation remains in the package's core Editor assembly in both modes. Grouping and controls are declared in ShaderLab; no custom HEX/ST/clipboard framework is included in this first pass. See [the repository adoption record](../docs/material-platform/11-lwgui-adoption.md).


面向 Unity Built-in Render Pipeline / VRChat PC 的五层特效 Toon Shader。
Shader 菜单：`Ho/Effect/BIRP/Layered Toon`。基线 Unity 2022.3。

## 安装

在 Package Manager 中选择 **Add package from disk**，打开本目录的 `package.json`。
也可把整个目录放到工程的 Assets 下。无 lilToon、URP 或运行时脚本依赖。

面板直接沿用 Gem_BIRP 的 HoShaderGUI 绘制实现，使用相同的标题栏、语言切换、
面板、组件折叠栏、编译开关、纹理变换按钮与组件预设菜单；展开属性使用分组框，通道和单位等说明放在悬停提示中。
类型使用独立命名空间，允许同时安装。

颜色右侧提供 RGB Hex 快捷输入，支持 `RRGGBB`、`#RRGGBB` 和三位 `RGB` 简写。
回车或失焦后提交，保留 Alpha 与 HDR 强度；多材质编辑时分别保留各材质的 Alpha 与 HDR 强度。

## 五层主色

按 1 → 5 的顺序合成。每层支持：

- UV0 / UV1 / UV2 / UV3。
- 窗口坐标：按眼睛计算的屏幕 UV，可选择宽高比校正。
- 三平面：物体 / 世界空间，原点、XYZ 旋转、尺寸、混合锐度。
- 平面投射：XY / XZ / YZ，无边界裁切。
- 贴花投射：有限的投射盒、深度、背面剔除。此功能给当前网格投射颜色，不是向其他 Renderer 投射的 Decal Projector。
- 平铺、偏移、旋转中心、旋转角度和流动速度。
- 直接采样颜色，或把贴图亮度映射到双色渐变。
- 独立混合遮罩，UV0～3 或跟随本层投射；独立变换、RGBA/亮度通道和反转。
- 与拓展仓库 ImageProcessBlend 相同编号的 24 种混合模式。
- 第 2～5 层可保留原透明度、Alpha Over 或乘透明度。

底层也提供混合模式；其下方的基准是可选的纯黑 / 纯白。
后续层的混合强度为 `层强度 × 纹理/颜色 Alpha × 遮罩 × 投射范围`。
顶层默认保留底层 Alpha；贴花要改变轮廓可选择 Alpha Over，并使用镂空/透明模式。
不透明模式始终输出 Alpha=1。

第 2～5 层的组件复选框控制本地 shader keyword，未编译的层不会执行。
VRC 动画需要预先启用对应层，通过“强度”实现显隐；单独动画复选框数值不能创建被裁掉的 shader variant。

采样共用一个明确的 Linear / Repeat sampler，避免五层和光影贴图超过 D3D11 的 16 sampler 限制。
贴花边界由投射范围计算；每张纹理的 Importer Filter/Wrap 不单独控制这一共享采样器。
一般遮罩、AO、厚度、深度偏移和灰度渐变因子使用线性数据（关闭 sRGB）。
颜色贴图使用 sRGB。若复现 Blender 的 sRGB 因子运算，应先按源色彩空间烘焙为线性遮罩。

### 每层 HSV

五个主色各自有独立的 HSV 折叠框，默认关闭，可分别恢复默认值。
每层先采样贴图、乘颜色或计算双色渐变，再调整该层 HSV，最后参与层间混合；Alpha 和混合遮罩保持不变。
因此五层可以使用不同色相、饱和度、明度和流动速度，互不影响。

- 色相：0～1 为一圈，可直接用于材质动画；0 和 1 同色。
- 饱和度：倍率，1 为原值，0 为灰度。
- 明度：倍率，1 为原值；滑条到 2，数值框可输入更大值。
- 流动速度：每秒循环圈数，0 为静止，负数反向；与手动色相偏移叠加。

每层 HSV 将该层正 RGB 的峰值强度分离，在归一化的感知 RGB 上调整色相与饱和度，再还原峰值并乘明度。
不会对最终 RGB 做 0～1 裁切，因此 HDR 发光强度不会被压成 LDR；中性设置直接返回原色。
负 RGB 作为有符号残量保留并随明度缩放。描边、MatCap 和边缘光自身的颜色不参与各层 HSV；其“主色混合”仍可继承调整后的合成主色。
该模块使用运行时开关，无需新增 keyword，启用开关和参数均可打动画。

## 三段光影

阴影直接使用裁剪后的旧 lilToon 三段参数，不读取阴影 LUT。亮部沿用合成主色；三阶各自保留颜色、颜色图、半 Lambert 分界、柔化、法线影响和 Cast 接收权重。

`_UseShadow` 默认 0；强度 1，第一阶颜色 `(0.82,0.76,0.85,1)`、分界 0.5、柔化 0.1；第二阶颜色 `(0.68,0.66,0.79,1)`、分界 0.15、柔化 0.1；第三阶颜色 `(0,0,0,0)`、分界 0.25、柔化 0.1。三阶法线影响默认 1，Cast 接收默认 0，背面强制阴影默认 0。

第一阶颜色 A 不充当独立强度；第二、三阶颜色 A 控制该层混合。颜色图 RGB 是替换色、A 为替换权重。公共 AO 可影响明暗分区；额外 AO 压暗独立控制，默认 0。强度遮罩、接收遮罩、边界颜色/范围、主色相乘和环境影响保留。

移除阴影混合模式、分界偏移遮罩和烘焙响应解码。图层、MatCap、Rim 的 24 种混合模式仍独立存在。三阶分界保持各自输入，不强制重新排序。颜色阴影结果只乘一次灯光颜色与距离衰减，不再叠乘一次 NdotL/Cast。

“光照强度”影响环境光/光照探针、主光源颜色和附加灯光；
三段阴影独立控制。ForwardAdd 处理像素点光/聚光，Vertex Lights 作为补光。
本包面向 Avatar 和动态特效，没有实现 lightmap、Meta 烘焙或 Deferred GBuffer Pass。

## MatCap 与边缘光

按 lilToon 的 `lilCalcMatCapUV`、`lilGetMatCap` 和 `lilGetRim` 迁移，保留其核心参数，
继续使用本包的 24 种混合模式。两项位于“光影”分组，默认关闭，各自使用本地 keyword 裁掉未启用代码。
启用后可在 VRC 动画中通过各自的“强度”控制显隐。

MatCap 支持颜色与贴图、RGB 混合遮罩、强度、主色混合、UV1 混合、
滚转抵消、透视修正、VR 视差、mip 模糊、光照强度、阴影遮蔽、背面屏蔽和透明度跟随。
遮罩可使用 UV0～3；纹理平铺与偏移按 lilToon 的中心坐标方式计算。
模糊依赖贴图的 Mip Maps，需在贴图导入设置中启用。

边缘光支持颜色贴图、独立遮罩、强度、主色混合、分界、柔化和菲涅尔指数。
“方向性”按主光源区分受光与背光边缘，背光一侧可单独设置颜色、分界和柔化。
颜色贴图与遮罩使用所选 UV0～3，颜色 Alpha 也参与强度控制。
支持光照强度、阴影遮蔽、背面屏蔽、透明度跟随和 VR 视差。

两项均在本体着色后合成，每帧只在基础光照 Pass 中绘制一次。
“阴影遮蔽”按本体的一阶阴影分区衰减效果，“跟随透明度”在透明模式下额外按表面 Alpha 衰减效果强度。
VR 视差为 0 时使用双眼中心视线，为 1 时使用各眼视线；单眼渲染时此参数不生效。
沿用本包的网格法线，没有加入法线贴图或第二套 MatCap。
迁移代码的 MIT 许可见 [第三方声明](ThirdPartyNotices.md)。

## 描边

沿网格法线或修正方向挤出，宽度以世界米计；可按距离调整为近似固定屏幕宽度。
宽度滑条范围为 0～0.2 米，旁边的数值框允许输入更大的非负值。
没有法线贴图、描边法线贴图、HSV 调整或单独的描边高光效果。

- 颜色和颜色贴图。
- 宽度遮罩与可选顶点色宽度通道。
- 顶点色修正：网格法线、RGB 方向、RGBA 方向 / 宽度三种模式。兼容 lilToon 与 HoUnityTools 的 FBX 描边后处理输出。
- 零厚度删除：剔除触及零厚度顶点的整片三角形，适合明确切断描边；边缘精度依赖网格密度。
- Z 偏移与独立遮罩：正值沿视图深度远离相机，以米计。
- “光照强度”：乘灯光颜色和环境光。
- “阴影强度”：单独叠加本体的三段阴影、AO 和实时阴影。
- 独立 Cull、ZWrite、ZTest 和模板状态。

原本 lilToon 的 Enable Lighting 并不自动等于完整三段着色；
此处明确拆成上述两项。法向挤出没有几何着色器依赖。

HoUnityTools 在 FBX 导入面板中启用“烘焙 lilToon 描边顶点色”并 Apply 后，RGB 保存切线空间方向，A 保存几何厚度修正。
后处理会清除原顶点色并重新写入修正数据；版本 2 还会正交修复异常切线，避免自定义法线造成的方向接缝。
本包用法线、切线和 tangent.w 解码 RGB，再按位移方向转换到世界空间，兼容镜像和非均匀缩放。
RGBA 模式将 A **原值**乘以宽度（例如 0.5 就是半宽），不会重新映射，也不会再乘一次“宽度通道”。
只需要方向修复、希望不使用 A 控制厚度时，选择 RGB 模式，并将“宽度通道”设为 None。
Blender 顶点组不会被这个修正模式读取。
默认黑/白顶点色、零方向或退化切线会回退到网格法线；RGBA 模式下 A 仍参与宽度。

## 模板描边预设

“模板”中的“模板描边预设”将三个按钮放在同一组：

- **内**：显示本体、投射阴影、写入模板位 1，关闭描边，队列为 2000。
- **外**：只绘制描边，不投影，以 NotEqual 排除模板位 1，队列为 2001。
- **恢复默认**：还原这组预设修改的模板、渲染模式、队列、显示/投影/描边开关，以及描边颜色、宽度和光照强度；保留主色、贴图、光影、MatCap、边缘光等其他配置。

原模型材质使用“内”，复制模型并为副本创建独立材质，使用“外”。两份模型保持相同蒙皮、网格、变换和形态键。
需要双重描边时，在应用“内”后手动开启其描边作为第一圈，再设置“外”的描边更宽。
内材质的描边模板也已配置为写入位 1，因此手动开启后仍能与外材质配合。
手动开启内描边时，以 NotEqual 排除本体已写入的模板区域，再将外部描边写入位 1，避免耳根等相交部件的壳面覆盖头部表面。
眼睛演示场景显式开启第一圈以展示黑白双重描边，这不影响“内”按钮默认关闭描边的行为。

“显示本体”关闭后，surface pass 在片元中裁掉；不需要删除模型的材质槽。
模板位 1 只是预设，其他效果也使用时需自行分配 Ref/ReadMask/WriteMask。

## 渲染模式

不透明、镂空、透明、预乘透明、相加和自定义。
切换预设时同步 Blend、ZWrite、描边 ZWrite、RenderType、VRCFallback 和队列。
其他属性编辑不会重新覆盖手工渲染状态。
高级区可编辑混合、深度测试、颜色写入、Offset、AlphaToCoverage、投影剔除及模板完整操作。

窗口纹理参与透明投影时，ShadowCaster 内使用光源相机坐标，无法保证与观察相机的花纹一致。
要稳定投影，应把 Alpha 放到 UV 遮罩，并让屏幕层保留 Alpha。

VR 接入使用 Unity 的 instancing/stereo 宏，含每眼窗口坐标处理。
GPU 检查在桌面 D3D11 完成；未进行 VRChat 上传或头显双眼实机验收。
Android Avatar 限制见 [VRChat 官方文档](https://creators.vrchat.com/platforms/android/quest-content-limitations/)。

## 飞碟眼睛

`Samples/CosmicCat` 包含源工程窗口分支的烘焙颜色/遮罩、验证用眼睛网格和迁移记录。
`HoShader > Effect BIRP > 创建五层与飞碟眼睛演示` 在 Assets/HoShaderEffectDemo 创建材质、预制体和场景。
菜单会新建/打开演示场景，先提示保存当前场景；不会修改原模型。
已存在同名演示材质会按预设重置，建议复制演示材质后再制作自己的版本。

- 主色 1：窗口采样，平铺 3.16，旋转 16.3°，旋转中心 (0,0)；贴图已烘焙为橄榄绿/白。
- 主色 2：绿色，UV0 遮罩槽，等待你重新展开 UV 并烘焙最终空间遮罩。
- 主色 3：窗口采样，平铺 0.5，旋转 29.9°，旋转中心 (0,0)；黄色按窗口遮罩混合。
- 阴影：直接三段参数；参考分界为 0.77 / 0.505，阴影不再使用通用 Soft Light 混合。

当前已保存的眼睛网格不存在“渐变”Attribute，UV 的 V≈1。
导出工具只在副本上自动展开 UV，验证遮罩不会还原尚未提供的绿色分区。
最终应替换模型 UV 和主色 2 的遮罩；原始 Blender 工程没有被保存或覆盖。

`Tools/ExportCosmicCat.py` 是针对该工程的可重跑导出工具，支持在 `--` 后传入 blend 路径和输出目录。
不会保存源 .blend。导出的 OBJ 是静态材质验证网格；Avatar 蒙皮模型继续沿用你的正式导出流程。

## 验证

`Validation/Editor/EffectBIRPValidation.cs` 提供 Unity batchmode GPU 检查入口 `EffectBIRPValidation.Run`。
使用隔离的验证工程，入口会替换场景并退出 Editor，请勿在正在编辑的工程中执行。

覆盖五层/八种采样、独立 UV、每层 HSV 的 HDR 保留及混合前独立调色、16 种层组合及 MatCap/Rim 四种组合的 pass warmup、24 种混合的有限值及部分数值、
透明/镂空/预乘、亮面与三阶分区、阴影强度、AO、真实 Directional ShadowCaster、投射开关、
贴花范围、遮罩反转、MatCap 坐标/滚转/mip 模糊、Rim 菲涅尔/受光背光方向、两项的遮罩/透明度/阴影/光照、双圈模板及零厚度删除。
测试图像与报告默认输出到
`D:/runtime_scratch/effect-validation`，可通过 `HO_EFFECT_VALIDATION_OUTPUT` 覆盖。

LWGUI is maintained in this repository: [fork, local installation and release packages](../LWGUI/FORK.md).
