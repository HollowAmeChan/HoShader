# HoShader Effect URP

Inspector now uses the optional **HoShader LWGUI 1.41.6** package. Install once in the Unity project through Package Manager > Add package from disk (select HoShader/LWGUI/package.json), or Client.Add with:

```text
file:D:/Unity_Fork/HoShader/LWGUI
```

Without a compatible LWGUI package, the Inspector falls back to Unity native flat properties. Material validation remains in the package's core Editor assembly in both modes. Grouping and controls are declared in ShaderLab; no custom HEX/ST/clipboard framework is included in this first pass. See [the repository adoption record](../docs/material-platform/11-lwgui-adoption.md).


包名 `com.hoshader.effect-urp`。在 `Ho/Effect/URP` 菜单下选择五层特效 `Layered Toon`、舞台大屏 `Stage Screen`、灯带 `Stage Marquee` 或程序画面 `Stage Signal`。
基线为 Unity 6000.3 与 URP 17.3，标准 URP 和同版本 HoURP 均可用。

不透明与镂空材质提供 MotionVectors Pass，使用物体及骨骼动画的上一帧位置；镂空覆盖复用本体的全部图层、投射和遮罩。透明及 Custom 模式不写入物体运动向量。主色图案的 UV／颜色动画只改变当前覆盖，不作为网格运动计算。

## 舞台材质与组件

在 Package Manager 的 Samples 页导入 **Stage Displays**，得到 LED、灯管、CRT、清洁画面、追逐灯带和弧瓣图案六个材质。大屏初始画面为黑，给材质指定纹理或在显示面添加 `HoStageScreen`。

- [舞台大屏](Documentation~/StageScreen.md) 支持普通纹理、机位输出、独立机位、视频和节目回授。面板风格可由 `HoStagePresets.ApplyScreen` 切换。
- [灯带与程序画面](Documentation~/StageLighting.md) 说明相位、外部时钟和 13 个图案。用 `ApplyMarquee` 配置灯具，用 `ApplySignal` 生成纹样参数。
- `Layered Toon` 保留 `_AdditionalLightStrength`。降低 `_AdditionalLightSaturation` 可减少彩灯染色。将 `_AdditionalLightLimit` 设为正数可限制附加光总贡献的最大 RGB 分量。默认饱和度 1、限幅 0，主光和自发光独立。

## 安装

在 Package Manager 中选择 **Add package from disk**，打开 `Effect_URP/package.json`。
内置 Video 模块由 UPM 依赖声明。自定义程序集调用大屏 API 时引用 `HoShader.EffectURP.Runtime`。
已用 HoURP 替换 `com.unity.render-pipelines.universal` 的工程继续使用原有的管线包。
基础材质无需 HoURP Renderer Feature、lilToon 或运行时脚本。Shader 内置可选的 Ho-GeometryBuffer、Ho-ObjectBuffer、Ho-SurfaceBuffer 和描边几何 pass；没有安装对应 Feature 时这些 pass 不参与普通 URP 绘制。可选 GD 描边模式使用现有 Ho-GeometryData 数据发布功能。
安装 `lilToon-URP-Extensions` 后，Effect 还会向 AC 的 `HoSurfaceSemantic` pass 写入表面语义 lane；lane 受 OB 部件标签门控。语义权重默认是 1，可用材质权重和 UV0 的 R 通道遮罩调整。

已有 BIRP 材质可以先复制一份，再在 Inspector 将 Shader 换成 `Ho/Effect/URP/Layered Toon`。
两版共有属性的名字、默认值、纹理槽和局部关键字一致，切换时保留原材质的队列、混合、深度及模板参数。URP 另外提供图层 MatCap 采样与独立公转、自转参数；柔光统一使用标准算法。
两版包可以同时安装，属性布局保持一致，管线专属绘制与材质面板分别维护。

面板沿用 BIRP 版的标题栏、语言切换、组件折叠栏、编译开关、纹理变换按钮和预设菜单。

颜色右侧提供 RGB Hex 快捷输入，支持 `RRGGBB`、`#RRGGBB` 和三位 `RGB` 简写。
回车或失焦后提交，保留 Alpha 与 HDR 强度；多材质编辑时分别保留各材质的 Alpha 与 HDR 强度。

## 五层主色

按 1 → 5 的顺序合成。每层支持：

