# DCC 毛发系统与离线渲染研究

> 研发档案，保留当时的条件、结论与参考路径。当前功能见 [Fur_URP 使用手册](../../../Fur_URP/Documentation~/index.md)。

日期：2026-10-04。范围：Maya 2026 XGen Interactive Groom、Blender 4.5 Hair Curves/Cycles、Yeti、Ornatrix Maya 5，以及代表性的离线纤维光传输论文。仅阅读官方文档与论文，没有运行 DCC、插件或渲染基准。下文明确区分参考功能与本包设计建议。

**当前分类边界：**曲线、逐束造型与 groom/导向毛资产对接属于独立的“资产驱动毛发”（暂名）。本文的系统设计建议面向该类型；它们不是通用毛发的开发或使用前置条件。通用毛发输入简单贴图，先实现 Shell / Fin / 内部 Shell + 边缘 Fin 混合，并提供默认 Fin 插片图片，见 [当前产品设计](Shader_and_UI_Architecture.md)。

## 1. 本轮修正

此前几何研究之外还存在跨系统的资产和光传输工作。对于需要曲线与逐束造型的资产驱动毛发，本轮整理以下四层：

1. **Groom 与资产处理**：毛根、导向曲线、区域、成束、根尖半径、属性与动画缓存。
2. **几何表示**：将毛发数据表现为毛丝、毛片、Shell/Fin 或体积；几何路线不是资产本身。
3. **纤维和毛群光传输**：单纤维散射、毛间多次散射、光学厚度、透射和投影。
4. **变形、动力学和采样**：蒙皮根部绑定、约束/碰撞、亚像素覆盖、时间采样和运动模糊。

基础绒毛 / 通用毛发共享简洁 UI，资产驱动类型另行规划其资产工具、实例数据和内部实现；可复用常用材质分组。所有类型排除视差毛发。离线光照研究也可作为基础光照的参考，不强迫基础类型采用 DCC 数据流程。

## 2. Maya / XGen：分层修改与区域导向

