# Fur URP：绒毛与动物体毛技术规划

> 研发档案，保留当时的条件、结论与参考路径。当前功能见 [Fur_URP 使用手册](../../../Fur_URP/Documentation~/index.md)。

研究日期：2026-10-04。状态：包初始化完成，文献、UnityFurURP、本机 lilToon/Poiyomi、DCC 毛发系统与标准 URP 源码初步研究完成；下列设计均未实现，也未经过画面或性能验证。

实现更新：绒毛基础 Shader 与 UI 已完成，三条渲染路径基础 GPU 检查通过，详见 [绒毛原型](Fuzz_URP.md)。下列三模式路线图仍针对尚未实现的通用毛发，不代表绒毛阶段没有代码。

详细参考观察见 [参考实现研究](Reference_Implementations.md)，当前产品分类、三模式与简单贴图输入见 [Shader 与 UI 设计](Shader_and_UI_Architecture.md)，混合核心任务见 [默认 Fin 插片图片与程序化形态](Shell_Fin_Hybrid_Assets.md)。

新增 [DCC 与离线渲染研究](DCC_and_Offline_Fur.md)：补充 groom、分区导向与成束、数据导入、专用纤维散射、深阴影、毛间光传输和高质量动态。曲线与逐束造型对接归入独立资产驱动类型；通用毛发先完成贴图驱动的基础实现。

## 1. 目标与初步判断

先做覆盖物体表面的绒毛、短至中等长度动物体毛。质量、毛流可控性和近景稳定性优先，暂不设硬性性能预算；第一阶段不扩展到长发发型或跨管线支持。高成本光照与覆盖研究可供基础实现参考，曲线/groom/逐束造型、分段动力学和缓存对接单独规划。

基础 Shader 分为 **绒毛 / 通用毛发**，共用简洁材质面板；另设 **资产驱动毛发（暂名）** 处理跨系统资产和实现。通用毛发只需普通网格与颜色、疏密、长度、方向、粗糙度、透光度等简单贴图，几何样式为 **Shell / Fin / 混合** 三选一。**视差毛发排除**，不规划 POM 或视线 UV 偏移方案。

毛发效果需要同时解决几何覆盖、毛流、纤维光照、遮挡和抗锯齿。单纯向法线挤出多层带噪声表面，可以作为验证起点，但不能作为最终品质的充分条件。

**基础实现方向：**先建立共同贴图输入、程序化 Shell 和自动生成的 Fin，再完成混合的“内部 Shell、边缘 Fin”。包内提供默认 Fin 插片图片；毛长、粗细、疏密、方向、弯曲与根尖形态通过 Shader 参数调节，不要求毛形资产或配套烘焙流程。

## 2. 几何表示候选

| 路线 | 适合验证的效果 | 主要代价与问题 | 本包的候选用途 |
| --- | --- | --- | --- |
| Shell：对毛体积做多层表面采样 | 密集绒毛、短底绒、整体蓬松厚度 | 斜视分层、UV 密度变化、弯曲近似、重复覆盖 | 最先建立的效果基准 |
| Fin：自动生成侧立条带 | 表面毛片覆盖、掠视角轮廓与毛尖 | 接缝、双面法线、拓扑相关分布与蒙皮 | 通用毛发基础模式 |
| Shell + Fin：内部壳片、边缘侧立毛片 | 体积与轮廓互补 | 参数匹配、默认 Fin 图片、平滑过渡与重复覆盖 | 通用毛发核心混合模式 |
| Strand：显式曲线转 ribbon/细管 | 近景可辨单根毛、梳理毛流、针毛 | 曲线资产、绑定、插值与采样成本 | 独立资产驱动类别候选 |
| Hair cards：预制毛束片 | 明显成束或局部长毛 | 专用制作资产与映射 | 后续独立研究 |
| lilToon 式程序化插片 | 风格化毛发、方向明显的毛片 | 分布依赖拓扑、平面感、覆盖连续性 | 参考资料，不增加基础模式 |
| 实体多边形毛束 | 风格化蓬松块面、可见针毛束 | 根部连接、形状和法线 | 后续研究，不增加基础模式 |
| 体积 ray march | 密集毛体积的连续积分 | 密度、方向和光传输数据 | 后续独立研究 |