- UV0 / UV1 / UV2 / UV3。
- 窗口坐标：按眼睛计算的屏幕 UV，可选择宽高比校正。
- 三平面：物体 / 世界空间，原点、XYZ 旋转、尺寸、混合锐度。
- 平面投射：XY / XZ / YZ，无边界裁切。
- 贴花投射：有限的投射盒、深度、背面剔除。此功能给当前网格投射颜色，不是向其他 Renderer 投射的 Decal Projector。
- MatCap：法线与视线生成坐标，不需要手动指定原点、半径或绑定骨骼；可独立设置 UV1 的 XY 混合、滚转抵消、透视修正和 VR 视差。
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
制作材质动画时先启用对应层，再通过“强度”实现显隐；单独动画复选框数值不能创建被裁掉的 shader variant。

采样共用一个明确的 Linear / Repeat sampler，避免五层和光影贴图超过 D3D11 的 16 sampler 限制。
贴花边界由投射范围计算；每张纹理的 Importer Filter/Wrap 不单独控制这一共享采样器。
一般遮罩、AO、厚度、深度偏移和灰度渐变因子使用线性数据（关闭 sRGB）。
颜色贴图使用 sRGB。若复现 Blender 的 sRGB 因子运算，应先按源色彩空间烘焙为线性遮罩。

### 图层 MatCap 与双重运动

采样方式选择 **MatCap**（编号 8）。第 0～7 种采样方式的编号、计算和默认值保持不变；图层 MatCap 不需要开启光影面板中的独立 MatCap 效果，两者可同时使用。

- UV1 混合的 X / Y 分别把法线投影坐标混入网格第二套 UV；没有第二套 UV 时保持 0。
- 平铺以旋转中心为基准，默认为 `(0.5, 0.5)`；增加平铺数值会缩小图案，不会把公转轨道移走。偏移与流动在缩放、自转后应用。
- 公转半径使用未缩放的 0～1 MatCap UV 单位，XY 相等为圆形轨道，不等为椭圆。公转围绕旋转中心，公转速度为度/秒，相位为度。
- 旋转角度与自转速度控制图案围绕自身中心的旋转，不会改变公转中心；自转速度为度/秒。每层的速度与相位互相独立。
- 默认限制贴图范围，变换后坐标超出 0～1 的部分不参与混合，避免缩小图案后重复铺满物体；关闭后允许 Repeat。
- 黑底且 Alpha 为 1 的图案可使用相加混合。需要严格去除黑底时，将图案同时放入本层遮罩，遮罩坐标选“跟随主色”，通道选“亮度”。

运动在 MatCap 平面中发生，图案随视角与表面法线分布变化，不代表围绕物体背面的真实三维轨道。球形表面在正交视角下可保持图案的屏幕形状；明显偏离球形或法线不连续处仍可能变形。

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

“光照强度”影响环境光/光照探针、主光源颜色和附加灯光；三段阴影可独立控制。
附加灯光随 URP Asset 的设置走逐顶点补光、逐像素灯光或 Forward+ 灯光循环。
实时阴影强度和灯光衰减使用 URP 的设置与算法，数值和 BIRP 不一定相同。
本包面向动态特效，环境光支持光照探针；没有 Lightmap、Meta 烘焙或 Deferred GBuffer Pass。

## MatCap 与边缘光

按 lilToon 的 `lilCalcMatCapUV`、`lilGetMatCap` 和 `lilGetRim` 迁移，保留其核心参数，
继续使用本包的 24 种混合模式。两项位于“光影”分组，默认关闭，各自使用本地 keyword 裁掉未启用代码。
启用后可在材质动画中通过各自的“强度”控制显隐。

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
- 方向 / 厚度修正：网格法线、RGB 方向、RGBA 方向 / 宽度、GD 方向 / 厚度四种模式。RGB / RGBA 兼容 lilToon 与 HoUnityTools 的 FBX 描边后处理输出。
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

### GD 方向 / 厚度

与 lilToon 的 `GD (Direction + Width)` 使用相同的 Ho-GeometryData 数据：

1. 工程安装 `lilToon-URP-Extensions`，在当前 Universal Renderer 中启用已有的 `Ho-GeometryData` Renderer Feature。
2. 目标对象添加 `Ho-GeometryData OutlineCorrection`，指定目标 Renderer，点击“生成 / 更新描边修正”。支持 MeshRenderer 和 SkinnedMeshRenderer。
3. 材质开启描边，在“描边 → 宽度”中把“方向 / 厚度修正”设为 **GD 方向 / 厚度**。双层描边时，两个材质和两个 Renderer 都需要相应配置。