XGen Interactive Groom 使用有顺序的 modifier stack，包含 Sculpt、Clump、Noise、Cut、Guide、Collision 和缓存等操作；顺序会影响最终形状。Guide 可以通过 region maps 控制影响范围并接入动态曲线。[Maya 2026：Modifiers](https://help.autodesk.com/cloudhelp/2026/ENU/Maya-CharEffEnvBuild/files/GUID-47E4B5C8-57AE-461F-881F-54F713E8C99D.htm)。

Guide 与 Linear Wire 都可驱动形状/动画，但语义不同；区域图能够限制跨区域插值，参考状态用于保留原始 groom 形状。[Guide / Linear Wire](https://help.autodesk.com/cloudhelp/2026/ENU/Maya-CharEffEnvBuild/files/GUID-A60FDA8F-7CCF-4B9A-88B5-52E400843847.htm)。

**本包建议：**

- 切线空间方向贴图可以表达局部方向，不能替代具有多段曲率的导向曲线。方向贴图仍可用于快速制作简单绒毛。
- 鼻尖、耳朵、腹部、背部、毛流分缝等区域需要独立插值控制；不能无条件混合空间最近的 guides。
- 成束、卷曲、扰动、修剪应是明确顺序的资产处理步骤。首版可以固定处理顺序和少量参数，不必建立节点编辑器或 lilblock。
- 保留 reference/rest groom 和分区，不把模拟后的世界位置当作新的静止毛流。

## 3. Blender：导向曲线、表面附着与 Cycles 着色

本轮采用版本明确的 Blender 4.5 文档，不把 Hair Curves 和旧粒子毛发系统混为一谈。

Interpolate Hair Curves 支持从 guides 在表面生成密集曲线，包含密度遮罩、稳定 seed、guide 数量、Poisson disk 分布和按 mesh islands 分区；需要匹配的表面与 Surface UV Map。[Interpolate Hair Curves](https://docs.blender.org/manual/en/4.5/modeling/geometry_nodes/hair/generation/interpolate_hair_curves.html)。

Clump Hair Curves 使用 guide 映射，提供沿毛长的影响形状、尖端散开、随机簇偏移与长度保持。[Clump Hair Curves](https://docs.blender.org/manual/en/4.5/modeling/geometry_nodes/hair/guides/clump_hair_curves.html)。

Deform Curves on Surface 利用原始/求值后表面的根部位置及法线/切线差异变换曲线，依赖 rest position 与 surface UV 附着数据。[Deform Curves on Surface](https://docs.blender.org/manual/en/4.5/modeling/geometry_nodes/curve/operations/deform_curves_on_surface.html)。

**本包建议：**根位置、初始根坐标系与曲线局部形状必须分别保存。导向毛插值应比较局部曲线/方向框架和统一弧长采样，避免世界空间逐点线性混合把长度压短、把卷曲摊平。具体插值算法尚待实验，不宣称已复现 Blender 内部实现。

Cycles 的 Principled Hair BSDF 提供 Chiang 与 Huang 模型、直接颜色/黑色素/吸收系数参数化和逐毛随机属性；Huang 使用微表面反射/透射，并支持椭圆截面。它是 Cycles 专用的纤维着色。[Principled Hair BSDF](https://docs.blender.org/manual/en/4.5/render/shader_nodes/shader/hair_principled.html)。

**本包推论：**模型截面方向、纵向/方位向粗糙度、吸收、cuticle 引起的高光偏移等应纳入高质量实验。椭圆截面的附加数据必须有来源，不能把基底表面法线当作每根纤维的截面方向。直接毛色可继续作为简洁 UI 的主控，内部映射到吸收；黑色素属于可选高级创作方式，不强迫动物斑纹通过人发配色预设表达。

## 4. 插件参考：Yeti 与 Ornatrix

### Yeti

Yeti 的 Grow 从粒子根位置创建纤维，Guide/Comb 在后续控制形状；Clumping 可设置簇尺度、根尖吸引、扭转与散毛。[Grow](https://docs.peregrinelabs.com/ref/nodes/grow)、[Guide](https://docs.peregrinelabs.com/ref/nodes/guide)、[Clumping](https://docs.peregrinelabs.com/ref/nodes/clumping)。

**本包建议：**毛根分布、纤维数量、单根形状、成束和散毛是分开的数据操作。增加随机法线不能替代这些关系。底绒与外层针毛应有独立统计分布；“成束”要表示多根纤维之间的关系，和把一根毛渲染成多边形锥形毛束不是同一件事。

### Ornatrix

Hair from Guides 区分按面积、按面、按 UV 等根分布方式，并提供多种 guide 插值、分缝和稳定根缓存；查看数量与渲染数量分开。[Hair from Guides](https://ephere.com/plugins/autodesk/maya/ornatrix/docs/5/Hair_From_Guides.html)。

Alembic 导出可以包含逐毛 ID、宽度、UV、逐点/逐毛通道和速度；曲线位置并非完整 groom 的全部数据。[Alembic Hair Data](https://ephere.com/plugins/autodesk/maya/ornatrix/docs/5/Alembic_Hair_Data.html)。

Moov 提供子步进、迭代约束、拉伸/弯曲响应、根部控制和碰撞；其模型选择还包含扭转相关方案。这比单个根部阻尼弹簧能描述更多形状行为。[Moov Hair Physics](https://ephere.com/plugins/autodesk/maya/ornatrix/docs/5/Moov_Hair_Physics.html)。

**本包建议：**

- 固定根 ID、随机属性和 guide 绑定，不能每帧重新随机生成。
- Alembic 或其他曲线输入先转换为本包内部 groom；外部导出的半径/直径、单位、坐标轴、曲线 basis、属性插值域要明确转换。
- 导入 guides 与导入完整 dense groom 两条路线都保留。前者依赖本包插值，后者用于近景/离线对照并能保留制作结果。
- 简单惯性是独立的低复杂度动态选项；分段约束、碰撞和缓存回放是高质量候选，不用提高 spring 强度冒充完整求解器。

## 5. 离线渲染的成本具体在哪里

### 专用曲线求交与纤维散射

Arnold Standard Hair 使用专门的纤维散射模型，颜色影响吸收及透射。其曲线支持 Ribbon、Thick、Oriented；细毛推荐 Ribbon，特写粗曲线有不同用途。[Standard Hair](https://help.autodesk.com/cloudhelp/ENU/AR-Core/files/ac-shading/ac-surface-shaders/arnold_core_ac_standard_hair_html.html)、[Curves](https://help.autodesk.com/cloudhelp/ENU/AR-Core/files/ac-shapes/arnold_user_guide_ac_shapes_ac_curves_html.html)。

因此“离线高品质”不等于所有毛都建成多边形圆管。专用曲线求交、光路和纤维散射与实时 camera-facing 三角形 ribbon 不是同一种完整渲染过程，不能仅按几何外观判断等价性。

### 两类多次散射必须分开

- **纤维内部光路**：R 为表面反射，TT 为穿过纤维的透射，TRT 为进入后反射再离开；更高阶内部反射可以合并或近似。
- **纤维之间的光路**：光从一根毛出发进入其他毛，改变毛体积的软阴影、包裹感、浅色毛亮度与颜色。这不是多加一个直接高光瓣就能得到的效果。

Disney 的 Chiang 模型提出能量守恒的近场纤维模型及高阶内部反射合并。其论文同时对照真实路径追踪与 Dual Scattering 近似，展示低吸收、方向杂乱毛体积中明显的外观差异。[论文主页](https://www.disneyanimation.com/publications/a-practical-and-controllable-hair-and-fur-model-for-production-path-tracing/)、[论文及对照](https://media.disneyanimation.com/uploads/production/publication_asset/152/asset/eurographics2016Fur_Smaller.pdf)。

完整方案的成本包括密集曲线求交、多次光路、灯光可见性与采样收敛。**本包建议：**保留路径追踪作为品质参照；预积分 BCSDF/LUT 只加速局部响应，不能替代毛间 GI。真实毛群体积散射、方向密度缓存、Dual Scattering/扩散近似分别列为实验，不把任何一个命名为“完整离线物理”。

动物毛的髓质问题沿用前期 [Yan 2017 研究](https://sites.cs.ucsb.edu/~lingqi/project_page/fur2/index.html)。本轮不把 Cycles/Arnold 的通用纤维着色默认视为已完整处理所有动物的髓质与毛群行为。

### 深阴影和覆盖积分

Deep Shadow Maps 保存随深度变化的可见度/透射率，覆盖部分透明表面与毛体积，区别于普通 shadow map 的最近深度。[Lokovic / Veach，2000](https://graphics.stanford.edu/papers/deepshadows/)。

本包可以比较多层 opacity/deep shadow、光空间密度积分与曲线/体积追踪。它们需要单独生成与更新资源，不能用 URP 的普通 ShadowCaster 加 root AO 冒充。Deep shadow 解决可见性近似，不直接求出纤维间的多次散射；多灯、面积光和动画还会增加资源与采样工作。

Arnold 的 Min Pixel Width 扩大亚像素曲线并补偿不透明度，文档也明确讨论透明深度和 AA 的代价。[Curves：Min Pixel Width](https://help.autodesk.com/cloudhelp/ENU/AR-Core/files/ac-shapes/arnold_user_guide_ac_shapes_ac_curves_html.html)。

**本包建议：**毛丝宽度、覆盖、不透明度、随机透明和时间累积必须一起标定；只扩宽会改变密度，少量 AA 也不能消除所有运动闪烁。运动模糊和景深应通过时间/镜头采样的离线基准观察，再决定实时近似。

## 6. 资产驱动类型的 groom 数据草案

以下是本包设计，不是任何 DCC 的原生 schema；暂不冻结属性名称或格式。

| 数据层 | 候选内容 | 用途 |
| --- | --- | --- |
| 表面绑定 | 目标表面、拓扑标识、root triangle + barycentric 或可验证的 surface UV、rest 根坐标系 | 蒙皮附着、局部方向、拓扑变化检测 |
| Guide | 分段曲线、弧长、初始形状、影响区域、模拟参数 | 梳理、多段曲率、动画 |
| 渲染纤维 | 稳定 strand ID、root ID、guide 索引/权重、curve offsets | 稠密生成、确定性随机、插值 |
| 沿毛长属性 | 半径曲线、颜色/吸收、粗糙度、截面方向、根尖变化 | 形状、纤维散射、覆盖 |
| 毛群关系 | coat/group ID、clump ID、区域/分缝、离群毛权重 | 底绒/针毛、成束、避免跨区混合 |
| 时序数据 | 前后帧曲线/guide 状态、缓存时间与可选速度 | motion vectors、缓存回放、时间采样 |
| 派生表示 | Shell 密度切片/方向、Fin 纹理、插片/毛束、毛丝 buffer | 多种组分消费同一资产 |

资产驱动类型的同一 groom 可以派生不同表示，但派生结果不保证等价：Shell 不能保存所有可辨单根形状。对曲率、长针毛和近景的表现，允许显式纤维成为主路径。通用毛发使用独立的简单贴图流程，不要求先把这些贴图转换为完整 groom。

实际方向场/密度体积的 ray march 与视差 UV 偏移不同；真正体积表示继续保留研究，仍排除视差毛发。

## 7. 方案按收益与成本比较

| 候选工作 | 画质收益 | 主要成本 | 后续处理 |
| --- | --- | --- | --- |
| Groom + guide 插值 + 分区 | 毛流和形状可制作、可动画 | 数据预处理、绑定与插值 | 资产驱动类型的核心候选 |
| 多级成束 + 底绒/针毛 + 离群毛 | 更丰富的形状关系 | 稳定簇关系、修饰顺序 | 资产驱动类型的形状验收 |
| 密集曲线 + 专用 BCSDF | 近景纤维及高光/透射 | 几何/求交、局部着色和采样 | 资产驱动类型的品质基准 |
| Opacity/deep shadow 或密度积分 | 毛体积阴影与透射梯度 | 光空间资源、动态更新、多灯 | 和普通阴影做独立对照 |
| 毛间散射近似/缓存 | 白毛和密毛更柔软的光感 | 光传输参数化、缓存更新、误差 | 先与路径追踪参照对照 |
| 路径追踪毛群与髓质模型 | 尽可能完整的光路参照 | 加速结构、光线数量、噪声收敛 | DCC 参照或独立高成本实验 |
| 分段约束/碰撞或 DCC 缓存 | 更合理的形状保持与触碰 | 子步进、求解/缓存与稳定性 | 质量路线保留，不与根弹簧混称 |

复杂度不等于品质：不得只用毛数、层数、瓣数或采样数证明效果。当前不以性能预算淘汰上述路线，先建立可对照的资产与画面。

完整路径追踪需要曲线求交与加速结构、光源采样和积分器；不是在标准 URP Shader 上加一个组分 keyword 就能获得。它可以作为外部参照、烘焙来源或独立渲染后端，资产依赖和实现归属单独设计，不扩展通用毛发的三种基础模式。

## 8. 资产驱动路线的后续研究顺序

以下是资产驱动类型的独立路线，不阻塞通用毛发的 Shell / Fin / 混合开发。

1. 定义 groom 输入并制作/导入同一批曲线基准：方向分区、不同长度/半径、底绒/针毛、多级成束和少量离群毛。
2. 用 Cycles 或 Arnold 建立明确灯光、曝光与镜头的离线参照；记录模型、宽度、单位、采样与光路设置，确认参照本身收敛。此步骤尚未运行。
3. 用显式纤维与专用散射建立该类型的 Unity 品质基准，按其资产和表现需求研究其他表示；基础三模式另用简单贴图与默认 Fin 图片验证。
4. 分别对照单纤维响应、毛群可见性与多次散射：白/棕/黑毛、单灯/环境光、侧光/逆光、接收和投射阴影、密毛内部。
5. 加入蒙皮、guide 动态或缓存回放、前后帧状态；验证根绑定、区域边界、曲线长度、碰撞、阴影和运动一致性。
6. 选择资产驱动类型的内部实现，将常用外观控制复用到共享材质分组；groom 导入/预处理留在其独立资产或实例工具中。

本轮完成文档研究和设计补充，未安装/购买插件、未实现导入器或高成本后端、未运行离线画面验证。原始 Blender 官方文档快照保留在 Git 忽略的 `research/OfflineFur/`，包只分发本研究记录与来源链接。