Shell 与 Fin 的原始研究使用体积切片表示毛发，并用侧立 Fin 修补轮廓。这支持把轮廓视角纳入首批验证，不能仅凭正视图决定方案。[Lengyel 等，Real-Time Fur over Arbitrary Surfaces，2001](https://gfx.cs.princeton.edu/pubs/Lengyel_2001_RFO/index.php)。

显式毛丝在 Unity 内有官方研究实现可参考：Demo Team Hair 提供程序化根分布、groom 导入、蒙皮和多种毛丝表示，并列出 URP 支持；其高质量 compute line renderer 属于 HDRP 路线。这里仅将它作为架构参考，不能据此承诺本包在 URP 17.3 的品质或兼容性，也暂不引入其依赖。[Unity Demo Team Hair](https://github.com/Unity-Technologies/com.unity.demoteam.hair)。

## 3. 毛流与数据契约草案

以下是实现前的候选契约，尚不冻结材质属性名称或贴图打包方式。

- **简单贴图为基础契约。**颜色读取 RGB，疏密/长度/粗糙度/透光度按明确的线性标量定义，方向图统一切线空间解码。所有槽可用标量和默认资源起步；三种模式共用相同语义。完整约定见 [类型与贴图输入](Shader_and_UI_Architecture.md)。
- **曲线资产对接单独归类。**Guide、逐束造型、分区插值、根绑定与缓存属于资产驱动类型，详见 [Groom 研究](DCC_and_Offline_Fur.md)。

- **长度、密度、粗细分别控制。**密度控制根数量或体积占据率，粗细控制单根覆盖，长度控制挤出/曲线长度；三者不能由一个噪声阈值隐式绑定。世界尺寸优先用米表达，并验证非均匀缩放。
- **毛流由切线空间方向图控制**，与模型法线组合成生长方向；弯曲与贴伏度另设参数。高光使用沿毛曲线的局部纤维切线，而不是直接复用基底表面的 normal map。
- **颜色沿根到尖变化**，动物斑纹绑定表面根部 UV，随机属性保持稳定；Shell 与 Fin 不改用各自独立斑纹。
- **跨层一致性：**Shell 的程序化覆盖使用稳定随机信息和统一层高变化，避免逐层无关噪声。该连续性在 Shader 中处理，不要求预烘焙体积切片。
- **占据率与透射率分开理解：**Alpha Clip 的纤维覆盖和 Alpha Blend 的介质不透明度需要不同标定。体积混合路线应按层间步长校准光学厚度，防止仅增加层数就改变整体颜色和不透明度。
- **资产要求：**第一批模型至少有 UV、法线和切线；检查镜像 UV、UV 接缝、三角形密度差异、硬边和负缩放。毛根分布对照按世界面积采样，避免密度被 UV 拉伸主导。
- **动画要求：**根部锚定变形后的表面；所有几何路径扩展剔除 bounds。静态验证通过后再加入 SkinnedMeshRenderer，最后验证前后帧曲线位置和 motion vectors。

## 4. 光照和毛体积遮挡

人发研究表明纤维有方向相关的多重高光，普通表面高光不足以覆盖这些行为。可用简化 Kajiya–Kay 风格响应建立调试基准，再对照 Marschner 风格的反射、透射和内部反射瓣。简化双瓣或艺术透射只能标为近似模型。[Marschner 等，Light Scattering from Human Hair Fibers，2003](https://www.cs.cornell.edu/~srm/publications/SG03-hair-abstract.html)。

动物毛还可能具有散射性的髓质（medulla）。Yan 等的模型针对这种结构，并处理近场/远场反射；因此本包不把“沿用人发 Shader”视为动物毛物理模型的完整答案。初期可用可控的宽散射响应作近似，完整髓质模型作为后续对照目标。[Yan 等，An Efficient and Practical Near and Far Field Fur Reflectance Model，2017](https://sites.cs.ucsb.edu/~lingqi/project_page/fur2/index.html)。

本包后续应分别检查三类阴影：场景投到毛上的阴影、毛投到场景上的阴影，以及毛体积内部的自遮挡。根部渐暗可作为艺术近似，不能称为已解决纤维间阴影。白毛还要验证多次散射的补偿，防止用固定 rim 或无源发光掩盖缺失的光传输。

多次散射会显著影响浅色纤维的外观，这与单纤维反射模型是两项工作。[Cornell：Realistic Rendering of Human Hair](https://www.cs.cornell.edu/~srm/research/hair.html)。

建议先完成主光、附加灯、接收阴影、GI/反射与雾的独立调试，再比较根部 AO 近似与密度积分/opacity shadow 路线。环境响应需要根据纤维方向设计；直接沿用表面 GGX 探针采样仅可作为基准。

DCC 与离线研究进一步区分单根内部光路和毛间多次散射；预积分/LUT 不替代毛群 GI，深阴影不替代散射。这些作为光照研究依据；基础版先完成三种模式下共同的粗糙度、透光度和阴影输入，不要求先搭建路径追踪或 groom 导入器。

## 5. URP 17.3 接入策略

版本依据：本机 Skin 验证工程的标准 PackageCache 中，`com.unity.render-pipelines.universal` 的 `package.json` 为 17.3.0，目标 Unity 6000.3。研究读取标准缓存源码，不依赖隔壁 HoURP 修改版。

### 额外几何如何绘制

URP 根据绘制阶段和 ShaderTagId 选择 Shader Pass。多层 Shell 必须由明确的重绘调度或一次生成多层几何来产生，不能假设写几十个同名 `UniversalForward` Pass 就会自动得到几十层毛发。

初步候选：一个 Fur Renderer Feature 用 RenderGraph 管理额外毛几何绘制，底面走常规管线，毛层使用专用 Pass 或单独几何；另一候选是把生成几何作为普通 Renderer 注册，或在其几何阶段生成各层。UnityFurURP 展示了后一类路径；Renderer Feature 不是毛发实现的必需条件。先比较蒙皮、阴影和深度集成难度，不提前规定必须只靠一个材质完成。

Unity 官方 RenderGraph 文档说明了 `RecordRenderGraph`、RendererList 和颜色/深度附件的使用。读取阴影或 SSAO 等资源也要声明依赖。[编写 Render Pass](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/render-graph-write-render-pass.html)、[绘制对象](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/render-graph-draw-objects-in-a-pass.html)。

本地源码观察：`Runtime/Passes/DrawObjectsPass.cs` 使用 ShaderTagId 列表建立绘制设置；`RenderObjectsPass.cs` 中的 `RecordRenderGraph` 声明 activeColor、activeDepth、阴影贴图及 SSAO 资源。后续直接绘制或实例化的方案仍需确认实际 API、每层参数更新和变形数据来源。

### 阴影、深度与路径约束

- 标准主光/附加光阴影阶段使用 shadow renderer lists。**推论：**只在相机颜色阶段补画毛层，不会自动把相同几何补入阴影图；需要普通 Renderer 的 ShadowCaster、生成毛几何或独立毛阴影方案。后续必须先验证该接入点。
- 自定义 color pass 即便修改 activeDepth，也不等于先前生成的 camera depth texture、depth normals 或 motion vectors 自动更新。SSAO、景深、TAA 和其他透明物体的遮挡关系需分别设计。
- Forward/Forward+ 优先建立基准；Deferred 中毛纤维仍候选使用独立前向光照路径，不把纤维响应强行装入默认表面 GBuffer。
- Geometry Shader 仅可列为桌面实验候选，不作为当前包必须具备的能力；层调度、生成几何与毛丝数据来源仍待对照。
- 当前不承诺移动、XR、所有图形 API、相机堆叠或旧版 Compatibility Mode。Scene View、多相机和阴影级联应在基础阶段纳入验证。

源码复查位置：`_Release/_UnityTest/SkinURPValidation/Library/PackageCache/com.unity.render-pipelines.universal@40f8b5b9939e/Runtime/Passes/` 下的 `DrawObjectsPass.cs`、`RenderObjectsPass.cs`、`MainLightShadowCasterPass.cs` 和 `AdditionalLightsShadowCasterPass.cs`。缓存 hash 可能随项目解析改变。

## 6. 覆盖、排序与抗锯齿的实验设计

以下均为本包拟做的实验，尚无质量结论。

| 方式 | 优先观察的问题 |
| --- | --- |
| Alpha Clip + 深度写入 | 掠视角硬边、毛尖消失、噪点与远景闪烁 |
| MSAA + Alpha-to-Coverage | 实际目标是否使用多采样附件、不同样本数覆盖差异、阴影是否另行处理 |
| Alpha Blend / 预乘混合 | 多物体交错和自身凹面排序；不能假设按 Shell 内外顺序就足够 |
| Weighted blended OIT | 是否改善交错，同时检查高不透明度与颜色偏差；不宣称精确排序 |
| 随机覆盖 + 时间累积 | 镜头移动、物体运动、脱遮挡；需要正确运动矢量和历史管理 |

增加几何层数或根数量不能替代抗锯齿。即使性能不敏感，也要记录 draw calls、GPU 时间和覆盖量，区分几何不足、采样不足与过度叠加造成的问题。

## 7. 分阶段计划与验收

| 阶段 | 工作 | 验收依据 |
| --- | --- | --- |
| P0（本次） | 初始化包、记录研究与方案 | 包清单有效、目录和 GUID 完整、无渲染代码 |
| P1（待开始） | 共同参数/贴图契约、基底、默认 Fin 插片图片 | 简单输入即可用，形态在 Shader 中调节 |
| P2 | Shell 与自动 Fin 独立实现 | 相同贴图下颜色、长度、方向、密度一致 |
| P3 | 内部 Shell / 边缘 Fin 混合 | 镜头移动无明显硬切、片面露出、重复加厚或发黑 |
| P4 | 光照/覆盖/阴影/深度法线一致性，蒙皮与可选惯性 | 粗糙度/透光度响应可控，纹理 mip 和动态覆盖稳定 |
| P5 | 共享 UI、预设、示例、播放器与性能记录 | 模式切换保留共同输入，默认纹理随构建加载 |

第一批场景建议：球体检查轮廓，弯曲平面检查梳理和层间连续性，带 UV 接缝模型检查密度，蒙皮模型检查关节处变形，两只交错毛物体检查排序，白毛逆光检查透射和阴影。所有阶段保留固定镜头截图与移动序列；基本几何体测试不代替真实动物模型的外观验收。

**开始实现前待确定：**第一批美术参考与最近观察距离、主要桌面图形 API、是否首版就需要骨骼动画。这些不会阻碍本次包初始化，但会影响 P1 的有效验收范围。

## 8. 本次完成边界

已添加包清单、许可证、目录占位、README、CHANGELOG 和 Unity 导入目录/文件所需的 `.meta`；根 README 登记包，忽略规则允许提交 Documentation~。已静态检查包 JSON、GUID 和文件范围。

随后研究 UnityFurURP 的三种几何与惯性响应、本机 lilToon 插片、Poiyomi Shell/lilFur 和魔改 lilToon 的共享面板，补充两个表现入口与组分设计。参考仓库统一放在根目录被忽略的 `research/`；已有 Poiyomi 解包资料留在 `research~/`。这些资料没有移入包内容。

本轮增加 Maya/XGen、Blender/Cycles、Yeti、Ornatrix 与离线光传输研究。按最新产品边界，重资产对接独立归类；基础优先贴图驱动的三模式与默认 Fin 插片图片。原始 Blender 官方文档快照保留在 `research/OfflineFur/`，不提交。

上述研究阶段未创建渲染代码。随后已实现绒毛基础 Shader/HLSL、材质面板、bounds 组件和对照场景菜单，并执行独立 Unity/GPU 验证；未实现通用毛发 Fin/混合或播放器验证。具体实现边界以 [绒毛原型](Fuzz_URP.md) 为准。