GD 通过 Renderer 的绑定槽和原始顶点编号读取方向 / 厚度，不占用网格顶点色或 UV。
RGB 解码方向，A 原值乘以描边宽度；不做 Alpha 重映射，也不再乘顶点色厚度通道。
宽度遮罩、固定屏幕宽度、Z 偏移和零厚度删除继续生效。
未安装发布包、Feature 未启用、目标没有绑定或顶点数据无效时，回退到网格法线和未修正的宽度，不会把网格顶点色误当 GD 数据。
与现有 GD 生产端一样，参与静态合批的对象不能按原始顶点索引读取修正数据，应关闭目标对象的 Batching Static。
修正数据由原 Mesh 的切线空间编码，随后使用当前网格 / 蒙皮的法线和切线解码。
包内的 Ho pass 只写通用几何、身份和表面数值协议，不强制依赖 HoURP 包；普通 URP 可继续独立安装。Effect 材质的 SSS 厚度默认为零，因此它可以作为 SSS 前景遮挡体而不会自行产生 SSS。

## 模板描边预设

“模板”中的“模板描边预设”将三个按钮放在同一组：

- **内**：显示本体、投射阴影、写入模板位 1，关闭描边，队列为 2000。
- **外**：只绘制描边，不投影，以 NotEqual 排除模板位 1，队列为 2001。
- **恢复默认**：还原这组预设修改的模板、渲染模式、队列、显示/投影/描边开关，以及描边颜色、宽度和光照强度；保留主色、贴图、光影、MatCap、边缘光等其他配置。

原模型材质使用“内”，复制模型并为副本创建独立材质，使用“外”。两份模型保持相同蒙皮、网格、变换和形态键。
需要双重描边时，在应用“内”后手动开启其描边作为第一圈，再设置“外”的描边更宽。
内材质的描边模板也已配置为写入位 1，因此手动开启后仍能与外材质配合。
手动开启内描边时，以 NotEqual 排除本体已写入的模板区域，再将外部描边写入位 1，避免耳根等相交部件的壳面覆盖头部表面。
需要双层描边时显式开启第一圈；“内”按钮默认关闭描边。

“显示本体”关闭后，本体在前向和相机深度通道里裁掉，无需删除模型的材质槽。
URP 的“内”预设默认关闭描边 ZWrite，描边仍写模板，避免相交模型的外壳先写深度而挡住后来绘制的本体。
可在高级区单独修改描边 ZWrite。模板位 1 只是预设，其他效果使用模板时需自行分配 Ref/ReadMask/WriteMask。

## 渲染模式

不透明、镂空、透明、预乘透明、相加和自定义。
切换渲染模式时同步 Blend、ZWrite、描边 ZWrite、RenderType 和队列。
其他属性编辑不会重新覆盖手工渲染状态。
高级区可编辑混合、深度测试、颜色写入、Offset、AlphaToCoverage、投影剔除及模板完整操作。

在 **Forward / Forward+** 下，标准 `SRPDefaultUnlit` 和 `UniversalForwardOnly` Pass 自动绘制本体和描边。
需要描边时保持 Universal Renderer 的 **Depth Priming Mode** 为 **Disabled**（默认值）。
强制 Depth Priming 会让不透明物体使用深度等值测试，而本体的预通道不包含外扩描边。
相机需要深度或法线时，`DepthOnly` 和 `DepthNormalsOnly` 按本体的镂空遮罩裁切。
URP 把逐像素附加灯光合并进本体再进行混合；自定义 Blend 状态下，其结果可能与 BIRP 的独立加光 Pass 不同。

窗口纹理参与透明投影时，ShadowCaster 内使用光源相机坐标，无法保证与观察相机的花纹一致。
要稳定投影，应把 Alpha 放到 UV 遮罩，并让屏幕层保留 Alpha。

保留 Unity instancing/stereo 宏及每眼窗口坐标处理。头显和移动端未做实机验收。

## 功能介绍

- 五层主色按顺序合成，每层可使用 UV、窗口、三平面、平面投射、贴花或 MatCap 坐标，并分别设置变换、颜色、遮罩与混合方式。
- 原生阴影和三段阴影提供颜色、强度、遮罩与实时投影接收控制，面部 SDF 可参与光照分级。
- MatCap 与边缘光支持独立遮罩、混合、阴影响应和动画参数。
- 内外描边可组合模板测试、描边宽度/颜色遮罩及透明度、深度和队列设置。

各属性的坐标、混合、阴影和描边行为见上文对应章节。材质可直接从 Shader 创建，按需连接贴图与遮罩。

## 验证

验证入口与复跑方式见 [Tests~/README.md](Tests~/README.md)。

LWGUI is maintained in this repository: [fork, local installation and release packages](../LWGUI/FORK.md).
