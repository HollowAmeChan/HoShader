# Ho 后处理开发计划与进度

[扩展开发说明](README.md) · [现行后处理手册](../../HoUrpExtension/Documentation~/Post.md) · [隔离验证](Validation.md)

## 目标与范围

让同一份镜头表在预览、任意时间定位和逐帧出片时得到相同的参数。保留原图层列表、顺序、预设、独立 Renderer 挂载方式及 Volume 启用规则。时间表和速度模糊接入 Ho Post，角色主光和补光由角色特化管理。设备、动作、镜头或自有工具提供时间即可，无需创建一套人工轨道编辑器。

对 67 条主时间线的汇总显示，49,857 个关联片段中 37,660 个带淡入或淡出，同轨相邻重叠 21,139 对。35 类候选里有 28 类定时关联、26 类出现值的变化。这些统计用于安排工作，不代表像素、原始时间曲线或性能等价。

## 进度

**当前进度**　50 种内置普通滤镜均可按字段写时间表。第 2 版支持[按用途备注跨舞台复用](../../HoUrpExtension/Documentation~/PostTimeline.md#在不同舞台复用同一张表)和相对运算，详见[参数速查](../../HoUrpExtension/Documentation~/PostFilterFields.md)。普通 MMD、独立运镜与导演控制已接入 [HoUnityTools 通用播放](#通用播放与切镜方案)。烘焙调光继续暂缓。保持现有材质、透明和观众路径。下表的“已验证”表示源码工程通过对应检查。正式演出、整段录制、GPU 预算、安装包与 Player 分别记录。

| 阶段 | 状态 | 当前交付 | 下一步与通过条件 |
|---|---|---|---|
| 基线 | 已记录 | 源码版本、相机、缩放、阴影、历史共 91 张 PNG 及其散列 | 每轮保留原输入，关闭新增能力后做相同检查 |
| P0a 时间表 | 已验证 | 稳定图层 ID、逐参数混合、任意定位、换表、停用、相机隔离、清单和预检 | 通用宿主见 P3。历史类效果在预热后比较顺放、倒序、跳帧的同一镜头 |
| P0a 跨舞台 | 已验证 | 轨道可引用 ID 或本地备注，片段支持指定值、加减与倍乘。旧版表保持原行为 | 两座舞台原机位使用同一份 [5 秒表](../../HoUrpExtension/Documentation~/PostStageCue.example.json)，按新镜头需求扩展样例 |
| P0a 滤镜参数 | 已验证 | 补齐 31 种滤镜的 347 组专用参数。内置普通滤镜均支持逐参数控制 | 新增滤镜时同时验证清单、实际画面与片段结束后的还原。资源、画质、调试和光照入口继续用原配置 |
| P0b 调色和双软光 | 已验证 | 曝光、三段调色、两盏椭圆软光、保护人物、暗角、白平衡、色差和色轮 | 代理物与头发、服装材质的描边通过。另验正式角色的透明发丝、半透明服饰、转身和极亮背景 |
| P1a 人物受光 | 已验证 | [角色根节点主光和多盏补光](../../HoUrpExtension/Documentation~/FrameData.md#角色受光)、本地选区、受光渐变、前发投影跟随、[独立相机时间表](../../HoUrpExtension/Documentation~/PostTimeline.md#按角色调灯) | 继续用正式角色检查转头与透明发丝。保留真实 Cast、独立 Rim 和既有材质受光，眼神光搁置 |
| P1b 镜头 | 已验证 | 手动清晰范围、前景扩展、独立辉光扩散、星芒长度、衰减及色散 | 验收运动前景和出片亮度。单列增强星芒的轴数与色散成本 |
| P1c 场景 | 球雾已验证，烘焙调光暂缓 | 深度雾分离距离算法，局部球雾沿现有深度截断 | 不为舞台新增光照贴图调光或反射分组。局部雾参与体积光传播仍需独立评估 |
| P2a 时间效果 | 已验证 | 原有 11 个动态滤镜和三向色差跟随相机时钟，变更帧率按时间段保持画面 | 停格中间精确定位需要重画上游首帧。宿主需提供预热和切镜通知 |
| P2a 速度模糊 | 已验证 | [速度预览与深度滤波](../../HoUrpExtension/Documentation~/Post.md#速度模糊)，默认相机与物体合成运动，脸与眼睛可独立于整图缩短曝光 | 先审同帧与连续镜头。区分已有速度图和首次申请的成本。透明与 OIT 留到对应专项 |
| P2b 特殊镜头 | 已验证 | 偏心畸变、通道矩阵、三向色差、柔焦、波形、分块噪声、双层选区轮廓、自定义曲线、发光扫描线与四层配方 | 针对正式镜头检查空间滤波边缘与节奏。合成顺序按自有画面选择，单一参考记录只用于试验 |
| P3 演出接入 | 共享播放已验证 | 单人和多人共用主序列。每台输出相机按实际机位处理切镜，可单独绑定后处理和各角色补光 | 普通 MMD、双人录制、三人重开、双相机与导演覆盖已在隔离工程验证。正式演出的导演脚本沿用原配置，后续按工程接入 |

## 35 类需求和改动边界

编号沿用 67 条主时间线的汇总评估。以下分组无重复。原始记录的出现次数不等于使用次数，参数同名也不保证同一画面。这里记录能力范围、自有实现和需要再确认的输入。

| 范围 | 编号与需求 | 目前的处理 |
|---|---|---|
| 颜色与曝光 | 06 曝光、11 三段调色、16 通道混合、25 色调映射、26 白平衡、28 色轮 | 舞台调色处理线性增益与两段过渡。保留原白平衡和色轮。通道矩阵可用负系数，趾肩映射另选模式。输出端只应做一次显示变换 |
| 辉光与镜头 | 05 辉光、08 暗角、12 色差、14 星芒、15 畸变、17 色差变体、20 柔焦 | 增强原图层，新加柔焦扩散。增强星芒采用固定采样，不承诺原实现的迭代方式与耗时。邻域滤镜不增加通用遮罩 |
| 节奏与屏幕 | 21 波形、22 RGB 块噪声、24 虚拟效果 | 保留综合故障与原 VHS 档。第 24 类只有一条演出证据，先交付可拆开的发光扫描线、辉光、色差和噪声[组合样例](../../HoUrpExtension/Documentation~/StageScreen.example.json)，实际作用对象与顺序待证 |
| 读现有深度 | 03 深度雾、04 景深、09 球雾 | 只用原相机、几何与描边查询。局部球雾在屏幕合成，不参与体积遮挡或灯光传播 |
| 读现有选区 | 07 双软光、23 距离轮廓 | 复用已登记的选区和覆盖率。用有界的横纵距离搜索画主副线，范围为 0 至 16 像素。沿边界按像素验证，不要求采用原作相同的距离场算法 |
| 额外管线输入 | 13 速度模糊 | Ho Post 仅在需要时申请运动和深度。保护单独读取现有身份。其他材质、运动矢量生产端、观众和透明路径维持原状 |
| 角色与环境光照 | 01 角色光、02 角色阴影、10 光照贴图、18 角色受光变体 | 01、18 部分覆盖为选区补光，02 只联动已有前发投影。真实投影、逐灯材质响应和眼部高光未扩展。10 暂缓，RTGI 的区域混合单独记录 |
| 常驻遮蔽 | 30 屏幕空间遮蔽 | 维持 GTAO，汇总中未见定时关联 |
| 宿主 | 19 动作与模拟、31 观众 | 由动画、物理或 HoLive 消费时间。后处理不拥有场景对象 |
| 待证 | 27 运动模糊变体、29 另一套遮蔽、32 颗粒、33 帕尼尼投影、34 分离色调、35 子世界 | 缺少定时关联或可辨认的变化。已有滤镜照常保留，不按名称另起一套实现 |

### 需要另行讨论的改动

- **材质和其他 Feature**　增加或更改几何通道、Region Mask 身份、透明发丝写入与描边归属、加权透明、大气、体积光、GTAO、真实灯光或阴影之前，先列出受影响对象、缺失输入和验证镜头。
- **光追**　[RTDI](../../HoUrpExtension/Runtime/RayTracing/Direct/HoRTDIRendererFeature.cs) 与 [RTGI](../../HoUrpExtension/Runtime/RayTracing/Indirect/HoRTGIRendererFeature.cs) 在混合之前读取原列表，判断是否需要计算。两层保留原时机、顺序和按需规则。要跟随时间表停算或唤醒，生产端与混合端必须同时改。光追阴影维持现状。
- **宿主和管线**　[HoUnityTools 的相机组件](https://github.com/HollowAmeChan/HoUnityTools/blob/master/Documentation~/playback.md)接收实际时间和最终机位。扩展沿用原来的参数、历史和输出协议。演出脚本可自行提供时间，无需引入 Unity Timeline 或 HoLive。

### 间接光的使用范围

现有演出以关闭 GI 或在离线出片时启用 RTGI 为主。羽啾两个舞台各取两个时刻，运行时均没有加载光照贴图。当前不新增烘焙调光，不要求场景重新烘焙。将来若需要在关闭 RTGI 时单独调整已有光照贴图，再按实际使用的舞台评估。

- **已有**　在「Ho 后处理 → RTGI 间接光」中用 Region Mask 限定接收面。默认加法下，保持其他参数一致，给舞台和角色两层分别选互补区域、调光照增益。同一相机复用同一份间接漫反射，每个有效层各有一次[全屏混合](../../HoUrpExtension/Runtime/Post/Lighting/HoLightingPass.cs)。选区重叠会重复加光。严格排除边缘可保护发丝，边缘权重不再互补。
- **边界**　[合成着色器](../../HoUrpExtension/Runtime/Post/Resources/HoPost/Scene/RTLighting.shader)只能调已经算出的间接漫反射，不能分离某块灯屏产生的反弹光、控制光照贴图或改变平面反射。缩小接收选区或把光照增益调到零都不会减少追踪工作。
- **备选**　若要按镜头淡入淡出，优先在已开启、原图层强度大于零的加法层内编排混合倍率，保留预热。当前脚本时间表对 RT 层只读。逐像素灰度权重只有在选区不足时再评估，优先复用已发布的输入。按时间启停追踪需要同时处理剔除前需求、历史和混合，留到光追专项。

### 通用播放与切镜方案

**已实现。** [使用手册](https://github.com/HollowAmeChan/HoUnityTools/blob/master/Documentation~/playback.md)。`HoVmdSequencePlayer` 自身是第一位 `HoVmdActor`。同场演员各自控制动作、表情、IK 和准备时间。相机和 BGM 归主序列。输出相机上的 `Ho Camera Playback` 可以只处理切镜，也可以指定后处理 Volume 和各角色受光时间表。Renderer、Volume 与图层仍由场景决定是否开启。

| 位置 | 职责 | 依赖边界 |
|---|---|---|
| HoUnityTools 的 `Runtime/Playback` 与 `Runtime/MmdMotion` | 记录实际使用的时间、预热状态、换曲或跳转、相机轨切点。现有 `HoVmdSequencePlayer` 继续播放动作、表情、相机和音频，独立相机或外部脚本也能提供时间 | 基础部分只使用通用播放数据，不引用 HoUrpExtension、HoLive 或 Unity Timeline |
| HoUnityTools 的 `Runtime/Integrations/HoUrpExtension` | 解析实际使用的 Profile，按相机持有、采样和释放后处理与角色灯绑定，提交切镜 | 可选程序集按 `com.hoshader.urp-extension` 的 UPM 版本从 `0.1.1` 起编译。旧 `0.1.0` 可能缺少接口。日期发布号单独管理 |
| HoUrpExtension | 沿用 [HoPostPlayback](../../HoUrpExtension/Runtime/Post/Animation/HoPostPlayback.cs)、[HoCharacterLightingPlayback](../../HoUrpExtension/Runtime/Characters/Effects/ActorLighting/HoCharacterLightingPlayback.cs) 和 [HoCameraHistory.Cut](../../HoUrpExtension/Runtime/Core/Camera/HoCameraHistory.cs)。渲染侧继续管理稳定 ID、参数混合与相机历史 | 无需判断 VMD、歌曲、观众和录制状态。保留单独使用脚本 API 的能力 |
| 演出或录制脚本 | 外部驱动时指定绝对时间和实际机位。灯具、屏幕、观众可继续订阅同一时刻 | 普通 MMD 无需安装 HoLive。切镜不会重置动作、音乐、布料或舞台设备 |

**每帧只认一个时间来源。** 普通播放沿用现有序列的时间。独立相机记录此次应用的帧，避免读到已递增的下一帧。外部驱动时沿用录制器或导演的时间，不在组件内再次累加。多角色可以共用时间，每台相机只有一处提交。离线按输出帧号和输出帧率计算双精度秒数，各轨按自己的帧率求值。负时间交给姿态与物理预热，画面参数保持首帧。

**确定最终机位后再提交。** 先完成动作、相机和临时机位覆盖，再在目标相机渲染前通知切镜并提交时间表。默认使用 VMD 的切点候选，允许外部脚本明确指定切换或连续。导演覆盖期间忽略隐藏的 VMD 切点。正向播放检查上次实际呈现到本次呈现之间跨过的切点，左开右闭。合并同一相机同一次提交的多个原因。硬切、显式跳转、回绕和换曲各重置一次。重复采样、常规逐帧录制、暂停和连续快速运镜不重复重置。默认保留节目屏幕的上一张输出。

**绑定与释放。** 稳定 ID 绑定到实际使用的图层列表。第 2 版的用途备注在编译时解析成当前列表的 ID，运行中不依赖图层名称和排序。原表可以对多个舞台分别编译，不把某一套舞台的文字写成包内规则。项目用运行时 Profile 副本时针对副本绑定，局部 Volume 暂时接管时沿用现有暂停规则。临时复制图层会产生新 ID，先让现有脚本与时间表分管不同参数。停用、卸载或换曲时只释放本组件持有的绑定。遇到已有绑定时提示冲突。禁用或未配置时维持原渲染行为。

#### 原始镜头与验收

只读检查 BREAK_URP 的 `Assets/00动画` 下 157 份 `camera*.vmd`，其中 101 份含相邻帧键，13 份出现三帧或更多连续打键。618 对相邻键里有 4 对相机参数相同。相邻键只能作为候选。首版沿用 `snapAdjacentFrames` 的插值语义，检查独立跳变，排除相同姿态和连续采样，允许补充或取消切点。保持原镜头插值不变。

| 羽啾第一首，源帧率 30 | 观察 | 期望 |
|---|---|---|
| 464 | 导演编号保持 −1，原始相机轨有相邻键，实拍相机旋转约 90° | 通知一次 |
| 498 | 原始相机轨和导演机位同时切换 | 合并为一次 |
| 513 | 原始轨有相邻键，导演机位 4 继续控制画面 | 不通知 |
| 1667 | 启用观众镜头时切到前排，导演编号仍为 11，原始轨无相邻键 | 由实际机位通知一次 |
| 1707 | 退出观众机位，导演机位同时发生变化 | 合并为一次 |

以上五个边界已在羽啾副本的 61 个实采点中验证。独立动作与机位数据相同，实际历史通知符合预期。先前对 24、30、60 和 30000/1001 fps 的帧号换算属于计算检查。另行解码了 24、30 和 60 fps 的双人录制，见下方 P3 记录。

### 从画面需求定位负责的系统

| 想看到的变化 | 当前可直接做的部分 | 跨过这条边界再讨论 |
|---|---|---|
| 角色转身时头发和衣服不吃背景染色 | 舞台调色反选已有选区，对比整层保护和只保护软光 | [区域发布](../../HoUrpExtension/Runtime/Surfaces/Regions/HoRegionMaskPublication.cs) 的 `Enqueue` 排在身份和几何输入之后。若覆盖率本身缺失，先检查[几何输出](../../HoUrpExtension/Runtime/Surfaces/GeometryBuffer/HoGeometryBufferRendererFeature.cs)、材质和[加权透明](../../HoUrpExtension/Runtime/Transparency/WeightedOIT/WeightedOITRendererFeature.cs)，不要直接把轮廓加宽当作修复 |
| 同一镜头中只让一位演员转到侧光，另一人和地面不变 | 旋转该演员的角色主光 Transform，前发投影可单独跟随。补光不查阴影，多个来源在同一绘制中相加 | 真实受光分界、眼睛高光和[实投阴影](../../HoUrpExtension/Runtime/Lighting/Shadows/HoShadowsRendererFeature.cs)仍由材质和灯光系统管理 |
| 舞台暗下去，发光屏和人物亮度不动 | 已有选区能分别调输出颜色 | [环境材质](../../Environment_URP/Runtime/Shaders/EnvironmentForward.hlsl)的 `MakeEnvironmentInputData` 合流了多种间接光输入。只改烘焙照明要先明确是否同时改探针、动态灯图、反射与雾 |
| 镜头横移时，跟拍的脸清楚，背景沿运动方向拖开 | [速度模糊](../../HoUrpExtension/Runtime/Post/Scene/HoPostPass.MotionBlur.cs) 直接使用管线运动。脸部保护默认关闭 | 看「运动矢量」判断相机和物体是否有正确速度，看「脸部范围」判断身份是否覆盖。只有已复现的输入缺口才进入其他 Feature 讨论。切镜通知由宿主提交 |
| 局部雾遇到角色或舞台灯 | 球雾能沿视线被现有深度截断 | 需要灯光在雾内传播或人物朝光源投影时，涉及[大气](../../HoUrpExtension/Runtime/World/Atmosphere/HoAtmosphereRendererFeature.cs)和[体积光](../../HoUrpExtension/Runtime/World/VolumeLight/HoVolumeLightRendererFeature.cs)。初版不向空间缓存写入数据 |

### 下一轮镜头验收

1. **先测脚本与相机**　在隔离工程固定灯屏和相机，重放四层样例的第 29、30、40、59、60 帧，再倒回第 30 帧。静止输入、相同图形环境、无历史依赖时，退场帧应回到原图，回跳帧与顺放帧逐像素相同。停格、时域抗锯齿和其他依赖历史的镜头从同一预热点重放。
2. **再测现成角色**　有演员的镜头选转头、发丝遮脸、衣袖穿过灯屏。保留无保护、只保护软光、保护整层三组画面和同帧选区。被完整保护处以输入色为准，显示范围内每通道误差目标 ≤ 1/255，HDR 另存线性值。没有演员的场景只测舞台。若选区就已经缺边，先记录归属，不扩大后处理改动。
3. **最后决定接线**　宿主给同一镜头提交秒数或帧号，切换时调用 [HoCameraHistory.Cut](../../HoUrpExtension/Runtime/Core/Camera/HoCameraHistory.cs)，销毁时释放。用第二台相机确认不会改写共享 Profile，禁用 Volume 和卸载脚本各验证一次。只在确定宿主后修改相应仓库。
4. **性能独立记账**　固定分辨率、渲染比例和图层顺序，分开记录无绑定、已绑定静止、连续播放、零强度、实际效果开启。采集整帧 CPU/GPU 的中位数与 p95，列出增量绘制和临时纹理。速度模糊在原本已有与原本未开运动矢量的配置各做一组开关对照。

## 实现与维护

[HoPostTimeline](../../HoUrpExtension/Runtime/Post/Animation/HoPostTimeline.cs) 负责清单、输入与编译。[HoPostFields](../../HoUrpExtension/Runtime/Post/Animation/HoPostFields.cs) 把稳定字段名映射到现有图层数据。新增映射分为[场景](../../HoUrpExtension/Runtime/Post/Animation/HoPostFields.Scene.cs)、[调色](../../HoUrpExtension/Runtime/Post/Animation/HoPostFields.Color.cs)、[叠图](../../HoUrpExtension/Runtime/Post/Animation/HoPostFields.Overlays.cs)与[镜头](../../HoUrpExtension/Runtime/Post/Animation/HoPostFields.Optics.cs)。[HoPostChannel](../../HoUrpExtension/Runtime/Post/Animation/HoPostChannel.cs) 按字段和优先级查当帧有效片段。[HoPostPlayback](../../HoUrpExtension/Runtime/Post/Animation/HoPostPlayback.cs) 为每台相机维护绑定。[HoPostSampleFrame](../../HoUrpExtension/Runtime/Post/Animation/HoPostSampleFrame.cs) 保存当前 Render Graph 使用的图层副本。

- 新增字段时同步检查范围、单位、离散与连续规则、`activeInMode`、初值、编辑器面板和着色器。新增图层成员时检查快照复制和引用释放。编译后更改外部脚本对象不应影响运行中的镜头表。
- 相机提交时扫描一次列表，重复 ID 跳过全部冲突项。只有绑定的图层需要参数副本。被编排的强度降为 0 时，为该层保留材质位置，避免后续材质反复重建。该层不绘制、不申请纹理。停用、解绑或列表变化后仍由原材质池裁剪。
- 舞台调色在一个颜色通道完成，遮罩关闭不请求选区。局部球雾只读相机深度与可选选区。双层轮廓使用一张 R8 遮罩和一张 R16 浮点行距离图，合成时共用纵向搜索。当前半径上界 17 像素，2560×1440 两张临时图名义合计约 10.55 MiB，实际显存受资源重用和对齐影响。
- [速度模糊](../../HoUrpExtension/Runtime/Post/Resources/HoPost/Scene/MotionBlur.shader) 以本次相机姿态间隔换算曝光位移。把带符号的半程位移、视线深度和保护系数写入一张全尺寸 RGBA16F，做两次 4×4 归约，再按 16×16 格子找邻域速度，最后沿运动方向采样。五次绘制只用当前帧颜色。多层共享相机时间戳，未保存前一帧图像。正常模式没有运动或深度时直通。调试模式单独绘制一遍。
- 先检查时间表与画面，另开同画质性能测试。关注强度连续跨零、同帧多相机、增强星芒、运动前景、宽轮廓和柔焦。GPU 时间不从着色器采样数或编辑器测试时长推断。

## 脚本接入

时间表和图层是两份数据。按最新 Profile 生成清单，再用轨道文件驱动指定相机。脚本不对列表排序，禁用的层不能被时间表唤醒。已有项目无需创建时间表。严格检查在开发侧运行，Unity 端只依赖现有的运行时包。

- [时间表手册与完整样例](../../HoUrpExtension/Documentation~/PostTimeline.md) 和 [JSON Schema](../../HoUrpExtension/Documentation~/HoPostTimeline.schema.json)
- [离线预检工具](../../Tools~/HoUrpExtension/check_post_timeline.py) 需要 Python 3 和 `jsonschema` 4。在仓库根目录执行 `python Tools~/HoUrpExtension/check_post_timeline.py shot.json inventory.json`。第二个文件由 `HoPostTimeline.Describe(source)` 生成。成功返回轨道数、片段数和输入警告，失败返回非零退出码和错误位置。清单是快照，改 Profile 后重新导出。

### 再次验证

在仓库根目录按照[隔离验证](Validation.md)准备源码工程。基线与新版本分别使用新的输出目录。设置 `HO_POST_INVENTORY_DIR` 为包外的空目录后，`AdvertisedDefaultsCanBeCompiledAndReadBackByName` 会写出 `inventory.json` 和 `defaults.json`。运行 `python Tools~/HoUrpExtension/check_post_timeline.py defaults.json inventory.json` 时要提供这两个文件的实际路径。默认值回读覆盖所有模式的字段，因此会提示部分当前未选的模式。具体镜头只填写使用的字段。

- [时间表测试](../../HoUrpExtension/Tests/Editor/Post/HoPostTimelineTests.cs) 覆盖 1,369 个长短嵌套片段、1,000 次乱序取值与直接逐段计算的对比、同权优先级、角度、错误输入、重排、同名图层、预热后内存分配和连续 100 次绑定释放。
- [相机测试](../../HoUrpExtension/Tests/Editor/Post/Scene/HoPostPlaybackRenderingTests.cs) 验证镜头隔离、优先 Volume 接管与还原、强度跨零与材质复用、切镜、曝光、双软光、移动选区。[区域轮廓](../../HoUrpExtension/Tests/Editor/Post/Scene/HoPostRegionOutlineTests.cs) 用已知距离和空选区检查边缘。
- [景深](../../HoUrpExtension/Tests/Editor/Post/Scene/HoPostFocusBandTests.cs)、[星芒](../../HoUrpExtension/Tests/Editor/Post/Scene/HoPostGlowTests.cs)、[球雾](../../HoUrpExtension/Tests/Editor/Post/Scene/HoPostSphereFogTests.cs) 各有独立的解析输入。[颜色与短镜头](../../HoUrpExtension/Tests/Editor/Post/Scene/HoPostColorControlTests.cs) 检查通道、负系数、曲线、采样节奏、暗部与组合镜头。
- [速度模糊测试](../../HoUrpExtension/Tests/Editor/Post/Scene/HoPostMotionTests.cs) 覆盖资源请求、快门与帧率换算、镜头历史、脸和眼睛、静止前景、运动方向、HDR 和 Alpha。Windows [Player 检查](../../Tests~/HoUrpExtension/Player/HoPlayerProbe.cs) 单独验证不启用 GTAO 的平移、首帧和切镜。
- 当前源码的 54 个可见入口中有 52 个普通滤镜和 2 个透明前光照入口。50 个内置普通滤镜均支持强度和专用参数。每种效果各建一层的默认清单共 595 个参数组合，其中整层强度 50 个，专用参数 545 个。自定义材质、覆盖材质和透明前光照保持只读。另行导出每个角色的灯光清单，不计入后处理入口数。

## 验证记录

每次更新记下源码基线、环境、实际执行的用例、结果和未验证项。测量 GPU 时间与采集画面分开。实时目标在 RTX 4060、2560×1440 下按同画质整帧 p95 ≤ 33.33 ms 评估，出片另记稳定性与开销。没有计时数据时不推断帧率。

- 2026-12-27　以 `cd8daac` 为基线，Windows、Unity 6000.3.15f1、HoURP 17.3、DX12、Render Graph，源码隔离工程原始 EditMode 通过 267 项，渲染检查通过 721 项，保留 91 张 PNG 散列。原始后处理浏览器 49 项，其中 47 项属普通滤镜。
- 2026-12-27　首轮新增时间表、动态时钟、舞台调色、双软光、暗角、艺术景深、星芒与球雾。隔离工程 EditMode 通过 302 项，721 项渲染检查通过，91 张基线 PNG 的 SHA-256 全部一致。包括相机 24 张、分辨率 37 张、历史 4 张、阴影 26 张。这些画面验证原配置的回归，新增功能由独立的数值测试和 GPU 测试验证。
- 2026-12-27　补齐特殊镜头、双层选区轮廓和组合样例后，使用 RTX 4060 与上述 DX12 环境重建第二个源码工程。EditMode 321/321、渲染检查 721/721、原始 PNG 完全相同 91/91。测试材质 Hair 和 Cloth 在球体上各使用 1× 与 4× 采样、四个移动位置，主体与描边的两种保护误差均不超过 1/255。该验证没有覆盖真实角色的透明发丝。仓库测试 37/37，包内引用、Shader 镜像与编码通过。未测量正式演出的耗时、Player 或安装包。
- 2026-12-27　手册中的两份 JSON 换成测试相机的真实图层 ID，离线检查分别为 2 轨 3 段、13 轨 13 段，均无警告。960×540 HDR 自建场景中第 90 帧和回跳第 3 秒、第 30 帧和回跳第 1 秒、四层退场第 60 帧和输入的 PNG 散列分别一致。保留 12 组画面供目视检查。截图做过统一显示转换，HDR 数值另由线性读回检查。
- 2026-12-27　独立着色器测试未发现多次绘制共用材质导致的半径覆盖。实拍单变量对照定位后，[发光通道](../../HoUrpExtension/Runtime/Post/Color/ColorEffects.Glow.cs)用每次绘制各自的参数块传递扩散步长和星芒长度，保留默认外观。相机测试 `CameraKeepsGlowLengthAndDiffusionIndependentOfTheLastCompositeRadius` 覆盖全分辨率和半分辨率两种发光缓冲。分别只改星芒长度、星芒扩散和普通发光扩散均有响应。用 `cd8daac` 的发光代码单独复跑，普通、条纹、星芒各测半径 0.45、2、3.6，9/9 张 PNG 逐文件一致。极小亮点配长光刺仍能看出固定采样间隔。
- 2026-12-27　修正发光后从源码重新建工程。EditMode 323/323，渲染检查 721/721，91 张基线 PNG 的 SHA-256 一致。由该工程导出的 53 层、227 个参数组合全部能由离线工具读取。只读层没有参数，跨模式清单带预期提示。另有 16 个异常输入被拒绝。
- 2026-12-27　另在临时工程实跑手册的 `PostDirectorLink` 和两份样例。使用内置 `PlayableDirector`、无内容的 10 秒播放图和手动求值。调色与屏幕两组共 16 次取样，涵盖片段边界、重叠、回跳与退场。与直接按帧输入的线性相机画面逐像素 RGBA 距离均小于 0.0001。重复释放、重新绑定、恢复原画面与源清单不变检查通过。两例独立于以上 323 项。未安装人工轨道编辑器，未改 HoLive。
- 2026-12-27　P1a 按根节点接入角色主光和补光。干净源码工程 EditMode 333/333，渲染检查 721/721，关闭新功能时 91 张原始 PNG 的 SHA-256 与基线一致。普通后期打光新增 14 个字段，默认后处理清单的 241 个参数组合全部通过预检。另用角色灯清单校验了手册中的灯光样例。
- [角色测试](../../HoUrpExtension/Tests/Editor/Characters/Effects/ActorLighting/HoCharacterLightingRenderingTests.cs)覆盖同名本地选区、两台相机、倒跳、解绑、渐变、12 盏补光叠加、主光转向、实际前发遮罩和 1×/4× MSAA。[投影对照](../../HoUrpExtension/Tests/Editor/Lighting/Shadows/HoShadowSwitchTests.cs)启用布料分色带 Cast，移动遮挡物。常规与角色局部阴影分别测得同一像素灰度从 1.8302 变为 0.8702。加 0.5 白光后分别为 2.3302 和 1.3702。补光在阴影中保持同一增量。另在隔离场景使用 Ho Hair 与 Ho Cloth 搭建双角色代理，转动左侧主光时右半画面最大绝对差为 0。这些对照未测正式舞台帧时。

### 2026-12-27　P2a 速度模糊的两轮验证

- 以 `2f98c61` 为基线，限于 Ho Post 的运动预览、深度滤波和脸部保护。Unity 6000.3.15f1、HoURP 17.3、DX12、RTX 4060。EditMode 341/341、渲染检查 721/721、Windows Player 143/143。原配置的 91 张编辑器图与 7 张固定 Player 图全部逐文件相同。时间表 248 个字段组合通过预检。
- 跨帧光追图第一次自动比较超限，RGB 平均差 2.7175、最大差 120。旧版重复运行也能重现。另在隔离测试程序记录 [NRD 时钟](../../HoUrpExtension/Runtime/RayTracing/Denoising/HoNrdTiming.cs)，让两版都在 1 秒内取下一帧或都跨过重置阈值。三组配对的 RGBA8 完全一致，两个状态分别重现最初的两张图。保留原阈值与原始失败记录，未改光追。
- 演出副本中，原运镜与横移跟拍各录制 60 帧，960×540、每秒 30 帧、8 次采样。两台无模糊的对照机位 120 帧逐帧相同。宿主在第 464、498 帧调用 `HoCameraHistory.Cut` 后，四档输出与原图逐像素相同。未通知的硬切能产生整屏拖线。正式宿主接入前需传入切镜事件。
- 在非切镜且脸部范围超过 128 像素的 113 帧里，固定 180°，脸部保护从 0 调到 0.5、1 时，每帧脸部相对清晰对照的 RGB 平均绝对差都逐级降低。逐帧等权均值分别为 3.04、1.90、0.45，单位为 8 位通道值，范围取脸部预览红通道大于 175 的像素。另测 2560×1440、16 次采样的三组近景。只验证表情保留趋势，未测 GPU 耗时。没有改动透明、OIT、观众或正式演出配置。

### 2026-12-27　P3 通用播放与切镜

- 以 HoUnityTools `0198cc2` 与 HoShader `9693e90` 为基线，Windows、Unity 6000.3.15f1、HoURP 17.3、DX12、RTX 4060。[测试步骤](https://github.com/HollowAmeChan/HoUnityTools/blob/master/Tests~/Playback/README.md)涵盖无扩展、旧扩展和本版扩展。前两种各通过 13 项，配套版通过 20 项。Windows 独立程序在无 Unity Timeline 和 HoLive 环境验证了 9 个时刻的双人姿态、时钟、历史通知和解绑。
- BREAK_URP 的 19 个旧演出场景各取 6 个时间点。改造前后 114 行骨骼、形态键、相机及时长数据完全相同。每个场景只增加一个相机组件，未默认分配时间表。双人测试使用同一模型的两份实例和不同的动作。固定姿态分别开冷暖补光，960×540 的 HDR 结果转为 8 位 sRGB 后，另一半画面的最大通道差为 1。退场与回跳后的 PNG 各自与对照一致。
- 录制按 Recorder 5.1.6 完成帧的节奏推进，启动时额外等待的尺寸调整帧不推进动作。1280×720 实录解码 24、30、60 fps，曝光两段的起止帧全部符合预期，源第 12 帧硬切分别落在 10、12、24。额外录制 1920×1080、30 fps、TAA 的双人演示，120 个输出帧，切点为 39 和 78。各测试均按零起始计数。
- 同一横移镜头用两台独立相机比较 270° 和零快门。544×288 的首帧、硬切、暂停、倒跳与零快门图逐像素相同。硬切后一帧有 83,270 个像素的线性 RGBA 距离大于 0.005。正式演出没有改动，未测整曲稳定性和 GPU 耗时。

### 2026-12-27　P0a 内置滤镜参数

- 以 `001997a` 的逐层默认清单为基线，原有 248 组字段的名称、类型、范围、初值和模式提示保持一致。31 种原先仅有强度的滤镜增加 347 组字段，其中连续数值 236 组、短弧角度 12 组、双分量 24 组、线性 RGB 20 组、显示空间 RGB 2 组、离散值 53 组。时间表仍用第 1 版格式。
- [字段测试](../../HoUrpExtension/Tests/Editor/Post/HoPostFilterChannelTests.cs)对 50 个图层同时写入、倒序采样、退出和回跳。每个字段分别写入上下限后检查其他字段。预热后连续采样并复用快照 128 次，测试线程托管分配为 0 字节。这里只测采样与快照，未测整帧耗时。
- [画面对照](../../HoUrpExtension/Tests/Editor/Post/Scene/HoPostFilterPlaybackRenderingTests.cs)在 192×128 的合成测试场景中为 31 种滤镜各选一个参数，要求手调能改变画面，再对照相同时间的轨道、退出和回跳。逐像素线性 RGBA 距离均小于 0.001。另测跟焦及偏移、角落中心、黑色与显式零值。天光丁达尔需要表面缓冲的天空采集。
- 只读扫描 BREAK_URP 的 51 份后处理资产，48 份包含本轮涉及的图层。提取 251 个图层的数值在隔离工程重建，4,117 个字段值能重新编译和回读。旧渐变、空图标槽的零值和天光采样模糊的越界旧值按绘制边界读取。未改资产，未重放这些场景。
- [三层转场](../../HoUrpExtension/Documentation~/PostFilterCue.example.json)用实际导出的 ID 通过预检，10 条轨道共 12 段。独立相机按帧播放 12 个时刻，再按秒乱序跳转到同一组画面，逐像素线性 RGBA 距离小于 0.00001。第 29、30 和 120 帧回到原图。
- Unity 6000.3.15f1、HoURP 17.3、Windows DX12、RTX 4060。脚本默认清单 595 组通过预检。源码工程 EditMode 355/355，渲染检查 721/721，Windows Player 143/143。91 张编辑器 PNG 和 8 张 Player PNG 与同机基线逐文件相同，含时序光照对照。未制作发布包。

### 2026-12-27　跨舞台复用

- [第 2 版样例](../../HoUrpExtension/Documentation~/PostStageCue.example.json)在 30 fps 下播放 5 秒。7 条轨道和 8 个片段使用本地用途备注。第 36 帧单独提高镜头辉光 20%，第 90 帧在倍率上叠加强度偏移，同时调整辉光阈值、增益、远景雾和渐变。第 114 帧可选的灯饰柔光响应，第 138 帧起恢复底值。名称只属于这组示例，其他项目可以自由填写。
- 在 BREAK_URP 的隔离副本中，用 Unity 对 27 份实际配置编译同一份 JSON，并用[离线工具](../../Tools~/HoUrpExtension/check_post_timeline.py)复查导出清单。276 个图层中 268 层有备注，另 8 层 RTDI 和 RTGI 保持原状。19 个舞台有两层辉光，其余 8 个跳过可选的灯饰轨。3 个舞台共有 4 个目标层已关闭，保留原开关。
- 孔雀月令和冷色古堂原主相机，1280×720、渲染比例 1、SMAA、预热 24 帧。两边第 36 帧的镜头辉光分别从 0.1125 到 0.135、从 0.385 到 0.462。孔雀月令的灯饰层当时保持 0.099。另以 HoUnityTools 的 `HoCameraPlayback.Preview` 读取同一 TextAsset，检查定位、回跳、清空与释放。原始场景与相机不保存绑定。
- 同一舞台连续两次渲染可能有局部变化。仅在验证副本中让原图层、独立手调公式与时间表三路使用同帧的颜色、几何输入、相机和时钟。在 Ho Post 输出处读取线性半精度 RGB。每座舞台顺放 150 帧，再跳到 36、90、149 帧。306 对里 233 对逐像素相同，其余对的单通道最大差为 0.00048828125，低于 0.001。两座舞台第 138 至 149 帧与同帧原图层输出一致。验证分支不进入包，耗时不能用于性能估计。
- Unity 6000.3.15f1、HoURP 17.3、Windows DX12、RTX 4060。源码工程 EditMode 370/370，渲染检查 721/721，Windows Player 153/153，含第 2 版反序列化、两层同类滤镜、先乘再加和结束还原。91 张编辑器、8 张 Player 基线图及光照读回保持一致。没有制作发布包。
