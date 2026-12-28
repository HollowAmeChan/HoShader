# Renderer 和 Volume

[扩展手册](index.md) · [帧数据与材质接口](FrameData.md) · [后处理](Post.md) · [切镜和输出](Output.md)

## 相机、Renderer 与 Volume 的绑定

在相机的 Rendering 区域确认 Renderer。使用 Default 时，检查当前质量档的管线资源及其中的默认 Renderer。下表中的名字同时用于 **Add Renderer Feature** 和 **Add Override**。

- 在 Renderer 挂载需要的项。再在相机能看到的 Volume Profile 中添加同名组件。打开组件，勾选「启用」左边的覆盖框，把值切到开启。
- Global Volume 所在 Layer 必须包含在相机的 Volume Mask 中。效果和预期不同时，检查权重、优先级、局部体积范围和管线的默认 Profile。
- 同一个 Renderer 可以服务多台相机。用不同的 Volume 控制效果，不需要给每台相机复制 Renderer。

## 推荐顺序

只挑需要的功能即可。各项仍可拖动，同一渲染时机内提供输入的项要在使用它的项前面。跨时机拖动不会改变透明物与后处理的先后关系。

| 顺序 | 入口 | 用途与配套设置 |
| --- | --- | --- |
| 1 | Ho GeometryData | 几何数据、张力和描边修正。按需挂 Ho Geometry Data Tension 或 Ho Geometry Data Outline Correction |
| 2 | Ho RT | 建立光追场景，供直接光、间接光和光追阴影共享 |
| 3 | Ho Atmosphere | 大气、介质与环境输入。所有已载入场景共用一个有效的 Ho Atmosphere Region |
| 4 | Ho Geometry Buffer | 深度、法线和描边。需要材质属性时再开启「材质表面」，用到天空纹理时开启「天空」 |
| 5 | Ho Region Mask | 表面身份、覆盖率、具名选区和材质限定。在场景中登记可选物体 |
| 6 | Ho GTAO | 使用 Ho Geometry Buffer 的深度和法线生成环境遮蔽，供材质读取 |
| 7 | Ho RTDI | 计算直接光。打开 Ho RT 和材质表面，在 Ho 后处理中加「RTDI 直接光」 |
| 8 | Ho RTGI | 计算间接光。打开 Ho RT 和材质表面，在 Ho 后处理中加「RTGI 间接光」 |
| 9 | Ho SSS | 使用材质表面、区域身份和材质的散射配置处理次表面散射 |
| 10 | Ho VolumeLight | 体积光。局部点光与聚光使用 Ho Volume Light Source，主方向光沿用管线阴影图 |
| 11 | Ho RTShadow | 独立计算逐灯光追阴影。按需配置 Ho RT Shadow Receiver 和 Ho RT Shadow Light |
| 12 | Ho Shadows | 组合常规阴影与角色局部阴影，也能接收光追阴影 |
| 13 | Ho Weighted OIT | 加权混合透明物。需要材质支持对应透明通道 |
| 14 | Ho CharacterSpecialization | [角色受光](FrameData.md#角色受光)、前发投影、眼透、轮廓、胶囊遮蔽与边缘光。按需添加 Ho Character Lighting、Ho Character Specialization Regions、Ho Capsule AO Emitter / Receiver 或 Ho Character Rim Light |
| 15 | Ho 后处理 | 一个图层列表管理光追混合和普通滤镜。只做全屏调色可以单挂这一项 |

## 几何张力和皮肤散射

**张力**　先在 Renderer 和 Volume 启用 Ho GeometryData。给对象添加 **Rendering → Ho Geometry Data Tension**，指定目标 Skinned Mesh Renderer，点击「生成 / 更新张力参考状态」。弯曲关节，在 Volume 的「调试模式」里分别选「Tension 拉伸」和「Tension 挤压」，检查响应位置。热图可见后，再检查材质的张力开关、目标贴图和强度。更换网格后重新生成参考状态。着色器接入见[按顶点读取张力](../Runtime/Surfaces/GeometryData/Shaders/HoGeometryTension.hlsl)。

**描边**　需要修正时，添加 **Ho Geometry Data Outline Correction**，配置目标并生成修正数据。材质选择对应描边来源。脚本调用 `HoGeometryDataOutlineCorrection.SelectMaterialSource(material, true)` 可以同步支持该来源的材质选项和关键字。

**皮肤散射**　打开 Ho Geometry Buffer 的「材质表面」、Ho Region Mask 和 Ho SSS。登记接收对象，核对材质使用的 Profile 编号与 Ho SSS 中的条目。先固定灯光和 Profile，在黑色薄度图和耳缘局部亮灰之间切换。材质将薄度写入材质数据的 B 通道，0 不产生散射贡献，读取时还要乘 Profile 的倍率并限制到 0–1。可对照[散射实现](../Runtime/Lighting/Subsurface/Resources/HoUrpExtension/HoSubsurfaceScattering.shader)确认覆盖率和有效深度。

## 让色阶只影响角色衣服

1. 在角色根节点添加 **Rendering → Ho Region Mask**。展开「表面登记」检查范围。默认登记本物体及子级，需要缩小时勾选「手动指定范围」。同一个 Renderer 只能归属一个登记组。
2. 点击选区旁的 **+**。把衣服的 Renderer 拖到「选区成员」。若拖入的是父物体，要确保子级已登记，再勾选「展开子级」。同一个表面可以加入多个选区。
3. 「选区名称」用于组内选择。「共享名称」填 `Clothes`，后处理就能按名称找到它。多个角色使用相同共享名称时，场景级查询会一起选中。只处理其中一个角色时给它单独的共享名称。
4. 挂载并启用 **Ho Region Mask**，保持选区查询开启。在 **Ho 后处理** 的「色阶」中开启「遮罩」，来源选「具名选区」，选 `Clothes`。先开「调试」看边缘，再关闭调试调色。

区域采样与相机抗锯齿分开。1× 的边界只有命中或未命中，2× 和 4× 可以表达部分覆盖。镂空衣料需要材质自己的身份通道来执行裁切。通用替代材质只绘制不透明队列，无法恢复原材质的透明裁切。

「具名选区 + 材质限定」还需要 **Ho Geometry Buffer → 材质表面**、角色区域绑定和匹配的材质通道。先用具名选区确认成员，再检查绑定与材质权重。权重 0 表示明确排除。

## 阴影的三个开关

在 **Ho Shadows** 中先打开「启用 Ho Shadows」。两个子开关可以任意组合。

| 常规阴影 | 角色局部阴影 | 结果 |
| --- | --- | --- |
| 关 | 关 | 不生成 Ho 阴影，管线自身的阴影仍按原有设置运行 |
| 开 | 关 | 常规主光、附加灯与已选择的透明接收路径 |
| 关 | 开 | 只建立角色局部图集，向支持的材质提供角色可见度 |
| 开 | 开 | 常规和局部共同作用 |

**角色单开**　让主方向光投射阴影，管线允许主光阴影。给角色加 **Ho Character Shadow**，指定 Ho Region Mask 和「接收选区」。点击「从接收对象计算包围盒」，再用场景手柄为动作留出空间。自动计算只取当前姿态。Ho 不透明材质还要开启 Ho Geometry Buffer 的「材质表面」和 Ho Region Mask，并允许材质接收阴影。

在「角色图集与预览」检查图集、图块和目标视图。同一视图同时请求常规阴影预览和角色预览时，常规预览优先。Scene 可以看常规阴影，同时让 Game 看角色图集。图块缺失时，检查接收范围、相机视锥、图集容量，以及同组是否有重复组件。

**光追阴影**　先开启 Ho RT。单独生产时启用 Ho RTShadow，按需要在 Ho Shadows 的常规阴影中开启「接收光追阴影」。要在 Ho Shadows 内生产时再开「托管光追阴影」。托管生效的相机上独立入口会让出计算。只开角色局部阴影不会顺带启动托管光追。

**带 Cookie 的聚光灯**　独立与托管的 Ho RTShadow 都可处理投射 Cookie 的实时 Spot。光追只计算几何可见性，聚光角与投影纹理由灯光着色阶段计算。把灯光的 Culling Mask 设为 Everything，按接收面选择和投影物层控制射线范围。点光、方向光仍需移除 Cookie。这个支持范围仅适用于表面光追阴影，空气遮挡的烘焙条件见下文。

**相机范围**　默认沿用 Renderer 的选灯和投射物层。在 Ho RTShadow Volume 展开「相机范围」，可分别覆盖两项。未勾选时继承，明确选空投射物层会排除全部物体。灯光层、材质排除和接收者仍按原设置过滤。Volume 只影响被该相机混合到的范围。需要限制到节目机时，分配独立 Volume 层并核对其他相机的 Volume Layer Mask。

**升级与选灯**　「主方向灯」不会纳入聚光灯。「场景声明灯」筛选有效的 `HoRTShadowLight`。「全部支持灯」包含受支持的投影 Spot。托管路径最多生产 4 盏，先主灯，再无 Cookie 的局部灯，最后是投影 Spot。同组按当前运行时灯光身份排序。灯光身份随实例生命周期变化，制作时需要固定名单可用「场景声明灯」。超预算的候选可在不可用产品里看到 `BudgetExceeded`。独立生产路径沿用自己的请求范围。

已有图集或自绘光束的相机可向 Ho VolumeLight 提交[逐相机绘制](LightOptics.md#逐相机提交光束图集与粒子)。本帧表面由 Ho Post 调度。两项均显式接入，普通相机无需增加 Renderer Feature。

## 单独控制光束里的阴影

当前机位的 Renderer 和 Volume 需启用 **Ho Atmosphere** 与 **Ho VolumeLight**。[大气区域登记表](../Runtime/World/Atmosphere/Regions/HoAtmosphereRegionRegistry.cs)要求所有已加载场景合计只启用一个 **Rendering → Ho Atmosphere Region**。叠加加载时若两个区域同时启用，介质会失效。检查区域覆盖光路，且「介质密度」和「体积光参与」均大于 0。

局部点光源和聚光灯与 **Rendering → Ho Volume Light Source** 挂在同一个物体。每盏灯独立设置「质量」。[手动添加的组件](../Runtime/World/VolumeLight/HoVolumeLightSource.cs)默认 HD、实时、64 步、每面 512、阴影强度 1。[HoLive 创建的体积灯](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Documentation~/Rendering.md#单灯输出)默认 SD、48 步，Light 阴影关闭。

- **HD** 保留遮挡物切出光束的效果。灯光要开启阴影，且灯光和组件的阴影强度都大于 0。只想淡出空气里的阴影，可以把组件的「阴影强度」调到 0，此时会跳过这盏灯的体积阴影捕获。
- **SD** 跳过灯光方向的遮挡，保留原本的采样步数、光束范围和相机深度。适合没有明显遮挡的补光。选用前请检查角色经过光束、墙面遮光和镜头移动时是否漏光。

两种设置都保留物体表面的投影。主方向光沿用管线的实时阴影图。「无阴影贡献」是太阳体积光的调试视图。当前版本实时计算空气里的散射，不会从 Unity 烘焙的光照贴图中恢复光束。

### 让 SD 聚光灯从镜片出光

在灯上的 **Ho Volume Light Source → 聚光灯与光柱** 调整「出光口半径」（`apertureRadius`）。默认 0，旧场景无需迁移。仅 SD 的 Spot 且 **Light 未指定 Cookie** 时生效。HD、点光和挂有 Cookie 的灯保持原束形，即使关闭阴影或勾选「忽略聚光灯 Cookie」。切回符合条件的灯型时会重新使用已填半径。

1. 以 Light 原点为出光面，沿局部 +Z 发光。填写镜片有效发光区的**世界空间半径**，单位米。例如直径 21.8 厘米填 `0.109`。缩放灯具后按实际尺寸重新测量，组件不再乘 Transform 缩放。
2. 「独立光柱外角」为 0 时跟随 Light，否则使用指定的完整外角。离出光面轴向距离 `z` 处，外半径约为 `出光口半径 + z × tan(外角 / 2)`，仍受 Light.range、相机深度和大气范围限制。半径最多按 Light.range 计算。保持角度时，远处光束也会加宽。
3. 近处过亮可以增大「光源柔化半径」以限制反平方亮斑。若要在距离 `L` 处保持原半径 `R`，且 `R` 大于出光口半径，可将独立外角调为 `2 × atan((R - 出光口半径) / L)` 并换算成度。

该设置只影响空气中的光束。物体表面照明、Unity 可见灯剔除和阴影保持原设置。灯的实际照亮范围完全离开相机时，单独加宽空气光束不会让它重新参与渲染。

### 给固定背景灯烘焙空气遮挡

**需要角色挡光的灯请保持 HD、空气遮挡「实时」。** 引导视线的主光束、会动的演出灯也适合保留实时。选「烘焙背景」后，角色仍能用相机深度挡住身后的雾，但不会在这盏灯的光束里投下新的阴影。格距越大，薄墙和窄缝附近越容易漏光。

烘焙器只扫描区域所在场景的灯。场景需保存到项目的 `Assets` 目录，在编辑模式单选区域。设备须支持计算着色器和 R8 三维纹理线性过滤。备选光源与投影物的[排除条件](../Editor/World/Spatial/HoVisibilityPlan.cs)如下。

| 检查对象 | 有效输入与排除条件 |
| --- | --- |
| 灯与投影网格的层级 | 自身或任一父级带 Animator、Animation、Rigidbody、LODGroup，或命名空间以 `HoLive` 开头的脚本时排除。停用脚本或冻结灯位仍会被排除。把固定背景灯放在独立层级 |
| 光源 | 启用的 HD 点光或聚光，开启 Light 阴影且两侧阴影强度大于 0。排除 Cookie、独立光柱外角大于 0、聚光角小于 2.6° 的灯。仅收录前四盏选择「烘焙背景」、符合条件且与雾盒相交的灯 |
| 固定布景 | 同场景、已启用、可投影的 MeshRenderer，带 MeshFilter、已保存的网格与完整材质。可包含仅投影网格和区域外挡光物。排除带 MaterialPropertyBlock 的对象。另行排除脚本控制、随时间改顶点或裁切的材质 |

1. **Ho Volume Light Source → 质量 → HD** 时显示「空气遮挡」。设为「烘焙背景」后检查[光源面板](../Editor/World/VolumeLight/HoVolumeLightEditors.cs)中的排除原因。无需修改 Unity Static 或 Light 烘焙模式。
2. **Ho Atmosphere Region → 固定布景遮挡** 中填写「固定布景」根节点，核对「排除项」。默认格距 0.25 米。可减至 0.125 米提高细节。[逐灯裁剪后的网格](../Runtime/World/Spatial/HoSpatialGrid.cs)任一轴超过 2048 格会跳过该灯。
3. 点击 **烘焙固定遮挡** 或 **重新烘焙**，保存场景。场景同目录 `HoSpatial` 下的引用资产和对应 `.meta` 需一并提交。可撤销或「解除引用」，旧版资产保留在磁盘上。
4. **Volume → Ho Atmosphere → 运行 → 使用烘焙遮挡** 需单独覆盖并开启，默认关闭。关掉即可与实时结果对比。密度、风、散射、灯色、亮度和阴影强度仍能调整。

调位置、光锥、灯层、投影偏移或阴影分辨率后，对应的灯改用实时。区域、格距或固定布景变化时需重烘整组。运行时要新增遮挡物、原地修改网格或材质，请先调用 `region.InvalidateBakedVisibility()` 让整组回到实时。进入场景后解压期间也先走实时。

**固定布景遮挡 → 逐灯遮挡切片** 中白色透光，黑色遮挡。**Ho VolumeLight → 调试 → 调试模式** 的「烘焙背景贡献」显示实际使用烘焙的光束，「实时回退贡献」只显示选择了烘焙但正在实时计算的光束。若两项皆黑，检查「场景视图」「游戏视图」和光源组件的[运行状态](../Runtime/World/VolumeLight/HoVolumeLightLocalPass.cs)。

每盏灯只存雾盒内可能被照亮的部分，每格一字节。合计超过 32 MiB 时尝试按原格距分块，整块全暗或全亮时只存标记。分块也超出预算时保留原资产，可增大格距、缩小区域或减少灯数。分块主要节省存储空间，帧耗时请在目标机位实测。

## 光追直接光和间接光

Ho RTDI 和 Ho RTGI 可以分别挂载、调整顺序和开关。两项同时启用时，同一台相机只整理一次当前帧的材质和法线。两项各自保留采样历史与降噪结果。切镜后在下一次渲染前调用 `HoUrpExtension.CameraOutput.HoCameraHistory.Cut(camera)`，避免沿用上一镜头的历史。

如果 RTDI 只有一盏可采样的解析灯，且没有参与采样的环境光，它会直接计算这盏灯的贡献和遮挡。此时选择三样本或开启降噪都不会额外运行多光源采样和 RELAX。加入第二盏灯或让环境光参与采样后，原设置自动恢复。头发和衣料的透明裁切仍按材质判定。

要把结果叠到画面上，在 Ho 后处理中分别添加「RTDI 直接光」和「RTGI 间接光」。单独启用 Ho RTShadow 不会打开这两项。

### 按相机和混合层决定是否计算

**Renderer → [Ho RTDI](../Editor/RayTracing/Direct/HoRTDIRendererFeatureEditor.cs) 或 [Ho RTGI](../Editor/RayTracing/Indirect/HoRTGIRendererFeatureEditor.cs) → 追踪范围 → 仅在混合或调试时计算**。两项独立，默认关闭。RTGI 的「追踪范围」默认折叠。录制、自定义通道或脚本直接读取光照纹理，或需要提前预热时，保持对应选项关闭。

| 生效条件 | 当前相机的行为 |
| --- | --- |
| 两种设置都要求 | 对应 Volume 启用，Ho RT 和材质表面可用。只在 Base 的 Game 或 Scene View 生产，后者还要打开「追踪范围 → 场景视图生产」，默认开启 |
| 按需开启，有[对应混合层](../Runtime/Post/Lighting/HoLightingMix.cs) | Ho 后处理「启用图层」已开、同类图层已启用且强度大于 0，未单独预览遮罩。Scene View 另需 Ho 后处理「场景视图」启用 |
| 按需开启，查看 RT 自身调试 | 对应 RTDI 或 RTGI 的调试模式非关闭，且调试覆盖当前视图。即使没有混合层也会计算 |
| 按需开启，既无有效混合层也没有调试 | 跳过计算，释放该相机对应的光照历史。再次显示时重新积累 |

查看两个 Renderer Feature 的「运行状态」。显示「按需跳过 RTDI」或「按需跳过 RTGI」时核对当前相机收到的 Profile。显示「当前相机未生产」时检查相机类型与场景视图生产开关。详见 [RTDI 的剔除前声明与绘制](../Runtime/RayTracing/Direct/HoRTDIRendererFeature.cs) 与 [RTGI 的相机判定](../Runtime/RayTracing/Indirect/HoRTGIRendererFeature.cs)。

### RTGI 次级命中与只遮挡材质

次级光线落在已支持的表面时，Ho RTGI 按对应材质族读取底色、法线、反射参数与自发光。通过裁切检查的材质保留自己的 Alpha 输入。对于没有对应着色规则的实心表面，同一 RTGI 视图共用一个只遮挡的[命中材质](../Runtime/RayTracing/Indirect/HoRTGISecondaryMaterials.cs)。它仍能挡住光线，命中时不贡献反弹光，也不会透到天空。原有光栅材质、灯光、RTDI 和阴影设置均保留。

看到「排除 … 命中材质」时，先区分缺少次级着色规则与几何未进入加速结构。前者仍可遮挡。若固定机位在重新启动后整片变亮或变暗，先看降噪前的间接光。在同一点命中时对照材质颜色、光滑度和法线，并检查是否有多个物件占用同一表面。重叠表面应只启用所需版本。材质采样稳定后再评估时域滤波和曝光。

### 编辑器重新加载脚本时的光追资源

相机销毁时，GPU 可能仍在使用场景和各效果的缓冲。[Ho RT](../Runtime/RayTracing/Scene/HoRTRendererFeature.cs) 按完成信号延迟释放。编辑器在进入播放或重新编译时，可能在下一次更新之前重新加载脚本。此时额外检查一次待释放队列，已记录的 GPU 信号共用最长 5 秒的等待时间。没有记录信号的已使用资源，或超时仍未完成的资源，都不会被强制释放。正常绘制路径不增加等待。

若仍报告原生分配未释放，请分别记录进入播放、退出播放和编辑器进程结束的时间点，附上第一条分配栈、实际 Renderer 和图形 API。先确认脚本是否发生重载，以及相机缓冲是否已进入待释放队列。

## 平面反射的镜中阴影

同一查看相机每帧最多刷新三个平面探针。编辑器同一帧中反复切换相机姿态并提交截图也会占用该预算。录制回归时让机位跨实际渲染帧更新，检查 `HoPlanarReflectionPreview.TryGetProbeTexture` 的返回值及尺寸。仅在嵌套的捕获期间，可用 `HoPlanarReflectionPreview.SourceFor(captureCamera)` 查询发起该捕获的相机。查询外部相机或在捕获结束后返回空。

**Rendering → Ho Planar Reflection Probe → 捕获设置 → 镜中阴影** 按探针控制。需要配套 HoURP 17.3 的 [SingleCameraShadowMode](https://github.com/HollowAmeChan/HoUrp17.3.0/blob/main/Runtime/UniversalRenderPipeline.cs)。同一机位里的地板和水面可用不同[捕获设置](../Runtime/World/PlanarReflection/HoPlanarReflectionCapture.cs)。

- **全部阴影** 是默认值，沿用管线、灯光和 Volume 的设置。
- **仅主灯阴影** 保留主方向光的实时阴影，跳过附加灯阴影和角色局部阴影。没有可投影的主灯时，镜中不绘制实时阴影。
- **无阴影** 跳过镜中实时阴影。灯光照明、烘焙阴影和主相机画面中的直接投影仍然保留。

捕获设置中的「相机半分辨率」按当前观察相机的像素宽、高分别向下取半，每边限制在 64 到 4096。关闭后按「反射分辨率」和相机宽高比计算。「双级高斯与覆盖率」优先使用 RGBAHalf 保留覆盖率，开启 mip 时从清晰层再生成两级高斯过滤。需要能读取 Alpha 的接收材质及透明清屏，才能用未覆盖的部分补充环境反射。两个选项默认关闭。镜中阴影仍由各探针单独选择。

**镜面消失或切换到另一块探针时**，先查捕获资格和调度。降低阴影档位不会增加探针数量。

- **接收面。** 探针的「接收面」指定 MeshRenderer、源材质槽、对应子网格。按 [Environment URP 的平面探针与镜面地台](https://github.com/HollowAmeChan/HoShader/blob/main/Environment_URP/Documentation~/index.md#平面探针与镜面地台)核对材质类型、环境照明、反射开关和强度。[接收检查](../Runtime/World/PlanarReflection/HoPlanarReflectionReceiver.cs)还要求探针反射强度和色调 Alpha 大于 0。
- **相机与范围。** Game 和 Scene View 参与调度，Overlay 跳过。接收面须在相机视锥和可见图层内，包围盒与探针影响盒相交。[探针](../Runtime/World/PlanarReflection/HoPlanarReflectionProbe.cs)默认开启「反射场景视图」，最大接收距离 100，设为 0 取消距离限制。
- **同屏竞争。** [调度器](../Runtime/World/PlanarReflection/HoPlanarReflectionProbeScheduler.cs)每相机最多选择 **3 个探针**。优先级高的在前，同级按屏幕覆盖估算值排序，之前已入选的探针有 5% 加权。同一 Renderer 的同一材质槽只绑定一次。
- **更新与预览。** 默认每帧更新。调大「更新帧间隔」时，机位、投影、探针平面或捕获设置发生变化仍会触发刷新。单选探针时，[检查器](../Editor/World/PlanarReflection/HoPlanarReflectionProbeEditor.cs)显示可用的捕获预览。

## 排查没有画面的情况

- **GTAO 没变化**　先看几何视图中的深度和法线，再看 GTAO 预览。检查材质是否读取遮蔽，确认没有误开「仅发布 AO 纹理」。
- **材质信息空白**　先检查材质是否实现对应通道。「始终输出材质数值」适合未声明输入需求的自定义效果。常规使用保持按需生成即可。
- **光追能看到调试图，成片没变化**　检查 Ho 后处理是否开启、是否添加相应的直接光或间接光图层，以及混合强度和接收范围。
- **某台相机一直有调试图**　分别检查该效果的场景视图、游戏视图和对应 Volume 配置。出片前关掉预览。
